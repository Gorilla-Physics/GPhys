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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using GPhys.Types.Maps.GoldSrc;

namespace GPhys.Types.Maps.Source
{
    // point_camera films, func_monitor shows it.
    internal sealed partial class SourceEntityIO
    {
        internal sealed class CameraFx
        {
            internal Actor Actor;
            internal bool On, Wide;
            internal float Fov, TargetFov, FovSpeed, FogEnd;
            internal RenderTexture Picture;
            internal float LastShot = -1f;
        }

        internal sealed class ScreenFx
        {
            internal Renderer Renderer;
            internal int Slot;
            internal Actor Owner;
            internal CameraFx Showing;
        }

        private const int PictureSize = 512;
        private const float PictureInterval = 1f / 20f;
        private static readonly int ReflectionState = Shader.PropertyToID("_SourceReflectionState");
        private readonly List<CameraFx> mapCameras = new();
        private readonly List<ScreenFx> screens = new();
        private readonly Plane[] screenFrustum = new Plane[6];
        private readonly UniversalRenderPipeline.SingleCameraRequest pictureRequest = new();
        private MaterialPropertyBlock screenBlock;
        private Camera filmCamera;
        internal IReadOnlyList<CameraFx> MapCameras => mapCameras;
        internal IReadOnlyList<ScreenFx> Screens => screens;

        internal static bool IsLiveMaterial(SourceContent.SurfaceMaterial material) =>
            material.Parameter("$basetexture") is string name && name.IndexOf("rt_camera", StringComparison.OrdinalIgnoreCase) >= 0;

        private void BindCamera(Actor actor)
        {
            const uint startOff = 1;
            var keys = actor.Entity.Keys;
            float fov = Mathf.Clamp(keys.Number("FOV", 90f), 1f, 179f);
            mapCameras.Add(new CameraFx
            {
                Actor = actor, On = !actor.Entity.HasFlag(startOff), Fov = fov, TargetFov = fov,
                Wide = keys.Number("UseScreenAspectRatio") != 0,
                FogEnd = keys.Number("fogEnable") != 0 ? keys.Number("fogEnd") * SourceBsp.Units : 0f
            });
        }

        // any surface can use the camera's picture, not only the ones called monitor.
        private void BindScreens(GameObject root)
        {
            if (!root) return;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var shared = renderer.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (!shared[i] || !IsLiveMaterial(visualGeometry.VisualContent.Material(shared[i].name))) continue;
                    if (screens.Exists(screen => screen.Renderer == renderer && screen.Slot == i)) continue;
                    Actor owner = null;
                    for (var node = renderer.transform; owner == null && node && node != transform; node = node.parent)
                        owner = actors.Find(actor => actor.Object == node.gameObject);
                    screens.Add(new ScreenFx { Renderer = renderer, Slot = i, Owner = owner });
                    Put(screens[^1], Texture2D.blackTexture);
                }
            }
        }

        private void Put(ScreenFx screen, Texture picture)
        {
            screenBlock ??= new MaterialPropertyBlock();
            screen.Renderer.GetPropertyBlock(screenBlock, screen.Slot);
            screenBlock.SetTexture(GoldSrcGeometry.BaseMap, picture);
            // render textures are the right way up. everything valve made isn't.
            screenBlock.SetVector("_BaseMap_ST", picture is RenderTexture ? new Vector4(1, -1, 0, 1) : new Vector4(1, 1, 0, 0));
            screen.Renderer.SetPropertyBlock(screenBlock, screen.Slot);
        }

        private CameraFx CameraFor(ScreenFx screen)
        {
            if (screen.Owner != null)
            {
                if (screen.Owner.Entity.Kind == "func_monitor" && Named(screen.Owner.Entity.Keys.Get("target")) is { } own) return own;
                foreach (var link in actors)
                    if (link.Entity.Kind == "info_camera_link" && !link.Removed && !link.TemplateOnly &&
                        Find(link.Entity.Keys.Get("target")) == screen.Owner)
                        return Named(link.Entity.Keys.Get("PointCamera"));
            }
            // they all share one picture in the real thing, so an unlinked screen shows whatever was filmed last.
            for (int i = mapCameras.Count - 1; i >= 0; i--)
                if (mapCameras[i].On && mapCameras[i].LastShot >= 0f) return mapCameras[i];
            return mapCameras.Find(camera => camera.On);

            CameraFx Named(string name)
            {
                var actor = name.Length == 0 ? null : Find(name);
                return actor == null ? null : mapCameras.Find(camera => camera.Actor == actor);
            }
        }

        private bool CameraInput(Actor actor, string input, string parameter)
        {
            if (actor.Entity.Kind is "func_monitor" or "info_camera_link" && input == "setcamera")
            {
                if (Find(parameter) != null) actor.Entity.Keys[actor.Entity.Kind == "func_monitor" ? "target" : "PointCamera"] = parameter;
                return true;
            }
            if (actor.Entity.Kind != "point_camera") return false;
            var camera = mapCameras.Find(other => other.Actor == actor);
            if (camera == null) return false;
            switch (input)
            {
                case "seton": camera.On = true; return true;
                case "setoff": camera.On = false; return true;
                case "setonandturnothersoff":
                    foreach (var other in mapCameras) other.On = other == camera;
                    return true;
                case "changefov":
                    var parts = parameter.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                    camera.TargetFov = parts.Length > 0 && TryNumber(parts[0], out float fov) ? Mathf.Clamp(fov, 1f, 179f) : camera.Fov;
                    float seconds = parts.Length > 1 && TryNumber(parts[1], out float given) ? given : 1f;
                    camera.FovSpeed = Mathf.Abs(camera.TargetFov - camera.Fov) / Mathf.Max(.01f, seconds);
                    return true;
            }
            return false;
        }

        private void UpdateCameras(Camera viewer)
        {
            if (mapCameras.Count == 0 || screens.Count == 0) return;
            foreach (var camera in mapCameras)
                camera.Fov = Mathf.MoveTowards(camera.Fov, camera.TargetFov, camera.FovSpeed * Time.deltaTime);
            if (!viewer) return;
            GeometryUtility.CalculateFrustumPlanes(viewer, screenFrustum);
            CameraFx next = null;
            foreach (var screen in screens)
            {
                if (!screen.Renderer || !screen.Renderer.enabled || !screen.Renderer.gameObject.activeInHierarchy ||
                    !GeometryUtility.TestPlanesAABB(screenFrustum, screen.Renderer.bounds)) continue;
                var camera = CameraFor(screen);
                if (camera == null || camera.Actor.Removed || !camera.Actor.Object) continue;
                if (camera.On && Time.time - camera.LastShot >= PictureInterval && (next == null || camera.LastShot < next.LastShot)) next = camera;
                if (screen.Showing == camera || !camera.Picture) continue;
                screen.Showing = camera;
                Put(screen, camera.Picture);
            }
            // one picture a frame at most. a wall of monitors nearly always shows the same one anyway.
            if (next != null) Film(next, viewer);
        }

        internal void Film(CameraFx camera, Camera viewer)
        {
            if (!filmCamera)
            {
                var obj = new GameObject("Source monitor camera");
                obj.transform.SetParent(transform, false);
                filmCamera = obj.AddComponent<Camera>();
                filmCamera.enabled = false;
                var data = obj.AddComponent<UniversalAdditionalCameraData>();
                data.allowXRRendering = false;
                data.renderPostProcessing = false;
                data.renderShadows = false;
                data.requiresColorTexture = false;
                data.requiresDepthTexture = false;
            }
            if (!RenderPipeline.SupportsRenderRequest(filmCamera, pictureRequest)) return;
            if (!camera.Picture)
                camera.Picture = new RenderTexture(PictureSize, PictureSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                    { name = "Source monitor picture", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            filmCamera.CopyFrom(viewer);
            filmCamera.enabled = false;
            filmCamera.targetTexture = null;
            filmCamera.ResetWorldToCameraMatrix();
            filmCamera.ResetProjectionMatrix();
            filmCamera.ResetCullingMatrix();
            filmCamera.rect = new Rect(0, 0, 1, 1);
            filmCamera.allowMSAA = false;
            filmCamera.allowHDR = true;
            filmCamera.useOcclusionCulling = false;
            filmCamera.stereoTargetEye = StereoTargetEyeMask.None;
            filmCamera.nearClipPlane = 7f * SourceBsp.Units;
            float aspect = camera.Wide ? 16f / 9f : 1f;
            filmCamera.fieldOfView = Camera.HorizontalToVerticalFieldOfView(camera.Fov, aspect);
            filmCamera.aspect = aspect;
            if (camera.FogEnd > 0f) filmCamera.farClipPlane = camera.FogEnd;
            var pose = camera.Actor.Object.transform;
            filmCamera.transform.SetPositionAndRotation(pose.position, pose.rotation);
            Shader.SetGlobalVector(ReflectionState, new Vector4(0, 0, 0, 1));
            try
            {
                pictureRequest.destination = camera.Picture;
                RenderPipeline.SubmitRenderRequest(filmCamera, pictureRequest);
                camera.LastShot = Time.time;
            }
            finally { Shader.SetGlobalVector(ReflectionState, Vector4.zero); }
        }

        private void DropCameras()
        {
            foreach (var camera in mapCameras)
                if (camera.Picture)
                {
                    camera.Picture.Release();
                    Destroy(camera.Picture);
                }
            mapCameras.Clear();
            screens.Clear();
        }
    }
}
