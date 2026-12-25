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

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcSky : MonoBehaviour
    {
        internal string TextureName { get; set; }
        internal bool UsesBrushes { get; set; }
        private readonly Dictionary<Camera, CameraClearFlags> cameraStates = new();

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            foreach (var state in cameraStates)
                if (state.Key) state.Key.clearFlags = state.Value;
            cameraStates.Clear();
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if ((camera.cullingMask & (1 << gameObject.layer)) == 0) return;
            if (camera.clearFlags is CameraClearFlags.Nothing or CameraClearFlags.Depth &&
                camera != Camera.main && !camera.stereoEnabled) return;
            if (!UsesBrushes)
            {
                transform.position = camera.transform.position;
                transform.localScale = Vector3.one * (camera.farClipPlane * .5f);
            }
            cameraStates[camera] = camera.clearFlags;
            camera.clearFlags = CameraClearFlags.SolidColor;
        }

        private void AfterCamera(ScriptableRenderContext context, Camera camera)
        {
            if (!cameraStates.TryGetValue(camera, out var flags)) return;
            if (camera) camera.clearFlags = flags;
            cameraStates.Remove(camera);
        }
    }
}
