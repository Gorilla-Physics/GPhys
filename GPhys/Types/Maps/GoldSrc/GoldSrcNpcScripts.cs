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
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcNpcScripts : MonoBehaviour
    {
        private readonly Dictionary<GoldSrcActor, Sequence> running = new();
        private readonly HashSet<GNPC> occupied = new();
        private readonly HashSet<string> unavailableClips = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<GoldSrcActor, float> sentenceReadyAt = new();
        private GoldSrcEntityIO io;

        private sealed class Sequence
        {
            internal Coroutine Routine;
            internal GNPC Npc;
            internal Animator Animator;
            internal NavMeshAgent Agent;
            internal PlayableGraph Graph;
            internal bool PreviousThinking, PreviousRootMotion, PreviousStopped, PreviousUpdatePosition, PreviousUpdateRotation, Idle, OwnsNpc, Arrived;
        }

        internal static bool IsScript(string kind) => kind is "scripted_sequence" or "aiscripted_sequence" or "scripted_sentence";

        internal void Initialize(GoldSrcEntityIO entityIo) => io = entityIo;

        internal void Begin(GoldSrcActor actor)
        {
            bool named = actor.Entity.Get("targetname").Length != 0;
            if (actor.Entity.ClassName != "scripted_sentence" && IdleClip(actor.Entity).Length != 0 &&
                (named || ClipName(actor.Entity).Length == 0 || actor.Entity.Number("m_fMoveTo") == 4f))
                io.Schedule(.1f, () => ReserveIdle(actor));
            else if (!named)
                io.Schedule(.2f, () => Run(actor, null));
        }

        private void ReserveIdle(GoldSrcActor actor)
        {
            if (!actor || actor.Removed || running.ContainsKey(actor)) return;
            var npc = FindNpc(actor);
            if (!npc || occupied.Contains(npc)) return;
            var idle = StartSequence(actor, npc);
            idle.Idle = true;
            if (actor.Entity.Number("m_fMoveTo") == 4f) TeleportToMarker(idle, actor.transform);
            string clip = IdleClip(actor.Entity);
            PlayClip(idle, clip);
            if (idle.Graph.IsValid() && clip.Equals(ClipName(actor.Entity), StringComparison.OrdinalIgnoreCase))
                idle.Graph.GetRootPlayable(0).SetSpeed(0f);
        }

        internal void Run(GoldSrcActor actor, GameObject activator)
        {
            if (!actor || actor.Removed) return;
            if (sentenceReadyAt.TryGetValue(actor, out float ready) && Time.time < ready) return;
            if (running.TryGetValue(actor, out var previous) && !previous.Idle) return;
            var npc = FindNpc(actor);
            if (!npc)
            {
                Log.Warn($"[GoldSrc] Script '{actor.Entity.Get("targetname")}' could not find '{NpcName(actor.Entity)}'.");
                return;
            }
            bool sentence = actor.Entity.ClassName == "scripted_sentence";
            Sequence playing = null;
            if (!sentence && occupied.Contains(npc))
            {
                GoldSrcActor blocking = null;
                foreach (var entry in running)
                    if (entry.Value.Npc == npc && entry.Value.Idle) { blocking = entry.Key; break; }
                if (!blocking)
                {
                    var pending = new Sequence { Npc = npc };
                    running.Add(actor, pending);
                    pending.Routine = StartCoroutine(WaitForNpc(actor, activator, npc));
                    return;
                }
                playing = running[blocking];
                running.Remove(blocking);
                playing.Idle = false;
                running.Add(actor, playing);
            }
            if (sentence)
            {
                var sequence = new Sequence { Npc = npc };
                running.Add(actor, sequence);
                sequence.Routine = StartCoroutine(Speak(actor, activator, sequence));
                return;
            }
            playing ??= StartSequence(actor, npc);
            playing.Routine = StartCoroutine(Animate(actor, activator, playing));
        }

        private IEnumerator WaitForNpc(GoldSrcActor actor, GameObject activator, GNPC npc)
        {
            while (actor && !actor.Removed && npc && !npc.IsDead && occupied.Contains(npc)) yield return null;
            running.Remove(actor);
            if (npc && !npc.IsDead) Run(actor, activator);
        }

        private GNPC FindNpc(GoldSrcActor script)
        {
            string name = NpcName(script.Entity);
            if (string.IsNullOrEmpty(name)) return null;
            var byName = io.Find(name);
            if (byName && byName.BoundNpc && !byName.BoundNpc.IsDead) return byName.BoundNpc;
            float radius = script.Entity.Number("m_flRadius", script.Entity.Number("radius", 512f)) * GoldSrcBsp.UnitsToMetres;
            float best = radius > 0 ? radius * radius : float.PositiveInfinity;
            GNPC found = null;
            foreach (var actor in io.Actors)
            {
                if (!actor || actor.Removed || !actor.BoundNpc || actor.BoundNpc.IsDead ||
                    !actor.Entity.ClassName.Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                float distance = (actor.BoundNpc.transform.position - script.transform.position).sqrMagnitude;
                if (distance > best) continue;
                best = distance;
                found = actor.BoundNpc;
            }
            return found;
        }

        private Sequence StartSequence(GoldSrcActor actor, GNPC npc)
        {
            var state = new Sequence
            {
                Npc = npc,
                Animator = npc.GetComponentInChildren<Animator>(true),
                Agent = npc.GetComponentInChildren<NavMeshAgent>(),
                PreviousThinking = npc.disableThinking,
                OwnsNpc = true
            };
            npc.disableThinking = true;
            if (npc is GPhys.Types.Objects.RetroBullsquid squid) squid.InterruptMapCombat();
            if (state.Animator)
            {
                state.PreviousRootMotion = state.Animator.applyRootMotion;
                state.Animator.applyRootMotion = false;
            }
            if (state.Agent)
            {
                state.PreviousUpdatePosition = state.Agent.updatePosition;
                state.PreviousUpdateRotation = state.Agent.updateRotation;
                state.Agent.updatePosition = false;
                state.Agent.updateRotation = false;
                if (state.Agent.isActiveAndEnabled && state.Agent.isOnNavMesh)
                {
                    state.PreviousStopped = state.Agent.isStopped;
                    state.Agent.isStopped = true;
                }
            }
            running.Add(actor, state);
            occupied.Add(npc);
            return state;
        }

        private IEnumerator Animate(GoldSrcActor actor, GameObject activator, Sequence state)
        {
            var entity = actor.Entity;
            int move = (int)entity.Number("m_fMoveTo");
            if (move == 4) TeleportToMarker(state, actor.transform);
            if (move is 1 or 2)
            {
                float speed = state.Npc is GPhys.Types.Objects.RetroBullsquid
                    ? (move == 1 ? GPhys.Types.Objects.RetroBullsquid.WalkSpeed : GPhys.Types.Objects.RetroBullsquid.RunSpeed)
                    : (move == 1 ? 1.5f : 3.5f);
                if (state.Npc is GPhys.Types.Objects.RetroISlave)
                    speed = move == 1 ? GPhys.Types.Objects.RetroISlave.WalkSpeed : GPhys.Types.Objects.RetroISlave.RunSpeed;
                yield return WalkTo(state, actor.transform.position, speed);
                if (!state.Arrived)
                {
                    running.Remove(actor);
                    Restore(state);
                    Log.Warn($"[GoldSrc] Script '{entity.Get("targetname")}' could not reach its movement marker.");
                    yield break;
                }
            }
            if (state.Npc && !state.Npc.IsDead)
            {
                if (move is 1 or 2 or 5)
                    state.Npc.transform.rotation = Quaternion.Euler(0f, actor.transform.rotation.eulerAngles.y, 0f);
                string clip = ClipName(entity);
                float duration = PlayClip(state, clip);
                if (duration > 0f)
                {
                    float start = Time.time;
                    bool doubleClaw = clip.Equals("attack2", StringComparison.OrdinalIgnoreCase);
                    var zombie = doubleClaw || clip.Equals("attack1", StringComparison.OrdinalIgnoreCase)
                        ? state.Npc as GPhys.Types.Objects.RetroZombie : null;
                    int nextClaw = 0;
                    while (state.Npc && !state.Npc.IsDead)
                    {
                        float elapsed = Time.time - start;
                        if (zombie) zombie.AdvanceClaws(doubleClaw, Mathf.Min(duration, elapsed), ref nextClaw);
                        if (elapsed >= duration) break;
                        yield return null;
                    }
                }
            }
            Complete(actor, activator, state, !entity.HasFlag(4));
        }

        private IEnumerator WalkTo(Sequence state, Vector3 destination, float speed)
        {
            if (!state.Npc || state.Npc.IsDead) yield break;
            var npc = state.Npc.transform;
            state.Arrived = Vector3.Distance(npc.position, destination) < .13f;
            if (state.Arrived) yield break;
            var scale = npc.lossyScale;
            float radius = state.Agent ? Mathf.Clamp(state.Agent.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)), .12f, .42f) : .17f;
            float height = state.Agent ? Mathf.Max(radius * 2f, state.Agent.height * Mathf.Abs(scale.y)) : 1.35f;
            var motion = new GoldSrcWalkMotor(radius, height);
            var corners = motion.Route(npc.position, destination, 1.5f);
            if (corners == null || corners.Length == 0) yield break;
            PlayClip(state, speed > 2f ? "run" : "walk", false);
            float velocity = 0f;
            foreach (var corner in corners)
            {
                float blockedUntil = 0f;
                while (state.Npc && !state.Npc.IsDead && Vector3.Distance(npc.position, corner) > .04f)
                {
                    Vector3 direction = Vector3.ProjectOnPlane(corner - npc.position, Vector3.up);
                    if (direction.sqrMagnitude > .001f)
                        npc.rotation = Quaternion.RotateTowards(npc.rotation, Quaternion.LookRotation(direction), 330f * Time.deltaTime);
                    velocity = Mathf.MoveTowards(velocity, speed, speed * 5f * Time.deltaTime);
                    var next = Vector3.MoveTowards(npc.position, corner, velocity * Time.deltaTime);
                    if (motion.Clear(npc, npc.position, next))
                    {
                        Position(state, next);
                        blockedUntil = 0f;
                    }
                    else
                    {
                        velocity = 0f;
                        if (blockedUntil == 0f) blockedUntil = Time.time + 4f;
                        if (Time.time >= blockedUntil) yield break;
                    }
                    yield return null;
                }
            }
            state.Arrived = state.Npc && !state.Npc.IsDead;
        }

        private static void Position(Sequence state, Vector3 point)
        {
            state.Npc.transform.position = point;
            if (state.Agent && state.Agent.isActiveAndEnabled && state.Agent.isOnNavMesh)
                state.Agent.nextPosition = point;
        }

        private static void TeleportToMarker(Sequence state, Transform marker)
        {
            Position(state, marker.position);
            state.Npc.transform.rotation = Quaternion.Euler(0f, marker.rotation.eulerAngles.y, 0f);
        }

        private float PlayClip(Sequence state, string name, bool reportMissing = true)
        {
            if (state.Graph.IsValid()) state.Graph.Destroy();
            if (string.IsNullOrWhiteSpace(name) || !state.Animator) return 0f;
            var animator = state.Animator;
            var source = FindClip(state.Npc, animator, name);
            if (!source)
            {
                int stateHash = Animator.StringToHash("Base Layer." + name);
                if (animator.HasState(0, stateHash))
                {
                    animator.Play(stateHash, 0, 0f);
                    animator.Update(0f);
                    return animator.GetCurrentAnimatorStateInfo(0).length;
                }
                string missing = $"{state.Npc.name}/{name}";
                if (reportMissing && unavailableClips.Add(missing))
                    Log.Warn($"[GoldSrc] NPC animation '{missing}' is unavailable in its GPhys model.");
                return 0f;
            }
            state.Graph = PlayableGraph.Create("GoldSrc NPC sequence");
            var motion = AnimationClipPlayable.Create(state.Graph, source);
            motion.SetApplyFootIK(false);
            float duration = state.Npc is GPhys.Types.Objects.RetroZombie &&
                GPhys.Types.Objects.RetroZombie.SequenceDurations.TryGetValue(name, out float studioDuration)
                ? studioDuration : source.length;
            if (state.Npc is GPhys.Types.Objects.RetroBullsquid)
                duration = GPhys.Types.Objects.RetroBullsquid.ScriptDuration(name, duration);
            if (state.Npc is GPhys.Types.Objects.RetroISlave)
                duration = GPhys.Types.Objects.RetroISlave.ScriptDuration(name, duration);
            if (duration > 0f) motion.SetSpeed(source.length / duration);
            var target = AnimationPlayableOutput.Create(state.Graph, "NPC", animator);
            target.SetSourcePlayable(motion);
            state.Graph.Play();
            return duration;
        }

        internal static AnimationClip FindClip(GNPC npc, Animator animator, string name)
        {
            if (npc is GPhys.Types.Objects.RetroISlave)
                name = name.ToLowerInvariant() switch { "walk" => "walk1", "run" => "run1", _ => name };
            string expected = Normalize(name);
            foreach (var clip in animator.runtimeAnimatorController?.animationClips ?? Array.Empty<AnimationClip>())
                if (Normalize(clip.name) == expected) return clip;
            return GameBindings.FindScriptClip(npc, name);
        }

        private IEnumerator Speak(GoldSrcActor actor, GameObject activator, Sequence state)
        {
            var entity = actor.Entity;
            string sentence = entity.Get("sentence");
            if (sentence.Length == 0) sentence = entity.Get("m_iszSentence");
            float volume = Mathf.Clamp01(entity.Number("volume", 10f) * .1f);
            float range = entity.Number("attenuation") == 3f ? 0f : 32f;
            float refire = Mathf.Max(0f, entity.Number("refire"));
            bool once = entity.HasFlag(1);
            sentenceReadyAt[actor] = Time.time + Mathf.Max(.2f, entity.Number("duration") + refire);
            io.Fire(actor, activator ? activator : state.Npc.gameObject);
            if (!actor || actor.Removed || !running.ContainsKey(actor)) yield break;
            yield return io.Audio.PlaySentence(sentence, state.Npc.transform, volume, range, state);
            running.Remove(actor);
            if (!actor || actor.Removed) yield break;
            if (once) actor.Remove();
            else if (entity.Get("targetname").Length == 0)
                io.Schedule(Mathf.Max(.1f, sentenceReadyAt[actor] - Time.time), () => Run(actor, activator));
        }

        private void Complete(GoldSrcActor actor, GameObject activator, Sequence state, bool remove)
        {
            running.Remove(actor);
            Restore(state);
            if (actor && !actor.Removed)
            {
                io.Fire(actor, activator ? activator : state.Npc ? state.Npc.gameObject : null);
                if (remove) actor.Remove();
            }
        }

        internal void Cancel(GoldSrcActor actor)
        {
            if (!running.Remove(actor, out var state)) return;
            if (state.Routine != null) StopCoroutine(state.Routine);
            if (actor.Entity.ClassName == "scripted_sentence" && state.Npc) io.Audio.StopSentence(state.Npc.transform, state);
            Restore(state);
        }

        private void Restore(Sequence state)
        {
            if (state.Graph.IsValid()) state.Graph.Destroy();
            if (!state.OwnsNpc) return;
            occupied.Remove(state.Npc);
            if (!state.Npc) return;
            state.Npc.disableThinking = state.PreviousThinking;
            if (state.Animator) state.Animator.applyRootMotion = state.PreviousRootMotion;
            if (state.Agent)
            {
                if (state.Agent.isActiveAndEnabled && state.Agent.isOnNavMesh)
                {
                    state.Agent.Warp(state.Npc.transform.position);
                    if (state.Agent.isOnNavMesh) state.Agent.isStopped = state.PreviousStopped;
                }
                state.Agent.updatePosition = state.PreviousUpdatePosition;
                state.Agent.updateRotation = state.PreviousUpdateRotation;
            }
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            foreach (var item in running.Values) Restore(item);
            running.Clear();
            occupied.Clear();
            sentenceReadyAt.Clear();
        }

        private static string NpcName(MapEntity entity) => entity.Get("m_iszEntity").Length > 0 ? entity.Get("m_iszEntity") : entity.Get("entity");
        private static string ClipName(MapEntity entity) => entity.Get("m_iszPlay").Length > 0 ? entity.Get("m_iszPlay") : entity.Get("play");
        private static string IdleClip(MapEntity entity) => entity.Get("m_iszIdle").Length > 0 ? entity.Get("m_iszIdle") : entity.Get("idle");
        private static string Normalize(string value)
        {
            string importPrefix = value.StartsWith("bullsquid_reference_skeleton_", StringComparison.OrdinalIgnoreCase)
                ? "bullsquid_reference_skeleton_" : ".qc_skeleton_";
            int prefix = value.IndexOf(importPrefix, StringComparison.OrdinalIgnoreCase);
            if (prefix >= 0)
            {
                value = value.Substring(prefix + importPrefix.Length);
                if (value.EndsWith("Action", StringComparison.OrdinalIgnoreCase))
                    value = value.Substring(0, value.Length - "Action".Length);
            }
            return System.Text.RegularExpressions.Regex.Replace(value.ToLowerInvariant(), "[^a-z0-9]", "");
        }
    }
}
