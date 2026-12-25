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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private readonly Dictionary<Actor, Actor[]> templates = new();
        private int templateSerial;

        internal void BindTemplates()
        {
            foreach (var actor in actors.Where(actor => actor.Entity.Kind == "point_template"))
            {
                var keys = actor.Entity.Keys;
                var members = new HashSet<Actor>();
                for (int slot = 1; slot <= 16; slot++)
                    if (keys.Get("Template" + slot.ToString("00", CultureInfo.InvariantCulture)) is { Length: > 0 } name)
                        foreach (var member in actors)
                            if (member != actor && Match(name, member.Entity.Keys.Get("targetname"))) members.Add(member);
                templates.Add(actor, members.ToArray());
            }
            foreach (var (template, members) in templates)
            {
                if (template.Entity.HasFlag(1)) continue;
                foreach (var member in members)
                {
                    member.TemplateOnly = true;
                    member.Object.SetActive(false);
                }
            }
        }

        private bool TemplateInput(Actor actor, string input, string parameter, GameObject activator)
        {
            if (input is not ("forcespawn" or "forcespawnatentityorigin")) return false;
            var template = actor.Entity.Kind switch
            {
                "point_template" => actor,
                "env_entity_maker" => Find(actor.Entity.Keys.Get("EntityTemplate")),
                _ => null
            };
            if (template == null) return false;
            var marker = input == "forcespawnatentityorigin" ? Find(parameter)?.Object?.transform : actor.Object.transform;
            if (marker && SpawnTemplate(template, marker, activator))
            {
                if (actor != template) Fire(actor, "OnEntitySpawned", activator);
            }
            else Fire(actor, "OnSpawnFailed", activator);
            return true;
        }

        private bool SpawnTemplate(Actor template, Transform marker, GameObject activator)
        {
            if (!templates.TryGetValue(template, out var members) || members.Length == 0) return false;
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string suffix = "&" + (++templateSerial).ToString("D4", CultureInfo.InvariantCulture);
            if (!template.Entity.HasFlag(2))
                foreach (var member in members)
                {
                    string name = member.Entity.Keys.Get("targetname");
                    if (name.Length > 0) names.TryAdd(name, name + suffix);
                }
            var parent = template.Object.transform;
            var rotation = marker.rotation * Quaternion.Inverse(parent.rotation);
            var spawned = new List<Actor>();
            foreach (var member in members)
            {
                if (!member.Object) continue;
                var entity = new SourceBsp.Entity();
                foreach (var (key, value) in member.Entity.Keys)
                    entity.Keys[key] = names.GetValueOrDefault(value, value);
                foreach (var (output, text) in member.Entity.Outputs)
                {
                    char separator = text.Contains('\x1b') ? '\x1b' : ',';
                    int first = text.IndexOf(separator);
                    string target = first < 0 ? "" : text.Substring(0, first);
                    entity.Outputs.Add((output, names.TryGetValue(target, out var name) ? name + text.Substring(first) : text));
                }
                var source = member.Object.transform;
                Vector3 at = marker.position + rotation * (source.position - parent.position);
                Vector3 origin = SourceBsp.Direction(at) / SourceBsp.Units;
                entity.Keys["origin"] = FormattableString.Invariant($"{origin.x} {origin.y} {origin.z}");
                var obj = CloneTemplateObject(member.Object);
                obj.transform.SetPositionAndRotation(at, rotation * source.rotation);
                spawned.Add(Add(entity, obj));
            }
            foreach (var child in spawned) BindParent(child, child.Entity.Keys.Get("parentname"));
            foreach (var child in spawned) IndexLinkNode(child);
            StartTrains();
            ActivateRagdolls(spawned);
            ActivateNodeLinks(spawned);
            ActivateLogicNavigation(spawned);
            BindDarknessSight();
            BindBranchListeners(spawned);
            ActivateShadows(spawned, visualGeometry);
            ActivateSoundscapes(spawned);
            ActivateMicrophones();
            BindVisuals(spawned);
            foreach (var child in spawned)
            {
                ApplyMoverStart(child);
                if (child.Fire != null) ActivateFire(child);
                if ((IsNpcKind(child.Entity.Kind) || IsStoryActor(child.Entity)) &&
                    !IsMakerKind(child.Entity.Kind))
                {
                    SpawnNpc(child);
                    if (child.Npc) child.Npc.transform.rotation = child.Object.transform.rotation;
                }
            }
            ActivateLogic(spawned);
            ConnectConstraints();
            foreach (var child in spawned) InitializeSequence(child);
            foreach (var child in spawned) StartRelay(child);
            if (spawned.Count == 0) return false;
            Fire(template, "OnEntitySpawned", activator);
            return true;
        }

        private GameObject CloneTemplateObject(GameObject source)
        {
            var obj = new GameObject(source.name);
            obj.transform.SetParent(transform, false);
            obj.transform.localScale = source.transform.lossyScale;
            if (source.TryGetComponent<MeshFilter>(out var filter) && source.TryGetComponent<MeshRenderer>(out var renderer))
            {
                obj.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                obj.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }
            foreach (var collision in source.GetComponents<MeshCollider>())
            {
                var enabledCollider = obj.AddComponent<MeshCollider>();
                enabledCollider.sharedMesh = collision.sharedMesh;
                enabledCollider.convex = collision.convex;
                enabledCollider.isTrigger = collision.isTrigger;
            }
            foreach (var collision in source.GetComponents<BoxCollider>())
            {
                var enabledCollider = obj.AddComponent<BoxCollider>();
                enabledCollider.center = collision.center;
                enabledCollider.size = collision.size;
                enabledCollider.isTrigger = collision.isTrigger;
            }
            if (source.TryGetComponent<Rigidbody>(out var body))
            {
                var copy = obj.AddComponent<Rigidbody>();
                copy.isKinematic = body.isKinematic;
            }
            return obj;
        }
    }
}
