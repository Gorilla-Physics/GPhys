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
using GPhys.Types.GameModes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Bakes the Be The Monster maps into saved scenes and assets, then builds two bundles:
// bethemonster (meshes, textures, lightmaps, cubemaps, materials, navmeshes, runtime data) and
// bethemonsterscenes (the scenes). Copied into GPhysUnity (outside any Editor folder, so the map builders can be attached) by Tests/MonsterMaps/BuildBundles.ps1.
public static class BeTheMonsterBundles
{
    private const string Root = "Assets/BundledAssets/BeTheMonster";
    private const string Scenes = Root + "/Scenes", Maps = Root + "/Maps", Monster = Root + "/Monster", Sounds = Root + "/Sounds";
    private const string MonsterAsset = Monster + "/chainsaw_monster.asset";
    private const string AssetsBundle = "bethemonster", ScenesBundle = "bethemonsterscenes";

    private static readonly (string Scene, Type Builder)[] Arenas =
    {
        ("gp_monster_0", typeof(MonsterMapFacility)),
        ("gp_monster_1", typeof(MonsterMapMeatCaves)),
        ("gp_monster_2", typeof(MonsterMapBackrooms)),
    };

    [MenuItem("GPhys/Be The Monster/Bake Maps and Build Bundles")]
    public static void BakeAndBuild()
    {
        var report = new List<string>();
        Bake(report);
        Build(report);
        Debug.Log("[Be The Monster] " + string.Join("\n", report));
    }

    // Batch mode entry: -executeMethod BeTheMonsterBundles.BuildFromCommandLine -beTheMonsterReport <file>
    public static void BuildFromCommandLine()
    {
        var args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "-beTheMonsterReport");
        string reportPath = at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        var report = new List<string>();
        // -beTheMonsterSkipMaps keeps the maps baked last time and only redoes the monster, its sounds and the bundles.
        bool skipMaps = Array.IndexOf(args, "-beTheMonsterSkipMaps") >= 0;
        try
        {
            Bake(report, skipMaps);
            Build(report);
            report.Add("PASS");
            if (reportPath != null) File.WriteAllLines(reportPath, report);
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            report.Add("FAIL " + error);
            if (reportPath != null) File.WriteAllLines(reportPath, report);
            EditorApplication.Exit(1);
        }
    }

    private static void Bake(List<string> report, bool skipMaps = false)
    {
        BakeMonster(report);
        if (skipMaps && Arenas.All(a => File.Exists($"{Scenes}/{a.Scene}.unity") && File.Exists($"{Maps}/{a.Scene}.asset")))
        {
            report.Add("Maps: kept from the last bake");
            return;
        }
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/SourceSurface.shader");
        if (!shader || !shader.isSupported) throw new InvalidOperationException("GPhys/SourceSurface is missing or does not compile.");
        var monitor = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/SecurityMonitor.shader");
        if (!monitor || !monitor.isSupported) throw new InvalidOperationException("GPhys/SecurityMonitor is missing or does not compile.");
        if (!GraphicsSettings.defaultRenderPipeline)
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/BundledAssets/GPhys/Renderer/URP-HighFidelity.asset");
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
        }
        Directory.CreateDirectory(Scenes);
        Directory.CreateDirectory(Maps);

        foreach (var (sceneName, builder) in Arenas)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.skybox = null;

            var root = new GameObject(sceneName);
            var map = (MonsterMap)root.AddComponent(builder);
            map.Export = true;
            var started = DateTime.UtcNow;
            var build = map.Build(MapStage.Finished, shader, LoadProp);
            while (build.MoveNext()) { }
            root.name = map.Title;
            var navigation = map.BakeNavigation();
            var data = MonsterMapData.From(map);

            // Animated lights, ambient probes and glows are rebuilt by GPhys from the runtime data.
            foreach (var light in root.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(light.gameObject);
            foreach (var component in root.GetComponentsInChildren<MonsterMapLights>(true)) Object.DestroyImmediate(component);
            foreach (var component in root.GetComponentsInChildren<MonsterMapAmbient>(true)) Object.DestroyImmediate(component);
            foreach (var component in root.GetComponentsInChildren<MonsterMapGlows>(true)) Object.DestroyImmediate(component.gameObject);

            string container = $"{Maps}/{sceneName}.asset";
            AssetDatabase.DeleteAsset(container);
            navigation.name = sceneName;
            AssetDatabase.CreateAsset(navigation, container);
            int saved = SaveAssets(root, container);
            string dataPath = $"{Maps}/{sceneName}_data.bytes";
            File.WriteAllBytes(dataPath, data.Write());
            AssetDatabase.ImportAsset(dataPath);

            map.ReleaseAssets();
            Object.DestroyImmediate(map);
            string scenePath = $"{Scenes}/{sceneName}.unity";
            if (!EditorSceneManager.SaveScene(scene, scenePath)) throw new InvalidOperationException("Could not save " + scenePath);

            AssetImporter.GetAtPath(scenePath).SetAssetBundleNameAndVariant(ScenesBundle, "");
            AssetImporter.GetAtPath(container).SetAssetBundleNameAndVariant(AssetsBundle, "");
            AssetImporter.GetAtPath(dataPath).SetAssetBundleNameAndVariant(AssetsBundle, "");
            report.Add($"{map.Title}: {(DateTime.UtcNow - started).TotalSeconds:F1}s, {saved} assets, {data.Lights.Count} animated lights, " +
                $"{data.Glows.Count} glows, {data.Props.Count} props, {data.Cameras.Count} cameras, {data.Monitors.Count} monitors, {data.Blood.Count} blood, {root.GetComponentsInChildren<ReflectionProbe>(true).Length} reflection probes, {map.Report}");
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
    }

    // The chainsaw monster's model and saw, and every monster and gore sound (copied into Sounds/ by BuildBundles.ps1).
    private static void BakeMonster(List<string> report)
    {
        var gorilla = AssetDatabase.LoadAssetAtPath<Mesh>(ChainsawMonsterBundle.GorillaMesh);
        report.Add("Chainsaw monster: " + ChainsawMonsterBundle.BakeAsset(MonsterAsset, gorilla));
        AssetImporter.GetAtPath(MonsterAsset).SetAssetBundleNameAndVariant(AssetsBundle, "");
        report.Add($"Sounds: {ChainsawMonsterBundle.ImportSounds(Sounds, AssetsBundle)} clips");
    }

    private static string[] SoundPaths() =>
        AssetDatabase.FindAssets("t:AudioClip", new[] { Sounds }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();

    // Writes every generated mesh, material and texture the map uses into its asset file. Surface
    // textures and reflection cubemaps are block-compressed; lightmaps keep full precision.
    private static int SaveAssets(GameObject root, string container)
    {
        var done = new HashSet<Object>();
        void Add(Object asset)
        {
            if (!asset || AssetDatabase.Contains(asset) || !done.Add(asset)) return;
            if (asset is Texture2D texture && (texture.name.EndsWith(" albedo") || texture.name.EndsWith(" normal")))
                EditorUtility.CompressTexture(texture, TextureFormat.DXT5, TextureCompressionQuality.Best);
            else if (asset is Cubemap cube)
                EditorUtility.CompressCubemapTexture(cube, TextureFormat.DXT1, (int)TextureCompressionQuality.Best);
            AssetDatabase.AddObjectToAsset(asset, container);
        }
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true)) Add(filter.sharedMesh);
        foreach (var collider in root.GetComponentsInChildren<MeshCollider>(true)) Add(collider.sharedMesh);
        foreach (var probe in root.GetComponentsInChildren<ReflectionProbe>(true)) Add(probe.customBakedTexture);
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            foreach (var material in renderer.sharedMaterials)
            {
                if (!material) continue;
                foreach (string property in material.GetTexturePropertyNames()) Add(material.GetTexture(property));
                Add(material);
            }
        return done.Count;
    }

    // Built-in props come from the GPhys bundle; find them by asset name the way the game does.
    private static GameObject LoadProp(string name)
    {
        foreach (string path in AssetDatabase.GetAssetPathsFromAssetBundleAndAssetName("gphys", name))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab) return prefab;
        }
        foreach (string guid in AssetDatabase.FindAssets($"{name} t:GameObject"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), name, StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        return null;
    }

    private static void Build(List<string> report)
    {
        string staging = Path.Combine("Temp", "BeTheMonsterBundles");
        if (Directory.Exists(staging)) Directory.Delete(staging, true);
        Directory.CreateDirectory(staging);
        var builds = new[]
        {
            // The monitor shader rides along so GPhys can show the security camera feeds.
            new AssetBundleBuild { assetBundleName = AssetsBundle, assetNames = Arenas.SelectMany(a => new[] { $"{Maps}/{a.Scene}.asset", $"{Maps}/{a.Scene}_data.bytes" })
                .Append(Root + "/Shaders/SourceSurface.shader").Append(Root + "/Shaders/SecurityMonitor.shader").Append(MonsterAsset).Concat(SoundPaths()).ToArray() },
            new AssetBundleBuild { assetBundleName = ScenesBundle, assetNames = Arenas.Select(a => $"{Scenes}/{a.Scene}.unity").ToArray() },
        };
        var options = BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode | BuildAssetBundleOptions.DeterministicAssetBundle;
        var manifest = BuildPipeline.BuildAssetBundles(staging, builds, options, EditorUserBuildSettings.activeBuildTarget);
        if (!manifest) throw new InvalidOperationException("The Be The Monster bundles failed to build.");
        // Copy only these two so the shared StreamingAssets manifest and every other bundle stay untouched.
        const string output = "Assets/StreamingAssets";
        Directory.CreateDirectory(output);
        foreach (string name in new[] { AssetsBundle, ScenesBundle })
        {
            File.Copy(Path.Combine(staging, name), Path.Combine(output, name), true);
            File.Copy(Path.Combine(staging, name + ".manifest"), Path.Combine(output, name + ".manifest"), true);
            report.Add($"{name}: {new FileInfo(Path.Combine(output, name)).Length / 1048576f:F1} MB ({EditorUserBuildSettings.activeBuildTarget})");
        }
        AssetDatabase.Refresh();
    }
}
#endif
