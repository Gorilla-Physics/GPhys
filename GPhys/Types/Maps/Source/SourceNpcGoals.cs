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
using System.Reflection;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private sealed class GoalRun
        {
            internal Actor Npc, Source;
            internal string Kind;
            internal Sequence State;
            internal Coroutine Routine;
            internal int Interrupt;
            internal Func<GoalRun, IEnumerator> Resume;
            internal float ResumeAfter;
            internal Actor Point, Rally;
            internal bool Hit, Near;
        }

        private readonly Dictionary<Actor, GoalRun> goals = new();
        private readonly List<GoalRun> suspendedGoals = new();
        private readonly List<Rule> rules = new();
        private readonly Dictionary<string, Squad> mapSquads = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<Actor> conditionEntities = new();
        private readonly Dictionary<Actor, List<(Actor Actor, float Timer, float Timeout)>> conditionElements = new();


        private void BindNpcGoals(Actor actor)
        {
            var keys = actor.Entity.Keys;
            // 4 and 5 are "nap when nobody's around", they spawn wide awake.
            actor.Sleep = (int)keys.Number("sleepstate") is >= 1 and <= 3 and var sleep ? sleep : 0;
            actor.LastHealth = actor.Npc.CurrentHealth;
            if (actor.Sleep > 0) Fire(actor, "OnSleep", actor.Npc.gameObject);
            string squad = keys.Get("squadname");
            if (squad.Length > 0) SetMapSquad(actor, squad);
            string relationships = keys.Get("Relationship");
            if (relationships.Length > 0) AddRelationshipString(actor, relationships);
            if (actor.Entity.Kind is "npc_helicopter" or "npc_combinegunship" or "npc_combinedropship")
                EnsurePath(actor);
            FollowMapPath(actor, Find(keys.Get("target")), false);
        }

        private void SetMapSquad(Actor actor, string name)
        {
            var npc = actor.Npc;
            if (!npc || SourceGameHooks.IsCompanion(npc)) return;
            if (!mapSquads.TryGetValue(name, out var squad) || squad.Leader?.NPC == null || squad.Leader.NPC.IsDead)
            {
                squad = SourceGameHooks.CreateScriptedSquad(npc);
                mapSquads[name] = squad;
            }
            else if (!squad.Contains(npc)) npc.JoinSquad(squad);
        }

        private bool StartGoal(Actor npc, string kind, Actor source, int interrupt, Func<GoalRun, Func<bool>, IEnumerator> body)
        {
            if (!npc.Npc || npc.Npc.IsDead || reservedNpcs.ContainsKey(npc)) return false;
            StopGoal(npc, false);
            DiscardSuspended(run => run.Npc == npc);
            var run = new GoalRun { Npc = npc, Kind = kind, Source = source, Interrupt = interrupt };
            run.State = Capture(npc);
            goals[npc] = run;
            npc.Sleep = 0;
            RefreshNpc(npc);
            bool Alive() => npc.Npc && !npc.Npc.IsDead && !npc.Removed && goals.TryGetValue(npc, out var current) && current == run;
            run.Routine = StartCoroutine(RunGoal(run, body(run, Alive), Alive));
            return true;
        }

        private IEnumerator RunGoal(GoalRun run, IEnumerator body, Func<bool> alive)
        {
            yield return body;
            if (alive()) StopGoal(run.Npc, false);
        }

        private void StopGoal(Actor npc, bool suspend)
        {
            if (!goals.TryGetValue(npc, out var run)) return;
            goals.Remove(npc);
            if (run.Routine != null) StopCoroutine(run.Routine);
            Uncapture(run.State);
            if (run.Kind == "assault" && !suspend) UnlockAssaultRally(run.Npc, run.Rally);
            if (suspend && run.Resume != null)
            {
                run.ResumeAfter = Time.time + (run.Kind == "assault" ? AssaultDiversionTime : 3f);
                suspendedGoals.Add(run);
            }
            RefreshNpc(npc);
        }

        private void StopGoals(Actor source)
        {
            foreach (var run in goals.Values.Where(run => run.Source == source).ToArray()) StopGoal(run.Npc, false);
            DiscardSuspended(run => run.Source == source);
        }

        private void UpdateGoals()
        {
            foreach (var run in goals.Values.ToArray())
            {
                var npc = run.Npc;
                if (!npc.Npc || npc.Npc.IsDead) { StopGoal(npc, false); continue; }
                bool hurt = npc.Npc.CurrentHealth < npc.LastHealth - .01f;
                bool threat = run.Interrupt == 0 && (PlayerThreatens(npc) || run.Kind == "follow" && FollowThreatened(npc) ||
                    run.Kind == "assault" && AssaultDiverts(run, npc));
                if (hurt && run.Interrupt <= 1 || threat) StopGoal(npc, true);
            }
            for (int i = suspendedGoals.Count - 1; i >= 0; i--)
            {
                var run = suspendedGoals[i];
                var npc = run.Npc;
                if (!npc.Npc || npc.Npc.IsDead || npc.Removed || run.Source is { Removed: true })
                {
                    if (run.Kind == "assault") UnlockAssaultRally(run.Npc, run.Rally);
                    suspendedGoals.RemoveAt(i);
                    continue;
                }
                if (EnemyOf(npc.Npc) || PlayerThreatens(npc))
                {
                    run.ResumeAfter = Time.time + (run.Kind == "assault" ? AssaultDiversionTime : 3f);
                    continue;
                }
                if (Time.time < run.ResumeAfter || reservedNpcs.ContainsKey(npc) || goals.ContainsKey(npc)) continue;
                suspendedGoals.RemoveAt(i);
                var resume = run.Resume;
                var point = run.Point;
                var rally = run.Rally;
                bool hit = run.Hit, near = run.Near;
                StartGoal(npc, run.Kind, run.Source, run.Interrupt, (next, alive) =>
                {
                    next.Resume = resume;
                    next.Point = point;
                    next.Rally = rally;
                    next.Hit = hit;
                    next.Near = near;
                    return resume(next);
                });
            }
        }

        private bool PlayerThreatens(Actor npc)
        {
            var player = GNPC.GlobalGorillaTransform;
            if (!player || !npc.Npc || npc.Npc.SourceMapCanTarget?.Invoke(player) != true || SourceGameHooks.NoTarget) return false;
            if ((player.position - npc.Npc.transform.position).sqrMagnitude > 40f * 40f) return false;
            return npc.Npc.CanSee(player);
        }

        private void StartSchedule(Actor schedule, GameObject activator)
        {
            var keys = schedule.Entity.Keys;
            if (schedule.Value != 0 && !schedule.Entity.HasFlag(4)) return;
            StartCoroutine(ScheduleThink(schedule, activator));
        }

        private IEnumerator ScheduleThink(Actor schedule, GameObject activator)
        {
            var keys = schedule.Entity.Keys;
            while (!schedule.Removed && schedule.Object)
            {
                var targets = ScheduleTargets(schedule, activator);
                if (targets.Count > 0)
                {
                    schedule.Value = 1;
                    foreach (var npc in targets) RunSchedule(schedule, npc, activator);
                    yield break;
                }
                yield return new WaitForSeconds(1f);
            }
        }

        private List<Actor> ScheduleTargets(Actor schedule, GameObject activator)
        {
            var keys = schedule.Entity.Keys;
            string selector = keys.Get("m_iszEntity");
            float radius = keys.Number("m_flRadius") * SourceBsp.Units;
            Vector3 origin = schedule.Object.transform.position;
            var found = mapNpcs.Where(candidate => candidate.Npc && !candidate.Npc.IsDead && !candidate.Removed &&
                !reservedNpcs.ContainsKey(candidate) &&
                (selector.Equals("!activator", StringComparison.OrdinalIgnoreCase)
                    ? candidate.Npc.gameObject == activator
                    : Match(selector, candidate.Entity.Keys.Get("targetname")) || Match(selector, candidate.Entity.Kind)) &&
                (radius <= 0 || (candidate.Npc.transform.position - origin).sqrMagnitude <= radius * radius)).ToList();
            return keys.Number("graball") != 0 ? found : found.Take(1).ToList();
        }

        private void RunSchedule(Actor schedule, Actor npc, GameObject activator)
        {
            var keys = schedule.Entity.Keys;
            string goalName = keys.Get("goalent");
            var goal = Find(goalName) ?? FindHint(goalName, npc.Npc.transform.position);
            if (goal == null)
            {
                Log.Chatty($"[Source] aiscripted_schedule {schedule.Entity.Keys.Get("targetname")} has no goal '{goalName}'.");
                return;
            }
            int kind = (int)keys.Number("schedule");
            int interrupt = (int)keys.Number("interruptability");
            if (kind is 3 or 6) SetEnemyOf(npc.Npc, goal.Npc ? goal.Npc.transform : goal.Object.transform);
            switch (kind)
            {
                case 1: case 2: case 6:
                    StartGoal(npc, "schedule", schedule, interrupt, (run, alive) => MoveToGoal(run, goal, kind != 1, alive));
                    break;
                case 4: case 5:
                    FollowMapPath(npc, goal, kind == 5, schedule);
                    break;
            }
        }

        private IEnumerator MoveToGoal(GoalRun run, Actor goal, bool sprint, Func<bool> alive)
        {
            var move = new MoveResult();
            var at = goal.Npc ? goal.Npc.transform : goal.Object.transform;
            yield return MoveNpc(run.State, at.position, sprint, .4f, 45f, move, alive);
        }

        private Actor FindHint(string group, Vector3 near)
        {
            if (group.Length == 0) return null;
            return actors.Where(hint => !hint.Removed && hint.Enabled && hint.Entity.Kind is "info_node_hint" or "info_node_air_hint" or "info_hint" &&
                    hint.Entity.Keys.Get("Group").Equals(group, StringComparison.OrdinalIgnoreCase))
                .OrderBy(hint => (hint.Object.transform.position - near).sqrMagnitude).FirstOrDefault();
        }

        private static void SetEnemyOf(GNPC npc, Transform enemy)
        {
            if (!npc || !enemy || npc.SourceMapCanTarget?.Invoke(enemy) == false) return;
            for (var type = npc.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                foreach (string name in enemyNames)
                {
                    var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                    if (field == null || field.FieldType != typeof(Transform)) continue;
                    try { field.SetValue(npc, enemy); }
                    catch (Exception e) { Log.Chatty($"[Source] couldn't hand {npc.name} an enemy: {e.Message}"); }
                    return;
                }
        }


        private void EnableConditions(Actor conditions)
        {
            var keys = conditions.Entity.Keys;
            conditions.Enabled = true;
            if (!conditionEntities.Contains(conditions)) conditionEntities.Add(conditions);
            if (!conditionElements.TryGetValue(conditions, out var list)) conditionElements[conditions] = list = new();
            string name = keys.Get("Actor");
            var found = name.Length == 0 ? new List<Actor>() : mapNpcs.Where(npc => npc.Npc && !npc.Npc.IsDead && !npc.Removed &&
                Match(name, npc.Entity.Keys.Get("targetname"))).ToList();
            if (list.Count == 0 && name.Length > 0 && found.Count == 0)
            {
                Fire(conditions, "NoValidActors", conditions.Object);
                conditions.Enabled = false;
                return;
            }
            float min = keys.Number("MinTimeout"), max = keys.Number("MaxTimeout");
            float timeout = max > 0 ? UnityEngine.Random.Range(min, max) : min;
            foreach (var npc in found)
                if (!list.Exists(element => element.Actor == npc)) list.Add((npc, -1f, timeout > 0 ? Time.time + timeout : 0f));
            if (name.Length == 0 && list.Count == 0) list.Add((null, -1f, timeout > 0 ? Time.time + timeout : 0f));
        }

        private void UpdateConditions()
        {
            foreach (var conditions in conditionEntities.ToArray())
            {
                if (conditions.Removed || !conditions.Enabled || !conditionElements.TryGetValue(conditions, out var list)) continue;
                if (Time.time < conditions.NextTick) continue;
                conditions.NextTick = Time.time + .25f;
                var keys = conditions.Entity.Keys;
                int done = 0;
                for (int i = 0; i < list.Count; i++)
                {
                    var (npc, timer, timeout) = list[i];
                    if (npc != null && (!npc.Npc || npc.Npc.IsDead || npc.Removed))
                    {
                        if (list.Count == 1) Fire(conditions, "NoValidActors", conditions.Object);
                        list.RemoveAt(i--);
                        done++;
                        continue;
                    }
                    var activator = conditions.Entity.HasFlag(1) && npc?.Npc ? npc.Npc.gameObject : conditions.Object;
                    if (keys.Number("MinTimeout") > 0 && timeout > 0 && Time.time >= timeout)
                    {
                        Fire(conditions, "OnConditionsTimeout", activator);
                        done++;
                        continue;
                    }
                    if (!EvaluateConditions(conditions, npc))
                    {
                        list[i] = (npc, -1f, timeout);
                        continue;
                    }
                    if (timer < 0) list[i] = (npc, timer = Time.time, timeout);
                    if (Time.time - timer >= keys.Number("RequiredTime"))
                    {
                        Fire(conditions, "OnConditionsSatisfied", activator);
                        done++;
                    }
                }
                if (done >= list.Count)
                {
                    conditions.Enabled = false;
                    list.Clear();
                }
            }
        }

        private bool EvaluateConditions(Actor conditions, Actor npc)
        {
            var keys = conditions.Entity.Keys;
            var player = GNPC.GlobalGorillaTransform;
            var camera = Camera.main;
            if (!player) return false;
            var target = Find(keys.Get("target"));
            Transform targetPose = target == null ? null : target.Npc ? target.Npc.transform : target.Object.transform;
            Transform actorPose = npc?.Npc ? npc.Npc.transform : null;
            int Tri(string key) => (int)keys.Number(key, 2f);
            bool TriMatch(string key, bool value) => Tri(key) == 2 || (Tri(key) == 1) == value;
            bool Proximity(string key, Transform a, Transform b)
            {
                float distance = keys.Number(key) * SourceBsp.Units;
                if (distance == 0 || !a || !b) return true;
                bool inside = (a.position - b.position).sqrMagnitude < distance * distance;
                return inside == distance > 0;
            }
            Vector3 eye = camera ? camera.transform.position : player.position;
            Vector3 look = camera ? camera.transform.forward : player.forward;
            bool Fov(string key, string coneKey, Transform viewed)
            {
                float fov = keys.Number(key, 360f);
                if (!viewed || fov >= 360) return fov >= 0;
                Vector3 to = (viewed == actorPose && npc.Npc ? npc.Npc.EyePosition() : viewed.position) - eye;
                Vector3 dir = look;
                if (keys.Number(coneKey) == 0) { to.y = 0; dir.y = 0; }
                bool inside = Vector3.Dot(dir.normalized, to.normalized) >= Mathf.Cos(Mathf.Abs(fov) * .5f * Mathf.Deg2Rad);
                return fov < 0 ? !inside : inside;
            }
            bool Los(Transform viewed, GNPC owner)
            {
                Vector3 at = owner ? owner.WorldSpaceCenter() : viewed.position;
                return !Physics.Linecast(eye, at, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                    hit.transform.IsChildOf(viewed) || hit.transform == player || hit.transform.IsChildOf(player);
            }

            if (npc?.Npc)
            {
                int state = NpcState(npc);
                if (state < 0)
                {
                    if (!(reservedNpcs.ContainsKey(npc) && Tri("ScriptStatus") == 1)) return false;
                }
                else
                {
                    int low = (int)keys.Number("MinimumState", 1) - 1, high = (int)keys.Number("MaximumState", 3) - 1;
                    if (state < low || state > high) return false;
                }
                if (!TriMatch("ActorSeePlayer", npc.Npc.CanSee(player))) return false;
            }
            if (!Proximity("PlayerActorProximity", player, actorPose)) return false;
            if (!Proximity("PlayerTargetProximity", player, targetPose)) return false;
            if (!Proximity("ActorTargetProximity", actorPose, targetPose)) return false;
            if (actorPose && !Fov("PlayerActorFOV", "PlayerActorFOVTrueCone", actorPose)) return false;
            if (targetPose && !Fov("PlayerTargetFOV", "PlayerTargetFOVTrueCone", targetPose)) return false;
            if (actorPose && !TriMatch("PlayerActorLOS", Los(actorPose, npc.Npc))) return false;
            if (targetPose && !TriMatch("PlayerTargetLOS", Los(targetPose, target.Npc))) return false;
            if (Tri("PlayerBlockingActor") == 1) return false;
            if (actorPose && !TriMatch("ActorInPVS", Los(actorPose, npc.Npc))) return false;
            if (!TriMatch("PlayerInVehicle", GPhysGorTag.isInVehicle || ViewControlActive)) return false;
            if (Tri("ActorInVehicle") == 1) return false;
            if (actorPose && targetPose && Tri("ActorSeeTarget") != 2)
            {
                bool sees = npc.Npc.CanSee(targetPose) && Vector3.Dot(actorPose.forward, Flat(targetPose.position - actorPose.position).normalized) > 0f;
                if (!TriMatch("ActorSeeTarget", sees)) return false;
            }
            return true;
        }

        private int NpcState(Actor npc)
        {
            if (reservedNpcs.ContainsKey(npc)) return -1;
            if (npc.Npc is ISourceScriptBody body) return body.ScriptState;
            return EnemyOf(npc.Npc) ? 2 : 0;
        }


        private bool GoalEntityInput(Actor actor, string input, string parameter, GameObject activator)
        {
            switch (actor.Entity.Kind)
            {
                case "aiscripted_schedule":
                    if (input == "startschedule") { StartSchedule(actor, activator); return true; }
                    if (input == "stopschedule")
                    {
                        foreach (var run in goals.Values.Where(run => run.Source == actor).ToArray()) StopGoal(run.Npc, false);
                        foreach (var npc in mapNpcs)
                            if (npc.PathSchedule == actor) npc.Path?.Clear();
                        return true;
                    }
                    return false;
                case "ai_script_conditions":
                    if (input == "enable") { EnableConditions(actor); return true; }
                    if (input == "disable") { actor.Enabled = false; return true; }
                    return false;
                case "ai_goal_assault":
                    return AssaultGoalInput(actor, input);
                case "assault_assaultpoint":
                    return AssaultPointInput(actor, input, parameter);
                case "ai_goal_follow":
                    return FollowGoalInput(actor, input, activator);
                case "ai_goal_lead": case "ai_goal_lead_weapon": case "ai_goal_standoff": case "ai_goal_actbusy":
                case "ai_goal_actbusy_queue": case "ai_goal_police": case "ai_battle_line": case "ai_changehintgroup":
                case "ai_ally_manager": case "ai_npc_eventresponsesystem": case "ai_citizen_response_system":
                    if (input is "activate" or "deactivate") actor.Enabled = input == "activate";
                    return input is "activate" or "deactivate" or "updateactors" or "forcenpctoactbusy" or "forcethisnpctoactbusy" or
                        "forcethisnpctoleave" or "moveshowqueueup" or "playerstartedblocking" or "playerstoppedblocking" or
                        "replenish" or "triggerresponseevent" or "forcetriggerresponseevent" or "forcetriggerresponseeventnocancel" or
                        "enableknockout" or "disableknockout" or "setsquad";
                case "info_node_hint": case "info_node_air_hint": case "info_hint":
                    if (input is "enablehint" or "disablehint") { actor.Enabled = input == "enablehint"; return true; }
                    return false;
            }
            return false;
        }

        private void StartGoalEntities()
        {
            foreach (var actor in actors.ToArray())
            {
                if (actor.TemplateOnly || actor.Removed) continue;
                switch (actor.Entity.Kind)
                {
                    case "ai_script_conditions":
                        if (actor.Entity.Keys.Number("StartDisabled") == 0) EnableConditions(actor);
                        else conditionEntities.Add(actor);
                        break;
                    case "ai_goal_assault": case "ai_goal_follow":
                        if (actor.Entity.Keys.Number("StartActive") != 0) StartCoroutine(ActivateLater(actor));
                        break;
                }
            }
        }

        private IEnumerator ActivateLater(Actor goal)
        {
            yield return null;
            yield return null;
            if (goal.Removed) yield break;
            if (goal.Entity.Kind == "ai_goal_assault") ActivateAssault(goal);
            else ActivateFollow(goal, goal.Object);
        }


        private void UpdateNpcSenses(Actor actor)
        {
            var npc = actor.Npc;
            var player = GNPC.GlobalGorillaTransform;
            if (actor.Sleep > 0)
            {
                float wake = actor.Entity.Keys.Number("wakeradius") * SourceBsp.Units;
                bool hurt = npc.CurrentHealth < actor.LastHealth - .01f;
                if (wake > .1f && player && (player.position - npc.transform.position).sqrMagnitude <= wake * wake ||
                    actor.Sleep == 2 && InPlayerPvs(npc.WorldSpaceCenter()) || actor.Sleep == 1 && (hurt || player && PlayerHasLos(npc)))
                    WakeNpc(actor);
            }
            actor.LastHealth = npc.CurrentHealth;
            if (!npc.canThink && !goals.ContainsKey(actor)) return;
            var enemy = EnemyOf(npc);
            bool isPlayer(Transform t) => t && player && (t == player || t.IsChildOf(player) || IsLocalPlayer(t.gameObject));
            if (enemy && enemy != actor.LastEnemy)
            {
                Fire(actor, "OnFoundEnemy", enemy.gameObject);
                if (isPlayer(enemy)) Fire(actor, "OnFoundPlayer", enemy.gameObject);
                actor.EnemyInSight = true;
            }
            else if (!enemy && actor.LastEnemy)
            {
                Fire(actor, "OnLostEnemy", actor.LastEnemy.gameObject);
                if (isPlayer(actor.LastEnemy)) Fire(actor, "OnLostPlayer", actor.LastEnemy.gameObject);
            }
            if (enemy)
            {
                bool sees = npc.CanSee(enemy);
                if (actor.EnemyInSight && !sees)
                {
                    Fire(actor, "OnLostEnemyLOS", enemy.gameObject);
                    if (isPlayer(enemy)) Fire(actor, "OnLostPlayerLOS", enemy.gameObject);
                }
                actor.EnemyInSight = sees;
            }
            actor.LastEnemy = enemy;
        }

        private bool PlayerHasLos(GNPC npc)
        {
            var camera = Camera.main;
            if (!camera || !npc) return false;
            Vector3 at = npc.WorldSpaceCenter();
            return !Physics.Linecast(camera.transform.position, at, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.transform.IsChildOf(npc.transform);
        }

        private void WakeNpc(Actor actor, bool fire = true)
        {
            if (actor.Sleep == 0) return;
            actor.Sleep = 0;
            RefreshNpc(actor);
            if (fire) Fire(actor, "OnWake", actor.Npc ? actor.Npc.gameObject : actor.Object);
            if (actor.Entity.Keys.Number("wakesquad") == 0) return;
            string squad = actor.Entity.Keys.Get("squadname");
            if (squad.Length == 0) return;
            foreach (var other in mapNpcs)
                if (other != actor && other.Sleep > 0 && other.Entity.Keys.Get("squadname").Equals(squad, StringComparison.OrdinalIgnoreCase))
                    WakeNpc(other);
        }

        private void NoteDamage(Actor actor)
        {
            var npc = actor.Npc;
            string attacker = npc.lastAttacker ?? string.Empty;
            bool byPlayer = attacker.Length == 0 || attacker.Equals("player", StringComparison.OrdinalIgnoreCase) ||
                attacker.Equals("localplayer", StringComparison.OrdinalIgnoreCase) || attacker == SourceGameHooks.LocalPlayerName;
            if (byPlayer) Fire(actor, "OnDamagedByPlayer", currentPlayer ? currentPlayer : npc.gameObject);
            if (actor.Sleep == 1) WakeNpc(actor);
        }


        private void AddRelationshipString(Actor owner, string text)
        {
            var words = text.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i + 1 < words.Length; i += 3)
            {
                int disposition = Disposition(words[i + 1]);
                if (disposition == 0) continue;
                SetRule(new Rule { Owner = owner, Only = owner, Target = words[i], Disposition = disposition });
            }
        }

        private static int Disposition(string text) => text.ToUpperInvariant() switch
        {
            "D_HT" => 1, "D_FR" => 2, "D_LI" => 3, "D_NU" => 4,
            _ => int.TryParse(text, out int value) && value is >= 1 and <= 4 ? value : 0
        };


    }
}
