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
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GPhys.Types
{
    [DisallowMultipleComponent]
    public sealed class RealtimeDecalProjector : MonoBehaviour
    {
        public Material Material;
        public Vector2 Size = Vector2.one;
        [Min(.001f)] public float Depth = 1f;
        public LayerMask ReceiverLayers = Physics.DefaultRaycastLayers;

        private static readonly List<RealtimeDecalProjector> Active = new();
        private static readonly Plane[] Frustum = new Plane[6], RightEyeFrustum = new Plane[6];
        private readonly Dictionary<Object, Receiver> receivers = new();
        private readonly List<Object> expired = new();
        private readonly List<Renderer> childRenderers = new();
        private readonly Dictionary<Transform, bool> groups = new();
        private readonly DecalProjection.Workspace workspace = new();
        private Collider[] colliders = new Collider[16];
        private DecalProjection projection;
        private Vector3 position;
        private Quaternion rotation;
        private Vector2 size;
        private float depth;
        private int frame = -1, query;

        public static RealtimeDecalProjector Create(Material material, Vector3 position, Quaternion rotation, Vector2 size, float depth)
        {
            var projector = new GameObject("Realtime decal projector").AddComponent<RealtimeDecalProjector>();
            projector.transform.SetPositionAndRotation(position, rotation);
            projector.Material = material;
            projector.Size = size;
            projector.Depth = depth;
            return projector;
        }

        public static void Prewarm(Mesh mesh)
        {
            if (mesh != null) DecalMeshReader.Read(mesh, _ => { }, cacheReadable: true);
        }

        public void Refresh()
        {
            if (isActiveAndEnabled) UpdateReceivers();
        }

        private void OnEnable()
        {
            if (Active.Count == 0)
            {
                RenderPipelineManager.beginContextRendering += BeforeContext;
                Camera.onPreCull += BeforeBuiltinCamera;
            }
            Active.Add(this);
            frame = -1;
        }

        private void OnDisable()
        {
            Active.Remove(this);
            ClearReceivers();
            if (Active.Count != 0) return;
            RenderPipelineManager.beginContextRendering -= BeforeContext;
            Camera.onPreCull -= BeforeBuiltinCamera;
        }

        private static void BeforeContext(ScriptableRenderContext context, List<Camera> cameras)
        {
            foreach (var camera in cameras) RefreshVisible(camera);
        }

        private static void BeforeBuiltinCamera(Camera camera)
        {
            if (GraphicsSettings.currentRenderPipeline == null) RefreshVisible(camera);
        }

        private static void RefreshVisible(Camera camera)
        {
            bool stereo = camera.stereoEnabled;
            if (stereo)
            {
                CalculateEye(camera, Camera.StereoscopicEye.Left, Frustum);
                CalculateEye(camera, Camera.StereoscopicEye.Right, RightEyeFrustum);
            }
            else GeometryUtility.CalculateFrustumPlanes(camera, Frustum);

            foreach (var projector in Active)
            {
                if (projector.frame == Time.frameCount) continue;
                bool moved = projector.UpdateVolume();
                if (projector.projection == null || projector.Material == null)
                {
                    projector.ClearReceivers();
                    continue;
                }
                Bounds bounds = projector.projection.WorldBounds;
                if (GeometryUtility.TestPlanesAABB(Frustum, bounds) ||
                    (stereo && GeometryUtility.TestPlanesAABB(RightEyeFrustum, bounds)))
                    projector.UpdateReceivers(moved);
                else if (moved)
                    projector.ClearReceivers();
            }
        }

        private static void CalculateEye(Camera camera, Camera.StereoscopicEye eye, Plane[] planes) =>
            GeometryUtility.CalculateFrustumPlanes(camera.GetStereoProjectionMatrix(eye) * camera.GetStereoViewMatrix(eye), planes);

        private bool UpdateVolume()
        {
            if (!float.IsFinite(Size.x) || !float.IsFinite(Size.y) || !float.IsFinite(Depth) ||
                Size.x <= 0f || Size.y <= 0f || Depth <= 0f)
            {
                projection = null;
                return false;
            }

            var transform = this.transform;
            if (projection != null && position.Equals(transform.position) && rotation.Equals(transform.rotation) &&
                size.Equals(Size) && depth.Equals(Depth)) return false;
            position = transform.position;
            rotation = transform.rotation;
            size = Size;
            depth = Depth;
            projection = DecalProjection.Forward(position, rotation, size, depth);
            return true;
        }

        private void UpdateReceivers(bool moved = false)
        {
            frame = Time.frameCount;
            moved |= UpdateVolume();
            if (projection == null || Material == null)
            {
                ClearReceivers();
                return;
            }

            int count = projection.FindReceivers(colliders, ReceiverLayers);
            while (count == colliders.Length)
            {
                colliders = new Collider[colliders.Length * 2];
                count = projection.FindReceivers(colliders, ReceiverLayers);
            }

            query++;
            groups.Clear();
            for (int i = 0; i < count; i++)
            {
                var collider = colliders[i];
                colliders[i] = null;
                if (collider != null) Gather(collider);
            }

            expired.Clear();
            foreach (var candidate in receivers)
            {
                if (candidate.Key == null || candidate.Value.LastQuery != query)
                    expired.Add(candidate.Key);
                else
                    candidate.Value.Update(this, moved);
            }
            foreach (var key in expired)
            {
                receivers[key].Dispose();
                receivers.Remove(key);
            }
            expired.Clear();
        }

        private void Gather(Collider collider)
        {
            if (TryAdd(collider.GetComponentInParent<SkinnedMeshRenderer>()) ||
                TryAdd(collider.GetComponentInParent<MeshRenderer>())) return;

            var body = collider.attachedRigidbody;
            var npc = collider.GetComponentInParent<GNPC>();
            Transform group = npc != null ? npc.transform : body != null ? body.transform : collider.transform;
            if (!groups.TryGetValue(group, out bool found))
            {
                group.GetComponentsInChildren(false, childRenderers);
                foreach (var renderer in childRenderers) found |= TryAdd(renderer);
                childRenderers.Clear();
                groups.Add(group, found);
            }
            if (!found && (collider is BoxCollider || collider is MeshCollider || collider is TerrainCollider))
                Touch(collider, null, collider);
        }

        private bool TryAdd(Renderer renderer)
        {
            if (renderer == null || !renderer.enabled || renderer.forceRenderingOff ||
                renderer.GetComponent<DecalPiece>() != null || renderer.GetComponent<RealtimeDecalMesh>() != null)
                return false;

            if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh != null)
                Touch(renderer, renderer, null);
            else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh != null)
                Touch(renderer, renderer, null);
            else
                return false;
            return true;
        }

        private void Touch(Object key, Renderer renderer, Collider collider)
        {
            if (!receivers.TryGetValue(key, out var receiver))
                receivers.Add(key, receiver = new Receiver(renderer, collider));
            receiver.LastQuery = query;
        }

        private void ClearReceivers()
        {
            foreach (var receiver in receivers.Values) receiver.Dispose();
            receivers.Clear();
            groups.Clear();
        }

        private sealed class Receiver
        {
            private readonly Renderer renderer;
            private readonly Collider collider;
            private readonly Transform parent;
            private readonly SkinnedMeshRenderer skin;
            private readonly MeshFilter filter;
            private List<Vector3> posedVertices;
            private Mesh source, bake, output;
            private DecalMeshData geometry;
            private MeshRenderer piece;
            private Matrix4x4 lastTransform;
            private bool dirty = true, disposed, loading;
            private float retryAt;
            internal int LastQuery;

            internal Receiver(Renderer renderer, Collider collider)
            {
                this.renderer = renderer;
                this.collider = collider;
                parent = renderer != null ? renderer.transform : collider.transform;
                skin = renderer as SkinnedMeshRenderer;
                if (renderer is MeshRenderer) filter = renderer.GetComponent<MeshFilter>();
            }

            internal void Update(RealtimeDecalProjector projector, bool moved)
            {
                var volume = projector.projection;
                Bounds bounds = renderer != null ? renderer.bounds : collider.bounds;
                if (!bounds.Intersects(volume.WorldBounds))
                {
                    if (piece != null) piece.enabled = false;
                    dirty = true;
                    return;
                }

                Matrix4x4 meshToWorld = renderer is MeshRenderer ? renderer.localToWorldMatrix : parent.localToWorldMatrix;
                var current = skin != null ? skin.sharedMesh : filter != null ? filter.sharedMesh : (collider as MeshCollider)?.sharedMesh;
                if (source != current)
                {
                    source = current;
                    geometry = null;
                    dirty = true;
                    loading = false;
                    retryAt = 0f;
                }
                if (source != null && skin == null && geometry == null && !loading && Time.unscaledTime >= retryAt)
                {
                    loading = true;
                    var requested = source;
                    DecalMeshReader.Read(requested, result =>
                    {
                        if (disposed || source != requested) return;
                        loading = false;
                        geometry = result;
                        if (result == null) retryAt = Time.unscaledTime + .25f;
                        dirty = true;
                    }, cacheReadable: true);
                }

                if (collider is BoxCollider box)
                {
                    meshToWorld *= Matrix4x4.TRS(box.center, Quaternion.identity, box.size);
                    geometry = DecalSystem.BoxGeometry;
                }
                else if (collider is TerrainCollider terrain && (moved || dirty || !lastTransform.Equals(meshToWorld)))
                    geometry = DecalSystem.TerrainGeometry(terrain, volume.WorldBounds, parent.worldToLocalMatrix);

                if (skin != null) BakeSkin();
                if (piece != null && piece.sharedMaterial != projector.Material) piece.sharedMaterial = projector.Material;
                if (!dirty && !moved && lastTransform.Equals(meshToWorld)) return;
                lastTransform = meshToWorld;
                dirty = false;
                if (geometry == null)
                {
                    if (piece != null) piece.enabled = false;
                    return;
                }

                int first = renderer is MeshRenderer mr && mr.isPartOfStaticBatch ? mr.subMeshStartIndex : 0;
                int count = renderer is MeshRenderer batched && batched.isPartOfStaticBatch ?
                    batched.sharedMaterials.Length : geometry.Submeshes.Length;
                if (output == null)
                {
                    output = new Mesh { name = "GPhys realtime decal geometry" };
                    output.MarkDynamic();
                }
                bool visible = volume.Build(geometry, meshToWorld, parent.worldToLocalMatrix, first, count, null,
                    output: output, workspace: projector.workspace, useChunks: skin == null) != null;
                if (visible && piece == null) CreatePiece(projector.Material);
                if (piece != null) piece.enabled = visible;
            }

            private void BakeSkin()
            {
                if (source == null) return;
                bake ??= new Mesh { name = "GPhys realtime skin pose" };
                skin.BakeMesh(bake, useScale: true);
                if (geometry == null || geometry.Positions.Length != bake.vertexCount || geometry.Submeshes.Length != bake.subMeshCount)
                    geometry = DecalMeshData.FromCpu(bake);
                else
                {
                    posedVertices ??= new List<Vector3>(bake.vertexCount);
                    bake.GetVertices(posedVertices);
                    posedVertices.CopyTo(geometry.Positions);
                }
                dirty = true;
            }

            private void CreatePiece(Material material)
            {
                var child = new GameObject("Realtime decal mesh", typeof(MeshFilter), typeof(MeshRenderer), typeof(RealtimeDecalMesh));
                child.hideFlags = HideFlags.DontSave;
                child.layer = parent.gameObject.layer;
                child.transform.SetParent(parent, false);
                child.GetComponent<MeshFilter>().sharedMesh = output;
                piece = child.GetComponent<MeshRenderer>();
                piece.sharedMaterial = material;
                piece.shadowCastingMode = ShadowCastingMode.Off;
                piece.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                if (renderer != null) piece.renderingLayerMask = renderer.renderingLayerMask;
            }

            internal void Dispose()
            {
                disposed = true;
                if (piece != null)
                {
                    piece.enabled = false;
                    Destroy(piece.gameObject);
                }
                if (output != null) Destroy(output);
                if (bake != null) Destroy(bake);
            }
        }
    }

    internal sealed class RealtimeDecalMesh : MonoBehaviour { }
}
