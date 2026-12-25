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
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private GameObject currentPlayer;
        private static bool IsTrigger(Actor actor) => actor.Entity.Kind.StartsWith("trigger_", StringComparison.Ordinal);
        private static Vector3 MoveDirection(Vector3 angles) => angles.x == 0f && angles.z == 0f && angles.y is -1f or -2f
            ? (angles.y == -1f ? Vector3.up : Vector3.down) : SourcePropModels.Rotation(angles) * Vector3.right;

        private bool TriggerInput(Actor actor, string input, string parameter, GameObject activator)
        {
            switch (input)
            {
                case "enable": case "disable": case "disableandendtouch": case "toggle":
                    actor.Enabled = input == "enable" || input == "toggle" && !actor.Enabled;
                    foreach (var volume in actor.Object.GetComponents<Collider>()) volume.enabled = actor.Enabled;
                    if (!actor.Enabled)
                    {
                        touching.Remove(actor);
                        if (input == "disableandendtouch")
                            foreach (var other in actor.Contacts.ToArray()) Contact(actor, other, false);
                        else if (actor.Logic != null)
                            foreach (var other in actor.Contacts.ToArray()) if (other) actor.Logic?.EndTouch(other, IsLocalPlayer(other));
                        actor.Contacts.Clear();
                    }
                    return true;
                case "touchtest":
                    Fire(actor, actor.Contacts.Count == 0 ? "OnNotTouching" : "OnTouching", activator);
                    return true;
                case "starttouch": case "endtouch":
                    Contact(actor, activator, input == "starttouch");
                    return true;
                case "setdamage": case "setgravity": case "setspeed":
                    if (TryNumber(parameter, out float value))
                    {
                        if (input == "setdamage") actor.Entity.Keys["damage"] = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        else if (input == "setgravity") actor.Entity.Keys["gravity"] = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                        else actor.Entity.Keys["Speed"] = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    }
                    return true;
                default: return false;
            }
        }

        internal bool IsLocalPlayer(GameObject obj) => obj == currentPlayer || GameBindings.IsPlayer(obj);

        private bool MatchesFilter(Actor filter, GameObject activator, Actor other, bool player, int depth = 0,
            Actor caller = null)
        {
            if (filter == null) return true;
            if (depth >= 8) return false;
            var keys = filter.Entity.Keys;
            bool invert = keys.Number("Negated") != 0;
            string name = keys.Get("filtername");
            bool passed = filter.Entity.Kind switch
            {
                "filter_activator_name" => Match(name, other?.Entity.Keys.Get("targetname") ?? activator.name) ||
                    player && name.Equals("!player", StringComparison.OrdinalIgnoreCase),
                "filter_activator_class" => Match(keys.Get("filterclass"), player ? "player" : other?.Entity.Kind ?? activator.name),
                "filter_activator_mass_greater" => activator.GetComponentInParent<Rigidbody>() is { } body &&
                    body.mass > keys.Number("filtermass"),
                "filter_activator_team" => TeamNumber(other, player) == (int)keys.Number("teamnumber"),
                "filter_activator_model" => Match(keys.Get("filtermodel"), other?.Entity.Keys.Get("model") ?? string.Empty),
                "filter_activator_context" => true,
                "filter_activator_size" => other?.Npc && SizeMatches((int)keys.Number("size")),
                "filter_activator_player_held" => player && HEVSuit.Instance && HEVSuit.Instance.currentHoldable != null,
                "filter_damage_type" => true,
                "filter_multi" => MatchMultiple(),
                "filter_combineball_type" => SourceGameHooks.MatchesCombineBall(activator, (int)keys.Number("balltype")),
                "filter_enemy" => EnemyFilter(filter, caller, activator, other, player, invert),
                _ => true
            };
            return invert ? !passed : passed;

            bool SizeMatches(int size)
            {
                Vector3? bounds = other?.Npc ? other.Npc.GetComponentInChildren<Collider>()?.bounds.size : null;
                if (bounds == null) return false;
                var extent = bounds.Value;
                return size switch
                {
                    0 => extent.x < .5f && extent.z < .5f && extent.y < .5f,
                    1 => extent.y < 1.1f,
                    2 => extent.y < 1.9f,
                    3 => extent.y < 3f,
                    4 => extent.y < 5f,
                    _ => true
                };
            }

            bool MatchMultiple()
            {
                bool all = keys.Number("filtertype") == 0;
                for (int slot = 1; slot <= 10; slot++)
                {
                    var child = Find(keys.Get("Filter" + slot.ToString("00")));
                    if (child != null && MatchesFilter(child, activator, other, player, depth + 1, caller) != all) return !all;
                }
                return all;
            }
        }

        private static int TeamNumber(Actor other, bool player)
        {
            if (player) return 2;
            if (other == null) return 0;
            return other.Npc ? other.Npc.NpcClass == "Combine" ? 3 : 0 : 0;
        }

        private static bool Match(string pattern, string value) => pattern.EndsWith("*", StringComparison.Ordinal)
            ? value.StartsWith(pattern.Substring(0, pattern.Length - 1), StringComparison.OrdinalIgnoreCase)
            : value.Equals(pattern, StringComparison.OrdinalIgnoreCase);

        private bool PassesTrigger(Actor actor, GameObject activator, bool player)
        {
            uint flags = actor.Entity.SpawnFlags;
            bool npc = activator.GetComponentInParent<GNPC>();
            uint allowed = player ? 1u : npc ? 2u : 8u;
            if (!player && npc && (flags & 16u) != 0) allowed |= 16u;
            if (player && (flags & 512u) != 0) allowed |= 512u;
            if (flags != 0 && (flags & (64u | allowed)) == 0) return false;
            var filter = Find(actor.Entity.Keys.Get("filtername"));
            var other = filter != null && !player ? actors.Find(candidate => candidate.Object == activator ||
                candidate.Npc && candidate.Npc.gameObject == activator) : null;
            return MatchesFilter(filter, activator, other, player, caller: actor);
        }

        internal void Contact(Actor actor, GameObject activator, bool enter)
        {
            if (actor.Removed || actor.TemplateOnly || !activator) return;
            bool player = IsLocalPlayer(activator);
            string kind = actor.Entity.Kind;
            if (actor.Pickup != null)
            {
                if (enter && player && actor.Enabled && GameBindings.Pickup(actor.Pickup, actor.Object.transform, activator))
                {
                    actor.Enabled = false;
                    Fire(actor, "OnPlayerTouch", activator);
                    Input(actor, "Kill", "", activator);
                }
                return;
            }
            if (kind is "func_door" or "func_door_rotating")
            {
                if (enter && actor.Enabled) Move(actor, true, activator, false);
                return;
            }
            if (enter)
            {
                if (!actor.Enabled || !PassesTrigger(actor, activator, player) || !actor.Contacts.Add(activator)) return;
                Fire(actor, "OnStartTouch", activator);
                if (actor.Contacts.Count == 1) Fire(actor, "OnStartTouchAll", activator);
                if (!actor.Enabled || actor.Removed) return;
            }
            else
            {
                if (!actor.Contacts.Remove(activator)) return;
                actor.Logic?.EndTouch(activator, player);
                if (kind == "trigger_soundscape" && player) TouchSoundscape(actor, false);
                Fire(actor, "OnEndTouch", activator);
                if (actor.Contacts.Count == 0) Fire(actor, "OnEndTouchAll", activator);
                return;
            }
            actor.Logic?.Touch(activator, player);
            switch (kind)
            {
                case "trigger_once":
                    Fire(actor, "OnTrigger", activator);
                    TriggerInput(actor, "disable", "", activator);
                    break;
                case "trigger_multiple":
                    TouchMultiple(actor, activator);
                    break;
                case "trigger_teleport":
                    var target = Find(actor.Entity.Keys.Get("target"));
                    if (target == null) break;
                    var landmark = Find(actor.Entity.Keys.Get("landmark"));
                    Vector3 offset = landmark == null ? Vector3.zero : activator.transform.position - landmark.Object.transform.position;
                    var rotation = landmark == null && !actor.Entity.HasFlag(32) ? target.Object.transform.rotation : activator.transform.rotation;
                    GameBindings.Teleport(activator, target.Object.transform.position + offset, rotation);
                    break;
                case "trigger_remove":
                    if (!player)
                    {
                        Fire(actor, "OnRemove", activator);
                        var removed = actors.FirstOrDefault(candidate => candidate.Object == activator ||
                            candidate.Npc && candidate.Npc.gameObject == activator);
                        if (removed != null) RemoveActor(removed, activator);
                    }
                    break;
                case "trigger_hurt":
                    if (!player)
                    {
                        var hurtNpc = activator.GetComponentInParent<GNPC>();
                        if (hurtNpc && !hurtNpc.IsDead && Time.time >= actor.NextTick)
                        {
                            actor.NextTick = Time.time + .5f;
                            hurtNpc.TakeDamage(actor.Entity.Keys.Number("damage", 10f) * .5f);
                            Fire(actor, "OnHurt", activator);
                        }
                    }
                    break;
                case "trigger_gravity":
                    if (activator.TryGetComponent<Rigidbody>(out var gravityBody))
                        gravityBody.useGravity = actor.Entity.Keys.Number("gravity", 1f) != 0f;
                    break;
                case "trigger_wind":
                    var windBody = activator.GetComponentInParent<Rigidbody>();
                    if (windBody && !windBody.isKinematic)
                        windBody.AddForce(actor.Object.transform.right * actor.Entity.Keys.Number("Speed", 200f) * SourceBsp.Units, ForceMode.Acceleration);
                    break;
                case "trigger_soundscape" when player:
                    TouchSoundscape(actor, true);
                    break;
                case "trigger_weapon_strip" when player:
                    DropStrippedWeapons(actor, activator);
                    break;
                case "trigger_physics_trap":
                    if (!player && activator.GetComponentInParent<GNPC>() is { } trapped && !trapped.IsDead)
                    {
                        Fire(actor, "OnDissolve", activator);
                        trapped.ForceKill();
                    }
                    break;
                case "trigger_autosave" when player:
                    TouchAutoSave(actor, activator);
                    break;
                case "trigger_changelevel" when player:
                    string mark = actor.Entity.Keys.Get("landmark");
                    var regions = actors.Where(region => region.Entity.Kind == "trigger_transition" &&
                        region.Entity.Keys.Get("targetname").Equals(mark, StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (regions.Length == 0 || regions.Any(region => touching.Contains(region) ||
                        region.Object.GetComponents<Collider>().Any(volume => volume.bounds.Contains(activator.transform.position))))
                        ChangeLevel?.Invoke(actor.Entity);
                    break;
            }
        }

        private void TouchMultiple(Actor actor, GameObject activator)
        {
            if (Time.time < actor.NextTick) return;
            actor.NextTick = Time.time + Mathf.Max(.1f, actor.Entity.Keys.Number("wait", .2f));
            Fire(actor, "OnTrigger", activator);
        }

        internal void PollPlayer(Collider player)
        {
            if (!player)
            {
                touching.Clear();
                currentPlayer = null;
                return;
            }
            currentPlayer = player.gameObject;
            var bounds = player.bounds;
            int count = playerVolumes.Count;
            for (int i = 0; i < count; i++)
            {
                var (volumes, actor) = playerVolumes[i];
                bool overlap = false;
                if (actor.Enabled && !actor.Removed && !actor.TemplateOnly)
                    foreach (var volume in volumes)
                    {
                        if (!volume || !volume.enabled) continue;
                        var limits = volume.bounds;
                        if (!volume.isTrigger) limits.Expand(.22f);
                        overlap = limits.Intersects(bounds) && (!volume.isTrigger ||
                            Physics.ComputePenetration(volume, volume.transform.position, volume.transform.rotation,
                                player, player.transform.position, player.transform.rotation, out _, out _));
                        if (overlap) break;
                    }
                if (!overlap)
                {
                    if (touching.Remove(actor)) Contact(actor, currentPlayer, false);
                    continue;
                }
                if (touching.Add(actor)) Contact(actor, currentPlayer, true);
                if (!actor.Enabled || !actor.Contacts.Contains(currentPlayer)) continue;
                TickTrigger(actor, currentPlayer);
            }
        }

        private void TickTrigger(Actor actor, GameObject activator)
        {
            var keys = actor.Entity.Keys;
            switch (actor.Entity.Kind)
            {
                case "trigger_multiple": TouchMultiple(actor, activator); break;
                case "trigger_hurt" when Time.time >= actor.NextTick:
                    actor.NextTick = Time.time + .5f;
                    GameBindings.Hurt(activator, keys.Number("damage", 10f) * .5f);
                    Fire(actor, "OnHurtPlayer", activator);
                    Fire(actor, "OnHurt", activator);
                    break;
                case "trigger_push":
                    keys.TryGetVector("pushdir", out var angles);
                    var body = activator.GetComponentInParent<Rigidbody>();
                    if (body && !body.isKinematic)
                        body.AddForce(MoveDirection(angles) * keys.Number("speed", 100f) * SourceBsp.Units, ForceMode.Acceleration);
                    break;
                case "trigger_gravity":
                    break;
                case "trigger_look":
                    var camera = Camera.main;
                    var target = Find(keys.Get("target"));
                    if (!camera || target == null) break;
                    var dir = (target.Object.transform.position - camera.transform.position).normalized;
                    if (Vector3.Dot(camera.transform.forward, dir) < keys.Number("FieldOfView", .9f))
                    {
                        actor.Value = 0;
                        break;
                    }
                    actor.Value += Time.fixedDeltaTime;
                    if (actor.Value >= keys.Number("LookTime", .5f))
                    {
                        Fire(actor, "OnTrigger", activator);
                        TriggerInput(actor, "disable", "", activator);
                    }
                    break;
            }
        }
    }

    internal sealed class SourceTriggerContact : MonoBehaviour
    {
        private SourceEntityIO io;
        private SourceEntityIO.Actor actor;
        private readonly Dictionary<GameObject, int> contacts = new();

        internal void Bind(SourceEntityIO io, SourceEntityIO.Actor actor) { this.io = io; this.actor = actor; }

        private void OnTriggerEnter(Collider other)
        {
            var entity = GetEntity(other);
            if (!entity || io.IsLocalPlayer(entity)) return;
            contacts.TryGetValue(entity, out int count);
            contacts[entity] = count + 1;
            if (count == 0) io.Contact(actor, entity, true);
        }

        private void OnTriggerExit(Collider other)
        {
            var entity = GetEntity(other);
            if (!entity || !contacts.TryGetValue(entity, out int count)) return;
            if (count > 1) contacts[entity] = count - 1;
            else
            {
                contacts.Remove(entity);
                io.Contact(actor, entity, false);
            }
        }

        private static GameObject GetEntity(Collider other)
        {
            if (!other || other.isTrigger) return null;
            var npc = other.GetComponentInParent<GNPC>();
            return npc ? npc.gameObject : other.attachedRigidbody ? other.attachedRigidbody.gameObject : null;
        }
    }
}
