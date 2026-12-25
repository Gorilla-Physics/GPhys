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
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceHdr : MonoBehaviour
    {
        internal const string AssetPath = "Assets/SourceHDR.shader";
        internal const string SurfaceAssetPath = "Assets/SourceSurface.shader";
        internal const string DetailAssetPath = "Assets/SourceDetail.shader";
        internal const string SkyAssetPath = "Assets/SourceSkybox.shader";
        private static readonly int Exposure = Shader.PropertyToID("_SourceExposure");
        private static readonly int Bloom = Shader.PropertyToID("_SourceBloom");
        private static AssetBundle shaders;
        private readonly Dictionary<Camera, bool> cameraHdr = new();
        private SourceToneMap toneMap;
        private int lastFrame = -1;
        private int meterFrame = -1;
        private Material material;
        private Pass effect;
        private Camera target;
        internal bool Working => material;

        internal static Shader LoadShader() => LoadBundledShader(AssetPath);
        internal static Shader LoadSurfaceShader() => LoadBundledShader(SurfaceAssetPath);
        internal static Shader LoadDetailShader() => Shader.Find("GPhys/SourceDetail") ?? LoadBundledShader(DetailAssetPath);
        internal static Shader LoadSkyShader() => LoadBundledShader(SkyAssetPath);

        private static Shader LoadBundledShader(string path)
        {
            if (!shaders)
            {
                using var resource = typeof(SourceHdr).Assembly.GetManifestResourceStream("GPhys.SourceHDRShader");
                if (resource != null)
                {
                    using var buffer = new System.IO.MemoryStream();
                    resource.CopyTo(buffer);
                    shaders = AssetBundle.LoadFromMemory(buffer.ToArray());
                }
            }
            return shaders ? shaders.LoadAsset<Shader>(path) : null;
        }

        internal void Activate(Shader shader, SourceToneMap tone, Camera camera = null)
        {
            if (!shader || !shader.isSupported || material) return;
            target = camera;
            toneMap = tone;
            material = CoreUtils.CreateEngineMaterial(shader);
            effect = new Pass(material, toneMap);
            RenderPipelineManager.beginCameraRendering += Enqueue;
        }

        internal void Deactivate()
        {
            if (!material) return;
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            foreach (var (camera, allowHdr) in cameraHdr)
                if (camera) camera.allowHDR = allowHdr;
            cameraHdr.Clear();
            CoreUtils.Destroy(material);
            material = null;
            effect = null;
        }

        private void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType is not (UnityEngine.CameraType.Game or UnityEngine.CameraType.VR) ||
                (camera != target && camera.targetTexture) ||
                camera.GetUniversalAdditionalCameraData() is not { renderType: CameraRenderType.Base } data) return;
            if (!cameraHdr.ContainsKey(camera))
            {
                cameraHdr.Add(camera, camera.allowHDR);
                camera.allowHDR = true;
            }
            if (lastFrame != Time.frameCount)
            {
                lastFrame = Time.frameCount;
                toneMap.Update(Time.unscaledTime, Time.unscaledDeltaTime);
                material.SetFloat(Exposure, toneMap.Exposure);
                material.SetFloat(Bloom, toneMap.Bloom);
            }

            var primary = target ? target : Camera.main;
            if (primary && primary.isActiveAndEnabled ? camera == primary : meterFrame != Time.frameCount)
            {
                meterFrame = Time.frameCount;
                effect.MeterCamera = camera;
            }
            data.scriptableRenderer?.EnqueuePass(effect);
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            foreach (var (camera, allowHdr) in cameraHdr)
                if (camera) camera.allowHDR = allowHdr;
            cameraHdr.Clear();
            CoreUtils.Destroy(material);
        }

        private sealed class Pass : ScriptableRenderPass
        {
            private readonly Material material;
            private readonly SourceToneMap toneMap;
            private readonly Action<AsyncGPUReadbackRequest> readback;
            private readonly bool canMeter;
            private readonly float[] samples = new float[512];
            private float nextSample;
            private bool pending;
            internal Camera MeterCamera;

            internal Pass(Material material, SourceToneMap tone)
            {
                this.material = material;
                toneMap = tone;
                readback = ReadMeter;
                canMeter = SystemInfo.supportsAsyncGPUReadback &&
                    SystemInfo.IsFormatSupported(GraphicsFormat.R32_SFloat, GraphicsFormatUsage.Render);
                profilingSampler = new ProfilingSampler("Source HDR");
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;
                var source = resources.activeColorTexture;
                var descriptor = graph.GetTextureDesc(source);
                if (canMeter && toneMap.Automatic && !pending && Time.unscaledTime >= nextSample &&
                    frame.Get<UniversalCameraData>().camera == MeterCamera)
                    Meter(graph, source, descriptor);
                descriptor.name = "Source HDR camera color";
                descriptor.clearBuffer = false;
                var destination = graph.CreateTexture(descriptor);
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0), "Source HDR");
                resources.cameraColor = destination;
            }

            private void Meter(RenderGraph graph, TextureHandle source, TextureDesc descriptor)
            {
                descriptor.name = "Source HDR luminance";
                descriptor.sizeMode = TextureSizeMode.Explicit;
                descriptor.width = descriptor.height = 16;
                descriptor.colorFormat = GraphicsFormat.R32_SFloat;
                descriptor.msaaSamples = MSAASamples.None;
                descriptor.useDynamicScale = false;
                descriptor.useDynamicScaleExplicit = false;
                descriptor.clearBuffer = false;
                var luminance = graph.CreateTexture(descriptor);
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, luminance, material, 1), "Source HDR meter");
                using var reader = graph.AddUnsafePass<MeterRead>("Source HDR async readback", out var pass);
                pass.Texture = luminance;
                pass.Complete = readback;
                reader.UseTexture(luminance, AccessFlags.Read);
                reader.AllowPassCulling(false);
                reader.SetRenderFunc(static (MeterRead data, UnsafeGraphContext context) =>
                {
                    RTHandle texture = data.Texture;
                    CommandBufferHelpers.GetNativeCommandBuffer(context.cmd).RequestAsyncReadback(texture.rt, 0, data.Complete);
                });
                pending = true;
                nextSample = Time.unscaledTime + .2f;
            }

            private void ReadMeter(AsyncGPUReadbackRequest request)
            {
                pending = false;
                if (request.hasError) return;
                int count = 0;
                for (int layer = 0; layer < request.layerCount; layer++)
                {
                    foreach (float pixel in request.GetData<float>(layer))
                    {
                        if (!float.IsFinite(pixel) || count == samples.Length) continue;
                        samples[count++] = pixel;
                    }
                }
                if (count == 0) return;
                Array.Sort(samples, 0, count);
                toneMap.Meter(Mathf.Pow(2f, samples[Mathf.FloorToInt((count - 1) * .98f)]),
                    Mathf.Pow(2f, samples[(count - 1) / 2]));
            }

            private sealed class MeterRead
            {
                internal TextureHandle Texture;
                internal Action<AsyncGPUReadbackRequest> Complete;
            }
        }
    }
}
