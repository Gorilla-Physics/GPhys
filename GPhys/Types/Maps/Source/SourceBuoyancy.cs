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
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceBuoyancy
    {
        private readonly List<Hull> hulls = new();
        private readonly Rigidbody body;
        internal readonly float Density;
        private bool touching;

        internal SourceBuoyancy(Rigidbody body, float density)
        {
            this.body = body;
            foreach (var shape in body.GetComponentsInChildren<Collider>(true))
                if (!shape.isTrigger && shape.attachedRigidbody == body) hulls.Add(new Hull(shape));
            float volume = 0;
            foreach (var hull in hulls) volume += hull.Volume;
            Density = density > 0 ? density : body.mass / Mathf.Max(volume, .000001f);
        }

        internal float Submerged(SourceWaterPhysics water, out Vector3 center)
        {
            center = Vector3.zero;
            float volume = 0, wet = 0;
            foreach (var hull in hulls)
            {
                var shape = hull.Shape;
                if (!shape || !shape.enabled || !shape.gameObject.activeInHierarchy) continue;
                volume += hull.Volume;
                if (!water.Surface(shape.bounds, out float top, out float bottom)) continue;
                float amount = hull.Below(top, out var moment);
                if (bottom > shape.bounds.min.y)
                {
                    amount -= hull.Below(bottom, out var excluded);
                    moment -= excluded;
                }
                if (amount <= 0) continue;
                center += moment;
                wet += amount;
            }
            if (wet <= 0 || volume <= 0) return 0;
            center /= wet;
            return Mathf.Clamp01(wet / volume);
        }

        internal void Apply(SourceWaterPhysics water, float dt)
        {
            if (!body || body.isKinematic || !body.useGravity || dt <= 0) return;
            float fraction = Submerged(water, out var center);
            if (fraction <= 0) { touching = false; return; }
            float ratio = water.Density / Mathf.Max(.01f, Density);
            var lift = -Physics.gravity * (body.mass * ratio * fraction);
            body.AddForceAtPosition(lift, center);
            var velocity = body.linearVelocity;
            var omega = body.angularVelocity;
            // hl2 uses the ivp drag tensors. estimate them from the wetted volume and each hull's projected area.
            float drag = 0, spin = 0;
            foreach (var hull in hulls)
            {
                if (!hull.Shape || !hull.Shape.enabled) continue;
                var size = hull.Shape.bounds.size;
                var area = new Vector3(size.y * size.z, size.x * size.z, size.x * size.y);
                drag += .5f * Vector3.Dot(area, Vector3.Max(velocity, -velocity));
                spin += .25f * Vector3.Dot(area, Vector3.Max(omega, -omega)) * size.magnitude;
            }
            float scale = water.Density * dt / body.mass;
            float entering = touching ? 0 : Mathf.Max(0, -velocity.normalized.y);
            float linear = drag * scale * fraction;
            float angular = spin * scale * fraction;
            float entryLinear = Mathf.Clamp01(.5f * entering * drag * scale);
            float entrySpin = touching ? 0 : Mathf.Clamp01(.25f * spin * scale);
            body.AddForce(-velocity * (1f - (1f - entryLinear) / (1f + linear)), ForceMode.VelocityChange);
            body.AddTorque(-omega * (1f - (1f - entrySpin) / (1f + angular)), ForceMode.VelocityChange);
            touching = true;
        }

        internal sealed class Hull
        {
            internal readonly Collider Shape;
            internal readonly float Volume;
            private readonly Vector3[] local, world;
            private readonly int[] indices;
            private readonly Vector3[] polygon = new Vector3[4];
            private readonly Vector3 center;
            private readonly float radius;

            internal Hull(Collider shape)
            {
                Shape = shape;
                var transform = shape.transform;
                if (shape is SphereCollider sphere)
                {
                    var scale = transform.lossyScale;
                    radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                    center = sphere.center;
                    Volume = 4f / 3f * Mathf.PI * radius * radius * radius;
                    return;
                }
                if (shape is MeshCollider mesh && mesh.sharedMesh && mesh.sharedMesh.isReadable)
                {
                    local = mesh.sharedMesh.vertices;
                    indices = mesh.sharedMesh.triangles;
                }
                else
                {
                    Bounds bounds;
                    if (shape is BoxCollider box) bounds = new Bounds(box.center, box.size);
                    else if (shape is MeshCollider other && other.sharedMesh) bounds = other.sharedMesh.bounds;
                    else bounds = new Bounds(transform.InverseTransformPoint(shape.bounds.center),
                        Vector3.Max(transform.InverseTransformVector(shape.bounds.size), -transform.InverseTransformVector(shape.bounds.size)));
                    local = new Vector3[8];
                    for (int i = 0; i < 8; i++) local[i] = new Vector3(
                        (i & 1) == 0 ? bounds.min.x : bounds.max.x, (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                    indices = new[] { 0,1,3, 0,3,2, 4,6,7, 4,7,5, 0,4,5, 0,5,1, 2,3,7, 2,7,6, 0,2,6, 0,6,4, 1,5,7, 1,7,3 };
                }
                world = new Vector3[local.Length];
                Vector3 inside = Vector3.zero;
                foreach (var point in local) inside += point;
                inside /= Mathf.Max(1, local.Length);
                float total = 0;
                Vector3 moment = Vector3.zero;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = local[indices[i]] - inside;
                    var b = local[indices[i + 1]] - inside;
                    var c = local[indices[i + 2]] - inside;
                    float six = Vector3.Dot(a, Vector3.Cross(b, c));
                    if (six < 0) (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
                    total += Mathf.Abs(six);
                    moment += (a + b + c) * Mathf.Abs(six);
                }
                center = inside + moment / Mathf.Max(4f * total, 1e-12f);
                Volume = total * Mathf.Abs(transform.localToWorldMatrix.determinant) / 6f;
            }

            internal float Below(float level, out Vector3 moment)
            {
                moment = Vector3.zero;
                var bounds = Shape.bounds;
                if (level <= bounds.min.y) return 0;
                var pose = Shape.transform;
                Vector3 at = pose.TransformPoint(center);
                if (level >= bounds.max.y)
                {
                    moment = at * Volume;
                    return Volume;
                }
                if (radius > 0)
                {
                    float h = Mathf.Clamp(level - at.y + radius, 0, 2 * radius);
                    float amount = Mathf.PI * h * h * (radius - h / 3f);
                    moment = at * amount - Vector3.up * (.25f * Mathf.PI * h * h * (2 * radius - h) * (2 * radius - h));
                    return amount;
                }

                // use the surface as the tetrahedron origin. the closing cap then has zero signed volume.
                at.y = level;
                var matrix = pose.localToWorldMatrix;
                for (int i = 0; i < local.Length; i++) world[i] = matrix.MultiplyPoint3x4(local[i]) - at;
                float volume = 0;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var a = world[indices[i + 2]];
                    int count = 0;
                    for (int j = 0; j < 3; j++)
                    {
                        var b = world[indices[i + j]];
                        if ((a.y < 0) != (b.y < 0))
                            polygon[count++] = Vector3.LerpUnclamped(a, b, a.y / (a.y - b.y));
                        if (b.y < 0) polygon[count++] = b;
                        a = b;
                    }
                    for (int k = 1; k + 1 < count; k++)
                    {
                        float six = Vector3.Dot(polygon[0], Vector3.Cross(polygon[k], polygon[k + 1]));
                        volume += six;
                        moment += (polygon[0] + polygon[k] + polygon[k + 1]) * six;
                    }
                }
                moment = (moment * .25f + at * volume) * (Mathf.Sign(volume) / 6f);
                return Mathf.Abs(volume) / 6f;
            }
        }
    }
}
