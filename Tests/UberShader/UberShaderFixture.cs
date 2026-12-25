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

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GPhys.Types;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using Unity.XR.MockHMD;
using Object = UnityEngine.Object;

public static class UberShaderFixture
{
    private const string RendererPath = "Assets/BundledAssets/GPhys/Renderer/URP-HighFidelity.asset";
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private const string Output = "UberShaderOutput";
    private const string Pending = "GPhysUberShaderFixture.Run";

    public static void BuildRuntime() => Check(() =>
    {
        ConfigureRenderer();
        Directory.CreateDirectory("Assets/Resources");
        const string path = "Assets/Resources/UberShaderLegacyMaterial.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Reference/GTUberShader.shader"));
            AssetDatabase.CreateAsset(material, path);
        }
        const string miniShaderPath = "Assets/LegacyMinistrider.shader";
        File.WriteAllText(miniShaderPath,
            "Shader \"Shader Graphs/ministrider_shader\" { Properties { _PhongBoost (\"Phong boost\", Float) = 1 } SubShader { Pass {} } }");
        AssetDatabase.ImportAsset(miniShaderPath, ImportAssetOptions.ForceSynchronousImport);
        const string miniMaterialPath = "Assets/Resources/LegacyMinistrider.mat";
        if (!AssetDatabase.LoadAssetAtPath<Material>(miniMaterialPath))
        {
            var miniMaterial = new Material(AssetDatabase.LoadAssetAtPath<Shader>(miniShaderPath));
            miniMaterial.SetFloat("_PhongBoost", 7);
            AssetDatabase.CreateAsset(miniMaterial, miniMaterialPath);
        }
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        const string scenePath = "Assets/UberShaderCheck.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.SetApiCompatibilityLevel(UnityEditor.Build.NamedBuildTarget.Standalone, ApiCompatibilityLevel.NET_4_6);
        var report = BuildPipeline.BuildPlayer(new[] { scenePath }, Output + "/Player/UberShaderCheck.exe",
            BuildTarget.StandaloneWindows64, BuildOptions.None);
        Require(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded, "Standalone player build failed.");
    });

    public static void Build() => Check(() =>
    {
        ConfigureRenderer();
        ConfigureXrBundle();
        GraphicsSettings.GetRenderPipelineSettings<URPShaderStrippingSetting>().stripUnusedVariants = true;
        var shader = GetShader();
        var ministrider = AssetDatabase.LoadAssetAtPath<Shader>(UberShaderReplacement.MinistriderAssetPath);
        Require(ministrider && ministrider.name == UberShaderReplacement.MinistriderName, "Missing Ministrider Shader Graph.");
        const string variantsPath = "Assets/GTUberShaderVariants.shadervariants";
        var variants = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(variantsPath);
        if (!variants)
        {
            variants = new ShaderVariantCollection();
            AssetDatabase.CreateAsset(variants, variantsPath);
        }
        variants.Clear();
        var signatures = File.ReadLines(Argument("-uberVariants")).Where(line => !line.StartsWith("#"))
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        foreach (var keywords in signatures)
        {
            try
            {
                variants.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.ScriptableRenderPipeline, keywords));
            }
            catch (ArgumentException exception)
            {
                throw new InvalidOperationException("Invalid UberShader keywords " + string.Join(" ", keywords), exception);
            }
        }
        foreach (bool atlas in new[] { false, true })
        {
            var cutout = atlas
                ? new[] { "_ALPHATEST_ON", "_USE_TEXTURE", "_USE_TEX_ARRAY_ATLAS", "_GT_BASE_MAP_ATLAS_SLICE_SOURCE__UV1_Z" }
                : new[] { "_ALPHATEST_ON", "_USE_TEXTURE" };
            variants.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.ShadowCaster, cutout));
            variants.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.ScriptableRenderPipeline, cutout));
        }
        variants.Add(new ShaderVariantCollection.ShaderVariant(shader, PassType.Meta, "_EMISSION", "_ALPHATEST_ON"));
        Require(variants.variantCount > 300, $"Only {variants.variantCount} material keyword sets were recorded.");
        EditorUtility.SetDirty(variants);
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory(Output);
        var manifest = BuildPipeline.BuildAssetBundles(Output, new[]
        {
            new AssetBundleBuild
            {
                assetBundleName = "gphys-gt-uber",
                assetNames = new[] { UberShaderReplacement.AssetPath, UberShaderReplacement.MinistriderAssetPath, variantsPath }
            }
        }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64);
        Require(manifest, "Unity did not produce the replacement shader bundle.");
        Require(!ShaderUtil.ShaderHasError(shader), Messages(shader));
        Require(!ShaderUtil.ShaderHasError(ministrider), Messages(ministrider));
    });

    public static void Run()
    {
        ConfigureRenderer();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool(Pending, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
            SessionState.SetBool(Pending, false);
            EditorApplication.delayCall += Verify;
        };
    }

    private static void Verify() => Check(() =>
    {
        ConfigureRenderer();
        var commandLine = Environment.GetCommandLineArgs();
        int bundleArg = Array.IndexOf(commandLine, "-uberBundle");
        Shader shader;
        Shader ministrider;
        if (bundleArg >= 0)
        {
            var bundle = AssetBundle.LoadFromFile(commandLine[bundleArg + 1]);
            Require(bundle, "Could not load the Windows shader bundle.");
            shader = bundle.LoadAsset<Shader>(UberShaderReplacement.AssetPath);
            ministrider = bundle.LoadAsset<Shader>(UberShaderReplacement.MinistriderAssetPath);
            Require(shader && shader.isSupported, "The packaged shader is missing or unsupported.");
        }
        else
        {
            shader = GetShader();
            ministrider = AssetDatabase.LoadAssetAtPath<Shader>(UberShaderReplacement.MinistriderAssetPath);
        }
        var original = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Reference/GTUberShader.shader");
        Require(original, "The official shader must be present to verify the interface.");
        Require(original.GetPropertyCount() == shader.GetPropertyCount(), "The shader property count changed.");
        for (int i = 0; i < original.GetPropertyCount(); i++)
        {
            Require(original.GetPropertyName(i) == shader.GetPropertyName(i) &&
                original.GetPropertyType(i) == shader.GetPropertyType(i), "Changed property " + original.GetPropertyName(i));
        }

        using var _ = new MaterialScope(shader, out var material);
        foreach (string pass in new[] { "UniversalForward", "ShadowCaster", "DepthOnly" })
            Require(material.FindPass(pass) >= 0, "Missing pass " + pass);
        if (bundleArg < 0)
        {
            Require(material.FindPass("Meta") >= 0, "Missing pass Meta");
            ShaderUtil.CompilePass(material, 0, true);
        }
        VerifyReplacement(original, shader);
        VerifyBakedLighting(material, false);
        if (bundleArg >= 0) VerifyStereo(material, false);
        VerifyLighting(shader, material, false);
        Require(ministrider && ministrider.isSupported, "Ministrider Shader Graph is missing or unsupported.");
        using var miniScope = new MaterialScope(ministrider, out var miniMaterial);
        if (bundleArg < 0) ShaderUtil.CompilePass(miniMaterial, 0, true);
        Require(!ShaderUtil.ShaderHasError(ministrider), Messages(ministrider));
        VerifyBakedLighting(miniMaterial, true);
        VerifyLighting(ministrider, miniMaterial, true);
        if (bundleArg >= 0) VerifyStereo(miniMaterial, true);
        Require(!ShaderUtil.ShaderHasError(shader), Messages(shader));
    }, true);

    private static void VerifyReplacement(Shader original, Shader shader)
    {
        using var old = new MaterialScope(original, out var material);
        var color = new Color(.13f, .23f, .37f, .61f);
        material.SetColor(BaseColor, color);
        material.SetTexture("_BaseMap", Texture2D.whiteTexture);
        material.SetTextureOffset("_BaseMap", new Vector2(.2f, .3f));
        material.EnableKeyword("_USE_TEXTURE");
        material.renderQueue = 2974;
        material.SetOverrideTag("RenderType", "TransparentCutout");
        material.enableInstancing = true;
        material.SetShaderPassEnabled("ShadowCaster", false);
        var expectedColor = material.GetColor(BaseColor);
        var type = typeof(UberShaderReplacement);
        var shaderField = type.GetField("replacement", BindingFlags.NonPublic | BindingFlags.Static);
        shaderField.SetValue(null, shader);
        UberShaderReplacement.RealtimeEnabled = true;
        try
        {
            UberShaderReplacement.Replace(material);
            Require(material.shader == shader, "The existing material did not switch shaders.");
            Require(material.GetColor(BaseColor) == expectedColor, $"Material color became {material.GetColor(BaseColor)}.");
            Require(material.GetTexture("_BaseMap") == Texture2D.whiteTexture, "The material lost its base texture.");
            Require(material.GetTextureOffset("_BaseMap") == new Vector2(.2f, .3f), "The material lost its UV offset.");
            Require(material.IsKeywordEnabled("_USE_TEXTURE"), "The material lost its texture keyword.");
            Require(material.rawRenderQueue == 2974, $"The material render queue became {material.rawRenderQueue}.");
            Require(material.GetTag("RenderType", false) == "TransparentCutout", "The material lost its render type.");
            Require(material.enableInstancing, "The material lost instancing.");
            Require(!material.GetShaderPassEnabled("ShadowCaster"), "The material started casting shadows.");
            using var other = new MaterialScope(Shader.Find("Universal Render Pipeline/Lit"), out var unrelated);
            UberShaderReplacement.Replace(unrelated);
            Require(unrelated.shader.name == "Universal Render Pipeline/Lit", "Replacement changed an unrelated shader.");
        }
        finally
        {
            UberShaderReplacement.RealtimeEnabled = false;
            shaderField.SetValue(null, null);
        }
        Debug.Log("PASS existing properties, textures, keywords, render queue and shadow state");
    }

    private static void VerifyBakedLighting(Material material, bool ministrider)
    {
        var oldLightmaps = LightmapSettings.lightmaps;
        var oldMode = LightmapSettings.lightmapsMode;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        var filter = floor.GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(filter.sharedMesh);
        mesh.uv2 = Enumerable.Repeat(new Vector2(.5f, .5f), mesh.vertexCount).ToArray();
        filter.sharedMesh = mesh;
        var renderer = floor.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        if (ministrider)
        {
            material.SetTexture("_Base_Texture", Texture2D.whiteTexture);
            material.SetFloat("_Phong_Enable", 0);
        }
        else material.SetColor(BaseColor, Color.white);

        var camera = new GameObject("Baked lightmap camera").AddComponent<Camera>();
        camera.transform.SetPositionAndRotation(new Vector3(0, 5, 0), Quaternion.Euler(90, 0, 0));
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.orthographicSize = 2;
        var target = new RenderTexture(32, 32, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        camera.targetTexture = target;
        var pixel = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true);
        var color = new Texture2D(2, 1, TextureFormat.RGBAHalf, false, true);
        var direction = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true);
        color.filterMode = FilterMode.Point;
        color.SetPixels(new[] { new Color(.45f, .04f, .02f, 1), new Color(.03f, .04f, .51f, 1) });
        color.Apply();
        direction.SetPixel(0, 0, new Color(.5f, 1f, .5f, .5f));
        direction.Apply();
        try
        {
            var map = new LightmapData { lightmapColor = color, lightmapDir = direction };
            LightmapSettings.lightmaps = new[] { map };
            foreach (var mode in new[] { LightmapsMode.NonDirectional, LightmapsMode.CombinedDirectional })
            {
                LightmapSettings.lightmapsMode = mode;
                renderer.lightmapIndex = 0;
                renderer.lightmapScaleOffset = new Vector4(.5f, 1, 0, 0);
                var red = Capture();
                renderer.lightmapScaleOffset = new Vector4(.5f, 1, .5f, 0);
                var blue = Capture();
                Require(red.r > red.b + .12f && blue.b > blue.r + .12f,
                    $"{material.shader.name} failed to sample the {mode} atlas. First UV {red}, second UV {blue}.");
            }

            if (!ministrider)
            {
                direction.SetPixel(0, 0, new Color(.02f, .31f, .57f, 1));
                direction.Apply();
                renderer.lightmapScaleOffset = new Vector4(.5f, 1, 0, 0);
                material.EnableKeyword("_USE_DAY_NIGHT_LIGHTMAP");
                material.EnableKeyword("_UV_SOURCE__UV0");
                Shader.SetGlobalFloat("_GlobalDayNightLerpValue", 0);
                var day = Capture();
                Shader.SetGlobalFloat("_GlobalDayNightLerpValue", 1);
                var night = Capture();
                Require(day.r > day.b + .12f && night.b > night.r + .12f,
                    $"Day/night lightmap change was lost. Day {day}, night {night}.");
            }
            Debug.Log($"PASS {material.shader.name} baked atlas, UV scale and offset, and directional lightmaps");
        }
        finally
        {
            if (!ministrider)
            {
                material.DisableKeyword("_USE_DAY_NIGHT_LIGHTMAP");
                material.DisableKeyword("_UV_SOURCE__UV0");
                Shader.SetGlobalFloat("_GlobalDayNightLerpValue", 0);
            }
            LightmapSettings.lightmaps = oldLightmaps;
            LightmapSettings.lightmapsMode = oldMode;
            foreach (var asset in new Object[] { floor, mesh, camera.gameObject, target, pixel, color, direction })
                Object.DestroyImmediate(asset);
        }

        Color Capture()
        {
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            pixel.ReadPixels(new Rect(16, 16, 1, 1), 0, 0);
            RenderTexture.active = previous;
            return pixel.GetPixel(0, 0);
        }
    }

    private static void VerifyLighting(Shader shader, Material material, bool ministrider)
    {
        ConfigureRenderer();
        RenderSettings.fog = false;
        Shader.SetGlobalColor("_ZoneGroundFogColor", Color.clear);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.GetComponent<Renderer>().sharedMaterial = material;
        floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        if (ministrider)
        {
            material.SetTexture("_Base_Texture", Texture2D.whiteTexture);
            material.SetFloat("_Phong_Enable", 0);
            material.SetFloat("_Metallic", 0);
            material.SetFloat("_Smoothness", 0);
        }
        else material.SetColor(BaseColor, new Color(.33f, .33f, .33f, 1f));
        var camera = new GameObject("Lighting test camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.SetPositionAndRotation(new Vector3(0, 7, 0), Quaternion.Euler(90, 0, 0));
        camera.orthographic = true;
        camera.orthographicSize = 4;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.allowHDR = true;
        var target = new RenderTexture(128, 128, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        camera.targetTexture = target;
        var pixels = new Texture2D(128, 128, TextureFormat.RGBAHalf, false, true);
        var light = new GameObject("Runtime point").AddComponent<Light>();
        light.transform.position = new Vector3(-2, 3, 0);
        light.type = LightType.Point;
        light.range = 10;
        light.color = Color.red;
        light.intensity = 15;
        light.enabled = false;
        var baseline = Capture(Vector3.zero);
        light.enabled = true;
        var point = Capture(Vector3.zero);
        float distanceSqr = light.transform.position.sqrMagnitude;
        float diffuse = ministrider ? .96f : baseline.r;
        float expected = diffuse * light.intensity * (3f / Mathf.Sqrt(distanceSqr)) *
            Mathf.Pow(1f - distanceSqr / (light.range * light.range), 2f) / (1f + distanceSqr);
        float tolerance = ministrider ? .07f : .009f;
        Require(point.r > baseline.r + .035f && Mathf.Abs(point.r - baseline.r - expected) < tolerance &&
            point.g < baseline.g + .01f,
            $"Point falloff differs from SourceSurface. Baseline {baseline}, point {point}, expected delta {expected}");
        light.type = LightType.Spot;
        light.color = Color.green;
        light.spotAngle = 55;
        light.innerSpotAngle = 25;
        light.transform.LookAt(Vector3.zero);
        var spot = Capture(Vector3.zero);
        var outside = Capture(new Vector3(-3f, 0f, 0f));
        Require(Mathf.Abs(spot.g - baseline.g - expected) < tolerance && outside.g < baseline.g + .009f,
            $"Spotlight cone was not respected. Baseline {baseline}, center {spot}, outside {outside}");

        using var cast = new MaterialScope(shader, out var occluderMaterial);
        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocker.transform.position = light.transform.position * .5f;
        blocker.transform.localScale = Vector3.one * .65f;
        var renderer = blocker.GetComponent<Renderer>();
        renderer.sharedMaterial = occluderMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        light.shadowStrength = 1;
        light.shadowBias = .01f;
        light.shadowNormalBias = .01f;
        var cameraData = camera.GetUniversalAdditionalCameraData();
        cameraData.renderShadows = false;
        UberShaderReplacement.RealtimeEnabled = true;
        var service = new GameObject("GPhys runtime shadow service").AddComponent<UberShaderReplacement>();
        var spotShadow = Capture(Vector3.zero);
        Require(light.shadows == LightShadows.Hard && cameraData.renderShadows,
            "The runtime component failed to enable shadows for the game camera and its default spotlight.");
        Require(spotShadow.g < spot.g - expected * .65f, $"Spot atlas produced no visible shadow. Lit {spot.g}, shadow {spotShadow.g}");
        light.type = LightType.Point;
        light.color = Color.red;
        var pointShadow = Capture(Vector3.zero);
        Require(pointShadow.r < point.r - expected * .65f, $"Point atlas produced no visible shadow. Lit {point.r}, shadow {pointShadow.r}");
        light.type = LightType.Directional;
        light.color = Color.blue;
        light.intensity = 1.5f;
        RenderSettings.sun = light;
        var mainShadow = Capture(Vector3.zero);
        renderer.enabled = false;
        var main = Capture(Vector3.zero);
        Require(main.b > baseline.b + .075f && mainShadow.b < main.b - .06f,
            $"Main light or directional shadow was missing. Lit {main.b}, shadow {mainShadow.b}");
        VerifyShadowBudget(camera, service);
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(pixels);
        Object.DestroyImmediate(floor);
        Object.DestroyImmediate(service.gameObject);
        UberShaderReplacement.RealtimeEnabled = false;
        Require(light.shadows == LightShadows.None && !cameraData.renderShadows,
            "Disabling the runtime component did not restore its light and camera settings.");
        Object.DestroyImmediate(camera.gameObject);
        Object.DestroyImmediate(light.gameObject);
        Object.DestroyImmediate(blocker);
        Debug.Log($"PASS {shader.name} SourceSurface falloff, runtime light changes, spot cone and directional, point and spot shadowmaps");

        Color Capture(Vector3 pointWorld)
        {
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
            RenderTexture.active = null;
            var screen = camera.WorldToScreenPoint(pointWorld);
            return pixels.GetPixel((int)screen.x, (int)screen.y);
        }
    }

    private static void VerifyShadowBudget(Camera camera, UberShaderReplacement service)
    {
        var lights = new Light[5];
        for (int i = 0; i < lights.Length; i++)
        {
            var light = new GameObject("Shadow budget test light").AddComponent<Light>();
            light.type = LightType.Point;
            light.intensity = 1;
            light.range = 8;
            light.transform.position = new Vector3(i + 1, 1, 0);
            lights[i] = light;
        }
        lights[0].shadows = LightShadows.Soft;
        lights[1].bakingOutput = new LightBakingOutput { isBaked = true, lightmapBakeType = LightmapBakeType.Baked };
        service.UpdateAutomaticShadows(camera, 60);
        Require(lights[0].shadows == LightShadows.Soft && lights[1].shadows == LightShadows.None,
            "Automatic shadows changed an authored shadow or a baked-only light.");
        Require(lights[2].shadows == LightShadows.Hard && lights[3].shadows == LightShadows.Hard &&
            lights[4].shadows == LightShadows.None, "Automatic local shadows exceeded their budget or selected the wrong lights.");
        foreach (var light in lights) Object.DestroyImmediate(light.gameObject);
    }

    private static void ConfigureRenderer()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(RendererPath);
        Require(pipeline, "Missing fixture URP asset.");
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
    }

    private static void ConfigureXrBundle()
    {
        const BuildTargetGroup target = BuildTargetGroup.Standalone;
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget settings))
        {
            settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(settings, "Assets/GPhysUberXRSettings.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, settings, true);
        }
        if (!settings.HasManagerSettingsForBuildTarget(target))
            settings.CreateDefaultManagerSettingsForBuildTarget(target);
        var general = settings.SettingsForBuildTarget(target);
        general.InitManagerOnStart = false;
        if (!general.Manager.activeLoaders.OfType<MockHMDLoader>().Any())
            Require(XRPackageMetadataStore.AssignLoader(general.Manager, typeof(MockHMDLoader).FullName, target),
                "Windows XR shader variants require a configured XR loader.");
        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(general);
        EditorUtility.SetDirty(general.Manager);
        AssetDatabase.SaveAssets();
    }

    private static void VerifyStereo(Material material, bool ministrider)
    {
        const int size = 180;
        var eyeTarget = new RenderTexture(new RenderTextureDescriptor(size, size, RenderTextureFormat.ARGB32, 24)
        {
            dimension = TextureDimension.Tex2DArray,
            volumeDepth = 2
        });
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.SetActive(false);
        var mesh = quad.GetComponent<MeshFilter>().sharedMesh;
        Texture2D emission = null;
        if (ministrider)
        {
            emission = new Texture2D(1, 1);
            emission.SetPixel(0, 0, Color.red);
            emission.Apply();
            material.SetTexture("_Base_Texture", Texture2D.blackTexture);
            material.SetTexture("_EmissionTexture", emission);
            material.SetFloat("_EmissionStrength", 5);
            material.SetFloat("_CubeMap_Strength", 0);
        }
        else
        {
            material.SetColor(BaseColor, Color.red);
            material.SetFloat("_Cull", 0);
        }
        Require(eyeTarget.Create(), "Could not create the two-eye render texture.");
        using var commands = new CommandBuffer { name = "GPhys UberShader single-pass stereo" };
        commands.SetRenderTarget(eyeTarget, 0, CubemapFace.Unknown, -1);
        commands.ClearRenderTarget(true, true, Color.black);
        var projection = Matrix4x4.Perspective(70, 1, .1f, 20);
        var view = Matrix4x4.Scale(new Vector3(1, 1, -1));
        commands.SetViewProjectionMatrices(view, projection);
        XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(view * Matrix4x4.Translate(Vector3.right * .032f), projection, true, 0);
        XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(view * Matrix4x4.Translate(Vector3.left * .032f), projection, true, 1);
        XRBuiltinShaderConstants.SetBuiltinShaderConstants(commands);
        var stereo = GlobalKeyword.Create("STEREO_INSTANCING_ON");
        commands.EnableKeyword(stereo);
        commands.SetInstanceMultiplier(2);
        int forwardPass = material.FindPass(ministrider ? "Universal Forward" : "UniversalForward");
        Require(forwardPass >= 0, $"Missing stereo forward pass on {material.shader.name}.");
        commands.DrawMesh(mesh, Matrix4x4.Translate(Vector3.forward * 1.6f), material, 0, forwardPass);
        commands.DisableKeyword(stereo);
        commands.SetInstanceMultiplier(1);
        Graphics.ExecuteCommandBuffer(commands);

        var readback = AsyncGPUReadback.Request(eyeTarget, 0, TextureFormat.RGBA32);
        readback.WaitForCompletion();
        Require(!readback.hasError && readback.layerCount == 2, "Both eye textures must be readable.");
        var centers = new double[2];
        var image = new Texture2D(2 * size, size, TextureFormat.RGB24, false);
        for (int eye = 0; eye < 2; eye++)
        {
            var pixels = readback.GetData<Color32>(eye).ToArray();
            var colored = Enumerable.Range(0, pixels.Length)
                .Where(i => pixels[i] is { r: > 180, g: < 25, b: < 25 }).ToArray();
            Require(colored.Length > 100, $"Eye {eye} rendered only {colored.Length} red pixels.");
            centers[eye] = colored.Average(i => i % size);
            image.SetPixels32(eye * size, 0, size, size, pixels);
        }
        Require(Math.Abs(centers[0] - centers[1]) > 2, "Both eyes used the same view matrix.");
        Directory.CreateDirectory(Output);
        string screenshot = ministrider ? "ministrider-stereo.png" : "uber-stereo.png";
        File.WriteAllBytes(Path.Combine(Output, screenshot), image.EncodeToPNG());
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(quad);
        Object.DestroyImmediate(eyeTarget);
        if (emission) Object.DestroyImmediate(emission);
        Debug.Log($"PASS {material.shader.name} packaged stereo instancing. Eye centers {centers[0]:F2}, {centers[1]:F2}");
    }

    private static Shader GetShader()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(UberShaderReplacement.AssetPath);
        Require(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader), shader ? Messages(shader) : "Missing shader");
        return shader;
    }

    private static string Messages(Shader shader) =>
        string.Join("\n", ShaderUtil.GetShaderMessages(shader).Select(item => $"{item.file}:{item.line} {item.message}"));

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static string Argument(string name)
    {
        var args = Environment.GetCommandLineArgs();
        return args[Array.IndexOf(args, name) + 1];
    }

    private static void Check(Action check, bool exit = false)
    {
        try
        {
            check();
            File.WriteAllText(Argument("-uberResult"), "PASS");
            if (exit) EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            File.WriteAllText(Argument("-uberResult"), error.ToString());
            EditorApplication.Exit(1);
        }
    }

    private sealed class MaterialScope : IDisposable
    {
        private readonly Material material;
        internal MaterialScope(Shader shader, out Material created) => material = created = new Material(shader);
        public void Dispose() => Object.DestroyImmediate(material);
    }
}

public sealed class PreserveUberShaderVariants : IShaderVariantStripper
{
    public bool active => true;

    // The URP stripper expects static shadow keywords. Preserve the dynamic UberShader pass.
    public bool CanRemoveVariant(Shader shader, ShaderSnippetData variant, ShaderCompilerData data) =>
        shader.name != UberShaderReplacement.ReplacementName;
}
#endif
