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
using UnityEngine.Rendering;

namespace GPhys.Types
{
    internal sealed class DecalProjection
    {
        internal const float SurfaceOffset = .00075f;
        private const float SkinSearchDistance = .24f;
        private const float MinFacingCosine = .258819f; // 75 degrees
        internal readonly Bounds WorldBounds;
        internal readonly Bounds SkinSearchBounds;
        private readonly Matrix4x4 worldToProjector, projectorToWorld;
        private readonly Vector3 halfSize;
        private readonly Vector3 skinRayDirection;
        private readonly float roll;
        private readonly float minFacingCosine;

        internal DecalProjection(Vector3 point, Vector3 normal, Vector2 size, float depth, float roll,
            Vector3 shotDirection = default, float minFacingCosine = MinFacingCosine)
            : this(point, Quaternion.LookRotation(normal) * Quaternion.AngleAxis(roll, Vector3.forward),
                size, depth, roll, shotDirection, minFacingCosine)
        {
        }

        private DecalProjection(Vector3 point, Quaternion rotation, Vector2 size, float depth, float roll,
            Vector3 shotDirection, float minFacingCosine = MinFacingCosine)
        {
            this.roll = roll;
            this.minFacingCosine = minFacingCosine;
            projectorToWorld = Matrix4x4.TRS(point, rotation, Vector3.one);
            worldToProjector = projectorToWorld.inverse;
            halfSize = new Vector3(size.x, size.y, depth) * .5f;
            Vector3 worldExtents = Abs(rotation * (Vector3.right * halfSize.x)) +
                Abs(rotation * (Vector3.up * halfSize.y)) + Abs(rotation * (Vector3.forward * halfSize.z));
            WorldBounds = new Bounds(point, worldExtents * 2f);
            float directionLength = shotDirection.sqrMagnitude;
            skinRayDirection = float.IsFinite(directionLength) && directionLength > .0001f ?
                shotDirection.normalized : rotation * Vector3.back;
            var skinBounds = WorldBounds;
            skinBounds.Encapsulate(point - skinRayDirection * SkinSearchDistance);
            skinBounds.Encapsulate(point + skinRayDirection * SkinSearchDistance);
            SkinSearchBounds = skinBounds;
        }

        internal static DecalProjection Forward(Vector3 origin, Quaternion rotation, Vector2 size, float depth) =>
            new(origin + rotation * (Vector3.forward * (depth * .5f)), rotation * Quaternion.Euler(0f, 180f, 0f),
                size, depth, 0f, default);

        internal static Bounds TransformBounds(Bounds bounds, Matrix4x4 matrix)
        {
            Vector3 extents = bounds.extents;
            return new Bounds(matrix.MultiplyPoint3x4(bounds.center), (Abs(matrix.MultiplyVector(Vector3.right * extents.x)) +
                Abs(matrix.MultiplyVector(Vector3.up * extents.y)) + Abs(matrix.MultiplyVector(Vector3.forward * extents.z))) * 2f);
        }

        private static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        internal Collider[] FindReceivers() =>
            Physics.OverlapBox(WorldBounds.center, halfSize, projectorToWorld.rotation, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

        internal int FindReceivers(Collider[] results, int layers) =>
            Physics.OverlapBoxNonAlloc(WorldBounds.center, halfSize + Vector3.one * .05f, results, projectorToWorld.rotation,
                layers, QueryTriggerInteraction.Ignore);

        internal Mesh BuildOnSkin(DecalMeshData geometry, Matrix4x4 meshToWorld, Matrix4x4 worldToReceiver,
            List<DecalSkinVertex> bindings, DecalFootprint footprint = null)
        {
            var projection = TryAlignToSkin(geometry, meshToWorld, out var aligned) ? aligned : this;
            return projection.Build(geometry, meshToWorld, worldToReceiver, 0, geometry.Submeshes.Length, bindings, footprint);
        }

        private bool TryAlignToSkin(DecalMeshData geometry, Matrix4x4 meshToWorld, out DecalProjection projection)
        {
            var rayToWorld = Matrix4x4.TRS(WorldBounds.center, Quaternion.LookRotation(-skinRayDirection), Vector3.one);
            var meshToRay = rayToWorld.inverse * meshToWorld;
            float facingSign = meshToWorld.determinant < 0f ? -1f : 1f;
            float front = float.NegativeInfinity;
            Vector3 hitNormal = default;
            var positions = geometry.Positions;
            foreach (var triangles in geometry.Submeshes)
            {
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    if ((uint)a >= positions.Length || (uint)b >= positions.Length || (uint)c >= positions.Length) continue;
                    Vector3 p = meshToRay.MultiplyPoint3x4(positions[a]);
                    Vector3 q = meshToRay.MultiplyPoint3x4(positions[b]) - p;
                    Vector3 r = meshToRay.MultiplyPoint3x4(positions[c]) - p;
                    Vector3 normal = Vector3.Cross(q, r);
                    if (normal.z * facingSign <= minFacingCosine * normal.magnitude) continue;

                    float u = (p.y * r.x - p.x * r.y) / normal.z;
                    float v = (p.x * q.y - p.y * q.x) / normal.z;
                    if (u < -1e-5f || v < -1e-5f || u + v > 1.00001f) continue;
                    float z = p.z + u * q.z + v * r.z;
                    if (Mathf.Abs(z) > SkinSearchDistance || z <= front) continue;
                    front = z;
                    hitNormal = normal * facingSign;
                }
            }

            projection = null;
            if (!float.IsFinite(front)) return false;
            projection = new DecalProjection(WorldBounds.center - skinRayDirection * front,
                rayToWorld.MultiplyVector(hitNormal / hitNormal.magnitude), new Vector2(halfSize.x, halfSize.y) * 2f,
                halfSize.z * 2f, roll, minFacingCosine: minFacingCosine);
            return true;
        }

        internal readonly struct Vertex
        {
            internal readonly Vector3 Position, Barycentric;

            internal Vertex(Vector3 position, Vector3 barycentric)
            {
                Position = position;
                Barycentric = barycentric;
            }

            internal static Vertex Between(Vertex a, Vertex b, float t) =>
                new(Vector3.LerpUnclamped(a.Position, b.Position, t), Vector3.LerpUnclamped(a.Barycentric, b.Barycentric, t));
        }

        internal sealed class Workspace
        {
            internal readonly List<Vector3> Vertices = new();
            internal readonly List<int> Indices = new();
            internal readonly List<Vector2> UV = new(), LightmapUVs = new();
            internal readonly Vertex[] Polygon = new Vertex[12], Scratch = new Vertex[12];
        }

        internal Mesh Build(DecalMeshData geometry, Matrix4x4 meshToWorld, Matrix4x4 worldToReceiver,
            int firstSubmesh, int submeshCount, List<DecalSkinVertex> skin, DecalFootprint footprint = null,
            Mesh output = null, Workspace workspace = null, bool useChunks = false)
        {
            Matrix4x4 meshToProjector = worldToProjector * meshToWorld;
            Matrix4x4 projectorToReceiver = worldToReceiver * projectorToWorld;
            Matrix4x4 receiverNormalToWorld = worldToReceiver.transpose;
            bool flip = (worldToReceiver * meshToWorld).determinant < 0f;
            float facingSign = meshToWorld.determinant < 0f ? -1f : 1f;
            var vertices = workspace?.Vertices ?? new List<Vector3>();
            var indices = workspace?.Indices ?? new List<int>();
            var uv = workspace?.UV ?? new List<Vector2>();
            var polygon = workspace?.Polygon ?? new Vertex[12];
            var scratch = workspace?.Scratch ?? new Vertex[12];
            var positions = geometry.Positions;
            var sourceLightmapUVs = geometry.LightmapUVs;
            var lightmapUVs = sourceLightmapUVs?.Length == positions.Length ? workspace?.LightmapUVs ?? new List<Vector2>() : null;
            vertices.Clear();
            indices.Clear();
            uv.Clear();
            lightmapUVs?.Clear();
            var skinTriangles = skin != null ? new List<(int A, int B, int C, int Start, int Count)>() : null;
            var skinPolygon = skin != null ? new List<Vertex>() : null;
            var bounds = new Bounds(Vector3.zero, halfSize * 2f);
            Bounds localBounds = useChunks ? TransformBounds(bounds, meshToProjector.inverse) : default;

            int end = Mathf.Min(geometry.Submeshes.Length, firstSubmesh + submeshCount);
            for (int sub = firstSubmesh; sub < end; sub++)
            {
                var triangles = geometry.Submeshes[sub];
                var chunks = useChunks ? geometry.GetTriangleChunks(sub) : null;
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    if (chunks != null && i % DecalMeshData.ChunkIndices == 0 &&
                        !chunks[i / DecalMeshData.ChunkIndices].Intersects(localBounds))
                    {
                        i += DecalMeshData.ChunkIndices - 3;
                        continue;
                    }
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    if ((uint)a >= positions.Length || (uint)b >= positions.Length || (uint)c >= positions.Length) continue;
                    Vector3 p = meshToProjector.MultiplyPoint3x4(positions[a]);
                    Vector3 q = meshToProjector.MultiplyPoint3x4(positions[b]);
                    Vector3 r = meshToProjector.MultiplyPoint3x4(positions[c]);
                    var triangleBounds = new Bounds();
                    triangleBounds.SetMinMax(Vector3.Min(p, Vector3.Min(q, r)), Vector3.Max(p, Vector3.Max(q, r)));
                    if (!bounds.Intersects(triangleBounds)) continue;
                    Vector3 normal = Vector3.Cross(q - p, r - p);
                    if (normal.z * facingSign <= minFacingCosine * normal.magnitude) continue;

                    polygon[0] = new Vertex(p, Vector3.right);
                    polygon[1] = new Vertex(q, Vector3.up);
                    polygon[2] = new Vertex(r, Vector3.forward);
                    int count = 3;
                    for (int plane = 0; plane < 6 && count >= 3; plane++)
                    {
                        int axis = plane / 2;
                        float sign = (plane & 1) == 0 ? 1f : -1f;
                        count = Clip(polygon, scratch, count, axis, sign, halfSize[axis]);
                        (polygon, scratch) = (scratch, polygon);
                    }
                    if (count < 3) continue;

                    if (skinTriangles != null)
                    {
                        skinTriangles.Add((a, b, c, skinPolygon.Count, count));
                        for (int v = 0; v < count; v++) skinPolygon.Add(polygon[v]);
                    }
                    else AddTriangle(a, b, c, polygon, 0, count);
                }
            }

            if (skinTriangles != null && skinTriangles.Count > 0)
            {
                var selected = SelectSkinSurface(skinTriangles, skinPolygon, positions);
                for (int i = 0; i < skinTriangles.Count; i++)
                {
                    if (!selected[i]) continue;
                    var (a, b, c, start, count) = skinTriangles[i];
                    AddTriangle(a, b, c, skinPolygon, start, count);
                }
            }

            if (indices.Count == 0) return null;
            var mesh = output != null ? output : new Mesh { name = "GPhys decal" };
            if (output != null) mesh.Clear(false);
            IndexFormat format = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            if (mesh.indexFormat != format) mesh.indexFormat = format;
            if (skin != null) mesh.MarkDynamic();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            if (lightmapUVs != null) mesh.SetUVs(1, lightmapUVs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;

            void AddTriangle(int a, int b, int c, IReadOnlyList<Vertex> clipped, int offset, int count)
            {
                int start = vertices.Count;
                Vector3 surfaceNormal = Vector3.Cross(meshToWorld.MultiplyVector(positions[b] - positions[a]),
                    meshToWorld.MultiplyVector(positions[c] - positions[a])).normalized * facingSign;
                Vector3 surfaceOffset = worldToReceiver.MultiplyVector(surfaceNormal * SurfaceOffset);
                int footprintStart = footprint != null ? footprint.Points.Count : 0;
                for (int v = 0; v < count; v++)
                {
                    var vertex = clipped[offset + v];
                    var point = vertex.Position;
                    var weights = vertex.Barycentric;
                    footprint?.Points.Add(new Vector2(weights.y, weights.z));
                    uv.Add(new Vector2(Mathf.Clamp01(point.x / (halfSize.x * 2f) + .5f),
                        Mathf.Clamp01(point.y / (halfSize.y * 2f) + .5f)));
                    if (lightmapUVs != null)
                        lightmapUVs.Add(sourceLightmapUVs[a] * weights.x + sourceLightmapUVs[b] * weights.y +
                            sourceLightmapUVs[c] * weights.z);
                    if (skin == null)
                        vertices.Add(projectorToReceiver.MultiplyPoint3x4(point) + surfaceOffset);
                    else
                    {
                        var binding = new DecalSkinVertex(a, b, c, weights);
                        vertices.Add(binding.Evaluate(positions, worldToReceiver, receiverNormalToWorld));
                        skin.Add(binding);
                    }
                }
                if (footprint != null)
                {
                    var ids = geometry.VertexIds;
                    var key = ids == null ? new Vector3Int(a, b, c) : new Vector3Int(ids[a], ids[b], ids[c]);
                    footprint.Add(key, footprintStart, count);
                }

                for (int v = 1; v < count - 1; v++)
                {
                    indices.Add(start);
                    indices.Add(start + (flip ? v + 1 : v));
                    indices.Add(start + (flip ? v : v + 1));
                }
            }
        }

        private static bool[] SelectSkinSurface(List<(int A, int B, int C, int Start, int Count)> triangles,
            List<Vertex> polygon, Vector3[] positions)
        {
            var edges = new Dictionary<(Vector3, Vector3), int>();
            var parent = new int[triangles.Count];
            int hit = 0;
            float hitDistance = float.PositiveInfinity;
            float hitDepth = float.NegativeInfinity;
            const float AxisTolerance = 1e-8f;
            for (int i = 0; i < triangles.Count; i++)
            {
                var (a, b, c, start, count) = triangles[i];
                parent[i] = i;
                Join(i, positions[a], positions[b]);
                Join(i, positions[b], positions[c]);
                Join(i, positions[c], positions[a]);

                Vector3 nearest = NearestToAxis(polygon, start, count);
                float distance = nearest.x * nearest.x + nearest.y * nearest.y;
                if (distance < hitDistance - AxisTolerance ||
                    Mathf.Abs(distance - hitDistance) <= AxisTolerance && nearest.z > hitDepth)
                {
                    hit = i;
                    hitDistance = distance;
                    hitDepth = nearest.z;
                }
            }

            int hitSurface = Root(hit);
            var selected = new bool[triangles.Count];
            for (int i = 0; i < selected.Length; i++) selected[i] = Root(i) == hitSurface;
            return selected;

            int Root(int index)
            {
                while (parent[index] != index)
                {
                    parent[index] = parent[parent[index]];
                    index = parent[index];
                }
                return index;
            }

            void Join(int index, Vector3 a, Vector3 b)
            {
                if (edges.TryGetValue((a, b), out int other) || edges.TryGetValue((b, a), out other))
                    parent[Root(index)] = Root(other);
                else
                    edges.Add((a, b), index);
            }
        }

        private static Vector3 NearestToAxis(List<Vertex> polygon, int start, int count)
        {
            Vector3 first = polygon[start].Position;
            Vector3 previous = polygon[start + count - 1].Position;
            float minSide = 0f, maxSide = 0f;
            float bestDistance = float.PositiveInfinity;
            Vector3 nearest = first;
            for (int i = start; i < start + count; i++)
            {
                Vector3 next = polygon[i].Position;
                float side = previous.x * next.y - previous.y * next.x;
                minSide = Mathf.Min(minSide, side);
                maxSide = Mathf.Max(maxSide, side);
                Vector3 edge = next - previous;
                float length = edge.x * edge.x + edge.y * edge.y;
                if (length > 0f)
                {
                    float t = Mathf.Clamp01(-(previous.x * edge.x + previous.y * edge.y) / length);
                    Vector3 point = previous + edge * t;
                    float distance = point.x * point.x + point.y * point.y;
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        nearest = point;
                    }
                }
                previous = next;
            }

            if (minSide < -1e-8f && maxSide > 1e-8f) return nearest;
            for (int i = start + 2; i < start + count; i++)
            {
                Vector3 normal = Vector3.Cross(polygon[i - 1].Position - first, polygon[i].Position - first);
                if (Mathf.Abs(normal.z) > 1e-10f)
                    return new Vector3(0f, 0f, Vector3.Dot(normal, first) / normal.z);
            }
            return nearest;
        }

        private static int Clip(Vertex[] input, Vertex[] output, int count, int axis, float sign, float limit)
        {
            int written = 0;
            Vertex previous = input[count - 1];
            float distance = limit - sign * previous.Position[axis];
            for (int i = 0; i < count; i++)
            {
                var current = input[i];
                float next = limit - sign * current.Position[axis];
                if ((distance < 0f) != (next < 0f) && distance != 0f && next != 0f)
                    output[written++] = Vertex.Between(previous, current, distance / (distance - next));
                if (next >= 0f) output[written++] = current;
                previous = current;
                distance = next;
            }
            return written;
        }
    }

    // finds where a shot meets the skin, or the closest bit of skin facing it when it goes past.
    internal sealed class DecalSkinSearch
    {
        // hitboxes can sit under the skin, so look a little before the hit as well.
        private const float Before = .5f;
        private readonly Vector3 origin, direction;
        private readonly List<(DecalMeshData Geometry, Matrix4x4 ToWorld)> skins = new();

        internal DecalSkinSearch(Vector3 origin, Vector3 direction)
        {
            this.origin = origin;
            this.direction = direction;
        }

        internal void Add(DecalMeshData geometry, Matrix4x4 meshToWorld) => skins.Add((geometry, meshToWorld));

        internal bool Find(out Vector3 point, out Vector3 normal)
        {
            if (Cast(origin, out point, out normal, out var nearest, out var nearestNormal)) return true;
            if (nearestNormal == Vector3.zero) return false;
            // something can still be in front of the closest triangle.
            var start = nearest - direction * Vector3.Dot(nearest - origin, direction);
            if (Cast(start, out point, out normal, out _, out _)) return true;
            point = nearest;
            normal = nearestNormal;
            return true;
        }

        private bool Cast(Vector3 start, out Vector3 point, out Vector3 normal, out Vector3 nearest, out Vector3 nearestNormal)
        {
            point = normal = nearest = nearestNormal = Vector3.zero;
            float first = float.PositiveInfinity, closest = float.PositiveInfinity;
            var worldToRay = Matrix4x4.TRS(start, Quaternion.LookRotation(direction), Vector3.one).inverse;
            foreach (var (geometry, toWorld) in skins)
            {
                var meshToRay = worldToRay * toWorld;
                float facingSign = toWorld.determinant < 0f ? -1f : 1f;
                var positions = new Vector3[geometry.Positions.Length];
                for (int i = 0; i < positions.Length; i++) positions[i] = meshToRay.MultiplyPoint3x4(geometry.Positions[i]);
                foreach (var triangles in geometry.Submeshes)
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    Vector3 p = positions[triangles[i]];
                    Vector3 q = positions[triangles[i + 1]] - p, r = positions[triangles[i + 2]] - p;
                    Vector3 facing = Vector3.Cross(q, r) * facingSign;
                    if (facing.z >= -1e-12f) continue;

                    float area = facing.z * facingSign;
                    float u = (p.y * r.x - p.x * r.y) / area;
                    float v = (p.x * q.y - p.y * q.x) / area;
                    if (u >= -1e-5f && v >= -1e-5f && u + v <= 1.00001f)
                    {
                        float z = p.z + u * q.z + v * r.z;
                        if (z < -Before || z >= first) continue;
                        first = z;
                        point = start + direction * z;
                        normal = facing;
                        continue;
                    }
                    Vector3 middle = p + (q + r) / 3f;
                    float distance = middle.x * middle.x + middle.y * middle.y;
                    if (middle.z < -Before || distance >= closest) continue;
                    closest = distance;
                    nearest = middle;
                    nearestNormal = facing;
                }
            }
            var rayToWorld = worldToRay.inverse;
            normal = rayToWorld.MultiplyVector(normal / Mathf.Max(normal.magnitude, 1e-20f));
            nearest = rayToWorld.MultiplyPoint3x4(nearest);
            nearestNormal = rayToWorld.MultiplyVector(nearestNormal / Mathf.Max(nearestNormal.magnitude, 1e-20f));
            return float.IsFinite(first);
        }
    }

    internal sealed class DecalFootprint
    {
        private readonly Dictionary<Vector3Int, (int Start, int Count)> triangles = new();
        internal readonly List<Vector2> Points = new();

        internal void Add(Vector3Int triangle, int start, int count)
        {
            float area = 0f;
            Vector2 origin = Points[start];
            for (int i = start + 1; i < start + count - 1; i++)
            {
                Vector2 a = Points[i] - origin, b = Points[i + 1] - origin;
                area += a.x * b.y - a.y * b.x;
            }
            if (Mathf.Abs(area) > 1e-9f) triangles[triangle] = (start, count);
        }

        internal bool Overlaps(DecalFootprint other)
        {
            if (triangles.Count > other.triangles.Count) return other.Overlaps(this);
            foreach (var triangle in triangles)
            {
                if (!other.triangles.TryGetValue(triangle.Key, out var patch)) continue;
                if (!Separated(Points, triangle.Value, other.Points, patch) &&
                    !Separated(other.Points, patch, Points, triangle.Value))
                    return true;
            }
            return false;
        }

        private static bool Separated(List<Vector2> a, (int Start, int Count) first,
            List<Vector2> b, (int Start, int Count) second)
        {
            const float Tolerance = 1e-6f;
            int end = first.Start + first.Count;
            Vector2 previous = a[end - 1];
            for (int i = first.Start; i < end; i++)
            {
                Vector2 edge = a[i] - previous;
                previous = a[i];
                float length = edge.magnitude;
                if (length <= Tolerance) continue;

                var axis = new Vector2(-edge.y, edge.x) / length;
                var (minA, maxA) = Range(a, first, axis);
                var (minB, maxB) = Range(b, second, axis);
                if (Mathf.Min(maxA, maxB) - Mathf.Max(minA, minB) <= Tolerance) return true;
            }
            return false;
        }

        private static (float Min, float Max) Range(List<Vector2> points, (int Start, int Count) patch, Vector2 axis)
        {
            float min = Vector2.Dot(points[patch.Start], axis), max = min;
            for (int i = patch.Start + 1; i < patch.Start + patch.Count; i++)
            {
                float value = Vector2.Dot(points[i], axis);
                min = Mathf.Min(min, value);
                max = Mathf.Max(max, value);
            }
            return (min, max);
        }
    }

    internal readonly struct DecalSkinVertex
    {
        private readonly int a, b, c;
        private readonly Vector3 weight;

        internal DecalSkinVertex(int a, int b, int c, Vector3 weight)
        {
            this.a = a;
            this.b = b;
            this.c = c;
            this.weight = weight;
        }

        internal Vector3 Evaluate(IReadOnlyList<Vector3> positions, Matrix4x4 worldToReceiver, Matrix4x4 normalToWorld)
        {
            Vector3 p = positions[a], q = positions[b], r = positions[c];
            Vector3 point = p * weight.x + q * weight.y + r * weight.z;
            Vector3 normal = normalToWorld.MultiplyVector(Vector3.Cross(q - p, r - p));
            float length = normal.magnitude;
            return length > 0f ? point + worldToReceiver.MultiplyVector(normal * (DecalProjection.SurfaceOffset / length)) : point;
        }
    }

    internal sealed class DecalSkinPose : MonoBehaviour
    {
        private static readonly List<DecalSkinPose> Active = new();
        private static readonly Plane[] Frustum = new Plane[6];
        private static readonly Plane[] RightEyeFrustum = new Plane[6];

        internal SkinnedMeshRenderer Renderer;
        private Mesh baked;
        private readonly List<DecalPiece> pieces = new();
        private readonly List<Vector3> positions = new();
        private int lastRenderedFrame = -1;

        internal Mesh Bake()
        {
            if (baked == null) baked = new Mesh { name = "GPhys decal skin pose" };
            Renderer.BakeMesh(baked, useScale: true);
            return baked;
        }

        internal void Retain(DecalPiece piece)
        {
            if (pieces.Count == 0 && isActiveAndEnabled) Register();
            pieces.Add(piece);
        }

        internal void Release(DecalPiece piece)
        {
            pieces.Remove(piece);
            ReleaseIfUnused();
        }

        internal void ReleaseIfUnused()
        {
            if (pieces.Count > 0) return;
            Unregister();
            if (baked != null) Destroy(baked);
            baked = null;
            positions.Clear();
            positions.TrimExcess();
        }

        private void OnEnable()
        {
            lastRenderedFrame = -1;
            if (pieces.Count > 0) Register();
        }

        private void OnDisable() => Unregister();

        private void Register()
        {
            if (Active.Count == 0)
            {
                RenderPipelineManager.beginContextRendering += RefreshBeforeSrpCull;
                Camera.onPreCull += RefreshBeforeBuiltinCull;
            }
            Active.Add(this);
        }

        private void Unregister()
        {
            if (Active.Remove(this) && Active.Count == 0)
            {
                RenderPipelineManager.beginContextRendering -= RefreshBeforeSrpCull;
                Camera.onPreCull -= RefreshBeforeBuiltinCull;
            }
        }

        private static void RefreshBeforeSrpCull(ScriptableRenderContext context, List<Camera> cameras)
        {
            int frame = Time.frameCount;
            foreach (var camera in cameras) RefreshForCamera(camera, frame);
        }

        private static void RefreshBeforeBuiltinCull(Camera camera)
        {
            if (GraphicsSettings.currentRenderPipeline == null) RefreshForCamera(camera, Time.frameCount);
        }

        private static void RefreshForCamera(Camera camera, int frame)
        {
            if (camera == null) return;
            int layers = camera.cullingMask;
            bool havePlanes = false;
            bool stereo = false;
            foreach (var pose in Active)
            {
                if (pose.lastRenderedFrame == frame || pose.Renderer == null ||
                    (layers & (1 << pose.gameObject.layer)) == 0)
                    continue;

                if (!havePlanes)
                {
                    stereo = camera.stereoEnabled;
                    if (stereo)
                    {
                        CalculateEyeFrustum(camera, Camera.StereoscopicEye.Left, Frustum);
                        CalculateEyeFrustum(camera, Camera.StereoscopicEye.Right, RightEyeFrustum);
                    }
                    else GeometryUtility.CalculateFrustumPlanes(camera, Frustum);
                    havePlanes = true;
                }

                if (pose.IsInView(stereo)) pose.RefreshDecals(frame);
            }
        }

        private static void CalculateEyeFrustum(Camera camera, Camera.StereoscopicEye eye, Plane[] planes) =>
            GeometryUtility.CalculateFrustumPlanes(camera.GetStereoProjectionMatrix(eye) * camera.GetStereoViewMatrix(eye), planes);

        private static bool IsInFrustum(Bounds bounds, bool stereo) =>
            GeometryUtility.TestPlanesAABB(Frustum, bounds) ||
            (stereo && GeometryUtility.TestPlanesAABB(RightEyeFrustum, bounds));

        private bool IsInView(bool stereo)
        {
            if (IsInFrustum(Renderer.bounds, stereo)) return true;
            foreach (var piece in pieces)
                if (piece != null && piece.isActiveAndEnabled && piece.DecalRenderer.enabled &&
                    IsInFrustum(piece.DecalRenderer.bounds, stereo))
                    return true;
            return false;
        }

        private void RefreshDecals(int frame)
        {
            lastRenderedFrame = frame;
            bool refreshed = false;
            foreach (var piece in pieces)
            {
                if (piece == null || !piece.isActiveAndEnabled || !piece.UpdateVisibility()) continue;
                if (!refreshed)
                {
                    Bake().GetVertices(positions);
                    refreshed = true;
                }
                piece.ApplyPose(positions);
            }
        }

        private void OnDestroy()
        {
            if (baked != null) Destroy(baked);
        }
    }

    internal sealed class DecalPiece : MonoBehaviour
    {
        internal DecalInstance Owner;
        internal Mesh Mesh;
        internal Renderer Receiver;
        internal Object ContactSurface;
        internal DecalFootprint Footprint;
        internal MeshFilter MeshFilter;
        internal Mesh Source;
        internal MeshRenderer DecalRenderer;
        internal DecalSkinPose Skin;
        internal List<DecalSkinVertex> Bindings;
        private Vector3[] deformed;

        private void LateUpdate()
        {
            if (Skin == null) UpdateVisibility();
        }

        internal bool UpdateVisibility()
        {
            if ((MeshFilter != null && MeshFilter.sharedMesh != Source) ||
                (Skin != null && (Skin.Renderer == null || Skin.Renderer.sharedMesh != Source)))
            {
                DecalRenderer.enabled = false;
                Destroy(gameObject);
                return false;
            }
            if (Receiver != null) DecalRenderer.enabled = Receiver.enabled && !Receiver.forceRenderingOff;
            return DecalRenderer.enabled;
        }

        internal void ApplyPose(IReadOnlyList<Vector3> positions)
        {
            bool changed = deformed == null;
            deformed ??= new Vector3[Bindings.Count];
            Matrix4x4 worldToReceiver = transform.worldToLocalMatrix;
            Matrix4x4 normalToWorld = worldToReceiver.transpose;
            for (int i = 0; i < deformed.Length; i++)
            {
                Vector3 position = Bindings[i].Evaluate(positions, worldToReceiver, normalToWorld);
                changed |= !deformed[i].Equals(position);
                deformed[i] = position;
            }
            if (!changed) return;
            Mesh.vertices = deformed;
            Mesh.RecalculateBounds();
            Mesh.RecalculateNormals();
            Mesh.RecalculateTangents();
        }

        private void OnDestroy()
        {
            if (Skin != null) Skin.Release(this);
            if (Mesh != null) Destroy(Mesh);
            if (Owner != null && !Owner.Cancelled) Owner.Remove(this);
        }
    }

    internal sealed class DecalInstance : MonoBehaviour
    {
        private static readonly LinkedList<DecalInstance> Active = new();

        internal static void CollectPieces(List<DecalPiece> into)
        {
            foreach (var instance in Active)
            {
                if (!instance) continue;
                foreach (var piece in instance.pieces)
                    if (piece) into.Add(piece);
            }
        }
        private static long nextOrder;
        private readonly List<DecalPiece> pieces = new();
        private LinkedListNode<DecalInstance> node;
        private string group;
        private long order;
        internal Color32? VertexColor;
        internal bool Persistent;
        internal int Pending;
        internal bool IsCollecting = true;
        internal bool Cancelled { get; private set; }

        internal void Initialize(string group)
        {
            this.group = string.IsNullOrWhiteSpace(group) ? null : group;
            order = ++nextOrder;
        }

        internal DecalFootprint CreateFootprint() => group != null ? new DecalFootprint() : null;

        internal void Add(DecalPiece piece)
        {
            pieces.Add(piece);
            if (group != null) piece.gameObject.SetActive(false);
        }

        internal void Remove(DecalPiece piece)
        {
            pieces.Remove(piece);
            if (!IsCollecting && Pending == 0 && pieces.Count == 0) Cancel();
        }

        internal void CompleteProjection()
        {
            if (Cancelled || IsCollecting || Pending != 0 || node != null) return;
            int limit = DecalSystem.MaxActiveDecals;
            if (pieces.Count == 0 || limit <= 0)
            {
                Cancel();
                return;
            }

            if (group != null)
            {
                for (var entry = Active.Last; entry != null;)
                {
                    var other = entry.Value;
                    entry = entry.Previous;
                    if (other.group != group || !Overlaps(other)) continue;
                    if (other.order > order)
                    {
                        Cancel();
                        return;
                    }
                    other.Cancel();
                }
                foreach (var piece in pieces)
                    if (piece != null) piece.gameObject.SetActive(true);
            }

            var previous = Active.Last;
            while (previous != null && previous.Value.order > order) previous = previous.Previous;
            node = previous == null ? Active.AddFirst(this) : Active.AddAfter(previous, this);
            while (Active.Count > limit)
            {
                var oldest = Active.First;
                while (oldest != null && oldest.Value.Persistent) oldest = oldest.Next;
                if (oldest == null) break;
                oldest.Value.Cancel();
            }
        }

        private bool Overlaps(DecalInstance other)
        {
            foreach (var piece in pieces)
            {
                if (piece == null || piece.ContactSurface == null || piece.Footprint == null) continue;
                foreach (var otherPiece in other.pieces)
                    if (otherPiece != null && piece.ContactSurface == otherPiece.ContactSurface &&
                        piece.Source == otherPiece.Source && otherPiece.Footprint != null &&
                        piece.Footprint.Overlaps(otherPiece.Footprint))
                        return true;
            }
            return false;
        }

        private void Cancel()
        {
            Cancelled = true;
            Unregister();
            foreach (var piece in pieces)
                if (piece != null) piece.gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void Unregister()
        {
            if (node == null) return;
            Active.Remove(node);
            node = null;
        }

        private void OnDestroy()
        {
            Cancelled = true;
            Unregister();
            foreach (var piece in pieces)
                if (piece != null) Destroy(piece.gameObject);
        }
    }
}
