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
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceWaterReflection : IDisposable
    {
        private static readonly int LeftTexture = Shader.PropertyToID("_SourceReflectionLeft");
        private static readonly int RightTexture = Shader.PropertyToID("_SourceReflectionRight");
        private static readonly int LeftEye = Shader.PropertyToID("_SourceReflectionLeftEye");
        private static readonly int RightEye = Shader.PropertyToID("_SourceReflectionRightEye");
        private static readonly int LeftView = Shader.PropertyToID("_SourceReflectionLeftView");
        private static readonly int RightView = Shader.PropertyToID("_SourceReflectionRightView");
        private static readonly int State = Shader.PropertyToID("_SourceReflectionState");
        private readonly Plane[] frustum = new Plane[6];
        private readonly RenderTexture[] textures = new RenderTexture[2];
        private readonly Vector3[] eyes = new Vector3[2];
        private readonly Matrix4x4[] projections = new Matrix4x4[2];
        private readonly UniversalRenderPipeline.SingleCameraRequest request = new();
        private readonly SourceGeometry geometry;
        private Camera mirror;
        private bool ready, stereo;
        private float height;
        internal RenderTexture Left => ready ? textures[0] : null;

        internal SourceWaterReflection(SourceGeometry geometry) => this.geometry = geometry;

        internal void Refresh(Camera source)
        {
            ready = false;
            if (!source || !FindSurface(source, out height)) return;
            if (!mirror)
            {
                var obj = new GameObject("Source water reflection camera");
                obj.transform.SetParent(geometry.Root.transform, false);
                mirror = obj.AddComponent<Camera>();
                mirror.enabled = false;
                var data = obj.AddComponent<UniversalAdditionalCameraData>();
                data.allowXRRendering = false;
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.requiresColorTexture = false;
                data.requiresDepthTexture = false;
            }
            if (!RenderPipeline.SupportsRenderRequest(mirror, request)) return;
            stereo = source.stereoEnabled && XRSettings.eyeTextureWidth > 0 && XRSettings.eyeTextureHeight > 0;
            float width = stereo ? XRSettings.eyeTextureWidth : source.pixelWidth;
            float targetHeight = stereo ? XRSettings.eyeTextureHeight : source.pixelHeight;
            float scale = Mathf.Min(.4f, 640f / Mathf.Max(width, targetHeight));
            int w = Mathf.Max(32, Mathf.RoundToInt(width * scale)), h = Mathf.Max(32, Mathf.RoundToInt(targetHeight * scale));
            mirror.CopyFrom(source);
            mirror.enabled = false;
            mirror.targetTexture = null;
            mirror.rect = new Rect(0, 0, 1, 1);
            mirror.allowMSAA = false;
            mirror.allowHDR = true;
            mirror.useOcclusionCulling = false;
            bool invert = GL.invertCulling;
            Shader.SetGlobalVector(State, new Vector4(0, 0, 0, 1));
            try
            {
                GL.invertCulling = !invert;
                for (int i = 0; i < (stereo ? 2 : 1); i++)
                {
                    var eye = (Camera.StereoscopicEye)i;
                    RenderEye(stereo ? source.GetStereoViewMatrix(eye) : source.worldToCameraMatrix,
                        stereo ? source.GetStereoProjectionMatrix(eye) : source.projectionMatrix, w, h, i);
                }
                ready = textures[0] && (!stereo || textures[1]);
            }
            finally
            {
                GL.invertCulling = invert;
                Shader.SetGlobalVector(State, Vector4.zero);
            }
        }

        private bool FindSurface(Camera camera, out float surface)
        {
            surface = 0f;
            GeometryUtility.CalculateFrustumPlanes(camera, frustum);
            float distance = float.PositiveInfinity;
            var eye = camera.transform.position;
            foreach (var (hull, _, _) in geometry.WaterHulls)
            {
                if (!hull || !hull.enabled || !hull.gameObject.activeInHierarchy) continue;
                var bounds = hull.bounds;
                float level = bounds.max.y;
                if (eye.y <= level + .02f) continue;
                bounds.center = new Vector3(bounds.center.x, level, bounds.center.z);
                bounds.extents = new Vector3(bounds.extents.x, .03f, bounds.extents.z);
                if (!GeometryUtility.TestPlanesAABB(frustum, bounds)) continue;
                float candidate = bounds.SqrDistance(eye);
                if (candidate >= distance) continue;
                surface = level;
                distance = candidate;
            }
            return !float.IsPositiveInfinity(distance);
        }

        private void RenderEye(Matrix4x4 view, Matrix4x4 projection, int width, int targetHeight, int index)
        {
            var texture = textures[index];
            if (!texture || texture.width != width || texture.height != targetHeight)
            {
                Release(texture);
                textures[index] = texture = new RenderTexture(width, targetHeight, 24, RenderTextureFormat.ARGBHalf)
                {
                    name = index == 0 ? "Source water reflection left" : "Source water reflection right",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
            }
            eyes[index] = view.inverse.MultiplyPoint(Vector3.zero);
            var reflection = Matrix4x4.identity;
            reflection.m11 = -1f;
            reflection.m13 = 2f * height;
            var reflectedView = view * reflection;
            var viewToWorld = reflectedView.inverse;
            mirror.transform.SetPositionAndRotation(viewToWorld.MultiplyPoint(Vector3.zero),
                Quaternion.LookRotation(viewToWorld.MultiplyVector(Vector3.back), viewToWorld.MultiplyVector(Vector3.up)));
            mirror.worldToCameraMatrix = reflectedView;
            mirror.projectionMatrix = projection;
            var point = reflectedView.MultiplyPoint(new Vector3(0, height + .012f, 0));
            var normal = reflectedView.MultiplyVector(Vector3.up).normalized;
            mirror.projectionMatrix = mirror.CalculateObliqueMatrix(new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));
            mirror.cullingMatrix = mirror.projectionMatrix * reflectedView;
            projections[index] = GL.GetGPUProjectionMatrix(mirror.projectionMatrix, true) * reflectedView;
            request.destination = texture;
            RenderPipeline.SubmitRenderRequest(mirror, request);
        }

        internal void Bind()
        {
            if (!ready) return;
            Shader.SetGlobalTexture(LeftTexture, textures[0]);
            Shader.SetGlobalTexture(RightTexture, stereo ? textures[1] : textures[0]);
            Shader.SetGlobalVector(LeftEye, eyes[0]);
            Shader.SetGlobalVector(RightEye, eyes[1]);
            Shader.SetGlobalMatrix(LeftView, projections[0]);
            Shader.SetGlobalMatrix(RightView, stereo ? projections[1] : projections[0]);
            Shader.SetGlobalVector(State, new Vector4(height, 1, stereo ? 1 : 0));
        }

        internal static void Unbind() => Shader.SetGlobalVector(State, Vector4.zero);

        public void Dispose()
        {
            Unbind();
            foreach (var texture in textures) Release(texture);
            if (mirror) UnityEngine.Object.Destroy(mirror.gameObject);
        }

        private static void Release(RenderTexture texture)
        {
            if (!texture) return;
            texture.Release();
            UnityEngine.Object.Destroy(texture);
        }
    }
}
