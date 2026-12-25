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

using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static SourceEntityIO helicopterMap;
        private SourceBsp.Model[] helicopterModels;
        private readonly List<HelicopterZone> helicopterZones = new();

        private sealed class HelicopterZone
        {
            internal Actor Actor;
            internal Bounds Bounds;
            internal float Radius;
            internal Vector3 Position;
            internal Quaternion Rotation = Quaternion.identity;
        }

        private static bool IsHelicopterZone(string kind) =>
            kind is "npc_heli_avoidsphere" or "npc_heli_avoidbox" or "npc_heli_nobomb";

        // npc_attackchopper.cpp:5596-5645,5740-5765,5887-5915. the brushes are invisible and non-solid.
        internal void BindHelicopterZone(Actor actor, SourceBsp.Model? model = null)
        {
            if (!IsHelicopterZone(actor.Entity.Kind) || helicopterZones.Exists(zone => zone.Actor == actor)) return;
            var zone = new HelicopterZone { Actor = actor };
            if (actor.Entity.Kind == "npc_heli_avoidsphere")
            {
                zone.Radius = Mathf.Max(0, actor.Entity.Keys.Number("radius")) * SourceBsp.Units;
            }
            else
            {
                string name = actor.Entity.Keys.Get("model");
                if (!model.HasValue && helicopterModels != null && name.StartsWith("*") &&
                    int.TryParse(name.Substring(1), out int index) && index > 0 && index < helicopterModels.Length)
                    model = helicopterModels[index];
                if (!model.HasValue) return;
                var min = SourceBsp.World(model.Value.Min);
                var max = SourceBsp.World(model.Value.Max);
                zone.Bounds.SetMinMax(Vector3.Min(min, max), Vector3.Max(min, max));
                zone.Radius = zone.Bounds.extents.magnitude;
            }
            zone.Position = actor.Object.transform.position;
            zone.Rotation = actor.Entity.Keys.TryGetBrushRotation(out var rotation) ? rotation : Quaternion.identity;
            helicopterZones.Add(zone);
            helicopterMap = this;
        }

        // npc_attackchopper.cpp:2807,5920-5931 checks the release point against the oriented model bounds.
        internal static bool HelicopterCanBomb(Vector3 point)
        {
            if (!helicopterMap) return true;
            foreach (var zone in helicopterMap.helicopterZones)
            {
                var actor = zone.Actor;
                if (actor.Entity.Kind == "npc_heli_nobomb" && ActiveHelicopterZone(actor) &&
                    zone.Bounds.Contains(Quaternion.Inverse(zone.Rotation) * (point - zone.Position))) return false;
            }
            return true;
        }

        private static bool ActiveHelicopterZone(Actor actor) =>
            actor.Object && !actor.Removed && !actor.TemplateOnly && actor.Enabled;

        // npc_attackchopper.cpp:3936-3947,5653-5728,5773-5870. anticipate collisions two seconds ahead.
        internal static Vector3 HelicopterAvoidance(Vector3 center, Vector3 velocity)
        {
            if (!helicopterMap) return Vector3.zero;
            Vector3 force = Vector3.zero;
            Vector3 delta = velocity * 2;
            float hull = 350 * SourceBsp.Units;
            foreach (var zone in helicopterMap.helicopterZones)
            {
                var actor = zone.Actor;
                if (!ActiveHelicopterZone(actor) || actor.Entity.Kind == "npc_heli_nobomb") continue;
                bool box = actor.Entity.Kind == "npc_heli_avoidbox";
                Vector3 obstacle = box ? zone.Position + zone.Rotation * zone.Bounds.center : zone.Position;
                float total = zone.Radius + hull;
                if (!SphereInterval(center - obstacle, delta, total, out float enter, out float middle)) continue;
                if (box)
                {
                    var bounds = zone.Bounds;
                    bounds.Expand(2 * hull);
                    var inverse = Quaternion.Inverse(zone.Rotation);
                    var from = inverse * (center - zone.Position);
                    var local = inverse * delta;
                    if (!bounds.Contains(from) && (local.sqrMagnitude < .000001f ||
                        !bounds.IntersectRay(new Ray(from, local), out float distance) || distance > local.magnitude)) continue;
                }
                Vector3 offset = center + delta * middle - obstacle;
                if (box && offset.y >= 0) { offset.x *= .1f; offset.z *= .1f; }
                float length = offset.magnitude;
                Vector3 direction = length < (box ? 10 : .01f) * SourceBsp.Units ? Vector3.up : offset / length;
                float penetration = Mathf.Max(0, total - length);
                if (direction.y < 0 && !actor.Entity.HasFlag(65536))
                {
                    direction.y = -direction.y;
                    Vector3 exit = direction * total - offset;
                    penetration = exit.magnitude;
                    direction = exit.normalized;
                }
                force += direction * ((box ? 1.5f : 1.25f) * penetration / Mathf.Max(.25f, enter));
            }
            return force;
        }

        private static bool SphereInterval(Vector3 offset, Vector3 delta, float radius, out float enter, out float middle)
        {
            enter = middle = 0;
            float speedSquared = delta.sqrMagnitude;
            float gap = offset.sqrMagnitude - radius * radius;
            if (speedSquared < .000001f) return gap < 0;
            float along = Vector3.Dot(offset, delta);
            float discriminant = along * along - speedSquared * gap;
            if (discriminant < 0) return false;
            float extent = Mathf.Sqrt(discriminant);
            enter = (-along - extent) / speedSquared;
            float exit = (-along + extent) / speedSquared;
            middle = Mathf.Clamp01(-along / speedSquared);
            return exit >= 0 && enter <= 1;
        }
    }
}
