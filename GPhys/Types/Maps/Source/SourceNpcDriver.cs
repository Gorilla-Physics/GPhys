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
using System.Reflection;
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Objects;
using GPhys.Types.Studio;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal sealed class Sequence
        {
            internal Actor Script, Subject;
            internal Coroutine Routine;
            internal Animator Animator;
            internal NavMeshAgent Agent;
            internal PlayableGraph Graph;
            internal ISourceScriptBody Body;
            internal bool HasBody => Body is UnityEngine.Object live && live;
            internal StudioAnimator Studio;
            internal Action<StudioAnimLibrary.Event> Events;
            internal float AgentSpeed, PrevCycle, StartTime;
            internal ModelMob Prop;
            internal bool Held;
            internal bool RootMotion, Stopped, CanMove, Waiting, StudioMotion, Moved, Ready, LoopAction, Begun;
        }

        private const int ScriptEventFireEvent = 1003;

        private Sequence Capture(Actor subject, Actor script = null)
        {
            var npc = subject.Npc;
            var state = new Sequence { Script = script, Subject = subject };
            state.Body = npc as ISourceScriptBody;
            state.Studio = state.HasBody ? state.Body.ScriptAnimator : null;
            if (!state.Studio)
            {
                state.Animator = npc.GetComponentInChildren<Animator>(true);
                if (state.Animator)
                {
                    state.RootMotion = state.Animator.applyRootMotion;
                    state.Animator.applyRootMotion = false;
                }
            }
            state.Agent = state.HasBody ? state.Body.ScriptAgent : npc.GetComponentInChildren<NavMeshAgent>();
            state.CanMove = state.Agent && state.Agent.isActiveAndEnabled && state.Agent.isOnNavMesh;
            if (state.CanMove && !state.HasBody)
            {
                state.Stopped = state.Agent.isStopped;
                state.AgentSpeed = state.Agent.speed;
                state.Agent.isStopped = true;
            }
            if (state.HasBody) state.Body.ScriptRelease();
            if (state.Studio && script != null)
            {
                state.Events = e =>
                {
                    if (e.id == ScriptEventFireEvent && int.TryParse(e.options?.Trim(), out int index) && index is >= 1 and <= 8)
                        Fire(script, "OnScriptEvent" + index.ToString("00"), npc.gameObject);
                };
                state.Studio.AnimEvent += state.Events;
            }
            return state;
        }

        private static void Uncapture(Sequence state)
        {
            if (state.Graph.IsValid()) state.Graph.Destroy();
            if (state.Studio && state.Events != null) state.Studio.AnimEvent -= state.Events;
            state.Events = null;
            state.StudioMotion = false;
            if (state.Held && state.HasBody) state.Body.ScriptHold(null);
            state.Held = false;
            if (state.Animator) state.Animator.applyRootMotion = state.RootMotion;
            if (state.HasBody) state.Body.ScriptRelease();
            else if (state.CanMove && state.Agent && state.Agent.isActiveAndEnabled && state.Agent.isOnNavMesh)
            {
                state.Agent.speed = state.AgentSpeed;
                state.Agent.isStopped = state.Stopped;
            }
        }

        private float PlaySequenceClip(Sequence state, string name)
        {
            if (state.Graph.IsValid()) state.Graph.Destroy();
            state.StudioMotion = false;
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0 || !state.Subject.Npc) return 0f;
            if (state.Studio)
            {
                int sequence = state.Studio.LookupSequence(name);
                if (sequence < 0) sequence = state.Studio.SelectWeightedSequence(name);
                if (sequence < 0 && !name.StartsWith("ACT_", StringComparison.OrdinalIgnoreCase))
                    sequence = state.Studio.SelectWeightedSequence("ACT_" + name.ToUpperInvariant());
                if (sequence < 0)
                {
                    WarnMissingClip(state, name);
                    return 0f;
                }
                state.Studio.SetSequence(sequence, true);
                state.Studio.PlaybackRate = 1;
                state.PrevCycle = 0;
                state.StudioMotion = true;
                if (state.HasBody) state.Body.ScriptPlaying(true);
                return state.Studio.SequenceDuration(sequence);
            }
            var animator = state.Animator;
            if (!animator) return 0f;
            var clip = GoldSrcNpcScripts.FindClip(state.Subject.Npc, animator, name);
            if (!clip)
            {
                int hash = Animator.StringToHash("Base Layer." + name);
                if (animator.runtimeAnimatorController && animator.HasState(0, hash))
                {
                    animator.Play(hash, 0, 0);
                    animator.Update(0);
                    return animator.GetCurrentAnimatorStateInfo(0).length;
                }
                WarnMissingClip(state, name);
                return 0f;
            }
            state.Graph = PlayableGraph.Create("Source NPC sequence");
            var motion = AnimationClipPlayable.Create(state.Graph, clip);
            var output = AnimationPlayableOutput.Create(state.Graph, "NPC", animator);
            output.SetSourcePlayable(motion);
            state.Graph.Play();
            return clip.length;
        }

        private void WarnMissingClip(Sequence state, string name)
        {
            string missing = state.Subject.Entity.Kind + "/" + name;
            if (missingClips.Add(missing)) Log.Warn($"[Source] map animation '{missing}' isn't on this npc, skipping it.");
        }

        private bool SequencePlaying(Sequence state) => state.StudioMotion && state.Studio && state.Studio.Sequence >= 0 &&
            !state.Studio.SequenceFinished;

        private static void StepRootMotion(Sequence state)
        {
            if (!state.StudioMotion || !state.Studio || state.Studio.Sequence < 0 || !state.Subject.Npc) return;
            float cycle = state.Studio.Cycle;
            if (cycle < state.PrevCycle)
            {
                Apply(state.PrevCycle, 1f);
                state.PrevCycle = 0f;
            }
            Apply(state.PrevCycle, cycle);
            state.PrevCycle = cycle;

            void Apply(float from, float to)
            {
                if (to <= from || !state.Studio.SequenceMovement(from, to, out var delta, out float yaw)) return;
                var pose = state.Subject.Npc.transform;
                Vector3 world = pose.rotation * delta;
                if (world.sqrMagnitude > 1e-8f)
                {
                    if (state.Agent && state.Agent.isActiveAndEnabled && state.Agent.isOnNavMesh && state.Agent.updatePosition)
                        state.Agent.Move(world);
                    else pose.position += world;
                    state.Moved = true;
                }
                if (Mathf.Abs(yaw) > 1e-4f)
                {
                    float next = pose.eulerAngles.y + yaw;
                    if (state.HasBody) state.Body.ScriptSetYaw(next);
                    else pose.rotation = Quaternion.Euler(0, next, 0);
                }
            }
        }

        private IEnumerator PlayAndWait(Sequence state, string name, Func<bool> alive)
        {
            float duration = PlaySequenceClip(state, name);
            if (duration <= 0f) yield break;
            float elapsed = 0f;
            while (alive())
            {
                StepRootMotion(state);
                if (state.StudioMotion ? state.Studio.SequenceFinished || state.Studio.SequenceLooped || elapsed >= duration + .25f
                    : elapsed >= duration) break;
                elapsed += Time.deltaTime;
                yield return null;
            }
            StepRootMotion(state);
        }

        private sealed class MoveResult { internal bool Reached; }

        private IEnumerator MoveNpc(Sequence state, Vector3 goal, bool run, float tolerance, float timeout, MoveResult result,
            Func<bool> alive)
        {
            result.Reached = false;
            var npc = state.Subject.Npc;
            if (!npc) yield break;
            float deadline = Time.time + timeout;
            if (state.HasBody)
            {
                if (!state.Body.ScriptMoveTo(goal, run, tolerance))
                {
                    result.Reached = Flat(goal - npc.transform.position).magnitude <= tolerance + .25f;
                    yield break;
                }
                float repath = Time.time + .5f;
                while (alive() && Time.time < deadline && state.Body.ScriptEnRoute)
                {
                    if (Time.time >= repath)
                    {
                        repath = Time.time + .5f;
                        state.Body.ScriptMoveTo(goal, run, tolerance);
                    }
                    yield return null;
                }
                if (state.HasBody) state.Body.ScriptStopMoving();
                result.Reached = alive() && Flat(goal - npc.transform.position).magnitude <= tolerance + .35f;
                yield break;
            }
            state.CanMove = state.Agent && state.Agent.isActiveAndEnabled && state.Agent.isOnNavMesh;
            if (!state.CanMove) yield break;
            var route = new NavMeshPath();
            if (!state.Agent.CalculatePath(goal, route) || route.status != NavMeshPathStatus.PathComplete ||
                !SourceGroundRoute.Allows(npc, state.Agent.nextPosition, route) || !state.Agent.SetPath(route)) yield break;
            state.Agent.speed = run ? 3.5f : 1.5f;
            state.Agent.isStopped = false;
            PlaySequenceClip(state, run ? "run" : "walk");
            while (alive() && state.Agent && state.Agent.isOnNavMesh && Time.time < deadline && (state.Agent.pathPending ||
                state.Agent.remainingDistance > Mathf.Max(tolerance, state.Agent.stoppingDistance)))
            {
                if (!NodeLinkAllows(npc, state.Agent.nextPosition, state.Agent.steeringTarget, false)) break;
                yield return null;
            }
            if (!state.Agent || !state.Agent.isOnNavMesh) yield break;
            state.Agent.isStopped = true;
            state.Agent.speed = state.AgentSpeed;
            result.Reached = alive() && state.Agent.pathStatus == NavMeshPathStatus.PathComplete && Time.time < deadline &&
                state.Agent.remainingDistance <= Mathf.Max(tolerance, state.Agent.stoppingDistance);
            if (state.Graph.IsValid()) state.Graph.Destroy();
        }

        private IEnumerator TurnNpc(Sequence state, float yaw, Func<bool> alive, float speed = 270f)
        {
            var npc = state.Subject.Npc;
            while (alive() && npc && Mathf.Abs(Mathf.DeltaAngle(npc.transform.eulerAngles.y, yaw)) > 1f)
            {
                float next = Mathf.MoveTowardsAngle(npc.transform.eulerAngles.y, yaw, speed * Time.deltaTime);
                if (state.HasBody) state.Body.ScriptSetYaw(next);
                else npc.transform.rotation = Quaternion.Euler(0, next, 0);
                yield return null;
            }
            if (alive() && npc)
            {
                if (state.HasBody) state.Body.ScriptSetYaw(yaw);
                else npc.transform.rotation = Quaternion.Euler(0, yaw, 0);
            }
        }

        private static float YawTowards(Transform from, Vector3 point)
        {
            Vector3 d = Flat(point - from.position);
            return d.sqrMagnitude < 1e-4f ? from.eulerAngles.y : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private static readonly Dictionary<Type, FieldInfo> enemyFields = new();
        private static readonly string[] enemyNames = { "enemy", "currentTarget", "m_hEnemy", "target", "m_hTarget" };

        internal static Transform EnemyOf(GNPC npc)
        {
            if (!npc) return null;
            if (npc is ISourceScriptBody body && body.ScriptEnemy) return body.ScriptEnemy;
            var type = npc.GetType();
            if (!enemyFields.TryGetValue(type, out var field))
            {
                for (var t = type; t != null && field == null && t != typeof(MonoBehaviour); t = t.BaseType)
                    foreach (string name in enemyNames)
                    {
                        var candidate = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic |
                            BindingFlags.DeclaredOnly);
                        if (candidate != null && candidate.FieldType == typeof(Transform)) { field = candidate; break; }
                    }
                enemyFields[type] = field;
            }
            try { return field?.GetValue(npc) as Transform; }
            catch (Exception e) { Log.Chatty($"[Source] couldn't read the enemy off {type.Name}: {e.Message}"); return null; }
        }
    }
}
