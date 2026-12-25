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
using UnityEngine.Rendering.Universal;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceWaterCamera : MonoBehaviour
    {
        private static readonly int WaterFog = Shader.PropertyToID("_SourceUnderwaterFog");
        private static readonly int WaterRange = Shader.PropertyToID("_SourceUnderwaterRange");
        private readonly Dictionary<UniversalAdditionalCameraData, (CameraOverrideOption Color, CameraOverrideOption Depth)> cameras = new();
        private SourceGeometry geometry;
        internal SourceWaterReflection Reflection { get; private set; }
        private Camera target;
        private int reflectedFrame = -1;

        internal void Activate(SourceGeometry geometry, Camera target = null)
        {
            this.geometry = geometry;
            this.target = target;
            Reflection = new SourceWaterReflection(geometry);
            var camera = target ? target : Camera.main;
            if (camera) Configure(camera);
            Application.onBeforeRender += RenderReflection;
            RenderPipelineManager.beginCameraRendering += Prepare;
            RenderPipelineManager.endCameraRendering += Clear;
        }

        [BeforeRenderOrder(1000)]
        private void RenderReflection()
        {
            if (reflectedFrame == Time.frameCount) return;
            var camera = target ? target : Camera.main;
            if (!camera || !camera.isActiveAndEnabled) return;
            reflectedFrame = Time.frameCount;
            Reflection.Refresh(camera);
        }

        private void Prepare(ScriptableRenderContext context, Camera camera)
        {
            if (camera != (target ? target : Camera.main)) return;
            Configure(camera);
            Reflection.Bind();
            Vector3 eye = camera.transform.position;
            foreach (var (hull, tint, range) in geometry.WaterHulls)
            {
                if (!hull || !hull.enabled || !hull.gameObject.activeInHierarchy ||
                    !hull.bounds.Contains(eye) || (hull.ClosestPoint(eye) - eye).sqrMagnitude > 1e-8f) continue;
                Shader.SetGlobalVector(WaterFog, tint);
                Shader.SetGlobalVector(WaterRange, new Vector4(range.x, range.y));
                return;
            }
        }

        private void Configure(Camera camera)
        {
            if (!camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
                data.renderType != CameraRenderType.Base || cameras.ContainsKey(data)) return;
            cameras.Add(data, (data.requiresColorOption, data.requiresDepthOption));
            data.requiresColorTexture = true;
            data.requiresDepthTexture = true;
        }

        private void OnDestroy()
        {
            Application.onBeforeRender -= RenderReflection;
            RenderPipelineManager.beginCameraRendering -= Prepare;
            RenderPipelineManager.endCameraRendering -= Clear;
            Reflection?.Dispose();
            foreach (var (data, settings) in cameras)
                if (data)
                {
                    data.requiresColorOption = settings.Color;
                    data.requiresDepthOption = settings.Depth;
                }
        }

        private void Clear(ScriptableRenderContext context, Camera camera)
        {
            if (camera != (target ? target : Camera.main)) return;
            Shader.SetGlobalVector(WaterFog, Vector4.zero);
            SourceWaterReflection.Unbind();
        }
    }
}
