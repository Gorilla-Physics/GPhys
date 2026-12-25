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
using System.Text;
using System.Threading.Tasks;
using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Studio;
using GorillaLocomotion;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CrowFixture
{
    private const string Key = "GPhys.TestCrow";
    private const string Output = "CrowOutput";
    private static string OutputRoot => Path.GetFullPath(Output);
    private static readonly List<string> Done = new List<string>();
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly FieldInfo MoraleField = typeof(Crow).GetField("morale", Private);
    static readonly List<GameObject> Owned = new List<GameObject>();
    static Transform playerRoot, playerHead;
    static GorillaTagger tagger;
    static AssetBundle bundle;
    static long[] hitCounts = new long[0];
    static int probeCount;

    sealed class FixtureFailure : Exception { public FixtureFailure(string message) : base(message) { } }

    static void Require(bool valid, string failure)
    {
        if (!valid) throw new FixtureFailure(failure);
    }

    public static void Begin()
    {
        try
        {
            Directory.CreateDirectory(OutputRoot);
            string result = Path.Combine(OutputRoot, "result.txt");
            if (File.Exists(result)) File.Delete(result);
            VerifyAssets();
            BuildFixtureBundle();
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            try { File.WriteAllText(Path.Combine(OutputRoot, "result.txt"), "FAIL\n" + failure); } catch { }
            EditorApplication.Exit(1);
        }
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            Record();
        };
    }

    static string AssetsRoot => Path.Combine(Application.dataPath, "BundledAssets", "GPhys");

    static void VerifyAssets()
    {
        foreach (string bird in new[] { "Crow", "Pigeon", "Seagull" })
        {
            string root = Path.Combine(AssetsRoot, "NPCs/" + bird);
            Require(File.Exists(Path.Combine(root, "Faces", bird + "Face.bytes")), "Missing " + bird + "Face.bytes.");
            Require(File.Exists(Path.Combine(root, bird + "Anims.bytes")), "Missing " + bird + "Anims.bytes.");
            Require(Directory.GetFiles(Path.Combine(root, "Textures"), "*.png").Length == 1, "Expected 1 " + bird + " texture.");
            Require(Directory.GetFiles(Path.Combine(root, "Audio"), "*.wav").Length == 17, "Expected 17 " + bird + " audio clips.");
        }
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.mat")), "Missing the body material template.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.shadergraph")), "Missing the body shader graph.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "MinistriderRealtimeLighting.hlsl")), "Missing the body shader custom function.");
    }

    static string[] BundleAssetPaths()
    {
        string data = Application.dataPath.Replace('\\', '/');
        var paths = new List<string>();
        void Add(string directory)
        {
            string full = Path.Combine(Application.dataPath, directory);
            if (!Directory.Exists(full)) return;
            foreach (string file in Directory.GetFiles(full, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                paths.Add("Assets/" + file.Replace('\\', '/').Substring(data.Length + 1));
            }
        }
        foreach (string bird in new[] { "Crow", "Pigeon", "Seagull" })
            Add("BundledAssets/GPhys/NPCs/" + bird);
        foreach (string rel in new[]
                 {
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.mat",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.shadergraph"
                 })
            paths.Add(rel);
        return paths.Distinct().OrderBy(path => path, StringComparer.Ordinal).ToArray();
    }

    static void BuildFixtureBundle()
    {
        string[] assets = BundleAssetPaths();
        Require(assets.Length >= 62, "Only " + assets.Length + " bird assets were found to pack.");
        foreach (string asset in assets)
            Require(File.Exists(Path.GetFullPath(asset)), "Bundle asset does not exist: " + asset);
        var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "Could not pack the crow gphys bundle.");
    }

    static GameObject Track(GameObject go)
    {
        Owned.Add(go);
        return go;
    }

    static void ClearOwned()
    {
        foreach (var go in Owned)
            if (go) Object.Destroy(go);
        Owned.Clear();
        PathFinder.Nodes.Clear();
        ScentManager.cachedScents.Clear();
        if (playerRoot) playerRoot.position = new Vector3(30, 0, 30);
    }

    static Collider MakePlayer()
    {
        var root = new GameObject("Fixture player");
        playerRoot = root.transform;
        playerRoot.position = new Vector3(30, 0, 30);
        var head = new GameObject("Head");
        playerHead = head.transform;
        playerHead.SetParent(playerRoot, false);
        playerHead.localPosition = new Vector3(0, 1.5f, 0);
        var headCollider = head.AddComponent<CapsuleCollider>();
        headCollider.radius = .12f;
        headCollider.height = .24f;
        var bodyCollider = root.AddComponent<CapsuleCollider>();
        bodyCollider.center = new Vector3(0, .9f, 0);
        bodyCollider.height = 1.8f;
        bodyCollider.radius = .3f;
        var rigidbody = root.AddComponent<Rigidbody>();
        rigidbody.isKinematic = true;
        rigidbody.useGravity = false;
        tagger = root.AddComponent<GorillaTagger>();
        tagger.bodyCollider = bodyCollider;
        tagger.headCollider = headCollider;
        tagger.rigidbody = rigidbody;
        GorillaTagger.Instance = tagger;
        GTPlayer.Instance.transform = playerRoot;
        GTPlayer.Instance.headCollider = headCollider;
        GTPlayer.Instance.bodyCollider = bodyCollider;
        GTHealth.Instance = root.AddComponent<GTHealth>();
        HEVSuit.Instance = root.AddComponent<HEVSuit>();
        root.AddComponent<AudioListener>();
        ControllerInputPoller.instance = new ControllerInputPoller();
        return bodyCollider;
    }

    static void PlacePlayer(Vector3 position)
    {
        playerRoot.position = position;
        GorillaLocomotion.GTPlayer.Instance.RigidbodyVelocity = Vector3.zero;
    }

    static void SetUpScene()
    {
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Fixture floor";
        floor.transform.position = new Vector3(0, -.15f, 0);
        floor.transform.localScale = new Vector3(40f, .3f, 40f);
        floor.GetComponent<Renderer>().material.color = new Color(.34f, .35f, .33f);
        var sun = new GameObject("Fixture sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.5f;
        sun.color = new Color(1f, .96f, .9f);
        sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        var fill = new GameObject("Fixture fill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = .5f;
        fill.color = new Color(.8f, .86f, 1f);
        fill.transform.rotation = Quaternion.Euler(20f, 140f, 0f);
        MakePlayer();
    }

    static void SetGroundGrid(float extent, float step)
    {
        PathFinder.Nodes.Clear();
        for (float x = -extent; x <= extent + .001f; x += step)
            for (float z = -extent; z <= extent + .001f; z += step)
                PathFinder.Nodes.Add(new PathFinder.PathNode { Position = new Vector3(x, 0f, z), Type = PathFinder.PathNode.NodeType.Ground });
    }

    static GameObject MakeWall(Vector3 position, Vector3 size)
    {
        var wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
        wall.name = "Fixture wall";
        wall.transform.position = position;
        wall.transform.localScale = size;
        return wall;
    }

    static async Task<Crow> SpawnCrow(Vector3 position, float yaw, int spawnFlags = 0)
    {
        var go = Track(new GameObject("Crow fixture"));
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var crow = go.AddComponent<Crow>();
        if (spawnFlags != 0) crow.SetSpawnFlagsBits(spawnFlags);
        for (int i = 0; i < 30 && (!crow || crow.Rig == null); i++) await Awaitable.NextFrameAsync();
        Require(crow && crow.Rig != null && crow.Animator != null, "Crow built no body.");
        return crow;
    }

    static async Task<Crow> SpawnBird(Type type, Vector3 position, float yaw, int spawnFlags = 0)
    {
        var go = Track(new GameObject(type.Name + " fixture"));
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var bird = (Crow)go.AddComponent(type);
        if (spawnFlags != 0) bird.SetSpawnFlagsBits(spawnFlags);
        for (int i = 0; i < 30 && (!bird || bird.Rig == null); i++) await Awaitable.NextFrameAsync();
        Require(bird && bird.Rig != null && bird.Animator != null, type.Name + " built no body.");
        return bird;
    }

    static async Task<bool> Until(Func<bool> condition, float seconds = 8f)
    {
        float end = Time.time + seconds;
        while (Time.time < end)
        {
            if (condition()) return true;
            await Awaitable.NextFrameAsync();
        }
        return condition();
    }

    static async Task Wait(float seconds)
    {
        float end = Time.time + seconds;
        while (Time.time < end) await Awaitable.NextFrameAsync();
    }

    static void VerifyMaterial(Crow crow)
    {
        Require(crow.Rig.Face != null, "Crow rig has no face.");
        Require(crow.Rig.Renderers.Length == crow.Rig.Face.Meshes.Length, "Crow renderer count does not match meshes.");
        for (int i = 0; i < crow.Rig.Renderers.Length; i++)
        {
            var mat = crow.Rig.Renderers[i] ? crow.Rig.Renderers[i].sharedMaterial : null;
            Require(mat && mat.shader && mat.shader.name == StudioFace.BodyShaderName,
                "Crow body mesh " + crow.Rig.Face.Meshes[i].material + " does not use " + StudioFace.BodyShaderName + ".");
        }
    }

    static void SetMorale(Crow crow, int value) => MoraleField.SetValue(crow, value);

    static void CaptureCrow(NpcClip clip, Crow crow, float distance, float height, float yaw, string text, string png = null)
    {
        Vector3 focus = crow.WorldSpaceCenter();
        Vector3 offset = Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, height, -distance);
        clip.Capture(focus + offset, focus, text, png);
    }

    static void CaptureAt(NpcClip clip, Vector3 cameraPosition, Vector3 lookAt, string text, string png = null)
    {
        clip.Capture(cameraPosition, lookAt, text, png);
    }

    static string CrowLabel(Crow crow, string action) =>
        "Crow  /  " + action + "  /  " + crow.State + "  /  " + crow.CurrentClip;

    static async void Record()
    {
        int exit = 1;
        string runtimeFailure = null;
        void Watch(string message, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                runtimeFailure ??= message + "\n" + stack;
        }
        Application.logMessageReceived += Watch;
        try
        {
            Directory.CreateDirectory(OutputRoot);
            bundle = AssetBundle.LoadFromFile(Path.Combine(OutputRoot, "gphys"));
            Require(bundle, "The packed gphys bundle did not load.");
            Plugin.Instance.NPCBundle = bundle;
            StudioAssets.Install(bundle);

            var face = StudioAssets.Face("CrowFace");
            Require(face != null, "CrowFace did not load from the bundle.");
            Require(face.Key == "crow", "CrowFace has key " + face.Key + ", expected crow.");
            Require(face.Bones.Length == 22, "CrowFace has " + face.Bones.Length + " bones, expected 22.");
            Require(face.Meshes.Length == 1, "CrowFace has " + face.Meshes.Length + " meshes, expected 1.");
            Require(face.Flex != null && face.Flex.Rules.Length == 0, "CrowFace has flex rules, expected none.");
            Require(face.Meshes[0].mesh && face.Meshes[0].mesh.vertexCount > 0, "CrowFace mesh is empty.");
            Require(StudioAssets.Texture(face.Meshes[0].texture) != null, "Missing crow texture " + face.Meshes[0].texture + ".");
            Done.Add("assets: CrowFace 22 bones, 1 mesh, 0 flex rules; texture " + face.Meshes[0].texture);

            var library = StudioAssets.Library("CrowAnims");
            Require(library != null, "CrowAnims did not load from the bundle.");
            Require(library.Bones.Length == 22, "CrowAnims has " + library.Bones.Length + " bones, expected 22.");
            Require(library.Sequences.Length == 15, "CrowAnims has " + library.Sequences.Length + " sequences, expected 15.");
            Require(library.Anims.Length == 15, "CrowAnims has " + library.Anims.Length + " anims, expected 15.");
            Require(library.PoseParams.Length == 0, "CrowAnims has pose parameters, expected none.");
            foreach (string seq in new[] { "Fly01", "Idle01", "Walk", "Run", "Takeoff", "Soar", "Land", "Hop", "ragdoll" })
                Require(library.LookupSequence(seq) >= 0, "CrowAnims is missing sequence " + seq + ".");
            int takeoffSeq = library.LookupSequence("Takeoff");
            int hopSeq = library.LookupSequence("Hop");
            Require(library.Sequences[takeoffSeq].events.Any(e => e.name == "AE_CROW_TAKEOFF"),
                "Takeoff sequence lost AE_CROW_TAKEOFF.");
            Require(library.Sequences[hopSeq].events.Any(e => e.name == "AE_CROW_HOP"),
                "Hop sequence lost AE_CROW_HOP.");
            Done.Add("anims: 15 sequences, 22 bones, Takeoff and Hop events preserved");

            string[] clips =
            {
                "crow_hop1", "crow_hop2", "crow_idle1", "crow_idle2", "crow_idle3", "crow_idle4",
                "crow_alert1", "crow_alert2", "crow_alert3", "crow_pain1", "crow_pain2",
                "crow_die1", "crow_die2", "crow_flap2", "crow_squawk2", "crow_squawk3", "crow_gib"
            };
            foreach (string clip in clips)
                Require(GSounds.Get(clip) != null, "Audio clip " + clip + " is missing from the bundle.");
            Done.Add("audio: " + clips.Length + " clips load from the bundle");

            foreach (string bird in new[] { "Pigeon", "Seagull" })
            {
                bool seagull = bird == "Seagull";
                int bones = seagull ? 20 : 22;
                int sequenceCount = seagull ? 11 : 14;
                string fly = seagull ? "Fly" : "Fly01";
                string key = bird.ToLowerInvariant();
                var birdFace = StudioAssets.Face(bird + "Face");
                Require(birdFace != null, bird + "Face did not load from the bundle.");
                Require(birdFace.Key == key, bird + "Face has key " + birdFace.Key + ", expected " + key + ".");
                Require(birdFace.Bones.Length == bones, bird + "Face has " + birdFace.Bones.Length + " bones, expected " + bones + ".");
                Require(birdFace.Meshes.Length == 1, bird + "Face has " + birdFace.Meshes.Length + " meshes, expected 1.");
                Require(birdFace.Flex != null && birdFace.Flex.Rules.Length == 0, bird + "Face has flex rules, expected none.");
                Require(birdFace.Meshes[0].mesh && birdFace.Meshes[0].mesh.vertexCount > 0, bird + "Face mesh is empty.");
                Require(StudioAssets.Texture(birdFace.Meshes[0].texture) != null, "Missing " + key + " texture " + birdFace.Meshes[0].texture + ".");
                var birdLibrary = StudioAssets.Library(bird + "Anims");
                Require(birdLibrary != null, bird + "Anims did not load from the bundle.");
                Require(birdLibrary.Bones.Length == bones, bird + "Anims has " + birdLibrary.Bones.Length + " bones, expected " + bones + ".");
                Require(birdLibrary.Sequences.Length == sequenceCount, bird + "Anims has " + birdLibrary.Sequences.Length + " sequences, expected " + sequenceCount + ".");
                Require(birdLibrary.Anims.Length == sequenceCount, bird + "Anims has " + birdLibrary.Anims.Length + " anims, expected " + sequenceCount + ".");
                foreach (string seq in new[] { fly, "Idle01", "Walk", "Run", "Takeoff", "Soar", "Land", "Hop", "ragdoll" })
                    Require(birdLibrary.LookupSequence(seq) >= 0, bird + "Anims is missing sequence " + seq + ".");
                int birdTakeoff = birdLibrary.LookupSequence("Takeoff");
                int birdHop = birdLibrary.LookupSequence("Hop");
                Require(birdLibrary.Sequences[birdTakeoff].events.Any(e => e.name == "AE_CROW_TAKEOFF"), bird + " Takeoff lost AE_CROW_TAKEOFF.");
                Require(birdLibrary.Sequences[birdHop].events.Any(e => e.name == "AE_CROW_HOP"), bird + " Hop lost AE_CROW_HOP.");
                foreach (string suffix in new[] { "hop1", "hop2", "idle1", "idle2", "idle3", "idle4", "alert1", "alert2", "alert3", "pain1", "pain2", "die1", "die2", "flap2", "squawk2", "squawk3", "gib" })
                    Require(GSounds.Get(key + "_" + suffix) != null, "Audio clip " + key + "_" + suffix + " is missing from the bundle.");
                Done.Add(bird + " assets: " + bones + " bones, " + sequenceCount + " sequences, 17 clips");
            }

            SetUpScene();
            SetGroundGrid(8f, 1f);
            PlacePlayer(new Vector3(30, 0, 30));
            Time.captureFramerate = 20;

            var crow = await SpawnCrow(Vector3.zero, 0f);
            VerifyMaterial(crow);
            Require(crow.State == Crow.FlyState.Walking, "Crow did not start walking.");
            Require(await Until(() => crow.CurrentClip == "Idle01"), "Crow did not start on Idle01.");
            using (var gallery = new NpcClip(OutputRoot, "gallery"))
            for (int frame = 0; frame < 36; frame++)
            {
                CaptureCrow(gallery, crow, .62f, .24f, 145f + frame * 1.4f,
                    CrowLabel(crow, "Gallery"), frame == 8 ? "crow-idle" : null);
                await Awaitable.NextFrameAsync();
            }
            Done.Add("body: 1 mesh on " + StudioFace.BodyShaderName + ", starts idle");

            Vector3 start = crow.transform.position;
            crow.FlyAwayFrom(new Vector3(30, 0, 30));
            Require(crow.TargetFromGroundNodes && crow.TargetNode.HasValue, "No random ground node was selected for flight.");
            Require(crow.TargetPathClear, "Selected ground-node flight path is not raycast clear.");
            Vector3 selected = crow.TargetNode.Value;
            Require(PathFinder.GetNodesOfType(PathFinder.PathNode.NodeType.Ground)
                .Any(n => Mathf.Abs(n.Position.x - selected.x) < .01f && Mathf.Abs(n.Position.z - selected.z) < .01f),
                "Flight target is not one of the ground nodes.");
            Require(double.IsNaN(0) == false && crow.Animator.LookupSequence(crow.CurrentClip) >= 0, "Crow has no animation.");
            Require(await Until(() => crow.TakeoffEventSeen && crow.State == Crow.FlyState.Flying), "Takeoff animation event did not launch flight.");
            Require(await Until(() => crow.FlightVelocity.sqrMagnitude > .01f && Vector3.Distance(crow.transform.position, start) > .05f),
                "Crow did not move after takeoff.");
            Require(crow.FlapSoundPlayed, "Crow did not play its flap sound on takeoff.");
            Done.Add("flight: random ground node (" + selected.x.ToString("0.0") + "," + selected.z.ToString("0.0") + "), takeoff event, clear path");

            await Cut();
            SetGroundGrid(8f, 1f);
            PlacePlayer(new Vector3(30, 0, 30));
            var landingCrow = await SpawnCrow(Vector3.zero, 0f);
            landingCrow.FlyTo(new Vector3(3f, 0f, 0f));
            bool tookOffForLanding = false;
            bool landed = false;
            using (var flight = new NpcClip(OutputRoot, "flight"))
            {
                float flightEnd = Time.time + 15f;
                int frame = 0;
                bool shotLanding = false;
                while (Time.time < flightEnd)
                {
                    if (landingCrow.TakeoffEventSeen && landingCrow.State == Crow.FlyState.Flying)
                        tookOffForLanding = true;
                    if (tookOffForLanding && landingCrow.State == Crow.FlyState.Walking &&
                        landingCrow.CurrentClip == "Idle01" && frame > 6)
                    {
                        landed = true;
                        break;
                    }
                    bool flying = landingCrow.IsFlying;
                    string still = null;
                    if (frame == 0) still = "crow-takeoff";
                    else if (frame == 12) still = "crow-flight";
                    else if (landingCrow.State == Crow.FlyState.Landing && !shotLanding)
                    {
                        shotLanding = true;
                        still = "crow-landing";
                    }
                    CaptureCrow(flight, landingCrow, flying ? 1.1f : .62f, flying ? .5f : .24f, 145f,
                        CrowLabel(landingCrow, "Flight"), still);
                    frame++;
                    await Awaitable.NextFrameAsync();
                }
            }
            Require(tookOffForLanding, "Landing crow did not take off.");
            Require(landed, "Crow did not land.");
            Require(Vector3.Distance(landingCrow.transform.position, new Vector3(3f, 0f, 0f)) < .25f,
                "Crow landed away from its target: " + landingCrow.transform.position);
            Require(landingCrow.CurrentClip == "Idle01", "Crow did not return to idle after landing.");
            Done.Add("landing: reached target ground node and returned to Idle01");

            await Cut();
            SetGroundGrid(8f, 1f);
            PlacePlayer(new Vector3(30, 0, 30));
            var wallCrow = await SpawnCrow(new Vector3(-4f, 0f, 0f), 0f);
            wallCrow.FlyTo(new Vector3(4f, 0f, 0f));
            Require(await Until(() => wallCrow.TakeoffEventSeen && wallCrow.State == Crow.FlyState.Flying), "Wall crow did not take off.");
            var wall = MakeWall(new Vector3(0f, 1.5f, 0f), new Vector3(.2f, 3f, 3f));
            Physics.SyncTransforms();
            var wallBounds = wall.GetComponent<Collider>().bounds;
            int contactsBefore = wallCrow.WallContacts;
            bool insideWall = false;
            float wallEnd = Time.time + 5f;
            bool shotDeflect = false;
            Vector3 wallCamera = new Vector3(-4.3f, 1.35f, -.45f);
            using (var wallClip = new NpcClip(OutputRoot, "wall"))
            {
                while (Time.time < wallEnd)
                {
                    if (wallBounds.Contains(wallCrow.WorldSpaceCenter()))
                    {
                        insideWall = true;
                        break;
                    }
                    string still = null;
                    if (!shotDeflect && wallCrow.ProbeDeflections > 0)
                    {
                        shotDeflect = true;
                        still = "crow-wall-deflect";
                    }
                    CaptureAt(wallClip, wallCamera, wallCrow.WorldSpaceCenter(),
                        CrowLabel(wallCrow, "Wall avoidance"), still);
                    await Awaitable.NextFrameAsync();
                }
                for (int hold = 0; hold < 10; hold++)
                {
                    CaptureAt(wallClip, wallCamera, wallCrow.WorldSpaceCenter(),
                        CrowLabel(wallCrow, "Wall avoidance"));
                    await Awaitable.NextFrameAsync();
                }
            }
            Require(!insideWall, "Crow entered the wall while avoiding it.");
            Require(wallCrow.ProbeDeflections > 0, "Crow never raycast-deflected off the wall.");
            Require(wallCrow.WallContacts > contactsBefore || wallCrow.transform.position.x > -.3f,
                "Crow stayed stuck behind the wall: " + wallCrow.transform.position);
            Done.Add("wall avoidance: probe deflections " + wallCrow.ProbeDeflections + ", wall contacts " + wallCrow.WallContacts + ", never inside wall");

            await Cut();
            PathFinder.Nodes.Clear();
            PathFinder.Nodes.Add(new PathFinder.PathNode { Position = new Vector3(4f, 0f, 0f), Type = PathFinder.PathNode.NodeType.Ground });
            PlacePlayer(new Vector3(30, 0, 30));
            var rejectedCrow = await SpawnCrow(new Vector3(-2f, 0f, 0f), 0f);
            MakeWall(new Vector3(0f, 1.5f, 0f), new Vector3(.2f, 3f, 8f));
            rejectedCrow.FlyAwayFrom(new Vector3(30, 0, 30));
            Require(rejectedCrow.RejectedBlockedPaths > 0, "Blocked ground node was not rejected by raycast.");
            Require(!rejectedCrow.TargetFromGroundNodes, "Crow kept a ground target behind a wall.");
            Done.Add("target raycast: rejected " + rejectedCrow.RejectedBlockedPaths + " blocked ground-node path(s)");

            await Cut();
            SetGroundGrid(8f, 1f);
            PlacePlayer(new Vector3(30, 0, 30));
            var gunCrow = await SpawnCrow(Vector3.zero, 0f);
            var scentGo = Track(new GameObject("Gunshot scent"));
            scentGo.transform.position = new Vector3(2f, 0, 0);
            var scent = scentGo.AddComponent<ScentManager.Scent>();
            scent.ScentKind = ScentManager.Scents.Gunfire;
            scent.Duration = 5f;
            ScentManager.cachedScents.Add(scent);
            bool fledGunshot = false, tookOffGunshot = false;
            using (var gunClip = new NpcClip(OutputRoot, "gunshot"))
            {
                float gunEnd = Time.time + 8f;
                int flyingFrames = 0;
                bool shotFlee = false;
                while (Time.time < gunEnd)
                {
                    fledGunshot |= gunCrow.LastGunshotFled && gunCrow.State != Crow.FlyState.Walking;
                    tookOffGunshot |= gunCrow.TakeoffEventSeen && gunCrow.State == Crow.FlyState.Flying;
                    if (tookOffGunshot) flyingFrames++;
                    string still = null;
                    if (!shotFlee && tookOffGunshot)
                    {
                        shotFlee = true;
                        still = "crow-gunshot";
                    }
                    bool flying = gunCrow.IsFlying;
                    CaptureCrow(gunClip, gunCrow, flying ? 1f : .62f, flying ? .45f : .24f, 145f,
                        CrowLabel(gunCrow, "Gunshot"), still);
                    if (tookOffGunshot && flyingFrames >= 16) break;
                    await Awaitable.NextFrameAsync();
                }
            }
            Require(fledGunshot, "Crow did not flee from gunshot scent.");
            Require(tookOffGunshot, "Gunshot flee did not take off.");
            Done.Add("gunshot: Gunfire scent triggered takeoff");

            await Cut();
            SetGroundGrid(8f, 1f);
            PlacePlayer(new Vector3(30, 0, 30));
            var hurtCrow = await SpawnCrow(Vector3.zero, 0f);
            using (var deathClip = new NpcClip(OutputRoot, "death"))
            {
                CaptureCrow(deathClip, hurtCrow, .62f, .24f, 145f,
                    CrowLabel(hurtCrow, "Idle"), "crow-before-death");
                hurtCrow.TakeDamage(.5f, GTHealth.DamageType.Bullet);
                Require(hurtCrow.LastDamageFled && hurtCrow.PainSoundPlayed, "Nonlethal damage did not play pain or flee.");
                bool tookOffHurt = false;
                float hurtEnd = Time.time + 8f;
                int frame = 0;
                bool shotHurt = false;
                while (Time.time < hurtEnd)
                {
                    if (hurtCrow.TakeoffEventSeen && hurtCrow.State == Crow.FlyState.Flying)
                    {
                        tookOffHurt = true;
                        break;
                    }
                    string still = null;
                    if (!shotHurt && frame == 3)
                    {
                        shotHurt = true;
                        still = "crow-damaged";
                    }
                    CaptureCrow(deathClip, hurtCrow, .8f, .35f, 145f,
                        CrowLabel(hurtCrow, "Damage flee"), still);
                    frame++;
                    await Awaitable.NextFrameAsync();
                }
                Require(tookOffHurt, "Damaged crow did not fly away.");
                for (int hold = 0; hold < 4; hold++)
                {
                    CaptureCrow(deathClip, hurtCrow, 1f, .45f, 145f, CrowLabel(hurtCrow, "Damage flee"));
                    await Awaitable.NextFrameAsync();
                }
                hurtCrow.TakeDamage(1f, GTHealth.DamageType.Bullet);
                Require(hurtCrow.IsDead, "Crow did not die from damage.");
                Require(hurtCrow.DeathSoundPlayed && hurtCrow.GibSoundPlayed && hurtCrow.SquawkSoundPlayed,
                    "Crow death sounds were not played.");
                Require(hurtCrow.CurrentClip == "ragdoll", "Crow death did not play ragdoll sequence.");
                float fallEnd = Time.time + 5f;
                bool grounded = false;
                bool shotRagdoll = false;
                while (Time.time < fallEnd)
                {
                    string still = null;
                    if (!shotRagdoll)
                    {
                        shotRagdoll = true;
                        still = "crow-ragdoll";
                    }
                    CaptureCrow(deathClip, hurtCrow, .68f, .3f, 145f,
                        CrowLabel(hurtCrow, "Ragdoll"), still);
                    if (hurtCrow.transform.position.y < .1f)
                    {
                        grounded = true;
                        break;
                    }
                    await Awaitable.NextFrameAsync();
                }
                Require(grounded, "Dead crow did not fall to the ground.");
            }
            Done.Add("damage/death: nonlethal fled, lethal played die/gib/squawk and fell to ground");

            await Cut();
            SetGroundGrid(8f, 1f);
            PlacePlayer(new Vector3(4f, 0f, 0f));
            var hopCrow = await SpawnCrow(Vector3.zero, 0f);
            SetMorale(hopCrow, 8);
            bool sawHopEvent = false, sawHop = false, hopFinished = false;
            using (var hopClip = new NpcClip(OutputRoot, "hop"))
            {
                float hopEnd = Time.time + 8f;
                int frame = 0;
                bool shotHop = false;
                while (Time.time < hopEnd)
                {
                    sawHopEvent |= hopCrow.HopEventSeen && hopCrow.HopSoundPlayed;
                    sawHop |= hopCrow.IsHopping;
                    string still = null;
                    if (sawHopEvent && !shotHop)
                    {
                        shotHop = true;
                        still = "crow-hop";
                    }
                    CaptureCrow(hopClip, hopCrow, .78f, .3f, 145f, CrowLabel(hopCrow, "Hop"), still);
                    frame++;
                    if (sawHopEvent && frame > 2 && !hopCrow.IsHopping && hopCrow.State == Crow.FlyState.Walking)
                    {
                        hopFinished = true;
                        break;
                    }
                    await Awaitable.NextFrameAsync();
                }
            }
            Require(sawHopEvent, "Crow did not play Hop event and sound near the player.");
            Require(sawHop, "Hop event did not launch the hop.");
            Require(hopFinished, "Crow did not finish its hop.");
            Require(hopCrow.transform.position.x < -.05f, "Crow hopped toward the player instead of away.");
            Done.Add("hop: AE_CROW_HOP launched away from close player and landed");

            await Cut();
            SetGroundGrid(8f, 1f);
            PlacePlayer(new Vector3(30, 0, 30));
            var spawnFly = await SpawnCrow(new Vector3(0f, 1f, 0f), 0f, 16);
            Require(spawnFly.State == Crow.FlyState.Flying, "SF_CROW_FLYING spawn did not start in flight.");
            Require(spawnFly.TargetFromGroundNodes, "SF_CROW_FLYING spawn did not pick a ground node.");
            Done.Add("spawn flag: SF_CROW_FLYING starts airborne toward a ground node");

            foreach (string species in new[] { "Pigeon", "Seagull" })
            {
                await Cut();
                SetGroundGrid(8f, 1f);
                PlacePlayer(new Vector3(30, 0, 30));
                string key = species.ToLowerInvariant();
                bool seagull = species == "Seagull";
                Type type = seagull ? typeof(Seagull) : typeof(Pigeon);
                var bird = await SpawnBird(type, Vector3.zero, 0f);
                VerifyMaterial(bird);
                Require(bird.ClassName == "npc_" + key, species + " ClassName is " + bird.ClassName + ".");
                Require(bird.State == Crow.FlyState.Walking, species + " did not start walking.");
                Require(await Until(() => bird.CurrentClip == "Idle01"), species + " did not start on Idle01.");
                float closeDistance = seagull ? 1f : .62f;
                float closeHeight = seagull ? .36f : .24f;
                using (var gallery = new NpcClip(OutputRoot, key + "-gallery"))
                for (int frame = 0; frame < 36; frame++)
                {
                    CaptureCrow(gallery, bird, closeDistance, closeHeight, 145f + frame * 1.4f,
                        species + "  /  Gallery  /  " + bird.State + "  /  " + bird.CurrentClip,
                        frame == 8 ? key + "-idle" : null);
                    await Awaitable.NextFrameAsync();
                }
                Done.Add(species + ": spawns as " + bird.ClassName + ", plays Idle01");
                bird.FlyTo(new Vector3(3f, 0f, 0f));
                bool birdTookOff = false;
                bool birdLanded = false;
                using (var flight = new NpcClip(OutputRoot, key + "-flight"))
                {
                    float flightEnd = Time.time + 15f;
                    int frame = 0;
                    bool shotLanding = false;
                    while (Time.time < flightEnd)
                    {
                        if (bird.TakeoffEventSeen && bird.State == Crow.FlyState.Flying)
                            birdTookOff = true;
                        if (birdTookOff && bird.State == Crow.FlyState.Walking && bird.CurrentClip == "Idle01" && frame > 6)
                        {
                            birdLanded = true;
                            break;
                        }
                        bool flying = bird.IsFlying;
                        float distance = flying ? (seagull ? 1.6f : 1.1f) : closeDistance;
                        float height = flying ? (seagull ? .7f : .5f) : closeHeight;
                        string still = null;
                        if (frame == 0) still = key + "-takeoff";
                        else if (frame == 12) still = key + "-flight";
                        else if (bird.State == Crow.FlyState.Landing && !shotLanding)
                        {
                            shotLanding = true;
                            still = key + "-landing";
                        }
                        CaptureCrow(flight, bird, distance, height, 145f,
                            species + "  /  Flight  /  " + bird.State + "  /  " + bird.CurrentClip, still);
                        frame++;
                        await Awaitable.NextFrameAsync();
                    }
                }
                Require(birdTookOff, species + " did not take off.");
                Require(birdLanded, species + " did not land.");
                Require(Vector3.Distance(bird.transform.position, new Vector3(3f, 0f, 0f)) < .25f,
                    species + " landed away from its target: " + bird.transform.position);
                Require(bird.CurrentClip == "Idle01", species + " did not return to idle after landing.");
                Done.Add(species + ": flies to a ground node and lands");
            }

            Require(runtimeFailure == null, "Unity logged an error: " + runtimeFailure);
            var summary = new StringBuilder("PASS\n");
            foreach (string line in Done) summary.Append(line).Append('\n');
            File.WriteAllText(Path.Combine(OutputRoot, "result.txt"), summary.ToString());
            exit = 0;
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            try
            {
                var fail = new StringBuilder("FAIL\n" + failure + "\n");
                foreach (string line in Done) fail.Append("done: ").Append(line).Append('\n');
                File.WriteAllText(Path.Combine(OutputRoot, "result.txt"), fail.ToString());
            }
            catch { }
        }
        finally
        {
            Application.logMessageReceived -= Watch;
            EditorApplication.Exit(exit);
        }
    }

    static async Task Cut()
    {
        ClearOwned();
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
    }
}
