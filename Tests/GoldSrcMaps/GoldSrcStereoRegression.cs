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
using System.IO;
using System.Linq;
using GPhys.Types.Maps.GoldSrc;
using Unity.XR.MockHMD;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using Object = UnityEngine.Object;

internal static class GoldSrcStereoRegression
{
    internal static void ConfigureLoader()
    {
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget settings))
        {
            settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(settings, "Assets/GoldSrcXRSettings.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
        }
        const BuildTargetGroup target = BuildTargetGroup.Standalone;
        if (!settings.HasManagerSettingsForBuildTarget(target))
            settings.CreateDefaultManagerSettingsForBuildTarget(target);
        var general = settings.SettingsForBuildTarget(target);
        general.InitManagerOnStart = false;
        if (!general.Manager.activeLoaders.OfType<MockHMDLoader>().Any())
            Require(XRPackageMetadataStore.AssignLoader(general.Manager, typeof(MockHMDLoader).FullName, target),
                "Could not assign the Mock HMD loader for Windows.");
        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(general.Manager);
        AssetDatabase.SaveAssets();
    }

    internal static void Check(string bundlePath, string output)
    {
        var setupCamera = new GameObject("Initialize the test render pipeline").AddComponent<Camera>();
        var setupTarget = RenderTexture.GetTemporary(16, 16, 0);
        setupCamera.enabled = false;
        setupCamera.cullingMask = 0;
        setupCamera.targetTexture = setupTarget;
        setupCamera.Render();
        setupCamera.targetTexture = null;
        RenderTexture.ReleaseTemporary(setupTarget);
        Object.Destroy(setupCamera.gameObject);

        var bundle = AssetBundle.LoadFromFile(bundlePath);
        Require(bundle, "Could not load the GoldSrc shader bundle.");
        var brushShader = bundle.LoadAsset<Shader>(GoldSrcGeometry.GraphPath);
        var skyShader = bundle.LoadAsset<Shader>(GoldSrcGeometry.SkyBrushPath);
        Require(brushShader && skyShader, "The bundle is missing the BSP or sky shader.");

        const int size = 480;
        var eyeTarget = new RenderTexture(new RenderTextureDescriptor(size, size, RenderTextureFormat.ARGB32, 24)
        {
            dimension = TextureDimension.Tex2DArray,
            volumeDepth = 2
        });
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.SetActive(false);
        var mesh = quad.GetComponent<MeshFilter>().sharedMesh;
        var red = Solid(Color.red);
        var green = Solid(Color.green);
        var blue = Solid(Color.blue);
        var sky = new Material(skyShader);
        foreach (string face in new[] { "_North", "_South", "_East", "_West", "_Up", "_Down" }) sky.SetTexture(face, blue);
        var wall = Brush(red, 255);
        var glass = Brush(green, 128);

        try
        {
            Require(eyeTarget.Create(), "Could not create the two-slice XR render texture.");
            using var commands = new CommandBuffer { name = "GoldSrc single-pass stereo" };
            commands.SetRenderTarget(eyeTarget, 0, CubemapFace.Unknown, -1);
            commands.ClearRenderTarget(true, true, Color.black);
            var projection = Matrix4x4.Perspective(80f, 1f, .1f, 40f);
            var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f));
            commands.SetViewProjectionMatrices(view, projection);
            XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(view * Matrix4x4.Translate(Vector3.right * .032f), projection, true, 0);
            XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(view * Matrix4x4.Translate(Vector3.left * .032f), projection, true, 1);
            XRBuiltinShaderConstants.SetBuiltinShaderConstants(commands);
            var stereo = GlobalKeyword.Create("STEREO_INSTANCING_ON");
            commands.EnableKeyword(stereo);
            commands.SetInstanceMultiplier(2);
            Draw(sky, "GoldSrcSky", new Vector3(0f, 0f, 12f), new Vector2(50f, 50f));
            Draw(wall, "Universal Forward", new Vector3(-1.25f, 0f, 3f), new Vector2(2f, 2.8f));
            Draw(glass, "Universal Forward", new Vector3(1.15f, 0f, 3f), new Vector2(1.8f, 2.8f));
            commands.DisableKeyword(stereo);
            commands.SetInstanceMultiplier(1);
            Graphics.ExecuteCommandBuffer(commands);

            var request = AsyncGPUReadback.Request(eyeTarget, 0, TextureFormat.RGBA32);
            request.WaitForCompletion();
            Require(!request.hasError && request.layerCount == 2, "Could not read both single-pass XR texture slices.");
            var eyes = Enumerable.Range(0, 2)
                .Select(eye => (Pixels: request.GetData<Color32>(eye).ToArray(), Width: eyeTarget.width, Height: eyeTarget.height)).ToArray();
            var image = new Texture2D(eyes[0].Width * 2, eyes[0].Height, TextureFormat.RGB24, false);
            for (int i = 0; i < eyes.Length; i++)
                image.SetPixels32(i * eyes[i].Width, 0, eyes[i].Width, eyes[i].Height, eyes[i].Pixels);
            File.WriteAllBytes(Path.Combine(output, "goldsrc-stereo.png"), image.EncodeToPNG());
            Object.Destroy(image);

            var wallCentres = new double[eyes.Length];
            var results = new string[eyes.Length];
            for (int i = 0; i < eyes.Length; i++)
            {
                var pixels = eyes[i].Pixels;
                var wallPixels = Enumerable.Range(0, pixels.Length)
                    .Where(index => pixels[index] is { r: > 190, g: < 25, b: < 25 }).ToArray();
                int skies = pixels.Count(p => p.b > 190 && p.r < 25 && p.g < 25);
                int windows = pixels.Count(p => p.g > 70 && p.b > 70 && p.r < 25);
                string counts = $"Eye {i}: {wallPixels.Length} wall, {skies} sky, {windows} glass pixels";
                Debug.Log(counts);
                if (wallPixels.Length <= 500 || skies <= 500 || windows <= 500)
                    results[i] = counts;
                else
                    wallCentres[i] = wallPixels.Average(index => index % eyes[i].Width);
            }
            Require(results.All(result => result == null), "Missing BSP content in stereo: " +
                string.Join("; ", results.Where(result => result != null)));
            Require(Math.Abs(wallCentres[0] - wallCentres[1]) > 2, "Both textures used the same eye's view matrix.");

            void Draw(Material material, string passName, Vector3 position, Vector2 scale)
            {
                int pass = material.FindPass(passName);
                Require(pass >= 0, $"{material.shader.name} does not contain its '{passName}' pass. Found: " +
                    string.Join(", ", Enumerable.Range(0, material.passCount).Select(material.GetPassName)));
                commands.DrawMesh(mesh, Matrix4x4.TRS(position, Quaternion.identity, new Vector3(scale.x, scale.y, 1f)), material, 0, pass);
            }
        }
        finally
        {
            Object.Destroy(quad);
            Object.Destroy(eyeTarget);
            foreach (var asset in new Object[] { wall, glass, sky, red, green, blue }) Object.Destroy(asset);
            bundle.Unload(true);
        }

        Material Brush(Texture2D texture, byte opacity)
        {
            var material = new Material(brushShader);
            material.SetTexture(GoldSrcGeometry.BaseMap, texture);
            material.SetTexture(GoldSrcGeometry.LightMap, Texture2D.whiteTexture);
            material.SetFloat("_BspLightScale", 1f);
            GoldSrcGeometry.ConfigureBrushMaterial(material, opacity, false);
            return material;
        }

    }

    private static Texture2D Solid(Color color)
    {
        var texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private static void Require(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
    }
}
