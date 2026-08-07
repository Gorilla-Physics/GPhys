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
using UnityEngine.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using RenderPipeline = UnityEngine.Rendering.RenderPipelineManager;
using Valve.VR;

namespace GPhys.Types
{
    public class MirrorReflection : MonoBehaviour
    {
        Camera mainCam;
        Camera mirrorCam;

        public ReflectionType reflectionType = ReflectionType.nonVR;
        public int textureSize = 768;
        float clipPlaneOffset = 0.07f;

        RenderTexture reflectionTexture;

        public Camera.StereoscopicEye eye = Camera.StereoscopicEye.Left;

        public MirrorReflection linkedPortal;
        public MirrorReflection otherEye;

        public bool hideViewWhenNoLinkedPortal = true;

        public MeshRenderer tuffrender;

        public Texture2D NullTexture; 
        public Material portalMaterial;

        Material firstRecursionMat;

        static bool s_InsideRendering = false;

        public int m_framesNeededToUpdate = 0;
        int m_frameCounter = 0;

        public enum ReflectionType
        {
            nonVR,
            leftEye,
            rightEye
        }

        public void Init()
        {
            if (IsVRMode() == (reflectionType == ReflectionType.nonVR))
            {
                this.enabled = false;
                return;
            }
            if (this.reflectionType == ReflectionType.rightEye)
            {
                eye = Camera.StereoscopicEye.Right;
            }
            SetupRenderTexture();
            SetupMaterial();
            SetupCams();
        }

        void OnEnable()
        {
            RenderPipeline.beginCameraRendering += UpdateCamera;
        }

        void OnDisable()
        {
            RenderPipeline.beginCameraRendering -= UpdateCamera;
        }

        void SetupRenderTexture()
        {
            if (!reflectionTexture)
            {
                reflectionTexture = new RenderTexture(XRSettings.isDeviceActive ? XRSettings.eyeTextureWidth : textureSize, XRSettings.isDeviceActive ? XRSettings.eyeTextureHeight : textureSize, 24);
            }
            reflectionTexture.name = "__MirrorReflection" + GetInstanceID();
            reflectionTexture.isPowerOfTwo = true;
            reflectionTexture.hideFlags = HideFlags.DontSave;
            reflectionTexture.antiAliasing = 4;

            NullTexture = Plugin.Instance.ErrorMaterial.mainTexture as Texture2D;
        }

        void SetupMaterial()
        {
            MeshRenderer mr = tuffrender;
            if (reflectionType != ReflectionType.rightEye)
            {
                mr.material.SetTexture("_ReflectionTexLeft", reflectionTexture);
            }
            else
            {
                mr.material.SetTexture("_ReflectionTexRight", reflectionTexture);
            }
        }

        void SetupCams()
        {
            mainCam = Camera.main;

            GameObject mirrorCamGO = new GameObject($"Portal Camera {GetInstanceID()}", typeof(Camera), typeof(Skybox));
            mirrorCamGO.hideFlags = HideFlags.DontSave;

            mirrorCam = mirrorCamGO.GetComponent<Camera>();
            mirrorCam.enabled = false; // manually rendered via RenderSingleCamera, like WaterReflection's portal cameras
            mirrorCam.tag = "Respawn"; // keep it out of the normal camera-render pass, matches WaterReflection's convention
            mirrorCam.targetTexture = reflectionTexture;
            mirrorCam.transform.position = this.transform.position;
            mirrorCam.transform.rotation = this.transform.rotation;

            mirrorCam.clearFlags = mainCam.clearFlags;
            mirrorCam.backgroundColor = mainCam.backgroundColor;
            if (mainCam.clearFlags == CameraClearFlags.Skybox)
            {
                Skybox sky = mainCam.GetComponent<Skybox>();
                Skybox mysky = mirrorCam.GetComponent<Skybox>();
                if (!sky || !sky.material)
                {
                    mysky.enabled = false;
                }
                else
                {
                    mysky.enabled = true;
                    mysky.material = sky.material;
                }
            }

            mirrorCam.farClipPlane = mainCam.farClipPlane;
            mirrorCam.nearClipPlane = mainCam.nearClipPlane;
            mirrorCam.orthographic = mainCam.orthographic;
            mirrorCam.fieldOfView = mainCam.fieldOfView;
            mirrorCam.aspect = mainCam.aspect;
            mirrorCam.orthographicSize = mainCam.orthographicSize;
            mirrorCam.cullingMask = 3;
            mirrorCam.stereoTargetEye = StereoTargetEyeMask.None;
            mirrorCam.depth = 2;
            mirrorCam.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            Transform parent = transform;
            foreach (MeshRenderer mr in parent.GetComponentsInChildren<MeshRenderer>())
            {
                mr.gameObject.layer = LayerMask.NameToLayer("Water");
            }
        }

        void OnDestroy()
        {
            if (reflectionTexture)
            {
                DestroyImmediate(reflectionTexture);
                reflectionTexture = null;
            }
            if (mirrorCam)
            {
                DestroyImmediate(mirrorCam.gameObject);
            }
        }

        // Driven by RenderPipeline.beginCameraRendering, same as WaterReflection, instead of LateUpdate.
        void UpdateCamera(ScriptableRenderContext SRC, Camera camera)
        {
            if (!enabled || mirrorCam == null)
                return;

            if ((camera.cameraType != UnityEngine.CameraType.Game && camera.cameraType != UnityEngine.CameraType.SceneView) ||
                camera.tag == "Respawn")
                return;

            mainCam = camera;

            if (hideViewWhenNoLinkedPortal)
            {
                if (tuffrender.enabled == (linkedPortal == null))
                {
                    tuffrender.enabled = linkedPortal != null;
                }
            }

            if (linkedPortal == null)
            {
                // No destination to render through - show the null/error texture instead of rendering.
                if (reflectionType != ReflectionType.rightEye)
                {
                    tuffrender.material.SetTexture("_ReflectionTexLeft", NullTexture);
                }
                else
                {
                    tuffrender.material.SetTexture("_ReflectionTexRight", NullTexture);
                }
                return;
            }

            if (!CameraUtility.VisibleFromCamera(tuffrender, mainCam))
            {
                return;
            }

            if (m_frameCounter > 0)
            {
                m_frameCounter--;
                return;
            }

            if (s_InsideRendering)
                return;
            s_InsideRendering = true;

            m_frameCounter = m_framesNeededToUpdate;

            try
            {
                RenderPortalCamera(camera, SRC);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e, this);
            }
            finally
            {
                s_InsideRendering = false;
            }
        }

        void RenderPortalCamera(Camera camera, ScriptableRenderContext SRC)
        {
            CopyCameraProperties(camera, mirrorCam);

            Transform src = transform;
            Transform dst = linkedPortal.transform;

            // Portal orientation: the destination faces "through" its portal the same way
            // the player is facing "through" this one - i.e. rotate 180 degrees around the
            // portal's up axis so walking into one portal comes out facing away from the other,
            // exactly like Valve's Portal.
            Quaternion portalRotationalDifference = dst.rotation * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Inverse(src.rotation);

            if (camera.stereoEnabled && IsVRMode())
            {
                SetupPortalEye(Camera.StereoscopicEye.Left, src, dst, portalRotationalDifference, camera);
                RenderSingleEye(SRC);

                try
                {
                    SetupPortalEye(Camera.StereoscopicEye.Right, src, dst, portalRotationalDifference, camera);
                    RenderSingleEye(SRC);
                }
                catch (System.Exception e)
                {
                    Debug.LogException(e, this);
                }
            }
            else
            {
                // Position: transform the camera's position relative to this portal into
                // the equivalent position relative to the linked portal.
                Vector3 camWorldPos = camera.transform.position;
                Vector3 relativePos = src.InverseTransformPoint(camWorldPos);
                relativePos = new Vector3(-relativePos.x, relativePos.y, -relativePos.z); // mirror through the portal plane, Portal-style
                Vector3 newPos = dst.TransformPoint(relativePos);

                // Rotation: apply the same relative rotation, flipped through the portal.
                Quaternion newRot = portalRotationalDifference * camera.transform.rotation;

                mirrorCam.transform.position = newPos;
                mirrorCam.transform.rotation = newRot;

                mirrorCam.fieldOfView = camera.fieldOfView;
                mirrorCam.nearClipPlane = camera.nearClipPlane;
                mirrorCam.farClipPlane = camera.farClipPlane;
                mirrorCam.aspect = camera.aspect;
                mirrorCam.orthographic = camera.orthographic;
                mirrorCam.orthographicSize = camera.orthographicSize;
                mirrorCam.projectionMatrix = camera.projectionMatrix;

                // Clip everything behind the destination portal's plane so we don't see
                // through the back of the exit portal.
                Vector3 clipPos = dst.position;
                Vector3 clipNormal = dst.up;
                Vector4 clipPlane = CameraSpacePlane(mirrorCam.worldToCameraMatrix, clipPos, clipNormal, 1.0f);

                Matrix4x4 obliqueProjection = mirrorCam.projectionMatrix;
                MakeProjectionMatrixOblique(ref obliqueProjection, clipPlane);
                mirrorCam.projectionMatrix = obliqueProjection;

                mirrorCam.targetTexture = reflectionTexture;
                mirrorCam.cullingMask = 3;

                GL.invertCulling = false;
                UniversalRenderPipeline.RenderSingleCamera(SRC, mirrorCam);

                ApplyResultTexture();
            }
        }

        void RenderSingleEye(ScriptableRenderContext SRC)
        {
            mirrorCam.targetTexture = reflectionTexture;
            mirrorCam.cullingMask = 3;

            GL.invertCulling = false;
            UniversalRenderPipeline.RenderSingleCamera(SRC, mirrorCam);

            ApplyResultTexture();
        }

        void ApplyResultTexture()
        {
            if (reflectionType != ReflectionType.rightEye)
            {
                tuffrender.material.SetTexture("_ReflectionTexLeft", reflectionTexture);
            }
            else
            {
                tuffrender.material.SetTexture("_ReflectionTexRight", reflectionTexture);
            }
        }

        void SetupPortalEye(Camera.StereoscopicEye eye, Transform src, Transform dst, Quaternion portalRotationalDifference, Camera camera)
        {
            // Get eye offset from main camera in world space.
            Matrix4x4 camToWorld = camera.GetStereoViewMatrix(eye).inverse;
            Vector3 eyeWorldPos = camToWorld.MultiplyPoint(Vector3.zero);

            Vector3 relativePos = src.InverseTransformPoint(eyeWorldPos);
            relativePos = new Vector3(-relativePos.x, relativePos.y, -relativePos.z);
            Vector3 newPos = dst.TransformPoint(relativePos);

            Quaternion eyeWorldRot = camToWorld.rotation;
            Quaternion newRot = portalRotationalDifference * eyeWorldRot;

            mirrorCam.transform.position = newPos;
            mirrorCam.transform.rotation = newRot;

            Matrix4x4 view = Matrix4x4.TRS(newPos, newRot, Vector3.one).inverse;

            Matrix4x4 proj = camera.GetStereoProjectionMatrix(eye);

            // Clip everything behind the destination portal's plane.
            Vector4 clipPlane = CameraSpacePlane(view, dst.position, dst.up, 1.0f);
            MakeProjectionMatrixOblique(ref proj, clipPlane);

            mirrorCam.worldToCameraMatrix = view;
            mirrorCam.projectionMatrix = proj;
            mirrorCam.nearClipPlane = camera.nearClipPlane;
            mirrorCam.farClipPlane = camera.farClipPlane;
        }

        void CopyCameraProperties(Camera src, Camera dest)
        {
            if (dest == null)
                return;

            dest.clearFlags = src.clearFlags;
            dest.backgroundColor = src.backgroundColor;

            if (src.clearFlags == CameraClearFlags.Skybox)
            {
                Skybox sky = src.GetComponent<Skybox>();
                Skybox mysky = dest.GetComponent<Skybox>();
                if (!sky || !sky.material)
                {
                    if (mysky) mysky.enabled = false;
                }
                else
                {
                    if (mysky)
                    {
                        mysky.enabled = true;
                        mysky.material = sky.material;
                    }
                }
            }

            dest.stereoTargetEye = StereoTargetEyeMask.None;
            dest.farClipPlane = src.farClipPlane;
            dest.nearClipPlane = src.nearClipPlane;
            dest.orthographic = src.orthographic;
            dest.fieldOfView = src.fieldOfView;
            dest.aspect = src.aspect;
            dest.orthographicSize = src.orthographicSize;
            dest.depth = 2;
            dest.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        // Given position/normal of the plane, calculates plane in camera space.
        private Vector4 CameraSpacePlane(Matrix4x4 worldToCameraMatrix, Vector3 pos, Vector3 normal, float sideSign)
        {
            Vector3 offsetPos = pos + normal * clipPlaneOffset;
            Vector3 cpos = worldToCameraMatrix.MultiplyPoint(offsetPos);
            Vector3 cnormal = worldToCameraMatrix.MultiplyVector(normal).normalized * sideSign;
            return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
        }

        // Extended sign: returns -1, 0 or 1 based on sign of a
        private static float sgn(float a)
        {
            if (a > 0.0f) return 1.0f;
            if (a < 0.0f) return -1.0f;
            return 0.0f;
        }

        // taken from http://www.terathon.com/code/oblique.html
        private static void MakeProjectionMatrixOblique(ref Matrix4x4 matrix, Vector4 clipPlane)
        {
            Vector4 q;

            q.x = (sgn(clipPlane.x) + matrix[8]) / matrix[0];
            q.y = (sgn(clipPlane.y) + matrix[9]) / matrix[5];
            q.z = -1.0F;
            q.w = (1.0F + matrix[10]) / matrix[14];

            Vector4 c = clipPlane * (2.0F / Vector3.Dot(clipPlane, q));

            matrix[2] = c.x;
            matrix[6] = c.y;
            matrix[10] = c.z + 1.0F;
            matrix[14] = c.w;
        }

        protected Matrix4x4 HMDMatrix4x4ToMatrix4x4(Valve.VR.HmdMatrix44_t input)
        {
            var m = Matrix4x4.identity;

            m[0, 0] = input.m0;
            m[0, 1] = input.m1;
            m[0, 2] = input.m2;
            m[0, 3] = input.m3;

            m[1, 0] = input.m4;
            m[1, 1] = input.m5;
            m[1, 2] = input.m6;
            m[1, 3] = input.m7;

            m[2, 0] = input.m8;
            m[2, 1] = input.m9;
            m[2, 2] = input.m10;
            m[2, 3] = input.m11;

            m[3, 0] = input.m12;
            m[3, 1] = input.m13;
            m[3, 2] = input.m14;
            m[3, 3] = input.m15;

            return m;
        }

        bool IsVRMode()
        {
            return true;
        }
    }
}