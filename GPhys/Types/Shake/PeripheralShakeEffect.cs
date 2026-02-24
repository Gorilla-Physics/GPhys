// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
namespace GPhys.Types.Shake
{
    public class PeripheralShakeEffect : ScriptableRendererFeature
    {
        public static PeripheralShakeEffect Instance { get; private set; }

        [System.Serializable]
        public class PeripheralShakeSettings
        {
            public float currentShake;
            [Range(0f, 1f)] public float edgeFalloff = 0.3f;
            [Range(0f, 0.9f)] public float centerSafeZone = 0.5f;
        }

        public PeripheralShakeSettings settings = new PeripheralShakeSettings();
        public Material material;

        private PeripheralShakePass pass;

        class PeripheralShakePass : ScriptableRenderPass
        {
            private readonly Material material;
            private readonly PeripheralShakeSettings settings;
            private RTHandle tempRT;

            private static readonly int ShakeAmountId = Shader.PropertyToID("_ShakeAmount");
            private static readonly int EdgeFalloffId = Shader.PropertyToID("_EdgeFalloff");
            private static readonly int CenterSafeZoneId = Shader.PropertyToID("_CenterSafeZone");
            private static readonly int EyeIndexId = Shader.PropertyToID("_StereoEyeIndex");

            public PeripheralShakePass(Material mat, PeripheralShakeSettings settings)
            {
                material = mat;
                this.settings = settings;
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (material == null)
                    return;

                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

                if (resourceData.isActiveTargetBackBuffer)
                    return;

                TextureHandle source = resourceData.activeColorTexture;

                TextureDesc tempDesc = renderGraph.GetTextureDesc(source);
                tempDesc.name = "_PeripheralShakeTemp";
                tempDesc.clearBuffer = false;

                TextureHandle tempTexture = renderGraph.CreateTexture(tempDesc);

                settings.currentShake = ScreenShakeController.currentShake;

                material.SetFloat(ShakeAmountId, settings.currentShake);
                material.SetFloat(EdgeFalloffId, settings.edgeFalloff);
                material.SetFloat(CenterSafeZoneId, settings.centerSafeZone);

                Debug.Log($"Recording PeripheralShakePass with shake amount: {settings.currentShake}");

                int eyeIndex = 0;
                if (cameraData.xrRendering && cameraData.xr != null)
                {
                    eyeIndex = cameraData.xr.multipassId;
                }
                material.SetInt(EyeIndexId, eyeIndex);

                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(
                    "PeripheralShake_Blit", out PassData passData))
                {
                    passData.source = source;
                    passData.material = material;

                    builder.UseTexture(source, AccessFlags.Read);
                    builder.SetRenderAttachment(tempTexture, 0, AccessFlags.Write);

                    builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1f, 1f, 0f, 0f),
                            data.material, 0);
                    });
                }

                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>(
                    "PeripheralShake_CopyBack", out PassData passData))
                {
                    passData.source = tempTexture;

                    builder.UseTexture(tempTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(source, 0, AccessFlags.Write);

                    builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, data.source, new Vector4(1f, 1f, 0f, 0f),
                            Blitter.GetBlitMaterial(TextureDimension.Tex2D), 0);
                    });
                }
            }

            private class PassData
            {
                public TextureHandle source;
                public Material material;
            }

            public override void OnCameraCleanup(CommandBuffer cmd)
            {
            }

            public void Cleanup()
            {
                tempRT?.Release();
                tempRT = null;
            }
        }

        public override void Create()
        {
            Instance = this;
            if (material != null)
                pass = new PeripheralShakePass(material, settings);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (material == null || pass == null)
                return;
            renderer.EnqueuePass(pass);
        }

        public void SetShake(float value)
        {
            settings.currentShake = value;
        }

        protected override void Dispose(bool disposing)
        {
            pass?.Cleanup();
            pass = null;
            Instance = null;
        }
    }
}
