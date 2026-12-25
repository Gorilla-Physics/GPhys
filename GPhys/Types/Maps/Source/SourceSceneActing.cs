// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using System;
using System.Collections.Generic;
using System.Globalization;
using GPhys.Types.Choreo;
using GPhys.Types.Studio;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // server/baseflex.cpp and ai_baseactor.cpp. one thing one actor does in one scene.
        private sealed class SceneAct
        {
            internal ChoreoEvent Event;
            internal Actor Subject;
            internal string Role;
            internal int Order, Sequence = -1;
            internal bool On, FadesWhenMoving, Fresh, WasMoving;
            internal float Weight, StartYaw, FacingYaw, TargetYaw, Next;
            internal GameObject Target;
            internal MoveResult Move;
        }

        // SCHED_SCENE_GENERIC. valve only takes the brain away while a scene is really using the legs.
        private sealed class SceneHold
        {
            internal Sequence State;
            internal float Until;
        }

        private readonly Dictionary<Actor, SceneHold> sceneHolds = new();
        private const float SceneThink = .1f;

        private static StudioActor StageBody(Actor subject)
        {
            var body = subject?.Npc is ISourceScriptBody script ? script.ScriptActor : null;
            return body && body.enabled && body.Animator ? body : null;
        }

        private static bool Moving(Actor subject) => subject?.Npc is ISourceScriptBody { ScriptMoving: true };

        // CBaseFlex::EnterSceneSequence
        private bool EnterScene(Actor subject, ScenePlayback playback, float end, float clock)
        {
            if (!subject.Npc || subject.Npc.IsDead) return false;
            float until = Time.time + Mathf.Max(0f, Mathf.Min(2f, Mathf.Min(end - clock + 2f, playback.Source.Duration - clock + .2f)));
            if (sceneHolds.TryGetValue(subject, out var hold))
            {
                hold.Until = Mathf.Max(hold.Until, until);
                return true;
            }
            if (reservedNpcs.TryGetValue(subject, out var script))
            {
                // spawnflag 32 is "no interruptions". rude, but fair.
                if (script.Script.Entity.HasFlag(32)) return false;
                CancelScript(script.Script, subject.Npc.gameObject);
            }
            if (goals.TryGetValue(subject, out var goal))
            {
                if (goal.Resume == null) return false;
                StopGoal(subject, true);
            }
            sceneHolds[subject] = new SceneHold { State = Capture(subject), Until = until };
            RefreshNpc(subject);
            return true;
        }

        private void LeaveScene(Actor subject)
        {
            if (!sceneHolds.Remove(subject, out var hold)) return;
            if (subject.Npc) Uncapture(hold.State);
            RefreshNpc(subject);
        }

        private readonly List<Actor> doneHolds = new();
        private void UpdateSceneHolds()
        {
            if (sceneHolds.Count == 0) return;
            foreach (var pair in sceneHolds)
                if (Time.time >= pair.Value.Until || !pair.Key.Npc || pair.Key.Npc.IsDead) doneHolds.Add(pair.Key);
            foreach (var subject in doneHolds) LeaveScene(subject);
            doneHolds.Clear();
        }

        private static bool Staged(SourceScene.EventType type) => type is SourceScene.EventType.Gesture or SourceScene.EventType.Sequence or
            SourceScene.EventType.LookAt or SourceScene.EventType.Face or SourceScene.EventType.MoveTo or SourceScene.EventType.Generic;

        private void StageActs(ScenePlayback playback, string role, Actor subject)
        {
            void Add(ChoreoEvent e, int channel)
            {
                if (!e.active || !Staged((SourceScene.EventType)e.type)) return;
                // looking at someone "NULL" is how faceposer spells "nothing here".
                if (e.type is Choreo.EventType.Gesture or Choreo.EventType.Sequence &&
                    (e.param.Length == 0 || e.param.Equals("NULL", StringComparison.OrdinalIgnoreCase))) return;
                playback.Acts.Add(new SceneAct { Event = e, Subject = subject, Role = role, Order = 10 + channel });
            }
            if (playback.Source.Baked is { } baked)
            {
                foreach (var actor in baked.actors)
                {
                    if (!actor.active || !actor.name.Equals(role, StringComparison.OrdinalIgnoreCase)) continue;
                    for (int channel = 0; channel < actor.channels.Length; channel++)
                        if (actor.channels[channel].active)
                            foreach (var e in actor.channels[channel].events) Add(e, channel);
                }
                return;
            }
            foreach (var evt in playback.Source.Events)
                if (evt.Actor.Equals(role, StringComparison.OrdinalIgnoreCase))
                    Add(new ChoreoEvent { type = (Choreo.EventType)evt.Type, param = evt.Parameter, start = evt.Start, end = evt.End }, 0);
        }

        private void PlayActs(Actor scene, GameObject activator, ScenePlayback playback, float clock)
        {
            foreach (var act in playback.Acts)
            {
                var e = act.Event;
                bool inside = clock >= e.start && clock < e.end && act.Subject.Npc && !act.Subject.Npc.IsDead;
                if (act.On && !inside) EndAct(act);
                if (!inside) continue;
                var body = StageBody(act.Subject);
                if (!body) continue;
                if (!act.On) StartAct(scene, activator, act, body, clock);
                RunAct(playback, act, body, clock);
            }
        }

        private void StartAct(Actor scene, GameObject activator, SceneAct act, StudioActor body, float clock)
        {
            var e = act.Event;
            var pose = act.Subject.Npc.transform;
            act.On = act.Fresh = true;
            act.Next = 0f;
            act.Sequence = -1;
            act.Move = null;
            act.StartYaw = act.TargetYaw = act.FacingYaw = pose.eulerAngles.y;
            act.WasMoving = Moving(act.Subject);
            act.Weight = act.WasMoving ? 0f : 1f;
            act.Target = e.type is Choreo.EventType.Generic ? null : SceneTarget(scene, e.param, activator, act.Subject);
            switch (e.type)
            {
                case Choreo.EventType.Gesture:
                case Choreo.EventType.Sequence:
                    act.Sequence = body.Animator.LookupSequence(e.param);
                    if (act.Sequence < 0)
                    {
                        string missing = act.Subject.Entity.Kind + "/" + e.param;
                        if (missingClips.Add(missing)) Log.Warn($"[Source] map animation '{missing}' isn't on this npc, skipping it.");
                        break;
                    }
                    act.FadesWhenMoving = e.type == Choreo.EventType.Sequence ||
                        !IsFaceposerGesture(body.Animator.Library.Sequences[act.Sequence].keyValues);
                    body.Driver.Begin(e, act.Order);
                    break;
                case Choreo.EventType.Generic when e.param.Equals("AI_BLINK", StringComparison.OrdinalIgnoreCase):
                    body.Blink();
                    body.HoldBlink(Mathf.Max(e.end - clock, Random.Range(1.5f, 4.5f)));
                    break;
                case Choreo.EventType.Generic when e.param.Equals("AI_HOLSTER", StringComparison.OrdinalIgnoreCase):
                    Input(act.Subject, "HolsterWeapon", "", activator);
                    break;
                case Choreo.EventType.Generic when e.param.Equals("AI_UNHOLSTER", StringComparison.OrdinalIgnoreCase):
                    Input(act.Subject, "UnholsterWeapon", "", activator);
                    break;
                case Choreo.EventType.Generic when e.param.Equals("AI_AIM", StringComparison.OrdinalIgnoreCase):
                    act.Target = SceneTarget(scene, e.param2, activator, act.Subject);
                    break;
            }
        }

        private static bool IsFaceposerGesture(string keyValues)
        {
            if (string.IsNullOrEmpty(keyValues)) return false;
            int at = keyValues.IndexOf("faceposer", StringComparison.OrdinalIgnoreCase);
            at = at < 0 ? -1 : keyValues.IndexOf("type", at, StringComparison.OrdinalIgnoreCase);
            if (at < 0) return false;
            string rest = keyValues[(at + 4)..].TrimStart(' ', '\t', '"');
            return rest.StartsWith("gesture", StringComparison.OrdinalIgnoreCase);
        }

        private void RunAct(ScenePlayback playback, SceneAct act, StudioActor body, float clock)
        {
            var e = act.Event;
            float dt = Time.deltaTime, since = clock - e.start;
            float gain = playback.Source.Baked?.ramp.Sample(clock, playback.Source.Duration) ?? 1f;
            float intensity = gain * e.Intensity(clock);
            bool moving = Moving(act.Subject);
            var script = (ISourceScriptBody)act.Subject.Npc;
            switch (e.type)
            {
                case Choreo.EventType.Gesture:
                    if (act.Sequence < 0) break;
                    if (act.FadesWhenMoving) act.Weight = Mathf.MoveTowards(act.Weight, moving ? 0f : 1f, 2f * dt);
                    body.Driver.Sample(e, e.OriginalTime(since / Mathf.Max(.001f, e.Duration)), intensity * Mathf.SmoothStep(0f, 1f, act.Weight));
                    break;

                case Choreo.EventType.Sequence:
                {
                    if (act.Sequence < 0) break;
                    if (act.Fresh)
                    {
                        // a script that won't let go wins, unless the event says it's fine playing on top.
                        if (!EnterScene(act.Subject, playback, e.end, clock) && !e.playOverScript)
                        {
                            body.Driver.End(e);
                            act.Sequence = -1;
                            break;
                        }
                        intensity = 0f;
                    }
                    if (sceneHolds.TryGetValue(act.Subject, out var hold)) hold.Until = Mathf.Max(hold.Until, Time.time + .2f);
                    bool busy = moving || hold == null && !(body.Animator.Current?.activity is "ACT_IDLE" or "ACT_IDLE_ANGRY");
                    act.Weight = Mathf.MoveTowards(act.Weight, busy ? 0f : 1f, 2f * dt);
                    float cycle = since / Mathf.Max(.01f, body.Animator.SequenceDuration(act.Sequence));
                    cycle = body.Animator.IsLooping(act.Sequence) ? cycle - Mathf.Floor(cycle) : Mathf.Clamp01(cycle);
                    body.Driver.Sample(e, cycle, intensity * Mathf.SmoothStep(0f, 1f, act.Weight));
                    break;
                }

                case Choreo.EventType.LookAt:
                    if (!act.Target) break;
                    if (since < .3f) intensity = Mathf.Min(intensity, Mathf.SmoothStep(0f, 1f, since / .3f));
                    body.AddLookTarget(EyesOf(act.Target), intensity, Mathf.Max(SceneThink, 2f * dt));
                    break;

                case Choreo.EventType.Face:
                    if (act.Target) FaceAct(playback, act, body, script, clock, moving);
                    break;

                case Choreo.EventType.MoveTo:
                    MoveAct(playback, act, clock);
                    break;

                case Choreo.EventType.Generic:
                    switch (e.param.ToUpperInvariant())
                    {
                        case "AI_BLINK": body.HoldBlink(e.end - clock); break;
                        case "AI_AIM": if (act.Target) script.ScriptAim(EyePoint(act.Target) - body.EyePosition()); break;
                        case "AI_DISABLEAI":
                            if (!reservedNpcs.ContainsKey(act.Subject)) EnterScene(act.Subject, playback, e.end, clock);
                            break;
                        case "AI_RANDOMLOOK":
                            if (act.Next < Time.time) act.Next = Time.time + body.SceneRandomLook(e.end - clock) - .4f;
                            break;
                    }
                    break;
            }
            act.Fresh = false;
            act.WasMoving = moving;
        }

        // the player object is the monkey's body. staring at his feet makes your eyes roll back.
        private Transform EyesOf(GameObject target) => target == currentPlayer && GPhys.Abstracts.GNPC.GlobalGorillaTransform
            ? GPhys.Abstracts.GNPC.GlobalGorillaTransform : target.transform;

        private Vector3 EyePoint(GameObject target)
        {
            var eyes = EyesOf(target);
            if (eyes == GPhys.Abstracts.GNPC.GlobalGorillaTransform) return SourcePlayerView.Eye(eyes);
            return target.GetComponentInParent<GPhys.Abstracts.GNPC>() is { } npc ? npc.EyePosition() : eyes.position;
        }

        // CAI_BaseActor::ProcessSceneEvent, FACE. feet, spine and hips all chip in for the turn.
        private void FaceAct(ScenePlayback playback, SceneAct act, StudioActor body, ISourceScriptBody script, float clock, bool moving)
        {
            var e = act.Event;
            var pose = act.Subject.Npc.transform;
            float yaw = pose.eulerAngles.y;
            bool inScene = !e.lockBodyFacing && EnterScene(act.Subject, playback, e.end, clock);
            if (act.Target == act.Subject.Npc.gameObject) return;
            if (!inScene || act.WasMoving != moving || moving) act.StartYaw = yaw;

            float gain = playback.Source.Baked?.ramp.Sample(clock, playback.Source.Duration) ?? 1f;
            float intensity = gain * e.Intensity(Mathf.Clamp(clock, e.start, Mathf.Max(e.start, e.end - .1f)));
            float since = clock - e.start;
            if (since < .5f) intensity = Mathf.Min(intensity, Mathf.SmoothStep(0f, 1f, since / .5f));

            if (inScene && !moving && !act.Fresh) script.ScriptIdealYaw(Mathf.LerpAngle(yaw, act.FacingYaw, intensity));

            float owed = Mathf.DeltaAngle(yaw, act.TargetYaw), size = Mathf.Abs(owed);
            float spine = Mathf.Min(size, 30f), hips = Mathf.Min(size - spine, 30f);
            float blend = 1f - Mathf.Pow(1f - intensity, Time.deltaTime / SceneThink);
            // positive yaw is left over at valve.
            body.GoalSpineYaw = Mathf.Lerp(body.GoalSpineYaw, -Mathf.Sign(owed) * spine, blend);
            body.GoalBodyYaw = Mathf.Lerp(body.GoalBodyYaw, -Mathf.Sign(owed) * hips, blend);

            float turn = Mathf.DeltaAngle(act.StartYaw, YawTowards(pose, EyePoint(act.Target))) * intensity;
            act.TargetYaw = act.StartYaw + turn;
            float back = inScene ? 1f - Mathf.Max(0f, (intensity - .5f) / .5f) : 1f;
            size = Mathf.Abs(turn);
            spine = Mathf.Min(size * back, 30f);
            hips = Mathf.Min(size * back - spine, 30f);
            act.FacingYaw = act.StartYaw + (size - hips - spine) * Mathf.Sign(turn);
        }

        // CBaseFlex::ProcessMoveToSceneEvent. param2 is how, and it's a walk unless somebody asked.
        private void MoveAct(ScenePlayback playback, SceneAct act, float clock)
        {
            if (act.Move != null)
            {
                if (sceneHolds.TryGetValue(act.Subject, out var walking) && !act.Move.Reached)
                    walking.Until = Mathf.Max(walking.Until, Time.time + .2f);
                return;
            }
            if (!act.Target || act.Target == act.Subject.Npc.gameObject || Time.time < act.Next) return;
            act.Next = Time.time + .5f;
            var e = act.Event;
            if (!EnterScene(act.Subject, playback, e.end, clock) || !sceneHolds.TryGetValue(act.Subject, out var hold)) return;
            float tolerance = Mathf.Max(e.forceShortMovement ? .1f : 16f, e.distance) * SourceBsp.Units;
            if (Flat(act.Target.transform.position - act.Subject.Npc.transform.position).magnitude <= tolerance) return;
            bool run = (e.param2 ?? "").StartsWith("Run", StringComparison.OrdinalIgnoreCase);
            var move = act.Move = new MoveResult();
            StartCoroutine(MoveNpc(hold.State, act.Target.transform.position, run, tolerance, Mathf.Max(3f, e.end - clock + 5f), move,
                () => playingScenes.ContainsValue(playback) && act.On && act.Subject.Npc && !act.Subject.Npc.IsDead &&
                    sceneHolds.TryGetValue(act.Subject, out var current) && current == hold));
        }

        private static void EndAct(SceneAct act)
        {
            act.On = false;
            act.Move = null;
            if (act.Sequence >= 0 && StageBody(act.Subject) is { } body) body.Driver.End(act.Event);
            act.Sequence = -1;
        }
    }
}
