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
using GPhys.Types.Choreo;
using GPhys.Types.Objects;
using GPhys.Types.Studio;
using GorillaLocomotion;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class MonkFixture
{
    private const string Key = "GPhys.TestMonk";
    private const string Output = "MonkOutput";
    private static string OutputRoot => Path.GetFullPath(Output);
    private static readonly List<string> Done = new List<string>();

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
        string monk = Path.Combine(AssetsRoot, "NPCs/Monk");
        Require(File.Exists(Path.Combine(monk, "Faces", "MonkFace.bytes")), "Missing MonkFace.bytes.");
        Require(File.Exists(Path.Combine(monk, "MonkAnims.bytes")), "Missing MonkAnims.bytes.");
        Require(Directory.GetFiles(Path.Combine(monk, "Textures"), "*.png").Length == 7, "Expected 7 monk textures.");
        Require(Directory.GetFiles(Path.Combine(monk, "Audio"), "*.wav").Length == 8, "Expected 8 monk audio clips.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Choreo", "SourceScenes.bytes")), "Missing the scene bank.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "ResponseRules.bytes")), "Missing ResponseRules.bytes.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "Props", "cit_prop_w_annabelle.bytes")), "Missing the Annabelle prop.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "Props", "cit_prop_w_annabelle_gun.png")), "Missing the Annabelle prop texture.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Choreo", "Citizen", "dark_eyeball_l.mat")), "Missing the eye material template.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.mat")), "Missing the body material template.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.shadergraph")), "Missing the body shader graph.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "MinistriderRealtimeLighting.hlsl")), "Missing the body shader custom function.");
        Require(Directory.GetFiles(Path.Combine(AssetsRoot, "Choreo", "Voice"), "*.wav").Length >= 80,
            "The monk voice lines were not copied into the fixture.");
    }

    static string[] BundleAssetPaths()
    {
        string data = Application.dataPath.Replace('\\', '/');
        var paths = new List<string>();
        void Add(string directory, string[] extensions)
        {
            string full = Path.Combine(Application.dataPath, directory);
            if (!Directory.Exists(full)) return;
            foreach (string file in Directory.GetFiles(full, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (extensions.Length > 0 && !extensions.Contains(ext)) continue;
                paths.Add("Assets/" + file.Replace('\\', '/').Substring(data.Length + 1));
            }
        }
        Add("BundledAssets/GPhys/NPCs/Monk", Array.Empty<string>());
        Add("BundledAssets/GPhys/NPCs/Citizen/Props", Array.Empty<string>());
        Add("BundledAssets/GPhys/Choreo/Voice", new[] { ".wav" });
        foreach (string rel in new[]
                 {
                     "Assets/BundledAssets/GPhys/NPCs/Citizen/ResponseRules.bytes",
                     "Assets/BundledAssets/GPhys/Choreo/SourceScenes.bytes",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l.mat",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l.asset",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l_basetexture.asset",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l_iris.asset",
                     "Assets/BundledAssets/GPhys/Shaders/Eyes.shadergraph",
                     "Assets/BundledAssets/GPhys/Shaders/Eyes.hlsl",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.mat",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.shadergraph",
                     "Assets/BundledAssets/GPhys/Models/hunter/MinistriderRealtimeLighting.hlsl"
                 })
            paths.Add(rel);
        return paths.Distinct().OrderBy(path => path, StringComparer.Ordinal).ToArray();
    }

    static void BuildFixtureBundle()
    {
        string[] assets = BundleAssetPaths();
        Require(assets.Length > 80, "Only " + assets.Length + " monk assets were found to pack.");
        foreach (string asset in assets)
            Require(File.Exists(Path.GetFullPath(asset)), "Bundle asset does not exist: " + asset);
        var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "Could not pack the monk gphys bundle.");
    }

    static Transform playerRoot, playerHead;
    static GorillaTagger tagger;
    static AssetBundle bundle;
    static NavMeshData navMesh;
    static readonly Dictionary<StudioFace, HashSet<int>> PhonemeDescCache = new Dictionary<StudioFace, HashSet<int>>();
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly MethodInfo SetStateMethod = typeof(GActor).GetMethod("SetState", Private);
    static readonly MethodInfo ThinkMethod = typeof(GPlayerCompanion).GetMethod("Think", Private);
    static readonly FieldInfo WeaponField = typeof(GPlayerCompanion).GetField("weapon", Private);
    static readonly List<GameObject> Owned = new List<GameObject>();
    static readonly List<Monk> Thinkers = new List<Monk>();
    static int ThinkCounter;

    static Collider MakePlayer()
    {
        var root = new GameObject("Fixture player");
        playerRoot = root.transform;
        playerRoot.position = new Vector3(0, 0, 10);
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

    static void PlacePlayer(Vector3 position, float yaw)
    {
        playerRoot.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        GorillaLocomotion.GTPlayer.Instance.RigidbodyVelocity = Vector3.zero;
    }

    static void SetUpScene()
    {
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Fixture floor";
        floor.transform.position = new Vector3(0, -.15f, 4f);
        floor.transform.localScale = new Vector3(90f, .3f, 90f);
        floor.GetComponent<Renderer>().material.color = new Color(.34f, .35f, .33f);
        var platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
        platform.name = "Fixture platform";
        platform.transform.position = new Vector3(0, .55f, 0);
        platform.transform.localScale = new Vector3(2f, 1.1f, 2f);
        platform.GetComponent<Renderer>().material.color = new Color(.25f, .26f, .28f);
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
        var sources = new List<NavMeshBuildSource>
        {
            new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box, size = floor.transform.localScale,
                transform = Matrix4x4.TRS(floor.transform.position, floor.transform.rotation, Vector3.one)
            },
            new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box, size = platform.transform.localScale,
                transform = Matrix4x4.TRS(platform.transform.position, platform.transform.rotation, Vector3.one)
            }
        };
        navMesh = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
            new Bounds(new Vector3(0, 1.5f, 4f), new Vector3(90f, 8f, 90f)), Vector3.zero, Quaternion.identity);
        Require(navMesh != null, "Could not build the fixture NavMesh.");
        NavMesh.AddNavMeshData(navMesh);
    }

    static HashSet<int> PhonemeDescs(StudioFace face)
    {
        if (PhonemeDescCache.TryGetValue(face, out var cached)) return cached;
        var shapeDescs = new HashSet<int>();
        foreach (var meshData in face.Meshes)
        {
            var mesh = meshData.mesh;
            if (!mesh) continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string shape = mesh.GetBlendShapeName(i);
                if (shape.StartsWith("V44:", StringComparison.Ordinal) && int.TryParse(shape.Split(':')[1], out int desc)) shapeDescs.Add(desc);
            }
        }
        var driven = new HashSet<int>();
        var controllers = new float[SourceTables.Controllers.Length];
        var descs = new float[SourceTables.Descs.Length];
        foreach (int index in SourceTables.Keys)
        {
            Array.Clear(controllers, 0, controllers.Length);
            controllers[index] = 1f;
            face.Flex.Run(controllers, descs);
            for (int d = 0; d < descs.Length; d++)
                if (descs[d] > .01f && shapeDescs.Contains(d)) driven.Add(d);
        }
        PhonemeDescCache[face] = driven;
        return driven;
    }

    static Dictionary<int, float> MouthWeights(StudioRig rig, HashSet<int> onlyDescs)
    {
        var map = new Dictionary<int, float>();
        foreach (var renderer in rig.Renderers)
        {
            var mesh = renderer ? renderer.sharedMesh : null;
            if (!mesh) continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string shape = mesh.GetBlendShapeName(i);
                if (!shape.StartsWith("V44:", StringComparison.Ordinal)) continue;
                string[] parts = shape.Split(':');
                if (parts.Length < 2 || !int.TryParse(parts[1], out int desc) || !onlyDescs.Contains(desc)) continue;
                float weight = renderer.GetBlendShapeWeight(i) / 100f;
                if (!map.TryGetValue(desc, out float existing) || weight > existing) map[desc] = weight;
            }
        }
        return map;
    }

    static float MouthDelta(StudioRig rig, HashSet<int> onlyDescs, Dictionary<int, float> baseline)
    {
        var current = MouthWeights(rig, onlyDescs);
        float delta = 0f;
        foreach (int desc in onlyDescs)
        {
            float now = current.TryGetValue(desc, out float w) ? w : 0f;
            float then = baseline.TryGetValue(desc, out float b) ? b : 0f;
            delta = Mathf.Max(delta, Mathf.Abs(now - then));
        }
        return delta;
    }

    static float MaxBlendWeight(StudioRig rig)
    {
        float max = 0f;
        foreach (var renderer in rig.Renderers)
        {
            var mesh = renderer ? renderer.sharedMesh : null;
            if (!mesh) continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
                max = Mathf.Max(max, renderer.GetBlendShapeWeight(i) / 100f);
        }
        return max;
    }

    static float MaxSceneWeight(FlexLipSync lip)
    {
        float max = 0f;
        for (int i = 0; i < lip.SceneWeights.Length; i++) max = Mathf.Max(max, Mathf.Abs(lip.SceneWeights[i]));
        return max;
    }

    static void ForceState(GActor actor, GActor.NpcState state) => SetStateMethod.Invoke(actor, new object[] { state });

    static void TickThinkers()
    {
        if (Thinkers.Count == 0) return;
        ThinkCounter++;
        if (ThinkCounter % 2 != 0) return;
        foreach (var monk in Thinkers)
        {
            if (!monk || monk.IsDead || !monk.gameObject.activeInHierarchy || monk.Body == null) continue;
            try { ThinkMethod.Invoke(monk, null); }
            catch (TargetInvocationException e) { throw new FixtureFailure("Think failed: " + e.InnerException); }
        }
    }

    static GameObject Track(GameObject go)
    {
        Owned.Add(go);
        return go;
    }

    static void ClearOwned()
    {
        foreach (var go in Owned) if (go) Object.Destroy(go);
        Owned.Clear();
        Thinkers.Clear();
        Plugin.Instance.createdObjects.Clear();
        Plugin.Instance.LastDroppedWeapon = null;
        ShootLibrary.Instance.Shots.Clear();
        AllySpeechManager.Reset();
        AllySpeechManager.NoTalkDelay = false;
        TalkMonster.RoomVoiceReady = 0f;
        TimedSemaphore.Friendlies.Release();
        if (HEVSuit.Instance) HEVSuit.Instance.currentSquad = null;
        Squad.AllSquads.Clear();
        if (GTHealth.Instance)
        {
            GTHealth.Instance.maxHealth = 100f;
            GTHealth.Instance.currentHealth = 100f;
        }
    }

    static async Task Cut()
    {
        ClearOwned();
        PlacePlayer(new Vector3(10, 0, 10), 0f);
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
    }

    static async Task<Monk> SpawnMonk(Vector3 position, float yaw)
    {
        var go = Track(new GameObject("Monk fixture"));
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var monk = go.AddComponent<Monk>();
        Thinkers.Add(monk);
        for (int i = 0; i < 30 && (!monk || monk.Body == null); i++) await Awaitable.NextFrameAsync();
        Require(monk && monk.Body != null && monk.Body.Rig != null, "Monk built no body.");
        VerifyBodyMaterial(monk.Body, "Monk");
        return monk;
    }

    static void VerifyBodyMaterial(StudioActor body, string label)
    {
        var face = body.Rig.Face;
        Require(StudioFace.BodyShaderName == "Shader Graphs/ministrider_shader",
            "Body shader constant is " + StudioFace.BodyShaderName + ".");
        Require(body.Rig.Renderers.Length == face.Meshes.Length, label + " renderer count does not match its meshes.");
        for (int i = 0; i < face.Meshes.Length; i++)
        {
            if (face.Meshes[i].eye != null) continue;
            var mat = body.Rig.Renderers[i] ? body.Rig.Renderers[i].sharedMaterial : null;
            Require(mat && mat.shader && mat.shader.name == StudioFace.BodyShaderName,
                label + " body mesh " + face.Meshes[i].material + " does not use " + StudioFace.BodyShaderName + ".");
        }
    }

    static GNPC SpawnEnemy(Vector3 position, float yaw = 0f, float health = 500f, string name = "Enemy dummy")
    {
        var go = Track(new GameObject(name));
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var col = go.AddComponent<CapsuleCollider>();
        col.center = Vector3.up * .9f;
        col.height = 1.8f;
        col.radius = .32f;
        var npc = go.AddComponent<GNPC>();
        npc.maxHealth = health;
        npc.SetHealth(health);
        npc.IsDangerous = true;
        var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        visual.name = "Enemy visual";
        visual.transform.SetParent(go.transform, false);
        visual.transform.localPosition = Vector3.up * .9f;
        visual.transform.localScale = new Vector3(.64f, .9f, .64f);
        var visualCollider = visual.GetComponent<Collider>();
        if (visualCollider) { visualCollider.enabled = false; Object.Destroy(visualCollider); }
        var shader = Shader.Find("Sprites/Default");
        if (shader)
        {
            var material = new Material(shader);
            material.SetColor("_Color", new Color(.62f, .14f, .12f, 1f));
            visual.GetComponent<Renderer>().sharedMaterial = material;
        }
        return npc;
    }

    static object WeaponValue(Monk monk, string name)
    {
        var weapon = WeaponField.GetValue(monk);
        return weapon == null ? null : weapon.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(weapon);
    }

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
            ChoreoAssets.Install(bundle);
            ResponseSystem.Reset();
            AllySpeechManager.Reset();

            var face = StudioAssets.Face("MonkFace");
            Require(face != null, "MonkFace did not load from the bundle.");
            Require(face.Key == "monk", "MonkFace has key " + face.Key + ", expected monk.");
            Require(!face.Female, "MonkFace is marked female.");
            Require(face.Bones.Length == 56, "MonkFace has " + face.Bones.Length + " bones, expected 56.");
            Require(face.Meshes.Length == 5, "MonkFace has " + face.Meshes.Length + " meshes, expected 5.");
            Require(face.Flex != null && face.Flex.Rules.Length == 63, "MonkFace has " + (face.Flex?.Rules.Length ?? 0) + " flex rules, expected 63.");
            Require(face.Flex.Lids.Length >= 4, "MonkFace has " + face.Flex.Lids.Length + " eyelid rules, expected at least 4.");
            int shapes = 0, eyeMeshes = 0;
            foreach (var meshData in face.Meshes)
            {
                Require(meshData.mesh && meshData.mesh.vertexCount > 0, "MonkFace mesh " + meshData.material + " is empty.");
                Require(StudioAssets.Texture(meshData.texture) != null, "Missing monk texture " + meshData.texture + ".");
                shapes += meshData.mesh.blendShapeCount;
                if (meshData.eye != null)
                {
                    eyeMeshes++;
                    Require(StudioAssets.Texture(meshData.eye.iris) != null, "Missing monk iris texture " + meshData.eye.iris + ".");
                }
            }
            Require(shapes > 0, "MonkFace has no blend shapes.");
            Require(eyeMeshes == 2, "MonkFace has " + eyeMeshes + " eye meshes, expected 2.");
            foreach (string tex in new[] { "monk_humans_male_mouth", "monk_monk_eyeball_l", "monk_monk_eyeball_r",
                         "monk_monk_grigori_head", "monk_monk_monk_sheet", "monk_monk_pupil_l", "monk_monk_pupil_r" })
                Require(bundle.LoadAsset<Texture2D>(tex) != null, "Missing bundled texture " + tex + ".");
            Done.Add("face: 56 bones, 5 meshes, 63 flex rules, " + shapes + " blend shapes, " + face.Flex.Lids.Length + " lids");

            var mouthDescs = PhonemeDescs(face);
            var controllers = new float[SourceTables.Controllers.Length];
            var descs = new float[SourceTables.Descs.Length];
            var unbound = new List<string>();
            int bound = 0;
            foreach (int index in SourceTables.Keys)
            {
                Array.Clear(controllers, 0, controllers.Length);
                controllers[index] = 1f;
                face.Flex.Run(controllers, descs);
                bool drives = false;
                for (int d = 0; d < descs.Length; d++)
                    if (descs[d] > .01f && mouthDescs.Contains(d)) { drives = true; break; }
                if (drives) bound++;
                else unbound.Add(SourceTables.Controllers[index].Name);
            }
            Require(bound >= SourceTables.Keys.Length - 2,
                "Only " + bound + "/" + SourceTables.Keys.Length + " phoneme controllers drive monk shapes; unbound: " + string.Join(",", unbound));
            Done.Add("phonemes: " + bound + "/" + SourceTables.Keys.Length + " controllers drive " + mouthDescs.Count + " mouth descs");

            var library = StudioAssets.Library("MonkAnims");
            Require(library != null, "MonkAnims did not load from the bundle.");
            Require(library.Bones.Length == 56, "MonkAnims has " + library.Bones.Length + " bones, expected 56.");
            Require(library.Sequences.Length == 558, "MonkAnims has " + library.Sequences.Length + " sequences, expected 558.");
            foreach (string pose in new[] { "move_yaw", "aim_yaw", "aim_pitch", "body_yaw", "spine_yaw", "neck_trans", "head_yaw", "head_pitch", "head_roll" })
                Require(library.LookupPoseParameter(pose) >= 0, "MonkAnims lacks pose parameter " + pose + ".");
            foreach (string activity in new[] { "ACT_IDLE", "ACT_IDLE_ANGRY", "ACT_IDLE_ANGRY_SMG1", "ACT_WALK", "ACT_RUN",
                         "ACT_WALK_AIM_RIFLE", "ACT_RUN_AIM_RIFLE", "ACT_RANGE_ATTACK_SHOTGUN", "ACT_GESTURE_RELOAD_SMG1",
                         "ACT_RELOAD_SMG1", "ACT_MELEE_ATTACK", "ACT_MELEE_ATTACK_SWING" })
                Require(library.HasActivity(activity), "MonkAnims lacks " + activity + ".");
            Done.Add("anims: 56 bones, " + library.Sequences.Length + " sequences, " + library.PoseParams.Length + " pose params");

            foreach (string clipName in new[] { "monk_tile1", "monk_tile2", "monk_tile3", "monk_tile4",
                         "monk_shotgun_fire", "monk_shotgun_reload1", "monk_shotgun_reload2", "monk_shotgun_reload3" })
            {
                var clip = bundle.LoadAsset<AudioClip>(clipName);
                Require(clip && clip.length > 0f, "Missing or empty bundled audio " + clipName + ".");
            }
            Done.Add("audio: 8 footstep and Annabelle clips");

            var bank = ChoreoAssets.Bank;
            Require(bank != null, "No scene bank.");
            foreach (string scene in new[] { "scenes/Expressions/CitizenIdle.vcd", "scenes/Expressions/CitizenAlert_loop.vcd", "scenes/Expressions/CitizenCombat_loop.vcd" })
                Require(bank.SubScene(scene) != null, "Scene bank lacks " + scene + ".");
            AudioClip laughClip = null;
            Require(bank.Resolve("ravenholm.madlaugh01", false, out laughClip, out _) && laughClip && laughClip.length > .1f,
                "The madlaugh voice line did not resolve from the bank.");
            AudioClip deathClip = null;
            Require(bank.Resolve("ravenholm.monk_death07", false, out deathClip, out _) && deathClip && deathClip.length > .1f,
                "The monk death voice line did not resolve from the bank.");
            string voiceKey = null;
            AudioClip voiceClip = null;
            SentenceData voiceData = null;
            foreach (string candidate in new[] { "ravenholm.monk_rant01", "ravenholm.monk_kill01", "ravenholm.engage01",
                         "ravenholm.monk_helpme01", "ravenholm.monk_coverme01" })
            {
                if (bank.Resolve(candidate, false, out var clip, out var data) && clip && data != null && data.Phones.Length > 8 && clip.length > .5f)
                {
                    voiceKey = candidate; voiceClip = clip; voiceData = data;
                    break;
                }
            }
            Require(voiceKey != null, "No monk voice line with baked phonemes resolved from the bank.");
            Done.Add("voice: " + voiceKey + " " + voiceClip.length.ToString("0.00") + "s, " + voiceData.Phones.Length + " phonemes; madlaugh and death resolve");

            SetUpScene();
            Time.captureFramerate = 20;
            PlacePlayer(new Vector3(10, 0, 10), 0f);
            var monk = await SpawnMonk(new Vector3(10, 0, 0), 180f);
            Require(monk.ClassName == "npc_monk", "Monk ClassName is " + monk.ClassName + ".");
            Require(monk.FaceName == "MonkFace" && monk.LibraryName == "MonkAnims", "Monk face or library name is wrong.");
            Require(monk.MaxHealth == 100f && monk.Health == 100f, "Monk health is " + monk.Health + "/" + monk.MaxHealth + ", expected 100.");
            var rig = monk.Body.Rig;
            Require(rig.Face == face, "Monk's rig did not use MonkFace.");
            Require(rig.Bones.Length == 56, "Monk's rig has " + rig.Bones.Length + " bones.");
            Require(rig.Renderers.Length == 5, "Monk's rig has " + rig.Renderers.Length + " renderers.");
            foreach (var renderer in rig.Renderers)
            {
                Require(renderer && renderer.sharedMesh, "Monk has an empty skinned mesh.");
                Require(renderer.sharedMesh.boneWeights.Length == renderer.sharedMesh.vertexCount && renderer.bones.Length == face.Bones.Length,
                    "Monk mesh is not skinned to the face skeleton.");
            }
            foreach (string actorName in new[] { "Actor1", "Grigori", "npc_monk" })
                Require(monk.Body.Bindings.actors != null && monk.Body.Bindings.actors.Any(a => a != null && a.name == actorName && a.target == monk.transform),
                    "Monk did not bind " + actorName + ".");
            Require(monk.HasWeapon, "Monk has no weapon.");
            Require(WeaponValue(monk, "Kind")?.ToString() == "Annabelle", "Monk weapon is " + WeaponValue(monk, "Kind") + ", expected Annabelle.");
            Require((int)WeaponValue(monk, "MaxClip") == 2 && (int)WeaponValue(monk, "Clip") == 2, "Annabelle clip is not 2 shells.");
            var weaponModel = WeaponValue(monk, "Model") as GameObject;
            var hand = rig.Bone("ValveBiped.Bip01_R_Hand");
            Require(weaponModel != null && hand && weaponModel.transform.IsChildOf(hand), "Annabelle model was not attached to the right hand.");
            var muzzle = WeaponValue(monk, "Muzzle") as Transform;
            Require(muzzle != null, "Annabelle muzzle was not resolved.");
            var annabelle = StudioAssets.Face("cit_prop_w_annabelle");
            Require(annabelle != null && annabelle.Meshes.Length > 0 && annabelle.Meshes.All(part => StudioAssets.Texture(part.texture) != null),
                "The Annabelle prop did not load from the bundle.");
            Require(annabelle.Attachments != null && annabelle.Attachments.Any(a => a.name == "1"), "The Annabelle prop lacks its muzzle attachment.");
            Done.Add("spawn: body built, actors bound, Annabelle attached, muzzle resolved");

            async Task<(float scene, float shape)> CheckExpression(GActor.NpcState state, string label)
            {
                ForceState(monk, state);
                await Awaitable.NextFrameAsync();
                Require(monk.Body.Expression.Playing, label + " expression scene did not start.");
                Require(monk.Body.Expression.Duration > 0f, label + " expression scene has no duration.");
                float maxScene = 0f, maxShape = 0f;
                for (int frame = 0; frame < 60; frame++)
                {
                    await Awaitable.NextFrameAsync();
                    maxScene = Mathf.Max(maxScene, MaxSceneWeight(monk.Body.Lip));
                    maxShape = Mathf.Max(maxShape, MaxBlendWeight(rig));
                    if (maxScene > .01f && maxShape > .005f) break;
                }
                Require(maxScene > .01f, label + " expression scene never produced flex weights.");
                Require(maxShape > .005f, label + " expression scene never moved a blend shape.");
                return (maxScene, maxShape);
            }
            var alert = await CheckExpression(GActor.NpcState.Alert, "Alert");
            var combat = await CheckExpression(GActor.NpcState.Combat, "Combat");
            ForceState(monk, GActor.NpcState.Idle);
            await Awaitable.NextFrameAsync();
            Require(monk.Body.Expression.Playing, "Idle expression scene did not start.");
            Done.Add("expressions: Alert scene " + alert.scene.ToString("0.00") + "/" + alert.shape.ToString("0.00") +
                ", Combat scene " + combat.scene.ToString("0.00") + "/" + combat.shape.ToString("0.00") + ", Idle playing");

            monk.Body.ClearExpression();
            for (int frame = 0; frame < 60; frame++) await Awaitable.NextFrameAsync();
            var lip = monk.Body.Lip;
            var voice = monk.Body.Voice;
            var baseline = MouthWeights(rig, mouthDescs);
            lip.Play(voiceClip, voiceData);
            Require(voice.clip == voiceClip, "Monk's voice source did not take the clip.");
            int movingFrames = 0;
            float maxDelta = 0f, startReal = Time.realtimeSinceStartup;
            for (int frame = 0; frame < 5000 && Time.realtimeSinceStartup - startReal < 8f; frame++)
            {
                await Awaitable.NextFrameAsync();
                float delta = MouthDelta(rig, mouthDescs, baseline);
                maxDelta = Mathf.Max(maxDelta, delta);
                if (voice.isPlaying && delta > .05f) movingFrames++;
                if (movingFrames >= 3) break;
            }
            Require(maxDelta > .05f && movingFrames >= 2, "Monk lip sync did not move the mouth (max " + maxDelta.ToString("0.000") +
                ", moving " + movingFrames + ").");
            monk.Body.StopSpeaking();
            Done.Add("lipsync: " + voiceKey + ", " + movingFrames + " moving frames, max delta " + maxDelta.ToString("0.00"));

            using (var clip = new NpcClip(OutputRoot, "lipsync"))
            {
                File.Copy(Path.Combine(AssetsRoot, "Choreo", "Voice", voiceClip.name + ".wav"),
                    Path.Combine(OutputRoot, "lipsync", "voice.wav"), true);
                int count = Mathf.CeilToInt(voiceClip.length * 20);
                int active = 0;
                lip.enabled = false;
                try
                {
                    for (int frame = 0; frame < count; frame++)
                    {
                        await Awaitable.NextFrameAsync();
                        float time = frame / 20f;
                        lip.Apply(voiceData, time, voiceClip.length, .05f);
                        if (MouthDelta(rig, mouthDescs, baseline) > .05f) active++;
                        var focus = rig.Head.position + new Vector3(0, .03f, -.06f);
                        bool still = frame == 0 || frame == count / 3 || frame == count * 2 / 3;
                        clip.Capture(focus + new Vector3(.03f, .02f, -.36f), focus,
                            $"Grigori  /  {time:0.00} s", still ? $"grigori-speech-{frame:D3}" : null);
                    }
                }
                finally { lip.enabled = true; }
                Require(active >= count / 10, $"Only {active}/{count} speech frames moved the mouth.");
                Done.Add($"full line: {active}/{count} frames with mouth movement");
            }

            monk.Body.ClearExpression();
            for (int frame = 0; frame < 60; frame++) await Awaitable.NextFrameAsync();
            AllySpeechManager.Reset();
            AllySpeechManager.NoTalkDelay = true;
            monk.Body.StopSpeaking();
            Require(monk.Speak(Concepts.Idle, null, playerRoot), "Monk refused the idle speech hook.");
            Require(monk.Expresser.LastConcept == Concepts.Idle && monk.Expresser.LastDuration > 0f,
                "Monk did not speak TLK_IDLE (concept " + (monk.Expresser.LastConcept ?? "none") + ").");
            Require(monk.Body.Voice.clip != null, "Monk idle speech did not start a voice clip.");
            float idleDuration = monk.Expresser.LastDuration;
            monk.Body.StopSpeaking();
            float laughDuration = monk.Laugh();
            Require(laughDuration > .1f && monk.Body.Voice.clip != null, "Monk Laugh did not play a voice clip.");
            monk.Body.StopSpeaking();
            float rantDuration = monk.Rant();
            Require(rantDuration > 0f && monk.Body.Speech.Playing, "Monk Rant did not play a ravenholm scene.");
            monk.Body.StopSpeaking();
            AllySpeechManager.NoTalkDelay = false;
            Done.Add("voice hooks: TLK_IDLE " + idleDuration.ToString("0.00") + "s, Laugh " +
                laughDuration.ToString("0.00") + "s, Rant " + rantDuration.ToString("0.00") + "s");

            await Cut();
            PlacePlayer(new Vector3(10, 0, 2.5f), 180f);
            var guard = await SpawnMonk(new Vector3(10, 0, 0), 0f);
            Vector3 post = guard.transform.position;
            guard.CommanderUse();
            guard.HandleFindSquad();
            guard.FollowCommand("follow", null);
            guard.FollowCommand("goto", new[] { "10", "0", "6" });
            if (playerRoot && HEVSuit.Instance)
            {
                var squad = Squad.CreateSquad(Squad.SquadType.HostedByPlayer, new Squad.Member(playerRoot, HEVSuit.Instance));
                HEVSuit.Instance.currentSquad = squad;
                guard.JoinSquad(squad);
            }
            Require(!guard.InPlayerSquad, "Monk joined the player squad.");
            Require(guard.currentSquad == null || guard.currentSquad.Type != Squad.SquadType.HostedByPlayer,
                "Monk accepted a player hosted squad.");
            guard.SetPerch(post);
            guard.HoldPosition(post);
            using (var gallery = new NpcClip(OutputRoot, "gallery"))
            for (int frame = 0; frame < 50; frame++)
            {
                PlacePlayer(new Vector3(10, 0, Mathf.Lerp(2.5f, 6f, frame / 49f)), 180f);
                await Awaitable.NextFrameAsync();
                TickThinkers();
                gallery.Capture(post + new Vector3(Mathf.Lerp(-1f, 1f, frame / 49f), 1.25f, 1.9f),
                    post + Vector3.up * .98f, "Father Grigori  /  Hold position", frame == 20 ? "grigori-idle" : null);
            }
            Require(Vector3.Distance(guard.transform.position, post) < .25f,
                "Monk left his perch while the player moved (" + Vector3.Distance(guard.transform.position, post).ToString("0.00") + " m).");
            Require(!guard.InPlayerSquad, "Monk joined the squad later.");
            Done.Add("hold: refused squad and follow commands, stayed at post while player moved");

            await Cut();
            PlacePlayer(new Vector3(10, 0, 10), 0f);
            var walker = await SpawnMonk(new Vector3(10, 0, 0), 90f);
            walker.SetPatrol(new Vector3(12.4f, 0, 0), new Vector3(10f, 0, 0));
            Vector3 patrolStart = walker.transform.position;
            float moved = 0f;
            bool sawWalk = false;
            using (var patrol = new NpcClip(OutputRoot, "patrol"))
            for (int frame = 0; frame < 110; frame++)
            {
                await Awaitable.NextFrameAsync();
                TickThinkers();
                patrol.Capture(new Vector3(11.2f, 1.25f, -2.25f), new Vector3(11.2f, .98f, 0),
                    $"Patrol  /  {walker.Activity}", frame == 25 ? "grigori-patrol" : null);
                moved = Mathf.Max(moved, Vector3.Distance(patrolStart, walker.transform.position));
                if (walker.Activity != null && walker.Activity.StartsWith("ACT_WALK", StringComparison.Ordinal)) sawWalk = true;
            }
            Require(walker.PatrolCount == 2, "Monk patrol point count is " + walker.PatrolCount + ".");
            Require(moved > .5f, "Monk patrol did not move (" + moved.ToString("0.00") + " m).");
            Require(sawWalk, "Monk patrol never used ACT_WALK.");
            Done.Add("patrol: moved " + moved.ToString("0.00") + " m with ACT_WALK, " + walker.PatrolCount + " waypoints");

            await Cut();
            PlacePlayer(new Vector3(0, 0, 10), 0f);
            var gunner = await SpawnMonk(new Vector3(0, 1.1f, 0), 90f);
            Require(gunner.transform.position.y > .9f, "Monk did not stay on the perch platform (y " + gunner.transform.position.y.ToString("0.00") + ").");
            var enemy = SpawnEnemy(new Vector3(3.0f, 0, .5f), 180f, 500f, "Enemy zombie");
            ShootLibrary.Instance.Shots.Clear();
            int shots = 0, attackFrames = 0, reloadFrames = 0;
            bool wrongType = false, sawAttack = false, sawReload = false;
            var headshots = new List<bool>();
            float minPitch = 0f, maxPitch = 0f, maxAim = 0f, maxOffset = 0f;
            float muzzleHeight = float.NaN, targetHeight = float.NaN;
            var muzzleProperty = typeof(GPlayerCompanion).GetProperty("MuzzlePosition", Private | BindingFlags.Instance);
            var reload = library.Sequences[library.LookupSequence("reload_smg1")];
            int aimLayer = library.LookupSequence("layer_Aim_all");
            Require(aimLayer >= 0 && library.Sequences[aimLayer].anims.Length > 0 &&
                reload.autoLayers.Length == 2 && reload.autoLayers.All(layer => layer.sequence == aimLayer),
                "Grigori's reload did not resolve the shared aim layer.");
            var reloadRig = gunner.Body.Rig;
            var leftHand = reloadRig.Bone("ValveBiped.Bip01_L_Hand");
            var rightHand = reloadRig.Bone("ValveBiped.Bip01_R_Hand");
            Require(leftHand && rightHand, "Missing hand bones on the perch model.");
            float widestGrip = 0;
            bool reachedReloadEnd = false;
            using (var perch = new NpcClip(OutputRoot, "combat"))
            for (int frame = 0; frame < 260; frame++)
            {
                PlacePlayer(new Vector3(0, 0, 10f + frame * .02f), 0f);
                await Awaitable.NextFrameAsync();
                TickThinkers();
                string still = frame == 18 ? "grigori-perch" : null;
                if (gunner.Activity == "ACT_RELOAD_SMG1" && !reachedReloadEnd)
                {
                    if (reloadFrames == 12 || reloadFrames == 40 || reloadFrames == 68)
                        still = $"grigori-reload-{reloadFrames:D2}";
                }
                perch.Capture(new Vector3(1.5f, 2.05f, -2.65f), new Vector3(1.3f, 1.5f, 0),
                    $"Perch  /  {gunner.Activity}", still);
                var mine = ShootLibrary.Instance.Shots.Where(s => s.owner == gunner.transform).ToList();
                if (mine.Count > shots)
                {
                    shots = mine.Count;
                    headshots.Add(gunner.LastShotWasHeadshot);
                }
                if (mine.Any(s => s.type != BulletType.Rifle)) wrongType = true;
                if (gunner.Activity == "ACT_RANGE_ATTACK_SHOTGUN") { attackFrames++; sawAttack = true; }
                if (gunner.Activity == "ACT_RELOAD_SMG1")
                {
                    var anim = gunner.Body.Animator;
                    Require(anim.Sequence == anim.LookupSequence("reload_smg1") && anim.Current.weights.All(w => w > 0),
                        "Expected Grigori's full-body reload, got " + anim.Current.name);
                    float grip = Vector3.Distance(leftHand.position, rightHand.position);
                    widestGrip = Mathf.Max(widestGrip, grip);
                    Require(grip < 1f, $"Arms spread into a bind pose at frame {frame}, hand separation {grip:F2} m.");
                    reloadFrames++;
                    sawReload = true;
                    reachedReloadEnd |= anim.Cycle >= .95f;
                }
                if (gunner.State == GActor.NpcState.Combat && gunner.Body && gunner.Body.Animator)
                {
                    float pitch = gunner.Body.Animator.GetPoseParameter("aim_pitch");
                    float yaw = gunner.Body.Animator.GetPoseParameter("aim_yaw");
                    minPitch = Mathf.Min(minPitch, pitch);
                    maxPitch = Mathf.Max(maxPitch, pitch);
                    maxAim = Mathf.Max(maxAim, Mathf.Abs(pitch) + Mathf.Abs(yaw));
                    if (float.IsNaN(muzzleHeight) && muzzleProperty != null)
                    {
                        muzzleHeight = ((Vector3)muzzleProperty.GetValue(gunner)).y;
                        targetHeight = enemy.WorldSpaceCenter().y;
                    }
                }
                Vector3 flat = new Vector3(gunner.transform.position.x, 0, gunner.transform.position.z);
                maxOffset = Mathf.Max(maxOffset, Vector3.Distance(flat, Vector3.zero));
            }
            Require(gunner.State == GActor.NpcState.Combat, "Monk never entered combat.");
            Require(shots >= 3, "Monk fired only " + shots + " Annabelle shots.");
            Require(!wrongType, "Monk fired a bullet type other than Rifle.");
            Require(sawAttack && attackFrames > 0, "Monk never played ACT_RANGE_ATTACK_SHOTGUN.");
            Require(sawReload && reachedReloadEnd, "Monk did not finish the full-body reload.");
            Done.Add($"reload: maximum hand separation {widestGrip:F2} m");
            Require(headshots.Count >= 2 && !headshots[0] && headshots[1], "Monk zombie headshot pattern is wrong: " +
                string.Join(",", headshots.Select(h => h ? "1" : "0")));
            Require(gunner.transform.position.y > .9f, "Monk fell off the perch during combat.");
            Require(maxOffset < .35f, "Monk left the perch during combat (" + maxOffset.ToString("0.00") + " m).");
            Require(!gunner.ShouldBackAway(), "Monk wants to back away from an enemy below the perch.");
            Require(maxPitch > 2f, "Monk did not aim down at the lower enemy (aim_pitch " + minPitch.ToString("0.00") +
                ", max " + maxPitch.ToString("0.00") + ", maxAim " + maxAim.ToString("0.00") +
                ", muzzle y " + muzzleHeight.ToString("0.00") + ", target y " + targetHeight.ToString("0.00") +
                ", state " + gunner.State + ").");
            Done.Add("perch combat: " + shots + " shots, " + attackFrames + " attack frames, " + reloadFrames +
                " reload frames, aim_pitch " + maxPitch.ToString("0.0") + ", offset " + maxOffset.ToString("0.00") + " m");

            await Cut();
            PlacePlayer(new Vector3(10, 0, 10), 0f);
            var brawler = await SpawnMonk(new Vector3(10, 0, 0), 90f);
            var target = SpawnEnemy(new Vector3(10.8f, 0, 0), 180f, 500f, "Enemy zombie");
            bool meleeHit = false, sawMelee = false, closeBackAway = false;
            for (int frame = 0; frame < 18; frame++)
            {
                await Awaitable.NextFrameAsync();
                TickThinkers();
                if (frame == 1) closeBackAway = brawler.ShouldBackAway();
                if (target.CurrentHealth < 500f) meleeHit = true;
                if (brawler.Activity != null && brawler.Activity.StartsWith("ACT_MELEE", StringComparison.Ordinal)) sawMelee = true;
            }
            Require(closeBackAway, "Monk did not want to back away from a close enemy on flat ground.");
            Require(sawMelee, "Monk never played ACT_MELEE_ATTACK.");
            Require(meleeHit, "Monk melee did not damage the enemy.");
            Require(!ShootLibrary.Instance.Shots.Any(s => s.owner == brawler.transform), "Monk fired while in melee instead of striking.");
            Done.Add("melee: ACT_MELEE_ATTACK hit for " + (500f - target.CurrentHealth).ToString("0") + " damage before any shot");

            await Cut();
            PlacePlayer(new Vector3(10, 0, 10), 0f);
            var dying = await SpawnMonk(new Vector3(10, 0, 0), 180f);
            dying.TakeDamage(200f, GTHealth.DamageType.Blast, dying.WorldSpaceCenter(), dying.transform.right);
            Require(dying.IsDead, "Monk is not dead after 200 blast damage.");
            Require(dying.DeathVoicePlayed, "Monk did not play his death voice on the corpse.");
            Require(Plugin.Instance.LastDroppedWeapon == null, "Monk set a dropped weapon.");
            var corpse = Plugin.Instance.createdObjects.LastOrDefault(go => go && go.name.ToLowerInvariant().Contains("ragdoll"));
            Require(corpse != null, "Monk death produced no ragdoll.");
            Done.Add("death: ragdoll created, death voice played on corpse, Annabelle removed");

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
}
