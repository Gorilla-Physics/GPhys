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
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class FilmTestPlayer
{
    public static void Build()
    {
        Material Make(string name, Color color)
        {
            var material = new Material(Shader.Find("Unlit/Color")) { color = color, name = name };
            AssetDatabase.CreateAsset(material, "Assets/" + name + ".mat");
            return material;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var test = new GameObject("GPhys filmmaker regression").AddComponent<FilmmakerRegression>();
        test.red = Make("FilmRed", Color.red);
        test.green = Make("FilmGreen", Color.green);
        test.blue = Make("FilmBlue", Color.blue);
        test.white = Make("FilmWhite", Color.white);
        var particleShader = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Unlit/Color");
        test.particle = new Material(particleShader) { name = "FilmParticle" };
        AssetDatabase.CreateAsset(test.particle, "Assets/FilmParticle.mat");

        test.dancer = MakeDancer(test.white);
        test.arrayMaterial = MakeArrayMaterial();
        test.proceduralMaterial = MakeProceduralMaterial();
        test.compressedTone = MakeCompressedTone();

        var camera = new GameObject("Main Camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.gameObject.AddComponent<AudioListener>();
        camera.transform.SetPositionAndRotation(new Vector3(0f, 2f, -8f), Quaternion.Euler(10f, 0f, 0f));
        new GameObject("Sun").AddComponent<Light>().type = LightType.Directional;

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "BaseFloor";
        floor.transform.position = new Vector3(0f, -1000f, 0f);
        test.baseFloor = floor;
        const string scenePath = "Assets/FilmmakerRegression.unity";
        EditorSceneManager.SaveScene(scene, scenePath);
        BakeProbes(scene, scenePath, new Color(0f, 1f, 0f), new Vector3(0f, 1f, 0f));

        var maps = new[]
        {
            MakeMap("FilmMapRed", new Color(1f, 0f, 0f), new Vector3(200f, 0f, 0f), Make("FilmMapRedMarker", Color.red), true, null),
            MakeMap("FilmMapBlue", new Color(0f, 0f, 1f), new Vector3(300f, 0f, 0f), Make("FilmMapBlueMarker", Color.blue), true,
                MakeSky("FilmBlueSky")),
            MakeMap("FilmMapPlain", new Color(0.5f, 0.5f, 0.5f), new Vector3(400f, 0f, 0f), Make("FilmMapPlainMarker", Color.gray), false, null),
        };
        scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        var scenes = new List<string> { scenePath };
        scenes.AddRange(maps);
        BuildReport report = BuildPipeline.BuildPlayer(scenes.ToArray(), "Player/FilmmakerRegression.exe",
            BuildTarget.StandaloneWindows64, BuildOptions.Development);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    private static Material MakeProceduralMaterial()
    {
        const string path = "Assets/FilmProcedural.shader";
        File.WriteAllText(path, @"Shader ""FilmTest/Procedural""
{
    Properties { _PaintMap (""Paint"", 2D) = ""white"" {} _PulseColor (""Pulse"", Color) = (1,1,1,1) }
    SubShader { Pass { CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #include ""UnityCG.cginc""
    sampler2D _PaintMap; float4 _PulseColor;
    struct v2f { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert(appdata_base v) { v2f o; o.position = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
    float4 frag(v2f i) : SV_Target { return tex2D(_PaintMap, i.uv) * _PulseColor; }
    ENDCG } }
}");
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(path)) { name = "FilmProcedural" };
        AssetDatabase.CreateAsset(material, "Assets/FilmProcedural.mat");
        return material;
    }

    private static Material MakeArrayMaterial()
    {
        const string path = "Assets/FilmAtlas.shader";
        File.WriteAllText(path, @"Shader ""FilmTest/Atlas""
{
    Properties
    {
        _BaseMap_Atlas (""Atlas"", 2DArray) = """" {}
        _BaseMap_AtlasSlice (""Atlas Slice"", Float) = 0
        _Tint (""Tint"", Color) = (1,1,1,1)
    }
    SubShader
    {
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma require 2darray
            #include ""UnityCG.cginc""
            UNITY_DECLARE_TEX2DARRAY(_BaseMap_Atlas);
            float _BaseMap_AtlasSlice;
            fixed4 _Tint;
            struct v2f { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; };
            v2f vert (appdata_full v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = float3(v.texcoord.xy, _BaseMap_AtlasSlice); return o; }
            fixed4 frag (v2f i) : SV_Target { return UNITY_SAMPLE_TEX2DARRAY(_BaseMap_Atlas, i.uv) * _Tint; }
            ENDCG
        }
    }
}
");
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(path)) { name = "FilmAtlas" };
        AssetDatabase.CreateAsset(material, "Assets/FilmAtlas.mat");
        return material;
    }

    private static string MakeMap(string name, Color ambient, Vector3 centre, Material marker, bool bake, Material sky)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = name + "Floor";
        floor.transform.position = centre;
        floor.transform.localScale = new Vector3(10f, 0.2f, 10f);
        floor.GetComponent<Renderer>().sharedMaterial = marker;
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name + "Marker";
        cube.transform.position = centre + Vector3.up;
        cube.GetComponent<Renderer>().sharedMaterial = marker;
        if (sky != null) new GameObject(name + "Sky").AddComponent<Skybox>().material = sky;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = ambient;
        RenderSettings.fog = true;
        RenderSettings.fogColor = ambient;
        RenderSettings.fogDensity = 0.001f;
        string path = "Assets/" + name + ".unity";
        EditorSceneManager.SaveScene(scene, path);
        if (bake) BakeProbes(scene, path, ambient, centre + Vector3.up);
        return path;
    }

    private static Material MakeSky(string name)
    {
        var material = new Material(Shader.Find("Skybox/Procedural")) { name = name };
        AssetDatabase.CreateAsset(material, "Assets/" + name + ".mat");
        return material;
    }

    private static void BakeProbes(UnityEngine.SceneManagement.Scene scene, string path, Color colour, Vector3 centre)
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = colour;
        var probes = new GameObject("Probes").AddComponent<LightProbeGroup>();
        var positions = new List<Vector3>();
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                    positions.Add(centre + new Vector3(x * 3f, y * 1.5f, z * 3f));
        probes.probePositions = positions.ToArray();
        var light = new GameObject("Bake Light").AddComponent<Light>();
        light.type = LightType.Point;
        light.color = colour;
        light.intensity = 2f;
        light.range = 30f;
        light.transform.position = centre + Vector3.up * 4f;
        light.lightmapBakeType = LightmapBakeType.Baked;
        var settings = new LightingSettings
        {
            name = scene.name + " Lighting",
            bakedGI = true,
            realtimeGI = false,
            lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
            lightmapResolution = 2f,
            directSampleCount = 8,
            indirectSampleCount = 16,
            environmentSampleCount = 16,
            maxBounces = 1,
            filteringMode = LightingSettings.FilterMode.None,
        };
        AssetDatabase.CreateAsset(settings, "Assets/" + scene.name + "Lighting.lighting");
        Lightmapping.lightingSettings = settings;
        EditorSceneManager.SaveScene(scene, path);
        if (!Lightmapping.Bake()) Debug.LogError("Baking light probes failed for " + path);
        EditorSceneManager.SaveScene(scene, path);
    }

    private static GameObject MakeDancer(Material material)
    {
        var root = new GameObject("FilmDancer");
        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
        arm.name = "Arm";
        arm.transform.SetParent(body.transform, false);
        arm.transform.localPosition = new Vector3(0.6f, 0f, 0f);
        arm.transform.localScale = new Vector3(0.8f, 0.2f, 0.2f);
        foreach (var r in root.GetComponentsInChildren<Renderer>()) r.sharedMaterial = material;

        var wave = new AnimationClip { name = "Wave" };
        AnimationUtility.SetEditorCurve(wave, EditorCurveBinding.FloatCurve("Body/Arm", typeof(Transform), "localEulerAnglesRaw.z"), AnimationCurve.Linear(0f, 0f, 1f, 90f));
        AssetDatabase.CreateAsset(wave, "Assets/FilmWave.anim");
        var lift = new AnimationClip { name = "Lift" };
        AnimationUtility.SetEditorCurve(lift, EditorCurveBinding.FloatCurve("Body", typeof(Transform), "m_LocalPosition.y"), AnimationCurve.Linear(0f, 0f, 2f, 1f));
        AssetDatabase.CreateAsset(lift, "Assets/FilmLift.anim");
        var controller = AnimatorController.CreateAnimatorControllerAtPathWithClip("Assets/FilmDancer.controller", wave);
        controller.AddMotion(lift);
        root.AddComponent<Animator>().runtimeAnimatorController = controller;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/FilmDancer.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    private static AudioClip MakeCompressedTone()
    {
        const string path = "Assets/FilmCompressedTone.wav";
        const int rate = 44100;
        using (var stream = File.Create(path))
        using (var w = new BinaryWriter(stream))
        {
            int frames = rate;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + frames * 2);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(frames * 2);
            for (int i = 0; i < frames; i++) w.Write((short)(Math.Sin(i * 2.0 * Math.PI * 440.0 / rate) * 16000));
        }
        AssetDatabase.ImportAsset(path);
        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.7f;
        importer.defaultSampleSettings = settings;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }
}
