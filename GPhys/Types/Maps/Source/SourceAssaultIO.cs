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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        // ai_behavior_assault.h:19,49,51: CUE_POINT_TOLERANCE (hammer units), ASSAULT_DIVERSION_TIME, SF_ASSAULTPOINT_CLEARONARRIVAL.
        private const float AssaultCueTolerance = 36f;
        private const float AssaultDiversionTime = 4f;
        private const uint AssaultPointClearOnArrival = 1u;

        private readonly Dictionary<Actor, long> assaultLastUsed = new();
        private readonly HashSet<Actor> assaultForcedClear = new();
        private readonly Dictionary<Actor, Actor> assaultRallyLocks = new();
        private long assaultUseOrder;

        // ai_behavior_assault.cpp:134-157 CAssaultPoint inputs: SetForceClear, SetClearOnContact and SetAllowDiversion.
        private bool AssaultPointInput(Actor actor, string input, string parameter)
        {
            switch (input)
            {
                case "setforceclear":
                    if (TryNumber(parameter, out float force) && force != 0f) assaultForcedClear.Add(actor);
                    else assaultForcedClear.Remove(actor);
                    return true;
                case "setclearoncontact":
                    actor.Entity.Keys["clearoncontact"] = TryNumber(parameter, out float contact) && contact != 0f ? "1" : "0";
                    return true;
                case "setallowdiversion":
                    actor.Entity.Keys["allowdiversion"] = TryNumber(parameter, out float divert) && divert != 0f ? "1" : "0";
                    return true;
            }
            return false;
        }

        // ai_behavior_assault.cpp:1520-1602 CAI_AssaultGoal inputs: Activate, BeginAssault and Deactivate.
        private bool AssaultGoalInput(Actor goal, string input)
        {
            switch (input)
            {
                case "activate": ActivateAssault(goal); return true;
                case "beginassault":
                    // InputBeginAssault sends CUE_ENTITY_INPUT, which only answers AssaultCue 1 (CUE_ENTITY_INPUT).
                    if ((int)goal.Entity.Keys.Number("AssaultCue") == 1) goal.Value = 1f;
                    return true;
                case "deactivate": goal.Enabled = false; StopGoals(goal); return true;
            }
            return false;
        }

        // ai_behavior_assault.cpp:1523 EnableGoal and :1060 SetParameters: rally selection, cue state and one assault run per actor.
        private void ActivateAssault(Actor goal)
        {
            var keys = goal.Entity.Keys;
            goal.Enabled = true;
            int cue = (int)keys.Number("AssaultCue");
            goal.Value = cue == 3 ? 1f : 0f;
            int method = (int)keys.Number("RallySelectMethod");
            foreach (var npc in GoalActors(goal).ToArray())
            {
                StopGoal(npc, false);
                DiscardSuspended(run => run.Npc == npc);
                var rally = PickRally(goal, npc, method);
                if (rally == null) continue;
                var ownedRally = rally;
                var subject = npc;
                Actor point = SelectAssaultPoint(rally.Entity.Keys.Get("assaultpoint"), npc.Npc);
                if (point == null)
                {
                    UnlockAssaultRally(npc, ownedRally);
                    continue;
                }
                Actor nextRally = rally;
                IEnumerator Assault(GoalRun run, Func<bool> alive)
                {
                    var move = new MoveResult();
                    run.Rally = ownedRally;
                    run.Point = point;
                    if (nextRally != null)
                    {
                        yield return MoveNpc(run.State, nextRally.Object.transform.position, nextRally.Entity.Keys.Number("urgent") != 0, AssaultCueTolerance * SourceBsp.Units, 60f, move, alive);
                        if (!alive()) yield break;
                        yield return TurnNpc(run.State, nextRally.Object.transform.eulerAngles.y, alive);
                        if (!alive()) yield break;
                        Fire(nextRally, "OnArrival", subject.Npc.gameObject);
                        string sequence = nextRally.Entity.Keys.Get("rallysequence");
                        while (alive() && goal.Value == 0 && !goal.Removed)
                        {
                            if (sequence.Length > 0 && !SequencePlaying(run.State)) PlaySequenceClip(run.State, sequence);
                            if (cue == 2 && PlayerNear(subject, 512f)) goal.Value = 1;
                            yield return null;
                        }
                        float delayUntil = Time.time + Mathf.Max(0f, nextRally.Entity.Keys.Number("assaultdelay"));
                        while (alive() && Time.time < delayUntil && !AssaultClears(point, subject)) yield return null;
                        if (!alive()) yield break;
                        nextRally = null;
                    }
                    while (alive() && point != null && !point.Removed)
                    {
                        // CRallyPoint::IsExclusive: a chain with a never-timeout point holds its rally until the chain ends.
                        if (!AssaultRallyExclusive(ownedRally)) UnlockAssaultRally(subject, ownedRally);
                        run.Point = point;
                        run.Hit = false;
                        run.Near = false;
                        float tolerance = Mathf.Max(0f, point.Entity.Keys.Number("assaulttolerance", AssaultCueTolerance)) * SourceBsp.Units;
                        var step = MoveNpc(run.State, point.Object.transform.position, point.Entity.Keys.Number("urgent") != 0, tolerance, 60f, move, alive);
                        while (step.MoveNext())
                        {
                            if (!alive() || AssaultClears(point, subject)) break;
                            yield return step.Current;
                        }
                        if (!alive()) yield break;
                        // TASK_WAIT_FOR_MOVEMENT clears on contact or input before OnHitAssaultPoint; the frame also keeps a zero-timeout chain from spinning.
                        yield return null;
                        if (!alive()) yield break;
                        if (!AssaultClears(point, subject))
                        {
                            run.Hit = true;
                            run.Near = !AssaultDrifted(point, subject);
                            Fire(point, "OnArrival", subject.Npc.gameObject);
                            bool repath = false;
                            if (!point.Entity.HasFlag(AssaultPointClearOnArrival))
                            {
                                bool never = point.Entity.Keys.Number("nevertimeout") != 0;
                                string nextName = point.Entity.Keys.Get("nextassaultpoint");
                                float clearAt = Time.time + Mathf.Max(0f, point.Entity.Keys.Number("assaulttimeout"));
                                while (alive() && !AssaultClears(point, subject) && (never || Time.time < clearAt))
                                {
                                    if (run.Near && AssaultDrifted(point, subject)) { repath = true; break; }
                                    yield return null;
                                }
                                if (!alive()) yield break;
                                // TASK_ANNOUNCE_CLEAR: a never-timeout final point is never cleared.
                                if (!repath && never && nextName.Length == 0)
                                {
                                    while (alive() && !point.Removed)
                                    {
                                        if (run.Near && AssaultDrifted(point, subject)) { repath = true; break; }
                                        yield return null;
                                    }
                                    if (!alive()) yield break;
                                }
                            }
                            // ai_behavior_assault.cpp:1405: someone moved the NPC away from the hit point, so walk back without clearing it.
                            if (repath)
                            {
                                run.Hit = false;
                                run.Near = false;
                                continue;
                            }
                        }
                        if (!alive()) yield break;
                        var next = ClearAssaultPoint(point, subject.Npc, out bool ended);
                        if (ended)
                        {
                            UnlockAssaultRally(subject, ownedRally);
                            Fire(point, "OnAssaultClear", subject.Npc.gameObject, caller: subject.Npc.gameObject);
                            yield break;
                        }
                        if (next == null) yield break;
                        point = next;
                        run.Point = point;
                        run.Hit = false;
                    }
                }
                if (!StartGoal(npc, "assault", goal, 0, (run, alive) =>
                {
                    run.Resume = current => Assault(current, () => subject.Npc && !subject.Npc.IsDead && goals.TryGetValue(subject, out var g) && g.Source == goal);
                    return Assault(run, alive);
                })) UnlockAssaultRally(npc, ownedRally);
            }
        }

        // ai_behavior_assault.cpp:249-310 FindAssaultPoint: clear same-named points, ignore the most recently used one and pick at random.
        private Actor SelectAssaultPoint(string name, GNPC npc)
        {
            var point = FindAssaultPoint(name, npc);
            if (point != null) assaultLastUsed[point] = ++assaultUseOrder;
            return point;
        }

        private Actor FindAssaultPoint(string name, GNPC npc)
        {
            if (name.Length == 0) return null;
            var points = actors.Where(actor => !actor.Removed && actor.Object && actor.Entity.Kind == "assault_assaultpoint" &&
                Match(name, actor.Entity.Keys.Get("targetname"))).ToList();
            if (points.Count <= 1) return points.FirstOrDefault();
            var clear = points.Where(point => AssaultHullFits(point, npc)).ToList();
            if (clear.Count == 1) return clear[0];
            if (clear.Count == 0) return points[UnityEngine.Random.Range(0, points.Count)];
            int recent = 0;
            long used = 0;
            for (int i = 0; i < clear.Count; i++)
                if (assaultLastUsed.TryGetValue(clear[i], out long stamp) && stamp > used) { used = stamp; recent = i; }
            clear.RemoveAt(recent);
            return clear[UnityEngine.Random.Range(0, clear.Count)];
        }

        private bool AssaultHullFits(Actor point, GNPC npc)
        {
            Vector3 origin = point.Object.transform.position;
            Vector3 mins = npc ? npc.GetHullMins() : new Vector3(-.5f, 0f, -.5f);
            Vector3 maxs = npc ? npc.GetHullMaxs() : new Vector3(.5f, 1f, .5f);
            Vector3 size = new(Mathf.Max(.1f, Mathf.Abs(maxs.x - mins.x)), Mathf.Max(.1f, Mathf.Abs(maxs.y - mins.y)), Mathf.Max(.1f, Mathf.Abs(maxs.z - mins.z)));
            Vector3 center = origin + (mins + maxs) * .5f;
            var hits = Physics.OverlapBox(center, size * .49f, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            foreach (var hit in hits)
            {
                if (!hit || npc && hit.transform.IsChildOf(npc.transform)) continue;
                return false;
            }
            return true;
        }

        // ai_behavior_assault.cpp:325-380 ClearAssaultPoint: advance to nextassaultpoint, or end the assault when no next name is set.
        private Actor ClearAssaultPoint(Actor point, GNPC npc, out bool ended)
        {
            ended = false;
            string next = point.Entity.Keys.Get("nextassaultpoint");
            if (next.Length > 0) return SelectAssaultPoint(next, npc);
            ended = true;
            return null;
        }

        // ai_behavior_assault.cpp:633,700: TASK_WAIT_ASSAULT_DELAY and TASK_WAIT_FOR_MOVEMENT clear on SetForceClear or clear-on-contact with a seen enemy.
        private bool AssaultClears(Actor point, Actor npc) =>
            assaultForcedClear.Contains(point) || point.Entity.Keys.Number("clearoncontact") != 0 && AssaultSeesEnemy(npc);

        private static bool AssaultSeesEnemy(Actor npc)
        {
            var enemy = EnemyOf(npc.Npc);
            return enemy && npc.Npc.CanSee(enemy);
        }

        // ai_behavior_assault.cpp:1405-1415: another behavior can move a parked NPC away; past CUE_POINT_TOLERANCE (36 HU) the hit flag clears.
        private static bool AssaultDrifted(Actor point, Actor npc)
        {
            if (!point.Object || !npc.Npc) return false;
            float limit = AssaultCueTolerance * SourceBsp.Units;
            return Flat(point.Object.transform.position - npc.Npc.transform.position).sqrMagnitude > limit * limit;
        }

        // ai_behavior_assault.cpp:76-126 CRallyPoint::IsExclusive: any never-timeout point in the chain locks the rally for this NPC.
        private bool AssaultRallyExclusive(Actor rally)
        {
            if (rally == null) return false;
            var first = AssaultPointNamed(rally.Entity.Keys.Get("assaultpoint"));
            var point = first;
            for (int guard = 0; point != null && guard <= actors.Count; guard++)
            {
                if (point.Entity.Keys.Number("nevertimeout") != 0) return true;
                string next = point.Entity.Keys.Get("nextassaultpoint");
                if (next.Length == 0) break;
                point = AssaultPointNamed(next);
                if (point == first) break;
            }
            return false;
        }

        private Actor AssaultPointNamed(string name) => name.Length == 0 ? null : actors.FirstOrDefault(actor => !actor.Removed &&
            actor.Entity.Kind == "assault_assaultpoint" && string.Equals(actor.Entity.Keys.Get("targetname"), name, StringComparison.OrdinalIgnoreCase));

        // ai_behavior_assault.cpp:956-1010 SetParameters: locked rally points are skipped; default picks priority then distance, random picks any free point.
        private Actor PickRally(Actor goal, Actor npc, int method)
        {
            if (method is not (0 or 1)) return null;
            string name = goal.Entity.Keys.Get("rallypoint");
            var points = actors.Where(point => !point.Removed && point.Entity.Kind == "assault_rallypoint" && point.Object &&
                Match(name, point.Entity.Keys.Get("targetname")) && AssaultRallyAvailable(point, npc)).ToList();
            if (points.Count == 0) return null;
            var rally = method == 1
                ? points[UnityEngine.Random.Range(0, points.Count)]
                : points.OrderByDescending(point => point.Entity.Keys.Number("priority"))
                    .ThenBy(point => (point.Object.transform.position - npc.Npc.transform.position).sqrMagnitude).First();
            assaultRallyLocks[rally] = npc;
            return rally;
        }

        private bool AssaultRallyAvailable(Actor rally, Actor npc)
        {
            if (!assaultRallyLocks.TryGetValue(rally, out var owner)) return true;
            if (owner == npc) return true;
            if (owner.Npc && !owner.Npc.IsDead && !owner.Removed) return false;
            assaultRallyLocks.Remove(rally);
            return true;
        }

        private void UnlockAssaultRally(Actor npc, Actor rally)
        {
            if (rally != null && assaultRallyLocks.TryGetValue(rally, out var owner) && owner == npc) assaultRallyLocks.Remove(rally);
        }

        private void DiscardSuspended(Func<GoalRun, bool> match)
        {
            for (int i = suspendedGoals.Count - 1; i >= 0; i--)
            {
                var run = suspendedGoals[i];
                if (!match(run)) continue;
                if (run.Kind == "assault") UnlockAssaultRally(run.Npc, run.Rally);
                suspendedGoals.RemoveAt(i);
            }
        }

        // ai_behavior_assault.cpp:1312 IsAllowedToDivert: allowdiversion, optional radius around a hit point and an enemy seen in the last 4 seconds.
        private bool AssaultDiverts(GoalRun run, Actor npc)
        {
            var point = run.Point;
            if (point == null || point.Removed || !point.Object) return false;
            var enemy = EnemyOf(npc.Npc);
            if (!enemy) return false;
            if (point.Entity.Keys.Number("allowdiversion") == 0) return false;
            float radius = Mathf.Max(0f, point.Entity.Keys.Number("allowdiversionradius")) * SourceBsp.Units;
            return radius <= 0f || run.Hit && (enemy.position - point.Object.transform.position).sqrMagnitude <= radius * radius;
        }

        private static bool PlayerNear(Actor npc, float units)
        {
            var player = GNPC.GlobalGorillaTransform;
            float range = units * SourceBsp.Units;
            return player && npc.Npc && (player.position - npc.Npc.transform.position).sqrMagnitude <= range * range;
        }

        private IEnumerable<Actor> GoalActors(Actor goal)
        {
            string name = goal.Entity.Keys.Get("Actor");
            if (name.Length == 0) yield break;
            int search = (int)goal.Entity.Keys.Number("SearchType");
            foreach (var npc in mapNpcs.ToArray())
            {
                if (!npc.Npc || npc.Npc.IsDead || npc.Removed) continue;
                string target = npc.Entity.Keys.Get("targetname");
                bool hit = search == 1
                    ? Match(name, npc.Entity.Kind)
                    : name[0] != '!' && target.Length > 0 && Match(name, target);
                if (hit) yield return npc;
            }
        }
    }
}
