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
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Maps.Source;
using GPhys.Types.Objects;
using GPhys.Types.Objects.FlyingNPCs;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class SourceMapVideoFixture
{
    private const string Key = "SourceMapVideoFixture.Pending";
    private const string OutputFolder = "SourceMapVideoOutput";

    private sealed class MapCase
    {
        public string File, Clip;
        public bool Gman, Tour;
        public string Path;
    }

    private static readonly MapCase[] Cases =
    {
        new MapCase { File = "d1_trainstation_01", Clip = "trainstation-01-gman", Gman = true },
        new MapCase { File = "d1_eli_01", Clip = "eli-01" },
        new MapCase { File = "d1_eli_02", Clip = "eli-02" },
        new MapCase { File = "d1_town_01", Clip = "ravenholm-01" },
        new MapCase { File = "d1_town_02", Clip = "ravenholm-02" },
        new MapCase { File = "d1_town_05", Clip = "ravenholm-05" },
        new MapCase { File = "d3_c17_03", Clip = "streetfight-03" },
        new MapCase { File = "d3_c17_04", Clip = "streetfight-04" },
        new MapCase { File = "d3_c17_05", Clip = "streetfight-05" },
        new MapCase { File = "d3_c17_06a", Clip = "streetfight-06a" }
    };

    private static readonly List<string> Report = new List<string>();

    public static void Begin()
    {
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            Run();
        };
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }

    private static async void Run()
    {
        string output = Path.GetFullPath(OutputFolder);
        Directory.CreateDirectory(output);
        string result = Path.Combine(output, "result.txt");
        try
        {
            var entries = SteamSourceMaps.Discover();
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(GoldSrcGeometry.GraphPath);
            var surface = AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.SurfaceAssetPath);
            var sky = AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.SkyAssetPath);
            Require(shader && shader.isSupported, "The fixture map shader is unavailable.");
            Require(surface && surface.isSupported && sky && sky.isSupported, "The bundled Source shaders are unavailable.");
            string showcase = Environment.GetEnvironmentVariable("GPHYS_SHOWCASE_BSP");
            var cases = string.IsNullOrEmpty(showcase) ? Cases : new[]
            {
                new MapCase { File = Path.GetFileNameWithoutExtension(showcase), Clip = "showcase-tour", Tour = true, Path = showcase }
            };
            foreach (var item in cases)
            {
                if (item.Path != null)
                {
                    var host = entries.First(candidate => candidate.Game.Equals("Half-Life 2", StringComparison.OrdinalIgnoreCase) &&
                        Path.GetFileName(candidate.Path) == "d1_trainstation_01.bsp");
                    await Record(new SteamSourceMaps.Entry(item.Path, host.Game, host.Scene, host.Root, host.Mounts), item, shader, surface, sky, output);
                    continue;
                }
                var entry = entries.FirstOrDefault(candidate => candidate.Game.Equals("Half-Life 2", StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFileName(candidate.Path) == item.File + ".bsp");
                Require(entry != null, "Missing Half-Life 2 map " + item.File + ".");
                await Record(entry, item, shader, surface, sky, output);
            }
            Debug.Log("SOURCE_MAP_VIDEO_PASS");
            File.WriteAllText(result, "PASS\n" + string.Join("\n", Report));
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            try { File.WriteAllText(result, "FAIL\n" + error + "\n" + string.Join("\n", Report)); } catch { }
            EditorApplication.Exit(1);
        }
    }

    private static async Awaitable Record(SteamSourceMaps.Entry entry, MapCase item, Shader shader, Shader surface, Shader sky, string output)
    {
        var bsp = entry.Read();
        using var geometry = new SourceGeometry(bsp, entry.Mounts, shader, surface, sky);
        Require(geometry.TextureCount > 5, item.File + " did not load its textures.");
        Require(geometry.Root.transform.Find("World geometry")?.GetComponent<MeshCollider>() != null,
            item.File + " did not build playable world collision.");
        var materials = new List<Material>();
        var placeholders = new List<(GameObject Object, string Kind)>();
        var io = geometry.Root.AddComponent<SourceEntityIO>();
        io.CreateNpc = entity => CreatePlaceholder(entity, geometry.Root.transform, placeholders, materials);
        io.Bind(bsp, geometry);
        io.StartMap();
        for (int i = 0; i < 3; i++) await Awaitable.NextFrameAsync();
        RenderSettings.skybox = geometry.Skybox;
        string folder = Path.Combine(output, item.Clip, "frames");
        float far = Mathf.Max(420f, geometry.SkyDistance + 300f);
        using var frames = new GoldSrcCampaignVideo.Frames(folder, far, skybox: true);
        int captured = 0;
        var spawn = bsp.Entities.FirstOrDefault(entity => entity.Kind is "info_player_start" or "info_player_deathmatch") ??
            bsp.Entities.FirstOrDefault(entity => entity.Kind == "info_player_start");
        Vector3 spawnEye = (spawn?.Position ?? Vector3.zero) + Vector3.up * (64 * SourceBsp.Units);
        if (item.Tour)
        {
            captured = await RecordTour(frames, bsp, io, placeholders, item, entry);
        }
        else foreach (int yaw in new[] { 0, 90, 180, 270 })
            Hold(frames, bsp, spawnEye, Quaternion.Euler(0f, yaw, 0f), 3, ref captured);
        var viewcontrols = bsp.Entities.Where(entity => entity.Kind == "point_viewcontrol").Take(5).ToArray();
        var gmanActor = item.Gman ? io.Find("gman") : null;
        GameObject gman = gmanActor?.Object;
        if (item.Tour) { }
        else if (item.Gman)
        {
            Require(gman && gman.GetComponentInChildren<MeshRenderer>() != null,
                "d1_trainstation_01 did not load the G-Man cycler_actor model.");
            var sceneEntity = bsp.Entities.FirstOrDefault(entity => entity.Kind == "logic_choreographed_scene" &&
                entity.Keys.Get("SceneFile").Contains("gman_intro", StringComparison.OrdinalIgnoreCase));
            var sceneActor = sceneEntity == null ? null : io.Find(sceneEntity.Keys.Get("targetname"));
            Require(sceneActor != null, "d1_trainstation_01 is missing its G-Man choreographed scene.");
            string sceneFile = sceneActor.Entity.Keys.Get("SceneFile");
            var scene = geometry.LoadScene(sceneFile);
            Require(scene != null && scene.Duration > .5f, "The G-Man choreographed scene did not decode.");
            io.Input(sceneActor, "Start", "", null);
            await Awaitable.WaitForSecondsAsync(.35f);
            Vector3 face = gman.transform.position + Vector3.up * 1.55f;
            foreach (var control in viewcontrols)
            {
                if (bsp.SolidAt(control.Origin)) continue;
                Vector3 from = control.Position;
                Quaternion rotation = control.Keys.Rotation;
                Vector3 to = face - from;
                if (to.sqrMagnitude > .01f && Vector3.Dot(rotation * Vector3.forward, to.normalized) < .25f)
                    rotation = Quaternion.LookRotation(to);
                Hold(frames, bsp, from, rotation, 5, ref captured);
            }
            HoldOrbit(frames, bsp, face, 4, 3, ref captured);
            Report.Add($"{item.Clip}: {Path.GetFileName(entry.Path)}, gman={(gman ? gman.name : "missing")}, " +
                $"scene={sceneFile} ({scene.Duration:F2}s, {scene.Events.Length} events), viewcontrols={viewcontrols.Length}");
        }
        else
        {
            var targets = placeholders.Take(14).Select(value => value.Object).ToList();
            foreach (var prop in bsp.Entities.Where(entity => entity.Kind is "prop_physics" or "prop_dynamic" or "prop_physics_multiplayer"))
            {
                if (targets.Count >= 18) break;
                if (geometry.Props.TryGetValue(prop, out var obj) && obj && obj.GetComponentInChildren<MeshRenderer>())
                    targets.Add(obj);
            }
            foreach (var target in targets)
            {
                float lift = 1f;
                if (target.TryGetComponent<Collider>(out var targetCollider) && targetCollider)
                    lift = Mathf.Max(.8f, targetCollider.bounds.extents.y);
                Vector3 center = target.transform.position + Vector3.up * lift;
                HoldOrbit(frames, bsp, center, 2, 2, ref captured);
            }
            Report.Add($"{item.Clip}: {Path.GetFileName(entry.Path)}, npcs={placeholders.Count}, " +
                $"focus={targets.Count}, entities={bsp.Entities.Length}, props={geometry.PropCount}");
        }
        Require(captured >= 12, item.Clip + " captured only " + captured + " frames.");
        Require(frames.Pixels.Distinct().Take(64).Count() >= 16, item.Clip + " rendered a flat image.");
        RequireNoFallback(frames.Pixels, item.Clip);
        File.Copy(Path.Combine(folder, "0000.jpg"), Path.Combine(output, item.Clip + ".jpg"), true);
        Debug.Log($"Source map video recorded {item.Clip}: {captured} frames from {entry.Path}.");
        foreach (var material in materials) Object.Destroy(material);
        await Awaitable.NextFrameAsync();
    }

    private static async Awaitable<int> RecordTour(GoldSrcCampaignVideo.Frames frames, SourceBsp bsp, SourceEntityIO io,
        List<(GameObject Object, string Kind)> placeholders, MapCase item, SteamSourceMaps.Entry entry)
    {
        var camera = bsp.Entities.First(entity => entity.Kind == "point_viewcontrol");
        var corners = bsp.Entities.Where(entity => entity.Kind == "path_corner").ToDictionary(entity => entity.Keys.Get("targetname"), StringComparer.OrdinalIgnoreCase);
        var path = new List<Vector3>();
        for (string name = camera.Keys.Get("moveto"); !string.IsNullOrEmpty(name) && corners.TryGetValue(name, out var corner) && path.Count < 500;
             name = corner.Keys.Get("target"))
            path.Add(corner.Position);
        Require(path.Count > 4, "The showcase tour has no path_corner chain.");
        float speed = float.Parse(camera.Keys.Get("speed") is { Length: > 0 } authored ? authored : "420",
            System.Globalization.CultureInfo.InvariantCulture) * SourceBsp.Units;
        Quaternion rotation = camera.Keys.Rotation;
        const float fps = 20f;
        int count = 0;
        for (int leg = 0; leg + 1 < path.Count; leg++)
        {
            float length = Vector3.Distance(path[leg], path[leg + 1]);
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / (speed / fps)));
            for (int step = 0; step < steps; step++)
            {
                frames.Capture(Vector3.Lerp(path[leg], path[leg + 1], step / (float)steps), rotation);
                count++;
                await Awaitable.NextFrameAsync();
            }
        }
        var kinds = new HashSet<string>(bsp.Entities.Select(entity => entity.Kind));
        Report.Add($"{item.Clip}: {Path.GetFileName(entry.Path)}, classes={kinds.Count}, entities={bsp.Entities.Length}, " +
            $"npcs={placeholders.Count}, tour corners={path.Count}, frames={count}, actors={io.Actors.Count}");
        return count;
    }

    private static void Hold(GoldSrcCampaignVideo.Frames frames, SourceBsp bsp, Vector3 position, Quaternion rotation, int count, ref int captured)
    {
        if (bsp.SolidAt(SourceBsp.Direction(position) / SourceBsp.Units)) return;
        if (!ValidRotation(rotation)) rotation = Quaternion.identity;
        for (int i = 0; i < count; i++)
        {
            frames.Capture(position, rotation);
            captured++;
        }
    }

    private static void HoldOrbit(GoldSrcCampaignVideo.Frames frames, SourceBsp bsp, Vector3 target, int angles, int count, ref int captured)
    {
        for (int i = 0; i < angles; i++)
        {
            float yaw = i * 360f / angles;
            Quaternion around = Quaternion.Euler(0f, yaw, 0f);
            Vector3 position = target + around * Vector3.forward * 3.6f + Vector3.up * .25f;
            if (bsp.SolidAt(SourceBsp.Direction(position) / SourceBsp.Units))
            {
                position = target + around * Vector3.forward * 2f + Vector3.up * .6f;
                if (bsp.SolidAt(SourceBsp.Direction(position) / SourceBsp.Units)) continue;
            }
            var rotation = Quaternion.LookRotation(target - position);
            Hold(frames, bsp, position, rotation, count, ref captured);
        }
    }

    private static bool ValidRotation(Quaternion rotation) =>
        !float.IsNaN(rotation.x) && rotation.x * rotation.x + rotation.y * rotation.y +
        rotation.z * rotation.z + rotation.w * rotation.w > .01f;

    private static GNPC CreatePlaceholder(SourceBsp.Entity entity, Transform parent,
        List<(GameObject Object, string Kind)> placeholders, List<Material> materials)
    {
        var root = new GameObject("Video " + entity.Kind);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(entity.Position, entity.Keys.Rotation);
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Placeholder body";
        body.transform.SetParent(root.transform, false);
        float height = entity.Kind is "npc_strider" ? 4.5f : entity.Kind is "npc_hunter" or "npc_antlionguard" ? 1.8f : 1f;
        body.transform.localPosition = new Vector3(0f, height, 0f);
        body.transform.localScale = new Vector3(.55f, height, .55f);
        var bodyRenderer = body.GetComponent<Renderer>();
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        material.color = ColorFor(entity.Kind);
        materials.Add(material);
        bodyRenderer.sharedMaterial = material;
        GNPC npc = entity.Kind switch
        {
            "npc_combine_s" => root.AddComponent<CombineSoldier>(),
            "npc_metropolice" => root.AddComponent<Metropolice>(),
            "npc_citizen" => root.AddComponent<Citizen>(),
            "npc_vortigaunt" => root.AddComponent<Vortigaunt>(),
            "npc_antlion" => root.AddComponent<Antlion>(),
            "npc_antlionguard" => root.AddComponent<AntlionGuard>(),
            "npc_antliongrub" => root.AddComponent<AntlionGrub>(),
            "npc_strider" => root.AddComponent<Strider>(),
            "npc_hunter" => root.AddComponent<Hunter>(),
            "npc_turret_floor" => root.AddComponent<FloorTurret>(),
            "npc_turret_ceiling" => root.AddComponent<CeilingTurret>(),
            "npc_turret_ground" => root.AddComponent<GroundTurret>(),
            "npc_camera" => root.AddComponent<CombineCamera>(),
            "npc_manhack" => root.AddComponent<ManHack>(),
            "npc_rollermine" => root.AddComponent<RollerMine>(),
            "npc_crow" => root.AddComponent<Crow>(),
            "npc_barney" => root.AddComponent<BarneyCalhoun>(),
            "npc_alyx" => root.AddComponent<AlyxVance>(),
            _ => root.AddComponent<GNPC>()
        };
        placeholders.Add((root, entity.Kind));
        return npc;
    }

    private static Color ColorFor(string kind) => kind switch
    {
        "npc_combine_s" => new Color(.85f, .15f, .15f),
        "npc_metropolice" => new Color(.15f, .25f, .9f),
        "npc_citizen" => new Color(.2f, .75f, .25f),
        "npc_vortigaunt" => new Color(.1f, .8f, .8f),
        "npc_antlion" or "npc_antlionguard" or "npc_antliongrub" => new Color(.55f, .65f, .1f),
        "npc_zombie" or "npc_poisonzombie" or "npc_fastzombie" => new Color(.45f, .25f, .1f),
        "npc_strider" or "npc_hunter" => new Color(.6f, .1f, .75f),
        "npc_turret_floor" or "npc_turret_ceiling" or "npc_turret_ground" or "npc_camera" or "npc_manhack" or "npc_rollermine" => new Color(.9f, .75f, .1f),
        "npc_eli" or "npc_gman" or "npc_alyx" or "npc_barney" or "npc_mossman" or "npc_kleiner" => new Color(.95f, .55f, .15f),
        _ => new Color(.8f, .8f, .8f)
    };

    private static void RequireNoFallback(byte[] pixels, string capture)
    {
        int magenta = 0;
        for (int i = 0; i + 2 < pixels.Length; i += 3)
            if (pixels[i] >= 245 && pixels[i + 1] <= 12 && pixels[i + 2] >= 245) magenta++;
        Require(magenta == 0, capture + " contained " + magenta + " Unity error-shader pixels.");
    }
}
