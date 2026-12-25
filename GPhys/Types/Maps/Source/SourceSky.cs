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
    internal sealed class SourceSky : MonoBehaviour
    {
        private readonly Dictionary<Camera, (float Range, CameraClearFlags Clear, Material SceneSky, Material CameraSky, bool Enabled)> states = new();
        private Material material;
        private Camera viewer;
        private float distance;
        private bool active;

        internal void Configure(Material skybox, float range, Camera viewer = null)
        {
            material = skybox;
            distance = range;
            this.viewer = viewer;
        }

        internal void Activate()
        {
            if (active) return;
            active = true;
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!SeesMap(camera) || states.ContainsKey(camera)) return;
            camera.TryGetComponent<Skybox>(out var skybox);
            states.Add(camera, (camera.farClipPlane, camera.clearFlags, RenderSettings.skybox, skybox ? skybox.material : null,
                skybox && skybox.enabled));
            if (material)
            {
                camera.clearFlags = CameraClearFlags.Skybox;
                RenderSettings.skybox = material;
                if (skybox)
                {
                    skybox.enabled = true;
                    skybox.material = material;
                }
            }
            if (distance > 0)
                camera.farClipPlane = Mathf.Max(camera.farClipPlane, distance + camera.transform.position.magnitude + 16);
        }

        private bool SeesMap(Camera camera)
        {
            if (camera.cameraType is not (UnityEngine.CameraType.Game or UnityEngine.CameraType.Reflection)) return false;
            if (camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) && data.renderType == CameraRenderType.Overlay) return false;
            if (camera == viewer || camera == Camera.main || camera.stereoEnabled || camera.transform.IsChildOf(transform)) return true;
            return (camera.cullingMask & (1 << gameObject.layer)) != 0 && camera.clearFlags != CameraClearFlags.Nothing &&
                camera.clearFlags != CameraClearFlags.Depth;
        }

        private void AfterCamera(ScriptableRenderContext context, Camera camera) => RestoreCamera(camera);

        private void RestoreCamera(Camera camera)
        {
            if (!states.Remove(camera, out var before)) return;
            RenderSettings.skybox = before.SceneSky;
            if (!camera) return;
            camera.farClipPlane = before.Range;
            camera.clearFlags = before.Clear;
            if (camera.TryGetComponent<Skybox>(out var skybox))
            {
                skybox.material = before.CameraSky;
                skybox.enabled = before.Enabled;
            }
        }

        internal void Restore()
        {
            if (!active) return;
            active = false;
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            foreach (var camera in new List<Camera>(states.Keys)) RestoreCamera(camera);
        }

        private void OnDisable() => Restore();
    }
}
