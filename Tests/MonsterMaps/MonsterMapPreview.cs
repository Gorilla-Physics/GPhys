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
using System.Text;
using GPhys.Types.GameModes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public sealed class GorillaSurfaceOverride : MonoBehaviour { public int overrideIndex; }

// Headless review renders for the Be The Monster maps, one set of views per build stage.
public static class MonsterMapPreview
{
    private struct View
    {
        public string Name;
        public Vector3 Eye, Aim;
        public float Fov;
        public bool Ground;
        public View(string name, Vector3 eye, Vector3 aim, float fov = 74f, bool ground = false) { Name = name; Eye = eye; Aim = aim; Fov = fov; Ground = ground; }
    }

    private static readonly Dictionary<string, View[]> Views = new()
    {
        ["facility"] = new[]
        {
            new View("entrance", new Vector3(0f, 1.55f, 7.6f), new Vector3(0f, 2.05f, -20f)),
            new View("main-aisle", new Vector3(.7f, 1.5f, -5.5f), new Vector3(0f, 1.9f, -27f)),
            new View("cross-aisle", new Vector3(-8.9f, 1.5f, -12f), new Vector3(4f, 1.5f, -12f)),
            new View("loading-dock", new Vector3(-2.5f, 1.6f, -31.5f), new Vector3(1.2f, 1.6f, -46f)),
            new View("lobby", new Vector3(-10f, 1.6f, 12f), new Vector3(8f, 1.8f, 20f)),
            new View("freight", new Vector3(-2f, 1.7f, -48f), new Vector3(6f, 2.5f, -80f)),
            new View("tunnel", new Vector3(-20f, 1.6f, -89f), new Vector3(20f, 1.6f, -89.2f)),
            new View("office-spine", new Vector3(-38f, 1.6f, 20f), new Vector3(-38f, 1.4f, -10f)),
            new View("cubicles", new Vector3(-34f, 1.6f, 2.5f), new Vector3(-18f, 1f, -20f)),
            new View("security", new Vector3(-25f, 1.55f, -33f), new Vector3(-25f, 1.6f, -26.5f), 70f),
            new View("conference", new Vector3(-17f, 1.6f, -60f), new Vector3(-30f, 1f, -48f)),
            new View("server", new Vector3(-42f, 1.6f, -41f), new Vector3(-58f, 1.2f, -41f)),
            new View("containment-spine", new Vector3(38f, 1.6f, 20f), new Vector3(38.5f, 1.4f, -20f)),
            new View("broken-cells", new Vector3(37f, 1.6f, -1f), new Vector3(40f, 1.2f, -20f)),
            new View("cell-interior", new Vector3(41.5f, 1.6f, -4f), new Vector3(58f, 1f, -10f)),
            new View("breach", new Vector3(41.5f, 1.8f, -52f), new Vector3(55f, 1f, -72f)),
            new View("blast-door", new Vector3(38.5f, 1.6f, -78f), new Vector3(38f, 1.5f, -66f)),
            new View("cryo", new Vector3(15.5f, 1.7f, -37.5f), new Vector3(32f, 1.2f, -58f)),
            new View("lab", new Vector3(15.5f, 1.6f, 9f), new Vector3(32f, 1f, -8f)),
            new View("generator", new Vector3(25.5f, 1.7f, -85f), new Vector3(25f, 2f, -65f)),
        },
        // Heights are above the cave floor under each point.
        ["meatcaves"] = new[]
        {
            new View("entry-grotto", new Vector3(-27f, 1.6f, 20.5f), new Vector3(-14f, 2f, 12f), 78f, true),
            new View("grotto-camp", new Vector3(-22.5f, 1.5f, 16.8f), new Vector3(-28.5f, .7f, 21f), 74f, true),
            new View("great-gut", new Vector3(-7.5f, 1.6f, 7f), new Vector3(5f, 3f, -3f), 80f, true),
            new View("gut-columns", new Vector3(8.5f, 1.6f, -5f), new Vector3(-3f, 2.6f, 3f), 80f, true),
            new View("heart-pit", new Vector3(16f, 1.6f, -11f), new Vector3(25f, 1f, -17f), 78f, true),
            new View("rib-hall", new Vector3(15f, 1.6f, 12f), new Vector3(27f, 2f, 16f), 78f, true),
            new View("drip-room", new Vector3(-17.5f, 1.6f, -13f), new Vector3(-24f, 1.6f, -17.5f), 78f, true),
            new View("loop-tunnel", new Vector3(-28.4f, 1.6f, 7f), new Vector3(-28.6f, 1.6f, -4f), 76f, true),
            new View("south-tunnel", new Vector3(-6f, 1.6f, -24f), new Vector3(10f, 1.6f, -24f), 76f, true),
        },
        ["backrooms"] = new[]
        {
            new View("survivor-lobby", new Vector3(-24.5f, 1.6f, -24.5f), new Vector3(-12f, 1.4f, -15f), 78f),
            new View("long-corridor", new Vector3(4f, 1.6f, 24.5f), new Vector3(4f, 1.45f, -10f), 74f),
            new View("pillar-hall", new Vector3(-5f, 1.6f, -5f), new Vector3(6f, 1.3f, 8f), 78f),
            new View("long-office", new Vector3(21f, 1.6f, -21f), new Vector3(11f, 1.4f, -15f), 78f),
            new View("side-hall", new Vector3(-15f, 1.6f, 21f), new Vector3(-22f, 1.4f, 11f), 78f),
            new View("monster-room", new Vector3(24.5f, 1.6f, 24.5f), new Vector3(12f, 1.4f, 15f), 78f),
            new View("ceiling-detail", new Vector3(-.4f, 1.5f, 4.2f), new Vector3(-1.4f, 2.8f, .2f), 70f),
        },
    };

    public static void Run()
    {
        var log = new StringBuilder();
        try
        {
            var args = Environment.GetCommandLineArgs();
            string Arg(string name) => args[Array.IndexOf(args, name) + 1];
            string map = Arg("-mapName"), output = Arg("-mapOutput"), stages = Arg("-mapStages");
            Directory.CreateDirectory(output);
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/BundledAssets/GPhys/Renderer/URP-HighFidelity.asset");
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            var source = AssetDatabase.LoadAssetAtPath<Shader>("Assets/SourceSurface.shader");
            var bundle = AssetBundle.LoadFromFile(Arg("-mapBundle"));
            if (!pipeline || !source) throw new InvalidOperationException("Missing the renderer or SourceSurface.");
            if (!bundle) log.AppendLine("WARN prop bundle unavailable");
            foreach (MapStage stage in Enum.GetValues(typeof(MapStage)))
            {
                if (stages != "all" && !stages.Split(',').Contains(stage.ToString().ToLowerInvariant())) continue;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(.35f, .37f, .4f);
                RenderSettings.fog = false;
                var root = new GameObject("Monster map");
                MonsterMap built = map switch
                {
                    "facility" => root.AddComponent<MonsterMapFacility>(),
                    "meatcaves" => root.AddComponent<MonsterMapMeatCaves>(),
                    "backrooms" => root.AddComponent<MonsterMapBackrooms>(),
                    _ => throw new ArgumentException("Unknown map " + map)
                };
                var started = DateTime.UtcNow;
                built.StaticProps = true;
                var build = built.Build(stage, source, name => bundle ? bundle.LoadAsset<GameObject>(name) : null);
                while (build.MoveNext()) { }
                log.AppendLine($"{stage}: {(DateTime.UtcNow - started).TotalSeconds:F1}s {built.Report} props={built.PropParts}");
                if (stage == MapStage.Finished) VerifyNavigation(built, log);

                var camera = new GameObject("Preview camera").AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.05f, .05f, .06f);
                camera.nearClipPlane = .05f;
                camera.farClipPlane = 150f;
                camera.allowHDR = false;
                int index = 0;
                foreach (var view in Views[map])
                    Capture(camera, $"{(int)stage + 1:00}-{stage.ToString().ToLowerInvariant()}-{++index}-{view.Name}.png", view, output);
                Plan(camera, built, $"{(int)stage + 1:00}-{stage.ToString().ToLowerInvariant()}-0-plan.png", output);
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(root);
            }
            log.AppendLine("PASS");
            File.WriteAllText(Path.Combine(output, "result.txt"), log.ToString());
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            log.AppendLine("FAIL " + ex);
            try { File.WriteAllText(Path.Combine(Environment.GetCommandLineArgs()[Array.IndexOf(Environment.GetCommandLineArgs(), "-mapOutput") + 1], "result.txt"), log.ToString()); } catch { }
            EditorApplication.Exit(1);
        }
    }

    // Loads the built Be The Monster bundles and checks every arena's scene, navmesh and runtime data.
    public static void VerifyBundles()
    {
        var log = new StringBuilder();
        var args = Environment.GetCommandLineArgs();
        string folder = args[Array.IndexOf(args, "-bundleFolder") + 1], output = args[Array.IndexOf(args, "-mapOutput") + 1];
        int code = 0;
        try
        {
            var assets = AssetBundle.LoadFromFile(Path.Combine(folder, "bethemonster"));
            var scenes = AssetBundle.LoadFromFile(Path.Combine(folder, "bethemonsterscenes"));
            if (!assets || !scenes) throw new InvalidOperationException("A bundle did not load.");
            log.AppendLine("scenes: " + string.Join(", ", scenes.GetAllScenePaths()));
            for (int i = 0; i < 3; i++)
            {
                string name = "gp_monster_" + i;
                var bytes = assets.LoadAsset<TextAsset>(name + "_data");
                var nav = assets.LoadAsset<NavMeshData>(name);
                if (!bytes || !nav) throw new InvalidOperationException($"{name}: data or navmesh missing.");
                var data = MonsterMapData.Read(bytes.bytes);
                if (data.Grid == null || data.Grid.Cube.Length == 0) throw new InvalidOperationException($"{name}: no ambient grid.");
                if (!Application.CanStreamedLevelBeLoaded(name)) throw new InvalidOperationException($"{name}: scene not loadable by name.");
                var subassets = assets.LoadAssetWithSubAssets(Path.ChangeExtension($"Assets/BundledAssets/BeTheMonster/Maps/{name}", ".asset"));
                int cubes = 0, maps = 0;
                foreach (var asset in subassets) { if (asset is Cubemap) cubes++; else if (asset is Texture2D) maps++; }
                log.AppendLine($"{name}: {data.Title}, monster {data.MonsterSpawn}, survivor0 {data.Survivor(0)}, {data.Lights.Count} lights, " +
                    $"{data.Glows.Count} glows, {data.Props.Count} props, grid {data.Grid.Width}x{data.Grid.Height}x{data.Grid.Depth}, {subassets.Length} subassets " +
                    $"({cubes} cubemaps, {maps} textures), fog {data.FogMax}");
            }
            log.AppendLine("PASS");
        }
        catch (Exception ex) { log.AppendLine("FAIL " + ex); code = 1; }
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "verify.txt"), log.ToString());
        EditorApplication.Exit(code);
    }

    private static bool Contains(this string[] values, string value) => Array.IndexOf(values, value) >= 0;

    private static void Capture(Camera camera, string file, View view, string output)
    {
        camera.orthographic = false;
        camera.fieldOfView = view.Fov;
        if (view.Ground)
        {
            Physics.SyncTransforms();
            view.Eye.y += Floor(view.Eye);
            view.Aim.y += Floor(view.Aim);
        }
        camera.transform.SetPositionAndRotation(view.Eye, Quaternion.LookRotation(view.Aim - view.Eye));
        Render(camera, Path.Combine(output, file), 1600, 900);
    }

    private static float Floor(Vector3 at)
    {
        float lowest = float.MaxValue;
        foreach (var hit in Physics.RaycastAll(new Vector3(at.x, 40f, at.z), Vector3.down, 80f)) lowest = Mathf.Min(lowest, hit.point.y);
        return lowest == float.MaxValue ? 0f : lowest;
    }

    private static void Plan(Camera camera, MonsterMap map, string file, string output)
    {
        var hidden = new List<Renderer>();
        foreach (var renderer in map.GetComponentsInChildren<Renderer>())
            if (renderer.enabled && (renderer.bounds.min.y > map.Ceiling - 1.8f ||
                (renderer.sharedMaterial && Array.Exists(map.PlanHide, n => renderer.sharedMaterial.name.StartsWith(n)))))
            { renderer.enabled = false; hidden.Add(renderer); }
        // Walls are culled at the ceiling and edge-on from above, so draw their footprints from the colliders.
        var overlay = new List<GameObject>();
        var footprint = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = new Color(.12f, .1f, .07f) };
        foreach (var box in map.GetComponentsInChildren<BoxCollider>())
        {
            var b = box.bounds;
            if (b.size.y < 1.5f || b.min.y < -.05f && b.max.y < .5f || b.min.y > 1f || b.size.x > map.Area.size.x * .8f || b.size.z > map.Area.size.z * .8f) continue;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetPositionAndRotation(new Vector3(box.transform.position.x, map.Ceiling - 1.9f, box.transform.position.z),
                Quaternion.Euler(90f, box.transform.eulerAngles.y, 0f));
            quad.transform.localScale = new Vector3(box.size.x, box.size.z, 1f);
            quad.GetComponent<MeshRenderer>().sharedMaterial = footprint;
            overlay.Add(quad);
        }
        var area = map.Area;
        camera.orthographic = true;
        bool wide = area.size.z >= area.size.x;
        float across = wide ? area.size.x : area.size.z, along = wide ? area.size.z : area.size.x;
        camera.orthographicSize = across * .5f + .6f;
        camera.transform.SetPositionAndRotation(new Vector3(area.center.x, 60f, area.center.z),
            Quaternion.LookRotation(Vector3.down, wide ? Vector3.right : Vector3.forward));
        Render(camera, Path.Combine(output, file), 1600, Mathf.Clamp(Mathf.RoundToInt(1600 * (across + 1.2f) / (along + 1.2f)), 300, 1600));
        foreach (var renderer in hidden) renderer.enabled = true;
        foreach (var quad in overlay) Object.DestroyImmediate(quad);
        Object.DestroyImmediate(footprint);
    }

    private static void Render(Camera camera, string path, int width, int height)
    {
        var target = new RenderTexture(width, height, 24) { antiAliasing = 4 };
        var resolved = new RenderTexture(width, height, 0);
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        camera.targetTexture = target;
        camera.Render();
        Graphics.Blit(target, resolved);
        RenderTexture.active = resolved;
        image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        RenderTexture.active = null;
        camera.targetTexture = null;
        File.WriteAllBytes(path, image.EncodeToPNG());
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(resolved);
    }

    private static void VerifyNavigation(MonsterMap map, StringBuilder log)
    {
        var instance = NavMesh.AddNavMeshData(map.BakeNavigation());
        var path = new NavMeshPath();
        int reached = 0;
        for (int i = 0; i < 6; i++)
        {
            var start = map.SurvivorSpawn(i);
            if (!NavMesh.SamplePosition(map.MonsterSpawn, out var from, 2f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(start - Vector3.up * 1.5f, out var to, 2f, NavMesh.AllAreas))
                throw new InvalidOperationException($"No navmesh near the spawns ({start}).");
            if (NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) reached++;
        }
        instance.Remove();
        if (reached < 6) throw new InvalidOperationException("The monster cannot reach every survivor spawn.");
        log.AppendLine("PASS navmesh: monster reaches every survivor spawn");
    }
}
#endif
