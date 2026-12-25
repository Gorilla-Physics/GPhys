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
using System.Linq;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private sealed class Maker
        {
            internal Actor Actor;
            internal int MaxCount, LiveChildren, MaxLive, Pool, MaxPool, PoolRegen;
            internal float Frequency, NextSpawn, Radius, MinDistance, PoolRegenTime, NextRegen;
            internal bool Infinite, Blocked;
            internal string Destinations;
            internal readonly List<Actor> Children = new();
        }

        private const int MakerFade = 16, MakerInfinite = 32, MakerHideFromPlayer = 128, MakerAlwaysUseRadius = 256;
        private const int AntlionCloseToTarget = 1024, AntlionRandomNode = 2048;
        private readonly Dictionary<Actor, Maker> makers = new();
        private int makerSerial;

        internal static bool IsMakerKind(string kind) => kind is "npc_maker" or "npc_template_maker" or
            "npc_antlion_template_maker" or "npc_hunter_maker";

        private void StartMakers()
        {
            foreach (var actor in actors.ToArray())
                if (!actor.TemplateOnly && !actor.Removed && IsMakerKind(actor.Entity.Kind)) BindMaker(actor);
        }

        private Maker BindMaker(Actor actor)
        {
            if (makers.TryGetValue(actor, out var maker)) return maker;
            var keys = actor.Entity.Keys;
            maker = new Maker
            {
                Actor = actor,
                MaxCount = (int)keys.Number("MaxNPCCount", 1),
                MaxLive = (int)keys.Number("MaxLiveChildren", 5),
                Frequency = keys.Number("SpawnFrequency", 5),
                Radius = keys.Number(actor.Entity.Kind == "npc_antlion_template_maker" ? "spawnradius" : "radius") * SourceBsp.Units,
                MinDistance = keys.Number("MinSpawnDistance") * SourceBsp.Units,
                Destinations = keys.Get("DestinationGroup"),
                Pool = (int)keys.Number("pool_start"),
                MaxPool = (int)keys.Number("pool_max"),
                PoolRegen = (int)keys.Number("pool_regen_amount"),
                PoolRegenTime = keys.Number("pool_regen_time"),
                Infinite = keys.HasFlag(MakerInfinite)
            };
            maker.NextSpawn = Time.time + Mathf.Max(0f, maker.Frequency);
            maker.NextRegen = Time.time + maker.PoolRegenTime;
            makers[actor] = maker;
            return maker;
        }

        private void UpdateMakers()
        {
            foreach (var maker in makers.Values.ToArray())
            {
                var actor = maker.Actor;
                if (actor.Removed) { makers.Remove(actor); continue; }
                if (maker.MaxPool > 0 && maker.PoolRegenTime > 0 && Time.time >= maker.NextRegen)
                {
                    maker.NextRegen = Time.time + maker.PoolRegenTime;
                    maker.Pool = Mathf.Clamp(maker.Pool + maker.PoolRegen, 0, maker.MaxPool);
                }
                if (!actor.Enabled || maker.Frequency < 0 || Time.time < maker.NextSpawn) continue;
                maker.NextSpawn = Time.time + Mathf.Max(.1f, maker.Frequency);
                MakeNpc(maker);
            }
        }

        private bool IsDepleted(Maker maker) => !maker.Infinite && maker.MaxCount <= 0;

        private bool CanMakeNpc(Maker maker, Vector3 at, bool ignoreSolid)
        {
            if (maker.MaxLive > 0 && maker.LiveChildren >= maker.MaxLive) return false;
            if (maker.MaxPool > 0 && maker.Pool <= 0) return false;
            if (IsDepleted(maker)) return false;
            if (maker.Actor.Entity.Keys.HasFlag(MakerHideFromPlayer) && PointVisibleToPlayer(at)) return false;
            if (!ignoreSolid)
                foreach (var npc in mapNpcs)
                    if (npc.Npc && !npc.Npc.IsDead && (npc.Npc.transform.position - at).sqrMagnitude < .6f * .6f) return false;
            return true;
        }

        private static bool PointVisibleToPlayer(Vector3 at)
        {
            var camera = Camera.main;
            if (!camera) return false;
            Vector3 view = camera.WorldToViewportPoint(at + Vector3.up);
            if (view.z <= 0 || view.x < -.05f || view.x > 1.05f || view.y < -.05f || view.y > 1.05f) return false;
            return !Physics.Linecast(camera.transform.position, at + Vector3.up, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private void MakeNpc(Maker maker, bool forceRadius = false, Vector3? forced = null)
        {
            var actor = maker.Actor;
            var keys = actor.Entity.Keys;
            Vector3 at = actor.Object.transform.position;
            float yaw = actor.Object.transform.eulerAngles.y;
            Actor destination = null;
            bool radius = forceRadius || maker.Radius > 0 && keys.HasFlag(MakerAlwaysUseRadius);
            if (forced.HasValue) at = forced.Value;
            else if (actor.Entity.Kind == "npc_antlion_template_maker" && (keys.HasFlag(AntlionCloseToTarget) || keys.Get("spawngroup").Length > 0))
            {
                if (!AntlionSpawnPoint(maker, out at)) return;
            }
            else if (actor.Entity.Kind != "npc_maker" && maker.Destinations.Length > 0 && !radius)
            {
                destination = FindSpawnDestination(maker);
                if (destination == null) return;
                at = destination.Object.transform.position;
                yaw = destination.Object.transform.eulerAngles.y;
            }
            else if (radius && !PlaceInRadius(maker, at, out at)) return;
            if (!CanMakeNpc(maker, at, destination != null || radius)) return;

            var entity = MakerEntity(maker);
            if (entity == null) return;
            if (destination != null)
            {
                string rename = destination.Entity.Keys.Get("RenameNPC");
                if (rename.Length > 0) entity.Keys["targetname"] = rename;
            }
            Vector3 origin = SourceBsp.Direction(at) / SourceBsp.Units;
            entity.Keys["origin"] = FormattableString.Invariant($"{origin.x} {origin.y} {origin.z}");
            var obj = new GameObject(entity.Kind + "_maker" + (++makerSerial).ToString(CultureInfo.InvariantCulture));
            obj.transform.SetParent(transform, false);
            obj.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            var child = Add(entity, obj);
            SpawnNpc(child);
            if (!child.Npc)
            {
                Log.Chatty($"[Source] {actor.Entity.Kind} '{keys.Get("targetname")}' couldn't make a '{entity.Kind}'.");
                return;
            }
            child.Npc.transform.rotation = Quaternion.Euler(0, yaw, 0);
            maker.Children.Add(child);
            maker.LiveChildren++;
            if (!maker.Infinite) maker.MaxCount--;
            if (maker.MaxPool > 0) maker.Pool--;
            maker.Blocked = false;
            var owner = maker;
            child.Npc.OnDeath += _ => MakerDeathNotice(owner, child);
            if (destination != null)
            {
                destination.NextTick = Time.time + destination.Entity.Keys.Number("ReuseDelay", 1f);
                Fire(destination, "OnSpawnNPC", child.Npc.gameObject);
            }
            if (actor.Entity.Kind == "npc_antlion_template_maker") AntlionChildSpawned(maker, child);
            InitializeSequence(child);
            Fire(actor, "OnSpawnNPC", child.Npc.gameObject, entity.Keys.Get("targetname"));
            if (IsDepleted(maker)) Fire(actor, "OnAllSpawned", actor.Object);
        }

        private SourceBsp.Entity MakerEntity(Maker maker)
        {
            var keys = maker.Actor.Entity.Keys;
            var entity = new SourceBsp.Entity();
            if (maker.Actor.Entity.Kind == "npc_maker")
            {
                string type = keys.Get("NPCType");
                if (type.Length == 0) return null;
                entity.Keys["classname"] = type;
                entity.Keys["targetname"] = keys.Get("NPCTargetname");
                entity.Keys["squadname"] = keys.Get("NPCSquadName");
                entity.Keys["hintgroup"] = keys.Get("NPCHintGroup");
                entity.Keys["Relationship"] = keys.Get("Relationship");
                string equipment = keys.Get("additionalequipment");
                if (equipment.Length > 0 && !equipment.Equals("0", StringComparison.Ordinal)) entity.Keys["additionalequipment"] = equipment;
            }
            else
            {
                var template = targets.TryGetValue(keys.Get("TemplateName"), out var list) ? list.FirstOrDefault(found => !found.Removed) : null;
                if (template == null)
                {
                    Log.Chatty($"[Source] {maker.Actor.Entity.Kind} '{keys.Get("targetname")}' has no template '{keys.Get("TemplateName")}'.");
                    return null;
                }
                foreach (var (key, value) in template.Entity.Keys) entity.Keys[key] = value;
                foreach (var output in template.Entity.Outputs) entity.Outputs.Add(output);
                int flags = (int)entity.Keys.Number("spawnflags") & ~2048;
                entity.Keys["spawnflags"] = flags.ToString(CultureInfo.InvariantCulture);
            }
            if (keys.HasFlag(MakerFade) || maker.Infinite)
                entity.Keys["spawnflags"] = ((int)entity.Keys.Number("spawnflags") | 512).ToString(CultureInfo.InvariantCulture);
            return entity;
        }

        private void MakerDeathNotice(Maker maker, Actor child)
        {
            if (!maker.Children.Remove(child)) return;
            maker.LiveChildren--;
            if (maker.LiveChildren > 0) return;
            Fire(maker.Actor, "OnAllLiveChildrenDead", maker.Actor.Object);
            if (IsDepleted(maker) || maker.MaxPool > 0 && maker.Pool == 0) Fire(maker.Actor, "OnAllSpawnedDead", maker.Actor.Object);
        }

        private Actor FindSpawnDestination(Maker maker)
        {
            var keys = maker.Actor.Entity.Keys;
            var player = GNPC.GlobalGorillaTransform;
            int visibility = (int)keys.Number("CriterionVisibility", 2), distance = (int)keys.Number("CriterionDistance", 2);
            var candidates = actors.Where(point => !point.Removed && point.Entity.Kind == "info_npc_spawn_destination" &&
                Match(maker.Destinations, point.Entity.Keys.Get("targetname")) && Time.time >= point.NextTick).ToList();
            if (player)
            {
                if (visibility != 2) candidates.RemoveAll(point => PointVisibleToPlayer(point.Object.transform.position) != (visibility == 0));
                if (maker.MinDistance > 0)
                    candidates.RemoveAll(point => (point.Object.transform.position - player.position).sqrMagnitude < maker.MinDistance * maker.MinDistance);
            }
            if (candidates.Count == 0) return null;
            if (!player || distance == 2) return candidates[UnityEngine.Random.Range(0, candidates.Count)];
            var ordered = candidates.OrderBy(point => (point.Object.transform.position - player.position).sqrMagnitude);
            return distance == 0 ? ordered.First() : ordered.Last();
        }

        private bool PlaceInRadius(Maker maker, Vector3 center, out Vector3 at)
        {
            for (int i = 0; i < 10; i++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * Mathf.Max(.1f, maker.Radius);
                Vector3 probe = center + new Vector3(offset.x, 1f, offset.y);
                if (!Physics.Raycast(probe, Vector3.down, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckCapsule(hit.point + Vector3.up * .45f, hit.point + Vector3.up * 1.2f, .3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                at = hit.point;
                return true;
            }
            at = center;
            return false;
        }

        private void SpawnInLine(Maker maker, Vector3 start, Vector3 direction, int count)
        {
            for (int i = 0; i < count; i++) MakeNpc(maker, false, start + direction * (i * 48f * SourceBsp.Units));
        }

        private bool AntlionSpawnPoint(Maker maker, out Vector3 at)
        {
            var keys = maker.Actor.Entity.Keys;
            var target = Find(keys.Get("spawntarget"));
            Vector3 center = target != null ? (target.Npc ? target.Npc.transform.position : target.Object.transform.position) :
                keys.Get("spawntarget") == "!player" && GNPC.GlobalGorillaTransform ? GNPC.GlobalGorillaTransform.position : maker.Actor.Object.transform.position;
            if (keys.HasFlag(AntlionCloseToTarget)) return PlaceInRadius(maker, center, out at);
            string group = keys.Get("spawngroup");
            var hints = actors.Where(hint => !hint.Removed && hint.Enabled && hint.Entity.Kind is "info_node_hint" or "info_hint" &&
                hint.Entity.Keys.Get("Group").Equals(group, StringComparison.OrdinalIgnoreCase) &&
                (maker.Radius <= 0 || (hint.Object.transform.position - center).sqrMagnitude <= maker.Radius * maker.Radius) &&
                !PointVisibleToPlayer(hint.Object.transform.position)).ToList();
            if (hints.Count == 0)
            {
                at = center;
                if (!maker.Blocked)
                {
                    maker.Blocked = true;
                    Fire(maker.Actor, "OnAllBlocked", maker.Actor.Object);
                }
                return false;
            }
            var pick = keys.HasFlag(AntlionRandomNode) ? hints[UnityEngine.Random.Range(0, hints.Count)] :
                hints.OrderBy(hint => (hint.Object.transform.position - center).sqrMagnitude).First();
            at = pick.Object.transform.position;
            return true;
        }

        private void AntlionChildSpawned(Maker maker, Actor child)
        {
            var keys = maker.Actor.Entity.Keys;
            var fight = Find(keys.Get("fighttarget"));
            if (fight != null) SetEnemyOf(child.Npc, fight.Npc ? fight.Npc.transform : fight.Object.transform);
            var follow = Find(keys.Get("followtarget"));
            if (follow != null)
                StartGoal(child, "follow", maker.Actor, 0, (run, alive) => FollowTarget(run, follow, alive));
        }

        private System.Collections.IEnumerator FollowTarget(GoalRun run, Actor follow, Func<bool> alive)
        {
            var move = new MoveResult();
            while (alive() && !follow.Removed)
            {
                Vector3 at = follow.Npc ? follow.Npc.transform.position : follow.Object.transform.position;
                if ((at - run.Npc.Npc.transform.position).sqrMagnitude > 3f * 3f)
                    yield return MoveNpc(run.State, at, true, 2f, 3f, move, alive);
                else yield return new WaitForSeconds(.5f);
            }
        }

        // npc_hunter.cpp CHunterMaker. hunters with nobody to protect get the job before new ones do.
        private int SummonHunters(Maker maker, int wanted)
        {
            var free = mapNpcs.Where(actor => actor.Npc && !actor.Npc.IsDead && !actor.Removed && actor.Entity.Kind == "npc_hunter" &&
                !summoned.Contains(actor) && SourceGameHooks.HunterIsFree(actor.Npc) && actor.Npc.GetHealthPercentage() > .2f).Take(3).ToList();
            if (wanted < 3) wanted = Mathf.Min(3, wanted + free.Count);
            foreach (var hunter in free)
            {
                if (wanted <= 0) break;
                wanted--;
                summoned.Add(hunter);
                Rename(hunter, maker.Actor.Entity.Keys.Get("TemplateName"));
            }
            return wanted;
        }

        private readonly HashSet<Actor> summoned = new();

        private void Rename(Actor actor, string name)
        {
            string old = actor.Entity.Keys.Get("targetname");
            if (old.Length > 0 && targets.TryGetValue(old, out var before)) before.Remove(actor);
            actor.Entity.Keys["targetname"] = name;
            if (name.Length == 0) return;
            if (!targets.TryGetValue(name, out var list)) targets.Add(name, list = new List<Actor>());
            if (!list.Contains(actor)) list.Add(actor);
        }

        private bool MakerInput(Actor actor, string input, string parameter, GameObject activator)
        {
            if (!IsMakerKind(actor.Entity.Kind)) return false;
            var maker = BindMaker(actor);
            TryNumber(parameter, out float number);
            var keys = actor.Entity.Keys;
            switch (input)
            {
                case "spawn": MakeNpc(maker); return true;
                case "enable":
                    if (IsDepleted(maker)) return true;
                    actor.Enabled = true;
                    maker.NextSpawn = Time.time;
                    return true;
                case "disable": actor.Enabled = false; return true;
                case "toggle":
                    if (actor.Enabled) actor.Enabled = false;
                    else if (!IsDepleted(maker)) { actor.Enabled = true; maker.NextSpawn = Time.time; }
                    return true;
                case "setmaxchildren": maker.MaxCount = (int)number; return true;
                case "addmaxchildren": maker.MaxCount += (int)number; return true;
                case "setmaxlivechildren": maker.MaxLive = (int)number; return true;
                case "setspawnfrequency": maker.Frequency = number; maker.NextSpawn = Time.time + Mathf.Max(0, number); return true;
                case "spawnnpcinradius": MakeNpc(maker, true); return true;
                case "spawnnpcinline":
                    SpawnInLine(maker, actor.Object.transform.position, actor.Object.transform.right, 1);
                    return true;
                case "spawnmultiple":
                    if (actor.Entity.Kind == "npc_hunter_maker") number = SummonHunters(maker, (int)number);
                    for (int i = 0; i < Mathf.Clamp((int)number, 0, 64); i++) MakeNpc(maker, maker.Radius > 0);
                    return true;
                case "changedestinationgroup": maker.Destinations = parameter; return true;
                case "setminimumspawndistance": maker.MinDistance = number * SourceBsp.Units; return true;
                case "setspawnradius": maker.Radius = number * SourceBsp.Units; return true;
                case "setfighttarget": keys["fighttarget"] = parameter; return true;
                case "clearfighttarget": keys["fighttarget"] = ""; return true;
                case "setfollowtarget": keys["followtarget"] = parameter; return true;
                case "clearfollowtarget":
                    keys["followtarget"] = "";
                    StopGoals(actor);
                    return true;
                case "addtopool": maker.Pool = Mathf.Clamp(maker.Pool + (int)number, 0, maker.MaxPool); return true;
                case "setmaxpool": maker.MaxPool = (int)number; maker.Pool = Mathf.Min(maker.Pool, maker.MaxPool); return true;
                case "setpoolregenamount": maker.PoolRegen = (int)number; return true;
                case "setpoolregentime": maker.PoolRegenTime = number; maker.NextRegen = Time.time + number; return true;
            }
            return false;
        }
    }
}
