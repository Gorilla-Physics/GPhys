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

using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GPhys.Types
{
    public class MirrorReflection : MonoBehaviour
    {
        public enum ReflectionType { nonVR, leftEye, rightEye }

        public ReflectionType reflectionType = ReflectionType.nonVR;
        public int textureSize = 768;
        public Camera.StereoscopicEye eye = Camera.StereoscopicEye.Left;
        public MirrorReflection linkedPortal;
        public MirrorReflection otherEye;
        public bool hideViewWhenNoLinkedPortal = true;
        public MeshRenderer tuffrender;
        public Texture2D NullTexture;
        public Material portalMaterial;
        public int m_framesNeededToUpdate;
        internal System.Func<GameObject> LocalRig;
        internal bool fromGun;   // spoken for, don't link strangers to it

        private static readonly int LeftTexture = Shader.PropertyToID("_ReflectionTexLeft");
        private static readonly int RightTexture = Shader.PropertyToID("_ReflectionTexRight");
        private static bool rendering;
        private Camera mirrorCam;
        private Skybox sky;
        private RenderTexture reflectionTexture;
        private MaterialPropertyBlock properties;
        private Plane[] frustum;
        private int renderedFrame = -1;
        private Camera lastSource;
        private PortalRigPreview rigPreview;

        public void Init()
        {
            if (mirrorCam || !tuffrender) return;
            properties = new MaterialPropertyBlock();
            frustum = new Plane[6];
            renderedFrame = -1;
            eye = reflectionType == ReflectionType.rightEye ? Camera.StereoscopicEye.Right : Camera.StereoscopicEye.Left;
            var owner = new GameObject("Portal camera", typeof(Camera), typeof(Skybox)) { hideFlags = HideFlags.DontSave };
            owner.tag = "Respawn";
            mirrorCam = owner.GetComponent<Camera>();
            mirrorCam.enabled = false;
            mirrorCam.stereoTargetEye = StereoTargetEyeMask.None;
            mirrorCam.GetUniversalAdditionalCameraData().allowXRRendering = false;
            sky = owner.GetComponent<Skybox>();
        }

        private void OnEnable() => RenderPipelineManager.beginCameraRendering += UpdateCamera;
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= UpdateCamera;

        private void OnDestroy()
        {
            if (reflectionTexture) Destroy(reflectionTexture);
            if (mirrorCam) Destroy(mirrorCam.gameObject);
            rigPreview?.Dispose();
        }

        private void UpdateCamera(ScriptableRenderContext context, Camera camera)
        {
            if (rendering || !mirrorCam || !tuffrender || camera.CompareTag("Respawn") ||
                camera.cameraType is not (UnityEngine.CameraType.Game or UnityEngine.CameraType.SceneView)) return;
            bool stereo = camera.stereoEnabled;
            if (reflectionType == ReflectionType.rightEye && !stereo ||
                reflectionType == ReflectionType.nonVR && stereo && otherEye) return;

            var destinationRenderer = linkedPortal ? linkedPortal.tuffrender : null;
            if (hideViewWhenNoLinkedPortal) tuffrender.enabled = destinationRenderer;
            if (!destinationRenderer)
            {
                AssignTexture(NullTexture);
                return;
            }

            var source = new PortalPose(tuffrender.transform);
            var destination = new PortalPose(destinationRenderer.transform);
            Matrix4x4 view = stereo ? camera.GetStereoViewMatrix(eye) : camera.worldToCameraMatrix;
            Matrix4x4 projection = stereo ? camera.GetStereoProjectionMatrix(eye) : camera.projectionMatrix;
            GeometryUtility.CalculateFrustumPlanes(projection * view, frustum);
            if (source.Side(view.inverse.GetColumn(3)) <= 0f || !GeometryUtility.TestPlanesAABB(frustum, tuffrender.bounds)) return;
            int interval = Mathf.Max(1, m_framesNeededToUpdate + 1);
            if (camera == lastSource && Time.frameCount - renderedFrame < interval && renderedFrame >= 0) return;

            EnsureTexture(camera);
            mirrorCam.CopyFrom(camera);
            mirrorCam.enabled = false;
            mirrorCam.targetTexture = reflectionTexture;
            mirrorCam.stereoTargetEye = StereoTargetEyeMask.None;
            mirrorCam.clearFlags = camera.clearFlags is CameraClearFlags.Depth or CameraClearFlags.Nothing
                ? CameraClearFlags.SolidColor : camera.clearFlags;
            mirrorCam.rect = new Rect(0, 0, 1, 1);
            sky.material = camera.TryGetComponent<Skybox>(out var cameraSky) && cameraSky.enabled ? cameraSky.material : null;
            sky.enabled = sky.material;
            Matrix4x4 portalView = view * source.MatrixTo(destination).inverse;
            Matrix4x4 inverse = portalView.inverse;
            mirrorCam.transform.SetPositionAndRotation(inverse.GetColumn(3),
                Quaternion.LookRotation(-(Vector3)inverse.GetColumn(2), inverse.GetColumn(1)));
            mirrorCam.worldToCameraMatrix = portalView;
            mirrorCam.projectionMatrix = projection;
            var normal = portalView.MultiplyVector(destination.Normal).normalized;
            var point = portalView.MultiplyPoint(destination.Center + destination.Normal * .012f);
            var clip = new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal));
            mirrorCam.projectionMatrix = mirrorCam.CalculateObliqueMatrix(clip);
            mirrorCam.cullingMatrix = mirrorCam.projectionMatrix * portalView;

            var rig = LocalRig?.Invoke();
            PortalRigPreview preview = null;
            if (rig)
            {
                var owner = reflectionType == ReflectionType.rightEye && otherEye ? otherEye : this;
                preview = owner.rigPreview ??= new PortalRigPreview();
                var portal = tuffrender.GetComponent<Portal>();
                preview.Prepare(rig, source, destination, portal ? portal.Radius : new Vector2(4f, 4f));
            }
            bool sourceHidden = tuffrender.forceRenderingOff, exitHidden = destinationRenderer.forceRenderingOff;
            rendering = true;
            try
            {
                tuffrender.forceRenderingOff = true;
                destinationRenderer.forceRenderingOff = true;
                preview?.Show(mirrorCam.cullingMask);
                UniversalRenderPipeline.RenderSingleCamera(context, mirrorCam);
                AssignTexture(reflectionTexture);
                renderedFrame = Time.frameCount;
                lastSource = camera;
            }
            finally
            {
                tuffrender.forceRenderingOff = sourceHidden;
                destinationRenderer.forceRenderingOff = exitHidden;
                preview?.Hide();
                rendering = false;
            }
        }

        private void EnsureTexture(Camera camera)
        {
            int cap = Mathf.Max(32, textureSize);
            float aspect = Mathf.Max(.1f, camera.aspect);
            int width = Mathf.Max(32, Mathf.RoundToInt(cap * Mathf.Min(1f, aspect)));
            int height = Mathf.Max(32, Mathf.RoundToInt(cap / Mathf.Max(1f, aspect)));
            if (reflectionTexture && reflectionTexture.width == width && reflectionTexture.height == height) return;
            if (reflectionTexture) Destroy(reflectionTexture);
            reflectionTexture = new RenderTexture(width, height, 24, RenderTextureFormat.DefaultHDR)
            {
                name = "Portal " + eye,
                hideFlags = HideFlags.DontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
        }

        private void AssignTexture(Texture texture)
        {
            tuffrender.GetPropertyBlock(properties);
            properties.SetTexture(reflectionType == ReflectionType.rightEye ? RightTexture : LeftTexture,
                texture ? texture : Texture2D.blackTexture);
            tuffrender.SetPropertyBlock(properties);
        }
    }
}
