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
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace GPhys.Types.Maps.Source
{
    // ViewDrawScene_Intro. while a map camera has you it plays on a screen the size of a house, because
    // zooming a headset from 1 to 40 degrees is how you lose a player and their lunch. once you can look
    // around again the shots get blended straight over your own eyes.
    [DefaultExecutionOrder(31000)]
    internal sealed class SourceIntroView : MonoBehaviour
    {
        internal const int Width = 1280, Height = 720;
        internal const float ScreenHalfHeight = .56f;
        private static readonly int Scene = Shader.PropertyToID("_IntroScene"), Player = Shader.PropertyToID("_IntroPlayer"),
            Turn = Shader.PropertyToID("_IntroTurn"), Eye = Shader.PropertyToID("_IntroEye"), Fade = Shader.PropertyToID("_IntroFade"),
            Modes = Shader.PropertyToID("_IntroModes"), Screen = Shader.PropertyToID("_IntroScreen");
        private static AssetBundle shaders;

        private readonly UniversalRenderPipeline.SingleCameraRequest request = new();
        private readonly List<Renderer> body = new();
        private readonly List<Renderer> hidden = new();
        private readonly Matrix4x4[] turns = new Matrix4x4[2];
        private readonly Vector4[] eyes = new Vector4[2];
        private SourceEntityIO map;
        private SourceHdr hdr;
        private RenderTexture scene, player;
        private Camera shooter;
        private Material material;
        private Pass pass;
        private float yaw, nextBody;
        private bool facing;

        internal RenderTexture SceneShot => scene;
        internal RenderTexture PlayerShot => player;
        internal bool OnScreen { get; private set; }
        internal bool Drawing => material;

        internal static Shader LoadShader()
        {
            var found = Shader.Find("Hidden/GPhys/SourceIntro");
            if (found) return found;
            if (!shaders)
            {
                using var resource = typeof(SourceIntroView).Assembly.GetManifestResourceStream("GPhys.SourceIntroShader");
                if (resource == null) return null;
                using var buffer = new System.IO.MemoryStream();
                resource.CopyTo(buffer);
                shaders = AssetBundle.LoadFromMemory(buffer.ToArray());
            }
            return shaders ? shaders.LoadAsset<Shader>("Assets/SourceIntro.shader") : null;
        }

        internal void Bind(SourceEntityIO owner)
        {
            map = owner;
            if (material) return;
            var shader = LoadShader();
            if (!shader || !shader.isSupported)
            {
                Log.Warn("[Source] no shader for script_intro, so no fancy camera tricks today.");
                enabled = false;
                return;
            }
            material = CoreUtils.CreateEngineMaterial(shader);
            pass = new Pass(material);
            scene = Film("Source intro scene");
            player = Film("Source intro player");
            var obj = new GameObject("Source intro camera");
            obj.transform.SetParent(transform, false);
            shooter = obj.AddComponent<Camera>();
            shooter.enabled = false;
            var data = obj.AddComponent<UniversalAdditionalCameraData>();
            data.allowXRRendering = false;
            data.renderPostProcessing = false;
            RenderPipelineManager.beginCameraRendering += Enqueue;
        }

        private static RenderTexture Film(string name) => new(Width, Height, 24, RenderTextureFormat.ARGBHalf)
        {
            name = name, antiAliasing = 4, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
        };

        private void LateUpdate()
        {
            if (!material || map == null || map.ActiveIntro is not { } intro) return;
            var main = Camera.main;
            if (!main) return;
            OnScreen = map.ViewControlActive;
            Aim(main);
            var mine = OnScreen ? map.ViewControlPose : new Pose(main.transform.position, main.transform.rotation);
            float fov = intro.ShotFov > 0f ? intro.ShotFov : map.PlayerFov;
            if (Time.time >= nextBody)
            {
                nextBody = Time.time + 1f;
                body.Clear();
                SourceGameHooks.PlayerBody(body);
            }
            foreach (var part in body)
                if (part && !part.forceRenderingOff)
                {
                    part.forceRenderingOff = true;
                    hidden.Add(part);
                }
            try
            {
                if (intro.Shot(out var pose)) Film(main, pose, fov, scene);
                else Blank(scene);
                if (OnScreen) Film(main, mine, map.PlayerFov, player);
            }
            finally
            {
                foreach (var part in hidden) if (part) part.forceRenderingOff = false;
                hidden.Clear();
            }

            if (!hdr) hdr = GetComponentInParent<SourceHdr>();
            var fade = intro.Fade;
            material.SetTexture(Scene, scene);
            material.SetTexture(Player, player);
            material.SetColor(Fade, new Color(fade.r, fade.g, fade.b, 1f).linear * new Color(1, 1, 1, fade.a));
            material.SetVector(Modes, new Vector4(intro.Mode, intro.NextMode, intro.Along, OnScreen ? 0f : 1f));
        }

        // the screen hangs off your body and not your face, so teleports take it along and looking around doesn't.
        private void Aim(Camera main)
        {
            var rig = main.transform.parent;
            float under = rig ? rig.eulerAngles.y : 0f;
            if (!OnScreen) { facing = false; return; }
            if (facing) return;
            facing = true;
            yaw = main.transform.eulerAngles.y - under;
        }

        private void Film(Camera main, Pose pose, float fov, RenderTexture film)
        {
            if (!RenderPipeline.SupportsRenderRequest(shooter, request)) return;
            shooter.CopyFrom(main);
            shooter.enabled = false;
            shooter.targetTexture = null;
            shooter.rect = new Rect(0, 0, 1, 1);
            shooter.ResetWorldToCameraMatrix();
            shooter.ResetCullingMatrix();
            shooter.ResetProjectionMatrix();
            shooter.orthographic = false;
            shooter.allowHDR = true;
            shooter.allowMSAA = true;
            shooter.useOcclusionCulling = false;
            shooter.nearClipPlane = 3f * SourceBsp.Units;
            shooter.aspect = (float)Width / Height;
            // source fovs are how wide a 4:3 monitor sees.
            shooter.fieldOfView = Mathf.Clamp(2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(fov * .5f * Mathf.Deg2Rad) * .75f), .1f, 170f);
            shooter.transform.SetPositionAndRotation(pose.position, pose.rotation);
            request.destination = film;
            RenderPipeline.SubmitRenderRequest(shooter, request);
        }

        private static void Blank(RenderTexture film)
        {
            var before = RenderTexture.active;
            RenderTexture.active = film;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = before;
        }

        private void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (!material || map == null || map.ActiveIntro == null || camera == shooter || camera.targetTexture && camera != Camera.main ||
                camera.cameraType is not (UnityEngine.CameraType.Game or UnityEngine.CameraType.VR) ||
                camera.GetUniversalAdditionalCameraData() is not { renderType: CameraRenderType.Base } data) return;
            var rig = Camera.main ? Camera.main.transform.parent : null;
            var straight = Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.Euler(0f, (rig ? rig.eulerAngles.y : 0f) + yaw, 0f)));
            float widest = 0f;
            for (int i = 0; i < 2; i++)
            {
                var eye = (Camera.StereoscopicEye)i;
                bool stereo = camera.stereoEnabled;
                var lens = stereo ? camera.GetStereoProjectionMatrix(eye) : camera.projectionMatrix;
                eyes[i] = new Vector4(1f / lens.m00, 1f / lens.m11, lens.m02, lens.m12);
                turns[i] = OnScreen ? straight * (stereo ? camera.GetStereoViewMatrix(eye) : camera.worldToCameraMatrix).inverse
                    : Matrix4x4.Scale(new Vector3(1f, 1f, -1f));
                widest = Mathf.Max(widest, (1f + Mathf.Abs(lens.m12)) / lens.m11, (1f + Mathf.Abs(lens.m02)) / lens.m00 * Height / Width);
            }
            float half = OnScreen ? ScreenHalfHeight : widest;
            material.SetVectorArray(Eye, eyes);
            material.SetMatrixArray(Turn, turns);
            material.SetVector(Screen, new Vector4(half * Width / Height, half, hdr && hdr.Working ? map.ToneMap.Exposure : 1f));
            data.scriptableRenderer?.EnqueuePass(pass);
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            CoreUtils.Destroy(material);
            if (shooter) Destroy(shooter.gameObject);
            foreach (var film in new[] { scene, player })
                if (film)
                {
                    film.Release();
                    Destroy(film);
                }
        }

        private sealed class Pass : ScriptableRenderPass
        {
            private readonly Material material;

            internal Pass(Material material)
            {
                this.material = material;
                profilingSampler = new ProfilingSampler("Source intro");
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 1; // right behind SourceHdr
                requiresIntermediateTexture = true;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var resources = frame.Get<UniversalResourceData>();
                if (resources.isActiveTargetBackBuffer) return;
                var source = resources.activeColorTexture;
                var descriptor = graph.GetTextureDesc(source);
                descriptor.name = "Source intro camera color";
                descriptor.clearBuffer = false;
                var destination = graph.CreateTexture(descriptor);
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, destination, material, 0), "Source intro");
                resources.cameraColor = destination;
            }
        }
    }
}
