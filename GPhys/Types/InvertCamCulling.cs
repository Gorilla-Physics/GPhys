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

namespace GPhys.Types
{

	public class InvertCamCulling : MonoBehaviour
	{
		Camera myCam;
		void Awake()
		{
			myCam = this.GetComponent<Camera>();
			RenderPipelineManager.beginCameraRendering += BeginCameraRendering;
			RenderPipelineManager.endCameraRendering += EndCameraRendering;
		}

		void OnDestroy()
		{
			GL.invertCulling = false;
		}

		void BeginCameraRendering(ScriptableRenderContext context, Camera camera)
		{
			if (camera != myCam) return;
			GL.invertCulling = true;

		}

		void EndCameraRendering(ScriptableRenderContext context, Camera camera)
		{
			if (camera != myCam) return;
			GL.invertCulling = false;
		}
	}
}
