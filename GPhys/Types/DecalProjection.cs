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

        internal DecalProjection(Vector3 point, Vector3 normal, Vector2 size, float depth, float roll,
            Vector3 shotDirection = default)
        {
            this.roll = roll;
            var rotation = Quaternion.LookRotation(normal) * Quaternion.AngleAxis(roll, Vector3.forward);
            projectorToWorld = Matrix4x4.TRS(point, rotation, Vector3.one);
            worldToProjector = projectorToWorld.inverse;
            halfSize = new Vector3(size.x, size.y, depth) * .5f;
            Vector3 worldExtents = Abs(rotation * (Vector3.right * halfSize.x)) +
                Abs(rotation * (Vector3.up * halfSize.y)) + Abs(rotation * (Vector3.forward * halfSize.z));
            WorldBounds = new Bounds(point, worldExtents * 2f);
            float directionLength = shotDirection.sqrMagnitude;
            skinRayDirection = float.IsFinite(directionLength) && directionLength > .0001f ? shotDirection.normalized : -normal;
            var skinBounds = WorldBounds;
            skinBounds.Encapsulate(point - skinRayDirection * SkinSearchDistance);
            skinBounds.Encapsulate(point + skinRayDirection * SkinSearchDistance);
            SkinSearchBounds = skinBounds;
        }

        private static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        internal Mesh BuildOnSkin(DecalMeshData geometry, Matrix4x4 meshToWorld, Matrix4x4 worldToReceiver,
            List<DecalSkinVertex> bindings)
        {
            var projection = TryAlignToSkin(geometry, meshToWorld, out var aligned) ? aligned : this;
            return projection.Build(geometry, meshToWorld, worldToReceiver, 0, geometry.Submeshes.Length, bindings);
        }

        private bool TryAlignToSkin(DecalMeshData geometry, Matrix4x4 meshToWorld, out DecalProjection projection)
        {
            // The physics hit can be on either side of the coat. Trace a short segment of the shot through the baked pose.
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
                    if (normal.z * facingSign <= MinFacingCosine * normal.magnitude) continue;

                    // Intersect the Z axis by solving the triangle's two barycentric coordinates in XY.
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
                rayToWorld.MultiplyVector(hitNormal / hitNormal.magnitude), new Vector2(halfSize.x, halfSize.y) * 2f, halfSize.z * 2f, roll);
            return true;
        }

        private readonly struct Vertex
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

        internal Mesh Build(DecalMeshData geometry, Matrix4x4 meshToWorld, Matrix4x4 worldToReceiver,
            int firstSubmesh, int submeshCount, List<DecalSkinVertex> skin)
        {
            Matrix4x4 meshToProjector = worldToProjector * meshToWorld;
            Matrix4x4 projectorToReceiver = worldToReceiver * projectorToWorld;
            Matrix4x4 receiverNormalToWorld = worldToReceiver.transpose;
            bool flip = (worldToReceiver * meshToWorld).determinant < 0f;
            float facingSign = meshToWorld.determinant < 0f ? -1f : 1f;
            var vertices = new List<Vector3>();
            var indices = new List<int>();
            var uv = new List<Vector2>();
            var polygon = new Vertex[12];
            var scratch = new Vertex[12];
            var positions = geometry.Positions;
            var sourceLightmapUVs = geometry.LightmapUVs;
            var lightmapUVs = sourceLightmapUVs?.Length == positions.Length ? new List<Vector2>() : null;
            var skinTriangles = skin != null ? new List<(int A, int B, int C, int Start, int Count)>() : null;
            var skinPolygon = skin != null ? new List<Vertex>() : null;
            var bounds = new Bounds(Vector3.zero, halfSize * 2f);

            int end = Mathf.Min(geometry.Submeshes.Length, firstSubmesh + submeshCount);
            for (int sub = firstSubmesh; sub < end; sub++)
            {
                var triangles = geometry.Submeshes[sub];
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    if ((uint)a >= positions.Length || (uint)b >= positions.Length || (uint)c >= positions.Length) continue;
                    Vector3 p = meshToProjector.MultiplyPoint3x4(positions[a]);
                    Vector3 q = meshToProjector.MultiplyPoint3x4(positions[b]);
                    Vector3 r = meshToProjector.MultiplyPoint3x4(positions[c]);
                    var triangleBounds = new Bounds();
                    triangleBounds.SetMinMax(Vector3.Min(p, Vector3.Min(q, r)), Vector3.Max(p, Vector3.Max(q, r)));
                    if (!bounds.Intersects(triangleBounds)) continue;
                    Vector3 normal = Vector3.Cross(q - p, r - p);
                    if (normal.z * facingSign <= MinFacingCosine * normal.magnitude) continue;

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
            var mesh = new Mesh { name = "GPhys decal", indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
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
                for (int v = 0; v < count; v++)
                {
                    var vertex = clipped[offset + v];
                    var point = vertex.Position;
                    var weights = vertex.Barycentric;
                    uv.Add(new Vector2(Mathf.Clamp01(point.x / (halfSize.x * 2f) + .5f),
                        Mathf.Clamp01(point.y / (halfSize.y * 2f) + .5f)));
                    if (lightmapUVs != null)
                        lightmapUVs.Add(sourceLightmapUVs[a] * weights.x + sourceLightmapUVs[b] * weights.y +
                            sourceLightmapUVs[c] * weights.z);
                    if (skin == null)
                        vertices.Add(projectorToReceiver.MultiplyPoint3x4(point + Vector3.forward * SurfaceOffset));
                    else
                    {
                        var binding = new DecalSkinVertex(a, b, c, weights);
                        vertices.Add(binding.Evaluate(positions, worldToReceiver, receiverNormalToWorld));
                        skin.Add(binding);
                    }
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
            // Join by edge positions so a UV seam does not split a visible patch.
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
            // Keep triangle coordinates for both lightmap UVs and skinned deformation.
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
            // Vector3.normalized rounds tiny triangle normals to zero on scaled imports.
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
            // A stale decal can still be on screen just after its receiver moves out of view.
            foreach (var piece in pieces)
                if (piece != null && piece.isActiveAndEnabled && piece.DecalRenderer.enabled &&
                    IsInFrustum(piece.DecalRenderer.bounds, stereo))
                    return true;
            return false;
        }

        private void RefreshDecals(int frame)
        {
            // The first camera that can see this rig gets a fresh pose. Other passes reuse it.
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
            if (Owner != null && !Owner.Cancelled) Owner.Remove(gameObject);
        }
    }

    internal sealed class DecalInstance : MonoBehaviour
    {
        private static readonly LinkedList<DecalInstance> Active = new();
        private readonly List<GameObject> pieces = new();
        private LinkedListNode<DecalInstance> node;
        internal Color32? VertexColor;
        internal int Pending;
        internal bool IsCollecting = true;
        internal bool HasOutput => Pending > 0 || pieces.Count > 0;
        internal bool Cancelled { get; private set; }

        internal void Register(int limit)
        {
            node = Active.AddLast(this);
            while (Active.Count > limit) Active.First.Value.Cancel();
        }

        internal void Add(GameObject piece) => pieces.Add(piece);

        internal void Remove(GameObject piece)
        {
            pieces.Remove(piece);
            DropIfEmpty();
        }

        internal void DropIfEmpty()
        {
            if (!IsCollecting && !HasOutput) Cancel();
        }

        private void Cancel()
        {
            Cancelled = true;
            Unregister();
            foreach (var piece in pieces)
                if (piece != null) piece.SetActive(false);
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
                if (piece != null) Destroy(piece);
        }
    }
}
