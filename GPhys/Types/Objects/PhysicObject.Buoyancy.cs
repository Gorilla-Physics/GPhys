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
using GPhys.PhysNetwork;
using GPhys.Types.Maps.Source;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public partial class PhysicObject
    {
        private PropFloatProfile looseFloatProfile;
        private bool hasFloatProfile;
        private SourceBuoyancy importedFloat;
        private object importedWater;

        private static readonly List<Bounds> waterBounds = new();

        internal static void FloatLooseProps()
        {
            if (!Plugin.Instance || ActiveProps.Count == 0) return;
            var water = SourceSwimming.Water;
            waterBounds.Clear();
            if (water == null)
            {
                foreach (var volume in Plugin.Instance.allWaterVolumes)
                    if (volume && volume.isActiveAndEnabled && volume.water &&
                        volume.water.TryGetComponent<Collider>(out var collider) && collider.enabled)
                        waterBounds.Add(collider.bounds);
                if (waterBounds.Count == 0) return;
            }
            foreach (var prop in ActiveProps)
            {
                if (!prop || !prop.rb || prop.rb.isKinematic ||
                    prop.TryGetComponent<NetworkedObject>(out var network) && !network.isMine) continue;
                if (water != null)
                {
                    if (prop.importedWater != water.Session)
                    {
                        prop.importedWater = water.Session;
                        prop.importedFloat = water.CreateProfile(prop.rb, prop.surfaceType.ToString());
                    }
                    prop.importedFloat.Apply(water, Time.fixedDeltaTime);
                    continue;
                }
                if (!prop.hasFloatProfile)
                {
                    prop.hasFloatProfile = true;
                    prop.looseFloatProfile = PropFloatProfile.For(prop.rb, prop.GetComponentInChildren<Collider>());
                }
                prop.looseFloatProfile?.Apply(prop.rb, WaterSurface);
            }
        }

        private static float? WaterSurface(Vector3 point)
        {
            float? result = null;
            foreach (var zone in waterBounds)
                if (point.x >= zone.min.x && point.x <= zone.max.x && point.z >= zone.min.z &&
                    point.z <= zone.max.z && point.y >= zone.min.y - .5f && point.y <= zone.max.y + 2.5f)
                    result = result.HasValue ? Mathf.Max(result.Value, zone.max.y) : zone.max.y;
            return result;
        }
    }

    internal sealed class PropFloatProfile
    {
        private readonly Collider hull;
        private readonly Vector3 center, size;
        private readonly float fill;

        private PropFloatProfile(Collider hull, Vector3 center, Vector3 size, float fill)
        {
            this.hull = hull;
            this.center = center;
            this.size = size;
            this.fill = fill;
        }

        internal static PropFloatProfile For(Rigidbody body, Collider hull)
        {
            if (!body || !hull || hull.isTrigger) return null;
            switch (hull)
            {
                case BoxCollider box:
                    return new(hull, box.center, box.size, .74f);
                case SphereCollider sphere:
                    return new(hull, sphere.center, Vector3.one * (sphere.radius * 2f), Mathf.PI / 6f);
                case MeshCollider mesh when mesh.sharedMesh:
                    var meshBounds = mesh.sharedMesh.bounds;
                    return new(hull, meshBounds.center, meshBounds.size, .43f);
                case CapsuleCollider capsule:
                    var dimensions = Vector3.one * (capsule.radius * 2f);
                    dimensions[capsule.direction] = Mathf.Max(dimensions[capsule.direction], capsule.height);
                    return new(hull, capsule.center, dimensions, .64f);
                default:
                    return null;
            }
        }

        internal void Apply(Rigidbody body, Func<Vector3, float?> water)
        {
            if (!hull || !hull.enabled || !body.useGravity) return;
            var frame = hull.transform;
            var dimensions = Vector3.Scale(size, frame.lossyScale);
            float height = Mathf.Abs(dimensions.y);
            if (height < .005f) return;
            float displacement = Mathf.Abs(dimensions.x * dimensions.y * dimensions.z) * fill * 1000f;
            float lift = Mathf.Min(displacement, body.mass * 22f) * Mathf.Abs(Physics.gravity.y) * .25f;

            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 point = frame.TransformPoint(center + new Vector3(size.x * .31f * x, 0, size.z * .32f * z));
                    float? surface = water(point);
                    if (!surface.HasValue) continue;
                    float verticalSpan = Mathf.Max(.15f * height, Mathf.Abs(frame.up.y) * height);
                    float fraction = Mathf.Clamp01((surface.Value - point.y) / verticalSpan + .5f);
                    if (fraction <= 0f) continue;
                    var wetPoint = point - Vector3.up * (verticalSpan * (1f - fraction) * .5f);
                    var velocity = body.GetPointVelocity(wetPoint);
                    var drag = Vector3.Scale(velocity, new Vector3(1.5f, 5.5f, 1.5f)) * (body.mass * .25f);
                    body.AddForceAtPosition((Vector3.up * lift - drag) * fraction, wetPoint);
                }
        }
    }
}
