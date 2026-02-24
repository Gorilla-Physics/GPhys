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

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    public enum CameraType
    {
        Security,
        Monitor,
        Television,
        Surveillance,
        Helmet,
        Drone,
        Vehicle,
        Debug
    }

    public class CameraManager : Singleton<CameraManager>
    {
        [System.Serializable]
        public class Camera
        {
            public class Texture
            {
                public RenderTexture renderTexture;
                public Material displayMaterial;
                public TextureRect rect;

                [System.Serializable]
                public class TextureRect
                {
                    public int x;
                    public int y;
                    public int width;
                    public int height;
                }

                public void InitializeRenderTexture(int width = 512, int height = 512, int depth = 16)
                {
                    if (renderTexture != null)
                        renderTexture.Release();

                    renderTexture = new RenderTexture(width, height, depth);
                    renderTexture.name = "CameraRenderTexture";
                    renderTexture.Create();

                    if (displayMaterial == null)
                    {
                        displayMaterial = new Material(Shader.Find("GorillaTag/UberShader"));
                        displayMaterial.mainTexture = renderTexture;
                    }
                }

                public void Cleanup()
                {
                    if (renderTexture != null)
                    {
                        renderTexture.Release();
                        renderTexture = null;
                    }
                    if (displayMaterial != null)
                    {
                        UnityEngine.Object.Destroy(displayMaterial);
                        displayMaterial = null;
                    }
                }
            }

            public int id = 0;
            public CameraType type;
            public Texture texture;
            public PointCamera cameraEntity;
            public bool isActive = false;
            public string targetName = "";
        }

        public List<Camera> cameras = new List<Camera>();
        public Dictionary<int, Camera> cameraLookup = new Dictionary<int, Camera>();

        public int defaultRenderTextureWidth = 512;
        public int defaultRenderTextureHeight = 512;
        public int defaultRenderTextureDepth = 16;

        protected override void Awake()
        {
            base.Awake();
            BuildCameraLookup();
        }

        private void BuildCameraLookup()
        {
            cameraLookup.Clear();
            foreach (var camera in cameras)
            {
                if (!cameraLookup.ContainsKey(camera.id))
                {
                    cameraLookup.Add(camera.id, camera);
                }
            }
        }

        public (int cameraId, Material material) CameraCreate(
            Vector3 position,
            Quaternion rotation = default,
            CameraType type = CameraType.Security,
            Material targetMaterial = null,
            float fov = 90f,
            int renderTextureWidth = 0,
            int renderTextureHeight = 0)
        {
            GameObject cameraObj = new GameObject($"GPhysCamera_{type}_{cameras.Count}");
            cameraObj.transform.position = position;
            cameraObj.transform.rotation = rotation == default ? Quaternion.identity : rotation;

            PointCamera pointCamera = cameraObj.AddComponent<PointCamera>();
            pointCamera.FOV = fov;
            pointCamera.startOn = true;

            int cameraId = cameraObj.GetInstanceID();

            int texWidth = renderTextureWidth > 0 ? renderTextureWidth : defaultRenderTextureWidth;
            int texHeight = renderTextureHeight > 0 ? renderTextureHeight : defaultRenderTextureHeight;

            var camera = RegisterCamera(cameraId, type, pointCamera);

            if (camera != null)
            {
                if (renderTextureWidth > 0 || renderTextureHeight > 0)
                {
                    camera.texture.InitializeRenderTexture(texWidth, texHeight, defaultRenderTextureDepth);
                    if (pointCamera.GetUnityCamera() != null)
                    {
                        pointCamera.GetUnityCamera().targetTexture = camera.texture.renderTexture;
                    }
                }

                if (targetMaterial != null)
                {
                    targetMaterial.mainTexture = camera.texture.renderTexture;
                    Debug.Log($"[CameraManager] Applied camera feed to provided material");
                }

                return (cameraId, camera.texture.displayMaterial);
            }

            Debug.LogError($"[CameraManager] Failed to create camera at position {position}");
            return (-1, null);
        }

        public Camera RegisterCamera(int id, CameraType type, PointCamera cameraEntity)
        {
            if (cameraLookup.ContainsKey(id))
            {
                Debug.LogWarning($"[CameraManager] Camera with ID {id} already exists. Updating instead.");
                return UpdateCamera(id, type, cameraEntity);
            }

            var camera = new Camera
            {
                id = id,
                type = type,
                cameraEntity = cameraEntity,
                texture = new Camera.Texture()
            };

            camera.texture.InitializeRenderTexture(
                defaultRenderTextureWidth,
                defaultRenderTextureHeight,
                defaultRenderTextureDepth
            );

            cameras.Add(camera);
            cameraLookup.Add(id, camera);

            if (cameraEntity != null && cameraEntity.GetUnityCamera() != null)
            {
                cameraEntity.GetUnityCamera().targetTexture = camera.texture.renderTexture;
            }

            Debug.Log($"[CameraManager] Registered camera {id} of type {type}");
            return camera;
        }

        public Camera UpdateCamera(int id, CameraType type, PointCamera cameraEntity)
        {
            if (cameraLookup.TryGetValue(id, out Camera camera))
            {
                camera.type = type;
                camera.cameraEntity = cameraEntity;

                if (cameraEntity != null && cameraEntity.GetUnityCamera() != null)
                {
                    cameraEntity.GetUnityCamera().targetTexture = camera.texture.renderTexture;
                }

                return camera;
            }
            return null;
        }

        public void UnregisterCamera(int id)
        {
            if (cameraLookup.TryGetValue(id, out Camera camera))
            {
                camera.texture?.Cleanup();
                cameras.Remove(camera);
                cameraLookup.Remove(id);
                Debug.Log($"[CameraManager] Unregistered camera {id}");
            }
        }

        public Camera GetCamera(int id)
        {
            return cameraLookup.TryGetValue(id, out Camera camera) ? camera : null;
        }

        public void SetCameraActive(int id, bool active)
        {
            var camera = GetCamera(id);
            if (camera != null && camera.cameraEntity != null)
            {
                camera.isActive = active;
                camera.cameraEntity.SetActive(active);
            }
        }

        public void SetOnAndTurnOthersOff(int id)
        {
            foreach (var camera in cameras)
            {
                bool shouldBeActive = camera.id == id;
                camera.isActive = shouldBeActive;
                camera.cameraEntity?.SetActive(shouldBeActive);
            }
        }

        public Material GetCameraMaterial(int id)
        {
            var camera = GetCamera(id);
            return camera?.texture?.displayMaterial;
        }

        public RenderTexture GetCameraRenderTexture(int id)
        {
            var camera = GetCamera(id);
            return camera?.texture?.renderTexture;
        }

        private void OnDestroy()
        {
            foreach (var camera in cameras)
            {
                camera.texture?.Cleanup();
            }
            cameras.Clear();
            cameraLookup.Clear();
        }
    }

    public class PointCamera : MonoBehaviour
    {
        public float FOV = 90f;
        public float resolution = 256f;
        public bool useScreenAspectRatio = false;

        public bool fogEnable = false;
        public Color fogColor = Color.white;
        public float fogStart = 0f;
        public float fogEnd = 1000f;
        public float fogMaxDensity = 1f;
        public bool fogRadial = false;

        public bool startOn = true;
        public bool isActive = false;

        private UnityEngine.Camera unityCamera;

        private float targetFOV;
        private float degreesPerSecond;
        private Coroutine fovTransition;

        private const float CAM_THINK_INTERVAL = 0.05f;

        public System.Action<PointCamera> OnActivated;
        public System.Action<PointCamera> OnDeactivated;

        private void Awake()
        {
            InitializeCamera();
        }

        private void Start()
        {
            if (startOn)
            {
                SetActive(true);
            }

            if (CameraManager.Instance != null)
            {
                CameraManager.Instance.RegisterCamera(
                    GetInstanceID(),
                    CameraType.Security,
                    this
                );
            }
        }

        private void InitializeCamera()
        {
            unityCamera = GetComponent<UnityEngine.Camera>();
            if (unityCamera == null)
            {
                unityCamera = gameObject.AddComponent<UnityEngine.Camera>();
            }

            unityCamera.fieldOfView = FOV;
            unityCamera.enabled = false;

            ApplyFogSettings();
            targetFOV = FOV;
        }

        private void ApplyFogSettings()
        {
            if (unityCamera == null) return;

            RenderSettings.fog = fogEnable;
            if (fogEnable)
            {
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogStartDistance = fogStart;
                RenderSettings.fogEndDistance = fogEnd;
                RenderSettings.fogDensity = fogMaxDensity;
                RenderSettings.fogMode = fogRadial ? FogMode.ExponentialSquared : FogMode.Linear;
            }
        }

        public void SetActive(bool active)
        {
            if (isActive != active)
            {
                isActive = active;

                if (unityCamera != null)
                {
                    unityCamera.enabled = active;
                }

                if (active)
                {
                    OnActivated?.Invoke(this);
                }
                else
                {
                    OnDeactivated?.Invoke(this);
                }

                Debug.Log($"[PointCamera] {name} set to {(active ? "active" : "inactive")}");
            }
        }

        public void ChangeFOV(float newFOV, float changeTime = 1.0f)
        {
            targetFOV = newFOV;

            if (changeTime <= 0f)
            {
                FOV = targetFOV;
                unityCamera.fieldOfView = FOV;
                return;
            }

            degreesPerSecond = (targetFOV - FOV) / changeTime;

            if (fovTransition != null)
            {
                StopCoroutine(fovTransition);
            }

            fovTransition = StartCoroutine(FOVTransitionCoroutine());
        }

        private IEnumerator FOVTransitionCoroutine()
        {
            while (Mathf.Abs(FOV - targetFOV) > 0.1f)
            {
                float newFOV = FOV + (degreesPerSecond * CAM_THINK_INTERVAL);

                if (degreesPerSecond < 0)
                {
                    if (newFOV <= targetFOV)
                    {
                        newFOV = targetFOV;
                    }
                }
                else
                {
                    if (newFOV >= targetFOV)
                    {
                        newFOV = targetFOV;
                    }
                }

                FOV = newFOV;
                if (unityCamera != null)
                {
                    unityCamera.fieldOfView = FOV;
                }

                yield return new WaitForSeconds(CAM_THINK_INTERVAL);
            }

            FOV = targetFOV;
            if (unityCamera != null)
            {
                unityCamera.fieldOfView = FOV;
            }

            fovTransition = null;
        }

        public void SetOnAndTurnOthersOff()
        {
            PointCamera[] allCameras = FindObjectsOfType<PointCamera>();

            foreach (PointCamera camera in allCameras)
            {
                camera.SetActive(camera == this);
            }
        }

        public UnityEngine.Camera GetUnityCamera()
        {
            return unityCamera;
        }

        public void ApplyToRenderer(Renderer targetRenderer)
        {
            if (CameraManager.Instance != null)
            {
                Material cameraMaterial = CameraManager.Instance.GetCameraMaterial(GetInstanceID());
                if (cameraMaterial != null && targetRenderer != null)
                {
                    targetRenderer.material = cameraMaterial;
                    Debug.Log($"[PointCamera] Applied camera feed to renderer on {targetRenderer.name}");
                }
            }
        }

        public GameObject CreateCameraDisplay(Vector3 position, Vector3 scale)
        {
            GameObject display = GameObject.CreatePrimitive(PrimitiveType.Quad);
            display.name = $"CameraDisplay_{name}";
            display.transform.position = position;
            display.transform.localScale = scale;

            Collider collider = display.GetComponent<Collider>();
            if (collider != null)
            {
                UnityEngine.Object.Destroy(collider);
            }

            ApplyToRenderer(display.GetComponent<Renderer>());

            return display;
        }

        private void OnDestroy()
        {
            if (fovTransition != null)
            {
                StopCoroutine(fovTransition);
            }

            if (CameraManager.Instance != null)
            {
                CameraManager.Instance.UnregisterCamera(GetInstanceID());
            }
        }
    }
}
