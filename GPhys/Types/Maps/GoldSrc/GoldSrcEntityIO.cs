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

namespace GPhys.Types.Maps.GoldSrc
{
    internal enum GoldSrcUse { Off, On, Toggle }
    internal enum GoldSrcLevelChange { Retry, Rejected, Started }

    internal sealed class GoldSrcEntityIO : MonoBehaviour
    {
        internal GoldSrcLightmaps Lightmaps;
        internal GoldSrcClipHull PlayerClips;
        internal GoldSrcVisualEffects Visuals;
        internal const string PlayerTriggerLayer = "Gorilla Trigger";
        private readonly Dictionary<string, List<GoldSrcActor>> targets = new(StringComparer.OrdinalIgnoreCase);
        internal GoldSrcCampaign Campaign = new();
        internal string InitialReverseMap;
        private readonly List<GoldSrcActor> volumes = new();
        private readonly List<GoldSrcActor> transitionVolumes = new();
        private readonly List<GoldSrcActor> pendingExits = new();
        private readonly List<GoldSrcActor> touchBrushes = new();
        private readonly HashSet<GoldSrcActor> playerContacts = new();
        private bool changingLevel;
        private int depth, deliveries;
        internal bool PlayerContactsEnabled;
        internal Func<MapEntity, GNPC> SpawnNpc;
        internal GoldSrcAudio Audio;
        internal GoldSrcNpcScripts Scripts;
        internal readonly List<GoldSrcActor> Actors = new();

        internal void Register(GoldSrcActor actor)
        {
            Actors.Add(actor);
            if (actor.Entity.ClassName == "trigger_transition") transitionVolumes.Add(actor);
            string name = actor.Entity.Get("targetname");
            if (name.Length == 0) return;
            if (!targets.TryGetValue(name, out var list)) targets.Add(name, list = new List<GoldSrcActor>());
            list.Add(actor);
        }

        internal void RegisterVolume(GoldSrcActor actor)
        {
            AssignPlayerTriggerLayer(actor.gameObject);
            volumes.Add(actor);
        }

        internal void RegisterTouchBrush(GoldSrcActor actor) => touchBrushes.Add(actor);

        internal static void AssignPlayerTriggerLayer(GameObject volume)
        {
            int layer = LayerMask.NameToLayer(PlayerTriggerLayer);
            if (layer >= 0) volume.layer = layer;
        }

        private void FixedUpdate()
        {
            if (PlayerContactsEnabled) PollPlayerVolumes(GameBindings.PlayerTriggerCollider(gameObject));
        }

        internal void PollPlayerVolumes(Collider player)
        {
            if (!player)
            {
                playerContacts.Clear();
                return;
            }
            Bounds bounds = player.bounds;
            for (int i = 0, count = volumes.Count; i < count; i++)
            {
                var actor = volumes[i];
                var zone = actor ? actor.PlayerVolume : null;
                if (!zone || !zone.isTrigger || !zone.enabled || !zone.gameObject.activeInHierarchy || !zone.bounds.Intersects(bounds) ||
                    !IsUnlocked(actor.Entity) ||
                    !Physics.ComputePenetration(zone, zone.transform.position, zone.transform.rotation, player, player.transform.position,
                        player.transform.rotation, out _, out _))
                {
                    playerContacts.Remove(actor);
                    continue;
                }
                if (playerContacts.Add(actor))
                {
                    if (actor.Entity.ClassName != "trigger_changelevel" ||
                        !actor.Entity.Get("map").Equals(InitialReverseMap, StringComparison.OrdinalIgnoreCase))
                        actor.PlayerEnter(player.gameObject);
                }
                if (actor && !actor.Removed) actor.PlayerStay(player.gameObject);
            }
            foreach (var actor in touchBrushes)
            {
                var surface = actor ? actor.PlayerVolume : null;
                if (!surface || !surface.enabled) continue;
                var proximity = surface.bounds;
                proximity.Expand(.2f);
                if (proximity.Intersects(bounds)) actor.TouchBrush(player.gameObject);
            }
            InitialReverseMap = null;
            for (int i = 0; i < pendingExits.Count;)
            {
                var exit = pendingExits[i];
                var result = exit && !exit.Removed && IsInTransitionVolume(exit.Entity.Get("landmark"), bounds)
                    ? GameBindings.TryChangeLevel(exit)
                    : GoldSrcLevelChange.Rejected;
                if (result == GoldSrcLevelChange.Retry) { i++; continue; }
                pendingExits.RemoveAt(i);
                if (result != GoldSrcLevelChange.Started) continue;
                changingLevel = true;
                pendingExits.Clear();
                break;
            }
        }

        internal void RequestLevelChange(GoldSrcActor exit)
        {
            if (!changingLevel && !pendingExits.Contains(exit)) pendingExits.Add(exit);
        }

        private bool IsInTransitionVolume(string landmark, Bounds player)
        {
            bool hasVolume = false;
            foreach (var zone in transitionVolumes)
            {
                if (!zone || zone.Removed || !zone.PlayerVolume ||
                    !zone.Entity.Get("targetname").Equals(landmark, StringComparison.OrdinalIgnoreCase)) continue;
                hasVolume = true;
                if (zone.PlayerVolume.bounds.Intersects(player)) return true;
            }
            return !hasVolume;
        }

        internal GoldSrcActor Find(string name) =>
            targets.TryGetValue(name, out var list) ? list.Find(actor => actor && !actor.Removed) : null;

        internal GoldSrcActor FindMaster(string name) =>
            targets.TryGetValue(name, out var list) ? list.Find(actor => actor && !actor.Removed && actor.Entity.ClassName == "multisource") : null;

        internal GoldSrcActor FindRandom(string name)
        {
            if (!targets.TryGetValue(name, out var candidates)) return null;
            GoldSrcActor chosen = null;
            int seen = 0;
            foreach (var actor in candidates)
                if (actor && !actor.Removed && UnityEngine.Random.Range(0, ++seen) == 0) chosen = actor;
            return chosen;
        }

        internal bool IsUnlocked(MapEntity entity)
        {
            string master = entity.Get("master");
            if (master.Length == 0) return true;
            var actor = FindMaster(master) ?? Find(master);
            return actor && actor.IsMasterReady && IsGlobalOn(actor.Entity.Get("globalstate"));
        }

        internal bool IsGlobalOn(string name) => string.IsNullOrEmpty(name) ||
            Campaign.Globals.TryGetValue(name, out int value) && value == 1;

        internal void SetGlobal(string name, int state, bool initialize = false)
        {
            if (string.IsNullOrEmpty(name) || (initialize && Campaign.Globals.ContainsKey(name))) return;
            Campaign.Globals.TryGetValue(name, out int previous);
            if (previous == 2) return;
            Campaign.Globals[name] = state == 3 ? 1 - previous : Math.Clamp(state, 0, 2);
        }

        internal void Send(string name, GoldSrcUse use, GameObject activator, GoldSrcActor caller = null)
        {
            if (string.IsNullOrEmpty(name) || !targets.TryGetValue(name, out var list)) return;
            if (depth == 0) deliveries = 0;
            if (depth >= 64 || deliveries >= 1024) return;
            depth++;
            try
            {
                for (int i = 0; i < list.Count && deliveries < 1024; i++)
                {
                    var actor = list[i];
                    if (!actor || actor.Removed) continue;
                    deliveries++;
                    actor.Receive(use, activator, caller);
                }
            }
            finally { depth--; }
        }

        internal void Fire(GoldSrcActor source, GameObject activator, GoldSrcUse use = GoldSrcUse.Toggle, string target = null)
        {
            target ??= source.Entity.Get("target");
            string kill = source.Entity.Get("killtarget");
            float delay = Mathf.Max(0f, source.Entity.Number("delay"));
            Schedule(delay, () =>
            {
                if (targets.TryGetValue(kill, out var doomed))
                    foreach (var actor in doomed)
                        if (actor) actor.Remove();
                Send(target, use, activator, source);
            });
        }

        internal void Schedule(float delay, Action callback)
        {
            if (delay <= 0f) callback();
            else if (isActiveAndEnabled) StartCoroutine(DeliverAfter(delay, callback));
        }

        private static IEnumerator DeliverAfter(float delay, Action callback)
        {
            yield return new WaitForSeconds(delay);
            callback();
        }
    }
}
