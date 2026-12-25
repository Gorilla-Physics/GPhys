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
    internal sealed class PortalRigPreview
    {
        private sealed class Preview
        {
            internal MeshRenderer Renderer;
            internal MeshFilter Filter;
            internal Mesh Baked;
        }

        private readonly Dictionary<Renderer, Preview> previews = new();
        private readonly Dictionary<Material, Material> twoSided = new();
        private readonly List<Renderer> renderers = new();
        private readonly List<Preview> visible = new();
        private readonly List<Renderer> removed = new();
        private readonly MaterialPropertyBlock properties = new();
        private static readonly int Cull = Shader.PropertyToID("_Cull");
        private static readonly int CullMode = Shader.PropertyToID("_CullMode");
        private static readonly int CullModeForward = Shader.PropertyToID("_CullModeForward");
        private int preparedFrame = -1;

        internal void Prepare(GameObject avatar, PortalPose source, PortalPose destination, Vector2 aperture)
        {
            if (preparedFrame == Time.frameCount) return;
            preparedFrame = Time.frameCount;
            visible.Clear();
            var position = avatar.transform.position;
            if (Mathf.Abs(source.Side(position)) > 2.5f ||
                !source.Contains(position, aperture + Vector2.one * 2f)) return;

            avatar.GetComponentsInChildren(false, renderers);
            foreach (var (original, preview) in previews)
                if (!original)
                {
                    DestroyPreview(preview);
                    removed.Add(original);
                }
            foreach (var original in removed) previews.Remove(original);
            removed.Clear();

            var normal = source.Normal;
            var absoluteNormal = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            var rotation = source.RotationTo(destination);
            foreach (var original in renderers)
            {
                if (!original.enabled || original.forceRenderingOff) continue;
                var bounds = original.bounds;
                if (source.Side(bounds.center) - Vector3.Dot(absoluteNormal, bounds.extents) >= -.012f ||
                    !source.Contains(bounds.center, aperture + Vector2.one * bounds.extents.magnitude)) continue;
                Mesh surface = original is SkinnedMeshRenderer skin ? skin.sharedMesh :
                    original.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                if (!surface) continue;
                if (!previews.TryGetValue(original, out var preview))
                {
                    var obj = new GameObject("Portal avatar preview") { hideFlags = HideFlags.HideAndDontSave };
                    preview = new Preview { Filter = obj.AddComponent<MeshFilter>(), Renderer = obj.AddComponent<MeshRenderer>() };
                    preview.Renderer.forceRenderingOff = true;
                    preview.Renderer.shadowCastingMode = ShadowCastingMode.Off;
                    previews.Add(original, preview);
                }
                if (original is SkinnedMeshRenderer skinned)
                {
                    if (!preview.Baked)
                    {
                        preview.Baked = new Mesh { name = "Portal avatar pose" };
                        preview.Baked.MarkDynamic();
                    }
                    skinned.BakeMesh(preview.Baked);
                    surface = preview.Baked;
                }
                preview.Filter.sharedMesh = surface;
                var materials = original.sharedMaterials;
                for (int slot = 0; slot < materials.Length; ++slot)
                    if (materials[slot] is { } material && material)
                        materials[slot] = GetPreviewMaterial(material);
                preview.Renderer.sharedMaterials = materials;
                original.GetPropertyBlock(properties);
                preview.Renderer.SetPropertyBlock(properties);
                var pose = preview.Renderer.transform;
                pose.SetPositionAndRotation(source.PointTo(destination, original.transform.position), rotation * original.transform.rotation);
                pose.localScale = original.transform.lossyScale;
                visible.Add(preview);
            }
        }

        internal void Show(int cullingMask)
        {
            if (cullingMask == 0) return;
            int layer = 0;
            while ((cullingMask & 1 << layer) == 0) layer++;
            foreach (var preview in visible)
            {
                preview.Renderer.gameObject.layer = layer;
                preview.Renderer.forceRenderingOff = false;
            }
        }

        internal void Hide()
        {
            foreach (var preview in visible) preview.Renderer.forceRenderingOff = true;
        }

        internal void Dispose()
        {
            foreach (var preview in previews.Values) DestroyPreview(preview);
            foreach (var material in twoSided.Values) if (material) Object.Destroy(material);
            twoSided.Clear();
            previews.Clear();
            visible.Clear();
        }

        private Material GetPreviewMaterial(Material original)
        {
            if (!original.HasProperty(Cull) && !original.HasProperty(CullMode) && !original.HasProperty(CullModeForward))
                return original;
            if (!twoSided.TryGetValue(original, out var material))
                twoSided.Add(original, material = new Material(original) { hideFlags = HideFlags.HideAndDontSave });
            else material.CopyPropertiesFromMaterial(original);
            if (material.HasProperty(Cull)) material.SetFloat(Cull, (float)UnityEngine.Rendering.CullMode.Off);
            if (material.HasProperty(CullMode)) material.SetFloat(CullMode, (float)UnityEngine.Rendering.CullMode.Off);
            if (material.HasProperty(CullModeForward)) material.SetFloat(CullModeForward, (float)UnityEngine.Rendering.CullMode.Off);
            return material;
        }

        private static void DestroyPreview(Preview preview)
        {
            if (preview.Baked) Object.Destroy(preview.Baked);
            if (preview.Renderer) Object.Destroy(preview.Renderer.gameObject);
        }
    }
}
