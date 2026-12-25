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
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace GPhys.Types.Maps
{
    internal sealed class CubemapSites
    {
        private const int CandidateLimit = 4096;
        private const float EyeHeight = 1.45f;
        internal readonly List<Vector3> Points = new();
        private readonly List<(Collider collider, int weight)> floors = new();
        private long floorWeight;
        private readonly List<(Bounds bounds, int weight)> meshes = new();
        private long meshWeight;
        private const int FloorSampleBudget = 6144;
        internal bool HasBuildData;
        internal int Layers;
        internal ulong Signature = 14695981039346656037UL;

        private readonly HashSet<Vector3Int> cells = new();
        private readonly System.Random sequence = new(2026);
        private int seen;
        private Bounds worldBounds;
        private bool hasBounds;
        private void Include(Bounds b)
        {
            if (hasBounds) worldBounds.Encapsulate(b);
            else { worldBounds = b; hasBounds = true; }
        }
        private readonly Scene scene;
        private readonly PhysicsScene physics;

        internal CubemapSites(Scene scene)
        {
            this.scene = scene;
            physics = scene.GetPhysicsScene();
        }

        private void Hash(int number) => Signature = unchecked((Signature ^ (uint)number) * 1099511628211UL);
        private void Hash(string text) { foreach (char c in text) Hash((int)c); }

        internal IEnumerator Inspect()
        {
            var stack = new Stack<Transform>();
            foreach (var root in scene.GetRootGameObjects()) stack.Push(root.transform);
            int visited = 0;
            while (stack.Count != 0)
            {
                var t = stack.Pop();
                if (!t || t.TryGetComponent<MapCubemapBaker>(out _)) continue;
                for (int i = t.childCount - 1; i >= 0; i--)
                {
                    if (i < t.childCount) stack.Push(t.GetChild(i));
                    if (++visited % 128 == 0) yield return null;
                    if (!t) break;
                }
                if (!t) continue;
                if ((scene.name != "GorillaTag" || t.gameObject.activeInHierarchy) &&
                    t.TryGetComponent<ReflectionProbe>(out var probe) && HasCubemap(probe))
                {
                    HasBuildData = true;
                    yield break;
                }
                if (t.gameObject.activeInHierarchy)
                {
                    if (t.TryGetComponent<MeshRenderer>(out var mesh) && mesh.enabled &&
                        t.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh &&
                        !t.GetComponentInParent<Rigidbody>() && t.gameObject.layer != 5)
                    {
                        var bounds = mesh.bounds;
                        int weight = Mathf.Clamp(Mathf.CeilToInt(bounds.size.x * bounds.size.z / 48f), 8, 1024);
                        meshes.Add((bounds, weight));
                        meshWeight += weight;
                        Include(bounds);
                        Layers |= 1 << t.gameObject.layer;
                        Hash(filter.sharedMesh.name);
                        Hash(filter.sharedMesh.vertexCount);
                        Hash(mesh.bounds.center.GetHashCode());
                        Hash(mesh.bounds.size.GetHashCode());
                        if (mesh.sharedMaterial) Hash(mesh.sharedMaterial.name);
                    }
                    if (t.TryGetComponent<Collider>(out var col) && col.enabled && !col.isTrigger &&
                        !col.attachedRigidbody && col.gameObject.layer != 5)
                    {
                        int weight = Mathf.Clamp(Mathf.CeilToInt(col.bounds.size.x * col.bounds.size.z / 48f), 5, 1536);
                        floors.Add((col, weight));
                        floorWeight += weight;
                        if (col is TerrainCollider)
                        {
                            Layers |= 1 << t.gameObject.layer;
                            Include(col.bounds);
                        }
                        Hash(col.bounds.center.GetHashCode());
                        Hash(col.bounds.size.GetHashCode());
                    }
                    if (t.TryGetComponent<Light>(out var light) && light.enabled)
                    {
                        Hash(t.position.GetHashCode());
                        Hash(t.rotation.GetHashCode());
                        Hash(light.color.GetHashCode());
                        Hash(light.intensity.GetHashCode());
                    }
                }
                if (++visited % 128 == 0) yield return null;
            }
        }

        private static bool HasCubemap(ReflectionProbe probe)
        {
            switch (probe.mode)
            {
                case ReflectionProbeMode.Baked: return probe.bakedTexture;
                case ReflectionProbeMode.Custom: return probe.customBakedTexture;
                default: return probe.realtimeTexture;
            }
        }

        private static Vector3Int Cell(Vector3 point) => Vector3Int.RoundToInt(point * 16f);

        private void Add(Vector3 point)
        {
            var cell = Cell(point);
            if (cells.Contains(cell)) return;
            int slot = seen++;
            if (Points.Count == CandidateLimit)
            {
                slot = sequence.Next(seen);
                if (slot >= CandidateLimit) return;
                cells.Remove(Cell(Points[slot]));
                Points[slot] = point;
            }
            else Points.Add(point);
            cells.Add(cell);
        }

        private void AddFloor(RaycastHit hit)
        {
            if (hit.normal.y < 0.55f || hit.collider.gameObject.scene != scene) return;
            Vector3 foot = hit.point + Vector3.up * 0.03f;
            float height = EyeHeight;
            if (physics.Raycast(foot, Vector3.up, out var roof, EyeHeight + 0.2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (roof.distance < 0.35f) return;
                height = Mathf.Min(height, roof.distance * 0.65f);
            }
            Add(foot + Vector3.up * height);
        }

        private static float Halton(int n, int radix)
        {
            float result = 0f, scale = 1f;
            while (n > 0)
            {
                scale /= radix;
                result += scale * (n % radix);
                n /= radix;
            }
            return result;
        }

        internal IEnumerator Sample()
        {
            int work = 0;
            var nodes = PathFinder.Nodes;
            if (nodes != null)
            {
                int stride = Mathf.Max(1, Mathf.CeilToInt(nodes.Count / 4096f));
                for (int i = 0; i < nodes.Count; i += stride)
                {
                    var node = nodes[i];
                    if (node != null && node.Type == PathFinder.PathNode.NodeType.Ground &&
                        physics.Raycast(node.Position + Vector3.up * 0.4f, Vector3.down, out var hit,
                            1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                        AddFloor(hit);
                    if (++work % 24 == 0) yield return null;
                }
            }
            long assignedWeight = 0;
            int assignedSamples = 0;
            long budget = Math.Min(FloorSampleBudget, floorWeight);
            foreach (var (col, weight) in floors)
            {
                assignedWeight += weight;
                int end = (int)(assignedWeight * budget / floorWeight);
                int samples = end - assignedSamples;
                assignedSamples = end;
                if (++work % 128 == 0) yield return null;
                if (samples == 0 || !col || !col.gameObject.activeInHierarchy) continue;
                Bounds b = col.bounds;
                for (int i = 0; i < samples; i++)
                {
                    Vector3 from = new Vector3(Mathf.Lerp(b.min.x, b.max.x, Halton(i + 1, 2)),
                        b.max.y + 0.25f, Mathf.Lerp(b.min.z, b.max.z, Halton(i + 1, 3)));
                    if (col is MeshCollider && b.size.y > 5f && i % 3 == 2)
                        from.y = Mathf.Lerp(b.min.y, b.max.y, Halton(i + 1, 5));
                    if (col.Raycast(new Ray(from, Vector3.down), out var hit, from.y - b.min.y + 0.5f))
                        AddFloor(hit);
                    if (++work % 24 == 0) yield return null;
                }
            }

            if (Points.Count < CubemapLayout.Minimum)
            {
                assignedWeight = 0;
                assignedSamples = 0;
                budget = Math.Min(CandidateLimit, meshWeight);
                foreach (var (b, weight) in meshes)
                {
                    assignedWeight += weight;
                    int end = (int)(assignedWeight * budget / meshWeight);
                    int count = end - assignedSamples;
                    assignedSamples = end;
                    if (++work % 128 == 0) yield return null;
                    for (int i = 1; i <= count; i++)
                    {
                        Add(new Vector3(Mathf.Lerp(b.min.x, b.max.x, Halton(i, 2)),
                            b.size.y < 0.5f ? b.max.y + EyeHeight : b.min.y + Mathf.Min(EyeHeight, b.size.y * 0.5f),
                            Mathf.Lerp(b.min.z, b.max.z, Halton(i, 3))));
                        if (++work % 128 == 0) yield return null;
                    }
                }
            }

            if (hasBounds && Points.Count < CubemapLayout.Minimum)
            {
                Vector3 center = Points.Count > 0 ? Points[0] : worldBounds.center;
                float x = Mathf.Max(0.25f, worldBounds.extents.x * 0.25f);
                float z = Mathf.Max(0.25f, worldBounds.extents.z * 0.25f);
                Add(center);
                Add(center + Vector3.right * x);
                Add(center - Vector3.right * x);
                Add(center + Vector3.forward * z);
                Add(center - Vector3.forward * z);
            }
        }
    }
}
