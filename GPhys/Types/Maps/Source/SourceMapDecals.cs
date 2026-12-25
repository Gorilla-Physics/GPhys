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

namespace GPhys.Types.Maps.Source
{
    using System.Collections.Generic;
    using GPhys.Types.Maps.GoldSrc;
    using UnityEngine;
    using UnityEngine.Rendering;

    internal sealed partial class SourceGeometry
    {
        internal sealed class DecalBatch
        {
            internal readonly Dictionary<Mesh, (DecalMeshData Data, Material[] Materials)> Receivers = new();
            internal readonly DecalProjection.Workspace Workspace = new();
            internal readonly RaycastHit[] Hits = new RaycastHit[32];
        }

        internal void ProjectDecal(SourceBsp.Entity entity, Vector3 point, DecalBatch batch) =>
            ProjectDecal(entity.Keys.Get("texture"), point, batch);

        internal void ProjectDecal(string texture, Vector3 point, DecalBatch batch)
        {
            string name = SourceContent.Normalize(texture);
            var surface = content.Material(name);
            var image = surface.Texture;
            if (!image) return;

            Vector3 delta = SourceBsp.Direction(Vector3.one) * (5 * SourceBsp.Units);
            MeshFilter receiver = null;
            Vector3 normal = default;
            float best = float.PositiveInfinity;
            // unity ignores the back faces on the way out of a wall.
            Probe(delta);
            Probe(-delta);
            if (!receiver || !receiver.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) return;
            var mesh = receiver.sharedMesh;
            if (!batch.Receivers.TryGetValue(mesh, out var target))
                batch.Receivers.Add(mesh, target = (DecalMeshData.FromCpu(mesh), renderer.sharedMaterials));
            Vector2 size = new Vector2(image.width, image.height) * (SourceBsp.Units * surface.Number("$decalscale", 1));
            if (size.x <= 0 || size.y <= 0) return;
            var projector = new DecalProjection(point, normal, size, 8 * SourceBsp.Units, 0);
            var transform = receiver.transform;
            for (int i = 0; i < target.Materials.Length; i++)
            {
                var piece = projector.Build(target.Data, transform.localToWorldMatrix, transform.worldToLocalMatrix,
                    i, 1, null, workspace: batch.Workspace, useChunks: true);
                if (!piece) continue;
                var obj = new GameObject("BSP decal " + name);
                obj.transform.SetParent(transform, false);
                obj.AddComponent<MeshFilter>().sharedMesh = Own(piece);
                var visual = obj.AddComponent<MeshRenderer>();
                var material = Own(new Material(SurfaceMaterial(name, -1)));
                material.SetTexture(GoldSrcGeometry.LightMap, target.Materials[i].GetTexture(GoldSrcGeometry.LightMap));
                material.renderQueue = (int)RenderQueue.Transparent - 1;
                material.SetFloat("_ZWrite", 0);
                if (surface.Blend is SourceContent.SurfaceBlend.None or SourceContent.SurfaceBlend.Blend)
                {
                    material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                }
                visual.sharedMaterial = material;
                visual.shadowCastingMode = ShadowCastingMode.Off;
                Ambient.ExcludeBrush(visual);
            }

            void Probe(Vector3 offset)
            {
                int count = Physics.RaycastNonAlloc(point - offset, offset.normalized, batch.Hits,
                    2 * offset.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var hit = batch.Hits[i];
                    float distance = (point - hit.point).sqrMagnitude;
                    if (distance >= best || !(hit.collider is MeshCollider) || !hit.collider.transform.IsChildOf(Root.transform)) continue;
                    var filter = hit.collider.GetComponentInParent<MeshFilter>();
                    if (!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable ||
                        filter.name.StartsWith("prop_", System.StringComparison.Ordinal)) continue;
                    receiver = filter;
                    normal = hit.normal;
                    best = distance;
                }
            }
        }
    }
}
