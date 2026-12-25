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
using GPhys.Types;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Maps.Source;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Choreo = GPhys.Types.Choreo;

public static partial class SourceMapFixture
{
    private const string Key = "SourceMapFixture.Pending";

    public static void BuildHdrShader()
    {
        GoldSrcStereoRegression.ConfigureLoader();
        string[] paths = { SourceHdr.AssetPath, SourceHdr.SurfaceAssetPath, SourceHdr.SkyAssetPath, SourceHdr.DetailAssetPath, "Assets/SourceIntro.shader" };
        foreach (string path in paths)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            Require(shader, path + " was not imported.");
            Require(!ShaderUtil.ShaderHasError(shader), string.Join("\n", ShaderUtil.GetShaderMessages(shader).Select(message => message.message)));
        }
        string output = Path.GetFullPath("SourceMapOutput");
        Directory.CreateDirectory(output);
        var bundle = BuildPipeline.BuildAssetBundles(output, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys-source-hdr", assetNames = paths.Take(4).ToArray() },
            new AssetBundleBuild { assetBundleName = "gphys-source-intro", assetNames = paths.Skip(4).ToArray() }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(bundle, "Could not build the Source HDR shader bundle.");
    }

    public static void Begin()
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
            Verify();
        };
    }

    private static async void Verify()
    {
        try
        {
            if (Environment.GetCommandLineArgs().Contains("-sourceEntities"))
            {
                await VerifyEntityFamilies(FixturePlayer());
                Debug.Log("Source entity families verified.");
                EditorApplication.Exit(0);
                return;
            }
            var entries = SteamSourceMaps.Discover();
            Require(entries.Length > 0, "No local Source 1 maps found.");
            string output = Path.GetFullPath("SourceMapOutput");
            Directory.CreateDirectory(output);
            var modSteam = Path.Combine(output, "fixture-steam");
            var mod = Path.Combine(modSteam, "steamapps", "sourcemods", "fixture-mod");
            Directory.CreateDirectory(Path.Combine(mod, "maps"));
            var map = entries.First(entry => entry.Game.Equals("Half-Life 2", StringComparison.OrdinalIgnoreCase) &&
                Path.GetFileName(entry.Path) == "d1_canals_01.bsp");
            var portal = entries.FirstOrDefault(entry => entry.Game == "Portal" && Path.GetFileName(entry.Path) == "testchmb_a_10.bsp");
            var blackMesa = entries.FirstOrDefault(entry => entry.Game == "Black Mesa" && Path.GetFileName(entry.Path) == "bm_c1a0a.bsp");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(GoldSrcGeometry.GraphPath);
            var surface = AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.SurfaceAssetPath);
            var skyShader = AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.SkyAssetPath);
            Require(shader && shader.isSupported, "The fixture map shader is unavailable.");
            Require(surface && surface.isSupported && skyShader && skyShader.isSupported, "The bundled Source shaders are unavailable.");
            Require(!ShaderUtil.ShaderHasError(surface),
                string.Join("\n", ShaderUtil.GetShaderMessages(surface).Select(message => message.message)));
            if (Environment.GetCommandLineArgs().Contains("-sourceStation"))
            {
                var station = entries.First(entry => entry.Game.Equals("Half-Life 2", StringComparison.OrdinalIgnoreCase) &&
                    Path.GetFileName(entry.Path) == "d1_trainstation_02.bsp");
                await VerifyStation(station, shader, surface, skyShader, output);
                EditorApplication.Exit(0);
                return;
            }
            if (Environment.GetCommandLineArgs().Contains("-sourcePortal"))
            {
                Require(portal?.IsAvailable() == true, "Portal's test chamber was not available.");
                var opening = entries.First(entry => entry.Game == "Portal" && Path.GetFileName(entry.Path) == "testchmb_a_00.bsp");
                await VerifyPortalOpening(opening, shader, surface, skyShader, output);
                await Awaitable.NextFrameAsync();
                await VerifyGameMap(portal, shader, surface, skyShader, output, "portal");
                EditorApplication.Exit(0);
                return;
            }
            if (Environment.GetCommandLineArgs().Contains("-sourceOtherGames"))
                Require(portal?.IsAvailable() == true && blackMesa?.IsAvailable() == true && !File.Exists(blackMesa.Path),
                    "The installed Portal or archived Black Mesa map was not available.");
            File.WriteAllText(Path.Combine(mod, "gameinfo.txt"), "GameInfo { game TestMod }");
            File.Copy(map.Path, Path.Combine(mod, "maps", "mod-test.bsp"), true);
            Require(SteamSourceMaps.Discover(new[] { modSteam }).Any(entry => entry.Game == "TestMod"),
                "Steam sourcemods discovery did not find the fixture.");
            await SourceCollisionFixture.Verify(map.Mounts, shader, surface, skyShader);
            await Awaitable.NextFrameAsync();
            int parsed = 0;
            var audit = Environment.GetCommandLineArgs().Contains("-sourceAudit") ? entries :
                entries.GroupBy(entry => entry.Root).SelectMany(group => group.Take(2)).Append(map).Distinct();
            foreach (var entry in audit)
            {
                try
                {
                    var data = entry.Read();
                    Require(data.Faces.Length > 0 && data.Entities.Length > 0, "Empty BSP tables in " + entry.Path);
                    parsed++;
                }
                catch (Exception failure) { throw new InvalidDataException(entry.Path, failure); }
            }
            Debug.Log($"Source fixture parsed {parsed} installed BSPs.");
            string lab = Path.Combine(Path.GetDirectoryName(map.Path), "d1_eli_01.bsp");
            var labBsp = SourceBsp.Read(lab);
            using (var labGeometry = new SourceGeometry(labBsp, map.Mounts, shader, surface, skyShader))
                SourceGeometryDiagnostic.Compare(lab, labBsp, labGeometry, output);
            labBsp = null;
            await Awaitable.NextFrameAsync();
            var bsp = map.Read();
            using var geometry = new SourceGeometry(bsp, map.Mounts, shader, surface, skyShader);
            SourceGeometryDiagnostic.Compare(map.Path, bsp, geometry, output);
            Require(geometry.TextureCount > 20 && geometry.LightmapCount > 0 && geometry.DisplacementCount > 0 &&
                geometry.PropCount > 0 && geometry.SkyRoot && geometry.Skybox &&
                geometry.SkyRoot.GetComponentInChildren<MeshRenderer>() && !geometry.SkyRoot.GetComponentInChildren<Collider>(),
                $"Incomplete {Path.GetFileName(map.Path)}: textures {geometry.TextureCount}, lightmaps {geometry.LightmapCount}, " +
                $"displacements {geometry.DisplacementCount}, props {geometry.PropCount}, sky {geometry.SkyRoot}, skybox {geometry.Skybox}.");
            var authoredDoor = bsp.Entities.First(entity => entity.Kind == "func_door" && entity.Keys.Get("model").StartsWith("*"));
            var doorBrush = geometry.Brushes[int.Parse(authoredDoor.Keys.Get("model").Substring(1))];
            Require(Vector3.Distance(doorBrush.GetComponent<MeshCollider>().bounds.center, authoredDoor.Position) < 4f,
                "An authored door's local BSP geometry was displaced from its origin.");
            float scale = bsp.SkyCamera.Keys.Number("scale", 16f);
            Require(Vector3.Distance(geometry.SkyRoot.transform.TransformPoint(bsp.SkyCamera.Position), Vector3.zero) < .001f &&
                Mathf.Approximately(geometry.SkyRoot.transform.localScale.x, scale), "3D sky transform has the wrong origin or scale.");
            await VerifySkyAndProbes(bsp, geometry, surface, output, "hl2");
            using (var packed = new SourceContent(bsp.Pak, Array.Empty<string>(), geometry.Own))
            {
                const string probe = "maps/d1_canals_01/c0_-5888_761";
                string hdr = packed.SelectCubemap(probe, bsp.Cubemaps, Vector3.zero, true);
                string ldr = packed.SelectCubemap(probe + ".hdr.vtf", bsp.Cubemaps, Vector3.zero, false);
                Require(hdr.EndsWith(".hdr.vtf", StringComparison.Ordinal) && ldr == "materials/" + probe + ".vtf" &&
                    packed.Cubemap(hdr) && packed.Cubemap(ldr) && packed.Cubemap(hdr) != packed.Cubemap(ldr),
                    "Half-Life 2 did not load the selected packed HDR and LDR cubemaps separately.");
            }

            RenderSettings.skybox = geometry.Skybox;
            var outdoor = bsp.Entities.Where(entity => entity.Kind == "info_player_start" && !bsp.SolidAt(entity.Origin))
                .OrderByDescending(entity => entity.Position.y).Take(3).ToArray();
            float far = geometry.SkyDistance + outdoor.Max(entity => entity.Position.magnitude) + 50f;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"), Mathf.Max(420f, far), skybox: true);
            int visibleSky = 0;
            foreach (var spawn in outdoor)
            {
                foreach (float elevation in new[] { 1.5f, 3.2f })
                    foreach (int yaw in new[] { 0, 90, 180, 270 })
                    {
                        Vector3 point = spawn.Position + Vector3.up * elevation;
                        var rotation = Quaternion.Euler(elevation > 2f ? -6f : 0f, yaw, 0);
                        frames.Capture(point, rotation);
                        byte[] withSky = frames.Pixels.ToArray();
                        geometry.SkyRoot.SetActive(false);
                        frames.Capture(point, rotation);
                        geometry.SkyRoot.SetActive(true);
                        int changed = withSky.Zip(frames.Pixels, (before, after) => Math.Abs(before - after) > 12).Count(value => value);
                        visibleSky = Math.Max(visibleSky, changed);
                    }
            }
            Require(visibleSky > 3000, $"3D skybox was not visibly contributing to the rendered view ({visibleSky} changed channels).");
            Debug.Log($"Source fixture verified 3D sky render contribution in {visibleSky} color channels.");

            var io = geometry.Root.AddComponent<SourceEntityIO>();
            io.Bind(bsp, geometry);
            var doorObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            doorObject.transform.SetParent(geometry.Root.transform, false);
            doorObject.transform.position = Vector3.up * 50f;
            var fixture = SourceBsp.ReadEntities(
                "{ \"classname\" \"logic_relay\" \"targetname\" \"relay\" \"OnTrigger\" \"door,Open,,0,1\" \"OnTrigger\" \"counter,Add,2,0,-1\" }" +
                "{ \"classname\" \"func_door\" \"targetname\" \"door\" \"speed\" \"600\" \"movedistance\" \"80\" \"OnFullyOpen\" \"counter,Add,3,0.1,1\" }" +
                "{ \"classname\" \"math_counter\" \"targetname\" \"counter\" }" +
                "{ \"classname\" \"trigger_once\" \"targetname\" \"touch\" \"OnTrigger\" \"relay,Trigger,,0,-1\" }");
            var door = io.Add(fixture[1], doorObject);
            foreach (var entity in fixture.Where((_, index) => index is 0 or 2)) io.Add(entity);
            var triggerObject = new GameObject("Trigger fixture");
            triggerObject.transform.SetParent(geometry.Root.transform, false);
            triggerObject.transform.position = Vector3.up * 40f;
            var volume = triggerObject.AddComponent<BoxCollider>();
            volume.isTrigger = true;
            io.Add(fixture[3], triggerObject);
            var player = new GameObject("Player fixture");
            player.transform.position = triggerObject.transform.position;
            var capsule = player.AddComponent<CapsuleCollider>();
            Physics.SyncTransforms();
            io.PollPlayer(capsule);
            io.PollPlayer(capsule);
            Require(door.Open && io.Find("counter").Value == 2f, "Repeated outputs or trigger I/O did not reach their targets.");
            for (int i = 0; i < 40 && io.Find("counter").Value < 5f; i++)
            {
                await Awaitable.NextFrameAsync();
                await System.Threading.Tasks.Task.Delay(12);
            }
            Require(io.Find("counter").Value == 5f && doorObject.transform.localPosition.x > 1f,
                "Door movement or delayed completion output did not finish.");
            io.Input(io.Find("relay"), "Trigger", "", doorObject);
            Require(io.Find("counter").Value == 7f, "Output fire count did not limit the one-shot connection.");
            UnityEngine.Object.Destroy(doorObject);

            Physics.SyncTransforms();
            var navSettings = NavMesh.GetSettingsByID(0);
            navSettings.overrideVoxelSize = true;
            navSettings.voxelSize = .12f;
            using var nav = await PathFinder.BakeRuntimeMapAsync(geometry.Root.transform, navSettings, Array.Empty<BoxCollider>(), SourceCollision.Navigation);
            var triangulation = NavMesh.CalculateTriangulation();
            Require(triangulation.indices.Length > 0, "The installed Source map did not bake a NavMesh.");
            SourceNavigation.Install(nav, bsp, geometry.Root.transform);
            var placedAir = bsp.Entities.Where(e => e.Kind is "info_node_air" or "info_node_air_hint")
                .Select(e => e.Position).ToArray();
            var air = PathFinder.GetNodesOfType(PathFinder.PathNode.NodeType.Air).Select(n => n.Position).ToArray();
            var ground = PathFinder.GetNodesOfType(PathFinder.PathNode.NodeType.Ground).ToArray();
            Require(placedAir.Length > 0 && air.SequenceEqual(placedAir), "authored air navigation was lost or shifted");
            Require(ground.Length > 1 && ground.All(n => NavMesh.SamplePosition(n.Position, out _, .1f, NavMesh.AllAreas)),
                "map ground nodes missed the baked mesh");
            Debug.Log($"Source navigation verified: {ground.Length} grounded nodes, {air.Length} exact authored air nodes.");
            var actor = bsp.Entities.FirstOrDefault(entity => entity.Kind == "info_player_start" &&
                NavMesh.SamplePosition(entity.Position, out _, 3f, NavMesh.AllAreas));
            Require(actor != null, "No authored player start reached the runtime NavMesh.");
            Require(io.Find("start_item") == null, "Canals starting items appeared before their template spawned.");
            io.StartMap();
            var suitActor = io.Actors.SingleOrDefault(candidate => candidate.Entity.Kind == "item_suit" && !candidate.TemplateOnly && !candidate.Removed);
            var startingSuit = suitActor?.Object ? suitActor.Object.GetComponents<SphereCollider>().SingleOrDefault(collider => collider.isTrigger) : null;
            Require(startingSuit && startingSuit.GetComponents<Rigidbody>().Length <= 1 &&
                (!startingSuit.attachedRigidbody || startingSuit.attachedRigidbody.isKinematic),
                "Canals startup did not spawn a collectible HEV suit trigger from its template.");
            GameBindings.PlayerHasSuit = false;
            player.transform.position = startingSuit.transform.TransformPoint(startingSuit.center) + Vector3.right * .1f;
            Physics.SyncTransforms();
            Require(Physics.ComputePenetration(startingSuit, startingSuit.transform.position, startingSuit.transform.rotation,
                capsule, player.transform.position, player.transform.rotation, out _, out _),
                "The fixture player did not overlap the freshly spawned HEV suit.");
            io.PollPlayer(capsule);
            Require(GameBindings.PlayerHasSuit, "The HEV suit spawned at startup could not be collected.");
            Debug.Log("Canals startup completed and the spawned HEV suit was collected.");
            int displacementCount = geometry.DisplacementCount, propCount = geometry.PropCount, lightmapCount = geometry.LightmapCount;
            var construct = entries.FirstOrDefault(entry => Path.GetFileName(entry.Path) == "gm_construct.bsp");
            if (construct != null)
            {
                nav.Dispose();
                geometry.Dispose();
                await Awaitable.NextFrameAsync();
                var construction = construct.Read();
                using var sandbox = new SourceGeometry(construction, construct.Mounts, shader, surface, skyShader);
                Require(sandbox.LightmapCount > 0 && sandbox.TextureCount > 15 && sandbox.Skybox, "Garry's Mod preview could not mount its map assets.");
                Require(sandbox.StitchedTerrainVertices > 0, "Garry's Mod did not stitch any of its mixed-resolution terrain edges.");
                await VerifySkyAndProbes(construction, sandbox, surface, output, "gm-construct");
                RenderSettings.skybox = sandbox.Skybox;
                var start = construction.Entities.First(entity => entity.Kind == "info_player_start" && !construction.SolidAt(entity.Origin));
                VerifySkyDepth(sandbox, start.Position + Vector3.up * 1.35f, output);
                using var preview = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "sandbox"),
                    Mathf.Max(420f, sandbox.SkyDistance + start.Position.magnitude + 50f), skybox: true);
                foreach (int yaw in new[] { 0, 60, 120, 180, 240, 300 })
                    preview.Capture(start.Position + Vector3.up * 1.35f, Quaternion.Euler(0f, yaw, 0f));
                var baked = sandbox.Root.GetComponentsInChildren<MeshRenderer>().SelectMany(renderer => renderer.sharedMaterials)
                    .Distinct().Where(material => material.shader == surface &&
                        material.GetTexture(GoldSrcGeometry.LightMap) is Texture2D { width: > 1 }).ToArray();
                Require(construction.HasHdrLighting && baked.Length > 0, "Garry's Mod must use its HDR lightmaps.");
                var terrain = baked.Where(material => material.IsKeywordEnabled("_SOURCE_TERRAIN")).ToArray();
                var directional = baked.Where(material => material.IsKeywordEnabled("_SOURCE_BUMP")).ToArray();
                var world = sandbox.Root.transform.Find("World geometry");
                var playerStart = SourcePlayerSpawn.Find(construction, sandbox.Root.transform);
                // terrain and brushes are separate colliders on the same object, the floor is whichever comes first.
                float floor = world.GetComponents<Collider>().Min(shape =>
                    shape.Raycast(new Ray(playerStart.Position, Vector3.down), out var ground, 4f) ? ground.distance : float.PositiveInfinity);
                Require(Mathf.Abs(floor - SourcePlayerSpawn.Lift) < .02f,
                    "gm_construct did not place the player three Unity units above the open floor.");
                Require(terrain.Any(material => material.GetTexture("_LayerMap") && material.GetTexture("_BlendMask")) &&
                    world.GetComponent<MeshFilter>().sharedMesh.colors32.Any(color => color.a is > 0 and < 255),
                    "WorldVertexTransition did not load its authored blend texture and displacement alpha.");
                VerifyAtlasPadding(world.GetComponent<MeshRenderer>());
                Require(sandbox.BumpChartCount > 0 && directional.Any(material =>
                    material.GetTexture("_BumpLight1") != material.GetTexture("_BumpLight2") &&
                    material.GetTexture("_BumpLight2") != material.GetTexture("_BumpLight3")),
                    "Baked bump charts did not get separate directional lightmap textures.");
                Require(sandbox.CubemapCount > 0 && construction.Cubemaps.Length > 0 &&
                    baked.Any(material => material.IsKeywordEnabled("_SOURCE_REFLECTION") &&
                        material.GetTexture("_Environment") is Cubemap { format: TextureFormat.RGBAHalf }),
                    "Packed HDR cubemaps did not reach reflective materials.");
                Require(baked.Any(material => material.name.Contains("plasterwall022c", StringComparison.OrdinalIgnoreCase) &&
                    material.IsKeywordEnabled("_SOURCE_REFLECTION") && Mathf.Approximately(material.GetVector("_EnvResponse").x, 1f)),
                    "Garry's Mod plaster did not apply its authored reflection contrast.");
                var unpacked = SourceGeometry.DecodeLight(new byte[] { 128, 64, 32, 2 }, 0);
                var negative = SourceGeometry.DecodeLight(new byte[] { 128, 64, 32, 255 }, 0);
                Require(Mathf.Approximately(unpacked.r, 512f / 255f) && Mathf.Approximately(negative.r, 64f / 255f),
                    "HDR light samples must preserve highlights above one and decode signed exponents.");
                var hdrShader = AssetDatabase.LoadAssetAtPath<Shader>(SourceHdr.AssetPath);
                Require(hdrShader && !ShaderUtil.ShaderHasError(hdrShader), "The HDR shader failed to import.");
                var camera = preview.CaptureCamera;
                camera.allowHDR = true;
                camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                var angle = Quaternion.Euler(0f, 240f, 0f);
                var viewpoint = start.Position + Vector3.up * 1.35f;
                preview.Capture(viewpoint, angle);
                var withoutHdr = preview.Pixels.ToArray();
                var tone = sandbox.Root.AddComponent<SourceEntityIO>();
                var controller = tone.Add(SourceBsp.ReadEntities("{ \"classname\" \"env_tonemap_controller\" }")[0]);
                tone.Input(controller, "SetAutoExposureMin", "2", null);
                tone.Input(controller, "SetAutoExposureMax", "2", null);
                tone.Input(controller, "SetBloomScale", "0.5", null);
                for (int i = 0; i < 45; i++) tone.ToneMap.Update(i * .1f, .1f);
                Require(Mathf.Abs(tone.ToneMap.Exposure - 2f) < .01f && Mathf.Abs(tone.ToneMap.Bloom - .5f) < .001f,
                    "Map I/O did not apply HDR exposure bounds and bloom.");
                tone.Input(controller, "BlendTonemapScale", "3 1", null);
                tone.ToneMap.Update(Time.unscaledTime + .5f, .1f);
                Require(Mathf.Abs(tone.ToneMap.Exposure - 2.5f) < .025f, "The scripted blend did not interpolate.");
                var mapIo = sandbox.Root.AddComponent<SourceEntityIO>();
                mapIo.Bind(construction, sandbox);
                mapIo.StartMap();
                var fog = mapIo.Add(construction.Entities.First(entity => entity.Kind == "env_fog_controller" && entity.Keys.HasFlag(1)));
                var fogBefore = baked[0].GetVector("_SourceFog");
                Require(Mathf.Approximately(fogBefore.x, fog.Entity.Keys.Number("fogstart") * SourceBsp.Units) &&
                    Mathf.Approximately(fogBefore.y, fog.Entity.Keys.Number("fogend") * SourceBsp.Units) && fogBefore.z > 0,
                    "The master fog controller did not set its authored distances and density.");
                mapIo.Input(fog, "SetStartDist", "0", null);
                mapIo.Input(fog, "SetEndDist", "1200", null);
                preview.Capture(viewpoint, angle);
                int fogChanged = withoutHdr.Zip(preview.Pixels, (a, b) => Math.Abs(a - b) > 8).Count(value => value);
                Require(fogChanged > 1000, $"Source fog did not affect the rendered world ({fogChanged} channels).");
                mapIo.Input(fog, "SetStartDist", fog.Entity.Keys.Get("fogstart"), null);
                mapIo.Input(fog, "SetEndDist", fog.Entity.Keys.Get("fogend"), null);
                Require(Mathf.Approximately(mapIo.ToneMap.Minimum, .7f) && Mathf.Approximately(mapIo.ToneMap.Maximum, 1.8f) &&
                    Mathf.Approximately(mapIo.ToneMap.Bloom, .3f), "gm_construct's logic_auto did not configure its HDR controller.");
                var sun = mapIo.Find("sun_light");
                Require(sun != null, "Missing gm_construct's authored sunlight style.");
                int revision = sandbox.LightRevision;
                mapIo.Input(sun, "TurnOff", "", null);
                preview.Capture(viewpoint, angle);
                double withoutSun = LowerHalfBrightness(preview.Pixels);
                mapIo.Input(sun, "TurnOn", "", null);
                preview.Capture(viewpoint, angle);
                double withSun = LowerHalfBrightness(preview.Pixels);
                Require(sandbox.LightRevision == revision + 2 && withSun > withoutSun * 1.25,
                    $"Baked sunlight style did not update the rendered foreground ({withoutSun:F1} vs {withSun:F1}).");
                Debug.Log($"gm_construct baked sunlight verified: {withoutSun:F1} off, {withSun:F1} on.");
                var hdr = sandbox.Root.AddComponent<SourceHdr>();
                mapIo.ToneMap.Initialize(1.8f);
                hdr.Activate(hdrShader, mapIo.ToneMap, camera);
                preview.Capture(viewpoint, angle);
                int changed = withoutHdr.Zip(preview.Pixels, (a, b) => Math.Abs(a - b) > 4).Count(value => value);
                Require(changed > 3000, $"Enqueued HDR pass did not affect the camera ({changed} changed channels).");
                mapIo.ToneMap.Apply("settonemapscale", "0");
                for (int i = 0; i < 95; i++)
                {
                    camera.Render();
                    await Awaitable.NextFrameAsync();
                    await System.Threading.Tasks.Task.Delay(12);
                }
                Require(mapIo.ToneMap.Automatic && mapIo.ToneMap.MeterSamples > 0,
                    $"GPU metering did not adapt exposure ({mapIo.ToneMap.Exposure:F2}).");
                preview.Capture(viewpoint, angle);
                RequireNoShaderFallback(preview.Pixels, "gm_construct terrain");
                File.Copy(Path.Combine(output, "sandbox", "0011.jpg"), Path.Combine(output, "gm-construct-shader-verified.jpg"), true);
                Debug.Log($"Source HDR verified in gm_construct: baked scale 1, {changed} changed channels, " +
                    $"automatic exposure {mapIo.ToneMap.Exposure:F2}, foreground {LowerHalfBrightness(preview.Pixels):F1}/255.");
                VerifyWater(sandbox, output);
                VerifyStereoWater(surface, output);
                Require(!ShaderUtil.ShaderHasError(surface), string.Join("\n", ShaderUtil.GetShaderMessages(surface).Select(message => message.message)));
                Debug.Log($"Source surfaces verified: {sandbox.BumpChartCount} directional charts, {sandbox.CubemapCount} cubemaps, " +
                    $"{fogChanged} fogged channels, {terrain.Length} terrain materials and {sandbox.WaterSurfaceCount} water faces.");
            }
            await Awaitable.NextFrameAsync();
            if (portal != null) await VerifyGameMap(portal, shader, surface, skyShader, output, "portal");
            await Awaitable.NextFrameAsync();
            if (blackMesa != null) await VerifyGameMap(blackMesa, shader, surface, skyShader, output, "black-mesa");
            Debug.Log($"Source fixture passed with mounted materials, {displacementCount} displacements, " +
                $"{propCount} prop models, {lightmapCount} lightmap pages, 2D/3D sky, navmesh and entity I/O.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static double LowerHalfBrightness(byte[] rgb)
    {
        long sum = 0;
        for (int i = 0; i < rgb.Length / 2; i++) sum += rgb[i];
        return (double)sum / (rgb.Length / 2);
    }

    private static async Awaitable VerifyStation(SteamSourceMaps.Entry map, Shader fallback, Shader surface, Shader sky, string output)
    {
        var bsp = map.Read();
        using var geometry = new SourceGeometry(bsp, map.Mounts, fallback, surface, sky);
        SourceGeometryDiagnostic.Compare(map.Path, bsp, geometry, output);
        var rays = geometry.Root.GetComponentsInChildren<MeshRenderer>()
            .Where(renderer => renderer.name.StartsWith("vol_light", StringComparison.OrdinalIgnoreCase)).ToArray();
        Require(rays.Length > 0 && rays.SelectMany(renderer => renderer.sharedMaterials)
            .Any(material => material.GetFloat("_SrcBlend") == (float)BlendMode.One &&
                material.GetFloat("_DstBlend") == (float)BlendMode.One && material.GetFloat("_ZWrite") == 0 &&
                material.GetFloat("_SourceTwoTextures") > .5f && material.GetVector("_SourceTextureScroll").sqrMagnitude > 0f),
            "The installed train station's light shafts did not import their additive dust material.");

        const string file = "scenes/trainyard/cop_cupcop.vcd";
        var scene = geometry.LoadScene(file);
        Require(scene != null && Mathf.Abs(scene.Duration - 4.04f) < .1f &&
            scene.Events.Any(evt => evt.Type == SourceScene.EventType.FireTrigger) &&
            scene.Events.Any(evt => evt.Type == SourceScene.EventType.Speak && evt.Parameter.Contains("PickUpTheCan", StringComparison.OrdinalIgnoreCase)),
            "The installed can scene did not decode its authored triggers and speech.");
        var longScene = geometry.LoadScene("scenes/Breencast/instinct.vcd");
        Require(longScene != null && longScene.Events.Count(evt => evt.Type == SourceScene.EventType.Speak) >= 20,
            "The long compressed Breencast scene did not restore all dialogue.");
        Require(geometry.LoadSound("NPC_MetroPolice.Cupcop.PickUpTheCan"), "The train-station sound script did not resolve its original WAV.");

        var io = geometry.Root.AddComponent<SourceEntityIO>();
        var registered = new System.Collections.Generic.HashSet<Rigidbody>();
        io.RegisterPhysicsObject = body => registered.Add(body);
        io.Bind(bsp, geometry);
        var decals = geometry.Root.GetComponentsInChildren<MeshFilter>()
            .Where(filter => filter.name.StartsWith("BSP decal ", StringComparison.Ordinal)).ToArray();
        Require(decals.Length > 0 && decals.All(d => d.sharedMesh.vertexCount >= 3 &&
            d.sharedMesh.uv2.Length == d.sharedMesh.vertexCount && d.GetComponent<MeshRenderer>().sharedMaterial),
            "Station decals did not clip to lightmapped surfaces.");
        Debug.Log($"Source station decals verified: {decals.Length} projected surfaces.");
        var spot = io.Actors.FirstOrDefault(a => a.Spotlight && a.Entity.HasFlag(1) && a.Entity.HasFlag(2));
        Require(spot != null && !spot.Spotlight.End && spot.Spotlight.gameObject.activeSelf,
            "Station spotlight lost start-on or no-light flags.");
        var beam = spot.Spotlight.GetComponent<LineRenderer>();
        Require(beam && beam.enabled && beam.sharedMaterial && beam.endWidth > 0 &&
            beam.positionCount > 8 && Vector3.Distance(beam.GetPosition(0), beam.GetPosition(beam.positionCount - 1)) <= spot.Spotlight.Length + .001f,
            "Station spotlight lost beam material or range.");
        foreach (var lamp in io.Actors.Where(a => a.Spotlight && a.Spotlight.gameObject.activeSelf && a.Object.transform.parent == io.transform))
        {
            lamp.Entity.Keys.TryGetVector("angles", out var aim);
            aim *= Mathf.Deg2Rad;
            var authored = SourceBsp.Direction(new Vector3(Mathf.Cos(aim.x) * Mathf.Cos(aim.y), Mathf.Cos(aim.x) * Mathf.Sin(aim.y), -Mathf.Sin(aim.x)));
            var shaft = lamp.Spotlight.GetComponent<LineRenderer>();
            Require(Vector3.Angle(shaft.GetPosition(shaft.positionCount - 1) - shaft.GetPosition(0), authored) < .5f, "A station light shaft points the wrong way.");
        }
        io.Input(spot, "LightOff", "", spot.Object);
        Require(!beam.gameObject.activeSelf, "LightOff left a station beam visible.");
        io.Input(spot, "LightOn", "", spot.Object);
        Require(beam.enabled && beam.gameObject.activeSelf, "LightOn lost the beam.");
        var glow = io.Find("soda_machine_1_sprite");
        var sprite = glow?.Sprite?.Renderer;
        Require(sprite && sprite.enabled && glow.Sprite.Texture && sprite.GetComponent<GPhys.Types.Billboard>() &&
            sprite.GetComponent<MeshFilter>().sharedMesh.vertexCount == 4, "Station glow sprite missing.");
        float originalSize = sprite.transform.localScale.x;
        io.Input(glow, "Hide", "", glow.Object);
        Require(!sprite.enabled, "Hide left the glow visible.");
        io.Input(glow, "Show", "", glow.Object);
        io.Input(glow, "SetScale", ".1", glow.Object);
        Require(sprite.enabled && originalSize > 0 && Mathf.Approximately(sprite.transform.localScale.x, originalSize * 2),
            "Show or SetScale ignored the glow sprite.");
        var cable = io.Actors.FirstOrDefault(a => a.Cable && a.Cable.EndPoint && a.Cable.LockEndPoint);
        Require(cable != null, "Station cables missing.");
        var end = io.Find(cable.Entity.Keys.Get("NextKey"));
        var rope = cable.Cable;
        Require(end != null && rope.EndPoint == end.Object.transform && rope.GetComponent<LineRenderer>() &&
            Mathf.Approximately(rope.RopeLength, Mathf.Max(.01f, Vector3.Distance(rope.StartPoint.position, rope.EndPoint.position) +
                (cable.Entity.Keys.Number("Slack") - 100f) * SourceBsp.Units)), "Cable lost target or slack.");
        // no gusts, uneven frames. a cable nobody touches has to hang still from the first frame.
        foreach (var hung in io.Actors.Where(a => a.Cable && a.Cable.LockEndPoint).Select(a => a.Cable))
        {
            var drawn = hung.GetComponent<LineRenderer>();
            bool gusts = hung.Gusts;
            hung.Gusts = false;
            // some of the tests before this drag anchors around, so give it a moment to catch up.
            for (int i = 0; i < 100; i++) hung.Advance(.1f);
            var before = new Vector3[drawn.positionCount];
            var after = new Vector3[drawn.positionCount];
            drawn.GetPositions(before);
            float sway = 0f;
            for (int i = 0; i < 200; i++)
            {
                hung.Advance(i % 7 == 0 ? .05f : i % 3 == 0 ? 1f / 45f : 1f / 144f);
                drawn.GetPositions(after);
                for (int j = 0; j < after.Length; j++) sway = Mathf.Max(sway, Vector3.Distance(before[j], after[j]));
            }
            hung.Gusts = gusts;
            Require(sway < .02f, $"{hung.transform.parent.name} swings {sway * 100f:0.0} cm with nothing touching it: length {hung.RopeLength:0.00}, slack {hung.Slack:0.00}, " +
                $"ends {hung.StartPoint.position} {hung.EndPoint.position}, locks {hung.LockStartPoint} {hung.LockEndPoint}, collides {hung.Collide}");
        }
        io.Input(end, "Break", "", end.Object);
        Require(!rope.LockEndPoint && (!end.Cable || !end.Cable.LockStartPoint), "Break left a cable attached.");
        Debug.Log("Source station visuals verified: glow mesh, visibility, scale, cable endpoints, slack and break.");
        var canTemplate = io.Find("soda_can_1_template");
        Require(canTemplate != null && io.Find("soda_can_1") == null, "The can template was instantiated before ForceSpawn.");
        io.Input(canTemplate, "ForceSpawn", "", canTemplate.Object);
        var spawnedCan = io.Find("soda_can_1&0001")?.Object.GetComponent<Rigidbody>();
        Require(spawnedCan && registered.Contains(spawnedCan),
            "The can template did not spawn a usable physics prop with a unique name.");
        int layer = LayerMask.NameToLayer("Gorilla Trigger");
        var triggerObjects = geometry.Brushes.Values.Where(brush => brush.name.StartsWith("trigger_", StringComparison.Ordinal)).ToArray();
        var badTriggers = triggerObjects.Where(brush => brush.layer != layer || !brush.GetComponents<Collider>().All(collider => collider.isTrigger))
            .Select(brush => $"{brush.name}(layer {brush.layer}, colliders {string.Join(",", brush.GetComponents<Collider>().Select(c => c.GetType().Name + (c.isTrigger ? "t" : "")))})").ToArray();
        Require(layer >= 0 && triggerObjects.Length > 40 && badTriggers.Length == 0,
            "An authored train-station trigger did not use Gorilla Trigger: " + string.Join("; ", badTriggers.Take(8)));

        var entities = SourceBsp.ReadEntities(
            "{ \"classname\" \"math_counter\" \"targetname\" \"fixture_counter\" }" +
            "{ \"classname\" \"filter_activator_class\" \"targetname\" \"fixture_only_player\" \"filterclass\" \"player\" }" +
            "{ \"classname\" \"trigger_once\" \"spawnflags\" \"1\" \"filtername\" \"fixture_only_player\" \"OnTrigger\" \"fixture_counter,Add,1,0,-1\" }" +
            "{ \"classname\" \"npc_zombie\" \"targetname\" \"fixture_npc\" \"spawnflags\" \"16777347\" }" +
            "{ \"classname\" \"scripted_sequence\" \"targetname\" \"fixture_move\" \"m_iszEntity\" \"fixture_npc\" \"origin\" \"0 0 4096\" " +
            "\"angles\" \"0 180 0\" \"m_fMoveTo\" \"4\" \"OnBeginSequence\" \"fixture_counter,Add,2,0,-1\" " +
            "\"OnPostIdleEndSequence\" \"fixture_counter,Add,4,0,-1\" }" +
            "{ \"classname\" \"logic_choreographed_scene\" \"SceneFile\" \"" + file + "\" " +
            "\"OnStart\" \"fixture_counter,Add,8,0,-1\" \"OnTrigger1\" \"fixture_counter,Add,32,0,-1\" " +
            "\"OnCompletion\" \"fixture_counter,Add,16,0,-1\" }");
        var counter = io.Add(entities[0]);
        io.Add(entities[1]);
        var volume = new GameObject("Compound trigger fixture");
        volume.transform.SetParent(geometry.Root.transform);
        volume.transform.position = Vector3.up * 200;
        volume.AddComponent<BoxCollider>().center = -Vector3.right * 2f;
        volume.AddComponent<BoxCollider>().center = Vector3.right * 2f;
        var trigger = io.Add(entities[2], volume);
        var player = new GameObject("Fixture player");
        player.transform.SetParent(geometry.Root.transform);
        player.AddComponent<AudioListener>();
        player.transform.position = volume.transform.position;
        var playerCollider = player.AddComponent<CapsuleCollider>();
        Physics.SyncTransforms();
        io.PollPlayer(playerCollider);
        Require(counter.Value == 0, "A compound trigger fired in the space between its volumes.");
        player.transform.position += Vector3.right * 2f;
        Physics.SyncTransforms();
        io.PollPlayer(playerCollider);
        Require(counter.Value == 1f && !trigger.Enabled, "The second trigger hull failed to fire its filtered player output.");

        var pickupEntities = SourceBsp.ReadEntities(
            "{ \"classname\" \"math_counter\" \"targetname\" \"pickup_counter\" }" +
            "{ \"classname\" \"item_suit\" \"OnPlayerTouch\" \"pickup_counter,Add,1,0,-1\" }");
        var pickupCounter = io.Add(pickupEntities[0]);
        var pickup = io.Add(pickupEntities[1]);
        pickup.Object.transform.position = player.transform.position + Vector3.right * 4f;
        GameBindings.PlayerHasSuit = false;
        player.transform.position = pickup.Object.transform.position;
        Physics.SyncTransforms();
        io.PollPlayer(playerCollider);
        Require(pickup.Removed && GameBindings.PlayerHasSuit && pickupCounter.Value == 1f,
            "The Source item_suit did not equip the player and fire its output on contact.");

        io.CreateNpc = entity =>
        {
            var obj = new GameObject("Fixture scripted NPC");
            obj.transform.SetParent(geometry.Root.transform);
            return obj.AddComponent<GPhys.Abstracts.GNPC>();
        };
        var npc = io.Add(entities[3]);
        io.Input(npc, "Spawn", "", player);
        Require(npc.Npc.SourceMapBlocksThinking && (ulong)npc.Npc.SpawnFlags == 16777347u,
            "The NPC did not honor its wait flags or preserve the full spawn mask.");
        npc.WaitForSight = false;
        var script = io.Add(entities[4]);
        io.Input(script, "BeginSequence", "", player);
        await Awaitable.WaitForSecondsAsync(.4f);
        Require(counter.Value == 7f && !npc.Npc.SourceMapBlocksThinking &&
            Vector3.Distance(npc.Npc.transform.position, script.Object.transform.position) < .001f &&
            Quaternion.Angle(npc.Npc.transform.rotation, script.Object.transform.rotation) < .1f,
            "Scripted sequence did not reach its marker, fire ordered outputs and release the NPC.");

        var choreography = io.Add(entities[5]);
        io.Input(choreography, "Start", "", player);
        await Awaitable.WaitForSecondsAsync(.35f);
        Require(counter.Value == 47f, "Choreography did not fire its authored timed trigger through entity I/O.");
        io.Input(choreography, "Pause", "", player);
        await Awaitable.WaitForSecondsAsync(.2f);
        io.Input(choreography, "Resume", "", player);
        await Awaitable.WaitForSecondsAsync(4.3f);
        Require(counter.Value == 63f, "Choreography did not fire its completion output after resuming.");
        VerifyChoreoFlex(geometry);
        await VerifyNpcMapAi(io, geometry, player, playerCollider);
        VerifyNodeLinks(player);
        VerifyEnemyFinders(player);
        VerifyAiSounds(player);
        VerifyLogicNavigation(player);
        VerifyEnemyFilters(player);
        VerifyCombineBallFilters();
        VerifyAntlionPoints(player);
        VerifyDarknessLights(player);
        VerifyHelicopterZones(player);
        await VerifyEntityFamilies(player);
        VerifyLadderDismounts(geometry.Root.transform);

        RenderSettings.skybox = geometry.Skybox;
        var directory = Path.Combine(output, "train-station");
        using var frames = new GoldSrcCampaignVideo.Frames(directory, Mathf.Max(420f, geometry.SkyDistance + 250), skybox: true);
        var start = bsp.Entities.First(entity => entity.Kind == "info_player_start" && !bsp.SolidAt(entity.Origin));
        frames.Capture(start.Position + Vector3.up * 1.3f, start.Keys.Rotation);
        float Black() => Enumerable.Range(0, frames.Pixels.Length / 3).Count(i => frames.Pixels[i * 3] + frames.Pixels[i * 3 + 1] + frames.Pixels[i * 3 + 2] == 0) * 3f / frames.Pixels.Length;
        float firstBlack = Black();
        if (firstBlack > .05f)
        {
            // seen now and then with two unitys running: the very first draw loses its reflective walls, the next one has them.
            Debug.LogWarning($"Start room: the first draw was {firstBlack:P0} black.");
            frames.Capture(start.Position + Vector3.up * 1.3f, start.Keys.Rotation);
        }
        Require(Black() < .05f, $"the start room stays {Black():P0} black");
        var lit = frames.Pixels.ToArray();
        // props leave their ambient cube behind on the gpu. brushes have a lightmap and must not care what got drawn first.
        Shader.SetGlobalFloat("_SourceProbeWeight", 1f);
        Shader.SetGlobalVectorArray("_SourceAmbientCube", new Vector4[6]);
        frames.Capture(start.Position + Vector3.up * 1.3f, start.Keys.Rotation);
        Shader.SetGlobalFloat("_SourceProbeWeight", 0f);
        int stolen = 0;
        for (int i = 0; i < lit.Length; i += 3)
            if (lit[i] + lit[i + 1] + lit[i + 2] > 24 && frames.Pixels[i] + frames.Pixels[i + 1] + frames.Pixels[i + 2] < 6) stolen++;
        Debug.Log($"Start room: {lit.Average(value => value):0.0} mean brightness, {stolen} pixels lost their lightmap to a prop.");
        Require(lit.Average(value => value) > 8f, "the start room is black");
        Require(stolen < lit.Length / 3 / 100, $"{stolen} brush pixels took a prop's lighting instead of their lightmap");
        var stationRays = rays.Where(renderer => renderer.transform.parent == geometry.Root.transform)
            .OrderByDescending(renderer => renderer.bounds.size.sqrMagnitude).Take(3).ToArray();
        foreach (var ray in stationRays)
        {
            Vector3 at = ray.bounds.center;
            foreach (var offset in new[] { new Vector3(5, -3, 4), new Vector3(-5, -3, -4) })
            {
                if (bsp.SolidAt(SourceBsp.Direction(at + offset) / SourceBsp.Units)) continue;
                frames.Capture(at + offset, Quaternion.LookRotation(-offset));
            }
        }
        Debug.Log($"Half-Life 2 train station verified with {rays.Length} additive shaft renderers, " +
            $"{triggerObjects.Length} trigger objects, compiled VCD dialogue and scripted NPC I/O.");
    }

    private static void VerifyRelationships(SourceEntityIO io, GameObject player)
    {
        SourceEntityIO.Actor Add(string kind, string name, string keys = "")
        {
            var entity = SourceBsp.ReadEntities($"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '0 0 9000' {keys} }}".Replace('\'', '"'))[0];
            var actor = io.Add(entity);
            if (kind.StartsWith("npc_", StringComparison.Ordinal)) io.Input(actor, "Spawn", "", player);
            return actor;
        }
        bool Enemy(SourceEntityIO.Actor from, SourceEntityIO.Actor to) =>
            from.Npc.SourceMapCanTarget(to.Npc.transform) ?? throw new Exception("map npc fell through to sandbox targeting");
        void Send(SourceEntityIO.Actor actor, string command) => io.Input(actor, command, "", player);

        var pre = Add("env_global", "pre", "'globalstate' 'gordon_precriminal' 'initialstate' '1' 'spawnflags' '1'");
        var passive = Add("env_global", "passive", "'globalstate' 'citizens_passive' 'initialstate' '1'");
        Add("env_global", "duplicate", "'globalstate' 'gordon_precriminal' 'initialstate' '0' 'spawnflags' '1'");
        var cop = Add("npc_metropolice", "beat_cop");
        var civilian = Add("npc_citizen", "bystander");
        var soldier = Add("npc_combine_s", "beat_soldier");
        var scanner = Add("npc_cscanner", "scanner");
        var ship = Add("npc_combinegunship", "ship");
        var zombie = Add("npc_zombie", "undead");
        Require(!Enemy(cop, civilian) && !Enemy(civilian, cop) && !Enemy(soldier, civilian) && !Enemy(ship, civilian) &&
            Enemy(cop, zombie) && cop.Npc.SourceMapCanTarget(player.transform) == false &&
            scanner.Npc.SourceMapCanTarget(player.transform) == false, "precriminal targeting is wrong");
        Send(pre, "TurnOff");
        Require(Enemy(cop, civilian) && Enemy(soldier, civilian) && cop.Npc.SourceMapCanTarget(player.transform) == true,
            "the citizen did not reclassify when the player became a criminal");
        Send(passive, "TurnOn");
        Require(!Enemy(cop, civilian) && cop.Npc.SourceMapCanTarget(player.transform) == true, "citizens_passive changed player status");
        var hate = Add("ai_relationship", "hate", "'subject' 'beat_c*' 'target' 'bystander' 'disposition' '1' 'radius' '32' 'Reciprocal' '1'");
        var like = Add("ai_relationship", "like", "'subject' 'beat_cop' 'target' 'npc_citizen' 'disposition' '3'");
        civilian.Npc.transform.position += Vector3.right * 4f;
        Send(hate, "ApplyRelationship");
        cop.Npc.transform.position += Vector3.right * 5f;
        Require(Enemy(cop, civilian) && Enemy(civilian, cop), "reciprocal subject radius was lost after movement");
        Send(like, "ApplyRelationship");
        Require(!Enemy(cop, civilian) && Enemy(civilian, cop), "last directional relationship did not win");
        Send(like, "RevertRelationship");
        Require(Enemy(cop, civilian), "previous relationship was lost");
        Send(hate, "RevertRelationship");
        Require(!Enemy(cop, civilian) && !Enemy(civilian, cop), "reciprocal rule did not revert");
        var playerLike = Add("ai_relationship", "player_like", "'subject' 'beat_cop' 'target' '!player' 'disposition' '3'");
        var playerHate = Add("ai_relationship", "player_hate", "'subject' 'beat_cop' 'target' 'player' 'disposition' '1'");
        Send(playerLike, "ApplyRelationship");
        Send(playerHate, "ApplyRelationship");
        Require(cop.Npc.SourceMapCanTarget(player.transform) == true, "player override failed");
        Send(playerHate, "RevertRelationship");
        Require(cop.Npc.SourceMapCanTarget(player.transform) == false, "player override stack was flattened");
        Send(passive, "Toggle");
        Require(Enemy(cop, civilian), "global toggle did not restore hostility");
        Send(passive, "Remove");
        Send(passive, "Toggle");
        Require(Enemy(cop, civilian), "toggle resurrected a dead global");
        Require(SourceRelationships.Lookup(AiClass.PlayerAlly, AiClass.Zombie) == (Attitude.Fear, 1) &&
            SourceRelationships.Lookup(AiClass.Manhack, AiClass.Headcrab) == (Attitude.Hate, -1), "sdk priorities changed");
        Debug.Log("Source relationships verified: passive citizens, globals, defaults, reciprocal radius and ordered overrides.");
    }

    private static async Awaitable VerifyFollowGoals(SourceEntityIO io, GameObject player)
    {
        SourceEntityIO.Actor Add(string kind, string name, string keys = "")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '15000 15000 45000' {keys} }}";
            var actor = io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            if (kind.StartsWith("npc_", StringComparison.Ordinal)) io.Input(actor, "Spawn", "", player);
            return actor;
        }
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);

        var leader = Add("npc_zombie", "follow_leader");
        var friend = Add("npc_zombie", "follow_friend");
        var goal = Add("ai_goal_follow", "follow_goal",
            "'actor' 'follow_friend' 'goal' 'follow_leader' 'Formation' '1'");
        Send(goal, "Activate");
        Send(goal, "Activate");
        Require(friend.Npc.SourceMapBlocksThinking, "ai_goal_follow did not take over its named actor.");
        friend.Npc.enemy = player.transform;
        for (int i = 0; i < 10 && friend.Npc.SourceMapBlocksThinking; i++) await Awaitable.WaitForSecondsAsync(.1f);
        Require(!friend.Npc.SourceMapBlocksThinking, "An enemy did not suspend the follow goal.");
        friend.Npc.enemy = null;
        var resumeStart = Time.time;
        for (int i = 0; i < 50 && !friend.Npc.SourceMapBlocksThinking; i++) await Awaitable.WaitForSecondsAsync(.1f);
        Require(friend.Npc.SourceMapBlocksThinking, $"The follow goal did not resume after the enemy went away ({Time.time - resumeStart:0.0}s).");
        Send(goal, "Deactivate");
        Require(!friend.Npc.SourceMapBlocksThinking, "Deactivate ai_goal_follow kept the actor parked.");
        Send(goal, "Activate");
        Require(friend.Npc.SourceMapBlocksThinking, "ai_goal_follow did not restart after Deactivate.");
        Send(goal, "Deactivate");

        var killFriend = Add("npc_zombie", "kill_friend");
        var doomed = Add("ai_goal_follow", "doomed_goal", "'actor' 'kill_friend' 'goal' 'follow_leader'");
        Send(doomed, "Activate");
        Require(killFriend.Npc.SourceMapBlocksThinking, "ai_goal_follow did not take over kill_friend.");
        io.Input(doomed, "Kill", "", player);
        Require(!killFriend.Npc.SourceMapBlocksThinking, "Killing an active ai_goal_follow kept its actor parked.");

        var late = Add("ai_goal_follow", "late_goal", "'actor' 'late_*' 'goal' 'follow_leader' 'Formation' '6'");
        Send(late, "Activate");
        var first = Add("npc_zombie", "late_one");
        Require(first.Npc.SourceMapBlocksThinking, "ai_goal_follow missed an actor spawned after Activate.");
        var second = Add("npc_zombie", "late_two");
        Send(late, "UpdateActors");
        Require(first.Npc.SourceMapBlocksThinking && second.Npc.SourceMapBlocksThinking,
            "ai_goal_follow UpdateActors did not add the new follower.");
        Send(late, "Deactivate");
        Require(!first.Npc.SourceMapBlocksThinking && !second.Npc.SourceMapBlocksThinking,
            "ai_goal_follow Deactivate left late followers parked.");

        var empty = Add("ai_goal_follow", "likes_player", "'actor' 'helped_friend'");
        var helped = Add("npc_citizen", "helped_friend");
        Send(empty, "Activate");
        Require(helped.Npc.SourceMapBlocksThinking, "Empty-goal ai_goal_follow did not default a friendly actor to the player.");
        Send(empty, "Deactivate");
        var hates = Add("ai_goal_follow", "hates_player", "'actor' 'grumpy_soldier'");
        var grumpy = Add("npc_combine_s", "grumpy_soldier");
        Send(hates, "Activate");
        Require(!grumpy.Npc.SourceMapBlocksThinking, "Empty-goal ai_goal_follow adopted an actor hostile to the player.");
        Send(hates, "Deactivate");

        var squadGoal = Add("ai_goal_follow", "squad_goal",
            "'actor' 'squad_friend' 'goal' '!player' 'Formation' '8'");
        var squadFriend = Add("npc_monk", "squad_friend");
        Send(squadGoal, "Activate");
        Require(SourceGameHooks.InPlayerSquad(squadFriend.Npc) && !squadFriend.Npc.SourceMapBlocksThinking,
            "Player-leader ai_goal_follow did not add the companion to the player squad.");
        Send(squadGoal, "Deactivate");
        Require(!SourceGameHooks.InPlayerSquad(squadFriend.Npc),
            "Player-leader ai_goal_follow did not remove the companion from the player squad.");

        var refusedGoal = Add("ai_goal_follow", "refused_goal",
            "'actor' 'monk_friend' 'goal' '!player' 'Formation' '8'");
        var monk = Add("npc_monk", "monk_friend");
        ((GPhys.Types.Objects.FixtureCompanion)monk.Npc).RefuseSquad = true;
        Send(refusedGoal, "Activate");
        Require(!SourceGameHooks.InPlayerSquad(monk.Npc) && monk.Npc.SourceMapBlocksThinking,
            "A companion that cannot join the player squad did not fall back to a follow goal.");
        Send(refusedGoal, "Deactivate");
        Require(!monk.Npc.SourceMapBlocksThinking, "Deactivate refused_goal kept the companion parked.");
        Debug.Log("Source follow goals verified: start, enemy suspend and resume, kill, restart, late spawn pickup, UpdateActors, empty-goal fallback and companion squads.");
    }

    private static async Awaitable VerifyBullseye(SourceEntityIO io, GameObject player)
    {
        SourceEntityIO.Actor Add(string kind, string name, string keys = "", string at = "15000 15000 45000")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '{at}' {keys} }}";
            var actor = io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            if (kind.StartsWith("npc_", StringComparison.Ordinal) || kind == "bullseye_strider_focus")
                io.Input(actor, "Spawn", "", player);
            return actor;
        }
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);
        bool Enemy(SourceEntityIO.Actor from, SourceEntityIO.Actor to) => from.Npc.SourceMapCanTarget(to.Npc.transform) == true;

        var counter = Add("math_counter", "bull_counter", at: "0 0 9000");
        var target = Add("npc_bullseye", "bull_target",
            "'health' '35' 'OnDamaged' 'bull_counter,Add,1,0,-1' 'OnHalfHealth' 'bull_counter,Add,10,0,-1' " +
            "'OnDeath' 'bull_counter,Add,100,0,-1'");
        Require(target.Npc && target.Npc.maxHealth == 35f && target.Npc.CurrentHealth == 35f && target.SpawnHealth == 35f,
            "npc_bullseye did not take its health key at spawn.");
        target.Npc.OnDamaged?.Invoke(target.Npc, 1f);
        target.Npc.OnHalfHealth?.Invoke(target.Npc);
        Require(counter.Value == 11f, $"npc_bullseye damage outputs did not fire ({counter.Value}).");
        target.Npc.TakeDamage(40f);
        Require(counter.Value == 111f && !target.Removed && target.Npc.IsDead,
            "npc_bullseye death output fired late or the entity was removed before its delay.");
        await Awaitable.WaitForSecondsAsync(.2f);
        // one long hitch can eat the whole wait before the map gets its update.
        for (int i = 0; i < 3 && !target.Removed; i++) await Awaitable.NextFrameAsync();
        Require(target.Removed && target.Npc == null && target.Object == null, "Dead npc_bullseye was not removed after 0.1 seconds.");

        var fallback = Add("npc_bullseye", "bull_default", "'minangle' '360'");
        Require(fallback.Npc && fallback.Npc.maxHealth == 0f && fallback.Npc.CurrentHealth == 0f,
            "npc_bullseye did not use the default sk_bullseye_health of 0.");
        var focus = Add("bullseye_strider_focus", "bull_focus", "'health' '5'");
        Require(focus.Npc && focus.Npc.maxHealth == 5f, "bullseye_strider_focus did not bind as a bullseye.");

        var ioBull = Add("npc_bullseye", "bull_io", "'health' '10' 'OnTargeted' 'bull_counter,Add,1000,0,-1' " +
            "'OnReleased' 'bull_counter,Add,2000,0,-1'");
        float before = counter.Value;
        Send(ioBull, "Targeted");
        Require(counter.Value == before + 1000f, "Targeted did not fire OnTargeted.");
        Send(ioBull, "InputReleased");
        Send(ioBull, "Released");
        Require(counter.Value == before + 5000f, "Released or InputReleased did not fire OnReleased.");
        Send(ioBull, "InputTargeted");
        Require(counter.Value == before + 6000f, "InputTargeted did not fire OnTargeted.");

        // npc_bullseye.cpp:353: minangle is a 2D cone angle, mindist a 2D minimum distance in hammer units.
        var shooter = Add("npc_combine_s", "bull_shooter");
        var cone = Add("npc_bullseye", "bull_cone", "'health' '10' 'minangle' '90' 'mindist' '200'");
        var full = Add("npc_bullseye", "bull_full", "'health' '10'");
        Require(!Enemy(shooter, cone), "an npc targeted a neutral npc_bullseye.");
        var coneHate = Add("ai_relationship", "bull_cone_hate", "'subject' 'bull_shooter' 'target' 'bull_cone' 'disposition' '1'");
        var fullHate = Add("ai_relationship", "bull_full_hate", "'subject' 'bull_shooter' 'target' 'bull_full' 'disposition' '1'");
        Send(coneHate, "ApplyRelationship");
        Send(fullHate, "ApplyRelationship");
        Vector3 origin = new Vector3(5000f, 5000f, 5000f);
        cone.Npc.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(Vector3.forward));
        full.Npc.transform.SetPositionAndRotation(origin + Vector3.right * 50f, Quaternion.LookRotation(Vector3.forward));
        Transform aim = shooter.Npc.transform;
        aim.position = origin + Vector3.forward * 10f;
        Require(Enemy(shooter, cone), "npc_bullseye rejected an enemy inside its cone and mindist.");
        aim.position = origin - Vector3.forward * 10f;
        Require(!Enemy(shooter, cone), "npc_bullseye minangle did not reject an enemy behind it.");
        Require(Enemy(shooter, full), "npc_bullseye default minangle 360 rejected an enemy behind it.");
        aim.position = origin + Vector3.right * 10f;
        Require(!Enemy(shooter, cone), "npc_bullseye minangle did not reject an enemy at 90 degrees.");
        aim.position = origin + Vector3.forward * 2f;
        Require(!Enemy(shooter, cone), "npc_bullseye mindist did not reject a close enemy.");
        Require(Enemy(shooter, full), "npc_bullseye default mindist rejected a close enemy.");
        aim.position = origin + Vector3.up * 50f + Vector3.forward * 10f;
        Require(Enemy(shooter, cone), "npc_bullseye cone or mindist is not horizontal.");

        // npc_bullseye.cpp:227: a bullseye parented to a combine ball is removed on the next frame instead of after 0.1 s.
        var ball = Add("prop_combine_ball", "bull_ball_parent");
        var rider = Add("npc_bullseye", "bull_ball_rider", "'health' '5' 'parentname' 'bull_ball_parent' " +
            "'OnDeath' 'bull_counter,Add,10000,0,-1'");
        before = counter.Value;
        rider.Npc.KillFixture();
        Require(counter.Value == before + 10000f && !rider.Removed,
            "npc_bullseye death output or combine ball check ran out of order.");
        await Awaitable.WaitForSecondsAsync(.05f);
        Require(rider.Removed && rider.Npc == null && ball.Removed,
            "npc_bullseye parented to a combine ball did not explode it and remove itself on death.");
        Debug.Log("Source bullseye verified: health, outputs, inputs, targeting cone, mindist and death removal.");
    }

    private static async Awaitable VerifyAssaultPoints(SourceEntityIO io, GameObject player)
    {
        SourceEntityIO.Actor Add(string kind, string name, string keys = "", string at = "15000 15000 45000")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '{at}' {keys} }}";
            var actor = io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            if (kind.StartsWith("npc_", StringComparison.Ordinal)) io.Input(actor, "Spawn", "", player);
            return actor;
        }
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);
        SourceEntityIO.Actor Point(string name, string at, string keys) => Add("assault_assaultpoint", name, keys, at);
        SourceEntityIO.Actor Counter(string name) => Add("math_counter", name, at: "0 0 9000");
        string Out(string counter, int add) => $"'{counter},Add,{add},0,-1'";

        var bait = Add("npc_zombie", "assault_bait");

        // ai_behavior_assault.cpp:325-395: OnArrival fires per point, nextassaultpoint advances the chain, OnAssaultClear fires only at its end.
        var chainCounter = Counter("cnt_chain");
        var chainNpc = Add("npc_combine_s", "anpc_chain");
        var chainGoal = Add("ai_goal_assault", "agoal_chain", "'actor' 'anpc_chain' 'rallypoint' 'arally_chain' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_chain", "'assaultpoint' 'ap_chain_a' " + $"'OnArrival' {Out("cnt_chain", 1)}", "15600 15000 45000");
        Point("ap_chain_a", "16200 15000 45000", "'nextassaultpoint' 'ap_chain_b' 'assaulttolerance' '72' " +
            $"'OnArrival' {Out("cnt_chain", 10)} 'OnAssaultClear' {Out("cnt_chain", 1000)}");
        Point("ap_chain_b", "16800 15000 45000", "'assaulttimeout' '0.3' " +
            $"'OnArrival' {Out("cnt_chain", 100)} 'OnAssaultClear' {Out("cnt_chain", 2000)}");
        Send(chainGoal, "Activate");
        Require(chainNpc.Npc.SourceMapBlocksThinking, "ai_goal_assault did not take over its actor.");
        for (int i = 0; i < 40 && chainCounter.Value < 111f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        Require(chainCounter.Value == 111f && chainNpc.Npc.SourceMapBlocksThinking,
            $"Assault chain did not reach ap_chain_b with a default zero assaulttimeout ({chainCounter.Value}).");
        for (int i = 0; i < 30 && chainCounter.Value < 2111f; i++) await Awaitable.WaitForSecondsAsync(.05f);
        Require(chainCounter.Value == 2111f && !chainNpc.Npc.SourceMapBlocksThinking,
            $"Assault chain did not fire OnAssaultClear once at its end or kept the actor parked ({chainCounter.Value}).");

        // ai_behavior_assault.cpp:460: a never-timeout final point is never cleared, even by SetForceClear.
        var holdCounter = Counter("cnt_hold");
        var holdNpc = Add("npc_combine_s", "anpc_hold");
        var holdGoal = Add("ai_goal_assault", "agoal_hold", "'actor' 'anpc_hold' 'rallypoint' 'arally_hold' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_hold", "'assaultpoint' 'ap_hold'", "17400 15000 45000");
        var holdPoint = Point("ap_hold", "18000 15000 45000", "'nevertimeout' '1' 'assaulttimeout' '0' " +
            $"'OnArrival' {Out("cnt_hold", 1)} 'OnAssaultClear' {Out("cnt_hold", 10)}");
        Send(holdGoal, "Activate");
        for (int i = 0; i < 40 && holdCounter.Value < 1f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(holdCounter.Value == 1f && holdNpc.Npc.SourceMapBlocksThinking,
            $"A nevertimeout final assault point did not hold the actor ({holdCounter.Value}).");
        Send(holdPoint, "SetForceClear", "1");
        await Awaitable.WaitForSecondsAsync(.2f);
        Require(holdCounter.Value == 1f && holdNpc.Npc.SourceMapBlocksThinking,
            "A nevertimeout final assault point cleared on SetForceClear.");
        Send(holdGoal, "Deactivate");
        Require(!holdNpc.Npc.SourceMapBlocksThinking, "Deactivate ai_goal_assault kept the assault actor parked.");

        // ai_behavior_assault.cpp:147,329-345: SetForceClear 0 clears the flag, 1 advances a never-timeout chain to its next point.
        var forceCounter = Counter("cnt_force");
        var forceNpc = Add("npc_combine_s", "anpc_force");
        var forceGoal = Add("ai_goal_assault", "agoal_force", "'actor' 'anpc_force' 'rallypoint' 'arally_force' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_force", "'assaultpoint' 'ap_force_a'", "18600 15000 45000");
        var forceA = Point("ap_force_a", "19200 15000 45000", "'nevertimeout' '1' 'nextassaultpoint' 'ap_force_b' " +
            $"'OnArrival' {Out("cnt_force", 2)} 'OnAssaultClear' {Out("cnt_force", 20)}");
        Point("ap_force_b", "19800 15000 45000", "'assaulttimeout' '0.15' " +
            $"'OnArrival' {Out("cnt_force", 4)} 'OnAssaultClear' {Out("cnt_force", 40)}");
        Send(forceGoal, "Activate");
        for (int i = 0; i < 40 && forceCounter.Value < 2f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        await Awaitable.WaitForSecondsAsync(.12f);
        Require(forceCounter.Value == 2f && forceNpc.Npc.SourceMapBlocksThinking,
            $"A nevertimeout point with a next point cleared before SetForceClear ({forceCounter.Value}).");
        Send(forceA, "SetForceClear", "0");
        await Awaitable.WaitForSecondsAsync(.1f);
        Require(forceCounter.Value == 2f, "SetForceClear 0 did not clear the forced clear flag.");
        Send(forceA, "SetForceClear", "1");
        for (int i = 0; i < 25 && forceCounter.Value < 46f; i++) await Awaitable.WaitForSecondsAsync(.05f);
        Require(forceCounter.Value == 46f && !forceNpc.Npc.SourceMapBlocksThinking,
            $"SetForceClear 1 did not advance ap_force_a to ap_force_b and finish the chain ({forceCounter.Value}).");

        // ai_behavior_assault.cpp:142,633: SetClearOnContact 1 clears on sight of an enemy; the next point still runs normally.
        var contactCounter = Counter("cnt_contact");
        var contactNpc = Add("npc_combine_s", "anpc_contact");
        var contactGoal = Add("ai_goal_assault", "agoal_contact", "'actor' 'anpc_contact' 'rallypoint' 'arally_contact' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_contact", "'assaultpoint' 'ap_contact_a'", "20400 15000 45000");
        var contactA = Point("ap_contact_a", "21000 15000 45000", "'assaulttimeout' '1000' 'nextassaultpoint' 'ap_contact_b' " +
            $"'OnArrival' {Out("cnt_contact", 1)}");
        Point("ap_contact_b", "21600 15000 45000", "'assaulttimeout' '0.1' " +
            $"'OnArrival' {Out("cnt_contact", 2)} 'OnAssaultClear' {Out("cnt_contact", 20)}");
        Send(contactGoal, "Activate");
        for (int i = 0; i < 40 && contactCounter.Value < 1f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(contactCounter.Value == 1f && contactNpc.Npc.SourceMapBlocksThinking,
            "An assault point did not wait for its 1000 second assaulttimeout.");
        contactNpc.Npc.enemy = bait.Npc.transform;
        Send(contactA, "SetClearOnContact", "1");
        for (int i = 0; i < 25 && contactCounter.Value < 23f; i++) await Awaitable.WaitForSecondsAsync(.05f);
        contactNpc.Npc.enemy = null;
        Require(contactCounter.Value == 23f && !contactNpc.Npc.SourceMapBlocksThinking,
            $"SetClearOnContact 1 did not clear ap_contact_a on sight of the enemy ({contactCounter.Value}).");

        // ai_behavior_assault.h:51: SF_ASSAULTPOINT_CLEARONARRIVAL skips the timeout and advances at once.
        var arriveCounter = Counter("cnt_arrive");
        var arriveNpc = Add("npc_combine_s", "anpc_arrive");
        var arriveGoal = Add("ai_goal_assault", "agoal_arrive", "'actor' 'anpc_arrive' 'rallypoint' 'arally_arrive' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_arrive", "'assaultpoint' 'ap_arrive_a'", "22200 15000 45000");
        Point("ap_arrive_a", "22800 15000 45000", "'spawnflags' '1' 'assaulttimeout' '1000' 'nextassaultpoint' 'ap_arrive_b' " +
            $"'OnArrival' {Out("cnt_arrive", 1)} 'OnAssaultClear' {Out("cnt_arrive", 10)}");
        Point("ap_arrive_b", "23400 15000 45000", "'assaulttimeout' '0.1' " +
            $"'OnArrival' {Out("cnt_arrive", 2)} 'OnAssaultClear' {Out("cnt_arrive", 20)}");
        Send(arriveGoal, "Activate");
        for (int i = 0; i < 25 && arriveCounter.Value < 23f; i++) await Awaitable.WaitForSecondsAsync(.05f);
        Require(arriveCounter.Value == 23f && !arriveNpc.Npc.SourceMapBlocksThinking,
            $"SF_ASSAULTPOINT_CLEARONARRIVAL did not clear at once and advance to ap_arrive_b ({arriveCounter.Value}).");

        // ai_behavior_assault.cpp:249-310: FindAssaultPoint skips a duplicate point whose hull is blocked.
        var fitCounter = Counter("cnt_fit");
        var fitNpc = Add("npc_combine_s", "anpc_fit");
        var fitGoal = Add("ai_goal_assault", "agoal_fit", "'actor' 'anpc_fit' 'rallypoint' 'arally_fit' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_fit", "'assaultpoint' 'ap_fit'", "24000 15000 45000");
        var fitBlocked = Point("ap_fit", "24600 15000 45000", $"'OnArrival' {Out("cnt_fit", 10)}");
        Point("ap_fit", "25200 15000 45000", $"'nevertimeout' '1' 'OnArrival' {Out("cnt_fit", 1)}");
        var blocker = new GameObject("Assault hull blocker");
        blocker.transform.position = fitBlocked.Object.transform.position;
        blocker.AddComponent<BoxCollider>();
        Physics.SyncTransforms();
        Send(fitGoal, "Activate");
        for (int i = 0; i < 15 && fitCounter.Value < 1f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(fitCounter.Value == 1f && fitNpc.Npc.SourceMapBlocksThinking,
            $"FindAssaultPoint did not skip a blocked duplicate point ({fitCounter.Value}).");
        Send(fitGoal, "Deactivate");
        UnityEngine.Object.Destroy(blocker);
        Physics.SyncTransforms();

        // ai_behavior_assault.cpp:292-306: among clear duplicates the most recently used point is excluded.
        var oneCounter = Counter("cnt_one");
        var twoCounter = Counter("cnt_two");
        var pairNpc = Add("npc_combine_s", "anpc_pair");
        var pairGoal = Add("ai_goal_assault", "agoal_pair", "'actor' 'anpc_pair' 'rallypoint' 'arally_pair' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_pair", "'assaultpoint' 'ap_pair'", "25800 15000 45000");
        Point("ap_pair", "26400 15000 45000", "'nextassaultpoint' 'ap_pair' 'assaulttimeout' '0' " + $"'OnArrival' {Out("cnt_one", 1)}");
        Point("ap_pair", "27000 15000 45000", "'nextassaultpoint' 'ap_pair' 'assaulttimeout' '0' " + $"'OnArrival' {Out("cnt_two", 1)}");
        Send(pairGoal, "Activate");
        for (int i = 0; i < 80 && (oneCounter.Value < 2f || twoCounter.Value < 2f); i++) await Awaitable.WaitForSecondsAsync(.05f);
        Send(pairGoal, "Deactivate");
        Require(oneCounter.Value >= 2f && twoCounter.Value >= 2f && Mathf.Abs(oneCounter.Value - twoCounter.Value) <= 1f,
            $"FindAssaultPoint did not alternate duplicate points by last use (one {oneCounter.Value}, two {twoCounter.Value}).");

        // ai_behavior_assault.cpp:1312 IsAllowedToDivert: allowdiversion, allowdiversionradius and the 4 second diversion window.
        var divCounter = Counter("cnt_div");
        var divNpc = Add("npc_combine_s", "anpc_div");
        var divGoal = Add("ai_goal_assault", "agoal_div", "'actor' 'anpc_div' 'rallypoint' 'arally_div' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_div", "'assaultpoint' 'ap_div'", "27600 15000 45000");
        var divPoint = Point("ap_div", "28200 15000 45000", "'allowdiversion' '1' 'allowdiversionradius' '200' 'nevertimeout' '1' " +
            $"'OnArrival' {Out("cnt_div", 1)}");
        Vector3 pointAt = divPoint.Object.transform.position;
        bait.Npc.transform.position = pointAt + new Vector3(400f * SourceBsp.Units, 0f, 0f);
        divNpc.Npc.enemy = bait.Npc.transform;
        Send(divGoal, "Activate");
        for (int i = 0; i < 40 && divCounter.Value < 1f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        await Awaitable.WaitForSecondsAsync(.35f);
        Require(divNpc.Npc.SourceMapBlocksThinking,
            "allowdiversion with an enemy outside allowdiversionradius suspended the assault.");
        bait.Npc.transform.position = pointAt + new Vector3(100f * SourceBsp.Units, 0f, 0f);
        for (int i = 0; i < 12 && divNpc.Npc.SourceMapBlocksThinking; i++) await Awaitable.WaitForSecondsAsync(.05f);
        Require(!divNpc.Npc.SourceMapBlocksThinking, "allowdiversion with an enemy inside allowdiversionradius did not suspend the assault.");
        divNpc.Npc.enemy = null;
        float clearedAt = Time.time;
        for (int i = 0; i < 70 && !divNpc.Npc.SourceMapBlocksThinking; i++) await Awaitable.WaitForSecondsAsync(.1f);
        Require(divNpc.Npc.SourceMapBlocksThinking && Time.time - clearedAt >= 3.5f,
            $"The assault did not resume after the 4 second diversion window ({Time.time - clearedAt:0.0}s).");
        Send(divPoint, "SetAllowDiversion", "0");
        bait.Npc.transform.position = pointAt;
        divNpc.Npc.enemy = bait.Npc.transform;
        await Awaitable.WaitForSecondsAsync(.35f);
        Require(divNpc.Npc.SourceMapBlocksThinking, "SetAllowDiversion 0 did not stop the diversion.");
        Send(divPoint, "SetAllowDiversion", "1");
        for (int i = 0; i < 12 && divNpc.Npc.SourceMapBlocksThinking; i++) await Awaitable.WaitForSecondsAsync(.05f);
        Require(!divNpc.Npc.SourceMapBlocksThinking, "SetAllowDiversion 1 did not restart the diversion.");
        Send(divGoal, "Deactivate");
        divNpc.Npc.enemy = null;
        Require(!divNpc.Npc.SourceMapBlocksThinking, "Deactivate agoal_div kept a diverting assault actor parked.");

        // ai_behavior_assault.cpp:956-1010 SetParameters: the default rally method takes the highest priority, then the nearest point.
        var rallyHi = Counter("cnt_rally_hi");
        var rallyLo = Counter("cnt_rally_lo");
        var pickNpc = Add("npc_combine_s", "anpc_pick");
        var pickGoal = Add("ai_goal_assault", "agoal_pick", "'actor' 'anpc_pick' 'rallypoint' 'arally_pick' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_pick", "'assaultpoint' 'ap_pick' 'priority' '5' " + $"'OnArrival' {Out("cnt_rally_hi", 1)}", "28800 15000 45000");
        Add("assault_rallypoint", "arally_pick", "'assaultpoint' 'ap_pick' 'priority' '1' " + $"'OnArrival' {Out("cnt_rally_lo", 1)}", "28800 15600 45000");
        Point("ap_pick", "29400 15000 45000", "'nevertimeout' '1'");
        Send(pickGoal, "Activate");
        for (int i = 0; i < 40 && rallyHi.Value < 1f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        Require(rallyHi.Value == 1f && rallyLo.Value == 0f && pickNpc.Npc.SourceMapBlocksThinking,
            $"Default RallySelectMethod did not pick the higher priority rally ({rallyHi.Value}, {rallyLo.Value}).");
        Send(pickGoal, "Deactivate");
        Require(!pickNpc.Npc.SourceMapBlocksThinking, "Deactivate agoal_pick kept its actor parked.");

        // ai_behavior_assault.cpp:76-126 and :956-1010: an exclusive chain locks its rally until Deactivate, and an invalid method gives no assault.
        var lockNpc = Add("npc_combine_s", "anpc_lock");
        var lockOther = Add("npc_combine_s", "anpc_lock_other");
        var lockGoal = Add("ai_goal_assault", "agoal_lock", "'actor' 'anpc_lock' 'rallypoint' 'arally_one' 'AssaultCue' '3'");
        var lockGoal2 = Add("ai_goal_assault", "agoal_lock2", "'actor' 'anpc_lock_other' 'rallypoint' 'arally_one' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_one", "'assaultpoint' 'ap_pick'", "29400 15000 45000");
        Send(lockGoal, "Activate");
        Require(lockNpc.Npc.SourceMapBlocksThinking, "An exclusive rally chain did not start.");
        Send(lockGoal2, "Activate");
        Require(!lockOther.Npc.SourceMapBlocksThinking, "A second actor took a locked exclusive rally.");
        Send(lockGoal, "Deactivate");
        Send(lockGoal2, "Activate");
        Require(lockOther.Npc.SourceMapBlocksThinking, "Deactivate did not unlock the exclusive rally.");
        Send(lockGoal2, "Deactivate");
        var badNpc = Add("npc_combine_s", "anpc_bad");
        var badGoal = Add("ai_goal_assault", "agoal_bad", "'actor' 'anpc_bad' 'rallypoint' 'arally_one' 'RallySelectMethod' '5' 'AssaultCue' '3'");
        Send(badGoal, "Activate");
        Require(!badNpc.Npc.SourceMapBlocksThinking, "An invalid RallySelectMethod still started an assault.");

        // ai_behavior_assault.cpp:1425-1432: a non-exclusive chain frees its rally once it moves to the assault point.
        var sharedNpc = Add("npc_combine_s", "anpc_shared");
        var sharedOther = Add("npc_combine_s", "anpc_shared_other");
        var sharedGoal = Add("ai_goal_assault", "agoal_shared", "'actor' 'anpc_shared' 'rallypoint' 'arally_shared' 'AssaultCue' '3'");
        var sharedGoal2 = Add("ai_goal_assault", "agoal_shared2", "'actor' 'anpc_shared_other' 'rallypoint' 'arally_shared' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_shared", "'assaultpoint' 'ap_shared'", "30000 15000 45000");
        Point("ap_shared", "30600 15000 45000", "'assaulttimeout' '1'");
        Send(sharedGoal, "Activate");
        await Awaitable.WaitForSecondsAsync(.6f);
        Send(sharedGoal2, "Activate");
        Require(sharedOther.Npc.SourceMapBlocksThinking, "A non-exclusive assault chain kept its rally locked.");
        Send(sharedGoal, "Deactivate");
        Send(sharedGoal2, "Deactivate");
        Require(!sharedNpc.Npc.SourceMapBlocksThinking && !sharedOther.Npc.SourceMapBlocksThinking, "Deactivate agoal_shared kept its actors parked.");

        // ai_behavior_assault.cpp:1078-1118 PollAssaultCue: AssaultCue 1 waits for BeginAssault; an absent AssaultCue defaults to 0 (CUE_NO_ASSAULT).
        var cueCounter = Counter("cnt_cue");
        var cueRallyCounter = Counter("cnt_cue_rally");
        var cueNpc = Add("npc_combine_s", "anpc_cue");
        var cueGoal = Add("ai_goal_assault", "agoal_cue", "'actor' 'anpc_cue' 'rallypoint' 'arally_cue' 'AssaultCue' '1'");
        Add("assault_rallypoint", "arally_cue", "'assaultpoint' 'ap_cue' " + $"'OnArrival' {Out("cnt_cue_rally", 1)}", "31200 15000 45000");
        Point("ap_cue", "31800 15000 45000", "'nevertimeout' '1' " + $"'OnArrival' {Out("cnt_cue", 1)}");
        Send(cueGoal, "Activate");
        for (int i = 0; i < 40 && cueRallyCounter.Value < 1f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(cueRallyCounter.Value == 1f && cueCounter.Value == 0f && cueNpc.Npc.SourceMapBlocksThinking,
            "AssaultCue 1 advanced past the rally before BeginAssault.");
        Send(cueGoal, "BeginAssault");
        for (int i = 0; i < 40 && cueCounter.Value < 1f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        Require(cueCounter.Value == 1f, "BeginAssault did not send AssaultCue 1 to its assault point.");
        Send(cueGoal, "Deactivate");
        var noCueNpc = Add("npc_combine_s", "anpc_nocue");
        var noCueGoal = Add("ai_goal_assault", "agoal_nocue", "'actor' 'anpc_nocue' 'rallypoint' 'arally_cue'");
        Send(noCueGoal, "Activate");
        for (int i = 0; i < 40 && cueRallyCounter.Value < 2f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        Send(noCueGoal, "BeginAssault");
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(cueRallyCounter.Value == 2f && noCueNpc.Npc.SourceMapBlocksThinking && cueCounter.Value == 1f,
            "An absent AssaultCue did not default to CUE_NO_ASSAULT.");
        Send(noCueGoal, "Deactivate");
        Require(!noCueNpc.Npc.SourceMapBlocksThinking, "Deactivate agoal_nocue kept its actor parked.");

        // ai_behavior_assault.cpp:1405-1415: an NPC moved more than CUE_POINT_TOLERANCE (36 HU) from a hit point walks back.
        var driftCounter = Counter("cnt_drift");
        var driftNpc = Add("npc_combine_s", "anpc_drift");
        var driftGoal = Add("ai_goal_assault", "agoal_drift", "'actor' 'anpc_drift' 'rallypoint' 'arally_drift' 'AssaultCue' '3'");
        Add("assault_rallypoint", "arally_drift", "'assaultpoint' 'ap_drift'", "32400 15000 45000");
        var driftPoint = Point("ap_drift", "33000 15000 45000", "'nevertimeout' '1' " + $"'OnArrival' {Out("cnt_drift", 1)}");
        driftNpc.Npc.transform.position = driftPoint.Object.transform.position;
        Send(driftGoal, "Activate");
        for (int i = 0; i < 40 && driftCounter.Value < 1f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        await Awaitable.WaitForSecondsAsync(.1f);
        Require(driftCounter.Value == 1f && driftNpc.Npc.SourceMapBlocksThinking,
            $"A parked assault actor did not hold its hit point ({driftCounter.Value}).");
        driftNpc.Npc.transform.position += Vector3.right * 3f;
        for (int i = 0; i < 10 && driftCounter.Value < 2f; i++) await Awaitable.WaitForSecondsAsync(.03f);
        Require(driftCounter.Value >= 2f, $"An NPC moved away from its hit assault point did not walk back ({driftCounter.Value}).");
        Send(driftGoal, "Deactivate");
        Require(!driftNpc.Npc.SourceMapBlocksThinking, "Deactivate agoal_drift kept its actor parked.");
        Debug.Log("Source assault points verified: chains, outputs, timeout, nevertimeout, force clear, clear on contact, clear on arrival, hull fit, last-use choice, diversion, rally locks, cues and drift re-path.");
    }

    private static async Awaitable VerifyExplosions(SourceEntityIO io, SourceGeometry geometry, GameObject player, CapsuleCollider playerCollider)
    {
        const float unit = SourceBsp.Units;
        SourceEntityIO.Actor Add(string kind, string name, string keys = "", string at = "40000 40000 45000")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '{at}' {keys} }}";
            var actor = io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            if (kind.StartsWith("npc_", StringComparison.Ordinal)) io.Input(actor, "Spawn", "", player);
            return actor;
        }
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);
        SourceEntityIO.Actor Counter(string name) => Add("math_counter", name, at: "0 0 9000");
        string Out(string counter, int add) => $"'{counter},Add,{add},0,-1'";
        Vector3 home = Add("info_target", "ex_ref").Object.transform.position;
        Vector3 Base(float slot) => home + new Vector3(slot * 30f, 0f, 0f);
        SourceEntityIO.Actor Blast(string name, Vector3 at, string keys)
        {
            var actor = Add("env_explosion", name, keys);
            actor.Object.transform.position = at;
            return actor;
        }
        SourceEntityIO.Actor Move(SourceEntityIO.Actor actor, Vector3 at)
        {
            actor.Object.transform.position = at;
            return actor;
        }
        SourceEntityIO.Actor Npc(string name) => Add("npc_zombie", name, "'health' '1000'", "42000 42000 45000");
        void Place(SourceEntityIO.Actor npc, Vector3 at)
        {
            npc.Npc.transform.position = at;
            npc.Npc.maxHealth = 1000f;
            npc.Npc.SetHealth(1000f);
        }
        Vector3 SdkEnd(Vector3 source, Transform owner, Vector3 spot)
        {
            if (Physics.Linecast(source, spot, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.collider.transform.IsChildOf(owner) && hit.distance > 0f) return hit.point;
            return spot;
        }
        float Expected(float damage, float radius, Vector3 source, Transform owner, Vector3 spot) =>
            damage - Vector3.Distance(source, SdkEnd(source, owner, spot)) / unit * (damage / radius);
        SourceEntityIO.Actor Prop(string name, GameObject obj) => io.Add(SourceBsp.ReadEntities(
            $"{{ 'classname' 'prop_physics' 'targetname' '{name}' 'origin' '40000 40000 45000' }}".Replace('\'', '"'))[0], obj);

        // explode.cpp: no outputs, 0.3 s removal and the repeatable flag.
        var blastCount = Counter("ex_cnt_blast");
        var plain = Blast("ex_plain", Base(0), $"'iMagnitude' '100' 'iRadiusOverride' '250' 'spawnflags' '1' 'OnTrigger' {Out("ex_cnt_blast", 1)}");
        Send(plain, "Explode");
        Require(blastCount.Value == 0f && !plain.Removed, "env_explosion fired an output or removed itself at once.");
        await Awaitable.WaitForSecondsAsync(.4f);
        Require(plain.Removed && plain.Object == null, "A non-repeatable env_explosion was not removed 0.3 s after Explode.");
        var repeat = Blast("ex_repeat", Base(0), "'iMagnitude' '100' 'iRadiusOverride' '1' 'spawnflags' '3'");
        Send(repeat, "Explode");
        Send(repeat, "Explode");
        await Awaitable.WaitForSecondsAsync(.4f);
        Require(!repeat.Removed, "A repeatable env_explosion removed itself.");

        SourceEntityIO.Actor npcA = Npc("ex_a"), npcB = Npc("ex_b"), npcC = Npc("ex_c");

        // explode.cpp:310 and gamerules.cpp:471: default radius is iMagnitude * 2.5 and damage falls off to the edge.
        Place(npcA, Base(1) + Vector3.right * (200f * unit));
        Place(npcB, Base(1) + Vector3.left * (300f * unit));
        Place(npcC, Base(1) + Vector3.forward * (120f * unit));
        Physics.SyncTransforms();
        Send(Blast("ex_default", Base(1), "'iMagnitude' '100'"), "Explode");
        Vector3 defaultSource = Base(1) + Vector3.up * unit;
        float near = Expected(100f, 250f, defaultSource, npcA.Npc.transform, npcA.Npc.WorldSpaceCenter());
        float mid = Expected(100f, 250f, defaultSource, npcC.Npc.transform, npcC.Npc.WorldSpaceCenter());
        Require(Mathf.Abs(npcA.Npc.CurrentHealth - (1000f - near)) < .05f && Mathf.Abs(npcC.Npc.CurrentHealth - (1000f - mid)) < .05f &&
            npcB.Npc.CurrentHealth == 1000f, $"Default explosion falloff was wrong ({npcA.Npc.CurrentHealth}, {npcC.Npc.CurrentHealth}, {npcB.Npc.CurrentHealth}).");

        // explode.cpp:335: iRadiusOverride replaces the magnitude radius; ignoredEntity skips one target.
        Place(npcA, Base(2) + Vector3.right * (100f * unit));
        Place(npcB, Base(2) + Vector3.left * (100f * unit));
        Physics.SyncTransforms();
        Send(Blast("ex_ignore", Base(2), "'iMagnitude' '100' 'iRadiusOverride' '250' 'ignoredEntity' 'ex_a'"), "Explode");
        float hit = Expected(100f, 250f, Base(2) + Vector3.up * unit, npcB.Npc.transform, npcB.Npc.WorldSpaceCenter());
        Require(npcA.Npc.CurrentHealth == 1000f && Mathf.Abs(npcB.Npc.CurrentHealth - (1000f - hit)) < .05f,
            $"ignoredEntity or iRadiusOverride did not apply ({npcA.Npc.CurrentHealth}, {npcB.Npc.CurrentHealth}).");

        // explode.cpp:337: SF_ENVEXPLOSION_NODAMAGE skips the radius damage.
        Place(npcA, Base(3) + Vector3.right * (50f * unit));
        Place(npcB, Base(3) + Vector3.left * (50f * unit));
        Physics.SyncTransforms();
        Send(Blast("ex_nodmg", Base(3), "'iMagnitude' '100' 'iRadiusOverride' '250' 'spawnflags' '1'"), "Explode");
        Require(npcA.Npc.CurrentHealth == 1000f && npcB.Npc.CurrentHealth == 1000f, "A NODAMAGE explosion hurt an npc.");

        // gamerules.cpp:383-470: world geometry blocks the blast, dynamic props absorb damage by mass.
        var blocker = new GameObject("Source explosion blocker");
        blocker.transform.position = Base(4) + Vector3.right * (100f * unit);
        blocker.AddComponent<BoxCollider>().size = new Vector3(.4f, 3f, 3f);
        Place(npcA, Base(4) + Vector3.right * (200f * unit));
        Place(npcB, Base(4) + Vector3.left * (200f * unit));
        Physics.SyncTransforms();
        Send(Blast("ex_los", Base(4), "'iMagnitude' '100' 'iRadiusOverride' '250'"), "Explode");
        Require(npcA.Npc.CurrentHealth == 1000f && npcB.Npc.CurrentHealth < 1000f,
            $"Line of sight did not block the blast behind a wall ({npcA.Npc.CurrentHealth}, {npcB.Npc.CurrentHealth}).");
        UnityEngine.Object.Destroy(blocker);
        var shield = new GameObject("Source explosion shield");
        shield.transform.position = Base(5) + Vector3.right * (100f * unit);
        shield.AddComponent<BoxCollider>().size = new Vector3(.4f, 3f, 3f);
        var shieldBody = shield.AddComponent<Rigidbody>();
        shieldBody.useGravity = false;
        shieldBody.mass = 175f;
        Place(npcA, Base(5) + Vector3.right * (200f * unit));
        Place(npcB, Base(5) + Vector3.left * (200f * unit));
        Physics.SyncTransforms();
        Send(Blast("ex_shield", Base(5), "'iMagnitude' '100' 'iRadiusOverride' '250'"), "Explode");
        Vector3 shieldSource = Base(5) + Vector3.up * unit;
        float open = Expected(100f, 250f, shieldSource, npcB.Npc.transform, npcB.Npc.WorldSpaceCenter());
        float soaked = Expected(100f, 250f, shieldSource, npcA.Npc.transform, npcA.Npc.WorldSpaceCenter()) * .5f;
        Require(Mathf.Abs(npcA.Npc.CurrentHealth - (1000f - soaked)) < .05f && Mathf.Abs(npcB.Npc.CurrentHealth - (1000f - open)) < .05f,
            $"A mid-mass prop did not absorb half the blast ({npcA.Npc.CurrentHealth}, {npcB.Npc.CurrentHealth}).");
        UnityEngine.Object.Destroy(shield);

        // func_break.cpp:265-279, 823-860 and props.cpp:100-160: blast scale, health, minhealthdmg and trigger-only.
        var breakCount = Counter("ex_cnt_break");
        var breakable = Move(Add("func_breakable", "ex_break", $"'health' '50' 'OnBreak' {Out("ex_cnt_break", 1000)}"), Base(6) + Vector3.right * (50f * unit));
        var strong = Move(Add("func_breakable", "ex_strong", "'health' '500'"), Base(6) + Vector3.left * (100f * unit));
        var inert = Move(Add("func_breakable", "ex_inert"), Base(6) + Vector3.forward * (50f * unit));
        var triggerOnly = Move(Add("func_breakable", "ex_trigger", "'health' '10' 'spawnflags' '1'"), Base(6) + Vector3.back * (50f * unit));
        var minimum = Move(Add("func_breakable", "ex_min", "'health' '20' 'minhealthdmg' '80'"), Base(6) + Vector3.right * (150f * unit));
        var breakProp = Move(Add("prop_physics", "ex_prop", $"'health' '50' 'OnBreak' {Out("ex_cnt_break", 2000)}"), Base(6) + Vector3.back * (80f * unit));
        var surfGlass = Move(Add("func_breakable_surf", "ex_surf_glass", $"'health' '999' 'OnBreak' {Out("ex_cnt_break", 4000)}"), Base(6) + Vector3.forward * (100f * unit));
        var surfTile = Move(Add("func_breakable_surf", "ex_surf_tile", $"'health' '1' 'surfacetype' '1' 'OnBreak' {Out("ex_cnt_break", 8000)}"), Base(6) + Vector3.left * (140f * unit));
        var dynamicProp = Move(Add("prop_dynamic", "ex_dynamic", $"'health' '40' 'OnBreak' {Out("ex_cnt_break", 16000)}"), Base(6) + Vector3.forward * (140f * unit));
        Physics.SyncTransforms();
        Send(Blast("ex_breakblast", Base(6), "'iMagnitude' '100' 'iRadiusOverride' '250'"), "Explode");
        Require(breakable.Removed && breakProp.Removed && surfGlass.Removed && dynamicProp.Removed && breakCount.Value == 23000f,
            $"A blast did not break the brush, prop, glass surface and dynamic prop at lethal damage ({breakCount.Value}).");
        Require(!strong.Removed && !inert.Removed && !triggerOnly.Removed && !minimum.Removed && !surfTile.Removed,
            "A blast broke a target that was too strong, unbreakable, trigger-only, below minhealthdmg or tile.");

        // baseentity.cpp:1804-1859 and takedamageinfo.cpp:301: prop impulse, skipped for DMG_GENERIC.
        SourceEntityIO.Actor PushProp(string name, Vector3 at, out GameObject obj)
        {
            obj = new GameObject("Source explosion " + name);
            obj.transform.position = at;
            obj.AddComponent<BoxCollider>().size = Vector3.one * .5f;
            obj.AddComponent<Rigidbody>().useGravity = false;
            Physics.SyncTransforms();
            return Prop(name, obj);
        }
        PushProp("ex_push", Base(7) + Vector3.right * (100f * unit), out var pushed);
        PushProp("ex_generic", Base(7) + Vector3.forward * 10f, out var unpushed);
        Vector3 pushedStart = pushed.transform.position;
        // takedamageinfo.cpp:301-322: impulse = min(adjusted damage * 300, 30000) with a 0.85..1.15 spread, in HU.
        float pushDamage = Expected(100f, 250f, Base(7) + Vector3.up * unit, pushed.transform, pushed.transform.position);
        float pushImpulse = Mathf.Min(pushDamage * 300f, 30000f) * unit;
        Send(Blast("ex_pushblast", Base(7), "'iMagnitude' '100' 'iRadiusOverride' '250'"), "Explode");
        await Awaitable.WaitForSecondsAsync(.15f);
        var pushedBody = pushed.GetComponent<Rigidbody>();
        float speed = pushedBody.linearVelocity.magnitude;
        Require(Vector3.Distance(pushed.transform.position, pushedStart) > .05f && speed >= pushImpulse * .84f && speed <= pushImpulse * 1.16f,
            $"The explosion pushed a 1 kg prop at {speed:0.#} m/s instead of {pushImpulse:0.#} m/s.");
        unpushed.transform.position = Base(7) + Vector3.left * (100f * unit);
        var genericGlass = Move(Add("func_breakable_surf", "ex_glass_generic", "'health' '1'"), Base(7) + Vector3.forward * (80f * unit));
        Physics.SyncTransforms();
        Vector3 unpushedStart = unpushed.transform.position;
        Send(Blast("ex_genericblast", Base(7), "'iMagnitude' '100' 'iRadiusOverride' '250' 'spawnflags' '16384'"), "Explode");
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(Vector3.Distance(unpushed.transform.position, unpushedStart) < .01f, "A DMG_GENERIC explosion still pushed a prop.");
        Require(!genericGlass.Removed, "A DMG_GENERIC explosion shattered a glass func_breakable_surf.");
        UnityEngine.Object.Destroy(pushed);
        UnityEngine.Object.Destroy(unpushed);

        // explode.cpp:258-262: the downward trace projects a scorch decal unless NODECAL is set.
        var floor = new GameObject("Source explosion floor");
        floor.transform.SetParent(geometry.Root.transform, false);
        floor.transform.position = Base(8) - Vector3.up * .1f;
        var floorMesh = new Mesh { name = "Source explosion floor" };
        floorMesh.vertices = new[] { new Vector3(-2f, 0f, -2f), new Vector3(2f, 0f, -2f), new Vector3(2f, 0f, 2f), new Vector3(-2f, 0f, 2f) };
        floorMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        floorMesh.RecalculateNormals();
        floorMesh.RecalculateBounds();
        floor.AddComponent<MeshFilter>().sharedMesh = floorMesh;
        var mapRenderer = geometry.Root.GetComponentInChildren<MeshRenderer>();
        floor.AddComponent<MeshRenderer>().sharedMaterial = mapRenderer ? mapRenderer.sharedMaterial : null;
        floor.AddComponent<MeshCollider>().sharedMesh = floorMesh;
        // explode.cpp:245 uses MASK_SOLID_BRUSHONLY: a physics prop between the entity and the floor must not catch the trace.
        var traceMask = new GameObject("Source explosion trace mask");
        traceMask.transform.position = Base(8) + Vector3.up * .1f;
        traceMask.AddComponent<BoxCollider>().size = new Vector3(.2f, .04f, .2f);
        traceMask.AddComponent<Rigidbody>().useGravity = false;
        Physics.SyncTransforms();
        int CountDecals() => floor.GetComponentsInChildren<MeshFilter>().Count(filter => filter.name.StartsWith("BSP decal", StringComparison.Ordinal));
        Send(Blast("ex_decal", Base(8), "'iMagnitude' '100' 'iRadiusOverride' '1' 'spawnflags' '1'"), "Explode");
        Require(CountDecals() > 0, "A surface explosion did not project a scorch decal on its trace target.");
        UnityEngine.Object.Destroy(traceMask);
        int decals = CountDecals();
        Send(Blast("ex_nodecal", Base(8), "'iMagnitude' '100' 'iRadiusOverride' '1' 'spawnflags' '17'"), "Explode");
        Require(CountDecals() == decals, "An explosion with NODECAL still projected a scorch decal.");
        UnityEngine.Object.Destroy(floor);

        // gamerules.cpp:334-340 and 367-372: blasts do not pass between air and water.
        var zoneObject = new GameObject("Source explosion water zone");
        zoneObject.layer = 2;
        zoneObject.transform.position = Base(9);
        var zone = zoneObject.AddComponent<BoxCollider>();
        zone.size = Vector3.one * 3f;
        zone.isTrigger = true;
        io.WaterPhysics.Add(zone);
        Physics.SyncTransforms();
        Place(npcA, Base(9) + Vector3.right * 1f);
        Place(npcB, Base(9) - Vector3.right * 2.5f);
        Physics.SyncTransforms();
        Send(Blast("ex_wet", Base(9), "'iMagnitude' '100' 'iRadiusOverride' '250'"), "Explode");
        Require(npcA.Npc.CurrentHealth < 1000f && npcB.Npc.CurrentHealth == 1000f,
            $"A submerged blast hit a dry target or missed a wet one ({npcA.Npc.CurrentHealth}, {npcB.Npc.CurrentHealth}).");
        Place(npcA, Base(9) + Vector3.right * 1f);
        Place(npcB, Base(9) + Vector3.right * 4f + Vector3.forward * 1f);
        Physics.SyncTransforms();
        Send(Blast("ex_dry", Base(9) + Vector3.right * 4f, "'iMagnitude' '100' 'iRadiusOverride' '250'"), "Explode");
        Require(npcA.Npc.CurrentHealth == 1000f && npcB.Npc.CurrentHealth < 1000f,
            $"A dry blast hit a submerged target or missed a dry one ({npcA.Npc.CurrentHealth}, {npcB.Npc.CurrentHealth}).");
        io.WaterPhysics.Remove(zone);
        UnityEngine.Object.Destroy(zoneObject);
        Physics.SyncTransforms();

        // gamerules.cpp:344-360: the player takes blast damage through GTHealth at body centre.
        Vector3 oldPlayer = player.transform.position;
        var healthObject = new GameObject("Source explosion health");
        var health = healthObject.AddComponent<GTHealth>();
        health.currentHealth = 100f;
        GTHealth.Instance = health;
        try
        {
            player.transform.position = Base(10) + Vector3.back * 2f;
            Physics.SyncTransforms();
            float playerHit = Expected(100f, 250f, Base(10) + Vector3.up * unit, playerCollider.transform, playerCollider.bounds.center);
            Send(Blast("ex_player", Base(10), "'iMagnitude' '100' 'iRadiusOverride' '250'"), "Explode");
            Require(Mathf.Abs(health.currentHealth - (100f - playerHit)) < .05f,
                $"The player took {100f - health.currentHealth:0.##} blast damage instead of {playerHit:0.##}.");
        }
        finally
        {
            GTHealth.Instance = null;
            player.transform.position = oldPlayer;
            Physics.SyncTransforms();
            UnityEngine.Object.Destroy(healthObject);
        }

        // gamerules.cpp:467-472: a non-world, non-physics blocker absorbs a quarter of the blast for the target behind it.
        Place(npcC, Base(11) + Vector3.forward * (100f * unit));
        Place(npcA, Base(11) + Vector3.forward * (200f * unit));
        Physics.SyncTransforms();
        Send(Blast("ex_npcblock", Base(11), "'iMagnitude' '100' 'iRadiusOverride' '250'"), "Explode");
        Vector3 guardSource = Base(11) + Vector3.up * unit;
        float guard = Expected(100f, 250f, guardSource, npcC.Npc.transform, npcC.Npc.WorldSpaceCenter());
        float covered = Expected(100f, 250f, guardSource, npcA.Npc.transform, npcA.Npc.WorldSpaceCenter()) * .75f;
        Require(Mathf.Abs(npcC.Npc.CurrentHealth - (1000f - guard)) < .05f && Mathf.Abs(npcA.Npc.CurrentHealth - (1000f - covered)) < .05f,
            $"An npc blocker did not absorb a quarter of the blast ({npcC.Npc.CurrentHealth}, {npcA.Npc.CurrentHealth}).");
        Debug.Log("Source explosions verified: outputs, removal, surface falloff, ignore, flags, line of sight, mass and npc absorption, breakables, prop impulse, scorch decals, water rules and player damage.");
    }

    private static async Awaitable VerifyPhysExplosions(SourceEntityIO io, SourceGeometry geometry, GameObject player, CapsuleCollider playerCollider)
    {
        const float unit = SourceBsp.Units;
        SourceEntityIO.Actor Add(string kind, string name, string keys = "", string at = "62000 62000 45000")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '{at}' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
        }
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);
        SourceEntityIO.Actor Counter(string name) => Add("math_counter", name, at: "0 0 9000");
        string Out(string counter, int add) => $"'{counter},Add,{add},0,-1'";
        Vector3 home = Add("info_target", "px_ref").Object.transform.position;
        // 600 m slots keep props launched by one check out of the next check area.
        Vector3 Base(float slot) => home + new Vector3(slot * 600f, 0f, 0f);
        SourceEntityIO.Actor Blast(string name, Vector3 at, string keys)
        {
            var actor = Add("env_physexplosion", name, keys);
            actor.Object.transform.position = at;
            return actor;
        }
        var debris = new System.Collections.Generic.List<GameObject>();
        SourceEntityIO.Actor Body(string kind, string name, Vector3 at, string keys = "")
        {
            var obj = new GameObject("Source phys explosion " + name);
            obj.transform.position = at;
            obj.AddComponent<BoxCollider>().size = Vector3.one * .4f;
            obj.AddComponent<Rigidbody>().useGravity = false;
            debris.Add(obj);
            Physics.SyncTransforms();
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '62000 62000 45000' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0], obj);
        }
        SourceEntityIO.Actor Prop(string name, Vector3 at, string keys = "") => Body("prop_physics", name, at, keys);
        SourceEntityIO.Actor Box(string name, Vector3 at, string keys = "") => Body("func_physbox", name, at, keys);

        // physobj.cpp:934-1001: NODAMAGE applies the impulse only, default radius is magnitude * 2.5.
        var push = Prop("px_push", Base(0) + Vector3.right * (100f * unit));
        var far = Prop("px_far", Base(0) + Vector3.left * (250f * unit));
        var safe = Prop("px_nodmg_break", Base(0) + Vector3.forward * (50f * unit), "'health' '5'");
        Physics.SyncTransforms();
        Send(Blast("px_blast_a", Base(0), "'magnitude' '80' 'radius' '200' 'spawnflags' '1'"), "Explode");
        await Awaitable.WaitForSecondsAsync(.15f);
        float nearImpulse = (80f - 100f * .4f) * 300f * unit;
        float nearSpeed = push.Object.GetComponent<Rigidbody>().linearVelocity.magnitude;
        Require(nearSpeed >= nearImpulse * .84f && nearSpeed <= nearImpulse * 1.16f,
            $"A NODAMAGE phys explosion pushed at {nearSpeed:0.#} m/s instead of {nearImpulse:0.#} m/s.");
        Require(far.Object.GetComponent<Rigidbody>().linearVelocity.sqrMagnitude < .0001f && !safe.Removed,
            "A NODAMAGE phys explosion reached past its radius or broke a prop.");

        // physobj.cpp:1046-1052 and func_break.cpp:157, props.cpp:880: damage breaks, force still applies.
        var breakCount = Counter("px_cnt_break");
        var breakable = Prop("px_break", Base(1) + Vector3.right * (100f * unit), $"'health' '20' 'OnBreak' {Out("px_cnt_break", 10)}");
        var tough = Prop("px_tough", Base(1) + Vector3.left * (100f * unit), "'health' '200'");
        var minimum = Prop("px_min", Base(1) + Vector3.forward * (100f * unit), "'health' '5' 'minhealthdmg' '50'");
        var box = Box("px_box", Base(1) + Vector3.back * (100f * unit), "'health' '48'");
        var npc = Add("npc_zombie", "px_npc", "'health' '1000'");
        io.Input(npc, "Spawn", "", player);
        npc.Npc.transform.position = Base(1) + Vector3.right * (150f * unit);
        npc.Npc.maxHealth = 1000f;
        npc.Npc.SetHealth(1000f);
        Physics.SyncTransforms();
        Send(Blast("px_blast_b", Base(1), "'magnitude' '80' 'radius' '200'"), "Explode");
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(breakable.Removed && breakCount.Value == 10f,
            $"A phys explosion did not break a prop at lethal damage ({breakCount.Value}).");
        Require(!tough.Removed && !minimum.Removed, "A phys explosion broke a prop above its health or below minhealthdmg.");
        Require(box.Removed, "A phys explosion did not apply the 1.25 brush damage scale to func_physbox.");
        Require(npc.Npc.CurrentHealth == 1000f, "A phys explosion damaged a non-physics npc.");
        float toughSpeed = tough.Object.GetComponent<Rigidbody>().linearVelocity.magnitude;
        Require(toughSpeed >= nearImpulse * .84f, $"A damaging phys explosion did not push its prop ({toughSpeed:0.#} m/s).");

        // physobj.cpp:965-968: RADIAL squashes the origin to the target height for distance and force.
        Vector3 tallSpot = Base(2) + Vector3.right * (100f * unit) + Vector3.up * (80f * unit);
        var tall = Prop("px_tall", tallSpot);
        Physics.SyncTransforms();
        Send(Blast("px_blast_c1", Base(2), "'magnitude' '80' 'radius' '200' 'spawnflags' '1'"), "Explode");
        await Awaitable.WaitForSecondsAsync(.15f);
        var tallBody = tall.Object.GetComponent<Rigidbody>();
        Vector3 flatVelocity = tallBody.linearVelocity;
        float flatExpected = (80f - Mathf.Sqrt(100f * 100f + 80f * 80f) * .4f) * 300f * unit;
        Require(flatVelocity.magnitude >= flatExpected * .84f && flatVelocity.magnitude <= flatExpected * 1.16f &&
            flatVelocity.y > flatVelocity.magnitude * .5f,
            $"A flat phys explosion gave the wrong height force ({flatVelocity}).");
        tallBody.linearVelocity = Vector3.zero;
        tall.Object.transform.position = tallSpot;
        Physics.SyncTransforms();
        Send(Blast("px_blast_c2", Base(2), "'magnitude' '80' 'radius' '200' 'spawnflags' '5'"), "Explode");
        await Awaitable.WaitForSecondsAsync(.15f);
        Vector3 radialVelocity = tallBody.linearVelocity;
        Require(radialVelocity.magnitude >= nearImpulse * .84f && radialVelocity.magnitude <= nearImpulse * 1.16f &&
            Mathf.Abs(radialVelocity.y) < radialVelocity.magnitude * .05f,
            $"A RADIAL phys explosion did not squash its origin to the target height ({radialVelocity}).");

        // physobj.cpp:959-976: TEST_LOS traces brushes only; inner_radius moves the trace start forward.
        var wall = new GameObject("Source phys explosion wall");
        wall.transform.position = Base(3) + Vector3.right * (50f * unit);
        wall.AddComponent<BoxCollider>().size = new Vector3(.1f, 2f, 2f);
        debris.Add(wall);
        var blocked = Prop("px_los", Base(3) + Vector3.right * (120f * unit));
        Physics.SyncTransforms();
        Send(Blast("px_blast_d1", Base(3), "'magnitude' '80' 'radius' '200' 'spawnflags' '9'"), "Explode");
        await Awaitable.WaitForSecondsAsync(.15f);
        var blockedBody = blocked.Object.GetComponent<Rigidbody>();
        Require(blockedBody.linearVelocity.sqrMagnitude < .0001f, "A TEST_LOS phys explosion pushed a prop through a wall.");
        Send(Blast("px_blast_d2", Base(3), "'magnitude' '80' 'radius' '200' 'inner_radius' '80' 'spawnflags' '9'"), "Explode");
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(blockedBody.linearVelocity.magnitude >= (80f - 120f * .4f) * 300f * unit * .84f,
            $"An inner_radius trace did not start past the wall ({blockedBody.linearVelocity.magnitude:0.#} m/s).");

        // physobj.cpp:900-919: targetentityname tries a name first, then the same text as a classname within radius.
        var named = Prop("px_named", Base(4) + Vector3.right * (100f * unit));
        var other = Prop("px_other", Base(4) + Vector3.left * (100f * unit));
        Physics.SyncTransforms();
        Send(Blast("px_blast_e1", Base(4), "'magnitude' '80' 'radius' '200' 'spawnflags' '1' 'targetentityname' 'px_named'"), "Explode");
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(named.Object.GetComponent<Rigidbody>().linearVelocity.magnitude > 1f && other.Object.GetComponent<Rigidbody>().linearVelocity.sqrMagnitude < .0001f,
            $"targetentityname did not limit the blast to the named prop (named {named.Object.GetComponent<Rigidbody>().linearVelocity}, other {other.Object.GetComponent<Rigidbody>().linearVelocity}).");
        var classNear = Prop("px_class_near", Base(5) + Vector3.right * (50f * unit));
        var classFar = Prop("px_class_far", Base(5) + Vector3.left * (140f * unit));
        Physics.SyncTransforms();
        Send(Blast("px_blast_e2", Base(5), "'magnitude' '80' 'radius' '100' 'spawnflags' '1' 'targetentityname' 'prop_physics'"), "Explode");
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(classNear.Object.GetComponent<Rigidbody>().linearVelocity.magnitude > 1f && classFar.Object.GetComponent<Rigidbody>().linearVelocity.sqrMagnitude < .0001f,
            "targetentityname class fallback ignored the search radius.");

        // physobj.cpp:999-1044: PUSH_PLAYER adds base velocity and fires OnPushedPlayer instead of damage.
        var pushedCount = Counter("px_cnt_pushed");
        var rig = GorillaLocomotion.GTPlayer.Instance;
        var oldRigBody = rig.playerRigidBody;
        var oldPlayer = player.transform.position;
        var fake = new GameObject("Source phys explosion player");
        fake.transform.position = Base(6) + Vector3.right * (175f * unit);
        var fakeCollider = fake.AddComponent<CapsuleCollider>();
        var fakeBody = fake.AddComponent<Rigidbody>();
        fakeBody.useGravity = false;
        rig.playerRigidBody = fakeBody;
        io.PollPlayer(fakeCollider);
        Physics.SyncTransforms();
        try
        {
            Send(Blast("px_blast_f1", Base(6), $"'magnitude' '80' 'radius' '200' 'spawnflags' '3' 'OnPushedPlayer' {Out("px_cnt_pushed", 1)}"), "Explode");
            float expectedPush = 80f * .5f * 2f * unit;
            Vector3 velocity = fakeBody.linearVelocity;
            Require(pushedCount.Value == 1f && velocity.x >= expectedPush * .99f && velocity.x <= expectedPush * 1.01f &&
                Mathf.Abs(velocity.y) < .001f && Mathf.Abs(velocity.z) < .001f,
                $"Player push velocity was {velocity} with {pushedCount.Value} outputs instead of {expectedPush:0.###} m/s along +x.");
            fakeBody.linearVelocity = Vector3.zero;
            Send(Blast("px_blast_f2", Base(6), "'magnitude' '80' 'radius' '200' 'spawnflags' '1'"), "Explode");
            Require(fakeBody.linearVelocity == Vector3.zero && pushedCount.Value == 1f,
                "A phys explosion without PUSH_PLAYER still pushed the player.");
            fake.transform.position = Base(6) + Vector3.right * (260f * unit);
            Physics.SyncTransforms();
            Send(Blast("px_blast_f3", Base(6), $"'magnitude' '80' 'radius' '200' 'spawnflags' '3' 'OnPushedPlayer' {Out("px_cnt_pushed", 2)}"), "Explode");
            Require(fakeBody.linearVelocity == Vector3.zero && pushedCount.Value == 1f,
                "A PUSH_PLAYER blast outside its radius still pushed the player.");
            fake.transform.position = Base(6) + Vector3.right * (100f * unit);
            Physics.SyncTransforms();
            Send(Blast("px_blast_f4", Base(6), $"'magnitude' '80' 'radius' '200' 'spawnflags' '3' 'targetentityname' 'px_named' 'OnPushedPlayer' {Out("px_cnt_pushed", 4)}"), "Explode");
            Require(fakeBody.linearVelocity == Vector3.zero && pushedCount.Value == 1f,
                "A named PUSH_PLAYER blast also took the player.");
        }
        finally
        {
            rig.playerRigidBody = oldRigBody;
            io.PollPlayer(playerCollider);
            player.transform.position = oldPlayer;
            Physics.SyncTransforms();
            UnityEngine.Object.Destroy(fake);
        }
        foreach (var obj in debris) UnityEngine.Object.Destroy(obj);
        Debug.Log("Source physical explosions verified: impulse, radius, damage, breakables, radial, line of sight, inner radius, name and class filters, player push and output.");
    }

    private static async Awaitable VerifySparks(SourceEntityIO io)
    {
        SourceEntityIO.Actor Add(string kind, string name, string keys = "")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '0 0 9000' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace((char)39, (char)34))[0]);
        }
        SourceEntityIO.Actor Counter(string name) => Add("math_counter", name);
        string Out(string counter, int add) => $"'{counter},Add,{add},0,-1'";
        void Send(SourceEntityIO.Actor actor, string command) => io.Input(actor, command, "", null);
        async Awaitable<bool> Until(System.Func<bool> ready, float timeout)
        {
            for (float waited = 0f; waited < timeout; waited += .02f)
            {
                if (ready()) return true;
                await Awaitable.WaitForSecondsAsync(.02f);
            }
            return ready();
        }

        // EnvSpark.cpp:62-99: defaults are 1 and 1; without START_ON the spawn think time is set but nothing thinks.
        var plain = Add("env_spark", "sp_plain");
        Require(plain.Spark != null && plain.Spark.Magnitude == 1 && plain.Spark.Trail == 1 && !plain.Spark.Thinking,
            "env_spark did not take its default magnitude, trail length or off state.");
        var onceCount = Counter("sp_cnt_once");
        var once = Add("env_spark", "sp_once", $"'Magnitude' '2' 'TrailLength' '3' 'OnSpark' {Out("sp_cnt_once", 1)}");
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(once.Spark.Magnitude == 2 && once.Spark.Trail == 3 && once.Spark.Count == 0 && onceCount.Value == 0f,
            "An env_spark without START_ON sparked by itself.");

        // EnvSpark.cpp:158-162: SparkOnce thinks once, fires OnSpark and sets the next think time to TICK_NEVER_THINK.
        Send(once, "SparkOnce");
        Require(once.Spark.Count == 1 && onceCount.Value == 1f && once.Spark.NextThink < 0f,
            "SparkOnce did not spark once or reset the next think time.");
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(once.Spark.Count == 1 && onceCount.Value == 1f, "SparkOnce kept sparking after one burst.");

        // EnvSpark.cpp:183-193: ToggleSpark starts only after TICK_NEVER_THINK and otherwise stops.
        Send(once, "ToggleSpark");
        Require(await Until(() => once.Spark.Count >= 2, .5f) && once.Spark.Thinking,
            "ToggleSpark after SparkOnce did not start the spark.");
        Send(once, "ToggleSpark");
        float stopped = once.Spark.Count;
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(!once.Spark.Thinking && once.Spark.Count == stopped, "ToggleSpark did not stop the running spark.");

        // EnvSpark.cpp:117-136, 149-153: StartSpark thinks at once and MaxDelay 0 gives a spark every 0.1 s.
        var rapid = Add("env_spark", "sp_rapid", "'MaxDelay' '0' 'Magnitude' '1' 'TrailLength' '1'");
        Send(rapid, "StartSpark");
        Require(await Until(() => rapid.Spark.Count >= 1, .5f), "StartSpark did not spark at the current time.");
        Require(await Until(() => rapid.Spark.Count >= 4, 1.2f),
            $"A MaxDelay 0 spark fired only {rapid.Spark.Count} times in about a second.");
        Send(rapid, "StopSpark");
        float rapidStopped = rapid.Spark.Count;
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(rapid.Spark.Count == rapidStopped, "StopSpark did not stop the spark.");

        // EnvSpark.cpp:158-162: SparkOnce on a running spark sets TICK_NEVER_THINK and stops it; ToggleSpark starts again.
        Send(rapid, "StartSpark");
        Require(await Until(() => rapid.Spark.Count > rapidStopped, .5f), "StartSpark did not restart a stopped spark.");
        float beforeOnce = rapid.Spark.Count;
        Send(rapid, "SparkOnce");
        Require(rapid.Spark.Count == beforeOnce + 1 && rapid.Spark.NextThink < 0f,
            "SparkOnce on a running spark did not spark once or set TICK_NEVER_THINK.");
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(rapid.Spark.Count == beforeOnce + 1, "A running spark kept sparking after SparkOnce.");
        Send(rapid, "ToggleSpark");
        Require(await Until(() => rapid.Spark.Count > beforeOnce + 1, .5f), "ToggleSpark did not restart after SparkOnce.");
        Send(rapid, "StopSpark");

        // EnvSpark.cpp:77-82: START_ON thinks first at 0.1 + rand(0, 1.5), then at the MaxDelay interval.
        var on = Add("env_spark", "sp_on", "'spawnflags' '64' 'MaxDelay' '0'");
        Require(on.Spark.Thinking && on.Spark.Count == 0 && on.Spark.NextThink > Time.time + .05f && on.Spark.NextThink <= Time.time + 1.7f,
            "A START_ON env_spark did not wait 0.1 to 1.6 s for its first spark.");
        Require(await Until(() => on.Spark.Count >= 1, 2f), "A START_ON env_spark never sparked.");
        float first = on.Spark.Count;
        Require(await Until(() => on.Spark.Count >= first + 2, 1.2f), "A START_ON env_spark did not keep its 0.1 s interval.");
        Send(on, "StopSpark");

        // EnvSpark.cpp:121-135: DIRECTIONAL uses the entity angles, GLOW adds a 0.2 s glow sprite, SILENT drops the sound.
        var directional = Add("env_spark", "sp_directional", "'spawnflags' '512' 'angles' '0 90 0'");
        Send(directional, "SparkOnce");
        Require(Vector3.Dot(directional.Spark.Direction, Vector3.forward) > .999f,
            $"An env_spark with angles 0 90 0 sparked along {directional.Spark.Direction} instead of +z.");
        Require(once.Spark.Direction == Vector3.zero, "A plain env_spark sparked along a direction.");
        var glow = Add("env_spark", "sp_glow", "'spawnflags' '128'");
        Send(glow, "SparkOnce");
        Require(io.transform.Find("Source spark glow"), "A GLOW env_spark did not create its glow sprite.");
        var silent = Add("env_spark", "sp_silent", "'spawnflags' '256'");
        Send(silent, "SparkOnce");
        Require(silent.Spark.Count == 1, "A SILENT env_spark did not spark.");
        Require(await Until(() => !io.transform.Find("Source spark glow"), 1.2f),
            "The env_spark glow sprite lived longer than 0.2 s.");
        Debug.Log("Source sparks verified: defaults, start on, MaxDelay, directional, glow, silence, SparkOnce, StartSpark, StopSpark, ToggleSpark and OnSpark.");
    }

    private static async Awaitable VerifyBeams(SourceEntityIO io, GameObject player)
    {
        const float unit = SourceBsp.Units;
        SourceEntityIO.Actor Add(string kind, string name, string keys = "")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '40000 40000 45000' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace((char)39, (char)34))[0]);
        }
        SourceEntityIO.Actor Counter(string name) => Add("math_counter", name);
        string Out(string counter, int add) => $"'{counter},Add,{add},0,-1'";
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);
        async Awaitable<bool> Until(System.Func<bool> ready, float timeout)
        {
            for (float waited = 0f; waited < timeout; waited += .02f)
            {
                if (ready()) return true;
                await Awaitable.WaitForSecondsAsync(.02f);
            }
            return ready();
        }
        Vector3 home = Add("info_target", "bm_ref").Object.transform.position;
        Vector3 Base(float slot) => home + new Vector3(slot * 20f, 0f, 0f);
        void Place(SourceEntityIO.Actor actor, Vector3 at) => actor.Object.transform.position = at;

        Vector3 mid = Base(0);
        var start = Add("info_target", "bm_start");
        var end = Add("info_target", "bm_end");
        Place(start, mid + Vector3.left * (150f * unit));
        Place(end, mid + Vector3.right * (150f * unit));
        var beam = Add("env_beam", "bm_beam", $"'LightningStart' 'bm_start' 'LightningEnd' 'bm_end' 'texture' 'sprites/laserbeam.spr' 'BoltWidth' '4' 'NoiseAmplitude' '10' 'TextureScroll' '35' 'damage' '500' 'spawnflags' '1'");
        Require(beam.Beam != null && beam.Beam.Active && beam.Beam.Width == 4f && beam.Beam.EndWidth == 4f &&
            beam.Beam.Noise == 10f && beam.Beam.Color.a > .99f, "env_beam did not bind its keys or start on with START_ON.");
        var tex = Add("env_beam", "bm_taper", "'texture' 'sprites/laserbeam.spr' 'BoltWidth' '3' 'spawnflags' '513'");
        Require(tex.Beam.EndWidth == 0f && tex.Beam.Width == 3f, "SF_BEAM_TAPEROUT did not taper the end width.");
        var noise = Add("env_beam", "bm_noise", "'texture' 'sprites/laserbeam.spr' 'NoiseAmplitude' '999'");
        Require(Mathf.Approximately(noise.Beam.Noise, 64f), "env_beam did not clamp the noise amplitude to 64.");
        var gone = Add("env_beam", "bm_gone", "'LightningStart' 'bm_start' 'LightningEnd' 'bm_end'");
        Require(gone.Removed && gone.Beam == null, "An env_beam without a texture did not remove itself.");

        io.BindVisuals(new[] { beam, tex, noise });
        Require(beam.Beam.Visual != null && beam.Beam.Line != null, "env_beam did not build its beam visual.");
        Physics.SyncTransforms();
        Send(beam, "TurnOff");
        Require(!beam.Beam.Active && !beam.Beam.Line.enabled, "env_beam TurnOff left the beam active.");
        Send(beam, "TurnOn");
        Require(beam.Beam.Active && beam.Beam.Line.enabled, "env_beam TurnOn did not restore the beam.");
        Send(beam, "Toggle");
        Require(!beam.Beam.Active, "env_beam Toggle did not turn the beam off.");
        Send(beam, "Toggle");
        Require(beam.Beam.Active, "env_beam Toggle did not turn the beam back on.");

        var orphan = Add("env_beam", "bm_orphan", "'LightningStart' 'bm_missing' 'LightningEnd' 'bm_end' 'texture' 'sprites/laserbeam.spr' 'spawnflags' '1'");
        io.BindVisuals(new[] { orphan });
        io.UpdateBeams();
        Require(orphan.Beam.Active && orphan.Beam.Line != null && !orphan.Beam.Line.enabled,
            "An env_beam with a missing start entity drew a beam.");

        // shared/beam_shared.cpp:769-807: damage ticks every 0.1 s and breaks a weak func_breakable in the line.
        var wall = new GameObject("Source beam wall");
        wall.transform.position = mid;
        wall.AddComponent<BoxCollider>().size = new Vector3(.25f, 2f, 2f);
        var wallActor = io.Add(SourceBsp.ReadEntities(
            "{ 'classname' 'func_breakable' 'targetname' 'bm_wall' 'health' '25' 'origin' '40000 40000 45000' }"
            .Replace((char)39, (char)34))[0], wall);
        Physics.SyncTransforms();
        Send(beam, "TurnOff");
        Send(beam, "TurnOn");
        Require(await Until(() => wallActor.Removed, .6f), "The env_beam damage tick did not break a func_breakable in its line.");

        // server/EnvBeam.cpp:581-625: TouchType 4 fires OnTouchedByEntity for a physics prop, unless a filter rejects it.
        Vector3 touchAt = Base(1);
        var touchStart = Add("info_target", "bm_tstart");
        var touchEnd = Add("info_target", "bm_tend");
        Place(touchStart, touchAt + Vector3.left * (150f * unit));
        Place(touchEnd, touchAt + Vector3.right * (150f * unit));
        var prop = GameObject.CreatePrimitive(PrimitiveType.Cube);
        prop.transform.position = touchAt;
        prop.transform.localScale = Vector3.one * .4f;
        prop.AddComponent<Rigidbody>().useGravity = false;
        var touchCount = Counter("bm_cnt_touch");
        var touchBeam = Add("env_beam", "bm_touch", $"'LightningStart' 'bm_tstart' 'LightningEnd' 'bm_tend' 'texture' 'sprites/laserbeam.spr' 'TouchType' '4' 'spawnflags' '1' 'OnTouchedByEntity' {Out("bm_cnt_touch", 1)}");
        var rejectFilter = Add("filter_activator_name", "bm_reject", "'filtername' 'not_the_prop'");
        var rejectBeam = Add("env_beam", "bm_reject_beam", $"'LightningStart' 'bm_tstart' 'LightningEnd' 'bm_tend' 'texture' 'sprites/laserbeam.spr' 'TouchType' '4' 'filtername' 'bm_reject' 'spawnflags' '1' 'OnTouchedByEntity' {Out("bm_cnt_touch", 100)}");
        Physics.SyncTransforms();
        io.BindVisuals(new[] { touchBeam, rejectBeam });
        Require(await Until(() => touchBeam.Beam.Touches >= 1 && touchCount.Value >= 1f, .6f),
            "An env_beam with TouchType 4 did not fire OnTouchedByEntity for a physics prop.");
        Require(rejectBeam.Beam.Touches == 0 && touchCount.Value < 100f, "An env_beam filtername did not reject a touch.");
        UnityEngine.Object.Destroy(prop);

        // EnvBeam.cpp:355-445: a life beam starts one second late, StrikeOnce hits at once and refires after life + restrike.
        var pulse = Add("env_beam", "bm_pulse", "'LightningStart' 'bm_start' 'LightningEnd' 'bm_end' 'texture' 'sprites/laserbeam.spr' 'life' '0.15' 'StrikeTime' '0.1' 'spawnflags' '1'");
        Require(!pulse.Beam.Active && pulse.Beam.NextStrike > Time.time + .5f && pulse.Beam.Strikes == 0,
            "A life env_beam did not start inactive with its one second delay.");
        io.BindVisuals(new[] { pulse });
        Send(pulse, "StrikeOnce");
        Require(pulse.Beam.Strikes == 1 && !pulse.Beam.Active, "env_beam StrikeOnce did not strike without staying active.");
        pulse.Beam.NextStrike = Time.time - .01f;
        io.UpdateBeams();
        Require(pulse.Beam.Strikes == 2 && pulse.Beam.NextStrike > Time.time + .2f && pulse.Beam.NextStrike <= Time.time + .35f,
            "A life env_beam did not refire after life + StrikeTime.");
        Send(pulse, "TurnOff");

        // server/EnvLaser.cpp:35-190: the laser traces from its origin to LaserTarget, stops on walls, ticks damage and obeys START_ON.
        Vector3 laserAt = Base(2);
        var laserTarget = Add("info_target", "bm_ltarget");
        Place(laserTarget, laserAt + Vector3.right * (200f * unit));
        var laser = Add("env_laser", "bm_laser", "'texture' 'sprites/lgtning.spr' 'width' '5' 'NoiseAmplitude' '4' 'LaserTarget' 'bm_ltarget' 'damage' '0' 'spawnflags' '1'");
        Place(laser, laserAt);
        io.BindVisuals(new[] { laser });
        Require(laser.Beam.Active && laser.Beam.Width == 5f && laser.Beam.EndWidth == 5f &&
            Vector3.Distance(laser.Beam.EndPoint, laserTarget.Object.transform.position) < .01f,
            "env_laser did not start on or reach its LaserTarget.");
        var laserBlock = new GameObject("Source laser block");
        laserBlock.transform.position = laserAt + Vector3.right * (100f * unit);
        laserBlock.AddComponent<BoxCollider>().size = new Vector3(.25f, 2f, 2f);
        Physics.SyncTransforms();
        io.UpdateBeams();
        float expected = laserAt.x + 100f * unit - .125f;
        Require(Mathf.Abs(laser.Beam.EndPoint.x - expected) < .02f && laser.Beam.EndPoint.x < laserTarget.Object.transform.position.x,
            $"env_laser did not stop at a wall ({laser.Beam.EndPoint.x} vs {expected}).");
        Send(laser, "TurnOff");
        Require(!laser.Beam.Active && !laser.Beam.Line.enabled, "env_laser TurnOff left the laser on.");
        Send(laser, "TurnOn");
        Require(laser.Beam.Active && laser.Beam.Line.enabled, "env_laser TurnOn did not restore the laser.");
        Send(laser, "Toggle");
        Require(!laser.Beam.Active, "env_laser Toggle did not turn the laser off.");
        var offLaser = Add("env_laser", "bm_laser_off", "'texture' 'sprites/lgtning.spr' 'LaserTarget' 'bm_ltarget'");
        Require(!offLaser.Beam.Active, "A named env_laser without START_ON started on.");
        UnityEngine.Object.Destroy(laserBlock);

        Vector3 burnAt = Base(3);
        var burnTarget = Add("info_target", "bm_burn_target");
        Place(burnTarget, burnAt + Vector3.right * (200f * unit));
        var burnWall = new GameObject("Source laser burn wall");
        burnWall.transform.position = burnAt + Vector3.right * (100f * unit);
        burnWall.AddComponent<BoxCollider>().size = new Vector3(.25f, 2f, 2f);
        var burnActor = io.Add(SourceBsp.ReadEntities(
            "{ 'classname' 'func_breakable' 'targetname' 'bm_burn' 'health' '5' 'origin' '40000 40000 45000' }"
            .Replace((char)39, (char)34))[0], burnWall);
        var burnLaser = Add("env_laser", "", "'texture' 'sprites/lgtning.spr' 'LaserTarget' 'bm_burn_target' 'damage' '200'");
        Place(burnLaser, burnAt);
        io.BindVisuals(new[] { burnLaser });
        Physics.SyncTransforms();
        Require(await Until(() => burnActor.Removed, .8f), "The env_laser damage tick did not break a func_breakable in its line.");
        UnityEngine.Object.Destroy(wall);
        UnityEngine.Object.Destroy(burnWall);
        Debug.Log("Source beams verified: env_beam start flags, taper, noise clamp, missing texture, toggles, damage tick, touch filter, refire and env_laser tracing, blocking and damage.");
    }

    private static void VerifyVisualFx(SourceEntityIO io, GameObject player)
    {
        const float unit = SourceBsp.Units;
        SourceEntityIO.Actor Add(string kind, string name, string keys = "", GameObject obj = null)
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '40000 40000 46000' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace((char)39, (char)34))[0], obj);
        }
        Vector3 home = Add("info_target", "vf_ref").Object.transform.position;
        Vector3 Base(float slot) => home + new Vector3(slot * 15f, 0f, 0f);

        // server/lightglow.cpp:47-136 and client/c_lightglow.cpp:15-39: glow fade, scale, tint and color input.
        var glow = Add("env_lightglow", "vf_glow", "'HorizontalGlowSize' '16' 'VerticalGlowSize' '40' 'MinDist' '100' 'MaxDist' '400' 'OuterMaxDist' '800' 'HDRColorScale' '0.5' 'rendercolor' '200 100 50' 'GlowProxySize' '2'");
        Vector3 gpos = Base(0);
        glow.Object.transform.position = gpos;
        io.BindVisuals(new[] { glow });
        Require(glow.Glow != null && glow.Glow.Renderer != null && glow.Glow.Material != null,
            "env_lightglow did not build its glow quad.");
        var glowMat = glow.Glow.Material;
        io.UpdateGlows(gpos + Vector3.forward * (50f * unit));
        Require(!glow.Glow.Visible && !glow.Glow.Renderer.enabled, "env_lightglow showed inside MinDist.");
        io.UpdateGlows(gpos + Vector3.forward * (250f * unit));
        float expectedScale = 16f * (250f * unit) / 50f;
        Require(glow.Glow.Visible && glow.Glow.Renderer.enabled &&
            Mathf.Abs(glow.Glow.Object.transform.localScale.x - expectedScale) < .001f &&
            Mathf.Abs(glow.Glow.Object.transform.localScale.y - 40f * (250f * unit) / 50f) < .001f,
            "env_lightglow did not scale with distance.");
        Require(Mathf.Abs(glowMat.GetFloat("_Opacity") - .5f) < .01f &&
            Mathf.Abs(glowMat.GetVector("_SourceTint").x - (200f / 255f) * .5f) < .01f,
            "env_lightglow fade or HDR tint was wrong between MinDist and MaxDist.");
        io.UpdateGlows(gpos + Vector3.forward * (600f * unit));
        Require(glow.Glow.Visible && Mathf.Abs(glowMat.GetFloat("_Opacity") - .5f) < .01f,
            "env_lightglow outer fade was wrong between MaxDist and OuterMaxDist.");
        io.UpdateGlows(gpos + Vector3.forward * (900f * unit));
        Require(!glow.Glow.Visible && !glow.Glow.Renderer.enabled, "env_lightglow stayed visible past OuterMaxDist.");
        io.Input(glow, "Color", "10 20 30 255", player);
        io.UpdateGlows(gpos + Vector3.forward * (250f * unit));
        Require(Mathf.Abs(glowMat.GetVector("_SourceTint").z - (30f / 255f) * .5f) < .01f,
            "env_lightglow Color input did not update the tint.");
        var directional = Add("env_lightglow", "vf_dir", "'spawnflags' '1' 'angles' '0 0 0' 'HorizontalGlowSize' '16' 'VerticalGlowSize' '16' 'MinDist' '0' 'MaxDist' '400'");
        Vector3 dpos = Base(1);
        directional.Object.transform.position = dpos;
        io.BindVisuals(new[] { directional });
        io.UpdateGlows(dpos + Vector3.right * (200f * unit));
        Require(directional.Glow.Visible, "A directional env_lightglow was hidden on its facing side.");
        io.UpdateGlows(dpos - Vector3.right * (200f * unit));
        Require(!directional.Glow.Visible, "A directional env_lightglow showed from behind.");

        // server/func_lod.cpp:36-107: DisappearDist hides the renderer, a nonzero Solid key clears solidity.
        var lodCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lodCube.transform.position = Base(2);
        var lod = Add("func_lod", "vf_lod", "'DisappearDist' '1000' 'solid' '0'", lodCube);
        io.BindVisuals(new[] { lod });
        var lodRenderer = lodCube.GetComponent<Renderer>();
        var lodCollider = lodCube.GetComponent<Collider>();
        Vector3 nearView = Base(2) + Vector3.right * 10f;
        io.UpdateLods(nearView);
        Require(lodRenderer.enabled && lodCollider.enabled,
            $"func_lod hid or unsolidified a near brush (renderer {lodRenderer.enabled}, collider {lodCollider.enabled}, dist {Vector3.Distance(nearView, lodCollider.bounds.ClosestPoint(nearView))}, lod {lod.LodDistance}, pos {lodCube.transform.position}, view {nearView}).");
        io.UpdateLods(Base(2) + Vector3.right * 30f);
        Require(!lodRenderer.enabled && lodCollider.enabled,
            "func_lod did not hide the renderer past DisappearDist or disabled its collision.");
        var solidCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        solidCube.transform.position = Base(3);
        var solidLod = Add("func_lod", "vf_lod_solid", "'DisappearDist' '1000' 'solid' '1'", solidCube);
        io.BindVisuals(new[] { solidLod });
        Require(!solidCube.GetComponent<Collider>().enabled, "func_lod Solid 1 did not make the brush non-solid.");
        UnityEngine.Object.Destroy(lodCube);
        UnityEngine.Object.Destroy(solidCube);

        // server/hl2/ar2_explosion.cpp:96-112: Explode runs the dust effect and can fire again.
        var ar2 = Add("env_ar2explosion", "vf_ar2", "'material' 'particle/particle_noisesphere'");
        io.Input(ar2, "Explode", "", player);
        Require(ar2.Value == 1f, "env_ar2explosion Explode did not run.");
        io.Input(ar2, "Explode", "", player);
        Require(ar2.Value == 2f, "env_ar2explosion Explode was not repeatable.");
        Debug.Log("Source visual fx verified: light glow fade, distance scale, HDR tint, color input, directional side, func_lod distance and solidity, ar2 explosion.");
    }

    private static async Awaitable VerifySteam(SourceEntityIO io)
    {
        SourceEntityIO.Actor Add(string kind, string name, string keys = "")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '0 0 9000' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace((char)39, (char)34))[0]);
        }
        var off = Add("env_steam", "st_off", "'StartSize' '25' 'EndSize' '40' 'Speed' '180' 'SpreadSpeed' '30' 'Rate' '40' 'JetLength' '80' 'Type' '0' 'InitialState' '0' 'rendercolor' '164 164 164' 'renderamt' '128'");
        var on = Add("env_steam", "st_on", "'StartSize' '25' 'EndSize' '40' 'Speed' '180' 'SpreadSpeed' '30' 'Rate' '40' 'JetLength' '80' 'Type' '0' 'InitialState' '1' 'rendercolor' '164 164 164' 'renderamt' '128'");
        Require(!off.Steam.Emit && on.Steam.Emit && on.Steam.StartSize == 25f && on.Steam.EndSize == 40f &&
            on.Steam.Speed == 180f && on.Steam.Spread == 30f && on.Steam.Rate == 40f && on.Steam.JetLength == 80f &&
            Mathf.Abs(on.Steam.Alpha - 128f / 255f) < .01f, "env_steam keys or InitialState did not bind.");
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(on.Steam.Emitted >= 4 && off.Steam.Emitted == 0,
            $"env_steam emitted {on.Steam.Emitted} particles when on and {off.Steam.Emitted} when off.");
        io.Input(off, "TurnOn", "", null);
        Require(off.Steam.Emit, "env_steam TurnOn did not start the jet.");
        float before = off.Steam.Emitted;
        await Awaitable.WaitForSecondsAsync(.2f);
        Require(off.Steam.Emitted > before, "A running env_steam emitted no particles.");
        io.Input(off, "TurnOff", "", null);
        float stopped = off.Steam.Emitted;
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(!off.Steam.Emit && off.Steam.Emitted == stopped, "env_steam TurnOff left the jet emitting.");
        io.Input(off, "Toggle", "", null);
        Require(off.Steam.Emit, "env_steam Toggle did not turn the jet on.");
        io.Input(off, "Toggle", "", null);
        Require(!off.Steam.Emit, "env_steam Toggle did not turn the jet off.");
        io.Input(off, "JetLength", "120", null);
        io.Input(off, "Speed", "200", null);
        io.Input(off, "SpreadSpeed", "10", null);
        io.Input(off, "Rate", "50", null);
        Require(off.Steam.JetLength == 120f && off.Steam.Speed == 200f && off.Steam.Spread == 10f && off.Steam.Rate == 50f,
            "env_steam key inputs did not update the jet.");
        Debug.Log("Source steam verified: keys, InitialState, TurnOn, TurnOff, Toggle, key inputs and emission rate.");
    }

    private static void VerifyAutoSave(SourceEntityIO io, GameObject player)
    {
        SourceEntityIO.Actor Add(string kind, string name, string keys = "")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '0 0 9000' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace((char)39, (char)34))[0]);
        }
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);
        string Out(string counter, int add) => $"'{counter},Add,{add},0,-1'";

        // server/logic_achievement.cpp:136-181: OnFired fires only with an event id and while enabled.
        var achCount = Add("math_counter", "as_ach_count");
        var ach = Add("logic_achievement", "as_ach", $"'AchievementEvent' 'ACHIEVEMENT_EVENT_TEST' 'OnFired' {Out("as_ach_count", 32)}");
        var achOff = Add("logic_achievement", "as_ach_off", $"'StartDisabled' '1' 'AchievementEvent' 'ACHIEVEMENT_EVENT_OFF' 'OnFired' {Out("as_ach_count", 64)}");
        var achEmpty = Add("logic_achievement", "as_ach_empty", $"'OnFired' {Out("as_ach_count", 128)}");
        Send(ach, "FireEvent");
        Send(achOff, "FireEvent");
        Send(achEmpty, "FireEvent");
        Require(ach.Value == 1f && achCount.Value == 32f && achOff.Value == 0f && achEmpty.Value == 0f,
            "logic_achievement fired while disabled or without an event id, or missed OnFired.");
        Send(achOff, "Toggle");
        Send(achOff, "FireEvent");
        Require(achOff.Enabled && achOff.Value == 1f && achCount.Value == 96f, "logic_achievement Toggle did not enable the entity.");
        Send(ach, "Disable");
        Send(ach, "FireEvent");
        Require(!ach.Enabled && ach.Value == 1f && achCount.Value == 96f, "logic_achievement Disable still fired OnFired.");
        Send(ach, "Enable");
        Send(ach, "FireEvent");
        Require(ach.Enabled && ach.Value == 2f && achCount.Value == 128f, "logic_achievement Enable did not restore FireEvent.");

        var oldHealth = GTHealth.Instance;
        var hud = new GameObject("Source autosave health").AddComponent<GTHealth>();
        GTHealth.Instance = hud;
        try
        {
            // server/logicentities.cpp:2411-2455: Save and SaveDangerous thresholds, timers and the prior safe commit.
            var save = Add("logic_autosave", "as_save", "'MinimumHitPoints' '30'");
            hud.currentHealth = 50f;
            Send(save, "Save");
            Require(save.AutoSave.Count == 1 && save.AutoSave.DangerousCount == 0, "logic_autosave Save did not record a request.");
            hud.currentHealth = 20f;
            Send(save, "SaveDangerous", "5");
            Require(save.AutoSave.Count == 1, "logic_autosave SaveDangerous ignored MinimumHitPoints.");
            hud.currentHealth = 60f;
            Send(save, "SaveDangerous", "5");
            Require(save.AutoSave.Count == 2 && save.AutoSave.DangerousCount == 1 && save.AutoSave.DangerousPending &&
                save.AutoSave.DangerousUntil > Time.time + 4f && save.AutoSave.DangerousUntil <= Time.time + 5.1f,
                "logic_autosave SaveDangerous did not record the timer.");
            Send(save, "SaveDangerous", "5");
            Require(save.AutoSave.Count == 3 && save.AutoSave.SafeCount == 1,
                "A second SaveDangerous did not mark the pending dangerous save safe.");
            Send(save, "SetMinHitpointsThreshold", "80");
            Send(save, "SaveDangerous", "5");
            Require(save.AutoSave.MinHitPoints == 80 && save.AutoSave.Count == 3 && save.AutoSave.SafeCount == 2,
                "SetMinHitpointsThreshold did not update the health gate.");

            // server/logicentities.cpp:2457-2555: the active autosave arms at low health and saves on recovery.
            var active = Add("logic_active_autosave", "as_active", "'MinimumHitPoints' '40' 'TriggerHitPoints' '80' 'TimeToTrigger' '3' 'DangerousTime' '0'");
            Send(active, "Enable");
            Require(active.AutoSave.ActiveAutosave && active.Enabled && active.AutoSave.StartTime < 0f,
                "logic_active_autosave Enable did not start its think.");
            hud.currentHealth = 90f;
            active.AutoSave.NextThink = Time.time - 1f;
            io.UpdateAutoSaves();
            Require(active.AutoSave.StartTime < 0f && active.AutoSave.Count == 0,
                "logic_active_autosave armed above MinimumHitPoints.");
            hud.currentHealth = 30f;
            active.AutoSave.NextThink = Time.time - 1f;
            io.UpdateAutoSaves();
            Require(active.AutoSave.StartTime >= 0f && active.AutoSave.Count == 0,
                "logic_active_autosave did not arm below MinimumHitPoints.");
            hud.currentHealth = 85f;
            active.AutoSave.NextThink = Time.time - 1f;
            io.UpdateAutoSaves();
            Require(active.AutoSave.Count == 1 && active.AutoSave.DangerousCount == 0 && active.AutoSave.StartTime < 0f &&
                active.AutoSave.NextThink > Time.time + .8f, "logic_active_autosave did not save when health recovered.");
            Send(active, "Disable");
            Require(!active.AutoSave.ActiveAutosave && !active.Enabled, "logic_active_autosave Disable did not stop it.");
            Send(active, "Save");
            Require(active.AutoSave.Count == 2, "logic_active_autosave did not inherit the Save input.");

            // server/triggers.cpp:2615-2658: a player touch removes trigger_autosave and requests the save.
            var trigger = Add("trigger_autosave", "as_trigger", "'DangerousTimer' '4' 'MinimumHitPoints' '50'");
            hud.currentHealth = 100f;
            io.Contact(trigger, player, true);
            Require(trigger.Removed && trigger.AutoSave.Count == 1 && trigger.AutoSave.DangerousCount == 1 &&
                trigger.AutoSave.DangerousPending && trigger.AutoSave.DangerousUntil > Time.time + 3f,
                "trigger_autosave did not remove itself or request a dangerous save.");
            var trigger2 = Add("trigger_autosave", "as_trigger2");
            io.Contact(trigger2, player, true);
            Require(trigger2.Removed && trigger2.AutoSave.Count == 1 && trigger2.AutoSave.DangerousCount == 0,
                "A plain trigger_autosave did not request an autosave.");
        }
        finally
        {
            GTHealth.Instance = oldHealth;
            UnityEngine.Object.Destroy(hud.gameObject);
        }
        Debug.Log("Source logic extras verified: achievement event gating and outputs, autosave thresholds, dangerous timers, active autosave, trigger touch.");
    }

    private static async Awaitable VerifyMapExtras(SourceEntityIO io, GameObject player)
    {
        SourceEntityIO.Actor Add(string kind, string name, string keys = "", GameObject obj = null)
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '0 0 9500' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace((char)39, (char)34))[0], obj);
        }
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);
        async Awaitable<bool> Until(System.Func<bool> ready, float timeout)
        {
            for (float waited = 0f; waited < timeout; waited += .02f)
            {
                if (ready()) return true;
                await Awaitable.WaitForSecondsAsync(.02f);
            }
            return ready();
        }

        // server/smokestack.cpp:50-150: keys, InitialState, toggles, key inputs and emission rate.
        var stack = Add("env_smokestack", "mx_stack", "'StartSize' '25' 'EndSize' '80' 'InitialState' '1' 'Rate' '40' 'JetLength' '100' 'Speed' '200' 'SpreadSpeed' '20' 'WindAngle' '90' 'WindSpeed' '50' 'BaseSpread' '10' 'Twist' '5' 'Roll' '4' 'rendercolor' '120 120 120' 'renderamt' '200'");
        var stackOff = Add("env_smokestack", "mx_stack_off", "'InitialState' '0' 'Rate' '40'");
        Require(stack.Smoke.Emit && !stackOff.Smoke.Emit && stack.Smoke.StartSize == 25f && stack.Smoke.EndSize == 80f &&
            stack.Smoke.Rate == 40f && stack.Smoke.JetLength == 100f && stack.Smoke.Speed == 200f && stack.Smoke.Spread == 20f &&
            stack.Smoke.WindAngle == 90f && stack.Smoke.WindSpeed == 50f && stack.Smoke.BaseSpread == 10f && stack.Smoke.Roll == 4f &&
            Mathf.Abs(stack.Smoke.Alpha - 200f / 255f) < .01f, "env_smokestack keys or InitialState did not bind.");
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(stack.Smoke.Emitted >= 4 && stackOff.Smoke.Emitted == 0,
            $"env_smokestack emitted {stack.Smoke.Emitted} on and {stackOff.Smoke.Emitted} off puffs.");
        Send(stack, "TurnOff");
        float stackStopped = stack.Smoke.Emitted;
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(!stack.Smoke.Emit && stack.Smoke.Emitted == stackStopped, "env_smokestack TurnOff left it emitting.");
        Send(stack, "TurnOn");
        Require(stack.Smoke.Emit, "env_smokestack TurnOn failed.");
        Send(stack, "Toggle");
        Require(!stack.Smoke.Emit, "env_smokestack Toggle failed.");
        Send(stack, "JetLength", "140");
        Send(stack, "Speed", "150");
        Send(stack, "SpreadSpeed", "12");
        Send(stack, "Rate", "30");
        Require(stack.Smoke.JetLength == 140f && stack.Smoke.Speed == 150f && stack.Smoke.Spread == 12f && stack.Smoke.Rate == 30f,
            "env_smokestack key inputs failed.");

        // server/func_smokevolume.cpp:40-105: Color1/Color2 brush smoke, Density gating and key inputs.
        var volumeBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
        volumeBox.transform.position = new Vector3(26f, 26f, 30f);
        volumeBox.transform.localScale = new Vector3(4f, 4f, 4f);
        var volume = Add("func_smokevolume", "mx_volume", "'Color1' '255 128 0' 'Color2' '0 128 255' 'ParticleDrawWidth' '48' 'ParticleSpacingDistance' '32' 'Density' '0.5' 'RotationSpeed' '10' 'MovementSpeed' '40'", volumeBox);
        Require(volume.Smoke.Density == .5f && volume.Smoke.DrawWidth == 48f && volume.Smoke.Spacing == 32f &&
            volume.Smoke.MovementSpeed == 40f && volume.Smoke.Color1.r > .99f && volume.Smoke.Color2.b > .99f,
            "func_smokevolume keys did not bind.");
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(volume.Smoke.Emitted >= 2, $"func_smokevolume emitted only {volume.Smoke.Emitted} puffs.");
        Send(volume, "SetDensity", "0");
        float volumeStopped = volume.Smoke.Emitted;
        await Awaitable.WaitForSecondsAsync(.2f);
        Require(volume.Smoke.Density == 0f && volume.Smoke.Emitted == volumeStopped, "SetDensity 0 did not stop func_smokevolume.");
        Send(volume, "SetRotationSpeed", "7");
        Send(volume, "SetMovementSpeed", "25");
        Require(volume.Smoke.RotationSpeed == 7f && volume.Smoke.MovementSpeed == 25f, "func_smokevolume inputs failed.");
        UnityEngine.Object.Destroy(volumeBox);

        // server/func_dust.cpp:102-215,296-332: dust volume rates, toggles and env_dustpuff.
        var dustBox = GameObject.CreatePrimitive(PrimitiveType.Cube);
        dustBox.transform.position = new Vector3(40f, 26f, 30f);
        dustBox.transform.localScale = new Vector3(3f, 3f, 3f);
        var dust = Add("func_dustmotes", "mx_dust", "'Color' '200 200 200' 'SpawnRate' '30' 'SizeMin' '1' 'SizeMax' '3' 'SpeedMax' '6' 'LifetimeMin' '1' 'LifetimeMax' '2' 'DistMax' '500'", dustBox);
        await Awaitable.WaitForSecondsAsync(.25f);
        Require(dust.Smoke.Emit && dust.Smoke.Emitted >= 3, $"func_dustmotes emitted only {dust.Smoke.Emitted} motes.");
        Send(dust, "TurnOff");
        Require(!dust.Smoke.Emit, "func_dustmotes TurnOff failed.");
        Send(dust, "TurnOn");
        Require(dust.Smoke.Emit, "func_dustmotes TurnOn failed.");
        UnityEngine.Object.Destroy(dustBox);
        var puff = Add("env_dustpuff", "mx_puff", "'scale' '2' 'color' '180 170 160'");
        Send(puff, "SpawnDust");
        Send(puff, "SpawnDust");
        Require(puff.Value == 2f, "env_dustpuff SpawnDust did not count both puffs.");

        // server/effects.cpp:1978-2094: env_gunfire startdisabled, Enable/Disable and burst timing.
        var target = Add("info_target", "mx_gtarget");
        target.Object.transform.position = new Vector3(10f, 26f, 30f);
        var gun = Add("env_gunfire", "mx_gun", "'target' 'mx_gtarget' 'minburstsize' '2' 'maxburstsize' '2' 'minburstdelay' '0.05' 'maxburstdelay' '0.05' 'rateoffire' '40' 'spread' '2' 'startdisabled' '1'");
        gun.Object.transform.position = new Vector3(0f, 26f, 30f);
        Require(!gun.Gunfire.Active && gun.Gunfire.MinBurst == 2 && gun.Gunfire.MaxBurst == 2 && gun.Gunfire.Rate == 40f,
            "env_gunfire keys or startdisabled did not bind.");
        Send(gun, "Enable");
        Require(gun.Gunfire.NextBurst <= Time.time, "env_gunfire Enable did not schedule the first burst at once.");
        var blindGo = new GameObject("Source gunfire blind");
        blindGo.transform.position = new Vector3(2f, 26f, 30f);
        var blind = Add("env_gunfire", "mx_gun_blind", "'minburstsize' '2' 'maxburstsize' '2' 'minburstdelay' '0.05' 'maxburstdelay' '0.05' 'rateoffire' '40'", blindGo);
        Require(blind.Gunfire.Active && blind.Gunfire.NextBurst <= Time.time, "env_gunfire did not start its first burst at once.");
        io.UpdateGunfire();
        Require(!blind.Gunfire.Active && blind.Gunfire.ShotsFired == 0 && !blind.Enabled, "env_gunfire without a target kept shooting.");
        UnityEngine.Object.Destroy(blindGo);
        Require(await Until(() => gun.Gunfire.ShotsFired >= 2 && gun.Gunfire.Bursts >= 1, .8f),
            $"env_gunfire did not fire a burst ({gun.Gunfire.ShotsFired} shots, {gun.Gunfire.Bursts} bursts).");
        Send(gun, "Disable");
        float shots = gun.Gunfire.ShotsFired;
        await Awaitable.WaitForSecondsAsync(.2f);
        Require(!gun.Gunfire.Active && gun.Gunfire.ShotsFired == shots, "env_gunfire Disable kept firing.");

        // server/WaterLODControl.cpp:60-70,100-117
        var water = Add("water_lod_control", "mx_water", "'cheapwaterstartdistance' '512' 'cheapwaterenddistance' '1024'");
        Require(water.Control.WaterStart == 512f && water.Control.WaterEnd == 1024f, "water_lod_control keys did not bind.");
        Send(water, "SetCheapWaterStartDistance", "256");
        Send(water, "SetCheapWaterEndDistance", "768");
        Require(water.Control.WaterStart == 256f && water.Control.WaterEnd == 768f, "water_lod_control inputs did not update the distances.");

        // server/env_zoom.cpp:73-110
        var zoom = Add("env_zoom", "mx_zoom", "'FOV' '45' 'Rate' '0.5'");
        Send(zoom, "Zoom");
        Require(zoom.Control.Zoomed && zoom.Control.TargetFov == 45f, "env_zoom Zoom did not take the fov.");
        Send(zoom, "UnZoom");
        Require(!zoom.Control.Zoomed && zoom.Control.TargetFov == 0f, "env_zoom UnZoom did not clear the fov.");

        // server/colorcorrection.cpp:150-310: enable and disable with timed fades.
        var color = Add("color_correction", "mx_color", "'filename' 'scripts/color_correction/test.vtf' 'minfalloff' '0' 'maxfalloff' '0' 'maxweight' '1' 'fadeInDuration' '0.4' 'fadeOutDuration' '0.4'");
        Require(color.Control.Enabled && color.Control.MaxWeight == 1f && Mathf.Abs(color.Control.CurWeight - 1f) < .001f,
            "color_correction did not start enabled at full weight.");
        Send(color, "Disable");
        Send(color, "SetFadeOutDuration", "0.2");
        Require(!color.Control.Enabled && color.Control.FadeOut == .2f, "color_correction Disable or SetFadeOutDuration failed.");
        await Awaitable.WaitForSecondsAsync(.35f);
        Require(color.Control.CurWeight < .05f && color.Control.Weight < .05f, $"color_correction did not fade out ({color.Control.CurWeight}).");
        Send(color, "SetFadeInDuration", "0.2");
        Send(color, "Enable");
        Require(color.Control.Enabled && color.Control.FadeIn == .2f, "color_correction Enable or SetFadeInDuration failed.");
        await Awaitable.WaitForSecondsAsync(.35f);
        Require(color.Control.CurWeight > .75f, $"color_correction did not fade in ({color.Control.CurWeight}).");

        // server/EnvHudHint.cpp:44-142 and server/maprules.cpp:293-378
        var hint = Add("env_hudhint", "mx_hint", "'message' 'Press use' 'spawnflags' '1'");
        Send(hint, "ShowHudHint");
        Require(hint.Control.Enabled && hint.Control.Count == 1 && hint.Control.Text == "Press use", "env_hudhint ShowHudHint failed.");
        Send(hint, "HideHudHint");
        Require(!hint.Control.Enabled && hint.Control.Count == 2, "env_hudhint HideHudHint failed.");
        var text = Add("game_text", "mx_text", "'message' 'Welcome' 'x' '0.2' 'y' '0.5' 'effect' '2' 'color' '255 255 255 255' 'fadein' '0.1' 'holdtime' '0.2' 'fadeout' '0.1'");
        Send(text, "Display");
        Require(text.Control.Enabled && text.Control.Count == 1 && text.Control.Text == "Welcome" && text.Control.HoldUntil > Time.time + .2f,
            "game_text Display did not show the message or set its hold time.");
        await Awaitable.WaitForSecondsAsync(.55f);
        Require(!text.Control.Enabled, "game_text did not clear after fadein, holdtime and fadeout.");

        // server/hl2/env_speaker.cpp:31-44,82-90,256-296
        var speaker = Add("env_speaker", "mx_speaker", "'rulescript' 'scripts/talker/test.txt' 'concept' 'TLK_TEST' 'delaymin' '0.1' 'delaymax' '0.15' 'spawnflags' '1'");
        Require(!speaker.Removed && speaker.Control.NextThink < 0f, "A silent env_speaker scheduled itself or removed itself.");
        Send(speaker, "TurnOn");
        Require(speaker.Control.NextThink > Time.time && speaker.Control.NextThink <= Time.time + .15f, "env_speaker TurnOn did not schedule the first line.");
        Require(await Until(() => speaker.Control.Count >= 1, .5f), "env_speaker never announced.");
        Send(speaker, "TurnOff");
        Require(speaker.Control.NextThink < 0f, "env_speaker TurnOff did not stop announcements.");
        Send(speaker, "Toggle");
        Require(speaker.Control.NextThink > 0f, "env_speaker Toggle did not start announcements.");
        Send(speaker, "Toggle");
        Require(speaker.Control.NextThink < 0f, "env_speaker Toggle did not stop announcements.");
        var mute = Add("env_speaker", "mx_mute", "'delaymin' '1' 'delaymax' '2'");
        Require(mute.Removed, "An env_speaker without a rule script did not remove itself.");

        // server/logicentities.cpp:2559-2634: logic_collision_pair toggles collisions between two named bodies.
        var cubeA = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubeA.transform.position = new Vector3(60f, 26f, 30f);
        var cubeB = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubeB.transform.position = new Vector3(61f, 26f, 30f);
        var colliderA = cubeA.GetComponent<Collider>();
        var colliderB = cubeB.GetComponent<Collider>();
        var bodyA = Add("prop_physics", "mx_pair_a", "", cubeA);
        var bodyB = Add("prop_physics", "mx_pair_b", "", cubeB);
        var pair = Add("logic_collision_pair", "mx_pair", "'attach1' 'mx_pair_a' 'attach2' 'mx_pair_b'");
        Require(pair.Control.Pairs == 1 && pair.Control.CollisionsEnabled && !Physics.GetIgnoreCollision(colliderA, colliderB),
            "logic_collision_pair did not find its two bodies.");
        Send(pair, "DisableCollisions");
        Require(pair.Control.Pairs == 1 && !pair.Control.CollisionsEnabled && Physics.GetIgnoreCollision(colliderA, colliderB),
            "logic_collision_pair DisableCollisions did not ignore the pair.");
        Send(pair, "DisableCollisions");
        Send(pair, "EnableCollisions");
        Require(pair.Control.Pairs == 1 && pair.Control.CollisionsEnabled && !Physics.GetIgnoreCollision(colliderA, colliderB),
            "logic_collision_pair EnableCollisions did not restore the pair.");
        var worldPair = Add("logic_collision_pair", "mx_pair_world", "'attach1' 'mx_pair_a'");
        Require(worldPair.Control.Pairs == 0 && worldPair.Control.CollisionsEnabled,
            "logic_collision_pair with an empty attach2 did not resolve against the world.");
        UnityEngine.Object.Destroy(cubeA);
        UnityEngine.Object.Destroy(cubeB);
        UnityEngine.Object.Destroy(bodyA.Object);
        UnityEngine.Object.Destroy(bodyB.Object);
        Debug.Log("Source map extras verified: smokestack, smoke volume, dust motes, dust puff, gunfire, water lod, zoom, color correction, hud hints, game text, speaker and collision pairs.");
    }

    private static void VerifyPhysicsExtras(SourceEntityIO io, GameObject player)
    {
        const float unit = SourceBsp.Units;
        SourceEntityIO.Actor Add(string kind, string name, string keys = "", GameObject obj = null)
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '0 0 9600' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace((char)39, (char)34))[0], obj);
        }
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);
        Vector3 basePos = new Vector3(-40f, 26f, 30f);
        var cubes = new System.Collections.Generic.List<GameObject>();
        SourceEntityIO.Actor Body(string name, Vector3 at)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = at;
            cubes.Add(cube);
            return Add("prop_physics", name, "", cube);
        }
        Rigidbody BodyOf(SourceEntityIO.Actor actor) => actor.Object.GetComponent<Rigidbody>();

        // server/physconstraint.cpp:118-147, 384-407: constraint system, fixed constraint, system membership and break.
        var system = Add("phys_constraintsystem", "px_system", "'additionaliterations' '4'");
        Require(system.Constraint != null && system.Constraint.Iterations == 4, "phys_constraintsystem did not bind additionaliterations.");
        var counter = Add("math_counter", "px_counter");
        var bodyA = Body("px_a", basePos);
        var bodyB = Body("px_b", basePos + Vector3.right * .5f);
        var fixedC = Add("phys_constraint", "px_fixed", "'attach1' 'px_a' 'attach2' 'px_b' 'constraintsystem' 'px_system' 'forcelimit' '5000' 'torquelimit' '1000' 'OnBreak' 'px_counter,Add,1,0,-1'");
        var fixedJoint = fixedC.Constraint.Joint as FixedJoint;
        Require(fixedC.Constraint.Init && fixedC.Constraint.Active && fixedJoint != null &&
            fixedJoint.connectedBody == BodyOf(bodyA) && fixedC.Constraint.Host == BodyOf(bodyB) && fixedJoint.breakForce == 5000f && fixedJoint.breakTorque == 1000f &&
            fixedJoint.enableCollision && system.Constraint.Members == 1,
            "phys_constraint did not build a fixed joint between its two bodies with limits and system membership.");
        Send(fixedC, "TurnOff");
        Require(!fixedC.Constraint.Active && fixedC.Constraint.Joint == null, "phys_constraint TurnOff did not remove the joint.");
        Send(fixedC, "TurnOn");
        Require(fixedC.Constraint.Active && fixedC.Constraint.Joint is FixedJoint, "phys_constraint TurnOn did not rebuild the joint.");
        Send(fixedC, "Break");
        Require(fixedC.Removed && fixedC.Constraint.Broken && counter.Value == 1f, "phys_constraint Break did not fire OnBreak and remove itself.");
        var noCollide = Add("phys_constraint", "px_nocollide", "'attach1' 'px_a' 'attach2' 'px_b' 'spawnflags' '1'");
        Require(noCollide.Constraint.Joint is FixedJoint nc && !nc.enableCollision, "SF_CONSTRAINT_DISABLE_COLLISION did not disable joint collision.");
        var noConnect = Add("phys_constraint", "px_noconnect", "'attach1' 'px_a' 'attach2' 'px_b' 'spawnflags' '16'");
        Require(!noConnect.Constraint.Init && noConnect.Constraint.Joint == null && !noConnect.Constraint.Waiting,
            "SF_CONSTRAINT_NO_CONNECT_UNTIL_ACTIVATED connected the joint right away.");
        io.UpdateConstraints();
        Require(noConnect.Constraint.Joint == null && !noConnect.Constraint.Init, "A no-connect constraint connected on the next update.");
        Send(noConnect, "TurnOn");
        Require(noConnect.Constraint.Active && noConnect.Constraint.Joint is FixedJoint, "TurnOn did not connect a no-connect constraint.");
        var bodyM = Body("px_multi_a", basePos + Vector3.right * 10f);
        var bodyN = Body("px_multi_b", basePos + Vector3.right * 10.5f);
        var multiCounter = Add("math_counter", "px_multi_counter");
        var firstJoint = Add("phys_constraint", "px_multi_first", "'attach1' 'px_multi_a' 'attach2' 'px_multi_b' 'OnBreak' 'px_multi_counter,Add,1,0,-1'");
        var secondJoint = Add("phys_constraint", "px_multi_second", "'attach1' 'px_multi_a' 'attach2' 'px_multi_b' 'OnBreak' 'px_multi_counter,Add,10,0,-1'");
        var jointWatcher = firstJoint.Constraint.Host ? firstJoint.Constraint.Host.gameObject.GetComponent<SourceJointBreak>() : null;
        Require(jointWatcher != null && firstJoint.Constraint.Host == secondJoint.Constraint.Host, "Two constraints did not share a host watcher.");
        UnityEngine.Object.DestroyImmediate(firstJoint.Constraint.Joint);
        jointWatcher.SimulateBreak(0f);
        Require(firstJoint.Removed && multiCounter.Value == 1f && !secondJoint.Removed && secondJoint.Constraint.Active && secondJoint.Constraint.Joint != null,
            $"Two joints on one body broke the wrong constraint (counter {multiCounter.Value}).");
        Send(secondJoint, "Break");
        Require(multiCounter.Value == 11f, $"The surviving joint did not fire its own OnBreak (counter {multiCounter.Value}).");

        // physconstraint.cpp:606-616, 702-900: StartInactive waits for TurnOn; hinge axis, motor and friction.
        var bodyK = Body("px_start_a", basePos + Vector3.forward * 3f);
        var bodyL = Body("px_start_b", basePos + Vector3.forward * 3f + Vector3.right * .5f);
        var inactive = Add("phys_constraint", "px_inactive", "'attach1' 'px_start_a' 'attach2' 'px_start_b' 'spawnflags' '4'");
        Require(inactive.Constraint.Init && !inactive.Constraint.Active && inactive.Constraint.Joint == null,
            "SF_CONSTRAINT_START_INACTIVE did not hold the joint back.");
        Send(inactive, "TurnOn");
        Require(inactive.Constraint.Active && inactive.Constraint.Joint is FixedJoint, "TurnOn did not connect a StartInactive constraint.");
        var bodyC = Body("px_hinge_body", basePos + Vector3.right * 2f);
        var hinge = Add("phys_hinge", "px_hinge", "'attach1' 'px_hinge_body' 'hingeaxis' '0 0 9620' 'hingefriction' '2'");
        Require(hinge.Constraint.Joint is HingeJoint hingeJoint && hingeJoint.connectedBody == null &&
            Vector3.Dot(hingeJoint.axis, Vector3.up) > .99f && hingeJoint.useMotor && hingeJoint.motor.targetVelocity == 0f &&
            Mathf.Abs(hingeJoint.motor.force - 2000f * unit * Physics.gravity.magnitude / 600f) < .001f,
            "phys_hinge did not attach a world hinge along the hingeaxis key.");
        Send(hinge, "SetAngularVelocity", "90");
        Require(hinge.Constraint.Hinge.useMotor && Mathf.Abs(hinge.Constraint.Hinge.motor.targetVelocity - 90f) < .01f,
            "phys_hinge SetAngularVelocity did not start the motor.");
        Send(hinge, "SetHingeFriction", "5");
        Require(Mathf.Abs(hinge.Constraint.HingeFriction - 5f) < .001f, "phys_hinge SetHingeFriction failed.");

        // physconstraint.cpp:1051-1310: slide constraint, ballsocket and world attach through an empty attach2.
        var bodyD = Body("px_slide_body", basePos + Vector3.right * 4f);
        Vector3 slideEnd = bodyD.Object.transform.position + Vector3.forward * 2f;
        string slideKey = $"{slideEnd.x / unit} {slideEnd.z / unit} {slideEnd.y / unit}";
        var slideGo = new GameObject("Source slide");
        slideGo.transform.position = bodyD.Object.transform.position;
        var slide = Add("phys_slideconstraint", "px_slide", $"'attach1' 'px_slide_body' 'slideaxis' '{slideKey}' 'slidefriction' '3'", slideGo);
        Require(slide.Constraint.Joint is ConfigurableJoint slideJoint && slideJoint.xMotion == ConfigurableJointMotion.Free &&
            slideJoint.yMotion == ConfigurableJointMotion.Locked && slideJoint.zMotion == ConfigurableJointMotion.Locked &&
            slideJoint.angularXMotion == ConfigurableJointMotion.Locked && Vector3.Dot(slide.Constraint.SlideAxis, Vector3.forward) > .99f,
            $"phys_slideconstraint did not build a slide joint along its axis ({slide.Constraint.SlideAxis}).");
        Send(slide, "SetVelocity", "3");
        Require(Vector3.Dot(slide.Constraint.Host.linearVelocity, slide.Constraint.SlideAxis) > 2.9f,
            "phys_slideconstraint SetVelocity did not set the slide velocity.");
        var bodyI = Body("px_ball_a", basePos + Vector3.right * 6f);
        var bodyJ = Body("px_ball_b", basePos + Vector3.right * 6.5f);
        var ball = Add("phys_ballsocket", "px_ball", "'attach1' 'px_ball_a' 'attach2' 'px_ball_b'");
        Require(ball.Constraint.Joint is ConfigurableJoint ballJoint && ballJoint.xMotion == ConfigurableJointMotion.Locked &&
            ballJoint.zMotion == ConfigurableJointMotion.Locked && ballJoint.angularXMotion == ConfigurableJointMotion.Free &&
            ballJoint.angularYMotion == ConfigurableJointMotion.Free && ballJoint.angularZMotion == ConfigurableJointMotion.Free,
            "phys_ballsocket did not lock position and free rotation.");

        // physconstraint.cpp:1421-1565: length constraint min and max distances, rigid flag and ragdoll limits.
        var bodyE = Body("px_len_a", basePos + Vector3.right * 8f);
        var bodyF = Body("px_len_b", basePos + Vector3.right * 8.6f);
        var rope = Add("phys_lengthconstraint", "px_len", "'attach1' 'px_len_a' 'attach2' 'px_len_b' 'addlength' '20' 'minlength' '5'");
        Require(rope.Constraint.Joint is SpringJoint ropeJoint && ropeJoint.spring == 0f && ropeJoint.minDistance == 5f * unit &&
            ropeJoint.maxDistance > rope.Constraint.TotalLength - .001f && ropeJoint.maxDistance > 0f,
            "phys_lengthconstraint did not build a length joint with addlength and minlength.");
        var rigidRope = Add("phys_lengthconstraint", "px_len_rigid", "'attach1' 'px_len_a' 'attach2' 'px_len_b' 'spawnflags' '2'");
        Require(rigidRope.Constraint.Joint is SpringJoint rigidJoint && Mathf.Abs(rigidJoint.minDistance - rigidJoint.maxDistance) < .001f,
            "SF_LENGTH_RIGID did not make the length constraint rigid.");
        var pulley = Add("phys_pulleyconstraint", "px_pulley", "'attach1' 'px_len_a' 'attach2' 'px_len_b' 'addlength' '10'");
        Require(pulley.Constraint.Joint is SpringJoint, "phys_pulleyconstraint did not build its length joint.");
        var bodyG = Body("px_rag_a", basePos + Vector3.forward * 6f);
        var bodyH = Body("px_rag_b", basePos + Vector3.forward * 6f + Vector3.right * .5f);
        var ragdoll = Add("phys_ragdollconstraint", "px_rag", "'attach1' 'px_rag_a' 'attach2' 'px_rag_b' 'xmin' '-20' 'xmax' '20' 'ymin' '0' 'ymax' '0' 'zmin' '-10' 'zmax' '10'");
        Require(ragdoll.Constraint.Joint is ConfigurableJoint ragJoint && ragJoint.angularXMotion == ConfigurableJointMotion.Limited &&
            ragJoint.angularYMotion == ConfigurableJointMotion.Locked && ragJoint.angularZMotion == ConfigurableJointMotion.Limited &&
            Mathf.Abs(ragJoint.lowAngularXLimit.limit + 20f) < .01f && Mathf.Abs(ragJoint.highAngularXLimit.limit - 20f) < .01f &&
            ragJoint.xMotion == ConfigurableJointMotion.Locked,
            "phys_ragdollconstraint limits did not map to the configurable joint.");

        // physconstraint.cpp:661-680: a constraint with a missing named entity waits and then removes itself.
        var bogus = Add("phys_constraint", "px_bogus", "'attach1' 'px_missing' 'attach2' 'px_a'");
        Require(bogus.Constraint != null && bogus.Constraint.Waiting && bogus.Constraint.Joint == null && !bogus.Removed,
            "A constraint with a missing entity did not wait for the name.");
        bogus.Constraint.RetryAt = Time.time - 1f;
        io.UpdateConstraints();
        Require(bogus.Removed && bogus.Constraint.Broken, "A constraint with a missing entity did not remove itself after the retry.");

        // server/sun.cpp:70-203: target direction, sizes, overlay color, toggles and SetColor.
        var sunTargetGo = new GameObject("Source sun target");
        sunTargetGo.transform.position = new Vector3(10f, 0f, 10f);
        var sunTarget = Add("info_target", "px_sun_target", "", sunTargetGo);
        var sunGo = new GameObject("Source sun");
        sunGo.transform.position = new Vector3(10f, 20f, 10f);
        var sun = Add("env_sun", "px_sun", "'target' 'px_sun_target' 'size' '24' 'HDRColorScale' '2' 'overlaycolor' '255 128 0 255'", sunGo);
        Require(sun.Control.SunResolved && Vector3.Dot(sun.Control.SunDirection, Vector3.up) > .999f && sun.Control.SunSize == 24f &&
            sun.Control.SunOverlaySize == 24f && Mathf.Abs(sun.Control.SunHdr - 2f) < .001f &&
            sun.Control.SunMaterial == "sprites/light_glow02_add_noz" && Mathf.Abs(sun.Control.SunOverlayColor.r - 1f) < .01f &&
            Mathf.Abs(sun.Control.SunOverlayColor.b) < .01f, "env_sun did not resolve its target direction, size or colors.");
        Send(sun, "TurnOff");
        Require(!sun.Control.Enabled, "env_sun TurnOff failed.");
        Send(sun, "TurnOn");
        Require(sun.Control.Enabled, "env_sun TurnOn failed.");
        Send(sun, "SetColor", "10 20 30 255");
        Require(Mathf.Abs(sun.Control.SunColor.b - 30f / 255f) < .01f, "env_sun SetColor failed.");
        var angleSun = Add("env_sun", "px_sun_angle", "'use_angles' '1' 'pitch' '45' 'angle' '90' 'material' 'sprites/glow01.vmt' 'overlaysize' '-1' 'size' '12'");
        Require(angleSun.Control.SunUseAngles && angleSun.Control.SunDirection.y > .6f && angleSun.Control.SunMaterial == "sprites/glow01" &&
            angleSun.Control.SunOverlaySize == 12f, "env_sun use_angles or material handling failed.");

        // server/func_areaportal.cpp:38-163, func_occluder.cpp:36-111, func_areaportalwindow.cpp:34-160
        var portal = Add("func_areaportal", "px_portal", "'portalnumber' '3' 'StartOpen' '0'");
        Require(portal.Control.PortalNumber == 3 && !portal.Control.Open, "func_areaportal StartOpen 0 did not close the portal.");
        Send(portal, "Open");
        Require(portal.Control.Open, "func_areaportal Open failed.");
        Send(portal, "Close");
        Require(!portal.Control.Open, "func_areaportal Close failed.");
        Send(portal, "Toggle");
        Require(portal.Control.Open, "func_areaportal Toggle failed.");
        Send(portal, "TurnOn");
        Require(!portal.Control.Open, "func_areaportal TurnOn did not close the portal.");
        Send(portal, "TurnOff");
        Require(portal.Control.Open, "func_areaportal TurnOff did not open the portal.");
        var alwaysPortal = Add("func_areaportal", "px_portal_open", "'portalnumber' '4'");
        Require(alwaysPortal.Control.Open, "A func_areaportal without StartOpen did not default to open.");
        var occluder = Add("func_occluder", "px_occluder", "'occludernumber' '5' 'StartActive' '0'");
        Require(occluder.Control.PortalNumber == 5 && !occluder.Control.Open, "func_occluder StartActive 0 did not deactivate it.");
        Send(occluder, "Activate");
        Require(occluder.Control.Open, "func_occluder Activate failed.");
        Send(occluder, "Toggle");
        Require(!occluder.Control.Open, "func_occluder Toggle failed.");
        var windowCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        windowCube.transform.position = new Vector3(80f, 26f, 30f);
        windowCube.transform.localScale = new Vector3(2f, 2f, 2f);
        cubes.Add(windowCube);
        var window = Add("func_areaportalwindow", "px_window", "'portalnumber' '6' 'FadeStartDist' '100' 'FadeDist' '500' 'TranslucencyLimit' '0.25'", windowCube);
        Require(window.Control.PortalNumber == 6 && window.Control.PortalFadeStart == 100f && window.Control.PortalFadeDist == 500f &&
            Mathf.Abs(window.Control.TranslucencyLimit - .25f) < .001f && window.Control.Open, "func_areaportalwindow keys did not bind.");
        io.UpdatePortalWindow(window, windowCube.transform.position + Vector3.right * (20f * unit));
        Require(window.Control.Fade > .99f, $"func_areaportalwindow was not opaque inside FadeStartDist ({window.Control.Fade}).");
        io.UpdatePortalWindow(window, windowCube.transform.position + Vector3.right * (300f * unit));
        Require(window.Control.Fade > .6f && window.Control.Fade < .9f, $"func_areaportalwindow mid fade was wrong ({window.Control.Fade}).");
        io.UpdatePortalWindow(window, windowCube.transform.position + Vector3.right * (900f * unit));
        Require(Mathf.Abs(window.Control.Fade - .25f) < .02f, $"func_areaportalwindow far fade was wrong ({window.Control.Fade}).");
        Send(window, "SetFadeStartDistance", "200");
        Send(window, "SetFadeEndDistance", "900");
        Require(window.Control.PortalFadeStart == 200f && window.Control.PortalFadeDist == 900f, "func_areaportalwindow fade inputs failed.");

        // server/tesla.cpp:22-170: point_tesla keys, DoSpark, material arcs, TurnOn and TurnOff.
        var teslaGo = new GameObject("Source tesla");
        teslaGo.transform.position = new Vector3(0f, 26f, 30f);
        var tesla = Add("point_tesla", "px_tesla", "'m_bOn' '0' 'm_flRadius' '150' 'thick_min' '2' 'thick_max' '4' 'lifetime_min' '0.1' 'lifetime_max' '0.2' 'interval_min' '0.05' 'interval_max' '0.05' 'beamcount_min' '2' 'beamcount_max' '3' 'm_Color' '100 150 255 255' 'texture' 'sprites/lgtning.vmt' 'm_SoundName' 'ambient/energy/zap1.wav'", teslaGo);
        Require(!tesla.Tesla.On && tesla.Tesla.Radius == 150f && tesla.Tesla.CountMin == 2 && tesla.Tesla.CountMax == 3 &&
            Mathf.Abs(tesla.Tesla.Color.b - 1f) < .01f && tesla.Tesla.MaterialName == "sprites/lgtning",
            "point_tesla keys did not bind or m_bOn did not start off.");
        Send(tesla, "DoSpark");
        Require(tesla.Tesla.Shots == 1 && tesla.Tesla.Beams >= 2 && tesla.Tesla.Beams <= 3,
            $"point_tesla DoSpark made {tesla.Tesla.Shots} shots and {tesla.Tesla.Beams} beams.");
        io.BindVisuals(new[] { tesla });
        Send(tesla, "DoSpark");
        Require(tesla.Tesla.Beams >= 4 && tesla.Tesla.Arcs.Count >= 1 && tesla.Tesla.Arcs[0].Beam != null,
            "point_tesla did not create a material arc.");
        Send(tesla, "TurnOn");
        Require(tesla.Tesla.On && tesla.Tesla.NextThink > Time.time, "point_tesla TurnOn did not schedule a spark.");
        Send(tesla, "TurnOff");
        Require(!tesla.Tesla.On && tesla.Tesla.NextThink < 0f, "point_tesla TurnOff did not stop.");

        foreach (var cube in cubes) UnityEngine.Object.Destroy(cube);
        UnityEngine.Object.Destroy(sunTargetGo);
        UnityEngine.Object.Destroy(sunGo);
        UnityEngine.Object.Destroy(teslaGo);
        UnityEngine.Object.Destroy(slideGo);
        _ = bodyA; _ = bodyB; _ = bodyC; _ = bodyD; _ = bodyE; _ = bodyF; _ = bodyG; _ = bodyH; _ = bodyI; _ = bodyJ;
        _ = bodyK; _ = bodyL; _ = noCollide; _ = inactive; _ = rigidRope; _ = pulley; _ = hinge; _ = slide; _ = ball; _ = ragdoll; _ = sunTarget;
        Debug.Log("Source physics extras verified: constraint system, fixed, hinge, slide, ballsocket, length, pulley, ragdoll, start inactive, missing removal, sun and portals.");
    }

    private static void VerifyChoreoFlex(SourceGeometry geometry)
    {
        // decoded authored scene shape, actor roles and timings (choreoscene.cpp, sceneentity.cpp)
        var can = geometry.LoadScene("scenes/trainyard/cop_cupcop.vcd");
        Require(can != null, "The can scene did not decode from the installed scenes image.");
        int speaks = 0, triggers = 0, actorEvents = 0;
        float maxEnd = 0f;
        for (int i = 0; i < can.Events.Length; i++)
        {
            var evt = can.Events[i];
            if (i > 0) Require(evt.Start >= can.Events[i - 1].Start, "Decoded choreography events are not sorted by start time.");
            Require(!float.IsNaN(evt.Start) && !float.IsNaN(evt.End) && !float.IsInfinity(evt.Start) && !float.IsInfinity(evt.End), "A decoded choreography event has bad timing.");
            maxEnd = Mathf.Max(maxEnd, Mathf.Max(evt.Start, evt.End));
            if (evt.Type == SourceScene.EventType.Speak) speaks++;
            else if (evt.Type == SourceScene.EventType.FireTrigger) triggers++;
            if (evt.Actor.Length > 0) actorEvents++;
        }
        int raw = 0, channel = 0, roles = 0;
        if (can.Baked != null)
        {
            foreach (var evt in can.Baked.events) if (evt.active) raw++;
            foreach (var actor in can.Baked.actors)
            {
                if (!actor.active) continue;
                bool used = false;
                foreach (var ch in actor.channels)
                    if (ch.active)
                        foreach (var evt in ch.events)
                            if (evt.active) { channel++; used = true; }
                if (used) roles++;
            }
        }
        else roles = can.Events.Where(evt => evt.Actor.Length > 0).Select(evt => evt.Actor).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        Require((can.Baked == null || can.Events.Length == raw + channel) && roles >= 1 && actorEvents >= 1 && speaks >= 1 && triggers >= 1 &&
            Mathf.Abs(maxEnd - can.Duration) < .05f && Mathf.Abs(can.Duration - 4.04f) < .1f,
            $"Decoded can scene mismatch: events {can.Events.Length}/{raw + channel}, roles {roles}, speaks {speaks}, triggers {triggers}, duration {can.Duration}, maxEnd {maxEnd}.");

        // engine curve math (mathlib_base.cpp:2437,2622,2764,2897,2910; interpolatortypes.cpp:166,194)
        var prev = new Choreo.ExpressionSample(0f, 0f);
        var a = new Choreo.ExpressionSample(0f, 1f);
        var b = new Choreo.ExpressionSample(1f, 3f);
        var n = new Choreo.ExpressionSample(2f, 4f);
        Require(Mathf.Abs(Choreo.Curves.Interpolate(Choreo.Interpolator.Linear, prev, a, b, n, .25f) - 1.5f) < .001f, "Linear curve interpolation is wrong.");
        Require(Mathf.Abs(Choreo.Curves.Interpolate(Choreo.Interpolator.EaseIn, prev, a, b, n, .5f) - (1f + 2f * Mathf.Sin(Mathf.PI * .25f))) < .001f, "EaseIn curve interpolation is wrong.");
        Require(Mathf.Abs(Choreo.Curves.Interpolate(Choreo.Interpolator.EaseInOut, prev, a, b, n, .5f) - 2f) < .001f, "EaseInOut curve interpolation is wrong.");
        Require(Mathf.Abs(Choreo.Curves.Interpolate(Choreo.Interpolator.Catmull, prev, a, b, n, .5f) - 2f) < .001f, "Catmull curve interpolation is wrong.");
        Require(Mathf.Abs(Choreo.Curves.Interpolate(Choreo.Interpolator.BSpline, prev, a, b, n, .5f) - 2f) < .001f, "BSpline curve interpolation is wrong.");
        Require(Mathf.Abs(Choreo.Curves.Interpolate(Choreo.Interpolator.Hold, prev, a, b, n, .7f) - 1f) < .001f, "Hold curve interpolation is wrong.");
        float early = Choreo.Curves.Interpolate(Choreo.Interpolator.Early, prev, a, b, n, .5f);
        float late = Choreo.Curves.Interpolate(Choreo.Interpolator.Late, prev, a, b, n, .5f);
        Require(Mathf.Abs(early - 1.96234f) < .001f && Mathf.Abs(late - 2.03766f) < .001f, $"Kochanek-Bartels early and late bias are wrong ({early}, {late}).");
        var ramp = new Choreo.Ramp
        {
            samples = new[]
            {
                new Choreo.ExpressionSample(0f, 0f), new Choreo.ExpressionSample(1f, 0f),
                new Choreo.ExpressionSample(2f, 1f), new Choreo.ExpressionSample(3f, 1f)
            }
        };
        Require(ramp.Sample(0f, 3f) < .01f && Mathf.Abs(ramp.Sample(1.5f, 3f) - .5f) < .08f && ramp.Sample(3f, 3f) > .99f,
            $"Ramp sampling is wrong ({ramp.Sample(0f, 3f)}, {ramp.Sample(1.5f, 3f)}, {ramp.Sample(3f, 3f)}).");

        // flex rule ops follow CStudioHdr::RunFlexRules (public/studio.cpp:1419-1684)
        var src = new float[Choreo.SourceTables.Controllers.Length];
        var dest = new float[Choreo.SourceTables.Descs.Length];
        Choreo.FlexOp Op(Choreo.FlexCode code, int index = 0, float value = 0) => new Choreo.FlexOp((byte)code, (short)index, value);
        float Eval(params Choreo.FlexOp[] program) => Choreo.FlexRules.Evaluate(src, dest, program);
        src[0] = -.25f; src[1] = .5f; src[2] = .6f; dest[3] = .25f;
        Require(Mathf.Abs(Eval(Op(Choreo.FlexCode.Const, value: 2), Op(Choreo.FlexCode.Const, value: 3), Op(Choreo.FlexCode.Add)) - 5f) < .001f, "Flex add is wrong.");
        Require(Mathf.Abs(Eval(Op(Choreo.FlexCode.Const, value: 2), Op(Choreo.FlexCode.Const, value: 5), Op(Choreo.FlexCode.Sub)) + 3f) < .001f, "Flex sub is wrong.");
        Require(Mathf.Abs(Eval(Op(Choreo.FlexCode.Const, value: 2), Op(Choreo.FlexCode.Const, value: 5), Op(Choreo.FlexCode.Mul)) - 10f) < .001f, "Flex mul is wrong.");
        Require(Mathf.Abs(Eval(Op(Choreo.FlexCode.Const, value: 7), Op(Choreo.FlexCode.Const, value: 2), Op(Choreo.FlexCode.Div)) - 3.5f) < .001f &&
            Eval(Op(Choreo.FlexCode.Const, value: 7), Op(Choreo.FlexCode.Const, value: 0), Op(Choreo.FlexCode.Div)) == 0f, "Flex div is wrong.");
        Require(Eval(Op(Choreo.FlexCode.Const, value: 2), Op(Choreo.FlexCode.Const, value: 5), Op(Choreo.FlexCode.Max)) == 5f &&
            Eval(Op(Choreo.FlexCode.Const, value: 2), Op(Choreo.FlexCode.Const, value: 5), Op(Choreo.FlexCode.Min)) == 2f &&
            Eval(Op(Choreo.FlexCode.Const, value: 3), Op(Choreo.FlexCode.Neg)) == -3f, "Flex max, min or neg is wrong.");
        Require(Mathf.Abs(Eval(Op(Choreo.FlexCode.TwoWay0, 0)) - .25f) < .001f && Eval(Op(Choreo.FlexCode.TwoWay0, 1)) == 0f &&
            Mathf.Abs(Eval(Op(Choreo.FlexCode.TwoWay1, 1)) - .5f) < .001f && Eval(Op(Choreo.FlexCode.TwoWay1, 0)) == 0f, "Flex 2WAY remap is wrong.");
        Require(Mathf.Abs(Eval(Op(Choreo.FlexCode.Fetch1, 2)) - .6f) < .001f && Mathf.Abs(Eval(Op(Choreo.FlexCode.Fetch2, 3)) - .25f) < .001f, "Flex fetch is wrong.");
        Require(Mathf.Abs(Eval(Op(Choreo.FlexCode.Const, value: .5f), Op(Choreo.FlexCode.Const, value: .4f), Op(Choreo.FlexCode.Const, value: .5f), Op(Choreo.FlexCode.Combo, 3)) - .1f) < .001f, "Flex combo is wrong.");
        Require(Mathf.Abs(Eval(Op(Choreo.FlexCode.Const, value: 1), Op(Choreo.FlexCode.Const, value: .5f), Op(Choreo.FlexCode.Const, value: .5f), Op(Choreo.FlexCode.Dominate, 2)) - .75f) < .001f, "Flex dominate is wrong.");
        Require(Mathf.Abs(Eval(Op(Choreo.FlexCode.Const, value: 0), Op(Choreo.FlexCode.Const, value: .2f), Op(Choreo.FlexCode.Const, value: .8f), Op(Choreo.FlexCode.Const, value: 1), Op(Choreo.FlexCode.Const, value: 1), Op(Choreo.FlexCode.NWay, 2)) - .6f) < .001f, "Flex n-way plateau is wrong.");
        src[1] = .1f;
        Require(Mathf.Abs(Eval(Op(Choreo.FlexCode.Const, value: 0), Op(Choreo.FlexCode.Const, value: .2f), Op(Choreo.FlexCode.Const, value: .8f), Op(Choreo.FlexCode.Const, value: 1), Op(Choreo.FlexCode.Const, value: 1), Op(Choreo.FlexCode.NWay, 2)) - .3f) < .001f, "Flex n-way ramp is wrong.");
        src[1] = .5f;
        Array.Clear(src, 0, src.Length);
        Choreo.FlexRules.Run(src, dest);
        Require(Choreo.SourceTables.Rules.Length > 20 && Choreo.SourceTables.Controllers.Length > 20 && Choreo.SourceTables.Descs.Length > 20, "The baked flex tables are missing.");
        for (int i = 0; i < dest.Length; i++)
            if (float.IsNaN(dest[i]) || Mathf.Abs(dest[i]) > 100f) Require(false, $"A baked flex rule produced an invalid weight at descriptor {i} ({dest[i]}).");

        // viseme blending at known phoneme times (phonemeconverter.cpp, c_baseflex.cpp SetupWeights)
        int firstCode = Choreo.SourceTables.Normal[0].Code;
        int secondCode = Choreo.SourceTables.Normal.Length > 1 ? Choreo.SourceTables.Normal[1].Code : firstCode;
        var sentence = new Choreo.SentenceData(new[]
        {
            new Choreo.Phone(firstCode, "a", 0f, .2f),
            new Choreo.Phone(secondCode, "b", .2f, .4f)
        });
        var vis = new float[Choreo.SourceTables.Controllers.Length];
        Choreo.Visemes.Accumulate(sentence, .1f, .4f, vis);
        float inside = 0f, after = 0f;
        foreach (float v in vis) inside += v;
        Require(inside > .1f, $"Visemes.Accumulate gave no weights inside a phone ({inside}).");
        Array.Clear(vis, 0, vis.Length);
        Choreo.Visemes.Accumulate(sentence, .5f, .4f, vis);
        foreach (float v in vis) after += v;
        Require(after < .01f, $"Visemes.Accumulate leaked weights after the sentence ({after}).");

        // flex animation layer at known times
        int jaw = Choreo.FlexRules.Controller("jaw_drop");
        Require(jaw >= 0, "jaw_drop controller missing from the baked flex tables.");
        var flexEvent = new Choreo.ChoreoEvent
        {
            type = Choreo.EventType.FlexAnimation, start = 0f, end = 2f,
            tracks = new[]
            {
                new Choreo.FlexAnimationTrack
                {
                    name = "jaw_drop", min = 0f, max = 1f,
                    magnitude = new Choreo.Ramp
                    {
                        samples = new[]
                        {
                            new Choreo.ExpressionSample(0f, 0f), new Choreo.ExpressionSample(1f, 0f),
                            new Choreo.ExpressionSample(2f, 1f), new Choreo.ExpressionSample(3f, 1f)
                        }
                    }
                }
            }
        };
        var values = new float[Choreo.SourceTables.Controllers.Length];
        var layer = new Choreo.SceneFlexLayer(flexEvent, null);
        layer.Mix(values, 1.5f, 1f);
        Require(Mathf.Abs(values[jaw] - .5f) < .08f, $"FlexAnimation layer weight at the track midpoint was {values[jaw]}.");
        layer.Mix(values, 2f, 1f);
        Require(values[jaw] > .79f && values[jaw] <= 1.0001f, $"FlexAnimation layer weight at the track end was {values[jaw]}.");
        Debug.Log($"Source choreo flex verified: {can.Events.Length} can scene events, {roles} role, {speaks} speak, {triggers} trigger, curve math, flex ops, {Choreo.SourceTables.Rules.Length} baked rules, visemes and flex layers.");
    }

    private static void VerifyShadowControl(SourceGeometry geometry, GameObject player)
    {
        var io = new GameObject("shadow test").AddComponent<SourceEntityIO>();
        SourceEntityIO.Actor Add(string kind, string name, string keys = "", GameObject obj = null)
        {
            string text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '40000 40000 52000' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0], obj);
        }
        void Send(SourceEntityIO.Actor actor, string command, string parameter = "") =>
            io.Input(actor, command, parameter, player);
        var control = Add("shadow_control", "controller", "'angles' '0 0 0' 'direction' '0 1 0' 'color' '128 96 64' 'distance' '100'");
        var origin = control.Object.transform.position;
        var floor = new GameObject("floor").AddComponent<BoxCollider>();
        floor.transform.SetParent(io.transform);
        floor.transform.position = origin - Vector3.up * .05f;
        floor.size = new Vector3(8, .1f, 8);
        var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.transform.SetParent(io.transform);
        cube.transform.position = origin + Vector3.up * (40 * SourceBsp.Units);
        cube.transform.localScale = Vector3.one * (10 * SourceBsp.Units);
        var prop = Add("prop_dynamic", "caster", "", cube);
        Add("shadow_control", "disabled", "'disableallshadows' '1'");
        var template = Add("point_template", "maker", "'Template01' 'disabled'");
        io.BindTemplates();
        Physics.SyncTransforms();
        io.ActivateShadows(io.Actors, geometry);
        io.UpdateShadows(origin);
        var shadow = io.GetComponentsInChildren<MeshRenderer>().Single(r => r.name == "projected map shadow");
        var material = shadow.sharedMaterial;
        var delta = shadow.transform.position - origin;
        Require(shadow.enabled && material.GetTexture("_BaseMap")?.name == "decals/simpleshadow" &&
            Mathf.Abs(material.GetVector("_SourceTint").y - 96 / 255f) < .001f && delta.x > 0 && delta.z > 0 &&
            Mathf.Abs(delta.x / delta.z - Mathf.Sqrt(3)) < .01f, "Zero-angle shadow fallback or tint failed.");
        Require(material.GetFloat("_SourceSolidAlpha") == 0, "The shadow ignores its own alpha, that draws it inside out.");
        Send(control, "SetShadowsDisabled", "1");
        Require(!shadow.enabled, "Disabled shadow still visible.");
        Send(control, "SetShadowsDisabled", "0");
        Send(control, "SetDistance", "20");
        io.UpdateShadows(origin);
        Require(!shadow.enabled, "Shadow exceeded the maximum cast distance.");
        Send(control, "SetDistance", "100");
        Send(control, "SetAngles", "0 0 0");
        io.UpdateShadows(origin);
        Require(!shadow.enabled, "SetAngles incorrectly used the spawn fallback.");
        Send(control, "SetAngles", "90 0 0");
        Send(control, "Color", "10 90 120 0");
        io.UpdateShadows(origin);
        Require(shadow.enabled && Mathf.Abs(shadow.transform.position.x - origin.x) < .001f &&
            Mathf.Abs(material.GetVector("_SourceTint").z - 120 / 255f) < .001f, "SetAngles or Color failed.");
        Send(prop, "DisableShadow");
        io.UpdateShadows(origin);
        Require(!shadow.enabled, "Prop DisableShadow ignored.");
        Send(prop, "EnableShadow");
        Send(control, "Direction", "0 2 -2");
        io.UpdateShadows(origin);
        Require(shadow.enabled && shadow.transform.position.z > origin.z, "Prop enable or direction input failed.");
        Send(template, "ForceSpawn");
        io.UpdateShadows(origin);
        Require(!shadow.enabled, "Template did not install the disabled controller.");
        Send(control, "SetDistance", "110");
        io.UpdateShadows(origin);
        Require(shadow.enabled, "Updated controller did not reapply all parameters.");
        Send(prop, "Kill");
        io.UpdateShadows(origin);
        Require(!shadow || !shadow.enabled, "Removed caster left its shadow behind.");
        UnityEngine.Object.DestroyImmediate(io.gameObject);
        Debug.Log("Source shadow control verified: mounted mask, zero angles, direction, color, distance, disable, prop overrides, templates and removal.");
    }

    private static void VerifyMicrophones(SourceGeometry geometry, GameObject player)
    {
        var io = new GameObject("microphone test").AddComponent<SourceEntityIO>();
        io.BindAudio(() => geometry.VisualContent.Soundscapes("d1_trainstation_01"), geometry.LoadSound);
        SourceEntityIO.Actor Add(string kind, string name, string keys = "")
        {
            string text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '40000 40000 51000' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
        }
        void Send(SourceEntityIO.Actor actor, string command, string parameter = "") =>
            io.Input(actor, command, parameter, player);
        io.CreateNpc = entity =>
        {
            var obj = new GameObject("microphone talker");
            obj.transform.SetParent(io.transform);
            obj.transform.position = entity.Position;
            return obj.AddComponent<GPhys.Abstracts.GNPC>();
        };
        var talker = Add("npc_citizen", "announcer");
        var position = Add("info_target", "mic_origin");
        var speaker = Add("info_target", "speaker");
        var second = Add("info_target", "second");
        var source = Add("ambient_generic", "voice", "'message' 'ambient/atmosphere/station_ambience_stereo_loop1.wav' 'spawnflags' '16' 'pitch' '90' 'health' '10' 'radius' '2025'");
        var routed = Add("math_counter", "routed");
        var heard = Add("math_counter", "heard");
        var level = Add("math_counter", "level");
        var blasts = Add("math_counter", "blasts");
        var impacts = Add("math_counter", "impacts");
        Add("filter_activator_name", "voice_only", "'filtername' 'voice'");
        var mic = Add("env_microphone", "mic", "'target' 'mic_origin' 'listenfilter' 'voice_only' 'speakername' 'speaker' " +
            "'speaker_dsp_preset' '58' 'sensitivity' '0' 'smoothfactor' '1' 'maxrange' '100' 'spawnflags' '81' 'StartDisabled' '1' " +
            "'OnRoutedSound' 'routed,Add,1,0,-1' 'OnHeardSound' 'heard,Add,1,0,-1' 'SoundLevel' 'level,SetValue,,0,-1'");
        Add("env_microphone", "blast_mic", "'spawnflags' '32' 'OnHeardSound' 'blasts,Add,1,0,-1'");
        Add("env_microphone", "impact_mic", "'spawnflags' '8' 'OnHeardSound' 'impacts,Add,1,0,-1'");
        var explosion = Add("env_explosion", "test_blast", "'iMagnitude' '1' 'spawnflags' '118'");
        var maker = Add("point_template", "mic_maker", "'Template01' 'mic_template'");
        Add("env_microphone", "mic_template", "'StartDisabled' '1' 'speakername' 'second' 'maxrange' '120'");
        io.BindTemplates();
        io.StartMap();
        Vector3 origin = position.Object.transform.position;
        mic.Object.transform.position += Vector3.right * 20;
        speaker.Object.transform.position += Vector3.forward * 4;
        source.Object.transform.position = origin + Vector3.right * (72 * SourceBsp.Units);
        Send(source, "PlaySound");
        var voice = source.Sound;
        Require(voice && !voice.mute && routed.Value == 0, "Disabled microphone routed a sound.");
        Send(mic, "Enable");
        Require(!io.RouteSound(position.Object, voice, voice.clip, 60) &&
            !io.RouteSound(source.Object, voice, voice.clip, 0) && routed.Value == 0,
            "ListenFilter or IGNORE_NONATTENUATED let a sound through.");
        voice.transform.position = origin + Vector3.right * (101 * SourceBsp.Units);
        Require(!io.RouteSound(source.Object, voice, voice.clip, 60), "Microphone ignored MaxRange.");
        voice.transform.position = origin + Vector3.right * (72 * SourceBsp.Units);
        // it's a looping one, asking again while it's on does nothing.
        Send(source, "StopSound");
        Send(source, "PlaySound");
        var copy = speaker.Object.GetComponentInChildren<AudioSource>();
        Require(voice.mute && copy && copy.loop && copy.clip == voice.clip && Mathf.Approximately(copy.pitch, .9f) &&
            Mathf.Abs(copy.volume - SourceEntityIO.SoundGain(75, 72)) < .001f &&
            copy.transform.position == speaker.Object.transform.position && SourceGameHooks.LastSpeakerPreset == 58 &&
            routed.Value == 1 && heard.Value == 0, "Speaker lost gain, pitch, preset, swallow, origin or routing output.");
        Send(mic, "Disable");
        Require(!copy.isPlaying, "Disable left the routed sound playing.");
        Send(mic, "SetSpeakerName", "second");
        Send(mic, "Enable");
        Send(source, "StopSound");
        Send(source, "PlaySound");
        Require(second.Object.GetComponentInChildren<AudioSource>() && routed.Value == 2, "SetSpeakerName failed.");
        float now = Time.time;
        SourceEntityIO.WeaponNoise(origin, position.Object.transform, false);
        SourceEntityIO.WeaponNoise(origin, source.Object.transform, true);
        SourceEntityIO.WeaponNoise(voice.transform.position, source.Object.transform, false);
        Send(explosion, "Explode");
        io.UpdateMicrophones(now + .05f);
        Require(heard.Value == 0 && impacts.Value == 0 && blasts.Value == 0, "Microphone polled early.");
        io.UpdateMicrophones(now + .11f);
        Require(heard.Value == 1 && impacts.Value == 1 && blasts.Value == 1 &&
            Mathf.Abs(level.Value - .0952f) < .0001f, $"Noise masks, smoothing or sensitivity failed at {level.Value}.");
        io.UpdateMicrophones(now + .26f);
        Require(heard.Value == 1 && blasts.Value == 1 && impacts.Value == 2 &&
            Mathf.Abs(level.Value - .08568f) < .0001f, "Noise duration or smoothing tail failed.");
        io.UpdateMicrophones(now + .6f);
        Require(impacts.Value == 2, "Bullet impact did not expire.");
        Send(mic, "Kill");
        Send(source, "StopSound");
        Send(source, "PlaySound");
        Require(mic.Removed && !voice.mute && routed.Value == 2, "Removed microphone still routed.");
        Send(maker, "ForceSpawn");
        var clone = io.Find("mic_template&0001");
        Require(clone != null && !clone.Enabled, "Microphone clone lost StartDisabled.");
        Send(clone, "Enable");
        Send(source, "StopSound");
        int previous = second.Object.GetComponentsInChildren<AudioSource>().Length;
        Send(source, "PlaySound");
        Require(!voice.mute && second.Object.GetComponentsInChildren<AudioSource>().Length == previous + 1,
            "Clone was not activated or swallowed sound without the flag.");
        Send(source, "StopSound");
        Require(second.Object.GetComponentsInChildren<AudioSource>().All(audio => !audio.isPlaying), "StopSound leaked a routed loop.");
        Send(clone, "SetSpeakerName", "announcer");
        var speech = talker.Npc.gameObject.AddComponent<AudioSource>();
        speech.spatialBlend = 1;
        speech.volume = .6f;
        io.OnNpcAudio(speech, voice.clip, .5f, true);
        var relay = speech.GetComponentsInChildren<AudioSource>().Single(s => s != speech);
        Require(!relay.loop && Mathf.Abs(relay.volume - .3f * SourceEntityIO.SoundGain(80, 0)) < .001f,
            "NPC one-shot lost its playback gain.");
        io.OnNpcAudio(relay, voice.clip, 1, false);
        Require(speech.GetComponentsInChildren<AudioSource>().Length == 2, "An NPC speaker fed back into its microphone.");
        UnityEngine.Object.DestroyImmediate(io.gameObject);
        Debug.Log("Source microphones verified: activation, filters, target range, speaker routing, gain, preset request, swallow, noise masks, smoothing, expiry, templates, NPC feedback and cleanup.");
    }

    private static async Awaitable VerifySoundscapes(SourceGeometry geometry, GameObject player)
    {
        Require(SourceEntityIO.SoundGain(0, 4096) == 1 &&
            Mathf.Abs(SourceEntityIO.SoundGain(60, 72) - .48637f) < .0001f &&
            SourceEntityIO.SoundGain(60, 16000) == .001f, "Reference gain, foliage or far attenuation changed.");
        var stock = geometry.VisualContent.Soundscapes("d1_trainstation_01").Resolve("D1_TRAINSTATION.platform");
        Require(stock?.Room == 1 && Mathf.Approximately(stock.DspVolume, .8f) &&
            stock.Layers.Any(layer => layer.Random && layer.AroundListener && layer.Waves.Length == 3 &&
                layer.Time == new Vector2(10, 45)) &&
            stock.Layers.Any(layer => !layer.Random && Mathf.Approximately(layer.Volume.x, .4f) &&
                geometry.LoadSound(layer.Waves[0])), "The installed platform mix lost its DSP, nested random waves or loop.");

        const string wave = "ambient/atmosphere/station_ambience_stereo_loop1.wav";
        const string script = "root { dsp 8 dsp_player 5 dsp_volume 0.7 playsoundscape { name nested volume 0.5 positionoverride 2 } } " +
            "nested { dsp 28 playlooping { wave " + wave + " pitch 90 volume 0.6 } } " +
            "dry { dsp 0 playlooping { wave " + wave + " volume 1 } playlooping { wave " + wave + " volume 1 position 7 } } " +
            "recursive { playsoundscape { name recursive } playlooping { wave " + wave + " volume 1 } }";
        var bank = new SourceSoundscapes(path => System.Text.Encoding.UTF8.GetBytes(path switch
        {
            "scripts/soundscapes_manifest.txt" => "manifest { file scripts/base.txt }",
            "scripts/base.txt" => script,
            "scripts/soundscapes_test.txt" => "maponly { dsp 27 }",
            _ => ""
        }), "test");
        Require(bank.Resolve("maponly")?.Room == 27 && bank.Resolve("recursive")?.Layers.Count == 9 &&
            bank.Resolve("missing") == null, "Soundscape map lookup or recursion bound changed.");

        var io = new GameObject("soundscape test").AddComponent<SourceEntityIO>();
        io.BindAudio(() => bank, geometry.LoadSound);
        io.WaterPhysics = geometry.WaterPhysics;
        SourceEntityIO.Actor Add(string kind, string name, string keys = "")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '40000 40000 49000' {keys} }}";
            return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
        }
        var anchor = Add("info_target", "sound_anchor");
        var count = Add("math_counter", "heard");
        var main = Add("env_soundscape", "local", "'radius' '100' 'soundscape' 'root' 'position2' 'sound_anchor' " +
            "'StartDisabled' '1' 'OnPlay' 'heard,Add,1,0,-1'");
        var far = Add("env_soundscape", "global", "'radius' '-1' 'soundscape' 'dry'");
        var proxy = Add("env_soundscape_proxy", "proxy", "'radius' '20' 'MainSoundscapeName' 'local'");
        var a = Add("env_soundscape_triggerable", "a", "'soundscape' 'dry' 'StartDisabled' '1'");
        var b = Add("env_soundscape_triggerable", "b", "'soundscape' 'root' 'StartDisabled' '1'");
        var ta = Add("trigger_soundscape", "ta", "'soundscape' 'a'");
        var tb = Add("trigger_soundscape", "tb", "'soundscape' 'b'");
        var maker = Add("point_template", "spawn_proxy", "'Template01' 'proxy'");
        io.BindTemplates();
        Vector3 origin = main.Object.transform.position;
        anchor.Object.transform.position += Vector3.right * 3;
        far.Object.transform.position += Vector3.left * 10;
        io.StartMap();
        io.SelectSoundscape(origin);
        Require(io.ActiveSoundscape == far && SourceGameHooks.CurrentMix?.Room == 0 &&
            io.GetComponentsInChildren<AudioSource>().Length == 1, "Disabled, template or missing position played.");
        io.Input(main, "Enable", "", player);
        io.SelectSoundscape(origin);
        io.SelectSoundscape(origin);
        var loop = io.GetComponentsInChildren<AudioSource>().Single(sound => sound.spatialBlend == 1);
        var mix = SourceGameHooks.CurrentMix;
        Require(io.ActiveSoundscape == main && count.Value == 1 && mix?.Room == 8 && mix.Player == 5 &&
            Mathf.Approximately(mix.DspVolume, .7f) && loop.loop && loop.clip && Mathf.Approximately(loop.pitch, .9f) &&
            loop.transform.position == anchor.Object.transform.position && Mathf.Approximately(loop.volume, .05f),
            "OnPlay, parent DSP, starting volume or nested position override failed.");
        io.Input(far, "Disable", "", player);
        io.SelectSoundscape(origin + Vector3.forward * 9);
        Require(io.ActiveSoundscape == main, "Leaving every radius should retain the last mix.");
        io.Input(far, "ToggleEnabled", "", player);
        io.SelectSoundscape(origin + Vector3.forward * 9);
        Require(io.ActiveSoundscape == far, "An out-of-range incumbent blocked the global replacement.");
        var wall = new GameObject("sound barrier").AddComponent<BoxCollider>();
        wall.transform.SetParent(io.transform, false);
        wall.transform.position = origin + Vector3.right * .5f;
        wall.size = new Vector3(.2f, 2, 2);
        Physics.SyncTransforms();
        io.SelectSoundscape(origin + Vector3.right);
        Require(io.ActiveSoundscape == far, "A soundscape played through a wall.");
        wall.isTrigger = true;
        io.WaterPhysics.Add(wall);
        io.SelectSoundscape(origin + Vector3.right);
        io.WaterPhysics.Remove(wall);
        Require(io.ActiveSoundscape == far, "A soundscape played through water.");
        io.SelectSoundscape(origin + Vector3.right);
        Require(io.ActiveSoundscape == main && count.Value == 2, "The nearest audible soundscape did not take over.");
        io.Input(maker, "ForceSpawn", "", player);
        var clone = io.Find("proxy&0001");
        Require(clone != null, "Missing soundscape proxy clone.");
        io.SelectSoundscape(origin);
        Require(io.ActiveSoundscape == main, "An equal distance replaced the current soundscape.");
        io.Input(main, "Disable", "", player);
        io.SelectSoundscape(origin);
        Require(io.ActiveSoundscape == clone && SourceGameHooks.CurrentMix?.Room == 8 &&
            io.GetComponentsInChildren<AudioSource>().Single(s => s.spatialBlend == 1) == loop &&
            loop.transform.position == anchor.Object.transform.position, "Proxy failed to reuse the local sound.");
        io.Input(clone, "Kill", "", player);
        io.SelectSoundscape(origin);
        Require(io.ActiveSoundscape == far, "Killed proxy kept priority.");
        io.Contact(ta, player, true);
        io.Contact(tb, player, true);
        Require(io.ActiveSoundscape == b, "Most recent soundscape trigger lost priority.");
        io.Contact(tb, player, false);
        Require(io.ActiveSoundscape == a, "Previous soundscape trigger was not restored.");
        io.Contact(ta, player, false);
        io.Input(far, "Disable", "", player);
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        var dry = io.GetComponentsInChildren<AudioSource>().Single(sound => sound.spatialBlend == 0);
        Require(dry.volume > 0f && dry.volume <= 1f, "Ambient loop did not fade in or was duplicated.");
        UnityEngine.Object.DestroyImmediate(io.gameObject);
        Debug.Log("Source soundscapes verified: station script, nesting, DSP requests, positions, audibility, water, ties, outputs, proxy templates, trigger stack and loop fade.");
    }

    private static async Awaitable VerifyFires(SourceEntityIO io, GameObject player)
    {
        SourceEntityIO.Actor Add(string kind, string name, string keys = "", string at = "40000 40000 45000")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '{at}' {keys} }}";
            var actor = io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            if (kind.StartsWith("npc_", StringComparison.Ordinal)) io.Input(actor, "Spawn", "", player);
            return actor;
        }
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);
        SourceEntityIO.Actor Counter(string name) => Add("math_counter", name, at: "0 0 9000");
        string Out(string counter, int add) => $"'{counter},Add,{add},0,-1'";
        Vector3 home = Add("info_target", "fi_ref").Object.transform.position;
        Vector3 Base(float slot) => home + new Vector3(slot * 30f, 0f, 0f);
        SourceEntityIO.Actor Fire(string name, Vector3 at, string keys)
        {
            var actor = Add("env_fire", name, keys);
            actor.Object.transform.position = at;
            return actor;
        }
        SourceEntityIO.Actor Move(SourceEntityIO.Actor actor, Vector3 at)
        {
            actor.Object.transform.position = at;
            return actor;
        }
        SourceEntityIO.Actor Npc(string name) => Add("npc_zombie", name, "'health' '1000'", "42000 42000 45000");
        void Place(SourceEntityIO.Actor npc, Vector3 at)
        {
            npc.Npc.transform.position = at;
            npc.Npc.maxHealth = 1000f;
            npc.Npc.SetHealth(1000f);
        }

        // fire.cpp:644-690: start disabled, enable, disable, start fire and both outputs.
        var igniteCount = Counter("fi_cnt_ignite");
        var extinguishCount = Counter("fi_cnt_ext");
        var inputFire = Fire("fi_input", Base(0), $"'firesize' '100' 'fireattack' '0.05' 'spawnflags' '17' 'startdisabled' '1' 'OnIgnited' {Out("fi_cnt_ignite", 1)} 'OnExtinguished' {Out("fi_cnt_ext", 1)}");
        Send(inputFire, "StartFire");
        Require(igniteCount.Value == 0f && !inputFire.Fire.Burning, "An env_fire started while StartDisabled.");
        Send(inputFire, "Enable");
        Send(inputFire, "StartFire");
        Require(inputFire.Fire.Burning && igniteCount.Value == 1f, "Enable and StartFire did not ignite an env_fire.");
        Send(inputFire, "Disable");
        Require(!inputFire.Fire.Burning && extinguishCount.Value == 1f, "Disable did not extinguish a burning env_fire.");
        Send(inputFire, "StartFire");
        Require(!inputFire.Fire.Burning && igniteCount.Value == 1f, "A disabled env_fire restarted on StartFire.");
        Send(inputFire, "Enable");
        Require(!inputFire.Fire.Burning && igniteCount.Value == 1f, "Enable alone restarted an extinguished env_fire.");
        Send(inputFire, "StartFire");
        Require(inputFire.Fire.Burning && igniteCount.Value == 2f, "An enabled env_fire did not restart.");
        Send(inputFire, "Disable");

        // fire.cpp:757-771: Activate starts only SF_FIRE_START_ON fires once at map start.
        var starter = new GameObject("Source fire start fixture").AddComponent<SourceEntityIO>();
        starter.transform.SetParent(io.transform.parent, false);
        SourceEntityIO.Actor Mini(string kind, string text) => starter.Add(SourceBsp.ReadEntities(
            $"{{ 'classname' '{kind}' {text} }}".Replace('\'', '"'))[0]);
        var startCount = Mini("math_counter", "'targetname' 'fi_mini_cnt' 'origin' '0 0 9000'");
        var autoFire = Mini("env_fire", $"'origin' '0 0 45000' 'firesize' '64' 'fireattack' '0.05' 'spawnflags' '20' 'OnIgnited' {Out("fi_mini_cnt", 1)}");
        var idleFire = Mini("env_fire", "'origin' '0 30000 45000' 'firesize' '64' 'fireattack' '0.05' 'spawnflags' '16'");
        starter.StartMap();
        Require(startCount.Value == 1f && autoFire.Fire.Burning && !idleFire.Fire.Burning,
            $"Map start did not ignite only the START_ON fire ({startCount.Value}).");
        // point_template.cpp:398 and mapentities.cpp:295-306: template spawns are activated too.
        var template = Mini("point_template", "'targetname' 'fi_tmpl' 'origin' '0 0 9000' 'Template01' 'fi_tmpl_fire'");
        var templateFire = Mini("env_fire", $"'targetname' 'fi_tmpl_fire' 'origin' '0 0 46000' 'firesize' '64' 'fireattack' '0.05' 'spawnflags' '20' 'OnIgnited' {Out("fi_mini_cnt", 1)}");
        starter.BindTemplates();
        starter.Input(template, "ForceSpawn", "", player);
        var spawnedFire = starter.Actors.FirstOrDefault(actor => actor.Entity.Kind == "env_fire" && !actor.TemplateOnly &&
            !actor.Removed && actor.Entity.Keys.Get("targetname").StartsWith("fi_tmpl_fire", StringComparison.Ordinal));
        Require(spawnedFire != null && spawnedFire != templateFire && spawnedFire.Fire.Burning && startCount.Value == 2f,
            $"A template spawned START_ON fire did not ignite ({startCount.Value}).");
        UnityEngine.Object.Destroy(starter.gameObject);

        // fire.cpp:891-1040: damage is integer, non-players need the half-size box, line of sight uses MASK_FIRE_SOLID.
        var npcA = Npc("fi_a");
        var npcB = Npc("fi_b");
        var npcC = Npc("fi_c");
        Place(npcA, Base(1) + Vector3.right * .8f);
        Place(npcB, Base(1) + Vector3.left * 2f);
        Physics.SyncTransforms();
        Send(Fire("fi_damage", Base(1), "'firesize' '256' 'fireattack' '0.05' 'damagescale' '1' 'spawnflags' '28'"), "StartFire");
        Require(npcA.Npc.CurrentHealth == 993f && npcB.Npc.CurrentHealth == 1000f,
            $"Fire damage or the half-size box was wrong ({npcA.Npc.CurrentHealth}, {npcB.Npc.CurrentHealth}).");
        var wall = new GameObject("Source fire wall");
        wall.transform.position = Base(2) + Vector3.right * .5f;
        wall.AddComponent<BoxCollider>().size = new Vector3(.4f, 3f, 3f);
        Place(npcA, Base(2) + Vector3.right * 1f);
        Place(npcC, Base(2) + Vector3.left * 1f);
        Physics.SyncTransforms();
        Send(Fire("fi_los", Base(2), "'firesize' '256' 'fireattack' '0.05' 'damagescale' '1' 'spawnflags' '28'"), "StartFire");
        Require(npcA.Npc.CurrentHealth == 1000f && npcC.Npc.CurrentHealth == 993f,
            $"A wall did not block fire damage ({npcA.Npc.CurrentHealth}, {npcC.Npc.CurrentHealth}).");
        UnityEngine.Object.Destroy(wall);

        // fire.cpp:1015: players use the full box only and take damage through GTHealth.
        Vector3 oldPlayer = player.transform.position;
        var healthObject = new GameObject("Source fire health");
        var health = healthObject.AddComponent<GTHealth>();
        health.currentHealth = 100f;
        GTHealth.Instance = health;
        try
        {
            player.transform.position = Base(3) + Vector3.right * 2f;
            Physics.SyncTransforms();
            var nearPlayer = Fire("fi_player", Base(3), "'firesize' '256' 'fireattack' '0.05' 'damagescale' '1' 'spawnflags' '28'");
            Send(nearPlayer, "StartFire");
            Require(health.currentHealth == 93f, $"The player took {100f - health.currentHealth:0.##} fire damage instead of 7.");
            player.transform.position = Base(3) + Vector3.right * 3f;
            Physics.SyncTransforms();
            var farPlayer = Fire("fi_player_far", Base(3), "'firesize' '256' 'fireattack' '0.05' 'damagescale' '1' 'spawnflags' '28'");
            Send(farPlayer, "StartFire");
            Require(health.currentHealth == 93f, "A fire damaged the player outside its box.");
            Send(nearPlayer, "Disable");
            Send(farPlayer, "Disable");
        }
        finally
        {
            GTHealth.Instance = null;
            player.transform.position = oldPlayer;
            Physics.SyncTransforms();
            UnityEngine.Object.Destroy(healthObject);
        }

        // func_break.cpp:823-866 and props.cpp:100-180: burn damage accumulates, minhealthdmg gates it, surf ignores it.
        var breakCount = Counter("fi_cnt_break");
        var breakable = Move(Add("func_breakable", "fi_break", $"'health' '1' 'OnBreak' {Out("fi_cnt_break", 1000)}"), Base(4) + Vector3.right * .5f);
        var tough = Move(Add("func_breakable", "fi_tough", "'health' '3'"), Base(4) + Vector3.left * .5f);
        var minimum = Move(Add("func_breakable", "fi_min", "'health' '1' 'minhealthdmg' '5'"), Base(4) + Vector3.forward * .5f);
        var surf = Move(Add("func_breakable_surf", "fi_surf", $"'health' '1' 'OnBreak' {Out("fi_cnt_break", 2000)}"), Base(4) + Vector3.back * .5f);
        var breakProp = Move(Add("prop_physics", "fi_prop", $"'health' '1' 'OnBreak' {Out("fi_cnt_break", 4000)}"), Base(4) + Vector3.right * .8f + Vector3.forward * .8f);
        Physics.SyncTransforms();
        Send(Fire("fi_breakfire", Base(4), "'firesize' '256' 'fireattack' '0.05' 'damagescale' '0' 'spawnflags' '28'"), "StartFire");
        Require(breakable.Removed && breakProp.Removed && breakCount.Value == 5000f && !surf.Removed && !minimum.Removed && !tough.Removed,
            $"Fire breakables were wrong ({breakCount.Value}).");
        Require(Mathf.Abs(tough.BreakHealth - 2f) < .01f, $"Burn damage did not accumulate on a func_breakable ({tough.BreakHealth}).");

        // fire.cpp:707: the drop trace lands on the floor unless SF_FIRE_DONT_DROP is set.
        var floorObject = new GameObject("Source fire floor");
        floorObject.transform.position = Base(5) + Vector3.down * .5f;
        floorObject.AddComponent<BoxCollider>().size = new Vector3(2f, 1f, 2f);
        Physics.SyncTransforms();
        var dropFire = Fire("fi_drop", Base(5) + Vector3.up * .8f, "'firesize' '64' 'fireattack' '0.05' 'spawnflags' '1'");
        Send(dropFire, "StartFire");
        var keepFire = Fire("fi_keep", Base(5) + Vector3.right * 1.5f + Vector3.up * .8f, "'firesize' '64' 'fireattack' '0.05' 'spawnflags' '17'");
        Send(keepFire, "StartFire");
        Require(Mathf.Abs(dropFire.Object.transform.position.y - Base(5).y) < .02f &&
            Mathf.Abs(keepFire.Object.transform.position.y - (Base(5).y + .8f)) < .02f,
            $"Fire drop trace was wrong ({dropFire.Object.transform.position.y - Base(5).y}, {keepFire.Object.transform.position.y - Base(5).y}).");
        Send(dropFire, "Disable");
        Send(keepFire, "Disable");
        UnityEngine.Object.Destroy(floorObject);

        // fire.cpp:925-931 and 1188-1208: fuel burns out after the fade, infinity ignores health, DIE_PERMANENT removes.
        var fuelCount = Counter("fi_cnt_fuel");
        var fuelFire = Fire("fi_fuel", Base(6), $"'firesize' '64' 'fireattack' '0.05' 'health' '0.5' 'spawnflags' '20' 'OnExtinguished' {Out("fi_cnt_fuel", 1)}");
        var foreverFire = Fire("fi_inf", Base(6) + Vector3.right * 2f, $"'firesize' '64' 'fireattack' '0.05' 'health' '0.2' 'spawnflags' '21' 'OnExtinguished' {Out("fi_cnt_fuel", 10)}");
        var goneFire = Fire("fi_gone", Base(6) + Vector3.left * 2f, $"'firesize' '64' 'fireattack' '0.05' 'health' '0.5' 'spawnflags' '148' 'OnExtinguished' {Out("fi_cnt_fuel", 100)}");
        Send(fuelFire, "StartFire");
        Send(foreverFire, "StartFire");
        Send(goneFire, "StartFire");
        Require(fuelFire.Fire.Burning && foreverFire.Fire.Burning && goneFire.Fire.Burning && fuelCount.Value == 0f, "Fuel fires did not start.");
        await Awaitable.WaitForSecondsAsync(2.2f);
        Require(!fuelFire.Fire.Burning && !fuelFire.Removed && fuelCount.Value == 101f, $"A fuel fire did not burn out and stay ({fuelCount.Value}).");
        Require(foreverFire.Fire.Burning && !foreverFire.Removed, "SF_FIRE_INFINITE let a fire burn out.");
        Require(goneFire.Removed && goneFire.Object == null && fuelCount.Value == 101f, $"A DIE_PERMANENT fire was not removed ({goneFire.Removed}, {fuelCount.Value}).");
        Send(fuelFire, "StartFire");
        Require(fuelFire.Fire.Burning, "A burned out fire could not be relit.");
        Send(fuelFire, "Disable");
        Send(foreverFire, "Disable");

        // fire.cpp:675-690: Extinguish clears SF_FIRE_INFINITE and both inputs fade out after the given time.
        var extInputCount = Counter("fi_cnt_extin");
        var extFire = Fire("fi_ext", Base(7), $"'firesize' '64' 'fireattack' '0.05' 'health' '0.3' 'spawnflags' '21' 'OnExtinguished' {Out("fi_cnt_extin", 1)}");
        Send(extFire, "StartFire");
        Send(extFire, "Extinguish", "0.25");
        Require(extFire.Fire.Burning && extInputCount.Value == 0f, "Extinguish did not wait for its fade time.");
        await Awaitable.WaitForSecondsAsync(.5f);
        Require(!extFire.Fire.Burning && extInputCount.Value == 1f && !extFire.Removed, $"Extinguish did not put the fire out ({extInputCount.Value}).");
        Send(extFire, "StartFire");
        await Awaitable.WaitForSecondsAsync(1.7f);
        Require(extInputCount.Value == 2f && !extFire.Fire.Burning && !extFire.Removed,
            $"Extinguish did not clear SF_FIRE_INFINITE ({extInputCount.Value}).");
        var tempFire = Fire("fi_temp", Base(7) + Vector3.right * 2f, $"'firesize' '64' 'fireattack' '0.05' 'spawnflags' '21' 'OnExtinguished' {Out("fi_cnt_extin", 10)}");
        Send(tempFire, "StartFire");
        Send(tempFire, "ExtinguishTemporary", "0.2");
        await Awaitable.WaitForSecondsAsync(.45f);
        Require(!tempFire.Fire.Burning && extInputCount.Value == 12f && !tempFire.Removed, $"ExtinguishTemporary did not put the fire out ({extInputCount.Value}).");
        Send(tempFire, "StartFire");
        Require(tempFire.Fire.Burning, "ExtinguishTemporary cleared the fire.");
        Send(tempFire, "Disable");
        // fire.cpp:1078-1085: GoOutThink still runs on a fire that is not burning and removes a DIE_PERMANENT fire.
        var coldFire = Fire("fi_cold", Base(7) + Vector3.left * 2f, $"'firesize' '64' 'fireattack' '0.05' 'spawnflags' '148' 'OnExtinguished' {Out("fi_cnt_extin", 100)}");
        Send(coldFire, "Extinguish", "0.1");
        Require(!coldFire.Fire.Burning && extInputCount.Value == 22f, "A cold fire fired OnExtinguished at once.");
        await Awaitable.WaitForSecondsAsync(.3f);
        Require(coldFire.Removed && coldFire.Object == null && extInputCount.Value == 122f,
            $"Extinguish on a non-burning DIE_PERMANENT fire did not remove it ({extInputCount.Value}).");

        // fire.cpp:1096-1131: a burning fire shares output heat with fires in its box; ignitionpoint absorbs it first.
        var spreadCount = Counter("fi_cnt_spread");
        var sourceFire = Fire("fi_src", Base(8), $"'firesize' '64' 'fireattack' '0.05' 'spawnflags' '28' 'OnIgnited' {Out("fi_cnt_spread", 1)}");
        var absorbed = Fire("fi_absorb", Base(8) + Vector3.right * .3f, $"'firesize' '64' 'fireattack' '0.05' 'ignitionpoint' '100' 'spawnflags' '16' 'OnIgnited' {Out("fi_cnt_spread", 10)}");
        var offFire = Fire("fi_off", Base(8) + Vector3.left * .3f, $"'firesize' '64' 'fireattack' '0.05' 'spawnflags' '16' 'startdisabled' '1' 'OnIgnited' {Out("fi_cnt_spread", 100)}");
        Send(sourceFire, "StartFire");
        Require(spreadCount.Value == 1f && !absorbed.Fire.Burning && !offFire.Fire.Burning, $"Fire spread ignited a neighbor right away ({spreadCount.Value}).");
        await Awaitable.WaitForSecondsAsync(1.1f);
        Require(absorbed.Fire.Burning && spreadCount.Value == 11f && offFire.Fire.Heat == 0f && !offFire.Fire.Burning,
            $"Fire spread did not absorb and then ignite a neighbor ({spreadCount.Value}, {absorbed.Fire.Heat}).");
        Send(sourceFire, "Disable");
        Send(absorbed, "Disable");
        // fire.cpp:933-946: growth adds maxHeat/attackTime per second, so a 256 HU fire with attack 20 gains 0.32 on its first tick.
        var growthFire = Fire("fi_growth", Base(9), "'firesize' '256' 'fireattack' '20' 'spawnflags' '16'");
        Send(growthFire, "StartFire");
        Require(growthFire.Fire.Burning && Mathf.Abs(growthFire.Fire.Heat - .32f) < .001f,
            $"Fire heat growth was wrong on the first tick ({growthFire.Fire.Heat}).");
        Send(growthFire, "Disable");
        Debug.Log("Source fires verified: start disabled, inputs, outputs, map start, drop trace, heat growth, spread and ignitionpoint, burn damage, half-size box, line of sight, breakables, fuel, infinity and removal.");
    }

    private static void VerifyLadderDismounts(Transform root)
    {
        var io = new GameObject("Ladder dismount fixture").AddComponent<SourceEntityIO>();
        io.transform.SetParent(root, false);
        GameObject ladderPlayer = null;
        try
        {
            const int bx = 20000, by = 20000, bz = 90000;
            string Point(int x, int y, int z) => $"{bx + x} {by + y} {bz + z}";
            SourceEntityIO.Actor Add(string kind, string name, string keys)
            {
                string text = $"{{ 'classname' '{kind}' 'targetname' '{name}' {keys} }}";
                return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            }
            SourceEntityIO.Actor Node(string name, int x, int y, int z, string target = "")
            {
                string keys = "'origin' '" + Point(x, y, z) + "'";
                if (target.Length > 0) keys += " 'target' '" + target + "'";
                return Add("info_ladder_dismount", name, keys);
            }
            var ladderA = Add("func_useableladder", "dismount_ladder_a",
                "'point0' '" + Point(0, 0, 0) + "' 'point1' '" + Point(0, 0, 800) + "'");
            var ladderB = Add("func_useableladder", "dismount_ladder_b",
                "'point0' '" + Point(10, 0, 0) + "' 'point1' '" + Point(10, 0, 800) + "'");
            var ladderC = Add("func_useableladder", "dismount_ladder_c",
                "'point0' '" + Point(500, 0, 0) + "' 'point1' '" + Point(500, 0, 2000) + "'");
            var bottom = Node("dismount_bottom", 60, 0, 0);
            var top = Node("dismount_top", 0, 0, 840);
            var side = Node("dismount_side", 0, 20, 820);
            var filtered = Node("dismount_filtered", 20, 20, 0, "dismount_ladder_b");
            var aOnly = Node("dismount_a_only", -20, 20, 400, "dismount_ladder_a");
            Node("dismount_missing", 0, 30, 0, "missing_ladder");
            Node("dismount_far", 0, 0, 920);
            var mid = Node("dismount_mid", 530, 0, 1010);
            Node("dismount_mid_filtered", 500, 0, 1500, "dismount_ladder_a");
            var handoff = Node("dismount_handoff", 500, 0, 150, "dismount_ladder_c");
            io.BindLadders();
            Require(io.Ladders.Count == 3, $"Ladder dismount fixture built {io.Ladders.Count} climb volumes.");
            var boxA = ladderA.Object.GetComponentInChildren<BoxCollider>();
            var boxB = ladderB.Object.GetComponentInChildren<BoxCollider>();
            var boxC = ladderC.Object.GetComponentInChildren<BoxCollider>();
            void Expect(BoxCollider ladder, string name, params SourceEntityIO.Actor[] expected)
            {
                var points = io.LadderDismounts(ladder);
                bool ok = points != null && points.Count == expected.Length;
                if (ok)
                    foreach (var actor in expected)
                    {
                        Vector3 at = actor.Object.transform.position;
                        if (!points.Any(point => Vector3.Distance(point, at) < .0001f)) { ok = false; break; }
                    }
                Require(ok, $"Useable ladder {name} collected {points?.Count ?? -1} dismount nodes instead of {expected.Length}.");
            }
            // func_ladder.cpp:180: top, bottom and every 40 HU sample; within 100 HU; target key selects one ladder.
            Expect(boxA, "a", bottom, top, side, aOnly);
            Expect(boxB, "b", bottom, top, side, filtered);
            Expect(boxC, "c", mid, handoff);

            // hl_gamemovement.cpp:423: leaving the ladder end moves the player to the facing node plus 1 HU.
            Vector3 bottomWorld = SourceBsp.World(new Vector3(bx, by, bz));
            Vector3 topWorld = bottomWorld + Vector3.up * (800f * SourceBsp.Units);
            ladderPlayer = new GameObject("Fixture ladder rig");
            var body = ladderPlayer.AddComponent<Rigidbody>();
            body.useGravity = true;
            var capsuleObject = new GameObject("Fixture ladder body");
            capsuleObject.transform.SetParent(ladderPlayer.transform, false);
            capsuleObject.transform.localPosition = new Vector3(.1f, .25f, -.05f);
            var capsule = capsuleObject.AddComponent<CapsuleCollider>();
            capsule.radius = .2f;
            capsule.height = 1f;
            var climb = new MapLadder();
            var ladders = io.Ladders;
            void Move(Vector3 boundsCenter)
            {
                capsuleObject.transform.position = boundsCenter;
                Physics.SyncTransforms();
            }
            bool Step(Vector3 forward, Vector3 view) => climb.Step(ladders, capsule, body, forward, Vector3.forward, Vector2.up,
                false, false, out _, out _, true, new MapLadder.DismountLookup(io.LadderDismounts, view));
            void Attach()
            {
                Move(bottomWorld + new Vector3(-.4f, 14.9f, 0f));
                Require(Step(Vector3.right, capsule.bounds.center) && climb.attached == boxA,
                    "Ladder dismount fixture player did not attach to the useable ladder.");
            }
            void Lands(string reason, Vector3 expected)
            {
                Bounds landed = capsule.bounds;
                Require(Mathf.Abs(landed.min.y - expected.y) < .001f && Mathf.Abs(landed.center.x - expected.x) < .001f &&
                    Mathf.Abs(landed.center.z - expected.z) < .001f, $"{reason} ({landed.center}/{landed.min.y}, not feet {expected}).");
            }
            Vector3 aboveTop = topWorld + new Vector3(-.4f, .55f, 0f);
            Vector3 eye = aboveTop + Vector3.up * .4f;
            Attach();
            Move(aboveTop);
            Require(!Step(Vector3.right, eye) && !climb.attached && body.useGravity && body.linearVelocity.sqrMagnitude < .0001f,
                "Ladder dismount did not release the player at the top.");
            Vector3 exit = top.Object.transform.position + Vector3.up * SourceBsp.Units;
            Lands("The best-dot ladder dismount did not place the player at the top node", exit);

            Attach();
            Move(aboveTop);
            Require(!Step(Vector3.left, eye) && !climb.attached && body.useGravity &&
                Vector3.Distance(capsule.bounds.center, aboveTop) < .001f,
                $"A ladder dismount node behind the view moved the player to {capsule.bounds.center}.");
            Attach();
            Vector3 outOfRange = topWorld + new Vector3(-.4f, 3.55f, 0f);
            Move(outOfRange);
            Require(!Step(Vector3.right, outOfRange + Vector3.up * .4f) && !climb.attached && body.useGravity &&
                Vector3.Distance(capsule.bounds.center, outOfRange) < .001f,
                $"A ladder dismount node beyond 100 HU moved the player to {capsule.bounds.center}.");
            Attach();
            var blocker = new GameObject("Fixture dismount blocker").AddComponent<BoxCollider>();
            blocker.transform.SetParent(io.transform, true);
            blocker.transform.position = exit + new Vector3(0f, .31f, .19f);
            blocker.size = new Vector3(.8f, 1.6f, 1f);
            Move(aboveTop);
            Require(!Step(Vector3.right, eye) && !climb.attached && body.useGravity &&
                Vector3.Distance(capsule.bounds.center, aboveTop) < .001f,
                $"A blocked ladder dismount node still moved the player to {capsule.bounds.center}.");
            Attach();
            Vector3 belowBottom = bottomWorld + new Vector3(0f, -.55f, 0f);
            Move(belowBottom);
            Require(!Step(Vector3.right, belowBottom + Vector3.up * .4f) && !climb.attached && body.useGravity &&
                body.linearVelocity.sqrMagnitude < .0001f, "Ladder dismount did not release the player at the bottom.");
            Lands("Ladder dismount did not place the player at the bottom node",
                bottom.Object.transform.position + Vector3.up * SourceBsp.Units);
            Debug.Log("Source ladder dismounts verified: node search, target filter, best facing dot, top and bottom exits, 100 HU radius and blocked hull rejection.");
        }
        finally
        {
            UnityEngine.Object.Destroy(io.gameObject);
            if (ladderPlayer) UnityEngine.Object.Destroy(ladderPlayer);
        }
    }

    private static async Awaitable VerifyPaths(SourceEntityIO io, GameObject player)
    {
        SourceEntityIO.Actor Add(string kind, string name, string at, string keys = "")
        {
            var text = $"{{ 'classname' '{kind}' 'targetname' '{name}' 'origin' '{at}' {keys} }}";
            var actor = io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            if (kind.StartsWith("npc_", StringComparison.Ordinal)) io.Input(actor, "Spawn", "", player);
            return actor;
        }
        void Send(SourceEntityIO.Actor actor, string command, string value = "") => io.Input(actor, command, value, player);

        var count = Add("math_counter", "passes", "0 0 12000");
        var start = Add("path_corner", "walk_a", "0 0 12000",
            "'target' 'walk_b' 'wait' '0.5' 'activity' 'ACT_RUN' 'speed' '160' 'OnPass' 'passes,Add,1,0,-1'");
        var end = Add("path_corner", "walk_b", "150 0 12000", "'OnPass' 'passes,Add,10,0,-1'");
        var alternate = Add("path_corner", "walk_c", "0 200 12000", "'target' 'walk_b'");
        var ta = Add("path_track", "air_a", "0 0 12000", "'target' 'air_b' 'speed' '300' 'OnPass' 'passes,Add,100,0,-1'");
        var tb = Add("path_track", "air_b", "400 0 12000", "'target' 'air_c' 'altpath' 'air_a' 'OnPass' 'passes,Add,1000,0,-1'");
        var tc = Add("path_track", "air_c", "800 0 12000", "'OnPass' 'passes,Add,10000,0,-1'");
        io.BindPathCorners();
        var cop = Add("npc_metropolice", "patroller", "0 0 12000", "'target' 'walk_a'");
        var route = cop.Path;
        Require(route != null && route.Run && Mathf.Approximately(route.Speed, 160 * SourceBsp.Units), "corner activity or speed missing");
        route.Advance(1);
        route.Advance(1.4f);
        Require(count.Value == 1 && route.Waiting && route.Node == start.Object.transform, "wait or repeated OnPass");
        Send(start, "SetNextPathCorner", "walk_c");
        route.Advance(1.5f);
        Require(!route.Waiting && route.Node == alternate.Object.transform, "live corner retarget failed");
        cop.Npc.enemy = player.transform;
        cop.Npc.transform.position = alternate.Object.transform.position;
        cop.Npc.PathMotor.Step();
        Require(route.Suspended && route.Node == alternate.Object.transform, "combat did not interrupt patrol");
        cop.Npc.enemy = null;
        cop.Npc.PathMotor.Step();
        Require(!route.Suspended && route.Node == end.Object.transform, "patrol did not resume");
        cop.Npc.transform.position = end.Object.transform.position;
        cop.Npc.PathMotor.Step();
        Require(!route.Active && count.Value == 11 && !cop.Npc.assignedCorner, "terminal corner did not release its npc");

        foreach (string kind in new[] { "npc_combinegunship", "npc_helicopter", "npc_combinedropship" })
        {
            var flyer = Add(kind, "probe_" + kind, "0 0 12000", "'target' 'air_c' 'InitialSpeed' '200'");
            var path = flyer.Path;
            float before = count.Value;
            Require(path.Node == ta.Object.transform && path.Destination.transform == tc.Object.transform &&
                Mathf.Approximately(path.Speed, 200 * SourceBsp.Units), kind + " did not join at the nearest track");
            path.Advance(0);
            Require(path.Node == tb.Object.transform && Mathf.Approximately(path.Speed, 300 * SourceBsp.Units), "track speed failed");
            flyer.Npc.transform.position = tb.Object.transform.position;
            path.Advance(1);
            flyer.Npc.transform.position = tc.Object.transform.position;
            path.Advance(2);
            path.Advance(3);
            Require(count.Value == before + 11100 && path.Waiting, "track passes missing, repeated or out of order");
            Send(flyer, "FlyToSpecificTrackViaPath", "air_a");
            path.Advance(4);
            Require(path.Node == tb.Object.transform, "reverse traversal skipped a track");
            Send(flyer, "ClearTargetPath");
            Send(flyer, "SetTrack", "air_a");
            Require(path.Node == tc.Object.transform && path.Destination == path.Track, "SetTrack did not choose nearest entry");
            Send(flyer, "ChooseNearestPathPoint");
            Send(flyer, "InputStartLeading", "400");
            path.Advance(5, ta.Object.transform);
            Require(!path.Farthest && path.Destination.transform == tb.Object.transform, "leading distance was ignored");
            Send(flyer, "InputStartLeading", "50");
            path.Advance(6, end.Object.transform);
            Require(Vector3.Distance(path.Goal, (ta.Object.transform.position + tb.Object.transform.position) * .5f) < .01f,
                "leading snapped to a node instead of projecting and advancing along the segment");
            Send(flyer, "InputStartLeading", "-50");
            path.Advance(7, end.Object.transform);
            Require(path.Destination.transform == ta.Object.transform, "negative leading did not reverse");
            Send(flyer, "InputStopLeading");
            Send(flyer, "StartPatrol");
            Require(!path.Leading && path.Patrol, "track patrol inputs failed");
            Send(flyer, "StopPatrol");
            Require(!path.Patrol, "StopPatrol failed");

            var aircraft = flyer.Npc;
            Send(flyer, "ClearTargetPath");
            aircraft.transform.position = ta.Object.transform.position;
            aircraft.SourceMapCanTarget = _ => true;
            aircraft.enemy = ta.Object.transform;
            Send(flyer, "FlyToSpecificTrackViaPath", "air_c");
            before = count.Value;
            aircraft.PathMotor.Step();
            var straight = path.FlightTarget(500f * SourceBsp.Units);
            Require(Vector3.Distance(straight, tb.Object.transform.position) > 99f * SourceBsp.Units,
                kind + " lost through speed on a straight segment");
            for (int tick = 0; tick < 60 && !path.Waiting; tick++)
            {
                var speed = path.Speed > 0 ? path.Speed : 500f * SourceBsp.Units;
                var goal = path.FlightTarget(speed);
                aircraft.transform.position = Vector3.MoveTowards(aircraft.transform.position, goal, .1f * speed);
                aircraft.PathMotor.Step();
            }
            Require(path.Waiting && path.Node == tc.Object.transform && count.Value == before + 11100,
                kind + " lost a forced route to enemy selection");
            Send(flyer, "StartPatrol");
            aircraft.enemy = tc.Object.transform;
            aircraft.PathMotor.Step();
            Require(path.Patrol && path.Node == tb.Object.transform && path.Destination.transform == ta.Object.transform,
                kind + " abandoned a protected patrol or failed to reverse at the end");
            Send(flyer, "StartBreakableMovement");
            aircraft.PathMotor.Step();
            Require(!path.Patrol && path.Destination.transform == tc.Object.transform,
                kind + " ignored a breakable patrol");
            Send(flyer, "StopBreakableMovement");
            Send(flyer, "FlyToSpecificTrackViaPath", "air_a");
            aircraft.PathMotor.Step();
            Require(!path.Breakable && path.Destination.transform == ta.Object.transform,
                kind + " ignored StopBreakableMovement");
            Send(flyer, "StartPatrolBreakable");
            Require(path.Patrol && path.Breakable, kind + " ignored StartPatrolBreakable");
        }
        Send(tb, "EnableAlternatePath");
        var track = tb.Object.GetComponent<GPhys.Types.Objects.PathTrack>();
        Require(track.GetNext().transform == ta.Object.transform, "alternate path failed");
        Send(tb, "DisableAlternatePath");
        Require(track.GetNext().transform == tc.Object.transform, "alternate path did not revert");
        foreach (string kind in new[] { "npc_cscanner", "npc_manhack", "npc_crow" })
        {
            var small = Add(kind, "probe_" + kind, "0 200 12000", "'target' 'walk_c'");
            small.Npc.SourceMapCanTarget = _ => true;
            small.Npc.enemy = player.transform;
            small.Npc.PathMotor.Step();
            Require(!small.Path.Suspended && small.Npc.assignedCorner && small.Npc.assignedCorner.transform == end.Object.transform, kind + " ignored its air corner");
        }
        var walker = Add("npc_strider", "probe_strider", "148 0 12000");
        Send(walker, "SetTargetPath", "walk_a");
        Require(walker.Path.Node == end.Object.transform && Mathf.Approximately(walker.Path.Tolerance, 64 * SourceBsp.Units),
            "strider did not join closest corner");
        Send(walker, "ClearTargetPath");
        Require(!walker.Path.Active, "strider did not release path");

        var surface = new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Box, size = new Vector3(20, 1, 20),
            transform = Matrix4x4.Translate(start.Object.transform.position - Vector3.up * .5f)
        };
        var settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = .19f;
        settings.agentHeight = 1.14f;
        settings.agentClimb = .266f;
        settings.overrideVoxelSize = true;
        settings.voxelSize = .076f;
        var data = NavMeshBuilder.BuildNavMeshData(settings,
            new System.Collections.Generic.List<NavMeshBuildSource> { surface },
            new Bounds(new Vector3(15, 0, 15), Vector3.one * 22f),
            start.Object.transform.position - new Vector3(15, 0, 15), Quaternion.identity);
        Require(data, "no synthetic patrol surface");
        var instance = NavMesh.AddNavMeshData(data);
        NavMeshAgent agent = null;
        try
        {
            await Awaitable.NextFrameAsync();
            Require(instance.valid, "no patrol mesh instance");
            Require(NavMesh.SamplePosition(start.Object.transform.position, out var from, .5f, NavMesh.AllAreas),
                "patrol start has no baked surface");
            Require(NavMesh.SamplePosition(end.Object.transform.position, out var to, .5f, NavMesh.AllAreas),
                "patrol end has no baked surface");
            var probeRoute = new NavMeshPath();
            Require(NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, probeRoute) &&
                probeRoute.status == NavMeshPathStatus.PathComplete, $"disconnected patrol surface {from.position} to {to.position}");
            var ground = Add("npc_combine_s", "ground_probe", "0 0 12000");
            ground.Npc.transform.position = from.position;
            ground.Npc.gameObject.SetActive(false);
            agent = ground.Npc.gameObject.AddComponent<NavMeshAgent>();
            agent.agentTypeID = settings.agentTypeID;
            agent.radius = settings.agentRadius;
            agent.height = settings.agentHeight;
            agent.speed = 5;
            ground.Npc.gameObject.SetActive(true);
            await Awaitable.NextFrameAsync();
            Require(agent.isOnNavMesh, $"probe at {agent.transform.position} missed the patrol surface");
            float initial = count.Value;
            Send(ground, "GotoPathCorner", "walk_b");
            Require(ground.Path?.Node == end.Object.transform, "GotoPathCorner did not bind walk_b");
            Require(ground.Path.Mode == GPhys.Types.Objects.NpcPath.Movement.Ground && agent.isActiveAndEnabled,
                $"invalid mover {ground.Path.Mode}, enabled {agent.isActiveAndEnabled}");
            Require(agent.CalculatePath(to.position, probeRoute) && probeRoute.status == NavMeshPathStatus.PathComplete,
                $"no route across patrol surface ({probeRoute.status}, mask {agent.areaMask}, next {agent.nextPosition}, from {from.position}, to {to.position}, type {agent.agentTypeID}, radius {agent.radius}, height {agent.height})");
            Require(ground.Npc.PathMotor.Step() && agent.isOnNavMesh,
                $"ground agent rejected its route (active {ground.Path.Active}, suspended {ground.Path.Suspended}, on mesh {agent.isOnNavMesh}, at {agent.transform.position}, target {end.Object.transform.position}, mask {agent.areaMask}, type {ground.Npc.GetType()})");
            for (int i = 0; i < 60 && ground.Path.Active; i++)
            {
                await Awaitable.WaitForSecondsAsync(.05f);
                ground.Npc.PathMotor.Step();
            }
            Require(!ground.Path.Active && count.Value == initial + 10 &&
                Vector3.Distance(agent.transform.position, end.Object.transform.position) < .5f, "agent did not reach its corner");
        }
        finally
        {
            if (agent) agent.enabled = false;
            instance.Remove();
            UnityEngine.Object.Destroy(data);
        }
        Debug.Log("Source paths verified: ground movement, waits, combat, retargeting, strider entry, air corners, tracks, speed, outputs and leading.");
    }

    private static async Awaitable VerifyStationEscort(SourceEntityIO io, GameObject player)
    {
        var trigger = io.Actors.Single(a => a.Entity.Kind == "trigger_once" &&
            a.Outputs.Any(c => c.Target == "strider_walk"));
        io.Fire(trigger, "OnTrigger", player);
        await Awaitable.WaitForSecondsAsync(.25f);
        var actor = io.Find("strider_1");
        var escort = io.Find("strider_escort_scanner")?.Npc as GPhys.Types.Objects.FlyingNPCs.CityScanner;
        Require(actor?.Npc is GPhys.Types.Objects.Strider && actor.Path is { Active: true } &&
            actor.PathSchedule == io.Find("strider_walk"), "station strider missed its authored walk schedule");
        var strider = (GPhys.Types.Objects.Strider)actor.Npc;
        Require(escort && escort.Focus == strider.transform && !escort.m_bShouldInspect,
            "station scanner did not pick up the template strider as its escort target");
        io.Input(actor, "ScaleGroundSpeed", ".7", player);
        Require(Mathf.Approximately(strider.SpeedScale, .7f), "strider speed scale did not reach the npc");
        strider.SourceMapCanTarget = _ => true;
        strider.enemy = player.transform;
        var visited = new System.Collections.Generic.List<string>();
        for (int i = 0; i < 300 && !actor.Removed && actor.Path.Active; i++)
        {
            var node = actor.Path.Node;
            var name = io.Actors.First(a => a.Object && a.Object.transform == node).Entity.Keys.Get("targetname");
            if (visited.Count == 0 || visited[visited.Count - 1] != name) visited.Add(name);
            strider.PathMotor.Step();
            if (!actor.Path.Active || actor.Removed) break;
            var rotation = strider.transform.rotation;
            var velocity = actor.Path.StepStrider(500f * SourceBsp.Units, strider.transform.position.y, .1f);
            Require(velocity.magnitude <= 500f * SourceBsp.Units + .001f &&
                Quaternion.Angle(rotation, strider.transform.rotation) <= 1.01f, "strider exceeded its speed or turn rate");
        }
        Require(actor.Removed && visited.SequenceEqual(new[] { 1, 2, 3, 4, 5, 7, 6 }.Select(i => "strider_1_path_" + i)),
            "strider missed its route or terminal Kill output: " + string.Join(", ", visited));
        Debug.Log("Source station escort verified: stock trigger, template, scanner follow, seven strider corners under enemy pressure and terminal Kill.");
    }

    private static void VerifyHelicopterZones(GameObject player)
    {
        var root = new GameObject("helicopter zone fixture");
        try
        {
            var io = root.AddComponent<SourceEntityIO>();
            SourceEntityIO.Actor Add(string kind, string keys)
            {
                string text = $"{{ 'classname' '{kind}' {keys} }}";
                return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            }
            var sphere = Add("npc_heli_avoidsphere", "'radius' '100'");
            var box = Add("npc_heli_avoidbox", "'origin' '2000 0 0' 'angles' '0 90 0'");
            var suppressor = Add("npc_heli_nobomb", "'origin' '4000 0 0' 'angles' '0 90 0'");
            var model = new SourceBsp.Model(new Vector3(-100, -30, -30), new Vector3(100, 30, 30),
                Vector3.zero, 0, 0, 0);
            io.BindHelicopterZone(box, model);
            io.BindHelicopterZone(suppressor, model);
            io.StartMap();
            float u = SourceBsp.Units;
            Vector3 near = new Vector3(-500, -50, 0) * u;
            Require(SourceEntityIO.HelicopterAvoidance(near, Vector3.right * (300 * u)).y > 0 &&
                SourceEntityIO.HelicopterAvoidance(near, Vector3.left * (300 * u)) == Vector3.zero,
                "Avoidance sphere ignored approach or pulled a helicopter downward.");
            io.Input(sphere, "Kill", "", player);
            Require(SourceEntityIO.HelicopterAvoidance(near, Vector3.right * (300 * u)) == Vector3.zero,
                "Removed avoidance sphere still changed flight.");
            var boxPoint = box.Object.transform.position;
            Require(SourceEntityIO.HelicopterAvoidance(boxPoint, Vector3.zero).y > 0 &&
                SourceEntityIO.HelicopterAvoidance(boxPoint + Vector3.up * (900 * u), Vector3.zero) == Vector3.zero,
                "Avoidance box did not distinguish inside and outside flight.");
            var suppressorCenter = suppressor.Object.transform.position;
            Require(!SourceEntityIO.HelicopterCanBomb(suppressorCenter + Vector3.forward * (80 * u)) &&
                SourceEntityIO.HelicopterCanBomb(suppressorCenter + Vector3.right * (80 * u)),
                "Bomb suppression did not respect the rotated brush bounds.");
            io.Input(suppressor, "Kill", "", player);
            Require(SourceEntityIO.HelicopterCanBomb(suppressorCenter), "Removed brush still suppressed bombing.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        Debug.Log("Source helicopter zones verified: predictive sphere avoidance, rotated boxes, bomb suppression and removal.");
    }

    private static void VerifyDarknessLights(GameObject player)
    {
        var root = new GameObject("darkness light fixture");
        try
        {
            var io = root.AddComponent<SourceEntityIO>();
            var source = io.Add(SourceBsp.ReadEntities(
                "{ \"classname\" \"info_darknessmode_lightsource\" \"origin\" \"40000 40000 50000\" \"LightRadius\" \"50\" \"StartDisabled\" \"1\" }")[0]);
            var center = source.Object.transform.position;
            Vector3 eye = center + Vector3.back * 5f;
            Vector3 target = center + Vector3.left * .5f;
            io.StartMap();
            Require(!io.DarknessLightVisible(eye, target), "Disabled darkness light illuminated the target.");
            io.Input(source, "Enable", "", player);
            Require(io.DarknessLightVisible(eye, target) && io.DarknessLightVisible(eye, center + Vector3.back * 2f),
                "An enabled darkness light missed a lit target or silhouette.");
            Require(!io.DarknessLightVisible(eye, target + Vector3.left * 4), "Darkness light affected a target outside the radius and sight line.");
            var wall = new GameObject("light occluder").AddComponent<BoxCollider>();
            wall.transform.SetParent(root.transform);
            wall.transform.position = center + Vector3.left * .25f;
            wall.size = new Vector3(.1f, 3, 3);
            Physics.SyncTransforms();
            Require(!io.DarknessLightVisible(eye, target), "A wall did not occlude the light-to-target trace.");
            io.Input(source, "Kill", "", player);
            Require(!io.DarknessLightVisible(eye, center + Vector3.back * 2f), "Removed light still provided a silhouette.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        Debug.Log("Source darkness lights verified: start state, enable, radius, silhouettes, occlusion and removal.");
    }

    private static void VerifyAntlionPoints(GameObject player)
    {
        var root = new GameObject("antlion point fixture");
        try
        {
            var io = root.AddComponent<SourceEntityIO>();
            var entities = SourceBsp.ReadEntities(
                "{ \"classname\" \"math_counter\" \"targetname\" \"bait_count\" }" +
                "{ \"classname\" \"point_bugbait\" \"origin\" \"40000 40000 50000\" \"Enabled\" \"0\" \"radius\" \"64\" \"spawnflags\" \"5\" \"OnBaited\" \"bait_count,Add,1,0,-1\" }" +
                "{ \"classname\" \"point_antlion_repellant\" \"origin\" \"40000 40000 50000\" \"repelradius\" \"80\" }" +
                "{ \"classname\" \"math_counter\" \"targetname\" \"default_bait_count\" }" +
                "{ \"classname\" \"point_bugbait\" \"origin\" \"100000 40000 50000\" \"OnBaited\" \"default_bait_count,Add,1,0,-1\" }");
            var count = io.Add(entities[0]);
            var bait = io.Add(entities[1]);
            var repellent = io.Add(entities[2]);
            var defaultCount = io.Add(entities[3]);
            var plainBait = io.Add(entities[4]);
            io.StartMap();
            var position = bait.Object.transform.position;
            Require(!SourceEntityIO.NotifyBugbait(position, player, false) && count.Value == 0 && defaultCount.Value == 0,
                "Disabled bait sensor fired.");
            io.Input(bait, "Toggle", "", player);
            Require(!SourceEntityIO.NotifyBugbait(position, player, true) && count.Value == 0, "No-squeeze flag was ignored.");
            Require(!SourceEntityIO.NotifyBugbait(position + Vector3.right * (65 * SourceBsp.Units), player, false),
                "Bait sensor was triggered outside its radius.");
            Require(SourceEntityIO.NotifyBugbait(position, player, false) && count.Value == 1 && defaultCount.Value == 0,
                "Thrown bait did not fire OnBaited or suppress the antlion call.");
            var plainPosition = plainBait.Object.transform.position;
            SourceEntityIO.NotifyBugbait(plainPosition, player, false);
            Require(defaultCount.Value == 0, "Bait sensor without Enabled started enabled.");
            io.Input(plainBait, "Enable", "", player);
            SourceEntityIO.NotifyBugbait(plainPosition, player, false);
            Require(defaultCount.Value == 1, "Enabled bait sensor did not fire.");
            SourceEntityIO.NotifyBugbait(plainPosition + Vector3.right * (511 * SourceBsp.Units), player, false);
            Require(defaultCount.Value == 2, "Bait sensor with radius 0 did not use the 512 default radius.");
            SourceEntityIO.NotifyBugbait(plainPosition + Vector3.right * (513 * SourceBsp.Units), player, false);
            Require(defaultCount.Value == 2, "Default bait radius fired outside 512.");
            Require(!SourceEntityIO.AntlionGoalAllowed(position) &&
                SourceEntityIO.AntlionGoalAllowed(position + Vector3.right * (81 * SourceBsp.Units)), "Repellent radius was ignored.");
            io.Input(repellent, "Disable", "", player);
            Require(SourceEntityIO.AntlionGoalAllowed(position), "Disabled repellent still blocked goals.");
            io.Input(repellent, "Enable", "", player);
            Require(!SourceEntityIO.AntlionGoalAllowed(position), "Enabled repellent did not block goals.");
            io.Input(repellent, "Kill", "", player);
            Require(SourceEntityIO.AntlionGoalAllowed(position), "Removed repellent still blocked goals.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        Debug.Log("Source antlion points verified: bait inputs, flags, radius, suppression, repellent movement and removal.");
    }

    private static void VerifyCombineBallFilters()
    {
        var root = new GameObject("combine ball filter fixture");
        try
        {
            var io = root.AddComponent<SourceEntityIO>();
            var entities = SourceBsp.ReadEntities(
                "{ \"classname\" \"math_counter\" \"targetname\" \"ball_count\" }" +
                "{ \"classname\" \"filter_combineball_type\" \"balltype\" \"2\" \"OnPass\" \"ball_count,Add,1,0,-1\" \"OnFail\" \"ball_count,Add,10,0,-1\" }");
            var count = io.Add(entities[0]);
            var filter = io.Add(entities[1]);
            var ball = new GameObject("test combine ball").AddComponent<FixtureCombineBall>();
            ball.transform.SetParent(root.transform);
            ball.State = 2;
            io.Input(filter, "TestActivator", "", ball.gameObject);
            ball.State = 3;
            io.Input(filter, "TestActivator", "", ball.gameObject);
            ball.State = 2;
            ball.NpcOwner = true;
            io.Input(filter, "TestActivator", "", ball.gameObject);
            io.Input(filter, "TestActivator", "", root);
            Require(count.Value == 31, "Combine ball filter ignored the state, NPC owner or non-ball rejection.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        Debug.Log("Source combine ball filters verified: thrown and launched states, NPC ownership and non-ball rejection.");
    }

    private static void VerifyEnemyFilters(GameObject player)
    {
        var root = new GameObject("enemy filter fixture");
        try
        {
            var io = root.AddComponent<SourceEntityIO>();
            io.CreateNpc = entity =>
            {
                var obj = new GameObject(entity.Kind);
                obj.transform.SetParent(root.transform);
                return obj.AddComponent<GPhys.Abstracts.GNPC>();
            };
            SourceEntityIO.Actor Add(string kind, string keys)
            {
                var text = $"{{ 'classname' '{kind}' {keys} }}";
                return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            }
            var zombie = Add("npc_zombie", "'targetname' 'filtered_zombie'");
            var antlion = Add("npc_antlion", "'targetname' 'other_enemy'");
            var cop = Add("npc_metropolice", "'enemyfilter' 'near_zombies'");
            var negatedCop = Add("npc_metropolice", "'enemyfilter' 'negated_zombies'");
            Add("filter_enemy", "'targetname' 'near_zombies' 'filtername' 'npc_zombie' 'filter_radius' '50' 'filter_outer_radius' '100'");
            Add("filter_enemy", "'targetname' 'keep_zombies' 'filtername' 'npc_zombie' 'filter_radius' '50' 'spawnflags' '1'");
            Add("filter_enemy", "'targetname' 'negated_zombies' 'filtername' 'npc_zombie' 'filter_radius' '50' 'filter_outer_radius' '100' 'Negated' '1'");
            io.StartMap();
            float u = SourceBsp.Units;
            zombie.Npc.transform.position = Vector3.right * (70 * u);
            Require(cop.Npc.SourceMapCanTarget(zombie.Npc.transform) == false &&
                cop.Npc.SourceMapCanTarget(antlion.Npc.transform) == true, "Enemy filter changed an unrelated relationship or admitted a distant enemy.");
            zombie.Npc.transform.position = Vector3.right * (40 * u);
            Require(cop.Npc.SourceMapCanTarget(zombie.Npc.transform) == true, "Enemy filter rejected an enemy inside its radius.");
            Require(negatedCop.Npc.SourceMapCanTarget(zombie.Npc.transform) == false &&
                negatedCop.Npc.SourceMapCanTarget(antlion.Npc.transform) == true,
                "Negated enemy filter did not keep the SDK outer negation.");
            cop.Npc.enemy = zombie.Npc.transform;
            zombie.Npc.transform.position = Vector3.right * (80 * u);
            Require(cop.Npc.SourceMapCanTarget(zombie.Npc.transform) == true, "Enemy filter dropped the acquired enemy before the outer radius.");
            zombie.Npc.transform.position = Vector3.right * (110 * u);
            Require(cop.Npc.SourceMapCanTarget(zombie.Npc.transform) == false, "Enemy filter held an enemy outside the outer radius.");
            io.Input(cop, "SetEnemyFilter", "keep_zombies", player);
            Require(cop.Npc.SourceMapCanTarget(zombie.Npc.transform) == true, "Keep-acquired flag or live enemy filter input failed.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        Debug.Log("Source enemy filters verified: unrelated targets, acquisition radius, outer radius and keep-acquired input.");
    }

    private static void VerifyLogicNavigation(GameObject player)
    {
        var root = new GameObject("logic navigation fixture");
        try
        {
            var io = root.AddComponent<SourceEntityIO>();
            SourceEntityIO.Actor Prop(string name)
            {
                var obj = new GameObject(name);
                obj.transform.SetParent(root.transform, false);
                obj.AddComponent<BoxCollider>();
                obj.AddComponent<NavMeshObstacle>();
                var text = $"{{ 'classname' 'prop_dynamic' 'targetname' '{name}' }}";
                return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0], obj);
            }
            var prop = Prop("crate_a");
            var control = io.Add(SourceBsp.ReadEntities(
                "{ \"classname\" \"logic_navigation\" \"spawnflags\" \"1\" \"navprop\" \"Ignore\" \"target\" \"crate_*\" }")[0]);
            var collider = prop.Object.GetComponent<Collider>();
            var obstacle = prop.Object.GetComponent<NavMeshObstacle>();
            io.StartMap();
            Require(!obstacle.enabled && collider.enabled && !SourceCollision.Navigation(collider),
                "StartOn did not exclude the prop from navigation while preserving its collision.");
            var late = Prop("crate_b");
            var unrelated = Prop("barrel");
            Require(!late.Object.GetComponent<NavMeshObstacle>().enabled && unrelated.Object.GetComponent<NavMeshObstacle>().enabled,
                "Nav Ignore did not match late arrivals by target name.");
            io.Input(control, "TurnOff", "", player);
            Require(obstacle.enabled && SourceCollision.Navigation(collider), "TurnOff did not restore nav participation.");
            io.Input(control, "Toggle", "", player);
            Require(!obstacle.enabled, "Toggle did not reapply nav ignore.");
            io.Input(control, "Kill", "", player);
            Require(!obstacle.enabled && Prop("crate_c").Object.GetComponent<NavMeshObstacle>().enabled,
                "Removing the controller did not preserve existing state and stop applying it to later props.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        Debug.Log("Source logic navigation verified: start state, wildcard and late targets, obstacle restoration, preserved collision and removal.");
    }

    private static void VerifyAiSounds(GameObject player)
    {
        var root = new GameObject("ai sound fixture");
        try
        {
            var io = root.AddComponent<SourceEntityIO>();
            io.CreateNpc = entity =>
            {
                var obj = new GameObject("fixture listener");
                obj.transform.SetParent(root.transform);
                obj.transform.position = entity.Position;
                return obj.AddComponent<GPhys.Abstracts.GNPC>();
            };
            SourceEntityIO.Actor Add(string kind, string origin, string keys)
            {
                var text = $"{{ 'classname' '{kind}' 'origin' '{origin}' {keys} }}";
                return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            }
            var civilianCount = Add("math_counter", "0 0 0", "'targetname' 'civilian_count'");
            var combineCount = Add("math_counter", "0 0 0", "'targetname' 'combine_count'");
            var proxy = Add("info_target", "1000 1000 9000", "'targetname' 'noise_origin'");
            var civilian = Add("npc_citizen", "1020 1000 9000", "'OnHearCombat' 'civilian_count,Add,1,0,-1'");
            var combine = Add("npc_combine_s", "1030 1000 9000", "'OnHearCombat' 'combine_count,Add,1,0,-1'");
            var noise = Add("ai_sound", "3000 3000 9000",
                "'soundtype' '8' 'soundcontext' '67108864' 'volume' '64' 'duration' '0.3' 'locationproxy' 'noise_origin'");
            io.StartMap();
            io.Input(noise, "EmitAISound", "", player);
            io.UpdateAiSounds(Time.time);
            Require(civilianCount.Value == 1 && combineCount.Value == 0 && SourceGameHooks.LastAiSoundDanger &&
                SourceGameHooks.LastAiSoundOrigin == proxy.Object.transform.position,
                "AI sound ignored the proxy, danger type or exclude-Combine context.");
            io.UpdateAiSounds(Time.time + .1f);
            Require(civilianCount.Value == 1, "A single AI pulse fired twice for the same listener.");
            io.Input(noise, "InsertSound", "10", player);
            io.UpdateAiSounds(Time.time);
            Require(civilianCount.Value == 1 && combineCount.Value == 0, "InsertSound ignored its volume override.");
            io.Input(noise, "InsertSound", "64", player);
            io.UpdateAiSounds(Time.time);
            Require(civilianCount.Value == 2 && combineCount.Value == 1, "InsertSound incorrectly used soundcontext.");
            combine.Npc.transform.position = proxy.Object.transform.position + Vector3.right * 20;
            io.Input(noise, "InsertSound", "64", player);
            io.UpdateAiSounds(Time.time);
            combine.Npc.transform.position = civilian.Npc.transform.position;
            io.UpdateAiSounds(Time.time + .5f);
            Require(combineCount.Value == 1, "An expired AI sound reached a late listener.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        Debug.Log("Source AI sounds verified: proxy, radius, input volume, context, danger dispatch and expiration.");
    }

    private static void VerifyEnemyFinders(GameObject player)
    {
        var root = new GameObject("enemy finder fixture");
        try
        {
            var io = root.AddComponent<SourceEntityIO>();
            io.CreateNpc = entity =>
            {
                var obj = new GameObject("fixture enemy");
                obj.transform.SetParent(root.transform);
                obj.transform.position = entity.Position;
                return obj.AddComponent<GPhys.Abstracts.GNPC>();
            };
            SourceEntityIO.Actor Add(string kind, string keys)
            {
                var text = $"{{ 'classname' '{kind}' 'origin' '40000 40000 50000' {keys} }}";
                return io.Add(SourceBsp.ReadEntities(text.Replace('\'', '"'))[0]);
            }
            var counter = Add("math_counter", "'targetname' 'finder_counter'");
            var target = Add("npc_zombie", "'targetname' 'fixture_zombie'");
            var finder = Add("npc_enemyfinder", "'StartOn' '0' 'FieldOfView' '0.5' 'MaxSearchDist' '100' 'spawnflags' '65536' " +
                "'Relationship' 'npc_zombie D_HT 99' 'OnAcquireEnemies' 'finder_counter,Add,1,0,-1' " +
                "'OnFoundEnemy' 'finder_counter,Add,10,0,-1' 'OnLostEnemyLOS' 'finder_counter,Add,100,0,-1' " +
                "'OnLostEnemies' 'finder_counter,Add,1000,0,-1'");
            io.StartMap();
            float u = SourceBsp.Units;
            var pose = finder.Object.transform;
            var near = pose.position + pose.forward * (50 * u);
            target.Npc.transform.position = near;
            float t = Time.time + 1;
            io.UpdateEnemyFinders(t);
            Require(counter.Value == 0 && !finder.Npc, "Disabled finder acquired a target or created a physical NPC.");
            io.Input(finder, "TurnOn", "", player);
            io.UpdateEnemyFinders(t + 1);
            Require(counter.Value == 11, "Enemy finder did not emit its acquisition outputs.");
            var wall = new GameObject("fixture finder occluder").AddComponent<BoxCollider>();
            wall.transform.SetParent(root.transform);
            wall.transform.position = pose.position + pose.forward * (25 * u);
            wall.size = new Vector3(.4f, 3f, .4f);
            Physics.SyncTransforms();
            io.UpdateEnemyFinders(t + 1.2f);
            Require(counter.Value == 111, "Enemy finder did not report lost line of sight.");
            io.UpdateEnemyFinders(t + 1.6f);
            Require(counter.Value == 1111, "Enemy finder lost its target too early or retained stale memory.");
            wall.enabled = false;
            io.Input(finder, "MinSearchDist", "60", player);
            io.UpdateEnemyFinders(t + 2);
            Require(counter.Value == 1111, "Enemy finder ignored the minimum range.");
            target.Npc.transform.position = pose.position - pose.forward * (70 * u);
            io.UpdateEnemyFinders(t + 3);
            Require(counter.Value == 1111, "Enemy finder ignored its field of view.");
            io.Input(finder, "FieldOfView", "-1", player);
            io.Input(finder, "SetRelationship", "npc_zombie D_LI 99", player);
            io.UpdateEnemyFinders(t + 4);
            Require(counter.Value == 1111, "Enemy finder ignored an updated friendly relationship.");
            io.Input(finder, "SetRelationship", "npc_zombie D_HT 99", player);
            io.UpdateEnemyFinders(t + 5);
            Require(counter.Value == 1122, $"Enemy finder did not reacquire after relationship and FOV updates ({counter.Value}).");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        Debug.Log("Source enemy finders verified: start state, acquisition, line of sight, memory, minimum range, field of view and relationships.");
    }

    private static void VerifyNodeLinks(GameObject player)
    {
        var root = new GameObject("dynamic node link fixture");
        try
        {
            var io = root.AddComponent<SourceEntityIO>();
            io.CreateNpc = entity =>
            {
                var obj = new GameObject("fixture map npc");
                obj.transform.SetParent(root.transform);
                return obj.AddComponent<GPhys.Abstracts.GNPC>();
            };
            SourceEntityIO.Actor Add(string kind, string properties)
            {
                var entity = SourceBsp.ReadEntities($"{{ 'classname' '{kind}' {properties} }}".Replace('\'', '"'))[0];
                return io.Add(entity);
            }
            Add("info_node", "'nodeid' '100' 'origin' '-100 0 0'");
            Add("info_node", "'nodeid' '200' 'origin' '100 0 0'");
            Add("info_node_air", "'nodeid' '300' 'origin' '-100 0 200'");
            Add("info_node_air", "'nodeid' '400' 'origin' '100 0 200'");
            var ground = Add("info_node_link", "'startnode' '100' 'endnode' '200' 'initialstate' '0' 'AllowUse' 'runner'");
            var air = Add("info_node_link", "'startnode' '300' 'endnode' '400' 'initialstate' '1'");
            var volume = Add("info_node_link_controller",
                "'origin' '0 200 0' 'mins' '-8 -32 -32' 'maxs' '8 32 32' 'initialstate' '0'");
            var template = Add("point_template", "'targetname' 'fixture_template' 'Template01' 'fixture_link'");
            Add("info_node_link_controller",
                "'targetname' 'fixture_link' 'origin' '0 400 0' 'mins' '-8 -32 -32' 'maxs' '8 32 32' 'initialstate' '0'");
            var parent = Add("info_target", "'targetname' 'radial_parent' 'origin' '0 600 0'");
            var body = parent.Object.AddComponent<Rigidbody>();
            body.useGravity = false;
            var radial = Add("info_radial_link_controller", "'parentname' 'radial_parent' 'origin' '0 600 0' 'radius' '30'");
            radial.Object.transform.SetParent(parent.Object.transform, true);
            var runner = Add("npc_citizen", "'targetname' 'runner'");
            var guard = Add("npc_metropolice", "'targetname' 'guard'");
            io.BindTemplates();
            io.StartMap();
            float u = SourceBsp.Units;
            Vector3 a = Vector3.left * (100 * u), b = -a, up = Vector3.up * (200 * u), offset = Vector3.forward * (200 * u);
            Require(SourceGroundRoute.Allows(runner.Npc, a, b) && !SourceGroundRoute.Allows(guard.Npc, b, a),
                "The closed ground link lost its targetname exception or reverse restriction.");
            Require(SourceEntityIO.NodeLinkAllows(guard.Npc, a + up, b + up, true), "Open air link was blocked.");
            io.Input(air, "TurnOff", "", player);
            Require(!SourceEntityIO.NodeLinkAllows(guard.Npc, a + up, b + up, true) &&
                SourceEntityIO.NodeLinkAllows(guard.Npc, a, b, true), "Closing the air link affected the wrong height.");
            io.Input(ground, "TurnOn", "", player);
            Require(SourceGroundRoute.Allows(guard.Npc, a, b), "TurnOn did not reopen the ground route.");
            Require(!SourceEntityIO.NodeLinkAllows(guard.Npc, a + offset, b + offset, true),
                "Closed volume allowed a flight shortcut.");
            io.Input(volume, "SetAllowed", "npc_citizen", player);
            Require(SourceGroundRoute.Allows(runner.Npc, a + offset, b + offset), "Class exception was ignored.");
            io.Input(volume, "SetInvert", "1", player);
            Require(!SourceGroundRoute.Allows(runner.Npc, a + offset, b + offset) &&
                SourceGroundRoute.Allows(guard.Npc, a + offset, b + offset), "SetInvert did not reverse the filter.");
            Require(SourceGroundRoute.Allows(guard.Npc, a + offset * 2, b + offset * 2), "Template link activated early.");
            io.Input(template, "ForceSpawn", "", player);
            Require(!SourceGroundRoute.Allows(guard.Npc, a + offset * 2, b + offset * 2), "Spawned link controller was inactive.");
            io.Input(volume, "Kill", "", player);
            Require(SourceGroundRoute.Allows(runner.Npc, a + offset, b + offset), "Removed controller blocked navigation.");
            float poll = Time.time + 2;
            body.Sleep();
            io.UpdateNodeLinks(poll);
            Require(!SourceGroundRoute.Allows(guard.Npc, a + offset * 3, b + offset * 3) &&
                SourceEntityIO.NodeLinkAllows(guard.Npc, a + offset * 3, b + offset * 3, true),
                "A sleeping radial controller should affect only the ground route.");
            body.WakeUp();
            parent.Object.transform.position += Vector3.forward * (10 * u);
            io.UpdateNodeLinks(poll + 1);
            Require(!SourceGroundRoute.Allows(guard.Npc, a + offset * 3, b + offset * 3), "Small movement released the radial restriction.");
            parent.Object.transform.position += Vector3.forward * (20 * u);
            io.UpdateNodeLinks(poll + 2);
            Require(SourceGroundRoute.Allows(guard.Npc, a + offset * 3, b + offset * 3), "Moved parent left a stale restriction.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
        Debug.Log("Source dynamic node links verified: ground and air restrictions, bidirectional travel, live I/O, access filters, templates, removal and radial sleep/movement.");
    }

    private static async Awaitable VerifyNpcMapAi(SourceEntityIO io, SourceGeometry geometry, GameObject player, CapsuleCollider playerCollider)
    {
        var rig = GorillaLocomotion.GTPlayer.Instance;
        var oldHead = rig.headCollider;
        rig.headCollider = playerCollider;
        io.CreateNpc = entity =>
        {
            var obj = new GameObject("Fixture " + entity.Kind);
            obj.transform.SetParent(geometry.Root.transform);
            obj.transform.position = entity.Position;
            obj.AddComponent<BoxCollider>();
            if (entity.Kind == "npc_strider") return obj.AddComponent<GPhys.Types.Objects.Strider>();
            if (entity.Kind == "npc_cscanner") return obj.AddComponent<GPhys.Types.Objects.FlyingNPCs.CityScanner>();
            if (entity.Kind == "npc_monk") return obj.AddComponent<GPhys.Types.Objects.FixtureCompanion>();
            return obj.AddComponent<GPhys.Abstracts.GNPC>();
        };
        try
        {
            var entities = SourceBsp.ReadEntities(
                "{ \"classname\" \"math_counter\" \"targetname\" \"ai_counter\" }" +
                "{ \"classname\" \"npc_combine_s\" \"targetname\" \"tmpl_soldier\" \"spawnflags\" \"2048\" \"squadname\" \"fixture_squad\" \"origin\" \"0 0 9000\" }" +
                "{ \"classname\" \"npc_template_maker\" \"targetname\" \"tmpl_maker\" \"TemplateName\" \"tmpl_soldier\" \"MaxNPCCount\" \"2\" " +
                "\"MaxLiveChildren\" \"5\" \"SpawnFrequency\" \"-1\" \"origin\" \"0 0 9000\" \"OnSpawnNPC\" \"ai_counter,Add,1,0,-1\" " +
                "\"OnAllSpawned\" \"ai_counter,Add,10,0,-1\" \"OnAllLiveChildrenDead\" \"ai_counter,Add,100,0,-1\" \"OnAllSpawnedDead\" \"ai_counter,Add,1000,0,-1\" }" +
                "{ \"classname\" \"npc_maker\" \"targetname\" \"plain_maker\" \"NPCType\" \"npc_zombie\" \"NPCTargetname\" \"made_zombie\" " +
                "\"MaxNPCCount\" \"1\" \"SpawnFrequency\" \"-1\" \"origin\" \"256 0 9000\" }" +
                "{ \"classname\" \"path_corner\" \"targetname\" \"pc_a\" \"target\" \"pc_b\" \"origin\" \"0 64 9000\" \"OnPass\" \"ai_counter,Add,1,0,-1\" }" +
                "{ \"classname\" \"path_corner\" \"targetname\" \"pc_b\" \"origin\" \"0 128 9000\" \"OnPass\" \"ai_counter,Add,2,0,-1\" }" +
                "{ \"classname\" \"ai_relationship\" \"targetname\" \"like_rule\" \"subject\" \"made_zombie\" \"target\" \"tmpl_soldier\" \"disposition\" \"3\" \"origin\" \"0 0 9000\" }" +
                "{ \"classname\" \"ai_script_conditions\" \"targetname\" \"conds\" \"StartDisabled\" \"1\" \"Actor\" \"made_zombie\" " +
                "\"OnConditionsSatisfied\" \"ai_counter,Add,5,0,-1\" }" +
                "{ \"classname\" \"npc_zombie\" \"targetname\" \"sleeper\" \"sleepstate\" \"3\" \"origin\" \"512 0 9000\" \"OnWake\" \"ai_counter,Add,7,0,-1\" " +
                "\"OnPlayerUse\" \"ai_counter,Add,3,0,-1\" }" +
                "{ \"classname\" \"aiscripted_schedule\" \"targetname\" \"sched\" \"m_iszEntity\" \"sleeper\" \"goalent\" \"pc_b\" \"schedule\" \"1\" \"interruptability\" \"2\" }" +
                "{ \"classname\" \"point_viewcontrol\" \"targetname\" \"cam\" \"wait\" \"0.15\" \"origin\" \"0 0 9100\" \"OnEndFollow\" \"ai_counter,Add,9,0,-1\" }");
            var aiCounter = io.Add(entities[0]);
            var template = io.Add(entities[1]);
            Require(template.TemplateOnly && io.Find("tmpl_soldier") == null, "A SF_NPC_TEMPLATE npc was treated as a live entity.");
            var maker = io.Add(entities[2]);
            var plainMaker = io.Add(entities[3]);
            var cornerA = io.Add(entities[4]);
            io.Add(entities[5]);
            io.BindPathCorners();
            var relationship = io.Add(entities[6]);
            var conditions = io.Add(entities[7]);
            var sleeper = io.Add(entities[8]);
            var schedule = io.Add(entities[9]);
            var camera = io.Add(entities[10]);

            io.Input(maker, "Spawn", "", player);
            var first = io.Find("tmpl_soldier");
            Require(first != null && first != template && first.Npc && aiCounter.Value == 1f,
                "npc_template_maker did not copy its TemplateName npc and fire OnSpawnNPC.");
            first.Npc.transform.position += Vector3.right * 3f;
            io.Input(maker, "Spawn", "", player);
            io.Input(maker, "Spawn", "", player);
            var made = io.Actors.Where(actor => actor.Npc && actor.Entity.Keys.Get("targetname") == "tmpl_soldier").ToArray();
            Require(made.Length == 2 && aiCounter.Value == 12f,
                $"npc_template_maker ignored MaxNPCCount or OnAllSpawned ({made.Length} made, counter {aiCounter.Value}).");
            Require(made[0].Npc.currentSquad != null && made[0].Npc.currentSquad == made[1].Npc.currentSquad,
                "squadname did not put the maker's soldiers into one squad.");

            io.Input(plainMaker, "Spawn", "", player);
            var zombie = io.Find("made_zombie");
            Require(zombie?.Npc && zombie.Entity.Kind == "npc_zombie", "npc_maker did not build NPCType with NPCTargetname.");

            Require(zombie.Npc.SourceMapCanTarget(made[0].Npc.transform) == true, "Targeting was blocked before any relationship applied.");
            io.Input(relationship, "ApplyRelationship", "", player);
            Require(zombie.Npc.SourceMapCanTarget(made[0].Npc.transform) == false, "ai_relationship D_LI did not stop npc-vs-npc targeting.");
            io.Input(relationship, "RevertRelationship", "", player);
            Require(zombie.Npc.SourceMapCanTarget(made[0].Npc.transform) == true, "RevertRelationship did not restore targeting.");

            foreach (var soldier in made) soldier.Npc.KillFixture();
            Require(aiCounter.Value == 1112f, $"Maker death notices did not fire OnAllLiveChildrenDead/OnAllSpawnedDead ({aiCounter.Value}).");

            io.Input(cornerA, "InPass", "", player);
            Require(aiCounter.Value == 1113f, "path_corner InPass did not fire OnPass.");
            Require(cornerA.Object.TryGetComponent<GPhys.Types.Objects.PathCorner>(out var linked) && linked.GetNextPathCorner() &&
                linked.GetNextPathCorner() ==
                io.Find("pc_b").Object.GetComponent<GPhys.Types.Objects.PathCorner>(), "path_corner chain was not linked.");

            io.Input(conditions, "Enable", "", player);
            for (int i = 0; i < 20 && conditions.Enabled; i++) await Awaitable.WaitForSecondsAsync(.1f);
            Require(aiCounter.Value == 1118f && !conditions.Enabled, $"ai_script_conditions never satisfied ({aiCounter.Value}).");

            io.Input(sleeper, "Spawn", "", player);
            Require(sleeper.Npc && sleeper.Npc.SourceMapBlocksThinking, "sleepstate 3 did not park the npc.");
            io.Input(sleeper, "Wake", "", player);
            Require(!sleeper.Npc.SourceMapBlocksThinking && aiCounter.Value == 1125f, "Wake did not release the npc or fire OnWake.");
            io.TryUse(sleeper.Npc.GetComponent<Collider>(), player);
            Require(aiCounter.Value == 1128f, "Using an npc did not fire OnPlayerUse.");

            io.Input(schedule, "StartSchedule", "", player);
            Require(schedule.Value == 1f, "aiscripted_schedule did not find its m_iszEntity npc.");
            io.Input(schedule, "StopSchedule", "", player);
            Require(!sleeper.Npc.SourceMapBlocksThinking, "StopSchedule did not hand the npc back.");

            io.Input(camera, "Enable", "", player);
            Require(io.ViewControlActive && SourceCameraRig.Mounts == 1, "point_viewcontrol did not seat the player.");
            for (int i = 0; i < 20 && io.ViewControlActive; i++) await Awaitable.WaitForSecondsAsync(.05f);
            Require(!io.ViewControlActive && SourceCameraRig.Dismounts == 1 && aiCounter.Value == 1137f,
                $"point_viewcontrol did not time out, return the player and fire OnEndFollow ({aiCounter.Value}).");

            VerifyRelationships(io, player);
            await VerifyPaths(io, player);
            await VerifyStationEscort(io, player);
            await VerifyFollowGoals(io, player);
            await VerifyBullseye(io, player);
            await VerifyAssaultPoints(io, player);
            await VerifyExplosions(io, geometry, player, playerCollider);
            await VerifyPhysExplosions(io, geometry, player, playerCollider);
            await VerifySparks(io);
            await VerifyBeams(io, player);
            VerifyVisualFx(io, player);
            await VerifySteam(io);
            VerifyAutoSave(io, player);
            await VerifyMapExtras(io, player);
            VerifyPhysicsExtras(io, player);
            await VerifyFires(io, player);
            await VerifySoundscapes(geometry, player);
            VerifyMicrophones(geometry, player);
            VerifyShadowControl(geometry, player);
            var hulls = geometry.Root.GetComponentsInChildren<MeshCollider>().Count(collider => collider.convex && collider.sharedMesh &&
                collider.sharedMesh.name.EndsWith(" hull", StringComparison.Ordinal));
            Require(hulls > 0, "No static prop used its .phy collision hulls.");
            Debug.Log($"Source npc map ai verified: makers, squads, relationships, path corners, conditions, sleep/wake, use, schedules, follow goals, bullseyes, assault points, explosions, physical explosions, sparks, beams, light glows, func_lod, steam, ar2 explosions, achievements, autosaves, smoke, dust, gunfire, map controls, speakers, collision pairs, physics constraints, sun, portals, tesla, fires, soundscapes, microphones, shadows, view control, {hulls} prop hulls.");
        }
        finally
        {
            rig.headCollider = oldHead;
        }
    }

    private static void VerifySkyDepth(SourceGeometry geometry, Vector3 viewpoint, string output)
    {
        var directory = Path.Combine(output, "sky-depth");
        using var frames = new GoldSrcCampaignVideo.Frames(directory,
            Mathf.Max(420f, geometry.SkyDistance + viewpoint.magnitude + 50f), skybox: true);
        var angle = Quaternion.Euler(0f, 240f, 0f);
        frames.Capture(viewpoint, angle);
        var withSky = frames.Pixels;
        try
        {
            geometry.SkyRoot.SetActive(false);
            frames.Capture(viewpoint, angle);
            foreach (var (x, y) in new[] { (480, 151), (520, 157), (555, 160), (590, 164), (630, 168) })
            {
                int index = ((359 - y) * 640 + x) * 3;
                for (int channel = 0; channel < 3; channel++)
                    Require(Math.Abs(withSky[index + channel] - frames.Pixels[index + channel]) < 6,
                        $"3D sky concrete is competing with the playable retaining wall at {x}, {y}.");
            }
        }
        finally { geometry.SkyRoot.SetActive(true); }
        File.Copy(Path.Combine(directory, "0000.jpg"), Path.Combine(output, "gm-construct-sky-seam.jpg"), true);
        var materials = geometry.SkyRoot.GetComponentsInChildren<MeshRenderer>().SelectMany(renderer => renderer.sharedMaterials)
            .Distinct().Where(material => material.HasProperty("_SourceFog")).ToArray();
        var fogParameters = materials.Select(material => material.GetVector("_SourceFog")).ToArray();
        var fogColors = materials.Select(material => material.GetVector("_FogPrimary")).ToArray();
        Require(materials.Length > 0, "The 3D sky had no imported fog-capable materials to test.");
        try
        {
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i].SetVector("_SourceFog", new Vector4(0, 1, 1, 0));
                materials[i].SetVector("_FogPrimary", new Vector4(1, 0, 1, 1));
            }
            frames.Capture(viewpoint, angle);
            Require(withSky.Zip(frames.Pixels, (before, after) => Math.Abs(before - after) > 10).Count(changed => changed) < 500,
                "World fog changed the 3D sky render.");
        }
        finally
        {
            for (int i = 0; i < materials.Length; i++)
            {
                materials[i].SetVector("_SourceFog", fogParameters[i]);
                materials[i].SetVector("_FogPrimary", fogColors[i]);
            }
        }
        Debug.Log("gm_construct verified that the playable retaining wall occludes the coincident 3D sky concrete.");
    }

    private static async Awaitable VerifyPortalOpening(SteamSourceMaps.Entry entry, Shader fallback, Shader surface, Shader sky, string output)
    {
        var bsp = entry.Read();
        using var geometry = new SourceGeometry(bsp, entry.Mounts, fallback, surface, sky);
        var io = geometry.Root.AddComponent<SourceEntityIO>();
        io.Bind(bsp, geometry);
        var panel = io.Find("model_door_right_a00");
        var door = io.Find("door_left_a00");
        Require(door != null && panel?.Object.transform.parent == door.Object.transform && door.Open && door.Travel.magnitude > .3f,
            "The authored Portal door did not initialize the parented leaf and start-open travel.");
        var local = panel.Object.GetComponent<MeshFilter>().sharedMesh.bounds.size;
        Require(local.z > local.x * 3f, $"The right Portal door panel still uses the VVD bind pose ({local}).");
        Vector3 start = panel.Object.transform.position;
        io.Input(door, "Close", "", door.Object);
        float deadline = Time.realtimeSinceStartup + 3f;
        while (Time.realtimeSinceStartup < deadline && Vector3.Distance(door.Object.transform.localPosition, door.Home) > .001f)
            await Awaitable.NextFrameAsync();
        Require(Vector3.Distance(panel.Object.transform.position, start - door.Travel) < .02f,
            $"The panel moved from {start} to {panel.Object.transform.position}, expected {start - door.Travel}. " +
            $"Brush at {door.Object.transform.localPosition}, home {door.Home}, open {door.Open}, enabled {door.Enabled}.");
        var clock = geometry.Props.Single(pair => pair.Key.Keys.Get("model") == "models/props/clock.mdl" &&
            pair.Key.Origin.x < -800).Value;
        var clockSize = clock.GetComponent<MeshFilter>().sharedMesh.bounds.size;
        Require(clockSize.z > clockSize.x * 2f, "The Portal clock still uses the VVD bind pose.");
        var generic = io.Find("Aperture_AI");
        Require(generic.Object.GetComponent<MeshRenderer>() && geometry.Props[generic.Entity] == generic.Object,
            "The Portal generic_actor did not bind the imported model to the entity.");

        var seconds = io.Find("brush_clock_seconds");
        var secondsRenderer = seconds.Object.GetComponent<MeshRenderer>();
        int secondsSlot = Array.FindIndex(secondsRenderer.sharedMaterials, material =>
            material.name.EndsWith("/clock_seconds", StringComparison.OrdinalIgnoreCase));
        Require(secondsSlot >= 0, "Portal's seconds face was not imported.");
        var toggle = io.Find("texturetoggle_clock_seconds");
        var initial = secondsRenderer.sharedMaterials[secondsSlot].GetTexture(GoldSrcGeometry.BaseMap);
        io.Input(toggle, "SetTextureIndex", "59", toggle.Object);
        var frame59 = ReadFrame(secondsRenderer, secondsSlot);
        Require(frame59 && frame59 != initial, "Portal's clock ignored SetTextureIndex.");
        io.Input(toggle, "IncrementTextureIndex", "", toggle.Object);
        Require(ReadFrame(secondsRenderer, secondsSlot) == initial, "Portal's clock failed to wrap its seconds frame.");
        io.Input(toggle, "SetTextureIndex", "59", toggle.Object);

        var modifier = io.Find("mmc_clock_centiseconds_wall");
        var digits = modifier.Object.transform.parent.GetComponent<MeshRenderer>();
        int digitSlot = Array.FindIndex(digits.sharedMaterials, material =>
            material.name.EndsWith("/clock_centiseconds", StringComparison.OrdinalIgnoreCase));
        Require(digitSlot >= 0, "Portal's centiseconds face was not imported.");
        io.Input(modifier, "SetMaterialVar", "59", modifier.Object);
        var lastDigitFrame = ReadFrame(digits, digitSlot);
        io.Input(modifier, "SetMaterialVar", "0", modifier.Object);
        var frame0 = ReadFrame(digits, digitSlot);
        Require(frame0 && lastDigitFrame && frame0 != lastDigitFrame,
            "Portal's material_modify_control did not select two distinct centisecond frames.");
        io.Input(modifier, "StartFloatLerp", "0 59 .05 0", modifier.Object);
        deadline = Time.realtimeSinceStartup + 3f;
        while (Time.realtimeSinceStartup < deadline && ReadFrame(digits, digitSlot) != lastDigitFrame)
            await Awaitable.NextFrameAsync();
        Require(ReadFrame(digits, digitSlot) == lastDigitFrame, "Portal's material_modify_control did not animate to frame 59.");

        var starts = bsp.Entities.First(entity => entity.Kind == "info_player_start");
        var spawn = SourcePlayerSpawn.Find(bsp, geometry.Root.transform);
        Require(SourcePlayerSpawn.IsClear(bsp, geometry.Root.transform, spawn.Position) &&
            Vector2.Distance(new Vector2(spawn.Position.x, spawn.Position.z), new Vector2(starts.Position.x, starts.Position.z)) < .1f,
            $"Portal's player start was obstructed or moved to another room ({spawn.Position}).");
        Require(spawn.Position.y > starts.Position.y && spawn.Position.y <= starts.Position.y + SourcePlayerSpawn.Lift,
            "Portal's spawn did not lift the player above the map marker.");

        await VerifyLogicEntities(io);
        RenderSettings.skybox = geometry.Skybox;
        var folder = Path.Combine(output, "portal-opening");
        using var frames = new GoldSrcCampaignVideo.Frames(folder, skybox: true);
        Vector3 doorCenter = SourceBsp.World(new Vector3(-512, -720, 181));
        Vector3 doorView = SourceBsp.World(new Vector3(-505, -643, 185));
        frames.Capture(doorView, Quaternion.LookRotation(doorCenter - doorView));
        RequireNoShaderFallback(frames.Pixels, "Portal opening door");
        File.Copy(Path.Combine(folder, "0000.jpg"), Path.Combine(output, "portal-opening-door.jpg"), true);
        Vector3 clockCenter = clock.transform.position;
        Vector3 clockView = clockCenter + new Vector3(1.9f, -.17f, .16f);
        frames.Capture(clockView, Quaternion.LookRotation(clockCenter - clockView));
        RequireNoShaderFallback(frames.Pixels, "Portal opening clock");
        File.Copy(Path.Combine(folder, "0001.jpg"), Path.Combine(output, "portal-opening-clock.jpg"), true);
        Debug.Log($"Portal opening verified: door model pose, authored brush motion, generic_actor, clock I/O and clear spawn at {spawn.Position}.");

        static Texture ReadFrame(Renderer renderer, int index)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block, index);
            return block.GetTexture(GoldSrcGeometry.BaseMap);
        }
    }

    private static async Awaitable VerifyLogicEntities(SourceEntityIO io)
    {
        var definitions = SourceBsp.ReadEntities(
            "{ \"classname\" \"math_counter\" \"targetname\" \"fixture_result\" }" +
            "{ \"classname\" \"math_remap\" \"in1\" \"0\" \"in2\" \"10\" \"out1\" \"10\" \"out2\" \"20\" \"spawnflags\" \"2\" " +
            "\"OutValue\" \"fixture_result,SetValue,,0,-1\" }" +
            "{ \"classname\" \"logic_compare\" \"CompareValue\" \"10\" " +
            "\"OnGreaterThan\" \"fixture_result,Add,,0,-1\" }" +
            "{ \"classname\" \"logic_branch\" \"targetname\" \"fixture_branch_a\" }" +
            "{ \"classname\" \"logic_branch\" \"targetname\" \"fixture_branch_b\" }" +
            "{ \"classname\" \"logic_branch_listener\" \"Branch01\" \"fixture_branch_a\" \"Branch02\" \"fixture_branch_b\" " +
            "\"OnAllTrue\" \"fixture_result,Add,100,0,-1\" \"OnMixed\" \"fixture_result,Add,10,0,-1\" " +
            "\"OnAllFalse\" \"fixture_result,Add,1,0,-1\" }" +
            "{ \"classname\" \"logic_multicompare\" \"targetname\" \"fixture_multi\" \"OnEqual\" \"fixture_result,Add,20,0,-1\" " +
            "\"OnNotEqual\" \"fixture_result,Add,30,0,-1\" }" +
            "{ \"classname\" \"logic_relay\" \"OnTrigger\" \"fixture_multi,InputValue,,0,-1\" }" +
            "{ \"classname\" \"logic_relay\" \"OnTrigger\" \"fixture_multi,InputValue,,0,-1\" }" +
            "{ \"classname\" \"logic_relay\" \"OnTrigger\" \"fixture_result,Add,300,0.05,-1\" }");
        var result = io.Add(definitions[0]);
        var remap = io.Add(definitions[1]);
        var compare = io.Add(definitions[2]);
        io.Input(remap, "InValue", "3", remap.Object);
        Require(result.Value == 13, "math_remap did not pass the mapped value to its output.");
        io.Input(remap, "InValue", "80", remap.Object);
        Require(result.Value == 20, "math_remap ignored its output clamp flag.");
        io.Input(compare, "SetCompareValue", "2", compare.Object);
        io.Input(compare, "SetValueCompare", "3", compare.Object);
        Require(result.Value == 23, "logic_compare did not deliver its updated comparison and output value.");
        var first = io.Add(definitions[3]);
        var second = io.Add(definitions[4]);
        var listener = io.Add(definitions[5]);
        io.BindBranchListeners(new[] { listener });
        io.Input(listener, "Test", "", listener.Object);
        io.Input(first, "SetValueTest", "1", first.Object);
        io.Input(first, "SetValue", "1", first.Object);
        io.Input(second, "SetValue", "1", second.Object);
        Require(result.Value == 134, "logic_branch_listener did not report transitions between all-false, mixed and all-true.");
        io.Input(second, "Kill", "", second.Object);
        Require(result.Value == 134, "Removing one true branch changed the result while the other was still true.");
        io.Input(first, "Kill", "", first.Object);
        Require(result.Value == 144, "Removing the last branch did not update its listener.");

        var multi = io.Add(definitions[6]);
        var senderA = io.Add(definitions[7]);
        var senderB = io.Add(definitions[8]);
        io.Fire(senderA, "OnTrigger", senderA.Object, "4");
        io.Fire(senderB, "OnTrigger", senderB.Object, "6");
        io.Input(multi, "CompareValues", "", multi.Object);
        Require(result.Value == 174, "logic_multicompare did not keep the two connection values separate.");
        io.Fire(senderA, "OnTrigger", senderA.Object, "6");
        io.Input(multi, "CompareValues", "", multi.Object);
        Require(result.Value == 194, "logic_multicompare did not update an existing connection value.");

        var relay = io.Add(definitions[9]);
        io.Input(relay, "Trigger", "", relay.Object);
        io.Input(relay, "CancelPending", "", relay.Object);
        io.Input(relay, "Trigger", "", relay.Object);
        io.Input(relay, "Trigger", "", relay.Object);
        await Awaitable.WaitForSecondsAsync(.15f);
        Require(result.Value == 494, "logic_relay did not cancel pending events or gate refiring.");
    }

    private static async Awaitable VerifyGameMap(SteamSourceMaps.Entry entry, Shader fallback, Shader surface, Shader sky,
        string output, string name)
    {
        var bsp = entry.Read();
        using var geometry = new SourceGeometry(bsp, entry.Mounts, fallback, surface, sky);
        Require(geometry.TextureCount > 15 && geometry.LightmapCount > 0 &&
            geometry.Root.transform.Find("World geometry").GetComponent<MeshCollider>(),
            $"{entry.Game} could not build textures, lightmaps and collision.");
        var spawn = bsp.Entities.First(entity => entity.Kind is "info_player_start" or "info_player_deathmatch");
        RenderSettings.skybox = geometry.Skybox;
        var folder = Path.Combine(output, name);
        using var frames = new GoldSrcCampaignVideo.Frames(folder, Mathf.Max(420f, geometry.SkyDistance + 50f), skybox: true);
        var io = geometry.Root.AddComponent<SourceEntityIO>();
        io.Bind(bsp, geometry);
        var eye = spawn.Position + Vector3.up * (64 * SourceBsp.Units);
        frames.Capture(eye, spawn.Keys.Rotation);
        var before = frames.Pixels.ToArray();
        io.StartMap();
        frames.Capture(eye, spawn.Keys.Rotation);
        RequireNoShaderFallback(frames.Pixels, entry.Game);
        Require(frames.Pixels.Distinct().Take(32).Count() == 32, $"{entry.Game} did not render a lit view at its authored spawn.");
        if (entry.Game == "Black Mesa")
        {
            var trainLight = io.Find("train_dlights");
            int changed = before.Zip(frames.Pixels, (a, b) => Math.Abs(a - b) > 10).Count(value => value);
            Require(trainLight?.Light?.UnityLight is { type: LightType.Spot, enabled: true } &&
                geometry.Root.GetComponentsInChildren<Light>().Any(light => light.type == LightType.Point) && changed > 1000,
                $"Anomalous Materials did not light the tram when its startup inputs ran ({changed} changed channels).");
            VerifyBlackMesaFallbacks(geometry);
            Debug.Log($"Black Mesa tram lights verified: {changed} changed color channels after OnNewGame.");
        }
        File.Copy(Path.Combine(folder, "0001.jpg"), Path.Combine(output, name + "-loaded.jpg"), true);
        if (entry.Game == "Portal") await VerifyPortalBrushes(bsp, geometry, io, frames, eye, spawn.Keys.Rotation, folder, output);
        Debug.Log($"Source {entry.Game} verified: {Path.GetFileName(entry.Path)}, {geometry.TextureCount} textures, " +
            $"{geometry.LightmapCount} lightmap pages and {geometry.PropCount} prop models at the authored spawn.");
    }

    private static async Awaitable VerifySkyAndProbes(SourceBsp bsp, SourceGeometry geometry, Shader surface, string output, string name)
    {
        var folder = Path.Combine(output, name + "-sky");
        using var frames = new GoldSrcCampaignVideo.Frames(folder);
        var camera = frames.CaptureCamera;
        camera.cullingMask = 0;
        camera.clearFlags = CameraClearFlags.SolidColor;
        var priorSky = RenderSettings.skybox;
        RenderSettings.skybox = null;
        var sky = geometry.Root.AddComponent<SourceSky>();
        sky.Configure(geometry.Skybox, geometry.SkyDistance, camera);
        try
        {
            sky.Activate();
            frames.Capture(Vector3.zero, Quaternion.Euler(-15f, 45f, 0f));
            int lit = frames.Pixels.Count(channel => channel > 15);
            Require(lit > 100000 && camera.clearFlags == CameraClearFlags.SolidColor && RenderSettings.skybox == null,
                $"{name} could not draw the imported sky over the camera's solid clear state ({lit} bright channels).");
            double seam = Enumerable.Range(45, 190).Average(y =>
            {
                int left = (y * camera.pixelWidth + camera.pixelWidth / 2 - 2) * 3;
                int right = left + 9;
                return Enumerable.Range(0, 3).Average(channel => Math.Abs(frames.Pixels[left + channel] - frames.Pixels[right + channel]));
            });
            Require(seam < 13, $"{name} sky side faces have a visible seam ({seam:F1}/255 channel difference).");
            File.Copy(Path.Combine(folder, "0000.jpg"), Path.Combine(output, name + "-forced-sky.jpg"), true);
        }
        finally
        {
            sky.Restore();
            RenderSettings.skybox = priorSky;
        }

        var colors = new Color[6];
        var spawn = bsp.Entities.FirstOrDefault(entity =>
        {
            if (entity.Kind != "info_player_start" || bsp.SolidAt(entity.Origin)) return false;
            if (!bsp.SampleAmbient(entity.Position + Vector3.up * .75f, colors)) return false;
            float brightest = colors.Max(color => color.grayscale);
            return brightest > .1f && brightest - colors.Min(color => color.grayscale) > .02f;
        });
        Require(spawn != null, $"{name} did not decode a lit directional ambient probe near any authored spawn.");
        var at = spawn.Position + Vector3.up * .75f;
        var properties = new MaterialPropertyBlock();
        Require(geometry.Root.GetComponentsInChildren<MeshRenderer>().Any(renderer =>
        {
            renderer.GetPropertyBlock(properties);
            return renderer.lightProbeUsage == LightProbeUsage.CustomProvided && properties.GetFloat("_SourceProbeWeight") > .5f;
        }), $"{name} did not bind baked probes to its imported models.");

        var prop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var renderer = prop.GetComponent<MeshRenderer>();
        var material = new Material(surface);
        renderer.sharedMaterial = material;
        prop.transform.position = new Vector3(0, 20000, 0);
        camera.cullingMask = 1;
        var eye = prop.transform.position - Vector3.forward * 2;
        try
        {
            frames.Capture(eye, Quaternion.identity);
            var before = frames.Pixels.ToArray();
            geometry.Ambient.Track(renderer, at, true);
            renderer.GetPropertyBlock(properties);
            string[] channels = { "r", "g", "b" };
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };
            for (int side = 0; side < normals.Length; ++side)
                for (int channel = 0; channel < channels.Length; ++channel)
                {
                    var n = normals[side];
                    var linear = properties.GetVector("unity_SHA" + channels[channel]);
                    var squared = properties.GetVector("unity_SHB" + channels[channel]);
                    float actual = Vector4.Dot(linear, new Vector4(n.x, n.y, n.z, 1f)) + squared.z * n.z * n.z +
                        properties.GetVector("unity_SHC")[channel] * (n.x * n.x - n.y * n.y);
                    Require(Mathf.Abs(actual - colors[side][channel]) < .001f,
                        $"{name} Unity Lit SH coefficients did not preserve the baked ambient cube.");
                }
            frames.Capture(eye, Quaternion.identity);
            int changed = before.Zip(frames.Pixels, (left, right) => Math.Abs(left - right) > 12).Count(value => value);
            Require(changed > 1000, $"{name} did not render the model with its baked ambient probe ({changed} changed channels).");
            await VerifyReflections(bsp, geometry, frames, renderer, surface, eye, name);
            Debug.Log($"{name} imported sky and ambient probe verified, with {changed} shaded model color channels.");
        }
        finally
        {
            prop.SetActive(false);
            UnityEngine.Object.Destroy(prop);
            UnityEngine.Object.Destroy(material);
        }
    }

    // a chrome ball with unity's own shader has to show the same thing the map's shiny walls do.
    private static async Awaitable VerifyReflections(SourceBsp bsp, SourceGeometry geometry, GoldSrcCampaignVideo.Frames frames, MeshRenderer ball,
        Shader surface, Vector3 eye, string name)
    {
        int built = SourceReflections.Build(bsp, geometry);
        Require(built > 1, $"{name} built no reflection probes from its cubemaps ({built})");
        var probes = geometry.Root.transform.Find("Source reflections").GetComponentsInChildren<ReflectionProbe>();
        var site = bsp.Cubemaps.First(sample => geometry.VisualContent.SelectCubemap(null, new[] { sample }, sample, bsp.HasHdrLighting) is { } path &&
            geometry.VisualContent.Cubemap(path) && !path.Contains("cubemapdefault"));
        string file = geometry.VisualContent.SelectCubemap(null, new[] { site }, site, bsp.HasHdrLighting);
        const int alone = 31;
        var home = ball.transform.position;
        var camera = frames.CaptureCamera;
        int layer = ball.gameObject.layer, mask = camera.cullingMask;
        ball.transform.position = SourceBsp.World(site);
        ball.gameObject.layer = alone;
        camera.cullingMask = 1 << alone;
        eye = ball.transform.position - Vector3.forward * 2;
        var old = ball.sharedMaterial;
        var chrome = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        chrome.SetColor("_BaseColor", Color.white);
        chrome.SetFloat("_Metallic", 1f);
        chrome.SetFloat("_Smoothness", 1f);
        var map = new Material(surface);
        map.SetTexture("_BaseMap", Texture2D.blackTexture);
        map.EnableKeyword("_SOURCE_REFLECTION");
        map.SetTexture("_Environment", geometry.VisualContent.Cubemap(file));
        ball.SetPropertyBlock(null);
        ball.lightProbeUsage = LightProbeUsage.Off;
        ball.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
        // only the probe under test, the neighbours may overlap it.
        var mine = probes.Where(probe => probe.importance == 1).OrderBy(probe => Vector3.Distance(probe.transform.position, ball.transform.position)).First();
        byte[] Shot(Material material) { ball.sharedMaterial = material; frames.Capture(eye, Quaternion.identity); return frames.Pixels.ToArray(); }
        try
        {
            foreach (var probe in probes) probe.enabled = false;
            var without = Shot(chrome);
            mine.enabled = true;
            // unity only hands probes to renderers once a frame, so give it a couple.
            for (int i = 0; i < 3; i++) await Awaitable.NextFrameAsync();
            var unity = Shot(chrome);
            var closest = new System.Collections.Generic.List<ReflectionProbeBlendInfo>();
            ball.GetClosestReflectionProbes(closest);
            Debug.Log($"Source reflections: {closest.Count} probes on the ball, bounds {mine.bounds}, ball {ball.bounds.center}, texture {mine.texture}, blending {string.Join(", ", closest.Select(info => $"{info.probe.name} {info.weight:0.00}"))}.");
            var source = Shot(map);
            var seen = Enumerable.Range(0, source.Length).Where(i => source[i] > 10).ToArray();
            foreach (var (shot, label) in new[] { (without, "without"), (unity, "unity"), (source, "source") })
            {
                var picture = new Texture2D(camera.pixelWidth, camera.pixelHeight, TextureFormat.RGB24, false);
                picture.LoadRawTextureData(shot);
                File.WriteAllBytes(Path.Combine("SourceMapOutput", $"{name}-chrome-{label}.jpg"), picture.EncodeToJPG(90));
                UnityEngine.Object.Destroy(picture);
            }
            double error = seen.Average(i => Math.Abs(unity[i] - source[i])), before = seen.Average(i => Math.Abs(without[i] - source[i]));
            Debug.Log($"Source reflections verified on {name}: {built} probes, chrome is {error:0.0}/255 off the map's own shine, {before:0.0} without them.");
            Require(seen.Length > 3000 && error < 12 && error < before * .5, $"{name} chrome does not reflect the map ({error:0.0}, {before:0.0} without, {seen.Length} channels)");
        }
        finally
        {
            foreach (var probe in probes) probe.enabled = true;
            ball.transform.position = home;
            ball.gameObject.layer = layer;
            camera.cullingMask = mask;
            ball.sharedMaterial = old;
            UnityEngine.Object.Destroy(chrome);
            UnityEngine.Object.Destroy(map);
        }
    }

    private static async Awaitable VerifyPortalBrushes(SourceBsp bsp, SourceGeometry geometry, SourceEntityIO io,
        GoldSrcCampaignVideo.Frames frames, Vector3 eye, Quaternion rotation, string folder, string output)
    {
        Require(!SourceGeometry.IsVisibleFace(0, "maps/testchmb_a_10/tools/toolsareaportal_12_4_8") &&
            !SourceGeometry.IsVisibleFace(0, "materials/tools/toolsnodraw") &&
            !SourceGeometry.IsVisibleFace(SourceBsp.Invisible, "concrete/wall") &&
            SourceGeometry.IsVisibleFace(SourceBsp.BumpLight, "concrete/wall"),
            "Flagged or map-patched tool faces must be hidden while authored walls remain visible.");
        var auxiliaryModels = bsp.Entities.Where(entity => entity.Kind is "func_portal_bumper" or "func_portal_detector" or
                "func_noportal_volume" or "func_areaportal" or "func_areaportalwindow")
            .Select(entity => entity.Keys.Get("model")).Where(model => model.StartsWith("*")).ToArray();
        Require(auxiliaryModels.Length > 0 && auxiliaryModels.All(model => !geometry.Brushes.ContainsKey(int.Parse(model.Substring(1)))),
            "Portal-only helper models spawned world collision or render geometry.");
        var wall = geometry.Root.transform.Find("World geometry").GetComponent<MeshCollider>();
        var sceneCamera = frames.CaptureCamera;
        var wallRay = sceneCamera.ScreenPointToRay(new Vector3(270f, 274f));
        Require(wall.Raycast(wallRay, out var wallHit, 5f) && Vector3.Dot(wallHit.normal, wallRay.direction) < -.8f,
            "The corridor wall at the elevator exit faced away from the room.");
        var door = io.Find("lift_pillar_door_top_a");
        var panel = io.Find("lift_pillar_brush_top_a");
        var panelRenderer = panel.Object.GetComponent<MeshRenderer>();
        var panelCollider = panel.Object.GetComponent<MeshCollider>();
        Require(door.Object.GetComponent<Collider>() && !door.Object.GetComponent<MeshRenderer>() &&
            panelRenderer && panelRenderer.enabled && panelCollider && panel.Object.transform.parent == door.Object.transform,
            "The lift's visible brush panel was not attached to its hidden door controller.");
        var panelPosition = panel.Object.transform.position;
        var delta = Vector3.up * .25f;
        door.Object.transform.position += delta;
        Require(Vector3.Distance(panel.Object.transform.position, panelPosition + delta) < .001f,
            "The visible brush panel did not move with its parent door.");
        door.Object.transform.position -= delta;
        io.Input(panel, "TurnOff", "", null);
        Require(!panelRenderer.enabled && !panelCollider.enabled, "A toggle-solid brush remained visible or solid after TurnOff.");
        io.Input(panel, "TurnOn", "", null);
        Require(panelRenderer.enabled && panelCollider.enabled, "TurnOn did not restore the brush panel.");

        var train = io.Find("a09_a10_elevator_body");
        var stop = io.Find("a09_a10_track_elevator_p4");
        var elevatorDoors = io.Find("a09_a10_elevator_door_model");
        Require(Vector3.Distance(train.Object.transform.position, stop.Object.transform.position) < .001f &&
            elevatorDoors.Object.GetComponent<MeshRenderer>() && elevatorDoors.Object.transform.parent == train.Object.transform,
            "The elevator and its visible doors were not placed at their authored initial stop.");

        var sign = io.Find("sign_15").Object.GetComponent<MeshRenderer>();
        var darkMaterials = sign.sharedMaterials;
        io.Input(io.Find("relay_animate_sign_15"), "Trigger", "", null);
        await Awaitable.WaitForSecondsAsync(2f);
        Require(!darkMaterials.SequenceEqual(sign.sharedMaterials), "Portal's authored Skin inputs left the chamber sign unlit.");
        Vector3 hallway = eye + rotation * Vector3.forward * (220f * SourceBsp.Units);
        frames.Capture(hallway, rotation);
        RequireNoShaderFallback(frames.Pixels, "Portal hallway");
        File.Copy(Path.Combine(folder, "0002.jpg"), Path.Combine(output, "portal-hallway-brushes.jpg"), true);
        Debug.Log($"Portal brush regression passed with {auxiliaryModels.Length} helper models skipped, attached lift panels, and the authored sign skins.");
    }

    private static void VerifyBlackMesaFallbacks(SourceGeometry geometry)
    {
        Require(!SourceGeometry.HasBakedSamples(new byte[] { 0, 0, 0, 126, 0, 0, 0, 255 }) &&
            SourceGeometry.HasBakedSamples(new byte[] { 0, 0, 0, 0, 0, 1, 0, 244 }),
            "Empty BSP charts and dim authored luxels must be distinguished by their RGB samples.");
        var fallback = geometry.Root.GetComponentsInChildren<MeshRenderer>().SelectMany(renderer => renderer.sharedMaterials)
            .Select(material => material.GetTexture(GoldSrcGeometry.LightMap)).OfType<Texture2D>()
            .FirstOrDefault(texture => texture.width == 1 && texture != Texture2D.whiteTexture);
        Require(fallback, "Unbaked Black Mesa faces did not get a minimum ambient light texture.");
        var read = AsyncGPUReadback.Request(fallback, 0, TextureFormat.RGBAFloat);
        read.WaitForCompletion();
        Require(!read.hasError && Mathf.Abs(read.GetData<Color>()[0].r - .18f) < .001f,
            "The unbaked fallback did not upload its neutral ambient level.");
        var floor = geometry.SurfaceMaterial("reflectives/reflect_labfloor02", -1);
        var pane = geometry.SurfaceMaterial("lab/labglasswindowbreak070b", -1);
        string floorTexture = floor.GetTexture(GoldSrcGeometry.BaseMap).name;
        string glassTexture = pane.GetTexture(GoldSrcGeometry.BaseMap).name;
        Require(floorTexture.EndsWith("lab/labfloor02.vtf", StringComparison.OrdinalIgnoreCase) &&
            glassTexture.EndsWith("lab/labglasswindowbreak070b.vtf", StringComparison.OrdinalIgnoreCase),
            $"Custom Black Mesa VMT texture fallback resolved to '{floorTexture}' and '{glassTexture}'.");
    }

    private static void VerifyWater(SourceGeometry geometry, string output)
    {
        var water = geometry.Root.GetComponentsInChildren<MeshRenderer>().SelectMany(renderer => renderer.sharedMaterials)
            .Distinct().Where(material => material.IsKeywordEnabled("_SOURCE_WATER")).ToArray();
        Require(water.Any(material => material.GetTexture("_NormalMap") && material.GetTexture("_Environment") is Cubemap) &&
            geometry.WaterHulls.Any(entry => entry.Hull.convex && entry.Hull.isTrigger),
            "Water did not resolve an authored normal map, reflection probe and liquid brush.");
        var hull = geometry.WaterHulls[0].Hull;
        var bounds = hull.bounds;
        var folder = Path.Combine(output, "water");
        using var frames = new GoldSrcCampaignVideo.Frames(folder, Mathf.Max(420, geometry.SkyDistance + 50), skybox: true);
        var camera = frames.CaptureCamera;
        var data = camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        var optics = geometry.Root.AddComponent<SourceWaterCamera>();
        optics.Activate(geometry, camera);
        Require(data.requiresColorTexture && data.requiresDepthTexture, "Water did not request URP's camera color and depth.");
        var eye = new Vector3(bounds.center.x - bounds.extents.x * .7f, bounds.max.y + 2.2f, bounds.center.z);
        var angle = Quaternion.LookRotation(new Vector3(1, -.28f, .15f));
        camera.transform.SetPositionAndRotation(eye, angle);
        optics.Reflection.Refresh(camera);
        frames.Capture(eye, angle);
        RequireNoShaderFallback(frames.Pixels, "gm_construct water");
        var tinted = frames.Pixels.ToArray();
        foreach (var material in water) material.SetVector("_RefractTint", Vector4.zero);
        frames.Capture(eye, angle);
        int refracted = tinted.Zip(frames.Pixels, (a, b) => Math.Abs(a - b) > 8).Count(value => value);
        Require(refracted > 1500, $"Water did not sample the rendered scene ({refracted} changed channels).");
        foreach (var material in water) material.SetVector("_RefractTint", Vector4.one);
        frames.Capture(new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, .6f), bounds.center.z), angle);
        File.Copy(Path.Combine(folder, "0000.jpg"), Path.Combine(output, "gm-construct-water.jpg"), true);
        File.Copy(Path.Combine(folder, "0002.jpg"), Path.Combine(output, "gm-construct-underwater.jpg"), true);
        VerifyMovingReflection(optics.Reflection, frames, water, eye, angle, bounds.max.y, folder, output);
        Debug.Log($"Source water verified: {refracted} channels respond to the refraction tint at {eye}.");
    }

    private static void VerifyMovingReflection(SourceWaterReflection reflection, GoldSrcCampaignVideo.Frames frames,
        Material[] water, Vector3 eye, Quaternion angle, float waterHeight, string folder, string output)
    {
        var camera = frames.CaptureCamera;
        camera.transform.SetPositionAndRotation(eye, angle);
        var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        marker.layer = 30;
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_BaseColor", Color.red);
        marker.GetComponent<MeshRenderer>().sharedMaterial = material;
        marker.transform.position = new Vector3(eye.x + 5f, waterHeight + .95f, eye.z + 1f);
        int visibleLayers = camera.cullingMask;
        var options = water.Select(surface => surface.GetVector("_WaterOptions")).ToArray();
        try
        {
            for (int i = 0; i < water.Length; i++)
            {
                var value = options[i];
                value.x = 1;
                water[i].SetVector("_WaterOptions", value);
            }
            camera.cullingMask = visibleLayers | (1 << marker.layer);
            reflection.Refresh(camera);
            Require(reflection.Left, "The visible water did not render a mirror camera.");
            var first = Read(reflection.Left);
            camera.cullingMask = visibleLayers;
            frames.Capture(eye, angle);
            var firstWater = frames.Pixels.ToArray();
            marker.transform.position += Vector3.forward * 2.4f;
            camera.cullingMask = visibleLayers | (1 << marker.layer);
            reflection.Refresh(camera);
            var second = Read(reflection.Left);
            int changed = first.Zip(second, (a, b) => Red(a) != Red(b)).Count(value => value);
            Require(first.Count(Red) > 10 && second.Count(Red) > 10 && changed > 25,
                $"The reflected moving object did not update ({first.Count(Red)} and {second.Count(Red)} marker pixels, {changed} changed).");
            camera.cullingMask = visibleLayers;
            frames.Capture(eye, angle);
            int changedInWater = firstWater.Zip(frames.Pixels, (a, b) => Math.Abs(a - b) > 20).Count(value => value);
            Require(changedInWater > 100, $"The water surface did not show the mirrored movement ({changedInWater} changed channels).");
            RequireNoShaderFallback(frames.Pixels, "gm_construct reflection");
            File.Copy(Path.Combine(folder, "0004.jpg"), Path.Combine(output, "gm-construct-live-reflection.jpg"), true);
            Debug.Log($"Source mirror camera verified with {changed} moving marker pixels and {changedInWater} changed channels on the water.");
        }
        finally
        {
            UnityEngine.Object.Destroy(marker);
            UnityEngine.Object.Destroy(material);
            camera.cullingMask = visibleLayers;
            for (int i = 0; i < water.Length; i++) water[i].SetVector("_WaterOptions", options[i]);
        }

        static bool Red(Color32 pixel) => pixel.r > 175 && pixel.g < 45 && pixel.b < 45;
        static Color32[] Read(RenderTexture texture)
        {
            var request = AsyncGPUReadback.Request(texture, 0, TextureFormat.RGBA32);
            request.WaitForCompletion();
            Require(!request.hasError, "Could not read back the mirror camera.");
            return request.GetData<Color32>().ToArray();
        }
    }

    private static void RequireNoShaderFallback(byte[] pixels, string capture)
    {
        int magenta = 0;
        for (int i = 0; i + 2 < pixels.Length; i += 3)
            if (pixels[i] >= 245 && pixels[i + 1] <= 12 && pixels[i + 2] >= 245) magenta++;
        Require(magenta == 0, $"{capture} contained {magenta} Unity error-shader pixels.");
    }

    private static void VerifyAtlasPadding(MeshRenderer renderer)
    {
        var atlas = renderer.sharedMaterials.Select(material => material.GetTexture(GoldSrcGeometry.LightMap))
            .OfType<Texture2D>().First(texture => texture.width > 1);
        var request = AsyncGPUReadback.Request(atlas, 0, 0, 2, 0, 2, 0, 1, TextureFormat.RGBAFloat);
        request.WaitForCompletion();
        Require(!request.hasError, "Could not read the baked atlas border.");
        var pixels = request.GetData<Color>();
        Require(pixels.Length == 4 && pixels[3].a > .99f && pixels[0] == pixels[3] && pixels[1] == pixels[3] && pixels[2] == pixels[3],
            "The lightmap atlas border did not duplicate the chart's outer luxel.");
    }

    private static void VerifyStereoWater(Shader shader, string output)
    {
        const int size = 128;
        var eyeTarget = new RenderTexture(new RenderTextureDescriptor(size, size, RenderTextureFormat.ARGB32, 24)
        {
            dimension = TextureDimension.Tex2DArray,
            volumeDepth = 2
        });
        var scene = new Texture2DArray(2, 2, 2, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
        scene.SetPixels(Enumerable.Repeat(Color.red, 4).ToArray(), 0);
        scene.SetPixels(Enumerable.Repeat(Color.green, 4).ToArray(), 1);
        scene.Apply();
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.SetActive(false);
        var water = new Material(shader);
        water.EnableKeyword("_SOURCE_WATER");
        water.SetVector("_WaterOptions", new Vector4(0, 1, 0));
        var blue = Solid(Color.blue);
        var yellow = Solid(Color.yellow);

        try
        {
            Require(eyeTarget.Create(), "Could not create the stereo water test target.");
            using var commands = new CommandBuffer { name = "Source stereo water" };
            commands.SetRenderTarget(eyeTarget, 0, CubemapFace.Unknown, -1);
            commands.ClearRenderTarget(true, true, Color.black);
            var projection = Matrix4x4.Perspective(60, 1, .1f, 40);
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1));
            commands.SetViewProjectionMatrices(view, projection);
            XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(view * Matrix4x4.Translate(Vector3.right * .032f), projection, true, 0);
            XRBuiltinShaderConstants.UpdateBuiltinShaderConstants(view * Matrix4x4.Translate(Vector3.left * .032f), projection, true, 1);
            XRBuiltinShaderConstants.SetBuiltinShaderConstants(commands);
            var stereo = GlobalKeyword.Create("STEREO_INSTANCING_ON");
            commands.EnableKeyword(stereo);
            commands.SetInstanceMultiplier(2);
            commands.SetGlobalTexture("_CameraOpaqueTexture", scene);
            commands.SetGlobalTexture("_CameraDepthTexture", scene);
            commands.SetGlobalVector("_CameraOpaqueTexture_TexelSize", new Vector4(.5f, .5f, 2, 2));
            commands.SetGlobalVector("_ScaledScreenParams", new Vector4(size, size, 1 + 1f / size, 1 + 1f / size));
            commands.DrawMesh(quad.GetComponent<MeshFilter>().sharedMesh, Matrix4x4.TRS(Vector3.forward * 3f,
                Quaternion.identity, Vector3.one * 2), water, 0, 0);
            commands.DisableKeyword(stereo);
            commands.SetInstanceMultiplier(1);
            Graphics.ExecuteCommandBuffer(commands);
            var read = AsyncGPUReadback.Request(eyeTarget, 0, TextureFormat.RGBA32);
            read.WaitForCompletion();
            Require(!read.hasError && read.layerCount == 2, "Could not read both Source water eye textures.");
            var left = read.GetData<Color32>(0).ToArray();
            var right = read.GetData<Color32>(1).ToArray();
            int leftRed = left.Count(pixel => pixel.r > 160 && pixel.g < 30);
            int rightGreen = right.Count(pixel => pixel.g > 160 && pixel.r < 30);
            Require(leftRed > 1000 && rightGreen > 1000,
                $"Source water did not sample a separate opaque texture for each eye ({leftRed} left, {rightGreen} right).");

            water.SetVector("_WaterOptions", new Vector4(1, 1, 0));
            using var mirrors = new CommandBuffer { name = "Source stereo planar mirrors" };
            mirrors.SetGlobalVector("_SourceReflectionState", new Vector4(0, 1, 1));
            mirrors.SetGlobalTexture("_SourceReflectionLeft", blue);
            mirrors.SetGlobalTexture("_SourceReflectionRight", yellow);
            mirrors.SetGlobalMatrix("_SourceReflectionLeftView", GL.GetGPUProjectionMatrix(projection, true) * view);
            mirrors.SetGlobalMatrix("_SourceReflectionRightView", GL.GetGPUProjectionMatrix(projection, true) * view);
            Graphics.ExecuteCommandBuffer(mirrors);
            Graphics.ExecuteCommandBuffer(commands);
            SourceWaterReflection.Unbind();
            read = AsyncGPUReadback.Request(eyeTarget, 0, TextureFormat.RGBA32);
            read.WaitForCompletion();
            Require(!read.hasError && read.layerCount == 2, "Could not read both Source planar reflection eye textures.");
            left = read.GetData<Color32>(0).ToArray();
            right = read.GetData<Color32>(1).ToArray();
            int leftBlue = left.Count(pixel => pixel.b > 160 && pixel.r < 30);
            int rightYellow = right.Count(pixel => pixel.r > 160 && pixel.g > 160 && pixel.b < 30);
            Require(leftBlue > 250 && rightYellow > 250,
                $"Source water did not sample a separate mirror image for each eye ({leftBlue} left, {rightYellow} right).");
            var screenshot = new Texture2D(size * 2, size, TextureFormat.RGB24, false);
            screenshot.SetPixels32(0, 0, size, size, left);
            screenshot.SetPixels32(size, 0, size, size, right);
            File.WriteAllBytes(Path.Combine(output, "source-stereo-water.png"), screenshot.EncodeToPNG());
            UnityEngine.Object.Destroy(screenshot);
        }
        finally
        {
            UnityEngine.Object.Destroy(quad);
            UnityEngine.Object.Destroy(water);
            UnityEngine.Object.Destroy(scene);
            UnityEngine.Object.Destroy(blue);
            UnityEngine.Object.Destroy(yellow);
            UnityEngine.Object.Destroy(eyeTarget);
        }

        static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
