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
using System;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace GPhys.Types
{
    public class VisualDisplacement : MonoBehaviour
    {
        #region Variables

        public LayerMask m_LayerMask = ~(1 << 4);
        public int m_TextureSize = 819;

        public bool m_DisablePixelLights = true;
        public int m_framesNeededToUpdate = 0;

        private static Dictionary<Camera, Camera> s_PortalCameras = new Dictionary<Camera, Camera>();
        private int m_frameCounter = 0;
        private static bool s_InsideRendering = false;
        private List<XRNodeState> nodeStates = new List<XRNodeState>();

        private RenderTexture m_PortalTextureLeft = null;
        private RenderTexture m_PortalTextureRight = null;
        private int m_OldReflectionTextureSize = 0;

        private static VisualDisplacement s_MainInstance = null;
        private static List<VisualDisplacement> s_Instances = new List<VisualDisplacement>();

        public float normalStrength = 0f;
        public bool overrideNormalStrength = false;

        #endregion

        #region Lifecycle

        private void OnEnable()
        {
            s_Instances.Add(this);
            if (s_MainInstance == null)
            {
                s_MainInstance = this;
                RenderPipelineManager.beginCameraRendering += UpdateCamera;
            }

            gameObject.layer = 4;
        }

        private void OnDisable()
        {
            s_Instances.Remove(this);
            if (s_MainInstance == this)
            {
                RenderPipelineManager.beginCameraRendering -= UpdateCamera;

                if (m_PortalTextureLeft) { DestroyImmediate(m_PortalTextureLeft); m_PortalTextureLeft = null; }
                if (m_PortalTextureRight) { DestroyImmediate(m_PortalTextureRight); m_PortalTextureRight = null; }

                foreach (var kvp in s_PortalCameras)
                    DestroyImmediate(kvp.Value.gameObject);

                s_PortalCameras.Clear();

                s_MainInstance = null;
            }
        }

        #endregion

        #region Rendering

        void UpdateCamera(ScriptableRenderContext src, Camera camera)
        {
            if (s_MainInstance != this)
                return;

            if (camera.cameraType != UnityEngine.CameraType.Game &&
                camera.cameraType != UnityEngine.CameraType.SceneView) return;

            if (m_frameCounter > 0) { m_frameCounter--; return; }

            var rend = GetComponent<Renderer>();
            if (!enabled || !rend || !rend.sharedMaterial || !rend.enabled) return;
            if (s_InsideRendering) return;

            s_InsideRendering = true;
            m_frameCounter = m_framesNeededToUpdate;

            RenderEye(camera, rend, Camera.StereoscopicEye.Left, ref m_PortalTextureLeft, src);

            if (camera.stereoEnabled)
            {
                try { RenderEye(camera, rend, Camera.StereoscopicEye.Right, ref m_PortalTextureRight, src); }
                catch (Exception e) { Debug.LogException(e, this); }
            }

            if (gameObject.layer != 4)
            {
                Debug.LogWarning("VisualDisplacement on " + gameObject.name + " is not on the UI layer. This may cause rendering issues. Setting layer to UI.", this);
                gameObject.layer = 4;
            }


            s_InsideRendering = false;
        }

        private void RenderEye(Camera camera, Renderer rend,
                               Camera.StereoscopicEye eye,
                               ref RenderTexture portalTexture,
                               ScriptableRenderContext src)
        {
            Camera portalCamera;
            CreatePortalCamera(camera, eye, out portalCamera, ref portalTexture);
            CopyCameraProperties(camera, portalCamera);

            portalCamera.transform.SetPositionAndRotation(
                camera.transform.position,
                camera.transform.rotation);

            if (camera.stereoEnabled)
            {
                portalCamera.worldToCameraMatrix = camera.GetStereoViewMatrix(eye);
                portalCamera.projectionMatrix = camera.GetStereoProjectionMatrix(eye);
            }
            else
            {
                portalCamera.worldToCameraMatrix = camera.worldToCameraMatrix;
                portalCamera.projectionMatrix = camera.projectionMatrix;
            }

            portalCamera.cullingMask = m_LayerMask.value;
            portalCamera.targetTexture = portalTexture;

            UniversalRenderPipeline.RenderSingleCamera(src, portalCamera);

            foreach (var instance in s_Instances)
            {
                string property = "_ReflectionTex" + eye.ToString();
                string normalProperty = "_NormalStrength";
                if (GetComponent<Renderer>() != null)
                {
                    foreach (Material mat in instance.GetComponent<Renderer>().sharedMaterials)
                    {
                        if (mat.HasProperty(property))
                            mat.SetTexture(property, portalTexture);
                        if (overrideNormalStrength && mat.HasProperty(normalProperty))
                            mat.SetFloat(normalProperty, normalStrength);
                    }
                }
                else
                {
                    if (GetComponent<ParticleSystem>() != null)
                    {
                        var ps = GetComponent<ParticleSystem>();
                        var psr = ps.GetComponent<ParticleSystemRenderer>();
                        foreach (Material mat in psr.sharedMaterials)
                        {
                            if (mat.HasProperty(property))
                                mat.SetTexture(property, portalTexture);
                            if (overrideNormalStrength && mat.HasProperty(normalProperty))
                                mat.SetFloat(normalProperty, normalStrength);
                        }
                    }
                }
            }

            int oldPixelLights = QualitySettings.pixelLightCount;
            if (m_DisablePixelLights) QualitySettings.pixelLightCount = 0;
            if (m_DisablePixelLights) QualitySettings.pixelLightCount = oldPixelLights;
        }

        #endregion

        #region Camera Setup

        private void CreatePortalCamera(Camera currentCamera, Camera.StereoscopicEye eye,
                                        out Camera portalCamera,
                                        ref RenderTexture portalTexture)
        {
            portalCamera = null;

            if (!portalTexture || m_OldReflectionTextureSize != m_TextureSize)
            {
                if (portalTexture) DestroyImmediate(portalTexture);

                portalTexture = new RenderTexture(m_TextureSize, m_TextureSize, 24)
                {
                    name = "__PortalTex" + eye + GetInstanceID(),
                    isPowerOfTwo = true,
                    hideFlags = HideFlags.DontSave,
                    antiAliasing = 4
                };

                m_OldReflectionTextureSize = m_TextureSize;
            }

            if (!s_PortalCameras.TryGetValue(currentCamera, out portalCamera))
            {
                var go = new GameObject(
                    "Portal Camera id" + GetInstanceID() + " for " + currentCamera.GetInstanceID(),
                    typeof(Camera), typeof(Skybox))
                {
                    hideFlags = HideFlags.DontSave
                };

                portalCamera = go.GetComponent<Camera>();
                portalCamera.enabled = false;
                portalCamera.tag = "Respawn";

                s_PortalCameras.Add(currentCamera, portalCamera);
            }
        }

        private void CopyCameraProperties(Camera src, Camera dest)
        {
            if (!dest) return;

            dest.clearFlags = src.clearFlags;
            dest.backgroundColor = src.backgroundColor;

            if (src.clearFlags == CameraClearFlags.Skybox)
            {
                var srcSky = src.GetComponent<Skybox>();
                var destSky = dest.GetComponent<Skybox>();
                if (!srcSky || !srcSky.material)
                    destSky.enabled = false;
                else
                {
                    destSky.enabled = true;
                    destSky.material = srcSky.material;
                }
            }

            dest.stereoTargetEye = StereoTargetEyeMask.None;
            dest.farClipPlane = src.farClipPlane;
            dest.nearClipPlane = src.nearClipPlane;
            dest.orthographic = src.orthographic;
            dest.fieldOfView = src.fieldOfView;
            dest.clearFlags = src.clearFlags;
            dest.aspect = src.aspect;
            dest.orthographicSize = src.orthographicSize;
            dest.depth = 2;
            dest.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        #endregion
    }
}