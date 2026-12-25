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
    internal sealed class SourceWaterPhysics
    {
        private readonly List<Collider> zones = new();
        private readonly SourceSurfaceProperties surfaces;
        private readonly Dictionary<Rigidbody, float> densities = new();
        private readonly HashSet<Rigidbody> metal = new();
        internal readonly object Session = new();
        internal readonly float Density;
        internal SourceSurfaceProperties Surfaces => surfaces;
        internal bool HasWater => zones.Count > 0;

        internal SourceWaterPhysics(SourceSurfaceProperties surfaces)
        {
            this.surfaces = surfaces;
            Density = surfaces.Density("water", 1000f);
        }

        internal void Add(Collider hull) => zones.Add(hull);

        internal void Remove(Collider hull) => zones.Remove(hull);

        internal void Configure(Rigidbody body, SourceBsp.Entity entity)
        {
            var info = surfaces.Model(entity.Keys.Get("model"));
            string surface = entity.Keys.Get("surfaceprop");
            if (string.IsNullOrEmpty(surface)) surface = info.Surface;
            if (surfaces.IsMetal(surface)) metal.Add(body);
            float mass = entity.Keys.Number("massoverride", 0);
            if (mass <= 0) mass = info.Mass;
            float scale = entity.Keys.Number("massscale", 0);
            if (scale > 0 && !entity.Kind.StartsWith("prop_vehicle")) mass *= scale;
            if (mass > 0 && float.IsFinite(mass)) body.mass = mass;
            if (!HasWater) return;
            float density = surfaces.Density(surface, 0);
            if (info.Mass > 0 && mass > 0) density *= mass / info.Mass;
            densities[body] = density;
        }

        internal bool IsMetal(Rigidbody body) => metal.Contains(body);

        internal SourceBuoyancy CreateProfile(Rigidbody body, string fallback)
        {
            if (!densities.TryGetValue(body, out float density))
                density = surfaces.Density(fallback, 0);
            return new SourceBuoyancy(body, density);
        }

        internal bool Surface(Bounds bounds, out float top, out float bottom)
        {
            top = float.NegativeInfinity;
            bottom = float.PositiveInfinity;
            foreach (var hull in zones)
            {
                if (!hull || !hull.enabled || !hull.gameObject.activeInHierarchy) continue;
                var region = hull.bounds;
                if (!region.Intersects(bounds)) continue;
                var probe = bounds.center;
                probe.y = Mathf.Clamp(probe.y, region.min.y + .001f, region.max.y - .001f);
                if ((hull.ClosestPoint(probe) - probe).sqrMagnitude > .000001f) continue;
                top = Mathf.Max(top, region.max.y);
                bottom = Mathf.Min(bottom, region.min.y);
            }
            return top > bottom;
        }

        internal bool BlocksSound(Ray ray, float distance)
        {
            if (Contains(ray.origin)) return true;
            foreach (var hull in zones)
                if (hull && hull.enabled && hull.gameObject.activeInHierarchy && hull.Raycast(ray, out _, distance)) return true;
            return false;
        }

        internal bool Contains(Vector3 point)
        {
            foreach (var hull in zones)
                if (hull && hull.enabled && hull.gameObject.activeInHierarchy && hull.bounds.Contains(point) &&
                    (hull.ClosestPoint(point) - point).sqrMagnitude <= .000001f) return true;
            return false;
        }

        internal float? SurfaceOver(Vector3 point)
        {
            float? top = null;
            foreach (var hull in zones)
                if (hull && hull.enabled && hull.gameObject.activeInHierarchy && hull.bounds.Contains(point) &&
                    (hull.ClosestPoint(point) - point).sqrMagnitude <= .000001f) top = Mathf.Max(top ?? float.MinValue, hull.bounds.max.y);
            return top;
        }

        internal int Level(Bounds hull, Vector3 eye)
        {
            var feet = hull.center;
            feet.y = hull.min.y + SourceBsp.Units;
            if (!Contains(feet)) return 0;
            if (!Contains(hull.center)) return 1;
            return Contains(eye) ? 3 : 2;
        }

        internal static Vector3 WaterMove(Vector3 velocity, Vector3 forward, Vector3 right, Vector2 axes,
            bool jump, bool down, float maxSpeed, float dt, float friction = 1f)
        {
            float move = axes.y * maxSpeed;
            Vector3 wish = forward * move + right * (axes.x * maxSpeed);
            if (jump) wish.y += maxSpeed;
            else if (axes == Vector2.zero && !down) wish.y -= 60 * SourceBsp.Units;
            else wish.y += (down ? -maxSpeed : 0) + Mathf.Clamp(move * forward.y * 2, 0, maxSpeed);
            float target = Mathf.Min(maxSpeed, wish.magnitude) * .8f;
            float speed = velocity.magnitude;
            float reduced = speed * (1 - dt * 4 * friction);
            if (reduced < .1f * SourceBsp.Units) reduced = 0;
            if (speed > 0) velocity *= reduced / speed;
            if (target > reduced && target >= .1f * SourceBsp.Units)
                velocity += wish.normalized * Mathf.Min(target - reduced, 10 * target * dt * friction);
            return velocity;
        }
    }
}
