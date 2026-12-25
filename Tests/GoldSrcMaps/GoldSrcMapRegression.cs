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
using System.Reflection;
using System.Threading.Tasks;
using GPhys.Types;
using GPhys.Types.Maps;
using GPhys.Types.Maps.GoldSrc;
using GorillaLocomotion;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class GoldSrcMapRegression
{
    private const string BundleName = "gphys-goldsrc-bsp";
    private const string SessionKey = "GPhys.GoldSrcRegression";
    private static AssetBundle mapBundle;

    public static void BuildShader()
    {
        GoldSrcStereoRegression.ConfigureLoader();
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(GoldSrcGeometry.GraphPath);
        Require(shader && !ShaderUtil.ShaderHasError(shader), "GoldSrc Shader Graph failed to import.");
        var skyShader = AssetDatabase.LoadAssetAtPath<Shader>(GoldSrcGeometry.SkyBrushPath);
        Require(skyShader && !ShaderUtil.ShaderHasError(skyShader), "GoldSrc sky brush shader failed to import.");
        string output = Path.GetFullPath("GoldSrcOutput");
        Directory.CreateDirectory(output);
        string variants = AssetDatabase.GenerateUniqueAssetPath("Assets/GoldSrcShaderVariants");
        AssetDatabase.CreateFolder("Assets", Path.GetFileName(variants));
        try
        {
            string cutout = variants + "/Cutout.mat", transparent = variants + "/Transparent.mat";
            foreach (var (path, opacity) in new[] { (cutout, (byte)255), (transparent, (byte)96) })
            {
                var material = new Material(shader);
                GoldSrcGeometry.ConfigureBrushMaterial(material, opacity, false);
                AssetDatabase.CreateAsset(material, path);
            }
            var manifest = BuildPipeline.BuildAssetBundles(output, new[] {
                new AssetBundleBuild { assetBundleName = BundleName, assetNames = new[] { GoldSrcGeometry.GraphPath, GoldSrcGeometry.SkyBrushPath, cutout, transparent } }
            }, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.ForceRebuildAssetBundle,
                BuildTarget.StandaloneWindows64);
            Require(manifest && File.Exists(Path.Combine(output, BundleName)), "Could not build the Windows shader bundle.");
        }
        finally
        {
            AssetDatabase.DeleteAsset(variants);
        }
    }

    public static void Run()
    {
        if (LayerMask.NameToLayer(GoldSrcEntityIO.PlayerTriggerLayer) < 0)
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            var slot = Enumerable.Range(8, 21).Select(layers.GetArrayElementAtIndex).First(layer => layer.stringValue.Length == 0);
            slot.stringValue = GoldSrcEntityIO.PlayerTriggerLayer;
            tags.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
        SessionState.SetBool(SessionKey, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void SetUp()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, false);
            RunInPlayMode();
        };
    }

    private static async void RunInPlayMode()
    {
        string output = Path.GetFullPath("GoldSrcOutput");
        Directory.CreateDirectory(output);
        try
        {
            var args = Environment.GetCommandLineArgs();
            bool record = Array.IndexOf(args, "-goldSrcVideoFolder") >= 0;
            bool audit = Array.IndexOf(args, "-goldSrcCampaignAudit") >= 0;
            bool mechanics = Array.IndexOf(args, "-goldSrcMapMechanics") >= 0;
            bool assassins = Array.IndexOf(args, "-goldSrcAssassins") >= 0;
            if (Array.IndexOf(args, "-goldSrcStereo") >= 0)
            {
                await Awaitable.NextFrameAsync();
                GoldSrcStereoRegression.Check(Argument("-goldSrcShaderBundle"), output);
                if (!record && !audit && !mechanics && !assassins)
                {
                    File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
                    EditorApplication.Exit(0);
                    return;
                }
            }
            new GameObject("Fixture audio listener").AddComponent<AudioListener>();
            var install = SteamGoldSrcMaps.Discover();
            Require(install != null && install.Maps.Length > 0, "Steam Half-Life could not be located.");
            Require(SteamGoldSrcMaps.Discover(Array.Empty<string>()) == null, "No-install detection failed.");
            Debug.Log($"GoldSrc Steam install: {install.InstallDirectory}, {install.Maps.Length} BSPs");
            MapManager.RegisterSteamMaps(install);
            int version = MapManager.CatalogVersion;
            MapManager.RegisterSteamMaps(install);
            Require(MapManager.Maps.Count == install.Maps.Length && MapManager.CatalogVersion == version,
                "Installed BSPs did not register exactly once.");
            var crossfire = MapManager.FindFixtureMap("crossfire.bsp");
            Require(crossfire != null && MapManager.IsAvailable(crossfire) && MapManager.TryOpenMap(crossfire) &&
                MapManager.Instance.CurrentMap is GoldSrcRoom, "A Steam map could not be opened from the catalog.");
            string[] route = null;
            if (!record && !assassins)
            {
                if (!mechanics || audit) route = await CheckInstalledMaps(install);
                CheckBadHeader(output, install.GameDirectories);
                await CheckEntities(install.GameDirectories);
            }

            mapBundle = AssetBundle.LoadFromFile(Argument("-goldSrcShaderBundle"));
            Require(mapBundle, "Could not open packaged shader bundle.");
            var packaged = mapBundle.LoadAsset<Shader>(GoldSrcGeometry.GraphPath);
            Require(packaged && packaged.isSupported, "Packaged Shader Graph was unavailable.");
            GoldSrcGeometry.SkyBrushShader = mapBundle.LoadAsset<Shader>(GoldSrcGeometry.SkyBrushPath);
            Require(GoldSrcGeometry.SkyBrushShader && GoldSrcGeometry.SkyBrushShader.isSupported, "Packaged sky brush shader was unavailable.");
            typeof(GoldSrcGeometry).GetField("mapShader", BindingFlags.Static | BindingFlags.NonPublic)
                .SetValue(null, packaged);
            if (!assassins) CheckGlassBlending(packaged, output);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-goldSrcNpcBundle") >= 0)
            {
                var npcBundle = AssetBundle.LoadFromFile(Argument("-goldSrcNpcBundle"));
                Require(npcBundle, "Could not open the installed GPhys NPC bundle.");
                GPhys.Plugin.Instance.NPCBundle = npcBundle;
                GPhys.Plugin.Instance.ScientistVisual = npcBundle.LoadAsset<GameObject>("Scientist_P");
                GPhys.Plugin.Instance.BarneyVisual = npcBundle.LoadAsset<GameObject>("Barney_P");
                GPhys.Plugin.Instance.BigMamaVisual = npcBundle.LoadAsset<GameObject>("BigMama_P");
                GPhys.Plugin.Instance.BullsquidVisual = npcBundle.LoadAsset<GameObject>("Bullsquid_P");
                GPhys.Plugin.Instance.HassasinVisual = npcBundle.LoadAsset<GameObject>("Hassasin_P");
                Require(GPhys.Plugin.Instance.ScientistVisual && GPhys.Plugin.Instance.BarneyVisual &&
                    GPhys.Plugin.Instance.BigMamaVisual && GPhys.Plugin.Instance.BullsquidVisual && GPhys.Plugin.Instance.HassasinVisual,
                    "An NPC prefab was missing from the installed GPhys bundle.");
            }
            if (assassins)
            {
                await CheckAssassins(install);
                File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
                EditorApplication.Exit(0);
                return;
            }
            if (record)
            {
                await GoldSrcCampaignVideo.Record(install, Argument("-goldSrcVideoFolder"));
                File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
                EditorApplication.Exit(0);
                return;
            }
            if (Environment.GetCommandLineArgs().Contains("-goldSrcOnlyMap"))
            {
                await CheckRoom(install, Argument("-goldSrcOnlyMap"), output, null);
                File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
                EditorApplication.Exit(0);
                return;
            }
            await CheckBeamEffects(packaged, install.GameDirectories, output);
            await CheckBrushAndPathEffects(packaged, install, output);
            await CheckMapMovement(install);
            await CheckStationAndBullsquid(install);
            await CheckAssassins(install);
            if (audit || mechanics)
            {
                if (audit) await CheckCampaignRooms(route);
                File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
                EditorApplication.Exit(0);
                return;
            }

            var loadingBundle = AssetBundle.LoadFromFile(Argument("-goldSrcLoadingBundle"));
            Require(loadingBundle, "Could not open the installed GPhys loading room bundle.");
            var loadingPath = loadingBundle.GetAllScenePaths().Single();
            await Awaitable.FromAsyncOperation(SceneManager.LoadSceneAsync(loadingPath, LoadSceneMode.Additive));
            var loadingScene = SceneManager.GetSceneByPath(loadingPath);
            var loadingRoom = loadingScene.GetRootGameObjects().Single(obj => obj.name == "LoadingRoom");

            await CheckRoom(install, "c1a0", output, loadingRoom);
            await Awaitable.FromAsyncOperation(SceneManager.UnloadSceneAsync(loadingScene));
            await CheckRoom(install, "c1a0a", output, null);
            await CheckRoom(install, "c1a2", output, null);
            await CheckRoom(install, "c1a0b", output, null);
            await CheckRoom(install, "c1a4e", output, null);
            await CheckRoom(install, "c2a2a", output, null);
            await CheckRoom(install, "crossfire", output, null);
            await CheckRoom(install, "stalkyard", output, null);
            await CheckRoom(install, "c2a5a", output, null);
            await CheckRoom(install, "c2a5c", output, null);
            await CheckRoom(install, "c4a1", output, null);
            await CheckRoom(install, "c4a2", output, null);
            await CheckRoom(install, "c4a2a", output, null);
            await CheckRoom(install, "c4a2b", output, null);
            foreach (var expansion in new[] { "ba_canal1", "of1a1" })
                if (install.Maps.Any(path => Path.GetFileNameWithoutExtension(path) == expansion))
                    await CheckRoom(install, expansion, output, null);
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            File.WriteAllText(Path.Combine(output, "result.txt"), error.ToString());
            EditorApplication.Exit(1);
        }
    }

    private static Task<string[]> CheckInstalledMaps(SteamGoldSrcMaps install) => Task.Run(() =>
    {
        var failures = new List<string>();
        int spawns = 0, unresolved = 0;
        int lightmappedFaces = 0;
        var campaignExits = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
        int authoredStarts = 0, authoredDoors = 0;
        foreach (string mapPath in install.Maps)
        {
            try
            {
                var bsp = GoldSrcBsp.Load(mapPath, install.AssetDirectories(mapPath));
                Require(bsp.Surfaces.Length > 0 && bsp.Models[0].FaceCount > 0, "World has no geometry.");
                foreach (var start in bsp.Entities.Where(entity => entity.ClassName is "info_player_start" or "info_player_deathmatch" or "info_player_coop"))
                {
                    Require(start.TryGetOrigin(out _), $"{start.ClassName} has no valid origin.");
                    authoredStarts++;
                }
                foreach (var door in bsp.Entities.Where(entity => entity.ClassName is "func_door" or "func_door_rotating" or "momentary_door"))
                {
                    string model = door.Get("model");
                    Require(model.StartsWith("*") && int.TryParse(model.Substring(1), out int id) && id > 0 && id < bsp.Models.Length,
                        $"{door.ClassName} has no valid BSP model.");
                    authoredDoors++;
                }
                if (install.Collection(mapPath) == "Half-Life")
                {
                    campaignExits[mapPath] = bsp.Entities.Where(entity => entity.ClassName == "trigger_changelevel" && entity.Get("map").Length > 0)
                        .Select(entity => install.Transition(mapPath, entity.Get("map")) ??
                            throw new InvalidDataException($"Missing destination BSP '{entity.Get("map")}'."))
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                }
                var missingFuncClasses = bsp.Entities.Select(entity => entity.ClassName)
                    .Where(name => name.StartsWith("func_", StringComparison.Ordinal) && !GoldSrcActor.FuncClasses.Contains(name))
                    .Distinct().ToArray();
                if (install.Collection(mapPath) == "Half-Life")
                    Require(missingFuncClasses.Length == 0, $"Unsupported brush classes: {string.Join(", ", missingFuncClasses)}.");
                else if (missingFuncClasses.Length > 0)
                    Debug.LogWarning($"{Path.GetFileName(mapPath)} expansion brush entities: {string.Join(", ", missingFuncClasses)}.");
                if (bsp.PlayerSpawn != null) spawns++;
                var atlas = new GoldSrcLightmaps(bsp);
                foreach (var surface in bsp.Surfaces)
                    if (atlas.Add(surface).Page >= 0)
                        lightmappedFaces++;
                var missing = bsp.MissingTextures.Where(name => name is not
                    ("clip" or "origin" or "aaatrigger" or "null" or "hint" or "skip" or "sky")).ToArray();
                if (missing.Length > 0)
                {
                    unresolved++;
                    Debug.LogWarning($"{Path.GetFileName(mapPath)} unresolved texture references: {string.Join(", ", missing)}");
                }
            }
            catch (Exception error)
            {
                failures.Add($"{Path.GetFileName(mapPath)}: {error.Message}");
            }
        }
        Require(failures.Count == 0, $"{failures.Count} stock BSPs failed parsing: {string.Join(" / ", failures)}");
        Require(lightmappedFaces > 0 && unresolved == 0, "Installed BSPs have missing surface textures or lightmaps.");
        var first = campaignExits.Keys.Single(file => Path.GetFileNameWithoutExtension(file) == "c0a0");
        var frontier = new Queue<(string Map, int Distance)>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { first };
        var predecessor = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        frontier.Enqueue((first, 1));
        string finish = null;
        while (frontier.TryDequeue(out var current))
        {
            if (Path.GetFileNameWithoutExtension(current.Map) == "c5a1") { finish = current.Map; break; }
            if (campaignExits.TryGetValue(current.Map, out var exits))
                foreach (var next in exits)
                    if (visited.Add(next))
                    {
                        predecessor.Add(next, current.Map);
                        frontier.Enqueue((next, current.Distance + 1));
                    }
        }
        var route = new List<string>();
        for (var hop = finish; hop != null; hop = predecessor.TryGetValue(hop, out var previous) ? previous : null)
            route.Add(hop);
        route.Reverse();
        Require(route.Count > 50, "The authored campaign exit graph does not connect c0a0 to c5a1.");
        Debug.Log($"Parsed {install.Maps.Length} installed BSPs, {spawns} player spawns, {lightmappedFaces} baked faces, and no unresolved surface textures.");
        Debug.Log($"Validated {authoredStarts} spawn records, {authoredDoors} door models, and a {route.Count}-map exit chain from c0a0 to c5a1.");
        return route.ToArray();
    });

    private static async Task CheckCampaignRooms(string[] route)
    {
        var failures = new List<string>();
        for (int i = 0; i < route.Length; i++)
        {
            var room = (GoldSrcRoom)MapManager.FindFixtureMap(route[i]).CreateMap();
            var scene = default(Scene);
            try
            {
                scene = await room.LoadFixture(null);
                var root = scene.GetRootGameObjects().Single(obj => obj.name == "mapparent");
                var io = root.GetComponent<GoldSrcEntityIO>();
                foreach (var actor in io.Actors.Where(actor => actor.Entity.ClassName is "func_monsterclip" or "trigger_transition"))
                    Require(actor.PlayerVolume && actor.PlayerVolume.isTrigger &&
                        actor.gameObject.layer == LayerMask.NameToLayer(GoldSrcEntityIO.PlayerTriggerLayer),
                        $"{actor.Entity.ClassName} did not use the player trigger layer.");
                if (i + 1 < route.Length)
                {
                    string next = Path.GetFileNameWithoutExtension(route[i + 1]);
                    Require(io.Actors.Any(actor => actor.Entity.ClassName == "trigger_changelevel" &&
                        actor.Entity.Get("map").Equals(next, StringComparison.OrdinalIgnoreCase) && actor.PlayerVolume),
                        $"The authored exit to {next} was missing its trigger volume.");
                }
                Require(root.GetComponentsInChildren<MeshCollider>().Length > 0 && NavMesh.CalculateTriangulation().indices.Length > 0,
                    "The campaign map did not build world collision and navigation.");
                Debug.Log($"Campaign room {i + 1}/{route.Length} {room.RoomDisplayName} loaded with its authored spawn and exit entities.");
            }
            catch (Exception error) { failures.Add($"{room.RoomDisplayName}: {error.Message}"); }
            finally { if (scene.IsValid() && scene.isLoaded) await room.UnloadFixture(scene); }
            if (i % 8 == 7) await Awaitable.FromAsyncOperation(Resources.UnloadUnusedAssets());
        }
        Require(failures.Count == 0, string.Join(" / ", failures));
    }

    private static async Task CheckMapMovement(SteamGoldSrcMaps install)
    {
        var root = new GameObject("Ladder regression");
        try
        {
            var ladder = NewChild("Rotated ladder").AddComponent<BoxCollider>();
            ladder.size = new Vector3(2f, 3f, .15f);
            ladder.isTrigger = true;
            ladder.transform.rotation = Quaternion.AngleAxis(35f, Vector3.up);
            var player = NewChild("Test player").AddComponent<CapsuleCollider>();
            player.radius = .2f;
            var body = player.gameObject.AddComponent<Rigidbody>();
            var climb = new MapLadder();
            var normal = ladder.transform.forward;
            var ladders = new[] { ladder };
            player.transform.position = normal * -.4f;
            Physics.SyncTransforms();
            Require(!climb.Step(ladders, player, body, normal, ladder.transform.right, Vector2.up, false, false, out _, out _) &&
                body.useGravity, "Standing near the ladder incorrectly latched.");
            player.transform.position = normal * -.18f;
            Physics.SyncTransforms();
            Require(climb.Step(ladders, player, body, normal, ladder.transform.right, Vector2.up, false, false, out var up, out _) &&
                up.y > 3f && !body.useGravity, "Desktop ladder did not climb the rotated brush.");
            Require(climb.Step(ladders, player, body, normal, ladder.transform.right, Vector2.up, true, false, out var step, out bool jump) &&
                jump && body.useGravity && step.magnitude < 1f && Mathf.Abs(step.y) < .01f, "Jumping from a ladder launched the player.");
            Require(!climb.Step(ladders, player, body, normal, ladder.transform.right, Vector2.up, true, true, out _, out jump) && jump,
                "Held jump was reapplied on the ground after detaching.");
            Require(!climb.Step(ladders, player, body, normal, ladder.transform.right, Vector2.up, false, false, out _, out _),
                "The player reattached before clearing the ladder.");
            player.transform.position = normal * -.4f;
            Physics.SyncTransforms();
            climb.Step(ladders, player, body, normal, ladder.transform.right, Vector2.up, false, false, out _, out _);
            player.transform.position = normal * -.18f;
            Physics.SyncTransforms();
            Require(climb.Step(ladders, player, body, normal, ladder.transform.right, Vector2.up, false, false, out _, out _),
                "The player could not climb again after returning.");
            player.transform.position = normal * -.18f + Vector3.up * 4f;
            Physics.SyncTransforms();
            Require(!climb.Step(ladders, player, body, normal, ladder.transform.right, Vector2.up, false, false, out _, out _) &&
                body.useGravity && Mathf.Abs(body.linearVelocity.y) < .01f, "Leaving the ladder kept climb velocity or disabled gravity.");
            Require(Mathf.Approximately(PlayerHull.StandingHeight, 1.368f) &&
                Mathf.Approximately(PlayerHull.Height(true), .684f) &&
                Mathf.Approximately(PlayerHull.Eye(false), 1.216f) &&
                Mathf.Approximately(PlayerHull.Eye(true), .57f), "The Half-Life hull and eye heights are incorrect.");
            var head = NewChild("Desktop head").transform;
            var hull = NewChild("Desktop hull").AddComponent<CapsuleCollider>();
            var origin = new Vector3(3f, 8f, 5f);
            PlayerHull.Apply(hull, head, origin, false);
            Physics.SyncTransforms();
            float feet = hull.bounds.min.y;
            Require(Mathf.Abs(head.position.y - feet - 1.216f) < .001f && Mathf.Abs(hull.bounds.size.y - 1.368f) < .001f,
                "Standing collider and eye position did not match the GoldSrc profile.");
            PlayerHull.Apply(hull, head, origin, true);
            Physics.SyncTransforms();
            Require(Mathf.Abs(hull.bounds.min.y - feet) < .001f && Mathf.Abs(head.position.y - feet - .57f) < .001f &&
                Mathf.Abs(hull.bounds.size.y - .684f) < .001f, "Crouching moved the feet or used the wrong collider and eye height.");
        }
        finally { Object.DestroyImmediate(root); }

        var floor = new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = new Vector3(12f, .2f, 12f),
            transform = Matrix4x4.TRS(Vector3.down * .1f, Quaternion.identity, Vector3.one) };
        var clip = new NavMeshBuildSource { shape = NavMeshBuildSourceShape.ModifierBox,
            size = new Vector3(2f, 3f, 5f), transform = Matrix4x4.identity, area = NavMesh.GetAreaFromName("Not Walkable") };
        var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource> { floor, clip },
            new Bounds(Vector3.zero, Vector3.one * 16f), Vector3.zero, Quaternion.identity);
        var instance = NavMesh.AddNavMeshData(data);
        try
        {
            var steer = new GoldSrcNpcNavigation().Steer(Vector3.left * 4f, Vector3.right * 4f, 0f);
            Require(Mathf.Abs(steer.z) > 2.4f, "The Bullsquid route tried walking straight through a monster clip.");
        }
        finally { instance.Remove(); Object.Destroy(data); }

        var tram = Room("c0a0d");
        var tramScene = await tram.LoadFixture(null);
        try
        {
            var train = SceneIO(tramScene).Find("train").PlayerVolume.bounds;
            train.Expand(.2f);
            Require(train.Contains(GTPlayer.Instance.Spawn), "The wider standing hull moved the standalone c0a0d spawn outside the tram.");
        }
        finally { await tram.UnloadFixture(tramScene); }

        var standalone = Room("c1a0c");
        var scene = await standalone.LoadFixture(null);
        try { AssertC1a0cSpawn(); }
        finally { await standalone.UnloadFixture(scene); }
        var previous = Room("c1a0b");
        scene = await previous.LoadFixture(null);
        GoldSrcRoom next;
        try
        {
            var io = SceneIO(scene);
            var landmark = io.Find("c1a0btoc");
            next = previous.NextRoom(io.Find("change_level").Entity, landmark.transform.position, Quaternion.identity);
        }
        finally { await previous.UnloadFixture(scene); }
        scene = await next.LoadFixture(null);
        try { AssertC1a0cSpawn(); }
        finally { await next.UnloadFixture(scene); }

        var locker = Room("c1a0d");
        scene = await locker.LoadFixture(null);
        try
        {
            var io = SceneIO(scene);
            var item = io.Actors.Single(actor => actor.Entity.ClassName == "item_suit");
            var gate = io.Actors.Single(actor => actor.Entity.Get("master") == "hevmaster1");
            if (GPhys.Plugin.Instance.NPCBundle)
                Require(item.GetComponentsInChildren<MeshRenderer>().Any(renderer => renderer.bounds.size.y > 1f),
                    "The installed HEV asset did not render at its authored pickup.");
            Require(item.Entity.Get("classname") == "world_items" && !io.IsUnlocked(gate.Entity),
                "The airlock's NPC sequence was enabled before acquiring the suit.");
            var player = new GameObject("HEV test player").AddComponent<CapsuleCollider>();
            player.transform.SetParent(io.transform);
            player.transform.position = item.transform.position;
            Physics.SyncTransforms();
            io.PollPlayerVolumes(player);
            Require(item.Removed && GameBindings.PlayerHasSuit && io.IsUnlocked(gate.Entity),
                "Touching the authored HEV pickup did not equip the suit and unlock the guard's airlock sequence.");
            GameBindings.PlayerHasSuit = false;
            Require(!io.IsUnlocked(gate.Entity), "The NPC gate did not check the current HEV state.");
            locker.SaveTransition();
        }
        finally { GameBindings.PlayerHasSuit = false; await locker.UnloadFixture(scene); }
        var xen = Room("c1a0e");
        scene = await xen.LoadFixture(null);
        try
        {
            var io = SceneIO(scene);
            foreach (string name in new[] { "alien_squid", "alien_squid2" })
                Require(io.Find(name).BoundNpc is GPhys.Types.Objects.RetroBullsquid squid && squid.IsMapPrisoner,
                    $"The scripted Bullsquid '{name}' was not configured as a map prisoner.");
        }
        finally { await xen.UnloadFixture(scene); }
        Debug.Log("Ladder detach, Half-Life hull measurements, Bullsquid monster-clip routing, both c1a0c spawn paths, and HEV pickup I/O passed.");

        GameObject NewChild(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            return child;
        }
        GoldSrcRoom Room(string map) => (GoldSrcRoom)MapManager.FindFixtureMap(
            install.Maps.First(path => Path.GetFileNameWithoutExtension(path) == map && install.Collection(path) == "Half-Life")).CreateMap();
        void AssertC1a0cSpawn()
        {
            var spawn = GTPlayer.Instance.Spawn;
            var entrance = GoldSrcBsp.ToWorld(new Vector3(1668, 1120, 566));
            Require(Vector3.ProjectOnPlane(spawn - entrance, Vector3.up).magnitude < 1f && spawn.y > -8f &&
                Physics.Raycast(spawn, Vector3.down, .9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore),
                $"c1a0c placed the player away from the playable entrance at {spawn}.");
        }
    }

    private static GoldSrcEntityIO SceneIO(Scene scene) =>
        scene.GetRootGameObjects().Select(root => root.GetComponent<GoldSrcEntityIO>()).First(io => io);

    private static async Task CheckBrushAndPathEffects(Shader shader, SteamGoldSrcMaps install, string output)
    {
        var clip = new GoldSrcClipHull(new[] { (Vector3.right, 0f), (Vector3.right, 1f) },
            new (int, short, short)[] { (0, 1, -1), (1, -1, -2) }, 0, -1);
        Require(clip.Trace(Vector3.left, Vector3.right * 2f, false, out float crossing, out var normal) &&
            Mathf.Abs(crossing - 1f / 3f) < .001f && normal == Vector3.left &&
            !clip.Trace(Vector3.left, Vector3.right * 2f, true, out _, out _), "The player clip trace missed a thin obstruction.");
        string reception = install.Maps.First(path => install.Collection(path) == "Half-Life" && Path.GetFileNameWithoutExtension(path) == "c1a0");
        var stock = GoldSrcBsp.Load(reception, install.AssetDirectories(reception));
        var from = GoldSrcBsp.ToWorld(new Vector3(-529f, -252f, -126f));
        var to = GoldSrcBsp.ToWorld(new Vector3(-465f, -188f, -126f));
        Require(!stock.IsSolid(from) && !stock.IsSolid(to) &&
            stock.PlayerClips != null && stock.PlayerClips.Trace(from, to, false, out _, out _),
            "The installed c1a0 collision hull did not block its invisible clip brush.");

        var root = new GameObject("GoldSrc solid brush regression");
        var assets = new List<Object>();
        try
        {
            var skyMaterial = new Material(GoldSrcGeometry.SkyBrushShader);
            assets.Add(skyMaterial);
            var cyan = new Texture2D(1, 1);
            assets.Add(cyan);
            cyan.SetPixel(0, 0, Color.cyan);
            cyan.Apply();
            skyMaterial.SetTexture("_North", cyan);
            var sky = GameObject.CreatePrimitive(PrimitiveType.Quad);
            sky.transform.SetParent(root.transform);
            sky.transform.position = new Vector3(0f, 15f, 3f);
            sky.transform.localScale = Vector3.one * 2f;
            sky.GetComponent<MeshRenderer>().sharedMaterial = skyMaterial;
            var rear = GameObject.CreatePrimitive(PrimitiveType.Quad);
            rear.transform.SetParent(root.transform);
            rear.transform.position = sky.transform.position + Vector3.forward;
            rear.transform.localScale = Vector3.one * 2f;
            var backing = new Material(shader);
            GoldSrcGeometry.ConfigureBrushMaterial(backing, 255, false);
            backing.SetTexture(GoldSrcGeometry.BaseMap, Texture2D.whiteTexture);
            backing.SetTexture(GoldSrcGeometry.LightMap, Texture2D.whiteTexture);
            rear.GetComponent<MeshRenderer>().sharedMaterial = backing;
            assets.Add(backing);
            Vector3 eye = new(0f, 15f, 0f);
            var withBrush = Capture(eye, Quaternion.identity, Path.Combine(output, "goldsrc-sky-brush.png"), sky: false);
            var translated = Capture(eye + Vector3.right * .25f, Quaternion.identity, Path.Combine(output, "goldsrc-sky-brush-translated.png"), sky: false);
            const int centre = 360 * 1280 + 640;
            Require(withBrush[centre].g > 160 && withBrush[centre].r < 40 && translated[centre].Equals(withBrush[centre]) &&
                withBrush[5].g < 40, "The sky projection ignored camera rays, brush edges, or the brush depth.");
            sky.SetActive(false);
            rear.SetActive(false);

            var io = root.AddComponent<GoldSrcEntityIO>();
            io.Visuals = root.AddComponent<GoldSrcVisualEffects>();
            io.Visuals.Initialize(io, install.GameDirectories, shader);
            var glass = Add("glass", "func_breakable", new Vector3(0f, 20f, 0f), true, ("health", "1"), ("material", "0"));
            Require(glass.Damage(2f, root) && glass.Removed, "The glass pane did not break.");
            var shards = root.GetComponentsInChildren<ParticleSystem>();
            Require(shards.Sum(effect => effect.particleCount) >= 8 &&
                shards.Sum(effect => effect.GetComponent<ParticleSystemRenderer>().meshCount) == 7 &&
                shards.All(effect => effect.main.startLifetime.constant == 2.5f &&
                    effect.collision.bounce.constant == 0f && !effect.collision.enableDynamicColliders &&
                    !effect.GetComponent<Rigidbody>() &&
                    effect.GetComponent<ParticleSystemRenderer>().sharedMaterial.GetTexture(GoldSrcGeometry.BaseMap).name == "GoldSrc glass shards"),
                "The glass did not use the original model and non-bouncing, launch-only physics.");

            float y = GoldSrcBsp.ToWorld(new Vector3(0f, 0f, 2000f)).y;
            var start = Add("wall-path-start", "path_corner", new Vector3(0f, y, 0f), false,
                ("origin", "0 0 2000"), ("target", "wall-path-end"));
            Add("wall-path-end", "path_corner", new Vector3(3.8f, y, 0f), false,
                ("origin", "200 0 2000"), ("message", "wall-path-reached"), ("wait", "-1"));
            var completed = Add("wall-path-reached", "func_wall_toggle", new Vector3(0f, y + 5f, 0f), true, ("spawnflags", "1"));
            var train = Add("wall-test-train", "func_train", start.transform.position, true, ("target", "wall-path-start"), ("speed", "350"));
            var wall = new GameObject("Solid obstruction").AddComponent<BoxCollider>();
            wall.transform.SetParent(root.transform);
            wall.transform.position = new Vector3(2f, y, 0f);
            wall.size = new Vector3(.25f, 2f, 3f);
            Physics.SyncTransforms();
            train.PreparePath();
            train.Receive(GoldSrcUse.On, root, null);
            for (int i = 0; i < 43; i++) await Awaitable.FixedUpdateAsync();
            Require(!completed.IsOn && train.transform.position.x < 1.7f, "The train crossed the wall or fired its arrival early.");
            wall.enabled = false;
            await Until(() => completed.IsOn, "Clearing the train's path did not let it reach its authored output.");

            var gonarch = new GoldSrcWalkMotor(.6f, 1.8f);
            wall.enabled = true;
            Physics.SyncTransforms();
            Require(!gonarch.Clear(train.transform, new Vector3(0f, y, 0f), new Vector3(3.8f, y, 0f)),
                "The boss sweep accepted a path through the wall.");
            Debug.Log("Player clip hull, camera-space sky brush depth, original glass shards, and blocked mover resume passed.");

            GoldSrcActor Add(string target, string kind, Vector3 point, bool collider, params (string Key, string Value)[] fields)
            {
                var obj = new GameObject(target);
                obj.transform.SetParent(root.transform);
                obj.transform.position = point;
                if (collider) obj.AddComponent<BoxCollider>();
                var entity = new MapEntity { ["classname"] = kind, ["targetname"] = target };
                foreach (var field in fields) entity[field.Key] = field.Value;
                var actor = obj.AddComponent<GoldSrcActor>();
                actor.Configure(io, entity);
                return actor;
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
            foreach (var asset in assets) Object.Destroy(asset);
        }

        var file = install.Maps.First(path => install.Collection(path) == "Half-Life" && Path.GetFileNameWithoutExtension(path) == "c4a2");
        var room = (GoldSrcRoom)MapManager.FindFixtureMap(file).CreateMap();
        var scene = await room.LoadFixture(null);
        float timeScale = Time.timeScale;
        try
        {
            Time.timeScale = 6f;
            var io = SceneIO(scene);
            var boss = (GPhys.Types.Objects.BossNPCs.BigMama)io.Find("big_momma").BoundNpc;
            var first = io.Find("goose1").transform.position;
            Require(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GoldSrcSky>()).Any(sky => sky.UsesBrushes),
                "c4a2 did not render its authored sky faces.");
            await Until(() => Vector3.Distance(boss.transform.position, first) < 1.35f,
                "Big Mama did not walk to the first authored Gonarch waypoint.");
            var claw = io.Find("goose1b").transform.position;
            await Until(() => Vector3.Distance(boss.transform.position, claw) < 1.35f,
                "Big Mama did not continue to the authored claw sequence waypoint.");
            await Until(() => boss.CurrentHealth == 300f && !boss.disableThinking,
                $"Big Mama did not reach the first authored fight phase from {boss.transform.position}.", 12f);
            Debug.Log("Big Mama walked to goose1, goose1b, and the first fight phase in c4a2.");
        }
        finally
        {
            Time.timeScale = timeScale;
            await room.UnloadFixture(scene);
        }
    }

    private static async Task CheckBeamEffects(Shader shader, string[] directories, string output)
    {
        var root = new GameObject("Beam regression");
        try
        {
            var io = root.AddComponent<GoldSrcEntityIO>();
            io.Visuals = root.AddComponent<GoldSrcVisualEffects>();
            io.Visuals.Initialize(io, directories, shader);
            var start = Add("info_target", "beamstart", new Vector3(0, 25, 0));
            var end = Add("info_target", "beamend", start.transform.position + Vector3.right * 4f);
            var wall = new GameObject("Laser occluder").AddComponent<BoxCollider>();
            wall.transform.SetParent(root.transform);
            wall.transform.position = start.transform.position + Vector3.right * 2f;
            var laser = Add("env_laser", "laser", start.transform.position, ("LaserTarget", "beamend"),
                ("EndSprite", "sprites/glow01.spr"), ("texture", "sprites/laserbeam.spr"), ("spawnflags", "32"),
                ("width", "45"), ("rendercolor", "255 80 30"));
            Physics.SyncTransforms();
            io.Send("laser", GoldSrcUse.On, root);
            var laserLine = laser.GetComponentInChildren<LineRenderer>();
            await Until(() => laserLine.enabled, "A targeted laser did not turn on.");
            var beamTexture = laserLine.sharedMaterial.GetTexture(GoldSrcGeometry.BaseMap);
            Require(beamTexture && beamTexture.width == 64 && beamTexture.height == 32,
                "The installed 32 by 64 laser sprite was not quarter-turned for the line renderer.");
            Require(Mathf.Abs(laserLine.GetPosition(laserLine.positionCount - 1).x - 1.5f) < .05f &&
                laser.GetComponentInChildren<MeshRenderer>().enabled && laser.GetComponentInChildren<ParticleSystem>().particleCount > 0,
                "The laser did not stop at the wall or render its endpoint sprite and sparks.");
            var eye = new Vector3(1.1f, 25f, -3f);
            var on = Capture(eye, Quaternion.identity, Path.Combine(output, "goldsrc-beam.png"), sky: false);
            io.Send("laser", GoldSrcUse.Off, root);
            Require(!laserLine.enabled && !laser.GetComponentInChildren<MeshRenderer>().enabled, "Turning off the laser left visible effects.");
            laser.GetComponentInChildren<ParticleSystem>().Clear();
            var off = Capture(eye, Quaternion.identity, Path.Combine(output, "goldsrc-beam-off.png"), sky: false);
            Require(on.Zip(off, (bright, dark) => bright.r > dark.r + 10).Count(changed => changed) > 50,
                "The laser did not render visibly through the game render pipeline.");
            var beam = Add("env_beam", "weld", start.transform.position, ("LightningStart", "beamstart"), ("LightningEnd", "beamend"),
                ("texture", "sprites/plasma.spr"), ("life", ".15"), ("StrikeTime", ".5"), ("NoiseAmplitude", "100"), ("spawnflags", "2"));
            io.Send("weld", GoldSrcUse.On, root);
            var line = beam.GetComponentInChildren<LineRenderer>();
            await Until(() => line.enabled, "The timed beam did not strike.");
            Require(line.positionCount > 2 && Vector3.Distance(line.GetPosition(line.positionCount - 1), end.transform.position) < .001f,
                "The noisy strike shifted its authored endpoint.");
            await Until(() => !line.enabled, "The beam did not expire during the authored restrike delay.");
            await Until(() => line.enabled, "The active beam did not restrike.");
            Debug.Log("Beam lifetime, restrikes, noisy anchored geometry, laser occlusion, endpoint sprite and sparks passed.");

            GoldSrcActor Add(string kind, string target, Vector3 position, params (string Key, string Value)[] fields)
            {
                var actor = new GameObject(target).AddComponent<GoldSrcActor>();
                actor.transform.SetParent(root.transform);
                actor.transform.position = position;
                var entity = new MapEntity { ["classname"] = kind, ["targetname"] = target };
                foreach (var field in fields) entity[field.Key] = field.Value;
                actor.Configure(io, entity);
                return actor;
            }
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void CheckBadHeader(string output, string[] directories)
    {
        string path = Path.Combine(output, "invalid.bsp");
        using (var file = new BinaryWriter(File.Create(path)))
        {
            file.Write(30);
            file.Write(500);
            file.Write(10);
            file.Write(new byte[112]);
        }
        try
        {
            GoldSrcBsp.Load(path, directories);
            throw new InvalidOperationException("Out-of-range BSP lump was accepted.");
        }
        catch (InvalidDataException)
        {
            File.Delete(path);
        }
    }

    private static async Task CheckStationAndBullsquid(SteamGoldSrcMaps install)
    {
        var station = (GoldSrcRoom)MapManager.FindFixtureMap(install.Maps.First(path =>
            Path.GetFileNameWithoutExtension(path) == "c0a0e")).CreateMap();
        var scene = await station.LoadFixture(null);
        try
        {
            var io = SceneIO(scene);
            Require(io.Actors.Count(actor => actor.Entity.Get("targetname") == "barney1" && actor.BoundNpc) == 1,
                "Opening c0a0e directly did not bind its single station guard.");
            var train = io.Find("train");
            var door = io.Find("traindoor");
            Require(Mathf.Abs(Vector3.Dot(train.transform.right, door.transform.right)) > .99f,
                "The station door was rotated across the tram side on direct load.");
            var closed = door.transform.position;
            float previousScale = Time.timeScale;
            Time.timeScale = 4f;
            try { await Until(() => Vector3.Distance(door.transform.position, closed) > .2f,
                "The station guard did not open the tram on direct load.", 30f); }
            finally { Time.timeScale = previousScale; }
        }
        finally { await station.UnloadFixture(scene); }

        var encounter = (GoldSrcRoom)MapManager.FindFixtureMap(install.Maps.First(path =>
            Path.GetFileNameWithoutExtension(path) == "c2a1b")).CreateMap();
        scene = await encounter.LoadFixture(null);
        try
        {
            var io = SceneIO(scene);
            var squid = (GPhys.Types.Objects.RetroBullsquid)io.Find("scarey").BoundNpc;
            if (squid.GetComponentInChildren<Animator>().runtimeAnimatorController)
            {
                var animator = squid.GetComponentInChildren<Animator>();
                foreach (string clip in new[] { "draggruntidle", "draggrunt", "scare" })
                    Require(GoldSrcNpcScripts.FindClip(squid, animator, clip), $"The installed Bullsquid has no clip for '{clip}'.");
            }
            await Until(() => squid.disableThinking, "The authored drag script did not take control of the Bullsquid.");
            io.Send("scarey", GoldSrcUse.Toggle, io.gameObject);
            Require(squid.MapAIEnabled && squid.disableThinking, "A map output stole the Bullsquid from its scripted sequence.");
            io.Send("drag", GoldSrcUse.Off, io.gameObject);
            Require(!squid.disableThinking, "Cancelling the sequence did not release the Bullsquid.");
        }
        finally { await encounter.UnloadFixture(scene); }
        if (GPhys.Plugin.Instance.NPCBundle) await CheckBullsquidAttacks();
        Debug.Log("Direct station load opened the aligned tram door, and the authored Bullsquid scene resolved and released its animations.");
    }

    private static async Task CheckAssassins(SteamGoldSrcMaps install)
    {
        const string assassinClass = "monster_human_assassin";
        foreach (var (map, count) in new[] { ("c2a3d", 3), ("c3a2e", 4) })
        {
            string path = install.Transition(install.Maps.First(path => install.Collection(path) == "Half-Life"), map);
            var room = (GoldSrcRoom)MapManager.FindFixtureMap(path).CreateMap();
            var scene = await room.LoadFixture(null);
            try
            {
                var io = SceneIO(scene);
                var actors = io.Actors.Where(actor => actor.Entity.ClassName == assassinClass).ToArray();
                Require(actors.Length == count, $"{map} should contain {count} authored Assassin entities.");
                foreach (var actor in actors)
                {
                    var npc = actor.BoundNpc as GPhys.Types.Objects.Hassasin;
                    Require(npc && npc.gameObject.scene == scene, $"{map} did not bind an Assassin to its map entity.");
                    Require(Quaternion.Angle(npc.transform.rotation, actor.Entity.Rotation) < .1f &&
                        NavMesh.SamplePosition(npc.transform.position, out _, .35f, NavMesh.AllAreas),
                        $"{map} did not ground its Assassin near the baked NavMesh with the authored facing.");
                    if (GPhys.Plugin.Instance.NPCBundle)
                        Require(npc.GetComponentInChildren<SkinnedMeshRenderer>() && npc.GetComponent<NavMeshAgent>(),
                            "The installed Assassin prefab is missing its rig or NavMesh agent.");
                }
                Debug.Log($"{map} spawned and grounded all {count} Assassins.");

                if (map != "c2a3d") continue;
                var maker = new GameObject("Assassin maker fixture").AddComponent<GoldSrcActor>();
                maker.transform.SetParent(io.transform, false);
                maker.Configure(io, new MapEntity
                {
                    ["classname"] = "monstermaker", ["targetname"] = "assassin_maker", ["netname"] = "spawned_assassin",
                    ["monstertype"] = assassinClass, ["spawnflags"] = "4", ["monstercount"] = "1",
                    ["origin"] = actors[0].Entity.Get("origin")
                });
                io.Send("assassin_maker", GoldSrcUse.Toggle, io.gameObject);
                var spawned = io.Find("spawned_assassin");
                Require(spawned && spawned.BoundNpc is GPhys.Types.Objects.Hassasin, "The maker did not create a named Assassin.");
                io.Send("spawned_assassin", GoldSrcUse.Off, io.gameObject);
                Require(spawned.BoundNpc.disableThinking, "The named Assassin did not receive its Off input.");
                io.Send("spawned_assassin", GoldSrcUse.On, io.gameObject);
                Require(!spawned.BoundNpc.disableThinking, "The named Assassin did not resume after its On input.");
            }
            finally { await room.UnloadFixture(scene); }
        }
    }

    private static async Task CheckBullsquidAttacks()
    {
        var scene = SceneManager.CreateScene("Bullsquid combat fixture");
        SceneManager.SetActiveScene(scene);
        var origin = Vector3.up * 250f;
        var floor = new GameObject("Combat floor").AddComponent<BoxCollider>();
        floor.transform.position = origin + Vector3.down * .5f;
        floor.size = new Vector3(30f, 1f, 30f);
        var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new System.Collections.Generic.List<NavMeshBuildSource>
        {
            new() { shape = NavMeshBuildSourceShape.Box, size = floor.size, transform = floor.transform.localToWorldMatrix }
        }, new Bounds(origin, new Vector3(31f, 6f, 31f)), Vector3.zero, Quaternion.identity);
        var navigation = NavMesh.AddNavMeshData(data);
        try
        {
            var squid = (GPhys.Types.Objects.Bullchicken)GPhys.Plugin.Instance.SpawnBullSquid(origin, Quaternion.identity);
            squid.ConfigureMap(false);
            var head = new GameObject("PC or VR head").AddComponent<SphereCollider>();
            head.radius = .2f;
            head.transform.position = origin + new Vector3(0f, .75f, 1.8f);
            GTPlayer.Instance.headCollider = head;
            GTHealth.Instance = head.gameObject.AddComponent<GTHealth>();
            await Until(() => squid.agent && squid.agent.isOnNavMesh, "Bullchicken did not find the baked NavMesh.");
            Physics.SyncTransforms();
            squid.lookDelay = 0f;
            Require(squid.Look() == head.transform, "Bullchicken did not acquire the player collider.");
            squid.UpdateAI();
            squid.UpdateAI();
            await Until(() => GTHealth.Instance.currentHealth <= 70f, "Bullchicken's bite did not damage the player.");
            await Until(() => squid.canMove, "Bullchicken did not release its movement lock after biting.");
            squid.GoToDestination(origin + Vector3.left * 5f);
            Require(!squid.agent.isStopped, "Bullchicken stayed stopped when starting a new path after attacking.");

            head.transform.position = origin + new Vector3(0f, .75f, 8f);
            var wall = new GameObject("Sight blocker").AddComponent<BoxCollider>();
            wall.transform.position = origin + Vector3.forward * 4f + Vector3.up;
            wall.size = new Vector3(4f, 2f, .25f);
            Physics.SyncTransforms();
            Require(!squid.CanSee(head.transform), "Bullchicken could see through a solid BSP surface.");
            wall.isTrigger = true;
            Physics.SyncTransforms();
            Require(squid.CanSee(head.transform), "An invisible trigger blocked Bullchicken's attack.");
            squid.lastSpitTime = Time.time - squid.spitDelay - 1f;
            squid.UpdateAI();
            await Until(() => Object.FindObjectsByType<GPhys.Types.Objects.Bullchicken.SquidSpit>(FindObjectsSortMode.None).Length > 0,
                "Bullchicken did not launch a spit projectile at range.");
            Debug.Log("Bullchicken acquired the player, damaged them with melee, resumed its path and fired ranged spit past a trigger.");
        }
        finally
        {
            GTPlayer.Instance.headCollider = null;
            GTHealth.Instance = null;
            navigation.Remove();
            Object.Destroy(data);
            await Awaitable.FromAsyncOperation(SceneManager.UnloadSceneAsync(scene));
        }
    }

    private static async Task CheckEntities(string[] gameDirectories)
    {
        var root = new GameObject("GoldSrc I/O fixture");
        var io = root.AddComponent<GoldSrcEntityIO>();
        io.Audio = root.AddComponent<GoldSrcAudio>();
        io.Audio.Initialize(gameDirectories, GoldSrcAudio.ReadSentences(gameDirectories));
        io.Scripts = root.AddComponent<GoldSrcNpcScripts>();
        io.Scripts.Initialize(io);
        root.transform.position = Vector3.up * 250f;

        GoldSrcActor Add(string name, string kind, bool solid = false, params (string Key, string Value)[] fields)
        {
            var entity = new MapEntity { ["classname"] = kind, ["targetname"] = name };
            foreach (var (key, value) in fields) entity[key] = value;
            var obj = new GameObject(name);
            obj.transform.SetParent(root.transform, false);
            if (solid) obj.AddComponent<BoxCollider>();
            var actor = obj.AddComponent<GoldSrcActor>();
            actor.Configure(io, entity);
            return actor;
        }

        try
        {
            var reverse = Add("reverse", "trigger_changelevel", true, ("map", "incoming"));
            reverse.PlayerVolume.isTrigger = true;
            io.RegisterVolume(reverse);
            var exit = Add("scripted_exit", "trigger_changelevel", true, ("map", "destination"), ("landmark", "arrival"), ("spawnflags", "2"));
            exit.transform.localPosition = Vector3.right * 25f;
            exit.PlayerVolume.isTrigger = true;
            var zone = Add("arrival", "trigger_transition", true);
            zone.PlayerVolume.isTrigger = true;
            var player = new GameObject("Exit test player").AddComponent<CapsuleCollider>();
            player.transform.SetParent(root.transform, false);
            player.isTrigger = true;
            var sourceTrigger = Add("touch_exit", "trigger_once", true, ("target", "scripted_exit"));
            sourceTrigger.transform.localPosition = Vector3.right * 2f;
            sourceTrigger.PlayerVolume.isTrigger = true;
            io.RegisterVolume(sourceTrigger);
            io.InitialReverseMap = "incoming";
            GameBindings.LastExit = null;
            Physics.SyncTransforms();
            io.PollPlayerVolumes(player);
            Require(!GameBindings.LastExit, "The player immediately changed back to the incoming map.");
            io.Send("scripted_exit", GoldSrcUse.On, root);
            player.transform.localPosition = Vector3.right * 4f;
            Physics.SyncTransforms();
            io.PollPlayerVolumes(player);
            Require(!GameBindings.LastExit, "A changelevel ignored its matching transition volume.");
            ((BoxCollider)zone.PlayerVolume).size = new Vector3(6f, 2f, 2f);
            GameBindings.TransitionReady = false;
            player.transform.localPosition = Vector3.right * 2f;
            Physics.SyncTransforms();
            io.PollPlayerVolumes(player);
            Require(sourceTrigger.Removed && !GameBindings.LastExit, "The one-shot exit trigger did not fire while loading.");
            GameBindings.TransitionReady = true;
            io.PollPlayerVolumes(player);
            Require(GameBindings.LastExit == exit, "A queued scripted exit was lost when map loading finished.");
            GameBindings.LastExit = null;
            player.gameObject.SetActive(false);

            var gate = Add("gate", "func_wall_toggle", true, ("spawnflags", "1"));
            var glass = Add("glass", "func_breakable", true, ("health", "20"), ("target", "gate"));
            var relay = Add("relay", "trigger_relay", false, ("delay", "0.1"), ("target", "glass"));
            Require(glass.Damage(5, root) && !glass.Removed && !gate.IsOn, "Chip damage broke the glass or fired its target.");
            io.Send("relay", GoldSrcUse.On, root);
            Require(!glass.Removed, "The delayed I/O fired early.");
            await Until(() => glass.Removed, "Delayed breakable did not fire.");
            Require(gate.IsOn, "Breakable output did not toggle the wall.");
            var soldier = Add("soldier", "monster_human_grunt", false, ("TriggerTarget", "gate"), ("TriggerCondition", "4"));
            var monster = new GameObject("Soldier");
            monster.transform.SetParent(root.transform, false);
            var npc = monster.AddComponent<GPhys.Abstracts.GNPC>();
            soldier.BindNpc(npc);
            io.Send("soldier", GoldSrcUse.Off, root);
            Require(npc.disableThinking, "NPC did not receive its named input.");
            io.Send("soldier", GoldSrcUse.On, root);
            Require(!npc.disableThinking, "NPC did not resume thinking after an On input.");
            npc.KillFixture();
            Require(!gate.IsOn, "NPC death did not fire the authored target.");
            var wounded = Add("wounded", "monster_human_grunt", false, ("TriggerTarget", "gate"), ("TriggerCondition", "2"));
            var secondNpc = new GameObject("Wounded soldier").AddComponent<GPhys.Abstracts.GNPC>();
            secondNpc.transform.SetParent(root.transform, false);
            wounded.BindNpc(secondNpc);
            // its Start fills the health back up.
            await Awaitable.NextFrameAsync();
            secondNpc.CurrentHealth = 80f;
            await Until(() => gate.IsOn, "NPC damage did not fire its target.");
            io.Send("gate", GoldSrcUse.Off, root);

            var door = Add("door", "func_door", true, ("angle", "0"), ("speed", "300"), ("wait", "-1"));
            var button = Add("button", "func_button", true, ("spawnflags", "1"), ("target", "door"), ("wait", "-1"));
            Require(button.TryUse(root), "Button use was rejected.");
            await Until(() => door.transform.localPosition.x > .5f, "Button did not move its named door.");
            var master = Add("master", "multisource", false, ("target", "gatedDoor"));
            var gated = Add("gatedDoor", "func_door", true, ("master", "master"), ("wait", "-1"));
            master.AddMasterSource(button);
            master.AddMasterSource(relay);
            io.Send("master", GoldSrcUse.On, root, button);
            Require(!gated.IsOn, "Only one of the multisource inputs was enabled.");
            io.Send("master", GoldSrcUse.On, root, relay);
            Require(gated.IsOn, "The completed multisource did not unlock and fire its target.");

            var train = Add("train", "func_train", true, ("target", "mark1"), ("speed", "300"));
            Add("mark1", "path_corner", false, ("origin", "0 0 0"), ("target", "mark2"));
            Add("mark2", "path_corner", false, ("origin", "96 0 0"), ("message", "gate"), ("wait", "-1"), ("target", "mark3"));
            Add("mark3", "path_corner", false, ("origin", "144 0 0"));
            train.PreparePath();
            Require(train.GetComponent<FixtureMovingSurface>() && train.GetComponent<Rigidbody>().isKinematic,
                "Train was not registered as a kinematic moving surface.");
            io.Send("train", GoldSrcUse.On, root);
            await Until(() => gate.IsOn, "The train did not fire its waypoint output.");
            Require(Mathf.Abs(train.GetComponent<Rigidbody>().position.x - 1.824f) < .05f,
                "The train did not arrive at the waypoint at the 0.019 scale.");
            Require(!train.IsOn, "The train did not stop at its wait-for-input waypoint.");
            io.Send("train", GoldSrcUse.On, root);
            await Until(() => !train.IsOn, "The restarted train did not finish its route.");
            Require(Mathf.Abs(train.GetComponent<Rigidbody>().position.x - 2.736f) < .05f,
                "The train did not resume from its last waypoint.");
            var track = Add("rotatingTrain", "func_tracktrain", true, ("target", "trackA"), ("speed", "300"));
            Add("trackA", "path_track", false, ("origin", "0 0 1000"), ("target", "trackB"));
            Add("trackB", "path_track", false, ("origin", "96 0 1000"), ("target", "trackC"));
            Add("trackC", "path_track", false, ("origin", "96 96 1000"));
            track.PreparePath();
            io.Send("rotatingTrain", GoldSrcUse.On, root);
            await Until(() => !track.IsOn, "Track-train did not finish its route.");
            Require(Vector3.Dot(track.transform.rotation * Vector3.left, Vector3.forward) > .98f,
                "Track-train did not turn toward the second segment.");
            var station = Add("rail-console", "func_traincontrols", true, ("target", "rotatingTrain"));
            Require(station.TryUse(root), "The rail controls did not mount their rail vehicle.");
            track.Drive(Vector2.down, root, Time.fixedDeltaTime);
            for (int step = 0; step < 12; step++) await Awaitable.FixedUpdateAsync();
            var railBody = track.GetComponent<Rigidbody>();
            Require(railBody.position.z is > 1.4f and < 1.65f, "The mounted track-train did not reverse at quarter speed.");
            float coastPosition = railBody.position.z;
            track.Drive(Vector2.zero, root, Time.fixedDeltaTime);
            track.SetPlayerControlled(false);
            for (int step = 0; step < 6; step++) await Awaitable.FixedUpdateAsync();
            Require(railBody.position.z < coastPosition - .1f, "The train lost its selected speed after dismounting.");
            track.SetPlayerControlled(true);
            track.Drive(Vector2.up, root, Time.fixedDeltaTime);
            float brakePosition = railBody.position.z;
            for (int step = 0; step < 6; step++) await Awaitable.FixedUpdateAsync();
            Require(Mathf.Abs(railBody.position.z - brakePosition) < .05f, "The opposite input did not select neutral.");
            track.SetPlayerControlled(false);
            var roll = Add("roll", "func_rot_button", true, ("spawnflags", "64"), ("distance", "90"), ("wait", "-1"));
            io.Send("roll", GoldSrcUse.On, root);
            await Until(() => Vector3.Dot(roll.transform.up, Vector3.back) > .98f, "Roll-axis button rotated around the wrong world axis.");

            var volumeObj = new GameObject("Player touch volume");
            volumeObj.transform.SetParent(root.transform, false);
            volumeObj.transform.localPosition = Vector3.right * 25f;
            var volume = volumeObj.AddComponent<BoxCollider>();
            volume.isTrigger = true;
            var volumeMaster = Add("volume-master", "func_wall_toggle", true, ("spawnflags", "1"));
            var trigger = volumeObj.AddComponent<GoldSrcActor>();
            trigger.Configure(io, new MapEntity { ["classname"] = "trigger_once", ["target"] = "gate", ["master"] = "volume-master" });
            Require(LayerMask.LayerToName(volumeObj.layer) == GoldSrcEntityIO.PlayerTriggerLayer,
                "A walk-in brush trigger was not on Gorilla Trigger.");
            var fixturePlayer = new GameObject("Player body");
            fixturePlayer.transform.SetParent(root.transform, false);
            fixturePlayer.transform.position = volumeObj.transform.position;
            var bodyCollider = fixturePlayer.AddComponent<CapsuleCollider>();
            Physics.IgnoreCollision(volume, bodyCollider);
            io.Send("gate", GoldSrcUse.Off, root);
            Physics.SyncTransforms();
            io.PollPlayerVolumes(bodyCollider);
            Require(!trigger.Removed && !gate.IsOn, "The disabled master let a player touch fire.");
            volumeMaster.Receive(GoldSrcUse.On, root, null);
            io.PollPlayerVolumes(bodyCollider);
            Require(trigger.Removed && gate.IsOn, "Player touch did not fire when Unity collision callbacks were suppressed.");

            string voiceSample = io.Audio.SentenceWords("!HG_GREN0").FirstOrDefault(path => path.Contains("clik", StringComparison.OrdinalIgnoreCase));
            Require(!string.IsNullOrEmpty(voiceSample) && await io.Audio.GetSound(voiceSample),
                "An installed NPC sentence could not resolve and decode its WAV.");
            string announcement = GoldSrcAudio.Announcement(new MapEntity { ["preset"] = "1" });
            Require(io.Audio.SentenceWords(announcement).Length > 0 && await io.Audio.GetSound("items/suitcharge1.wav"),
                "An installed announcement or charger sound could not be resolved.");
            var ambient = Add("music-cue", "target_cdaudio", false, ("health", "11"));
            io.Send("music-cue", GoldSrcUse.On, root);
            Require(ambient.Removed && MusicPlayer.LastName == "Valve Theme [Extended]", "The CD cue did not select the named GPhys track.");
            CheckWeapons();
            var climb = MapLadder.DesktopVelocity(Vector3.forward, Vector3.right, Vector3.back, Vector2.up, false);
            var descend = MapLadder.DesktopVelocity(Vector3.forward, Vector3.right, Vector3.back, Vector2.down, false);
            Require(climb.y > 3f && descend.y < -3f && Mathf.Abs(climb.z) < .001f,
                "Desktop ladder input did not convert forward and backward movement into climbing.");
            int oldMortars = GameBindings.MortarCount;
            Add("mortar-field", "func_mortar_field", true, ("m_iCount", "2"));
            io.Send("mortar-field", GoldSrcUse.On, root);
            await Until(() => GameBindings.MortarCount == oldMortars + 2, "A map use target did not launch its mortar field.");
            await CheckBigMamaPhases(root, io, Add);
            await CheckScriptedAnimation(root, io, Add);
            foreach (string kind in GoldSrcActor.FuncClasses)
                Require(Add("smoke-" + kind, kind, true), $"{kind} could not be configured.");
            Debug.Log($"GoldSrc I/O fixture passed {GoldSrcActor.FuncClasses.Count} class setups, delayed targets, " +
                "NPC output and animation, brush axes, train rotation, player overlaps, WAV decoding, and named music cues.");
        }
        finally { Object.Destroy(root); }
    }

    private static void CheckWeapons()
    {
        var gun = new MapEntity { ["classname"] = "func_tank", ["yawrange"] = "30", ["pitchrange"] = "0" };
        BulletType?[] types = { null, BulletType.Pistol, BulletType.Defense, BulletType.Turret };
        for (int i = 0; i < types.Length; i++)
        {
            gun["bullet"] = i.ToString();
            Require(GoldSrcWeapons.Projectile(gun) == types[i], $"GoldSrc turret bullet {i} lost its ShootLibrary mapping.");
        }
        foreach (var (kind, type) in new[] { ("func_tanklaser", BulletType.Laser), ("func_tankrocket", BulletType.Rocket),
            ("func_tankmortar", BulletType.Mortar), ("func_mortar_field", BulletType.Mortar) })
        {
            gun["classname"] = kind;
            Require(GoldSrcWeapons.Projectile(gun) == type, $"{kind} lost its ShootLibrary shot.");
        }
        Quaternion pose = GoldSrcWeapons.Aim(gun, Quaternion.identity, Quaternion.identity, Vector3.back, .02f);
        Require(Quaternion.Angle(Quaternion.identity, pose) is > 0f and < 10f, "The turret aim jumped to its goal.");
        for (int i = 0; i < 80; i++) pose = GoldSrcWeapons.Aim(gun, Quaternion.identity, pose, Vector3.back, .02f);
        Require(Mathf.Abs(Quaternion.Angle(Quaternion.identity, pose) - 30f) < .1f, "Turret aim ignored the authored yaw limit.");
    }

    private static async Task CheckBigMamaPhases(GameObject root, GoldSrcEntityIO io,
        Func<string, string, bool, (string Key, string Value)[], GoldSrcActor> add)
    {
        var npc = root.AddComponent<GPhys.Types.Objects.BossNPCs.BigMama>();
        var started = add("boss-exit", "func_wall_toggle", true, new[] { ("spawnflags", "1") });
        var first = add("boss-first", "info_bigmomma", false, new[] { ("health", "200"), ("target", "boss-last") });
        add("boss-last", "info_bigmomma", false, new[] { ("reachtarget", "boss-exit") });
        root.AddComponent<GoldSrcBigMamaEncounter>().Begin(io, npc, first);
        await Until(() => npc.CurrentHealth == 300f && !npc.disableThinking, "Big Mama did not enter her authored fight phase.");
        Require(!started.IsOn, "Big Mama skipped her fight phase.");
        npc.CurrentHealth = 0f;
        npc.BspDamageApplied();
        await Until(() => started.IsOn, "Defeating Big Mama's current phase did not fire the next node output.");
        Require(!npc.IsDead && npc.CurrentHealth == 1f, "Big Mama died instead of moving to her next node.");
    }

    private static async Task CheckScriptedAnimation(GameObject root, GoldSrcEntityIO io,
        Func<string, string, bool, (string Key, string Value)[], GoldSrcActor> add)
    {
        string clipPath = AssetDatabase.GenerateUniqueAssetPath("Assets/scientist.qc_skeleton_valve_turnAction.anim");
        string controllerPath = AssetDatabase.GenerateUniqueAssetPath("Assets/GoldSrcTestAnimator.controller");
        var clip = new AnimationClip { name = "scientist.qc_skeleton_valve_turnAction" };
        clip.SetCurve("", typeof(Transform), "localScale.x", AnimationCurve.Linear(0f, 1f, .35f, 1.45f));
        AssetDatabase.CreateAsset(clip, clipPath);
        var controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(controllerPath, clip);
        try
        {
            var subject = add("script-actor", "monster_scientist", false, Array.Empty<(string, string)>());
            var npc = subject.gameObject.AddComponent<GPhys.Abstracts.GNPC>();
            var animator = subject.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            subject.BindNpc(npc);
            var finished = add("script-finished", "func_wall_toggle", true, new[] { ("spawnflags", "1") });
            var script = add("start-script", "scripted_sequence", false, new[] { ("m_iszEntity", "script-actor"),
                ("m_iszPlay", "valve_turn"), ("m_fMoveTo", "4"), ("target", "script-finished") });
            script.transform.localPosition = Vector3.right * 12f;
            io.Send("start-script", GoldSrcUse.On, root);
            Require(npc.disableThinking && Mathf.Abs(npc.transform.position.x - script.transform.position.x) < .01f,
                "The named sequence did not take control or move the NPC to its marker.");
            var queuedFinished = add("queued-finished", "func_wall_toggle", true, new[] { ("spawnflags", "1") });
            add("queued-script", "scripted_sequence", false, new[] { ("m_iszEntity", "script-actor"),
                ("m_iszPlay", "valve_turn"), ("target", "queued-finished") });
            io.Send("queued-script", GoldSrcUse.On, root);
            await Until(() => npc.transform.localScale.x > 1.05f, "The authored clip did not animate the NPC.");
            await Until(() => finished.IsOn, "The animation's completion target did not fire.");
            await Until(() => queuedFinished.IsOn, "A second authored sequence was lost while its NPC was busy.");
            Require(!npc.disableThinking, "The NPC did not regain its AI after the animation.");
            add("start-voice", "scripted_sentence", false, new[] { ("entity", "script-actor"), ("sentence", "!HG_GREN0") });
            io.Send("start-voice", GoldSrcUse.On, root);
            await Until(() => npc.GetComponentsInChildren<AudioSource>().Any(source => source.clip),
                "The authored sentence never reached an audio source at the NPC.");
            io.Send("start-voice", GoldSrcUse.Off, root);
            await Until(() => !npc.GetComponentInChildren<AudioSource>(), "Stopping the sentence left an NPC audio source playing.");
            animator.runtimeAnimatorController = null;
        }
        finally
        {
            AssetDatabase.DeleteAsset(controllerPath);
            AssetDatabase.DeleteAsset(clipPath);
        }
    }

    private static async Task Until(Func<bool> condition, string failure, float timeout = 4f)
    {
        // a cold fixture can sit in one frame for seconds importing shaders, and game time barely moves in it.
        float waited = 0f, last = Time.realtimeSinceStartup;
        while (!condition() && waited < timeout)
        {
            await Awaitable.NextFrameAsync();
            float now = Time.realtimeSinceStartup;
            waited += Mathf.Min(now - last, .1f);
            last = now;
        }
        Require(condition(), failure);
    }

    private static async Task CheckRoom(SteamGoldSrcMaps install, string map, string output, GameObject loadingRoom)
    {
        string path = install.Maps.Single(file => Path.GetFileNameWithoutExtension(file) == map);
        var room = (GoldSrcRoom)MapManager.FindFixtureMap(path).CreateMap();
        var bsp = GoldSrcBsp.Load(path, install.AssetDirectories(path));
        var oldNodes = PathFinder.Nodes;
        int oldSpawns = GPhys.Plugin.Instance.SpawnCount;
        var statuses = new List<string>();
        var scene = await room.LoadFixture(status =>
        {
            statuses.Add(status);
            if (loadingRoom)
            {
                string suffix = status == GoldSrcRoom.ReadStatus ? "textures" :
                    status == GoldSrcRoom.BuildStatus ? "geometry" : "navigation";
                CaptureLoading(loadingRoom, map, status, Path.Combine(output, $"half-life-loading-{suffix}.png"));
            }
        });
        Require(statuses.SequenceEqual(new[] { GoldSrcRoom.ReadStatus, GoldSrcRoom.BuildStatus, GoldSrcRoom.NavStatus }),
            "Loading status sequence is wrong.");
        var spawn = GTPlayer.Instance.Spawn;
        if (bsp.PlayerSpawn != null)
            Require(bsp.PlayerSpawn.TryGetOrigin(out var raw) &&
                Vector3.Distance(new Vector3(raw.x, raw.z, raw.y) * .019f, spawn) < .001f,
                $"{map} player spawn does not match its BSP entity at the 0.019 scale.");
        else
            Require(bsp.Entities.Any(entity => entity.ClassName == "info_landmark" && entity.TryGetOrigin(out var point) &&
                Vector3.Distance(GoldSrcBsp.ToWorld(point), spawn) <= 3f), $"{map} did not use a navigable transition landmark.");
        var root = scene.GetRootGameObjects().Single(obj => obj.name == "mapparent");
        var actors = root.GetComponent<GoldSrcEntityIO>().Actors;
        if (map is "c4a2" or "c4a2a" or "c4a2b")
            await CheckEncounterRoute(root, map, output);
        foreach (var actor in actors)
        {
            if (actor.PlayerVolume && actor.PlayerVolume.isTrigger &&
                (GoldSrcActor.IsVolume(actor.Entity.ClassName) || actor.Entity.ClassName is "target_cdaudio" or "item_suit"))
                Require(LayerMask.LayerToName(actor.gameObject.layer) == GoldSrcEntityIO.PlayerTriggerLayer,
                    $"{map} put {actor.Entity.ClassName} on the wrong trigger layer.");
        }
        var colliders = root.GetComponentsInChildren<MeshCollider>();
        Require(colliders.Any(c => c.gameObject.name == "worldspawn" && c.gameObject.isStatic && c.attachedRigidbody == null),
            $"{map} did not keep the BSP world mesh static.");
        Require(Physics.Raycast(spawn + Vector3.up * .2f, Vector3.down, out var floor, 4f) &&
            floor.collider.transform.IsChildOf(root.transform), $"{map} has no BSP collision under the spawn.");
        Require(NavMesh.SamplePosition(spawn, out var start, 3f, NavMesh.AllAreas), $"{map} has no navigation at the spawn.");
        var tri = NavMesh.CalculateTriangulation();
        var navPath = new NavMeshPath();
        bool reachable = Enumerable.Range(0, tri.indices.Length / 3).Select(i =>
                (tri.vertices[tri.indices[3 * i]] + tri.vertices[tri.indices[3 * i + 1]] + tri.vertices[tri.indices[3 * i + 2]]) / 3f)
            .Select(v => (Point: v, Distance: Vector3.Distance(v, start.position) / GoldSrcBsp.UnitsToMetres))
            .Where(v => v.Distance is > 32f and < 560f).OrderBy(v => v.Distance).Take(100)
            .Any(v => NavMesh.CalculatePath(start.position, v.Point, NavMesh.AllAreas, navPath) &&
                navPath.status == NavMeshPathStatus.PathComplete);
        Require(reachable, $"{map} did not provide a connected navigation route near spawn.");
        var materials = root.GetComponentsInChildren<MeshRenderer>().SelectMany(renderer => renderer.sharedMaterials)
            .Distinct().Where(m => m.shader != GoldSrcGeometry.SkyBrushShader).ToArray();
        var baked = materials.Where(m => m.GetTexture(GoldSrcGeometry.LightMap) != Texture2D.whiteTexture).ToArray();
        Require(baked.Length > 0 && materials.All(m => m.shader.name == GoldSrcGeometry.GraphName && m.HasProperty("_BspLightScale")),
            $"{map} did not bind BSP lightmaps to the GoldSrc Shader Graph: " +
            string.Join(", ", materials.Where(m => m.shader.name != GoldSrcGeometry.GraphName).Select(m => $"{m.name} ({m.shader.name})")));
        var animated = root.GetComponent<GoldSrcTextureAnimation>();
        if (map == "c1a0")
        {
            Require(animated && animated.Sequences.Count > 0, "BSP animated WAD textures were not registered.");
            var material = animated.Sequences[0].Material;
            var first = material.GetTexture(GoldSrcGeometry.BaseMap);
            float timeout = Time.realtimeSinceStartup + 1.5f;
            do { await Awaitable.NextFrameAsync(); }
            while (material.GetTexture(GoldSrcGeometry.BaseMap) == first && Time.realtimeSinceStartup < timeout);
            Require(material.GetTexture(GoldSrcGeometry.BaseMap) != first, "BSP animated WAD textures never advanced.");
            await CheckReception(root.GetComponent<GoldSrcEntityIO>(), output);
        }
        if (map == "c1a0b")
            Require(materials.Any(m => m.GetFloat("_BspOpacity") < 1 && m.renderQueue == 3000),
                "Translucent BSP glass did not retain its entity opacity.");
        if (map is "c1a0" or "c1a2" or "c1a0b")
            Require(GPhys.Plugin.Instance.SpawnCount > oldSpawns, $"{map} did not dispatch any supported NPCs.");

        var sky = root.GetComponentInChildren<GoldSrcSky>();
        RenderSettings.skybox = null;
        if (map == "c4a1")
            Require(sky && sky.TextureName == bsp.World.Get("skyname"), "Xen did not load its authored skybox.");
        if (map == "c2a2a")
        {
            string name = bsp.World.Get("skyname");
            bool hasFaces = new[] { "bk", "ft", "rt", "lf", "up", "dn" }.All(side =>
                install.GameDirectories.Any(dir => File.Exists(Path.Combine(dir, "gfx", "env", name + side + ".tga"))));
            Require(sky && sky.TextureName == (hasFaces ? name : "desert"), "Missing sky faces did not select the installed fallback.");
        }
        var view = GTPlayer.Instance.Rotation * Quaternion.Euler(3f, 0f, 0f);
        var eye = floor.point + Vector3.up * 1.55f;
        Color32[] lit = Capture(eye, view, Path.Combine(output, map + "-lightmapped.png"));
        if (map == "c1a0")
        {
            foreach (var material in baked) material.SetTexture(GoldSrcGeometry.LightMap, Texture2D.whiteTexture);
            Color32[] unlit = Capture(eye, view, Path.Combine(output, map + "-textures-only.png"));
            int meaningful = lit.Zip(unlit, (a, b) => Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b)).Count(d => d > 30);
            Require(meaningful > lit.Length / 8, "BSP lightmaps did not visibly change the rendered surface colors.");
        }
        if (map == "c2a5a")
        {
            var decals = root.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("BSP decal ", StringComparison.Ordinal));
            Require(decals > 0, "The canyon BSP's authored decals did not project.");
            using var wads = new GoldSrcWads(install.GameDirectories, "decals.wad", bsp.Colours.Texture);
            var blood = wads.Load("{BLOOD1", decal: true);
            Require(blood != null && blood.Mips[0].Where((_, index) => index % 4 == 3).Any(alpha => alpha is > 0 and < 255),
                "A classic decal lost its graded WAD alpha.");
            Capture(GoldSrcBsp.ToWorld(new Vector3(-680, 550, 440)), Quaternion.Euler(12, 150, 0),
                Path.Combine(output, "c2a5a-canyon-sky.png"), sky: false);
            await CheckDynamicProbe(root, eye, output);
        }
        if (map == "c1a0b")
            Capture(GoldSrcBsp.ToWorld(new Vector3(1024, 700, -82)), Quaternion.Euler(3, 127, 0),
                Path.Combine(output, "c1a0b-test-chamber.png"));
        if (map == "c1a0a")
            Capture(GoldSrcBsp.ToWorld(new Vector3(1742, 1740, -77)), Quaternion.identity,
                Path.Combine(output, "c1a0a-glass-doors.png"));
        if (map == "c2a5c")
        {
            var decals = root.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("BSP decal ", StringComparison.Ordinal));
            Require(decals.Any(t => t.name == "BSP decal {CRACK3") && decals.Any(t => t.name == "BSP decal {RUST001"),
                "The Ordinance Storage wall did not load its crack and rust decals.");
            float wall = 800f * GoldSrcBsp.UnitsToMetres;
            var signs = root.GetComponentsInChildren<MeshRenderer>().Where(renderer => renderer.gameObject.name == "func_wall" &&
                renderer.sharedMaterials.Any(material => material.name.Equals("c2a5_sign2", StringComparison.OrdinalIgnoreCase)));
            Require(signs.Any(renderer => renderer.GetComponent<MeshFilter>().sharedMesh.vertices.Any(vertex =>
                Mathf.Abs(renderer.transform.TransformPoint(vertex).x - (wall + .002f)) < .0002f)),
                "The wall sign still shared the depth of its backing brush.");
            Vector3 point = GoldSrcBsp.ToWorld(new Vector3(1100, 250, -279));
            Vector3 target = GoldSrcBsp.ToWorld(new Vector3(800, 260, -197));
            Capture(point, Quaternion.LookRotation(target - point), Path.Combine(output, "c2a5c-storage-decals.png"));
        }
        if (map == "c4a1")
        {
            Capture(eye, Quaternion.Euler(13, 112, 0), Path.Combine(output, "c4a1-xen.png"));
            // the brushes draw it these days, the sky object only does without them.
            var skyParts = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial && r.sharedMaterial.shader == GoldSrcGeometry.SkyBrushShader)
                .Select(r => (Part: r.gameObject, Layer: r.gameObject.layer)).Append((Part: sky.gameObject, Layer: sky.gameObject.layer)).ToArray();
            foreach (var (part, _) in skyParts) part.layer = 30;
            CheckSkySeam(eye, Quaternion.Euler(0, 45, 0), Path.Combine(output, "c4a1-sky-side.png"), true);
            CheckSkySeam(eye, Quaternion.Euler(-45, 0, 0), Path.Combine(output, "c4a1-sky-up.png"), false);
            CheckSkySeam(eye, Quaternion.Euler(45, 0, 0), Path.Combine(output, "c4a1-sky-down.png"), false);
            foreach (var (part, layer) in skyParts) part.layer = layer;
        }
        Debug.Log($"{map}: {colliders.Length} mesh colliders, {tri.indices.Length / 3} nav triangles, "
            + $"{materials.Length} materials, {GPhys.Plugin.Instance.SpawnCount - oldSpawns} NPC dispatches.");
        await room.UnloadFixture(scene);
        Require(!scene.isLoaded && NavMesh.CalculateTriangulation().indices.Length == 0 && PathFinder.Nodes == oldNodes,
            $"{map} left navigation registered after unload.");
    }

    private static async Task CheckEncounterRoute(GameObject root, string map, string output)
    {
        var io = root.GetComponent<GoldSrcEntityIO>();
        var actor = io.Find("big_momma");
        Require(root.GetComponent<GoldSrcBigMamaEncounter>() && actor && actor.BoundNpc is GPhys.Types.Objects.BossNPCs.BigMama,
            $"{map} did not start its Big Mama encounter.");
        var boss = (GPhys.Types.Objects.BossNPCs.BigMama)actor.BoundNpc;
        if (map == "c4a2" && GPhys.Plugin.Instance.BigMamaVisual)
        {
            root.GetComponent<GoldSrcLighting>().Track(boss.gameObject);
            await Until(() => boss.GetComponentsInChildren<SkinnedMeshRenderer>().Any(renderer =>
                renderer.lightProbeUsage == UnityEngine.Rendering.LightProbeUsage.CustomProvided),
                "The installed Big Mama model did not receive BSP lighting.");
            Vector3 point = boss.transform.position + new Vector3(6, 2f, -2.5f);
            var facing = Quaternion.LookRotation(boss.transform.position + Vector3.up * 1.5f - point);
            Capture(point, facing, Path.Combine(output, "c4a2-big-mama.png"));
        }

        float priorScale = Time.timeScale;
        Time.timeScale = 12f;
        boss.WalkSpeed = 15f;
        boss.RunSpeed = 20f;
        try
        {
            var phases = map == "c4a2" ? new[] { 200f, 200f, 200f } : map == "c4a2a" ?
                new[] { 300f, 300f, 300f } : new[] { 250f, 250f, 100f };
            int fight = 0;
            foreach (float authored in phases)
            {
                float health = authored * 1.5f; // sk_bigmomma_health_factor2
                fight++;
                try { await Until(() => !boss.disableThinking && boss.CurrentHealth == health, "stuck", 12f); }
                catch (InvalidOperationException)
                {
                    var node = io.Actors.Where(a => a.Entity.ClassName == "info_bigmomma")
                        .OrderBy(a => Vector3.Distance(a.transform.position, boss.transform.position)).First();
                    throw new InvalidOperationException($"{map} never started fight {fight} at {health} HP. She has {boss.CurrentHealth} HP at {boss.transform.position}, " +
                        $"{Vector3.Distance(node.transform.position, boss.transform.position):0.0} m from {node.Entity.Get("targetname")}, travelling {boss.BspTravelling}, thinking {!boss.disableThinking}.");
                }
                boss.CurrentHealth = 0f;
                boss.BspDamageApplied();
            }
            if (map == "c4a2b")
                await Until(() => actor.Removed && !io.Find("c4a2_wayout"), "Big Mama's finale did not remove the boss and open the escape.");
            else
                await Until(() => !io.Find("web2") && !io.Find("web1a"), $"{map} did not open the web for its outgoing route.");
        }
        finally { Time.timeScale = priorScale; }
    }

    private static async Task CheckReception(GoldSrcEntityIO io, string output)
    {
        async Task CheckPose(string npcName, string pose)
        {
            var npc = io.Find(npcName).BoundNpc;
            var marker = io.Actors.Single(actor => actor.Entity.ClassName == "scripted_sequence" &&
                actor.Entity.Get("m_iszEntity") == npcName && actor.Entity.Get("m_iszIdle") == pose);
            await Until(() => npc && npc.disableThinking &&
                Vector3.Distance(npc.transform.position, marker.transform.position) < .01f &&
                Quaternion.Angle(npc.transform.rotation, marker.transform.rotation) < .1f,
                $"{npcName} did not settle on its authored {pose} marker.");
            if (GPhys.Plugin.Instance.ScientistVisual)
                Require(npc.GetComponentInChildren<Animator>(), $"{npcName}'s installed model has no Animator.");
        }
        await CheckPose("barneyatdesk", "sit1");
        await CheckPose("introroomleaner", "deskidle");
        Require(((GPhys.Types.Objects.Scientist)io.Find("introroomleaner").BoundNpc).AuthoredHead == 1,
            "The reception scientist did not use its BSP body selection.");
        if (GPhys.Plugin.Instance.ScientistVisual)
        {
            Vector3 point = GoldSrcBsp.ToWorld(new Vector3(-145, 112, -155));
            Vector3 target = GoldSrcBsp.ToWorld(new Vector3(-50, 295, -171));
            Capture(point, Quaternion.LookRotation(target - point), Path.Combine(output, "c1a0-reception-poses.png"));
        }
    }

    private static async Task CheckDynamicProbe(GameObject root, Vector3 eye, string output)
    {
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.transform.position = eye;
        sphere.layer = 27;
        sphere.transform.localScale = Vector3.one * .65f;
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        Require(shader, "URP Lit was unavailable for the dynamic lighting comparison.");
        var material = new Material(shader);
        var renderer = sphere.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        root.GetComponent<GoldSrcLighting>().Track(sphere);
        await Until(() => renderer.lightProbeUsage == UnityEngine.Rendering.LightProbeUsage.CustomProvided,
            "The renderer never received a BSP light probe.");
        var probe = root.GetComponent<GoldSrcLighting>().Sample(eye, out int sampledFaces);
        Require(sampledFaces > 0 && probe[0, 0] > .02f, "No usable indirect light was sampled from the BSP lightmaps.");
        var lit = Capture(eye - Vector3.forward * 2f, Quaternion.identity, Path.Combine(output, "c2a5a-dynamic-probes.png"), 1 << 27, false);
        renderer.SetPropertyBlock(null);
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        var without = Capture(eye - Vector3.forward * 2f, Quaternion.identity, Path.Combine(output, "c2a5a-no-dynamic-probes.png"), 1 << 27, false);
        int changed = lit.Zip(without, (a, b) => Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b)).Count(d => d > 20);
        Require(changed > 1000, "The generated probe did not visibly light a URP Lit renderer.");
        Object.Destroy(sphere);
        Object.Destroy(material);
    }

    private static void CheckGlassBlending(Shader shader, string output)
    {
        const int layer = 27;
        var pane = GameObject.CreatePrimitive(PrimitiveType.Quad);
        var background = GameObject.CreatePrimitive(PrimitiveType.Quad);
        pane.layer = background.layer = layer;
        background.transform.position = Vector3.forward * .2f;
        background.transform.localScale = Vector3.one * 2f;
        var glass = new Material(shader);
        var wall = new Material(shader);
        var decal = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        GoldSrcGeometry.ConfigureBrushMaterial(glass, 60, false);
        GoldSrcGeometry.ConfigureBrushMaterial(wall, 255, false);
        glass.SetTexture(GoldSrcGeometry.BaseMap, Texture2D.grayTexture);
        glass.SetTexture(GoldSrcGeometry.LightMap, Texture2D.whiteTexture);
        wall.SetTexture(GoldSrcGeometry.LightMap, Texture2D.whiteTexture);
        pane.GetComponent<Renderer>().sharedMaterial = glass;
        background.GetComponent<Renderer>().sharedMaterial = wall;
        try
        {
            Color32 Pixel(string label, Texture2D texture)
            {
                wall.SetTexture(GoldSrcGeometry.BaseMap, texture);
                return Capture(Vector3.back * 2f, Quaternion.identity, Path.Combine(output, "glass-" + label + ".png"), 1 << layer, false)[360 * 1280 + 640];
            }
            var dark = Pixel("over-black", Texture2D.blackTexture);
            var light = Pixel("over-white", Texture2D.whiteTexture);
            pane.SetActive(false);
            var bare = Pixel("without-glass", Texture2D.whiteTexture);
            Require(light.r - dark.r > 40 && bare.r - light.r > 10,
                $"The bundled glass shader did not blend with the background. Black={dark}, white={light}, no pane={bare}.");
            pane.SetActive(true);
            GoldSrcGeometry.ConfigureBrushMaterial(glass, 255, false, blendAlpha: true);
            glass.SetTexture(GoldSrcGeometry.BaseMap, decal);
            decal.SetPixel(0, 0, Color.clear);
            decal.Apply();
            var edge = Pixel("decal-clear-edge", Texture2D.whiteTexture);
            decal.SetPixel(0, 0, new Color(0, 0, 0, .5f));
            decal.Apply();
            var ink = Pixel("decal-ink", Texture2D.whiteTexture);
            Require(Math.Abs(edge.r - bare.r) < 3 && ink.r < edge.r - 30 && ink.r > 15,
                $"The bundled decal shader lost its graded alpha. Edge={edge}, ink={ink}.");
        }
        finally
        {
            Object.Destroy(pane);
            Object.Destroy(background);
            Object.Destroy(glass);
            Object.Destroy(wall);
            Object.Destroy(decal);
        }
    }

    private static void CheckSkySeam(Vector3 eye, Quaternion view, string path, bool vertical)
    {
        var pixels = Capture(eye, view, path, 1 << 30, false);
        Require(pixels.Any(pixel => pixel.r > 25 || pixel.g > 25 || pixel.b > 25), "Sky rendered black without the builtin skybox shader.");
        var differences = new List<int>();
        for (int i = 40; i < (vertical ? 720 : 1280) - 40; i++)
        {
            Color32 a = vertical ? pixels[i * 1280 + 638] : pixels[358 * 1280 + i];
            Color32 b = vertical ? pixels[i * 1280 + 641] : pixels[361 * 1280 + i];
            differences.Add(Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b));
        }
        Require(differences.Average() < 18, $"{Path.GetFileName(path)} has a visible seam between skybox faces.");
    }

    private static void CaptureLoading(GameObject room, string map, string status, string path)
    {
        var visuals = room.transform.Find("Visuals");
        var sign = visuals.Find("Sign");
        sign.Find("Destination").GetComponent<Text>().text = map;
        sign.Find("Status").GetComponent<Text>().text = status;
        const int layer = 30;
        foreach (var part in visuals.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;
        var eye = room.transform.Find("PlayerSpawn").position + Vector3.up * 2.5f;
        var view = Quaternion.LookRotation(sign.position - eye);
        Capture(eye, view, path, 1 << layer, false);
        foreach (var child in room.GetComponentsInChildren<Collider>()) child.enabled = false;
    }

    private static Color32[] Capture(Vector3 eye, Quaternion view, string path, int culling = 1, bool sky = true)
    {
        var camera = new GameObject("GoldSrc test camera").AddComponent<Camera>();
        camera.enabled = false;
        camera.transform.SetPositionAndRotation(eye, view);
        camera.cullingMask = culling;
        camera.fieldOfView = 67f;
        camera.nearClipPlane = .03f;
        camera.farClipPlane = 500f;
        camera.clearFlags = sky ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        var target = new RenderTexture(1280, 720, 24);
        var previous = RenderTexture.active;
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        File.WriteAllBytes(path, image.EncodeToPNG());
        var pixels = image.GetPixels32();
        RenderTexture.active = previous;
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(camera.gameObject);
        Object.DestroyImmediate(target);
        return pixels;
    }

    private static string Argument(string key)
    {
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, key);
        if (index < 0 || index == args.Length - 1) throw new ArgumentException($"Missing {key}.");
        return args[index + 1];
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
