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
using System.Threading.Tasks;
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GPhys.Types.Maps
{
    public sealed class TestArena : GMap
    {
        public const string SceneId = "gp_testarena";
        public const float Size = 1000f;
        private const float HorizonSize = 8000f;

        public override string RoomSceneName => SceneId;
        public override string RoomSceneNameTrimmed => SceneId;
        public override string RoomDisplayName => "Test Arena";
        protected override bool CanSuspendRoom => false;
        protected override Vector3 GetSpawnPosition(Scene scene) => new Vector3(0f, 1.2f, 0f);

        private readonly List<UnityEngine.Object> created = new();
        private Material sky;

        static TestArena()
        {
            PathFinder.SceneNavMeshOverrides[SceneId] = new[] { "0.5", "48" };
        }

        protected override Task<Scene> LoadSceneAsync() => Task.FromResult(SceneManager.CreateScene(SceneId));

        protected override Task PrepareSceneAsync(Scene scene, Action<string> reportStatus)
        {
            var root = new GameObject("Test Arena");
            MapObjectParent = root;
            SceneManager.MoveGameObjectToScene(root, scene);

            var grid = GridTexture();
            var ground = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = "Test Arena ground" };
            if (ground.HasProperty("_BaseMap")) ground.SetTexture("_BaseMap", grid);
            ground.mainTexture = grid;
            ground.mainTextureScale = Vector2.one * (Size / 4f);
            if (ground.HasProperty("_BaseMap")) ground.SetTextureScale("_BaseMap", ground.mainTextureScale);
            if (ground.HasProperty("_Smoothness")) ground.SetFloat("_Smoothness", 0.1f);
            created.Add(grid);
            created.Add(ground);

            var plane = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plane.name = "Ground";
            plane.transform.SetParent(root.transform, false);
            plane.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            plane.transform.localScale = new Vector3(Size, 1f, Size);
            plane.GetComponent<Renderer>().sharedMaterial = ground;
            plane.AddComponent<GorillaSurfaceOverride>().overrideIndex = 0;

            var horizonMaterial = new Material(ground) { name = "Test Arena horizon" };
            horizonMaterial.mainTextureScale = Vector2.one * (HorizonSize / 4f);
            if (horizonMaterial.HasProperty("_BaseMap")) horizonMaterial.SetTextureScale("_BaseMap", horizonMaterial.mainTextureScale);
            created.Add(horizonMaterial);
            var horizon = GameObject.CreatePrimitive(PrimitiveType.Plane);
            horizon.name = "Horizon";
            UnityEngine.Object.Destroy(horizon.GetComponent<Collider>());
            horizon.transform.SetParent(root.transform, false);
            horizon.transform.localPosition = new Vector3(0f, -0.02f, 0f);
            horizon.transform.localScale = new Vector3(HorizonSize / 10f, 1f, HorizonSize / 10f);
            var horizonRenderer = horizon.GetComponent<Renderer>();
            horizonRenderer.sharedMaterial = horizonMaterial;
            horizonRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(root.transform, false);
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            return Task.CompletedTask;
        }

        protected override void OnRoomLoad()
        {
            var shader = Shader.Find("Skybox/Procedural");
            if (shader != null)
            {
                sky = new Material(shader) { name = "Test Arena sky" };
                RenderSettings.skybox = sky;
            }
            else
            {
                foreach (var cam in Camera.allCameras)
                {
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.47f, 0.62f, 0.85f);
                }
            }
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.fog = false;
            DynamicGI.UpdateEnvironment();
            foreach (var cam in Camera.allCameras) cam.farClipPlane = Mathf.Max(cam.farClipPlane, 5000f);

            PathFinder.myCocksName = SceneId;
            PathFinder.BakeOrLoadNavmesh(false);
        }

        protected override void OnRoomUnload()
        {
            foreach (var o in created)
                if (o) UnityEngine.Object.Destroy(o);
            created.Clear();
            if (sky) UnityEngine.Object.Destroy(sky);
        }

        private static Texture2D GridTexture()
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Test Arena grid", wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 };
            var pixels = new Color32[n * n];
            var baseColor = new Color32(168, 172, 176, 255);
            var minor = new Color32(140, 144, 148, 255);
            var major = new Color32(96, 100, 106, 255);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool border = x < 3 || y < 3;
                    bool line = x % (n / 4) < 2 || y % (n / 4) < 2;
                    pixels[y * n + x] = border ? major : line ? minor : baseColor;
                }
            tex.SetPixels32(pixels);
            tex.Apply(true);
            return tex;
        }
    }
}
