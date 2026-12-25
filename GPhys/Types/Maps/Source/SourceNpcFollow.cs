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
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private readonly struct FollowFormation
        {
            internal readonly float RangeMin, RangeMax, Tolerance, WalkTolerance, ZRange;
            internal readonly bool RequireLos;

            internal FollowFormation(float rangeMin, float rangeMax, float tolerance, float walkTolerance, float zRange, bool requireLos = false)
            {
                RangeMin = rangeMin;
                RangeMax = rangeMax;
                Tolerance = tolerance;
                WalkTolerance = walkTolerance;
                ZRange = zRange;
                RequireLos = requireLos;
            }

            internal float StopRange(int slot) => Mathf.Max(Tolerance, Mathf.Lerp(RangeMin, RangeMax, (slot & 1) * .5f));

            internal float ZLimit(float distance, float range)
            {
                if (ZRange >= 0f) return ZRange;
                // ai_behavior_follow.cpp:544: default z tolerance is hull height and grows to twice that as xy distance goes to zero.
                return Mathf.Lerp(144f, 72f, Mathf.Clamp01(2f * distance / Mathf.Max(range, 1f)));
            }
        }

        private sealed class FollowGoal
        {
            internal bool Active;
            internal readonly List<Actor> Members = new();
            internal readonly HashSet<Actor> PlayerSquad = new();
        }

        // HL2: ai_behavior_follow.cpp:2179 slot fields, :2228 formation slots, :2528 g_AI_Formations order and flags.
        private static readonly FollowFormation[] FollowFormations =
        {
            new(96, 120, 128, 190, -1), new(120, 240, 128, 190, -1), new(150, 250, 128, 190, -1),
            new(13 * 1.415f, 13 * 1.415f, 48, 12, -1), new(0, 0, 48, 12, -1), new(156, 156, 128, 190, -1),
            new(120, 160, 128, 190, 256, true), new(48, 64, 60, 0, 1000), new(120, 160, 128, 190, 256, true)
        };

        private readonly Dictionary<Actor, FollowGoal> followGoals = new();

        private bool FollowGoalInput(Actor goal, string input, GameObject activator)
        {
            switch (input)
            {
                case "activate": ActivateFollow(goal, activator); return true;
                case "deactivate": DeactivateFollow(goal); return true;
                case "updateactors": UpdateFollowActors(goal); return true;
                default: return false;
            }
        }

        private FollowGoal FollowState(Actor goal)
        {
            if (!followGoals.TryGetValue(goal, out var state)) followGoals[goal] = state = new FollowGoal();
            return state;
        }

        private void ActivateFollow(Actor goal, GameObject activator)
        {
            goal.Enabled = true;
            var state = FollowState(goal);
            if (state.Active) return;
            UpdateFollowActors(goal);
            state.Active = true;
            foreach (var member in state.Members.ToArray()) EnableFollowMember(goal, state, member);
        }

        private void DeactivateFollow(Actor goal)
        {
            goal.Enabled = false;
            if (!followGoals.TryGetValue(goal, out var state) || !state.Active) return;
            UpdateFollowActors(goal);
            state.Active = false;
            foreach (var member in state.Members.ToArray()) DisableFollowMember(goal, state, member);
            state.Members.Clear();
        }

        private void RemoveFollowGoal(Actor goal)
        {
            if (!followGoals.TryGetValue(goal, out var state)) return;
            if (state.Active) DeactivateFollow(goal);
            followGoals.Remove(goal);
        }

        private void UpdateFollowActors(Actor goal)
        {
            var state = FollowState(goal);
            var current = GoalActors(goal).ToList();
            foreach (var old in state.Members.ToArray())
            {
                if (current.Contains(old)) continue;
                state.Members.Remove(old);
                if (state.Active) DisableFollowMember(goal, state, old);
            }
            foreach (var member in current)
            {
                if (state.Members.Contains(member)) continue;
                state.Members.Add(member);
                if (state.Active) EnableFollowMember(goal, state, member);
            }
        }

        private void RefreshFollowGoals()
        {
            foreach (var pair in followGoals.ToArray())
                if (pair.Value.Active && pair.Key.Enabled && !pair.Key.Removed) UpdateFollowActors(pair.Key);
        }

        private void EnableFollowMember(Actor goal, FollowGoal state, Actor member)
        {
            if (!member.Npc || member.Npc.IsDead || member.Removed || reservedNpcs.ContainsKey(member)) return;
            Transform leader = FollowLeader(goal, member);
            if (!leader) return;
            if (leader == GNPC.GlobalGorillaTransform && SourceGameHooks.IsCompanion(member.Npc))
            {
                SourceGameHooks.JoinPlayerSquad(member.Npc);
                if (SourceGameHooks.InPlayerSquad(member.Npc))
                {
                    state.PlayerSquad.Add(member);
                    return;
                }
            }
            StartGoal(member, "follow", goal, 0, (run, alive) =>
            {
                run.Resume = current => FollowRoutine(current, goal, state, member, () => member.Npc && !member.Npc.IsDead &&
                    goals.TryGetValue(member, out var g) && g.Source == goal);
                return FollowRoutine(run, goal, state, member, alive);
            });
        }

        private void DisableFollowMember(Actor goal, FollowGoal state, Actor member)
        {
            if (state.PlayerSquad.Remove(member) && member.Npc) SourceGameHooks.LeavePlayerSquad(member.Npc);
            if (goals.TryGetValue(member, out var run) && run.Source == goal) StopGoal(member, false);
        }

        private Transform FollowLeader(Actor goal, Actor member)
        {
            string leaderName = goal.Entity.Keys.Get("Goal");
            var player = GNPC.GlobalGorillaTransform;
            if (leaderName.Equals("!player", StringComparison.OrdinalIgnoreCase)) return player;
            var leader = leaderName.Length != 0 ? Find(leaderName) : null;
            if (leader != null)
            {
                if (leader.Entity.Kind.StartsWith("npc_", StringComparison.Ordinal))
                    return leader.Npc && !leader.Npc.IsDead ? leader.Npc.transform : null;
                return leader.Npc ? leader.Npc.transform : leader.Object ? leader.Object.transform : null;
            }
            // No goal entity: single player fallback to a player the actor likes, ai_behavior_follow.cpp:2130.
            return player && member.Npc && member.Npc.SourceMapCanTarget?.Invoke(player) == false ? player : null;
        }

        private static bool FollowThreatened(Actor member)
        {
            var enemy = EnemyOf(member.Npc);
            return enemy && member.Npc.SourceMapCanTarget?.Invoke(enemy) != false;
        }

        private IEnumerator FollowRoutine(GoalRun run, Actor goal, FollowGoal state, Actor member, Func<bool> alive)
        {
            var formation = FollowFormations[Mathf.Clamp((int)goal.Entity.Keys.Number("Formation"), 0, FollowFormations.Length - 1)];
            var body = member.Npc as ISourceScriptBody;
            bool scripted = false;
            float nextPath = 0f;
            while (alive() && goal.Enabled && !goal.Removed)
            {
                if (!member.Npc || member.Npc.IsDead) break;
                Transform leader = FollowLeader(goal, member);
                if (!leader)
                {
                    StopFollowMove(run, ref scripted);
                    yield return new WaitForSeconds(.25f);
                    continue;
                }
                int slot = Mathf.Max(0, state.Members.IndexOf(member));
                float range = formation.StopRange(slot);
                Vector3 position = member.Npc.transform.position;
                float distance = Flat(leader.position - position).magnitude / SourceBsp.Units;
                float rise = Mathf.Abs(leader.position.y - position.y) / SourceBsp.Units;
                bool move = distance > range || rise > formation.ZLimit(distance, range) ||
                    formation.RequireLos && !EnemyOf(member.Npc) && !member.Npc.CanSee(leader);
                if (!move)
                {
                    StopFollowMove(run, ref scripted);
                    if (body != null) body.ScriptFace(leader.position);
                    yield return new WaitForSeconds(.2f);
                    continue;
                }
                bool sprint = distance > formation.WalkTolerance;
                float tolerance = Mathf.Max(formation.RangeMin * .25f, 4f) * SourceBsp.Units;
                if (body == null)
                {
                    yield return MoveNpc(run.State, leader.position, sprint, tolerance, 2.5f, new MoveResult(), alive);
                    yield return null;
                    continue;
                }
                if (Time.time >= nextPath)
                {
                    nextPath = Time.time + .25f;
                    if (body.ScriptMoveTo(leader.position, sprint, tolerance)) scripted = true;
                    else if (!body.ScriptEnRoute) scripted = false;
                }
                yield return null;
            }
            StopFollowMove(run, ref scripted);
        }

        private static void StopFollowMove(GoalRun run, ref bool scripted)
        {
            if (!scripted) return;
            scripted = false;
            if (run.State.HasBody) run.State.Body.ScriptStopMoving();
        }
    }
}
