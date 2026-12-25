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
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using GPhys.Types.Objects;
using GPhys.Types.Choreo;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Playables;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private sealed class ScenePlayback
        {
            internal Coroutine Routine;
            internal SourceScene Source;
            internal readonly Dictionary<Transform, FlexLipSync> Faces = new();
            internal readonly List<(FlexLipSync Lip, ChoreoEvent Event, SceneFlexLayer Layer)> Layers = new();

            internal void Sample(float time)
            {
                if (Layers.Count == 0) return;
                Busy.Clear();
                foreach (var (lip, e, _) in Layers) if (time >= e.start && time < e.end) Busy.Add(lip);
                foreach (var (body, lip) in Faces)
                    // resting faces are the background, anything the scene asks for paints over them.
                    if (lip && (Busy.Contains(lip) || !(body.TryGetComponent<Studio.StudioActor>(out var idle) && idle.Expression.Playing))) lip.OpenScene();
                float gain = Source.Baked.ramp.Sample(time, Source.Duration);
                foreach (var (lip, e, layer) in Layers)
                    if (lip && time >= e.start && time < e.end)
                        layer.Mix(lip.SceneWeights, time - e.start, gain * e.Intensity(time));
            }
            private readonly HashSet<FlexLipSync> Busy = new();
            internal readonly List<SceneAct> Acts = new();
            internal readonly Dictionary<FlexLipSync, AudioSource> Mics = new();
            internal bool Paused;
            internal float AutomaticActionTime;
            internal bool CancelOnResume, CancelAtInterrupt;
            internal readonly Dictionary<Actor, Sequence> Cast = new();
            internal readonly Dictionary<Transform, AudioSource> Voices = new();
        }

        private Func<string, SourceScene> loadScene;
        private readonly Dictionary<Actor, ScenePlayback> playingScenes = new();
        private readonly Dictionary<Actor, int> sceneParticipants = new();
        private readonly HashSet<string> missingScenes = new(StringComparer.OrdinalIgnoreCase);

        private bool SceneInput(Actor actor, string input, string parameter, GameObject activator)
        {
            if (actor.Entity.Kind is not ("logic_choreographed_scene" or "instanced_scripted_scene")) return false;
            if (input.Length == 10 && input.StartsWith("settarget", StringComparison.Ordinal) && input[9] is >= '1' and <= '8')
            {
                actor.Entity.Keys[input.Substring(3)] = parameter;
                return true;
            }
            switch (input)
            {
                case "start": case "trigger":
                    StartScene(actor, activator);
                    return true;
                case "stop": case "cancel":
                    StopScene(actor, activator, true);
                    return true;
                case "pause": case "resume":
                    if (playingScenes.TryGetValue(actor, out var active)) PauseScene(active, input == "pause");
                    return true;
                case "triggerevent":
                    FireSceneTrigger(actor, parameter, activator);
                    return true;
                case "cancelatnextinterrupt":
                    if (playingScenes.TryGetValue(actor, out var scene)) scene.CancelAtInterrupt = true;
                    return true;
                default: return false;
            }
        }

        private void StartScene(Actor actor, GameObject activator)
        {
            if (!actor.Enabled || playingScenes.ContainsKey(actor)) return;
            string name = actor.Entity.Keys.Get("SceneFile");
            var scene = loadScene?.Invoke(name);
            if (scene == null)
            {
                if (name.Length > 0 && missingScenes.Add(name)) Log.Warn($"[Source] Missing choreography '{name}'.");
                return;
            }
            var playback = new ScenePlayback { Source = scene };
            playingScenes.Add(actor, playback);
            SceneListStarted(actor);
            playback.Routine = StartCoroutine(PlayScene(actor, activator, scene, playback));
        }

        private IEnumerator PlayScene(Actor actor, GameObject activator, SourceScene scene, ScenePlayback playback)
        {
            yield return null;
            var roles = scene.Events.Select(evt => evt.Actor).Where(name => name.Length != 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var cast = new Dictionary<string, Actor>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < roles.Length; i++)
            {
                var subject = SceneActor(actor, roles[i], activator, null);
                if (subject != null) Join(roles[i], subject);
            }

            void Join(string name, Actor subject)
            {
                cast.Add(name, subject);
                if (subject.Npc)
                {
                    bool staged = StageBody(subject);
                    if (staged) StageActs(playback, name, subject);
                    if (!playback.Cast.ContainsKey(subject))
                    {
                        playback.Cast.Add(subject, staged ? null : Capture(subject));
                        sceneParticipants[subject] = sceneParticipants.GetValueOrDefault(subject) + 1;
                        RefreshNpc(subject);
                    }
                }
                if (scene.Baked == null) return;
                foreach (var role in scene.Baked.actors)
                {
                    if (!role.active || !role.name.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                    var obj = subject.Npc ? subject.Npc.gameObject : subject.Object;
                    if (!obj) continue;
                    var lip = obj.GetComponent<FlexLipSync>();
                    if (!lip && obj.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                        .Any(r => r.sharedMesh && r.sharedMesh.blendShapeCount > 0))
                        lip = obj.AddComponent<FlexLipSync>();
                    if (!lip) continue;
                    playback.Faces[obj.transform] = lip;
                    foreach (var channel in role.channels)
                        if (channel.active)
                            foreach (var e in channel.events)
                                if (e.active && e.type is Choreo.EventType.Expression or Choreo.EventType.FlexAnimation)
                                    playback.Layers.Add((lip, e, new SceneFlexLayer(e, ChoreoAssets.Bank)));
                }
            }
            Fire(actor, "OnStart", activator);
            float clock = 0;
            int index = 0;
            var loops = new Dictionary<int, int>();
            while (!actor.Removed && playingScenes.ContainsKey(actor) && clock <= scene.Duration)
            {
                if (playback.Paused && playback.AutomaticActionTime > 0 && Time.time >= playback.AutomaticActionTime)
                {
                    if (playback.CancelOnResume) { StopScene(actor, activator, true); yield break; }
                    PauseScene(playback, false);
                }
                if (!playback.Paused)
                {
                    for (int budget = 0; budget < 128 && index < scene.Events.Length && scene.Events[index].Start <= clock; budget++)
                    {
                        int eventIndex = index++;
                        var evt = scene.Events[eventIndex];
                        if (evt.Type == SourceScene.EventType.Loop &&
                            float.TryParse(evt.Parameter, NumberStyles.Float, CultureInfo.InvariantCulture, out float rewind) &&
                            rewind >= 0 && rewind < evt.Start && (evt.Loops < 0 || loops.GetValueOrDefault(eventIndex) < evt.Loops))
                        {
                            if (evt.Loops >= 0) loops[eventIndex] = loops.GetValueOrDefault(eventIndex) + 1;
                            clock = rewind;
                            index = Array.FindIndex(scene.Events, candidate => candidate.Start >= rewind);
                            break;
                        }
                        // half the cast gets spawned by the scene itself, so the late ones are allowed to walk in.
                        if (evt.Actor.Length != 0 && !cast.ContainsKey(evt.Actor) && SceneActor(actor, evt.Actor, activator, null) is { } late)
                            Join(evt.Actor, late);
                        DispatchSceneEvent(actor, activator, playback, cast.GetValueOrDefault(evt.Actor), evt);
                        if (actor.Removed || !playingScenes.ContainsKey(actor) || playback.Paused) break;
                    }
                    if (playingScenes.ContainsKey(actor))
                    {
                        playback.Sample(clock);
                        PlayActs(actor, activator, playback, clock);
                    }
                    clock += Time.deltaTime;
                }
                else PlayActs(actor, activator, playback, clock);
                yield return null;
            }
            if (!playingScenes.Remove(actor)) yield break;
            ReleaseScene(playback);
            if (!actor.Removed) Fire(actor, "OnCompletion", activator);
        }

        private void DispatchSceneEvent(Actor scene, GameObject activator, ScenePlayback playback, Actor subject, SourceScene.Event evt)
        {
            var obj = subject?.Npc ? subject.Npc.gameObject : subject?.Object;
            if (Staged(evt.Type) && StageBody(subject)) return;
            var target = SceneTarget(scene, evt.Parameter, activator, subject);
            switch (evt.Type)
            {
                case SourceScene.EventType.FireTrigger:
                    FireSceneTrigger(scene, evt.Parameter, obj ? obj : activator);
                    break;
                case SourceScene.EventType.Speak:
                    AudioClip clip = null;
                    SentenceData sentence = null;
                    if (playback.Source.Baked == null || ChoreoAssets.Bank == null ||
                        !ChoreoAssets.Bank.Resolve(evt.Parameter, playback.Source.Female, out clip, out sentence))
                        clip = loadSound?.Invoke(evt.Parameter);
                    if (!clip) break;
                    var emitter = obj ? obj.transform : scene.Object.transform;
                    if (!playback.Voices.TryGetValue(emitter, out var voice))
                    {
                        voice = emitter.gameObject.AddComponent<AudioSource>();
                        voice.spatialBlend = 1;
                        voice.maxDistance = 22;
                        playback.Voices.Add(emitter, voice);
                    }
                    voice.mute = RouteSound(emitter.gameObject, voice, clip, 80);
                    if (!voice || scene.Removed) break;
                    emitter.GetComponent<TalkMonster>()?.StartScriptedVoice(voice);
                    if (playback.Faces.TryGetValue(emitter, out var lip) && lip)
                    {
                        playback.Mics.TryAdd(lip, lip.audioSource);
                        lip.audioSource = voice;
                        lip.Play(clip, playback.Source.Baked.ignorePhonemes ? null : sentence);
                    }
                    else voice.PlayOneShot(clip);
                    break;
                case SourceScene.EventType.Sequence:
                case SourceScene.EventType.Gesture:
                    if (subject?.Logic is ModelMob puppet)
                    {
                        if (!puppet.Busy && evt.Type == SourceScene.EventType.Sequence) puppet.Perform(evt.Parameter);
                        break;
                    }
                    if (subject == null || reservedNpcs.ContainsKey(subject) || !playback.Cast.TryGetValue(subject, out var state)) break;
                    if (evt.Type == SourceScene.EventType.Gesture && state.Studio) state.Studio.AddGesture(evt.Parameter);
                    else PlaySequenceClip(state, evt.Parameter);
                    break;
                case SourceScene.EventType.Face:
                case SourceScene.EventType.LookAt:
                    if (!obj || !target) break;
                    if (evt.Type == SourceScene.EventType.LookAt && subject?.Npc is ISourceScriptBody watcher)
                    {
                        // the player object is the monkey's body. staring at his feet makes your eyes roll back.
                        var eyes = target == currentPlayer && GPhys.Abstracts.GNPC.GlobalGorillaTransform
                            ? GPhys.Abstracts.GNPC.GlobalGorillaTransform : target.transform;
                        if (watcher.ScriptWatch(eyes, evt.End - evt.Start)) break;
                    }
                    if (evt.Type == SourceScene.EventType.LookAt && playback.Faces.TryGetValue(obj.transform, out var face) && face)
                    {
                        face.gazeTarget = target.transform;
                        break;
                    }
                    var direction = Vector3.ProjectOnPlane(target.transform.position - obj.transform.position, Vector3.up);
                    if (direction.sqrMagnitude <= .001f) break;
                    float yaw = Quaternion.LookRotation(direction, Vector3.up).eulerAngles.y;
                    if (subject != null && playback.Cast.TryGetValue(subject, out var facing) && !reservedNpcs.ContainsKey(subject))
                        StartCoroutine(TurnNpc(facing, yaw, () => playingScenes.ContainsValue(playback) && subject.Npc && !subject.Npc.IsDead));
                    else obj.transform.rotation = Quaternion.Euler(0, yaw, 0);
                    break;
                case SourceScene.EventType.MoveTo:
                    if (!target || subject == null || reservedNpcs.ContainsKey(subject) || !playback.Cast.TryGetValue(subject, out var mover)) break;
                    bool sprint = obj && (target.transform.position - obj.transform.position).magnitude > 6f;
                    StartCoroutine(MoveNpc(mover, target.transform.position, sprint, 48f * SourceBsp.Units, Mathf.Max(3f, evt.End - evt.Start + 5f),
                        new MoveResult(), () => playingScenes.ContainsValue(playback) && subject.Npc && !subject.Npc.IsDead));
                    break;
                case SourceScene.EventType.Section:
                    PauseScene(playback, true);
                    var parts = evt.Parameter.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 3 && parts[0].Equals("automate", StringComparison.OrdinalIgnoreCase) &&
                        float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float delay) && float.IsFinite(delay))
                    {
                        playback.AutomaticActionTime = Time.time + Mathf.Max(.01f, delay);
                        playback.CancelOnResume = parts[1].Equals("Cancel", StringComparison.OrdinalIgnoreCase);
                    }
                    break;
                case SourceScene.EventType.Interrupt when playback.CancelAtInterrupt:
                    StopScene(scene, activator, true);
                    break;
            }
        }

        private Actor SceneActor(Actor scene, string name, GameObject activator, Actor speaker)
        {
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0) return null;
            if (name.StartsWith("!target", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(name.Substring(7), NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot) && slot is >= 1 and <= 8)
            {
                string named = scene.Entity.Keys.Get("target" + slot.ToString(CultureInfo.InvariantCulture));
                return named.Equals("!activator", StringComparison.OrdinalIgnoreCase) ? ActorOf(activator) : RandomNamed(named);
            }
            switch (name.ToLowerInvariant())
            {
                case "!activator": return ActorOf(activator);
                case "!self": return speaker;
                case "!enemy":
                    var enemy = speaker?.Npc ? EnemyOf(speaker.Npc) : null;
                    return enemy ? ActorOf(enemy.gameObject) : null;
            }
            return RandomNamed(name);
        }

        private GameObject SceneTarget(Actor scene, string name, GameObject activator, Actor speaker)
        {
            if (name.Equals("!player", StringComparison.OrdinalIgnoreCase) || name.Equals("player", StringComparison.OrdinalIgnoreCase))
                return currentPlayer ? currentPlayer : GPhys.Abstracts.GNPC.GlobalGorillaTransform ? GPhys.Abstracts.GNPC.GlobalGorillaTransform.gameObject : null;
            if (name.Equals("!activator", StringComparison.OrdinalIgnoreCase) && activator) return activator;
            var found = SceneActor(scene, name, activator, speaker);
            return found == null ? null : found.Npc ? found.Npc.gameObject : found.Object;
        }

        private Actor RandomNamed(string name)
        {
            if (name.Length == 0) return null;
            var list = actors.Where(candidate => !candidate.Removed && !candidate.TemplateOnly && candidate.Object &&
                Match(name, candidate.Entity.Keys.Get("targetname"))).Take(32).ToList();
            return list.Count == 0 ? null : list[UnityEngine.Random.Range(0, list.Count)];
        }

        private Actor ActorOf(GameObject obj)
        {
            if (!obj) return null;
            var npc = obj.GetComponentInParent<GPhys.Abstracts.GNPC>();
            return actors.FirstOrDefault(candidate => !candidate.Removed && (npc && candidate.Npc == npc || candidate.Object == obj));
        }

        private void FireSceneTrigger(Actor scene, string parameter, GameObject activator)
        {
            if (int.TryParse(parameter, NumberStyles.Integer, CultureInfo.InvariantCulture, out int output) && output is >= 1 and <= 16)
                Fire(scene, "OnTrigger" + output.ToString(CultureInfo.InvariantCulture), activator);
        }

        private void PauseScene(ScenePlayback playback, bool paused)
        {
            playback.Paused = paused;
            playback.AutomaticActionTime = 0;
            foreach (var voice in playback.Voices.Values)
                if (voice)
                {
                    PauseRelays(voice, paused);
                    if (playback.Faces.TryGetValue(voice.transform, out var lip) && lip) lip.Pause(paused);
                    else if (paused) voice.Pause();
                    else voice.UnPause();
                }
            foreach (var state in playback.Cast.Values)
                if (state != null && state.Graph.IsValid()) state.Graph.GetRootPlayable(0).SetSpeed(paused ? 0 : 1);
        }

        private void StopScene(Actor actor, GameObject activator, bool fire)
        {
            if (!playingScenes.Remove(actor, out var playback)) return;
            if (playback.Routine != null) StopCoroutine(playback.Routine);
            ReleaseScene(playback);
            if (fire) Fire(actor, "OnCanceled", activator);
        }

        private void ReleaseScene(ScenePlayback playback)
        {
            foreach (var act in playback.Acts) if (act.On) EndAct(act);
            foreach (var (actor, lip) in playback.Faces)
            {
                if (!lip) continue;
                lip.ClearScene();
                lip.gazeTarget = null;
                if (playback.Voices.TryGetValue(actor, out var source) && lip.audioSource == source) lip.Stop();
            }
            foreach (var (lip, mic) in playback.Mics) if (lip) lip.audioSource = mic;
            foreach (var (emitter, voice) in playback.Voices)
                if (voice)
                {
                    if (emitter) emitter.GetComponent<TalkMonster>()?.StopScriptedVoice(voice);
                    StopRelays(voice);
                    voice.Stop();
                    Destroy(voice);
                }
            foreach (var (subject, state) in playback.Cast)
            {
                if (state != null) Uncapture(state);
                int count = sceneParticipants.GetValueOrDefault(subject) - 1;
                if (count <= 0) sceneParticipants.Remove(subject);
                else sceneParticipants[subject] = count;
                RefreshNpc(subject);
            }
        }
    }
}
