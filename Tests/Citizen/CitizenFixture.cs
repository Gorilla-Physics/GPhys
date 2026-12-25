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
using GPhys.PhysNetwork;
using GPhys.Types;
using GPhys.Types.Choreo;
using GPhys.Types.Objects;
using GPhys.Types.Objects.FlyingNPCs;
using GPhys.Types.Studio;
using GorillaLocomotion;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;
using EventType = GPhys.Types.Choreo.EventType;

public static class CitizenFixture
{
    private const string Key = "GPhys.TestCitizen";
    private const string Output = "CitizenOutput";
    private static string OutputRoot => Path.GetFullPath(Output);
    private static readonly List<string> Done = new List<string>();
    private static int ThinkCounter;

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
        string citizen = Path.Combine(AssetsRoot, "NPCs/Citizen");
        int faces = Directory.GetFiles(Path.Combine(citizen, "Faces"), "*.bytes").Length;
        int textures = Directory.GetFiles(Path.Combine(citizen, "Textures"), "*.png").Length;
        string[] faceKeys = File.ReadAllLines(Path.Combine(citizen, "CitizenFaces.txt"))
            .Select(line => line.Trim()).Where(line => line.Length > 0).ToArray();
        Require(faces == 75, "Expected 75 baked faces, found " + faces + ".");
        Require(faceKeys.Length == 75, "CitizenFaces.txt has " + faceKeys.Length + " entries, expected 75.");
        foreach (string key in faceKeys)
        {
            string file = Path.Combine(citizen, "Faces", "cit_" + key.Replace('/', '_') + ".bytes");
            Require(File.Exists(file), "Missing face file " + Path.GetFileName(file));
        }
        Require(File.Exists(Path.Combine(citizen, "CitizenAnims_male.bytes")), "Missing male animation library.");
        Require(File.Exists(Path.Combine(citizen, "CitizenAnims_female.bytes")), "Missing female animation library.");
        Require(File.Exists(Path.Combine(citizen, "ResponseRules.bytes")), "Missing baked response rules.");
        Require(textures >= 81, "Expected at least 81 textures, found " + textures + ".");
        Require(File.Exists(Path.Combine(AssetsRoot, "Choreo", "SourceScenes.bytes")), "Missing the scene bank.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Choreo", "Citizen", "dark_eyeball_l.mat")), "Missing the eye material template.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Shaders", "Eyes.shadergraph")), "Missing the eye shader.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.mat")), "Missing the NPC body material template.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.shadergraph")), "Missing the NPC body shader graph.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "MinistriderRealtimeLighting.hlsl")), "Missing the NPC body shader custom function.");
        Require(Directory.GetFiles(Path.Combine(AssetsRoot, "Choreo", "Voice"), "*.wav").Length > 200,
            "The citizen voice lines were not copied into the fixture.");
        foreach (string icon in new[] { "Citizen", "Rebel", "Medic", "Refugee" })
            Require(File.Exists(Path.Combine(AssetsRoot, "Icons", "CitizenIcon_" + icon + ".png")),
                "Missing spawn icon CitizenIcon_" + icon + ".");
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
        Add("BundledAssets/GPhys/NPCs/Citizen", Array.Empty<string>());
        Add("BundledAssets/GPhys/Choreo/Voice", new[] { ".wav" });
        Add("BundledAssets/GPhys/Icons", new[] { ".png" });
        foreach (string rel in new[]
                 {
                     "Assets/BundledAssets/GPhys/Choreo/SourceScenes.bytes",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l.mat",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l_basetexture.asset",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l_iris.asset",
                     "Assets/BundledAssets/GPhys/Shaders/Eyes.shadergraph",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.mat",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.shadergraph",
                     "Assets/BundledAssets/GPhys/Models/hunter/MinistriderRealtimeLighting.hlsl",
                     "Assets/BundledAssets/GPhys/Prefabs/RocketProjectile_P.prefab",
                     "Assets/BundledAssets/GPhys/Prefabs/Gunship_P.prefab",
                     "Assets/BundledAssets/GPhys/Prefabs/Strider_P.prefab"
                 })
            if (!SourceArrivalFixture.Requested || !rel.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                paths.Add(rel);
        return paths.Distinct().OrderBy(path => path, StringComparer.Ordinal).ToArray();
    }

    static void BuildFixtureBundle()
    {
        string[] assets = BundleAssetPaths();
        Require(assets.Length > 300, "Only " + assets.Length + " citizen assets were found to pack.");
        foreach (string asset in assets)
            Require(File.Exists(Path.GetFullPath(asset)), "Bundle asset does not exist: " + asset);
        var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "Could not pack the citizen's gphys bundle.");
    }


    static readonly List<GameObject> Owned = new List<GameObject>();
    static readonly List<Citizen> Thinkers = new List<Citizen>();
    static readonly Dictionary<string, int> FrameCounts = new Dictionary<string, int>();
    static Transform playerRoot, playerHead;
    static GorillaTagger tagger;
    static AssetBundle bundle;
    static TextAsset faceText;
    static GameObject striderPrefab;
    static NavMeshData navMesh;

    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly MethodInfo ThinkMethod = typeof(Citizen).GetMethod("Think", Private);
    static readonly MethodInfo MoveToMethod = typeof(GActor).GetMethod("MoveTo", Private, null,
        new[] { typeof(Vector3), typeof(string), typeof(float) }, null);
    static readonly MethodInfo SetStateMethod = typeof(GActor).GetMethod("SetState", Private);
    static readonly FieldInfo CommandGoalField = typeof(GPlayerCompanion).GetField("commandGoal", Private);
    static readonly FieldInfo NextIdleSpeechField = typeof(GPlayerAlly).GetField("nextIdleSpeech", Private);
    static readonly FieldInfo WeaponField = typeof(GPlayerCompanion).GetField("weapon", Private);
    static readonly FieldInfo InCoverField = typeof(GPlayerCompanion).GetField("inCover", Private);
    static readonly FieldInfo HealTargetField = typeof(Citizen).GetField("healTarget", Private);
    static readonly MethodInfo SelectQuestionMethod = typeof(GPlayerAlly).GetMethod("SelectQuestionFriend", Private);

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

    static readonly string[] RequiredActivities =
    {
        "ACT_RANGE_ATTACK_AR2", "ACT_RANGE_ATTACK_PISTOL", "ACT_RANGE_ATTACK_SMG1",
        "ACT_RELOAD_AR2", "ACT_WALK_CROUCH", "ACT_RUN",
        "ACT_COVER_LOW", "ACT_COWER", "ACT_IDLE",
        "ACT_IDLE_ANGRY_AR2", "ACT_IDLE_ANGRY_SMG1", "ACT_IDLE_AR2_RELAXED",
        "ACT_IDLE_AR2_STIMULATED", "ACT_IDLE_SMG1_RELAXED", "ACT_IDLE_SMG1_STIMULATED",
        "ACT_MELEE_ATTACK_SWING", "ACT_RANGE_ATTACK_THROW", "ACT_RELOAD_PISTOL",
        "ACT_RELOAD_SMG1", "ACT_RUN_AIM_AR2_STIMULATED",
        "ACT_RUN_AIM_RIFLE", "ACT_RUN_AR2_RELAXED", "ACT_RUN_AR2_STIMULATED",
        "ACT_RUN_PROTECTED", "ACT_RUN_RIFLE_RELAXED", "ACT_RUN_RIFLE_STIMULATED",
        "ACT_WALK", "ACT_WALK_AIM_AR2", "ACT_WALK_AIM_RIFLE",
        "ACT_WALK_AR2_RELAXED", "ACT_WALK_AR2_STIMULATED", "ACT_WALK_PANICKED",
        "ACT_WALK_RIFLE_RELAXED", "ACT_WALK_RIFLE_STIMULATED",
        "ACT_RANGE_ATTACK_RPG", "ACT_GESTURE_RANGE_ATTACK_RPG", "ACT_IDLE_RPG",
        "ACT_IDLE_RPG_RELAXED", "ACT_IDLE_ANGRY_RPG", "ACT_COVER_LOW_RPG",
        "ACT_WALK_RPG", "ACT_WALK_RPG_RELAXED", "ACT_RUN_RPG", "ACT_RUN_RPG_RELAXED",
        "ACT_WALK_CROUCH_RPG", "ACT_RUN_CROUCH_RPG",
    };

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
            foreach (string key in new[] { "cit_prop_w_smg1", "cit_prop_w_irifle", "cit_prop_w_pistol", "cit_prop_w_rocket_launcher" })
            {
                var model = StudioAssets.Face(key);
                Require(model != null && model.Meshes.Length > 0, "Missing bundled prop " + key);
                foreach (var part in model.Meshes)
                    Require(StudioAssets.Texture(part.texture), "Missing bundled texture " + part.texture);
            }
            foreach (string sex in new[] { "male", "female" })
            {
                var library = StudioAssets.Library("CitizenAnims_" + sex);
                var controls = new float[library.PoseParams.Length];
                foreach (var sequence in library.Sequences)
                {
                    if (sequence.poseKeys == null || sequence.param1 < 0 || sequence.groupY < 2) continue;
                    controls[sequence.param1] = library.PoseToControl(sequence.param1, sequence.paramEnd1);
                    library.LocalPoseParameter(controls, sequence, 1, out float mix, out int index);
                    Require(index == sequence.groupY - 2 && Mathf.Abs(mix - 1) < .001f, "Bad last pose key: " + sequence.name);
                }
                foreach (string activity in RequiredActivities)
                    Require(library.HasActivity(activity), sex + " lacks " + activity);
            }
            ChoreoAssets.Install(bundle);
            ResponseSystem.Reset();
            AllySpeechManager.Reset();
            faceText = bundle.LoadAsset<TextAsset>("CitizenFaces");
            Require(faceText, "CitizenFaces was not packed.");
            foreach (string icon in new[] { "Citizen", "Rebel", "Medic", "Refugee" })
                Require(bundle.LoadAsset<Texture2D>("CitizenIcon_" + icon), "Spawn icon " + icon + " is not in the bundle.");
            Require(bundle.LoadAsset<TextAsset>("ResponseRules") && bundle.LoadAsset<TextAsset>("SourceScenes"),
                "ResponseRules or SourceScenes is missing from the bundle.");
            SetUpScene();
            Time.captureFramerate = 20;
            if (SourceArrivalFixture.Requested)
            {
                var civilian = Spawn(Vector3.zero, 0, Citizen.CitizenType.Downtrodden, head: 7, think: false);
                await Ready(civilian);
                await SourceArrivalFixture.Verify(civilian, "citizen", true);
                await Cut();
                var rebel = Spawn(Vector3.zero, 0, Citizen.CitizenType.Rebel, weapon: GPlayerCompanion.WeaponKind.Smg1, head: 7, think: false);
                await Ready(rebel);
                await SourceArrivalFixture.Verify(rebel, "armed rebel", true);
                Require(runtimeFailure == null, "Unity logged an error: " + runtimeFailure);
                File.WriteAllText(Path.Combine(OutputRoot, "result.txt"), "PASS\nSource arrival verified");
                exit = 0;
                return;
            }

            Plugin.Instance.RocketProjectilePrefab = bundle.LoadAsset<GameObject>("RocketProjectile_P");
            Require(Plugin.Instance.RocketProjectilePrefab, "RocketProjectile_P is missing from the bundle.");
            striderPrefab = bundle.LoadAsset<GameObject>("Strider_P");
            Require(striderPrefab, "Strider_P is missing from the bundle.");
            RunFlexValidation(faceText.text);

            await ClipRocket(false, null);
            await ClipRocket(true, bundle.LoadAsset<GameObject>("Gunship_P"));
            await ClipGunshipSquad(bundle.LoadAsset<GameObject>("Gunship_P"));
            await CheckRocketSafety();
            await Cut();

            await ClipGallery();
            await ClipLipSync();
            await ClipLookAt();
            await ClipScene();
            await ClipChatter();
            await ClipLocomotion();
            await ClipCombat();
            await ClipSquad();
            await ClipDeath();

            Require(runtimeFailure == null, "Unity logged an error: " + runtimeFailure);
            var summary = new StringBuilder("PASS\n");
            foreach (var pair in FrameCounts) summary.Append(pair.Key).Append(": ").Append(pair.Value).Append(" frames\n");
            foreach (string entry in Done) summary.AppendLine(entry);
            File.WriteAllText(Path.Combine(OutputRoot, "result.txt"), summary.ToString());
            exit = 0;
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            try { File.WriteAllText(Path.Combine(OutputRoot, "result.txt"), "FAIL\n" + failure); } catch { }
        }
        finally
        {
            Application.logMessageReceived -= Watch;
            EditorApplication.Exit(exit);
        }
    }

    static void SetUpScene()
    {
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Fixture floor";
        floor.transform.position = new Vector3(0, -.15f, 4f);
        floor.transform.localScale = new Vector3(90f, .3f, 90f);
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
        var sources = new List<NavMeshBuildSource>
        {
            new NavMeshBuildSource
            {
                shape = NavMeshBuildSourceShape.Box, size = floor.transform.localScale,
                transform = Matrix4x4.TRS(floor.transform.position, floor.transform.rotation, Vector3.one)
            }
        };
        navMesh = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources,
            new Bounds(new Vector3(0, 1f, 4f), new Vector3(90f, 6f, 90f)), Vector3.zero, Quaternion.identity);
        Require(navMesh != null, "Could not build the fixture NavMesh.");
        NavMesh.AddNavMeshData(navMesh);
    }

    static TextMesh MakeOverlay(Camera camera)
    {
        var go = new GameObject("overlay");
        go.transform.SetParent(camera.transform, false);
        go.transform.localPosition = new Vector3(-.355f, .195f, .3f);
        go.transform.localRotation = Quaternion.identity;
        var text = go.AddComponent<TextMesh>();
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (!font) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.font = font;
        text.fontSize = 42;
        text.characterSize = .00105f;
        text.anchor = TextAnchor.UpperLeft;
        text.alignment = TextAlignment.Left;
        text.color = Color.white;
        var renderer = go.GetComponent<MeshRenderer>();
        if (font) renderer.sharedMaterial = font.material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return text;
    }

    sealed class Clip : IDisposable
    {
        public readonly GoldSrcCampaignVideo.Frames Frames;
        readonly TextMesh overlay;
        readonly string name;

        public Clip(string name)
        {
            this.name = name;
            string dir = Path.Combine(OutputRoot, name, "frames");
            if (Directory.Exists(dir)) foreach (string old in Directory.GetFiles(dir, "*.jpg")) File.Delete(old);
            Frames = new GoldSrcCampaignVideo.Frames(dir, 420f, false, 1280, 720);
            Frames.CaptureCamera.backgroundColor = new Color(.10f, .12f, .16f, 1f);
            overlay = MakeOverlay(Frames.CaptureCamera);
            if (name.StartsWith("rpg-")) overlay.characterSize = .0026f;
        }

        public string Text { set => overlay.text = value; }

        public async Task Shot(Vector3 cameraPosition, Vector3 lookAt, string text, Action tick = null)
        {
            await Awaitable.NextFrameAsync();
            TickThinkers();
            tick?.Invoke();
            if (text != null) overlay.text = text;
            Frames.Capture(cameraPosition, Quaternion.LookRotation(lookAt - cameraPosition, Vector3.up));
        }

        public void Dispose()
        {
            FrameCounts[name] = Frames.Pixels != null ? CountFrames() : 0;
            Frames.Dispose();
            if (overlay) Object.Destroy(overlay.gameObject);
        }

        int CountFrames()
        {
            string dir = Path.Combine(OutputRoot, name, "frames");
            return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.jpg").Length : 0;
        }
    }

    static void TickThinkers()
    {
        if (Thinkers.Count == 0) return;
        ThinkCounter++;
        if (ThinkCounter % 2 != 0) return;
        foreach (var citizen in Thinkers)
        {
            if (!citizen || citizen.IsDead || !citizen.gameObject.activeInHierarchy || citizen.Body == null) continue;
            try { ThinkMethod.Invoke(citizen, null); }
            catch (TargetInvocationException e) { throw new FixtureFailure("Think failed: " + e.InnerException); }
        }
    }

    static void ClearOwned(bool clearThinkers = true)
    {
        foreach (var go in Owned) if (go) Object.Destroy(go);
        Owned.Clear();
        if (clearThinkers) Thinkers.Clear();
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
        PlacePlayer(new Vector3(0, 0, 10), 0);
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
    }

    static GameObject Track(GameObject go)
    {
        Owned.Add(go);
        return go;
    }

    static Citizen Spawn(Vector3 position, float yaw, Citizen.CitizenType type, bool medic = false, bool ammo = false,
        GPlayerCompanion.WeaponKind weapon = GPlayerCompanion.WeaponKind.None, int head = -1, bool bloody = false,
        string unique = null, bool think = true)
    {
        var citizen = Plugin.Instance.SpawnCitizen(position, Quaternion.Euler(0, yaw, 0), type, medic, ammo, weapon, head, bloody);
        if (unique != null) citizen.UniqueModel = unique;
        Owned.Add(citizen.gameObject);
        if (think) Thinkers.Add(citizen);
        return citizen;
    }

    static async Task Ready(Citizen citizen)
    {
        for (int i = 0; i < 30 && (!citizen || citizen.Body == null); i++) await Awaitable.NextFrameAsync();
        Require(citizen && citizen.Body != null && citizen.Body.Rig != null,
            "Citizen " + (citizen ? citizen.FaceName : "destroyed") + " built no body.");
        VerifyBodyMaterial(citizen.Body, "Citizen " + citizen.FaceName);
    }

    static void VerifyBodyMaterial(StudioActor body, string label)
    {
        var face = body.Rig.Face;
        Require(body.Rig.Renderers.Length == face.Meshes.Length, label + " renderer count does not match its meshes.");
        for (int i = 0; i < face.Meshes.Length; i++)
        {
            if (face.Meshes[i].eye != null) continue;
            var mat = body.Rig.Renderers[i] ? body.Rig.Renderers[i].sharedMaterial : null;
            Require(mat && mat.shader && mat.shader.name == StudioFace.BodyShaderName,
                label + " body mesh " + face.Meshes[i].material + " does not use " + StudioFace.BodyShaderName + ".");
        }
    }

    static GNPC SpawnEnemy(Vector3 position, float yaw = 0f, float health = 500f)
    {
        var go = Track(new GameObject("Enemy dummy"));
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var col = go.AddComponent<CapsuleCollider>();
        col.center = Vector3.up * .9f;
        col.height = 1.8f;
        col.radius = .32f;
        var npc = go.AddComponent<GNPC>();
        npc.maxHealth = health;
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

    static async Task<GNPC> SpawnStriderTarget(Vector3 position, float yaw = 180f)
    {
        Require(striderPrefab, "Strider_P was not loaded.");
        var go = Object.Instantiate(striderPrefab, position, Quaternion.Euler(0f, yaw, 0f));
        go.name = "Strider";
        Track(go);
        foreach (var agent in go.GetComponentsInChildren<NavMeshAgent>(true)) { agent.enabled = false; Object.Destroy(agent); }
        foreach (var body in go.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        foreach (var source in go.GetComponentsInChildren<AudioSource>(true)) source.enabled = false;
        var animator = go.GetComponentInChildren<Animator>();
        if (animator) { animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; }
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) { c.enabled = false; Object.Destroy(c); }
        var col = go.AddComponent<CapsuleCollider>();
        col.center = Vector3.zero;
        col.height = 10f;
        col.radius = 2.5f;
        var npc = go.AddComponent<Strider>();
        npc.maxHealth = 350f;
        npc.IsDangerous = true;
        npc.SetHealth(350f);
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        return npc;
    }

    static Transform Marker(Vector3 position)
    {
        var go = new GameObject("Look marker");
        go.transform.position = position;
        Track(go);
        return go.transform;
    }

    static object Weapon(Citizen citizen) => WeaponField.GetValue(citizen);
    static int WeaponFieldInt(Citizen citizen, string name)
    {
        var weapon = Weapon(citizen);
        return weapon == null ? 0 : (int)weapon.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(weapon);
    }
    static void SetWeaponClip(Citizen citizen, int clip)
    {
        var weapon = Weapon(citizen);
        if (weapon != null) weapon.GetType().GetField("Clip", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(weapon, clip);
    }
    static object CommandGoal(Citizen citizen) => CommandGoalField.GetValue(citizen);
    static string SquadDump(Squad squad) => "[" + string.Join(", ", squad.SquadMembers.Select(m => m.Player != null ? "player" : m.NPC != null ? m.NPC.name : "?")) + "]";
    static bool MoveTo(Citizen citizen, Vector3 target, string activity, float tolerance = .15f) =>
        (bool)MoveToMethod.Invoke(citizen, new object[] { target, activity, tolerance });
    static void ForceState(Citizen citizen, GActor.NpcState state) => SetStateMethod.Invoke(citizen, new object[] { state });

    static string Angle(Vector3 from, Vector3 to) => Vector3.Angle(from, to).ToString("0.0");


    static void RunFlexValidation(string keysText)
    {
        string[] keys = keysText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        Require(keys.Length == 75, "CitizenFaces lists " + keys.Length + " faces.");
        var report = new StringBuilder();
        report.AppendLine("Citizen flex validation report");
        report.AppendLine("Faces: " + keys.Length + " | Phoneme controllers: " + SourceTables.Keys.Length);
        report.AppendLine("Controllers: " + string.Join(", ", SourceTables.Keys.Select(index => SourceTables.Controllers[index].Name)));
        report.AppendLine();
        var controllers = new float[SourceTables.Controllers.Length];
        var descs = new float[SourceTables.Descs.Length];
        int failed = 0;
        int totalShapes = 0;
        var drivesDesc = new Dictionary<int, int>();
        var drivesShapeSomewhere = new HashSet<int>();
        var faceLines = new List<string>();
        var faceDrives = new List<HashSet<int>>();
        var faceShapeCounts = new List<int>();
        var faceDescs = new List<HashSet<int>>();
        var faceRefs = new List<StudioFace>();
        foreach (string key in keys)
        {
            var face = StudioAssets.Face("cit_" + key.Replace('/', '_'));
            Require(face != null, "Face " + key + " did not load from the bundle.");
            var shapeDescs = new HashSet<int>();
            int shapes = 0;
            foreach (var meshData in face.Meshes)
            {
                var mesh = meshData.mesh;
                if (!mesh) continue;
                for (int i = 0; i < mesh.blendShapeCount; i++)
                {
                    string shape = mesh.GetBlendShapeName(i);
                    if (!shape.StartsWith("V44:", StringComparison.Ordinal)) continue;
                    string[] parts = shape.Split(':');
                    if (parts.Length >= 7 && int.TryParse(parts[1], out int desc))
                    {
                        shapeDescs.Add(desc);
                        shapes++;
                    }
                }
            }
            totalShapes += shapes;
            var drives = new HashSet<int>();
            foreach (int index in SourceTables.Keys)
            {
                Array.Clear(controllers, 0, controllers.Length);
                controllers[index] = 1f;
                face.Flex.Run(controllers, descs);
                bool drivesShape = false;
                int firstDesc = -1;
                for (int d = 0; d < descs.Length; d++)
                {
                    if (descs[d] <= .01f) continue;
                    if (firstDesc < 0) firstDesc = d;
                    if (shapeDescs.Contains(d)) drivesShape = true;
                }
                if (firstDesc >= 0 && !drivesDesc.ContainsKey(index)) drivesDesc[index] = firstDesc;
                if (drivesShape) { drives.Add(index); drivesShapeSomewhere.Add(index); }
            }
            faceRefs.Add(face); faceDrives.Add(drives); faceShapeCounts.Add(shapes); faceDescs.Add(shapeDescs);
        }
        var sourceUnbound = SourceTables.Keys.Where(index => !drivesShapeSomewhere.Contains(index)).ToList();
        foreach (int index in sourceUnbound)
            Require(drivesDesc.ContainsKey(index), "Phoneme controller " + SourceTables.Controllers[index].Name + " drives neither a shape nor a rule output on any face.");
        report.AppendLine("Source-unbound controllers (drive a rule output but no V44 shape on any of the " + keys.Length + " faces): " +
            (sourceUnbound.Count == 0 ? "none" : string.Join(", ", sourceUnbound.Select(index => SourceTables.Controllers[index].Name + "->desc " + drivesDesc[index]))));
        report.AppendLine();
        for (int i = 0; i < keys.Length; i++)
        {
            var missing = SourceTables.Keys.Where(index => drivesShapeSomewhere.Contains(index) && !faceDrives[i].Contains(index)).ToList();
            bool ok = faceShapeCounts[i] > 0 && missing.Count == 0;
            if (!ok) failed++;
            report.AppendLine(string.Format("{0,-28} meshes={1} shapes={2} descs={3} rules={4} {5}", keys[i], faceRefs[i].Meshes.Length,
                faceShapeCounts[i], faceDescs[i].Count, faceRefs[i].Flex.Rules.Length,
                ok ? "OK (bound controllers " + faceDrives[i].Count + "/" + (SourceTables.Keys.Length - sourceUnbound.Count) + " drive shapes)"
                   : "FAIL missing: " + string.Join(",", missing.Select(index => SourceTables.Controllers[index].Name)) + (faceShapeCounts[i] == 0 ? " (no V44 shapes)" : "")));
        }
        report.AppendLine();
        report.AppendLine(failed == 0
            ? "PASS: all " + (SourceTables.Keys.Length - sourceUnbound.Count) + " source-bound phoneme controllers drive at least one V44 blend shape on all " + keys.Length +
              " faces (" + totalShapes + " shapes); " + sourceUnbound.Count + " source-unbound controller(s) drive their rule descs only."
            : "FAIL: " + failed + " faces have phoneme controllers that drive no shape.");
        File.WriteAllText(Path.Combine(OutputRoot, "flex_report.txt"), report.ToString());
        Require(failed == 0, failed + " citizen faces failed flex validation; see flex_report.txt.");
        Done.Add("flexvalidate: " + keys.Length + " faces, " + totalShapes + " shapes, " + (SourceTables.Keys.Length - sourceUnbound.Count) + " shape-driving controllers, " + sourceUnbound.Count + " source-unbound");
    }


    static async Task ClipGallery()
    {
        await Cut();
        string[] keys = faceText.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        Require(keys.Length == 75, "Expected 75 faces.");
        var citizens = new List<Citizen>();
        for (int i = 0; i < keys.Length; i++)
        {
            int col = i % 15, row = i / 15;
            var position = new Vector3((col - 7) * .78f, 0, 2.6f + row * 1.35f);
            var citizen = Spawn(position, 180f, Citizen.CitizenType.Unique, unique: keys[i], think: false);
            citizens.Add(citizen);
        }
        for (int i = 0; i < 30 && citizens.Any(c => c.Body == null); i++) await Awaitable.NextFrameAsync();

        int renderers = 0, loadedTextures = 0, blendShapes = 0;
        foreach (var citizen in citizens)
        {
            var body = citizen.Body;
            Require(body && body.Rig, "Face " + citizen.FaceName + " has no rig.");
            var face = body.Rig.Face;
            Require(face != null && face.Key == citizen.UniqueModel, "Face " + citizen.FaceName + " loaded the wrong model.");
            Require(body.Rig.Renderers.Length == face.Meshes.Length && face.Meshes.Length > 0,
                citizen.FaceName + " renderer/mesh count mismatch.");
            foreach (var renderer in body.Rig.Renderers)
            {
                Require(renderer && renderer.sharedMesh, citizen.FaceName + " has an empty skinned mesh.");
                var mesh = renderer.sharedMesh;
                Require(mesh.boneWeights.Length == mesh.vertexCount && renderer.bones.Length == face.Bones.Length,
                    citizen.FaceName + " mesh is not skinned to the face skeleton.");
                int shapes = 0;
                for (int s = 0; s < mesh.blendShapeCount; s++)
                    if (mesh.GetBlendShapeName(s).StartsWith("V44:", StringComparison.Ordinal)) shapes++;
                blendShapes += shapes;
                renderers++;
            }
            Require(blendShapes > 0, citizen.FaceName + " has no flex blend shapes.");
            foreach (var meshData in face.Meshes)
                if (StudioAssets.Texture(meshData.texture)) loadedTextures++;
        }
        var counts = new int[Citizen.RandomHeads.Length];
        for (int i = 0; i < 500; i++) counts[Citizen.SelectHead(Citizen.CitizenType.Rebel, false, '\0', null, Array.Empty<int>())]++;
        int minCount = counts.Min(), maxCount = counts.Max();
        Require(minCount >= 10 && maxCount <= 70, "SelectHead 500-pick distribution is skewed (min " + minCount + ", max " + maxCount + ").");
        for (int i = 0; i < 500; i++)
        {
            int male = Citizen.SelectHead(Citizen.CitizenType.Downtrodden, false, 'm', null, Array.Empty<int>());
            Require(Citizen.RandomHeads[male].StartsWith("male_", StringComparison.Ordinal), "SelectHead('m') returned a female head.");
            int female = Citizen.SelectHead(Citizen.CitizenType.Refugee, false, 'f', null, Array.Empty<int>());
            Require(Citizen.RandomHeads[female].StartsWith("female_", StringComparison.Ordinal), "SelectHead('f') returned a male head.");
            Require(Array.IndexOf(Citizen.RandomHeads, "female_05") < 0, "RandomHeads includes the missing female_05 head.");
        }
        var inUse = new List<int>();
        for (int i = 0; i < Citizen.RandomHeads.Length; i++)
            if (i != 4 && i != 9)
                for (int n = 0; n < 3; n++) inUse.Add(i);
        for (int i = 0; i < 100; i++)
        {
            int picked = Citizen.SelectHead(Citizen.CitizenType.Downtrodden, false, '\0', null, inUse);
            Require(picked == 4 || picked == 9, "SelectHead did not prefer the least-used heads.");
        }
        Require(Citizen.TypeForMap("d1_trainstation_02") == Citizen.CitizenType.Downtrodden, "TypeForMap(trainstation) failed.");
        Require(Citizen.TypeForMap("d1_canals_01") == Citizen.CitizenType.Refugee, "TypeForMap(canals) failed.");
        Require(Citizen.TypeForMap("d2_street_c17_01") == Citizen.CitizenType.Rebel, "TypeForMap(c17) failed.");
        Done.Add("gallery: 75 faces, " + renderers + " skinned meshes, " + blendShapes + " V44 shapes, textures " + loadedTextures);

        string label = "Gallery: 75 faces, " + keys.Length + "/75 loaded | " + renderers + " skinned meshes, " + blendShapes + " shapes\n" +
                       "SelectHead 500 picks: " + counts.Count(c => c > 0) + "/15 heads, min " + minCount + ", max " + maxCount + "\n" +
                       "TypeForMap: trainstation->Downtrodden, canals->Refugee, c17->Rebel";
        using (var clip = new Clip("gallery"))
        {
            for (int frame = 0; frame < 70; frame++)
            {
                float x = Mathf.Lerp(-1.2f, 1.2f, frame / 69f);
                var camera = new Vector3(x, 2.5f, -2.4f);
                await clip.Shot(camera, new Vector3(0, .9f, 5.2f), label);
            }
        }
        await Cut();
    }


    static readonly Dictionary<StudioFace, HashSet<int>> PhonemeDescCache = new Dictionary<StudioFace, HashSet<int>>();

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

    static List<(string name, float weight)> TopShapes(StudioRig rig, HashSet<int> onlyDescs)
    {
        var list = new List<(string name, float weight)>();
        foreach (var renderer in rig.Renderers)
        {
            var mesh = renderer ? renderer.sharedMesh : null;
            if (!mesh) continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                float weight = renderer.GetBlendShapeWeight(i) / 100f;
                if (weight < .005f) continue;
                string shape = mesh.GetBlendShapeName(i);
                string label = "shape" + i;
                if (shape.StartsWith("V44:", StringComparison.Ordinal))
                {
                    string[] parts = shape.Split(':');
                    if (parts.Length < 2 || !int.TryParse(parts[1], out int desc)) continue;
                    if (onlyDescs != null && !onlyDescs.Contains(desc)) continue;
                    if (desc >= 0 && desc < SourceTables.Descs.Length) label = SourceTables.Descs[desc];
                }
                else if (onlyDescs != null) continue;
                list.Add((label, weight));
            }
        }
        list.Sort((a, b) => b.weight.CompareTo(a.weight));
        return list.Count > 5 ? list.GetRange(0, 5) : list;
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

    static async Task ClipLipSync()
    {
        await Cut();
        PlacePlayer(new Vector3(0, 0, 1.7f), 180f);

        var bank = ChoreoAssets.Bank;
        Require(bank != null, "No scene bank.");
        string[] candidates = { "npc_citizen.answer07", "npc_citizen.question01", "npc_citizen.question02", "npc_citizen.answer01", "npc_citizen.gethellout" };
        string key = null;
        AudioClip maleClip = null, femaleClip = null;
        SentenceData maleData = null, femaleData = null;
        foreach (string candidate in candidates)
        {
            if (bank.Resolve(candidate, false, out var mc, out var md) && bank.Resolve(candidate, true, out var fc, out var fd) &&
                mc && fc && md != null && fd != null && md.Phones.Length > 8 && fd.Phones.Length > 8)
            {
                key = candidate; maleClip = mc; femaleClip = fc; maleData = md; femaleData = fd;
                break;
            }
        }
        Require(key != null, "No citizen voice line with baked phonemes was found for both genders.");
        Done.Add("lipsync: " + key + " male " + maleClip.length.ToString("0.00") + "s, female " + femaleClip.length.ToString("0.00") + "s, " +
                 maleData.Phones.Length + "/" + femaleData.Phones.Length + " phonemes");

        using (var clip = new Clip("lipsync"))
        {
            async Task Speak(Citizen citizen, AudioClip sound, SentenceData data, string who)
            {
                var voice = citizen.Body.Voice;
                var lip = citizen.Body.Lip;
                var mouthDescs = PhonemeDescs(citizen.Body.Rig.Face);
                citizen.Body.ClearExpression();
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                var baseline = MouthWeights(citizen.Body.Rig, mouthDescs);
                lip.Play(sound, data);
                int speakingFrames = 0, movingFrames = 0, syncedFrames = 0, restFrames = 0, lastPlayingFrame = -1;
                float maxWeight = 0f, previousTime = -1f, maxAfterStop = 0f;
                bool finished = false;
                for (int frame = 0; frame < 700 && !finished; frame++)
                {
                    float time = 0f, max = 0f, emphasis = 0f, delta = 0f;
                    string phone = "silence";
                    bool playing = false, rest = true;
                    var top = new List<(string name, float weight)>();
                    Vector3 eye = citizen.Body.EyePosition();
                    var camera = eye + new Vector3(0, .015f, .44f);
                    await clip.Shot(camera, eye + new Vector3(0, -.025f, 0), null, () =>
                    {
                        playing = voice.isPlaying;
                        time = sound.frequency > 0 ? voice.timeSamples / (float)sound.frequency : 0f;
                        top = TopShapes(citizen.Body.Rig, mouthDescs);
                        max = top.Count > 0 ? top[0].weight : 0f;
                        delta = MouthDelta(citizen.Body.Rig, mouthDescs, baseline);
                        var phones = data.Phones;
                        for (int p = 0; p < phones.Length; p++)
                            if (time >= phones[p].Start && time < phones[p].End) { phone = phones[p].Name; break; }
                        emphasis = data.Intensity(time, sound.length);
                        rest = delta <= .025f;
                        string line = string.Format("{0}: {1} | phoneme {2,-4} emphasis {3:0.00} | t={4:0.00}/{5:0.00}s d={6:0.00}{7}\n",
                            who, key, phone, emphasis, time, sound.length, delta, playing ? "" : " (rest)");
                        line += top.Count > 0 ? string.Join(" ", top.Select(t => t.name + " " + t.weight.ToString("0.00"))) + "\n"
                                              : "(mouth at rest)\n";
                        line += "AudioSource.timeSamples=" + voice.timeSamples + " | lip playback " + lip.PlaybackId;
                        clip.Text = line;
                        if (playing)
                        {
                            speakingFrames++;
                            lastPlayingFrame = frame;
                            if (previousTime >= 0 && Mathf.Abs((time - previousTime) - .05f) < .045f) syncedFrames++;
                            previousTime = time;
                            if (delta > .08f) movingFrames++;
                            maxWeight = Mathf.Max(maxWeight, delta);
                        }
                        else if (speakingFrames > 0)
                        {
                            if (frame > lastPlayingFrame) maxAfterStop = Mathf.Max(maxAfterStop, delta);
                            if (delta <= .025f) restFrames++;
                        }
                    });
                    if (playing) Require(time <= sound.length + .1f, who + ": timeSamples passed clip length.");
                    if (!playing && speakingFrames > 0)
                    {
                        if (frame - lastPlayingFrame > 50 && restFrames == 0)
                            throw new FixtureFailure(who + ": mouth did not rest after the line within 50 frames (max " + maxAfterStop.ToString("0.000") +
                                ", top " + string.Join(" ", TopShapes(citizen.Body.Rig, mouthDescs).Select(t => t.name + "=" + t.weight.ToString("0.000"))) +
                                ", dt " + Time.deltaTime.ToString("0.0000") + ", cap " + Time.captureFramerate + ").");
                        if (restFrames >= 6) finished = true;
                    }
                    if (!playing && speakingFrames == 0 && frame > 10)
                        throw new FixtureFailure(who + ": AudioSource never started playing.");
                }
                Require(finished, who + ": voice did not finish in time.");
                Require(movingFrames >= 5, who + ": mouth did not move during speech (" + movingFrames + " frames).");
                Require(syncedFrames >= Mathf.Max(3, speakingFrames / 3), who + ": lip sync drifted from AudioSource.timeSamples.");
                Require(maxWeight > .3f, who + ": phoneme weights stayed low.");
            }
            var male = Spawn(new Vector3(0, 0, 0), 0f, Citizen.CitizenType.Downtrodden, head: 0, think: false);
            await Ready(male);
            Require(!male.Body.Rig.Face.Female, "Lipsync male spawned a female face.");
            await Speak(male, maleClip, maleData, "Male");
            Object.Destroy(male.gameObject);
            Owned.Remove(male.gameObject);
            await Awaitable.NextFrameAsync();
            await Awaitable.NextFrameAsync();
            var female = Spawn(new Vector3(0, 0, 0), 0f, Citizen.CitizenType.Refugee, head: 2, think: false);
            await Ready(female);
            Require(female.Body.Rig.Face.Female, "Lipsync female spawned a male face.");
            await Speak(female, femaleClip, femaleData, "Female");
        }
        await Cut();
    }


    static async Task ClipLookAt()
    {
        await Cut();
        AllySpeechManager.NoTalkDelay = true;
        PlacePlayer(new Vector3(-2.6f, 0, 1.6f), 180f);
        var citizen = Spawn(new Vector3(0, 0, 0), 0f, Citizen.CitizenType.Rebel, head: 3);
        var other = Spawn(new Vector3(1.7f, 0, .55f), 205f, Citizen.CitizenType.Refugee, head: 4, think: false);
        await Ready(citizen);
        await Ready(other);
        NextIdleSpeechField.SetValue(citizen, float.MaxValue);
        NextIdleSpeechField.SetValue(other, float.MaxValue);
        var body = citizen.Body;
        var anim = body.Animator;
        int yawParam = anim.LookupPoseParameter("head_yaw"), pitchParam = anim.LookupPoseParameter("head_pitch");
        Require(yawParam >= 0 && pitchParam >= 0, "head_yaw/head_pitch pose parameters are missing.");
        var yawRange = anim.Library.PoseParams[yawParam];
        var pitchRange = anim.Library.PoseParams[pitchParam];
        var expressions = new HashSet<string>();
        int initialBlinks = body.Blinks;
        float initialYaw = citizen.transform.eulerAngles.y;
        float maxHeadYaw = 0f, bodyTurned = 0f;
        int eyeLeadFrames = 0, randomFrames = 0, targetFrames = 0, lookAtFrames = 0;
        bool sawBlink = false;

        Vector3 cam = new Vector3(0, 1.5f, 3.3f), camLook = new Vector3(0, 1.18f, .2f);
        string state = "";

        void Observe(Transform target, string label)
        {
            if (body.CurrentExpression != null) expressions.Add(body.CurrentExpression);
            float headYaw = anim.GetPoseParameter(yawParam);
            float headPitch = anim.GetPoseParameter(pitchParam);
            Require(headYaw >= yawRange.start - 1.5f && headYaw <= yawRange.end + 1.5f, "head_yaw left the .mdl range: " + headYaw);
            Require(headPitch >= pitchRange.start - 1.5f && headPitch <= pitchRange.end + 1.5f, "head_pitch left the .mdl range: " + headPitch);
            maxHeadYaw = Mathf.Max(maxHeadYaw, Mathf.Abs(headYaw));
            if (body.LookTarget == target) lookAtFrames++;
        }

        using (var clip = new Clip("lookat"))
        {
            for (int frame = 0; frame < 110; frame++)
            {
                state = "Idle";
                await clip.Shot(cam, camLook, null, () =>
                {
                    Observe(null, "Idle");
                    if (body.RandomLookQueue.Count > 0) randomFrames++;
                    if (body.Blinks > initialBlinks) sawBlink = true;
                    clip.Text = "LookAt: " + state + " | look target: " + (body.LookTarget ? body.LookTarget.name : "random") +
                           " | head yaw " + anim.GetPoseParameter(yawParam).ToString("0.0") + " pitch " + anim.GetPoseParameter(pitchParam).ToString("0.0") +
                           "\nblinks " + body.Blinks + " | expression: " + body.CurrentExpression + "\nrandom look queue " + body.RandomLookQueue.Count;
                });
            }
            Require(sawBlink || body.Blinks > initialBlinks, "The citizen did not blink while idling.");
            Require(randomFrames > 0, "The citizen never picked a random look target.");

            body.AddLookTarget(playerHead, 1f, 2.6f, .35f);
            Vector3 start = new Vector3(-2.4f, 0, 1.55f), end = new Vector3(2.4f, 0, 1.55f);
            for (int frame = 0; frame < 42; frame++)
            {
                float u = frame / 41f;
                PlacePlayer(Vector3.Lerp(start, end, u), 180f);
                state = "Player passes";
                await clip.Shot(cam, camLook, null, () =>
                {
                    Observe(playerHead, "Player");
                    if (body.LookTarget == playerHead) targetFrames++;
                    Vector3 toTarget = (playerHead.position - body.EyePosition()).normalized;
                    float eyeError = Vector3.Angle(body.ViewTarget - body.EyePosition(), playerHead.position - body.EyePosition());
                    float headError = Vector3.Angle(body.HeadDirection3D(), toTarget);
                    if (eyeError + 3f < headError) eyeLeadFrames++;
                    clip.Text = "LookAt: " + state + " | target: " + (body.LookTarget ? body.LookTarget.name : body.LookTarget == playerHead ? "player" : "random") +
                           " | eye err " + eyeError.ToString("0.0") + " head err " + headError.ToString("0.0") +
                           "\nhead yaw " + anim.GetPoseParameter(yawParam).ToString("0.0") + " pitch " + anim.GetPoseParameter(pitchParam).ToString("0.0") +
                           " | body yaw " + citizen.transform.eulerAngles.y.ToString("0.0");
                });
            }
            Require(eyeLeadFrames >= 3, "Eyes never led the head while the target moved (" + eyeLeadFrames + " frames).");
            Require(targetFrames > 0, "The citizen did not track the walking player.");

            var prop = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            prop.transform.position = new Vector3(-2f, 1.3f, 1.0f);
            prop.transform.localScale = Vector3.one * .28f;
            var rb = prop.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.linearVelocity = new Vector3(5f, .8f, 0);
            body.AddLookTarget(prop.transform, .9f, 2.2f, .25f);
            int propFrames = 0;
            for (int frame = 0; frame < 30; frame++)
            {
                state = "Prop flies past";
                await clip.Shot(cam, camLook, null, () =>
                {
                    if (body.LookTarget == prop.transform) propFrames++;
                    Observe(prop.transform, "Prop");
                    clip.Text = "LookAt: " + state + " | target: " + (body.LookTarget ? body.LookTarget.name : "random") +
                           " | head yaw " + anim.GetPoseParameter(yawParam).ToString("0.0") +
                           " pitch " + anim.GetPoseParameter(pitchParam).ToString("0.0");
                });
            }
            Require(propFrames > 0, "The citizen did not glance at the thrown prop.");
            rb.linearVelocity = Vector3.zero;

            ForceState(citizen, GActor.NpcState.Alert);
            Vector3 shotPoint = new Vector3(3.2f, 1.35f, .3f);
            body.AddLookTarget(shotPoint, .95f, 2f, .15f);
            float yawBeforeShot = Mathf.Abs(anim.GetPoseParameter(yawParam));
            float shotError = 180f, shotYaw = 0f;
            for (int frame = 0; frame < 30; frame++)
            {
                state = "Gunshot right";
                await clip.Shot(cam, camLook, null, () =>
                {
                    Observe(null, "Gunshot");
                    float err = Vector3.Angle(body.HeadDirection3D(), shotPoint - body.EyePosition());
                    shotError = Mathf.Min(shotError, err);
                    shotYaw = Mathf.Abs(Mathf.DeltaAngle(initialYaw, citizen.transform.eulerAngles.y));
                    clip.Text = "LookAt: " + state + " | state " + citizen.State + " | expression: " + body.CurrentExpression + "\n" +
                           "head yaw " + anim.GetPoseParameter(yawParam).ToString("0.0") + " pitch " + anim.GetPoseParameter(pitchParam).ToString("0.0") +
                           " | body yaw " + shotYaw.ToString("0.0") + " | blinks " + body.Blinks;
                });
            }
            Require(shotError < 25f || Mathf.Abs(anim.GetPoseParameter(yawParam)) > yawBeforeShot + 5f || shotYaw > 25f,
                "Head did not turn toward the gunshot (best head error " + shotError.ToString("0.0") + " deg).");

            string spoke = other.Speak(Concepts.Hello, null, playerHead) ? other.Expresser.LastConcept : "(no response)";
            body.AddLookTarget(other.transform, 1f, 2.6f, .3f);
            int otherFrames = 0;
            for (int frame = 0; frame < 34; frame++)
            {
                state = "Citizen talks";
                await clip.Shot(cam, camLook, null, () =>
                {
                    if (body.LookTarget == other.transform) otherFrames++;
                    Observe(other.transform, "Talker");
                    clip.Text = "LookAt: " + state + " | target: " + (body.LookTarget ? body.LookTarget.name : "random") +
                           " | other speaking: " + spoke + "\nhead yaw " + anim.GetPoseParameter(yawParam).ToString("0.0") +
                           " pitch " + anim.GetPoseParameter(pitchParam).ToString("0.0");
                });
            }
            Require(otherFrames > 0, "The citizen did not look at the other citizen talking.");

            Vector3 sidePoint = Quaternion.Euler(0, 105, 0) * Vector3.forward * 2.2f + Vector3.up * 1.4f;
            var side = Marker(sidePoint);
            body.AddLookTarget(side, 1f, 4.2f, .15f);
            float previousYaw = citizen.transform.eulerAngles.y, previousStep = 0;
            float lastHead = anim.GetPoseParameter(yawParam), priorHeadStep = 0;
            int trackingSamples = 0;
            for (int frame = 0; frame < 76; frame++)
            {
                state = "Body turn";
                side.position = sidePoint + Vector3.forward * (.22f * Mathf.Sin(frame * .12f));
                await clip.Shot(cam, camLook, null, () =>
                {
                    Observe(side, "Side");
                    float yaw = citizen.transform.eulerAngles.y;
                    float step = Mathf.DeltaAngle(previousYaw, yaw);
                    float head = anim.GetPoseParameter(yawParam);
                    float headStep = Mathf.DeltaAngle(lastHead, head);
                    if (frame > 5 && body.LookTarget == side)
                    {
                        trackingSamples++;
                        Require(!(step * previousStep < 0 && Mathf.Min(Mathf.Abs(step), Mathf.Abs(previousStep)) > 1),
                            "Body reversed on consecutive frames at " + frame);
                        Require(!(headStep * priorHeadStep < 0 && Mathf.Min(Mathf.Abs(headStep), Mathf.Abs(priorHeadStep)) > 5),
                            "Head reversed on consecutive frames at " + frame);
                    }
                    previousStep = step; previousYaw = yaw;
                    priorHeadStep = headStep; lastHead = head;
                    bodyTurned = Mathf.Abs(Mathf.DeltaAngle(initialYaw, citizen.transform.eulerAngles.y));
                    clip.Text = "LookAt: " + state + " | target: " + (body.LookTarget == side ? "side point" : "random") +
                           " | body turned " + bodyTurned.ToString("0.0") + " deg\nhead yaw " +
                           anim.GetPoseParameter(yawParam).ToString("0.0") + " (limit " + yawRange.start.ToString("0.#") + ".." + yawRange.end.ToString("0.#") + ")" +
                           " | pitch " + anim.GetPoseParameter(pitchParam).ToString("0.0");
                });
            }
            Require(trackingSamples >= 10, "Did not track the moving side target long enough: " + trackingSamples);
            Require(bodyTurned > 25f, "The body did not turn when the head passed its limit (" + bodyTurned.ToString("0.0") + " deg).");

            ForceState(citizen, GActor.NpcState.Idle);
            int handedBack = 0;
            for (int frame = 0; frame < 60; frame++)
            {
                state = "Idle again";
                await clip.Shot(cam, camLook, null, () =>
                {
                    if (body.CurrentExpression != null) expressions.Add(body.CurrentExpression);
                    if (body.LookTarget != side && body.RandomLookQueue.Count > 0) handedBack++;
                    bodyTurned = Mathf.Abs(Mathf.DeltaAngle(initialYaw, citizen.transform.eulerAngles.y));
                    clip.Text = "LookAt: " + state + " | look queue " + body.LookQueue.Count + " random queue " + body.RandomLookQueue.Count +
                           " | side target " + (body.LookTarget == side ? "active" : "released") +
                           "\nexpression: " + body.CurrentExpression + " | blinks " + body.Blinks;
                });
            }
            Require(handedBack > 10, "The interest system did not return to random looks.");
        }
        Require(expressions.Count >= 2, "Expressions did not change with state (" + string.Join(",", expressions) + ").");
        Require(body.Blinks > initialBlinks, "No blink was observed during the clip.");
        Done.Add("lookat: eye lead " + eyeLeadFrames + " frames, body turned " + bodyTurned.ToString("0") + " deg, expressions " + expressions.Count +
                 ", blinks " + (body.Blinks - initialBlinks) + ", max head yaw " + maxHeadYaw.ToString("0.0"));
        await Cut();
    }


    static IEnumerable<ChoreoEvent> SceneEvents(ChoreoSceneAsset asset)
    {
        foreach (var e in asset.scene.events) yield return e;
        foreach (var actor in asset.scene.actors)
        {
            if (!actor.active) continue;
            foreach (var channel in actor.channels)
            {
                if (!channel.active) continue;
                foreach (var e in channel.events) yield return e;
            }
        }
    }

    static bool TargetResolvable(string target) =>
        target == "!self" || target == "!player" || target == "player" ||
        (target != null && target.Length == 8 && target.StartsWith("!target", StringComparison.Ordinal));

    static async Task ClipScene()
    {
        await Cut();
        AllySpeechManager.NoTalkDelay = true;
        PlacePlayer(new Vector3(.4f, 0, 1.9f), 180f);
        var citizen = Spawn(new Vector3(0, 0, 0), 0f, Citizen.CitizenType.Rebel, head: 1, think: false);
        await Ready(citizen);
        var body = citizen.Body;
        var bank = ChoreoAssets.Bank;
        Require(bank != null, "No scene bank.");
        string[] concepts =
        {
            Concepts.Idle, Concepts.Hello, Concepts.Stare, Concepts.Wound, Concepts.PlayerHurt, Concepts.Commanded,
            Concepts.StartFollow, Concepts.Shot, Concepts.SeeCombine, Concepts.EnemyDead, Concepts.PlayerPush, Concepts.PlayerReload,
            Concepts.Use, Concepts.Selected, Concepts.HideAndReload, Concepts.Danger, Concepts.StartCombat, Concepts.FoundPlayer,
            Concepts.Heal, Concepts.GiveAmmo, Concepts.Answer, Concepts.Question, Concepts.AllyKilled, Concepts.Attacking,
            Concepts.Pain, Concepts.Mortal, Concepts.StopFollow, Concepts.JoinPlayer, Concepts.NoShoot, Concepts.NewWeapon,
        };
        string chosenConcept = null, chosenPath = null;
        Response chosenResponse = null;
        ChoreoSceneAsset chosenAsset = null;
        foreach (string concept in concepts)
        {
            Response response;
            try { response = citizen.Expresser.FindResponse(concept); } catch { continue; }
            if (response == null || response.Type != ResponseType.Scene) continue;
            string path = StudioActor.ExpandGender(response.Value, body.Female);
            var asset = bank.SubScene(path);
            if (!asset) continue;
            bool speak = false, look = false, gesture = false;
            foreach (var e in SceneEvents(asset))
            {
                if (!e.active || string.Equals(e.name, "NULL", StringComparison.OrdinalIgnoreCase)) continue;
                if (e.type == EventType.Speak)
                {
                    if (bank.Resolve(e.param, body.Female, out var lineClip, out var sentence) && lineClip && sentence != null) speak = true;
                }
                if ((e.type == EventType.LookAt || e.type == EventType.Face) && !string.IsNullOrEmpty(e.param) && e.param != "!self" &&
                    TargetResolvable(e.param) && e.Duration > 0) look = true;
                if (e.type == EventType.Gesture || e.type == EventType.Sequence || e.type == EventType.FlexAnimation || e.type == EventType.Expression)
                    gesture = true;
            }
            if (speak && look && gesture)
            {
                chosenConcept = concept; chosenPath = path; chosenResponse = response; chosenAsset = asset;
                break;
            }
        }
        Require(chosenAsset != null, "No citizen response scene with speech, an external look-at and a gesture/flex event was found.");
        var events = SceneEvents(chosenAsset).Where(e => e.active && !string.Equals(e.name, "NULL", StringComparison.OrdinalIgnoreCase)).ToList();
        int speakEvents = events.Count(e => e.type == EventType.Speak);
        int lookEvents = events.Count(e => e.type == EventType.LookAt || e.type == EventType.Face);
        int gestureEvents = events.Count(e => e.type == EventType.Gesture || e.type == EventType.Sequence);
        int flexEvents = events.Count(e => e.type == EventType.FlexAnimation || e.type == EventType.Expression);

        bool dispatched = citizen.Expresser.Dispatch(chosenConcept, chosenResponse, playerHead, playerHead);
        Require(dispatched && body.Speech.Playing, "The chosen scene did not start playing.");
        float duration = body.Speech.Duration;
        Require(duration > .2f, "The chosen scene has no duration.");

        bool sawVoice = false, sawLayer = false, sawFlex = false, sawLook = false, sawExpression = false, played = false, finished = false;
        int handedBackFrames = 0;
        Vector3 cam = new Vector3(1.05f, 1.5f, 2.9f), camLook = new Vector3(0, 1.24f, 0);
        using (var clip = new Clip("scene"))
        {
            int frames = 0;
            for (; frames < 900; frames++)
            {
                bool keepGoing = true;
                await clip.Shot(cam, camLook, null, () =>
                {
                    var speech = body.Speech;
                    if (speech.Playing) { played = true; keepGoing = true; }
                    if (body.Voice && body.Voice.isPlaying) sawVoice = true;
                    foreach (var layer in body.Animator.Layers) if (layer.manual && layer.Weight > .01f) sawLayer = true;
                    if (speech.Playing)
                    {
                        var weights = body.Lip.SceneWeights;
                        for (int i = 0; i < weights.Length; i++) if (Mathf.Abs(weights[i]) > .01f) sawFlex = true;
                    }
                    if (body.SyntheticLookQueue.Count > 0)
                    {
                        if ((body.ViewTarget - playerHead.position).magnitude < .7f) sawLook = true;
                    }
                    if (body.CurrentExpression != null && body.Expression && body.Expression.Playing) sawExpression = true;
                    keepGoing = speech.Playing;
                    string look = body.SyntheticLookQueue.Count > 0 ? "scene -> player" : (body.LookTarget ? body.LookTarget.name : "random");
                    clip.Text = string.Format("Scene: {0} ({1})\nt={2:0.00}/{3:0.00}s | playing {4} | voice {5}\nlook: {6} | synthetic {7} | expression: {8}\nevents: {9} speak, {10} look, {11} gesture, {12} flex",
                        chosenConcept, chosenPath, speech.SceneTime, duration, speech.Playing, body.Voice && body.Voice.isPlaying, look,
                        body.SyntheticLookQueue.Count, body.CurrentExpression ?? "(none)", speakEvents, lookEvents, gestureEvents, flexEvents);
                });
                if (frames > 4 && !keepGoing) { finished = true; break; }
            }
            Require(played && finished, "The scene did not play end to end.");
            Require(speakEvents > 0 && sawVoice, "No baked voice line played in the scene.");
            Require(lookEvents > 0 && sawLook, "The scene's look-at did not override the interest system.");
            Require(gestureEvents == 0 || sawLayer, "No gesture/sequence layer played during the scene.");
            Require(flexEvents == 0 || sawFlex || sawExpression, "No flex animation played during the scene.");
            Require(sawExpression, "No face expression was active during the scene.");

            for (int wait = 0; wait < 20 && (body.Speech.Playing || body.SyntheticLookQueue.Count > 0); wait++)
                await Awaitable.NextFrameAsync();
            Require(!body.Speech.Playing, "The scene is still playing after its duration.");
            Require(body.SyntheticLookQueue.Count == 0, "Scene look-at targets were left behind after the scene ended.");
            var marker = Marker(citizen.transform.position + Quaternion.Euler(0, -55, 0) * Vector3.forward * 2.1f + Vector3.up * 1.45f);
            body.AddLookTarget(marker, 1f, 2f, .1f);
            for (int frame = 0; frame < 30; frame++)
            {
                await clip.Shot(cam, camLook, null, () =>
                {
                    if (body.LookTarget == marker) handedBackFrames++;
                    clip.Text = string.Format("Scene ended: interest system handed back\nlook target: {0} | queue {1} | synthetic {2}\nexpression: {3} | voice {4}",
                        body.LookTarget == marker ? "marker" : (body.LookTarget ? body.LookTarget.name : "random"), body.LookQueue.Count,
                        body.SyntheticLookQueue.Count, body.CurrentExpression ?? "(none)", body.Voice && body.Voice.isPlaying);
                });
            }
            Require(handedBackFrames > 4, "The interest system did not take over after the scene.");
        }
        Done.Add("scene: " + chosenConcept + " -> " + chosenPath + " (" + duration.ToString("0.00") + "s, " + speakEvents + " speak, " + lookEvents +
                 " look, " + gestureEvents + " gesture, " + flexEvents + " flex)");
        await Cut();
    }


    static string Resp(Expresser expresser) => expresser.LastResponse != null ? expresser.LastResponse.Value : "-";

    static async Task ClipChatter()
    {
        await Cut();
        TimedSemaphore.Friendlies.Release();
        PlacePlayer(new Vector3(0, 0, 3.2f), 180f);
        var a = Spawn(new Vector3(-.55f, 0, 0), 90f, Citizen.CitizenType.Downtrodden, head: 0);
        var b = Spawn(new Vector3(.55f, 0, 0), 270f, Citizen.CitizenType.Refugee, head: 2);
        await Ready(a);
        await Ready(b);
        bool asked = false;
        for (int attempt = 0; attempt < 200 && !asked; attempt++)
        {
            asked = (bool)SelectQuestionMethod.Invoke(a, null);
            if (!asked) await Awaitable.NextFrameAsync();
        }
        Require(asked, "Citizen A never asked a question (TLK_QUESTION had no response or no ally target).");
        Require(a.Expresser.LastConcept == Concepts.Question, "A spoke " + (a.Expresser.LastConcept ?? "nothing") + " instead of TLK_QUESTION.");
        float questionEnd = a.Expresser.SemaphoreAvailableTime;
        GPlayerAlly.DeferAllIdleSpeech(60f);

        bool sawSimultaneous = false, sawASpeaking = false, sawBSpeaking = false, bStarted = false;
        float bStart = -1f, questionStart = Time.time;
        Vector3 cam = new Vector3(0, 1.48f, 2.45f), camLook = new Vector3(0, 1.24f, 0);
        using (var clip = new Clip("chatter"))
        {
            bool done = false;
            for (int frame = 0; frame < 600 && !done; frame++)
            {
                await clip.Shot(cam, camLook, null, () =>
                {
                    var semaphore = TimedSemaphore.Friendlies;
                    bool aSpeaking = a.Expresser.IsSpeaking, bSpeaking = b.Expresser.IsSpeaking;
                    if (aSpeaking && bSpeaking) sawSimultaneous = true;
                    if (aSpeaking) sawASpeaking = true;
                    if (bSpeaking) sawBSpeaking = true;
                    if (semaphore.Owner != null && semaphore.Owner != (Object)a && semaphore.Owner != (Object)b) sawSimultaneous = true;
                    if (!bStarted && bSpeaking)
                    {
                        bStarted = true;
                        bStart = Time.time;
                    }
                    string owner = semaphore.Owner == null ? "none" : semaphore.Owner == (Object)a ? "A" : semaphore.Owner == (Object)b ? "B" : "other";
                    clip.Text = string.Format("Chatter: question -> answer (ai_playerally)\nt={0:0.00}s | A {1} speaking {2} ({3})\nB {4} speaking {5} ({6})\nsemaphore owner {7} | B waits for A + 0.2s\none speaker at a time: {8}",
                        Time.time - questionStart, a.Expresser.LastConcept ?? "-", aSpeaking, Resp(a.Expresser),
                        b.Expresser.LastConcept ?? "-", bSpeaking, Resp(b.Expresser), owner, !sawSimultaneous);
                    done = bStarted && bSpeaking == false && aSpeaking == false && frame > 4;
                });
                if (frame == 599) throw new FixtureFailure("The chatter exchange did not finish in time.");
            }
        }
        Require(!sawSimultaneous, "The semaphore was violated: both citizens spoke at once.");
        Require(sawASpeaking, "A never spoke its question.");
        Require(bStarted && sawBSpeaking, "B never answered.");
        Require(b.Expresser.LastConcept == Concepts.Answer, "B spoke " + (b.Expresser.LastConcept ?? "nothing") + " instead of TLK_ANSWER.");
        float gap = bStart - questionEnd;
        Require(gap >= .05f && gap <= .65f, "B answered " + gap.ToString("0.00") + "s after A; ai_playerally waits ~0.2s after A's line.");
        Done.Add("chatter: question " + a.Expresser.LastResponse.Value + " -> answer " + b.Expresser.LastResponse.Value + " (answer " + gap.ToString("0.00") + "s after A)");
        await Cut();
    }


    static void MeasureFootContact(StudioAnimator anim, StudioRig rig, Dictionary<int, (bool active, Vector3 last, List<float> slides, int contacts)> trackers,
        ref int contactFrames, ref int trackContacts)
    {
        var seq = anim.Current;
        if (seq == null) return;
        var lib = anim.Library;
        var anims = new int[4];
        var weights = new float[4];
        lib.SeqAnims(seq, anim.PoseParameters, anims, weights);
        int dominant = 0;
        for (int i = 1; i < 4; i++) if (weights[i] > weights[dominant]) dominant = i;
        var clipAnim = lib.Anims[anims[dominant]];
        for (int c = 0; c < lib.IKChains.Length; c++)
        {
            string chainName = lib.IKChains[c].name;
            if (chainName == null || !chainName.EndsWith("foot", StringComparison.OrdinalIgnoreCase)) continue;
            var links = lib.IKChains[c].links;
            if (links.Length < 3) continue;
            var foot = rig.Bone(lib.Bones[links[2]].name);
            if (!foot) continue;
            float weight = 0f;
            bool hasRule = false;
            foreach (var rule in clipAnim.ikRules)
                if (rule.chain == c && rule.type == 3) { hasRule = true; weight = Mathf.Max(weight, anim.IKRuleWeight(rule, anim.Cycle)); }
            if (!hasRule && (seq.flags & StudioAnimLibrary.Looping) != 0 && anim.GroundSpeed(seq.index) < .01f) weight = 1f;
            trackers.TryGetValue(c, out var tracker);
            var slides = tracker.slides ?? new List<float>();
            int contacts = tracker.contacts;
            if (weight >= .98f)
            {
                contacts++;
                trackContacts++;
                Vector3 position = foot.position;
                if (tracker.active)
                {
                    float slide = Vector2.Distance(new Vector2(position.x, position.z), new Vector2(tracker.last.x, tracker.last.z));
                    if (slide < .15f) { slides.Add(slide); contactFrames++; }
                }
                trackers[c] = (true, position, slides, contacts);
            }
            else trackers[c] = (false, Vector3.zero, slides, contacts);
        }
    }

    static float Median(List<float> values)
    {
        if (values.Count == 0) return -1f;
        var sorted = new List<float>(values);
        sorted.Sort();
        return sorted[sorted.Count / 2];
    }

    static void CheckProp(Citizen actor, string stage)
    {
        var hand = actor.Body.Rig.Bone("ValveBiped.Bip01_R_Hand");
        var rig = hand ? hand.GetComponentInChildren<StudioRig>() : null;
        Require(rig && rig.Face.Key.StartsWith("cit_prop_", StringComparison.Ordinal), stage + ": missing prop on hand");
        Require(rig.Renderers.Any(r => r.enabled && r.gameObject.activeInHierarchy && r.sharedMesh &&
            r.sharedMesh.vertexCount > 0 && r.sharedMaterial && MaterialTexture(r.sharedMaterial) &&
            Vector3.Distance(r.bounds.center, hand.position) < .65f), stage + ": no textured prop near the hand");
    }

    static Texture MaterialTexture(Material mat)
    {
        if (mat.HasProperty("_Base_Texture")) return mat.GetTexture("_Base_Texture");
        if (mat.HasProperty("_BaseMap")) return mat.GetTexture("_BaseMap");
        return null;
    }

    static async Task ClipLocomotion()
    {
        await Cut();
        AllySpeechManager.NoTalkDelay = true;
        PlacePlayer(new Vector3(0, 0, 12f), 180f);
        var citizen = Spawn(new Vector3(0, 0, 0), 0f, Citizen.CitizenType.Downtrodden, head: 7, think: false);
        await Ready(citizen);
        var body = citizen.Body;
        var anim = body.Animator;
        var agent = citizen.GetComponent<NavMeshAgent>();
        Require(agent != null && anim.FootIK, "The citizen has no NavMeshAgent or foot IK is off.");
        var trackers = new Dictionary<int, (bool active, Vector3 last, List<float> slides, int contacts)>();
        int contactFrames = 0, trackContacts = 0;
        float walkSpeed = 0f, runSpeed = 0f, crouchSpeed = 0f;
        float walkGround = 0f, runGround = 0f, crouchGround = 0f;
        Vector3 camOffset = new Vector3(.85f, 1.45f, 3.6f);
        float medianSlide = -1f;
        float turnStart = 0f, maxTurn = 0f, maxTurnStep = 0f, lastYaw = 0f;
        string idleExpression = null;
        int idleMoving = 0;

        using (var clip = new Clip("locomotion"))
        {
            async Task ShotAt(Func<string> text)
            {
                Vector3 p = citizen.transform.position;
                await clip.Shot(p + camOffset, p + Vector3.up * 1.0f, null, () =>
                {
                    MeasureFootContact(anim, body.Rig, trackers, ref contactFrames, ref trackContacts);
                    clip.Text = text();
                });
            }

            bool started = MoveTo(citizen, new Vector3(4.8f, 0, 0), "ACT_WALK", .15f);
            Require(started, "MoveTo(ACT_WALK) was rejected.");
            int walkMoving = 0;
            for (int frame = 0; frame < 56; frame++)
            {
                await ShotAt(() =>
                {
                    float speed = citizen.Velocity.magnitude;
                    float ground = anim.GroundSpeed();
                    walkSpeed = Mathf.Max(walkSpeed, speed);
                    if (citizen.Activity == "ACT_WALK" && speed > .15f)
                    {
                        walkMoving++;
                        walkGround = ground;
                        Require(Mathf.Abs(agent.speed - ground) < .4f, "Walk agent speed " + agent.speed.ToString("0.00") + " != animation ground speed " + ground.ToString("0.00"));
                    }
                    return string.Format("Locomotion: WALK (ACT_WALK)\nspeed {0:0.00} m/s | anim ground speed {1:0.00} | activity {2}\nfoot contact frames {3} | planted foot median slide {4}\nfoot IK {5}",
                        speed, ground, citizen.Activity, contactFrames, medianSlide < 0 ? "(measuring)" : medianSlide.ToString("0.000") + " m", anim.FootIK);
                });
            }
            Require(walkMoving > 15, "ACT_WALK hardly moved (" + walkMoving + " moving frames).");
            Require(walkSpeed > .4f && walkSpeed < 2.5f, "Walk speed is wrong: " + walkSpeed.ToString("0.00"));

            MoveTo(citizen, new Vector3(10.5f, 0, 0), "ACT_RUN", .15f);
            int runMoving = 0;
            for (int frame = 0; frame < 40; frame++)
            {
                await ShotAt(() =>
                {
                    float speed = citizen.Velocity.magnitude;
                    float ground = anim.GroundSpeed();
                    runSpeed = Mathf.Max(runSpeed, speed);
                    if (speed > .15f)
                    {
                        Require(citizen.Activity == "ACT_RUN" && anim.Current.activity == citizen.Activity, "Stale locomotion " + citizen.Activity);
                        Require(ground > .05f && Mathf.Abs(agent.speed - ground) < .01f, "Run ground speed mismatch " + agent.speed + " vs " + ground);
                        Require(Mathf.Abs(anim.StrideRate * ground - speed) < .1f, "Run cycle drifted from actual travel");
                        runMoving++; runGround = ground;
                    }
                    return string.Format("Locomotion: RUN (ACT_RUN)\nspeed {0:0.00} m/s | anim ground speed {1:0.00} | activity {2}\ncontact frames {3} | run > walk: {4}",
                        speed, ground, citizen.Activity, contactFrames, runSpeed > walkSpeed * 1.1f);
                });
            }
            Require(runMoving > 8, "ACT_RUN hardly moved (" + runMoving + " moving frames).");
            Require(runSpeed > walkSpeed * 1.1f, "Run speed " + runSpeed.ToString("0.00") + " is not faster than walk " + walkSpeed.ToString("0.00"));

            Vector3 here = citizen.transform.position;
            bool crouchStarted = MoveTo(citizen, new Vector3(Mathf.Max(0.5f, here.x - 3.0f), 0, 0), "ACT_WALK_CROUCH", .15f);
            Require(crouchStarted, "MoveTo(ACT_WALK_CROUCH) was rejected.");
            int crouchMoving = 0;
            for (int frame = 0; frame < 40; frame++)
            {
                await ShotAt(() =>
                {
                    float speed = citizen.Velocity.magnitude;
                    float ground = anim.GroundSpeed();
                    crouchSpeed = Mathf.Max(crouchSpeed, speed);
                    if (citizen.Activity == "ACT_WALK_CROUCH" && speed > .1f) { crouchMoving++; crouchGround = ground; }
                    return string.Format("Locomotion: CROUCH-WALK (ACT_WALK_CROUCH)\nspeed {0:0.00} m/s | anim ground speed {1:0.00} | activity {2}\ncontact frames {3} | crouch slower than walk: {4}",
                        speed, ground, citizen.Activity, contactFrames, crouchSpeed < walkSpeed);
                });
            }
            Require(crouchMoving > 8, "ACT_WALK_CROUCH did not play/move (" + crouchMoving + " frames, activity " + citizen.Activity + ").");
            Require(crouchGround > .05f && crouchGround < walkGround, "Crouch ground speed " + crouchGround.ToString("0.00") + " is not between 0 and walk " + walkGround.ToString("0.00"));

            lastYaw = citizen.transform.eulerAngles.y;
            turnStart = lastYaw;
            int easingFrames = 0;
            Vector3 behind = citizen.transform.position + citizen.transform.forward * -3.0f;
            MoveTo(citizen, behind, "ACT_RUN", .15f);
            for (int frame = 0; frame < 40; frame++)
            {
                await ShotAt(() =>
                {
                    float yaw = citizen.transform.eulerAngles.y;
                    float step = Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw));
                    lastYaw = yaw;
                    if (maxTurn > 130 && step > .01f && step < maxTurnStep * .8f) easingFrames++;
                    maxTurnStep = Mathf.Max(maxTurnStep, step);
                    maxTurn = Mathf.Max(maxTurn, Mathf.Abs(Mathf.DeltaAngle(turnStart, yaw)));
                    return string.Format("Locomotion: TURN (reverse direction)\nyaw {0:0.0} deg | turned {1:0.0} | per-frame {2:0.0} (speed 250 deg/s)\nactivity {3} | speed {4:0.00}",
                        yaw, maxTurn, step, citizen.Activity, citizen.Velocity.magnitude);
                });
            }
            Require(easingFrames >= 2, "Turn never eased into the final bearing");
            Require(maxTurn > 100f, "Turn only rotated " + maxTurn.ToString("0") + " degrees.");
            Require(maxTurnStep < 18f, "Turning stepped " + maxTurnStep.ToString("0.0") + " degrees in one frame (more than yawSpeed * dt).");

            var stopMoving = typeof(GActor).GetMethod("StopMoving", Private);
            stopMoving.Invoke(citizen, null);
            for (int frame = 0; frame < 20; frame++)
            {
                await ShotAt(() =>
                {
                    idleMoving++;
                    if (citizen.Activity == "ACT_IDLE" && citizen.Velocity.magnitude < .05f) idleMoving++;
                    return string.Format("Locomotion: IDLE (ACT_IDLE)\nactivity {0} | speed {1:0.00} | state {2}\ncontact frames {3} (feet planted on the floor)",
                        citizen.Activity, citizen.Velocity.magnitude, citizen.State, contactFrames);
                });
            }
            Require(idleMoving > 20, "StopMoving did not settle into ACT_IDLE (activity " + citizen.Activity + ").");
            idleExpression = body.CurrentExpression;
            ForceState(citizen, GActor.NpcState.Alert);
            string alertExpression = null;
            for (int frame = 0; frame < 16; frame++)
            {
                await ShotAt(() =>
                {
                    alertExpression = body.CurrentExpression;
                    return string.Format("Locomotion: IDLE -> ALERT\nstate {0} | activity {1} | expression {2}\nfeet contact frames {3} | foot slide median {4}",
                        citizen.State, citizen.Activity, body.CurrentExpression ?? "(none)", contactFrames, medianSlide < 0 ? "(measuring)" : medianSlide.ToString("0.000") + " m");
                });
            }
            Require(citizen.State == GActor.NpcState.Alert, "Citizen did not enter the Alert state.");
            Require(alertExpression != null && alertExpression != idleExpression, "Alert did not change the face expression (" + idleExpression + " -> " + alertExpression + ").");

            var slides = new List<float>();
            foreach (var tracker in trackers.Values) slides.AddRange(tracker.slides);
            medianSlide = Median(slides);
            Require(trackContacts > 30 && contactFrames > 15, "Foot contact was not detected enough (contact frames " + contactFrames + ", contacts " + trackContacts + ").");
            Require(medianSlide >= 0f && medianSlide < .02f, "Feet slid while planted: median " + medianSlide.ToString("0.000") + " m per frame.");

            var ready = typeof(GPlayerCompanion).GetProperty("CurrentReadiness");
            var walk = typeof(GPlayerCompanion).GetProperty("WalkActivity", Private);
            var run = typeof(GPlayerCompanion).GetProperty("RunActivity", Private);
            foreach (var kind in new[] { GPlayerCompanion.WeaponKind.Pistol, GPlayerCompanion.WeaponKind.Smg1, GPlayerCompanion.WeaponKind.Ar2, GPlayerCompanion.WeaponKind.Rpg })
            {
                await Cut();
                var runner = Spawn(Vector3.zero, 90, Citizen.CitizenType.Rebel, weapon: kind, head: 1, think: false);
                await Ready(runner);
                var motor = runner.GetComponent<NavMeshAgent>();
                var animation = runner.Body.Animator;
                CheckProp(runner, "Idle " + kind);
                foreach (bool running in new[] { false, true })
                {
                    ready.SetValue(runner, running ? GPlayerCompanion.Readiness.Agitated : GPlayerCompanion.Readiness.Stimulated);
                    string selected = (string)(running ? run : walk).GetValue(runner);
                    Require(MoveTo(runner, Vector3.right * (running ? 10 : 4), selected), "No path for " + selected);
                    int movingSamples = 0;
                    for (int i = 0; i < 24; i++)
                    {
                        Vector3 center = runner.transform.position + Vector3.up * .9f;
                        await clip.Shot(center + new Vector3(1.15f, .35f, 2.85f), center, null, () =>
                        {
                            CheckProp(runner, selected);
                            float speed = runner.Velocity.magnitude, nominal = animation.GroundSpeed();
                            if (speed > .2f)
                            {
                                movingSamples++;
                                Require(animation.Current.activity.StartsWith(running ? "ACT_RUN" : "ACT_WALK", StringComparison.Ordinal),
                                    "Stale " + animation.Current.activity + " while moving in " + selected);
                                Require(nominal > .05f && Mathf.Abs(motor.speed - nominal) < .01f &&
                                    Mathf.Abs(animation.StrideRate * nominal - speed) < .1f, "Stride mismatch for " + selected);
                            }
                            clip.Text = kind + " | " + runner.Activity + " | " + speed.ToString("0.00") + " m/s";
                        });
                    }
                    Require(movingSamples > 8, "Not enough travel for " + selected);
                }
            }
        }
        Done.Add("locomotion: walk " + walkSpeed.ToString("0.00") + " m/s, run " + runSpeed.ToString("0.00") + " m/s, crouch " + crouchSpeed.ToString("0.00") +
                 " m/s, turn " + maxTurn.ToString("0") + " deg, planted foot slide median " + medianSlide.ToString("0.000") + " m over " + contactFrames + " contact frames");
        await Cut();
    }

    static float FlatDist(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));


    static async Task CheckRocketSafety()
    {
        await Cut();
        var target = SpawnEnemy(Vector3.right * 28);
        var rebel = Spawn(Vector3.zero, 90, Citizen.CitizenType.Rebel, weapon: GPlayerCompanion.WeaponKind.Rpg, head: 1);
        await Ready(rebel);
        async Task Step(int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                await Awaitable.NextFrameAsync();
                TickThinkers();
            }
        }
        PlacePlayer(target.transform.position + Vector3.forward * 2, 0);
        await Step(36);
        Require(rebel.Enemy == target.transform && !Object.FindAnyObjectByType<Rocket>(), "RPG pre-launch safety failed.");
        PlacePlayer(Vector3.forward * 10, 0);
        Rocket rocket = null;
        for (int i = 0; !rocket && i < 80; i++)
        {
            await Step(1);
            rocket = Object.FindAnyObjectByType<Rocket>();
        }
        Require(rocket, "RPG never fired after player left the blast zone.");
        var wall = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
        wall.transform.position = new Vector3(20, 1, 0);
        wall.transform.localScale = new Vector3(1, 8, 8);
        await Step(4);
        var laser = typeof(Rocket).GetField("laserOn", Private);
        Require(!(bool)laser.GetValue(rocket), "RPG guided through an occluder.");
        wall.SetActive(false);
        await Step(4);
        Require((bool)laser.GetValue(rocket), "RPG did not reacquire its target.");
        PlacePlayer(target.transform.position + Vector3.forward * 2, 0);
        await Step(6);
        Require(rocket && rocket.rb.velocity.y > 0 && rocket.targetPosition.y > 4, "RPG failed to divert above the player.");
        Object.Destroy(rocket.gameObject);
        Done.Add("RPG: held fire near player, lost and regained guidance, diverted upward after launch");
    }

    static async Task ClipRocket(bool air, GameObject prefab)
    {
        await Cut();
        string name = air ? "rpg-gunship" : "rpg-moving";
        using var clip = new Clip(name);
        Vector3 start = new Vector3(air ? 29 : 22, air ? 8 : 0, -3);
        GNPC target;
        if (air)
        {
            Require(prefab, "Missing Gunship_P");
            var ship = Track(Object.Instantiate(prefab, start, Quaternion.Euler(0, 180, 0)));
            foreach (var rb in ship.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
            foreach (var audio in ship.GetComponentsInChildren<AudioSource>(true)) audio.enabled = false;
            target = ship.AddComponent<GPhys.Types.Objects.FlyingNPCs.GunShip>();
            target.IsDangerous = true;
        }
        else target = SpawnEnemy(start);
        var rebel = Spawn(Vector3.zero, 90, Citizen.CitizenType.Rebel, weapon: GPlayerCompanion.WeaponKind.Rpg, head: 1);
        await Ready(rebel);
        target.maxHealth = 1000;
        target.SetHealth(1000);
        ExplosiveObject.LastImpact = null;
        var marker = Track(GameObject.CreatePrimitive(PrimitiveType.Sphere));
        marker.GetComponent<Collider>().enabled = false;
        marker.transform.localScale = Vector3.one * .26f;
        marker.GetComponent<Renderer>().material.color = new Color(1,.65f,.03f);
        marker.SetActive(false);
        var path = Track(new GameObject("Recorded rocket path")).AddComponent<LineRenderer>();
        path.material = new Material(Shader.Find("Sprites/Default"));
        path.startColor = path.endColor = new Color(1,.68f,.09f);
        path.startWidth = path.endWidth = .065f;
        path.positionCount = 0;
        int launch = -1, impact = -1, updates = 0;
        Vector3 previous = Vector3.zero, launchPos = Vector3.zero, launchAim = Vector3.zero;
        float change = 0, initialAngle = 0;
        for (int frame = 0; frame < 150; frame++)
        {
            if (impact < 0 && !ExplosiveObject.LastImpact) target.transform.position = start + Vector3.forward * (frame * .05f * (air ? 3 : 2));
            Physics.SyncTransforms();
            Vector3 center = target.WorldSpaceCenter();
            Vector3 look = new Vector3(start.x * .49f, center.y * .5f + .4f, 0);
            Vector3 camera = look + new Vector3(-start.x * .28f, air ? 5 : 10, start.x * .53f);
            await clip.Shot(camera, look, null, () =>
            {
                var rocket = Object.FindAnyObjectByType<Rocket>();
                if (rocket)
                {
                    if (launch < 0)
                    {
                        launch = frame;
                        launchPos = rocket.transform.position;
                        launchAim = rocket.transform.forward;
                        initialAngle = Vector3.Angle(launchAim, center - launchPos);
                    }
                    if (previous != rocket.targetPosition) updates++;
                    previous = rocket.targetPosition;
                    change = Mathf.Max(change, Vector3.Angle(launchAim, rocket.transform.forward));
                    marker.SetActive(true);
                    marker.transform.position = rocket.transform.position;
                    path.positionCount++;
                    path.SetPosition(path.positionCount - 1, marker.transform.position);
                }
                if (impact < 0 && ExplosiveObject.LastImpact)
                {
                    impact = frame;
                    marker.transform.position = ExplosiveObject.ImpactPosition;
                    marker.transform.localScale = Vector3.one * .65f;
                    Thinkers.Remove(rebel);
                }
                bool hit = ExplosiveObject.LastImpact && ExplosiveObject.LastImpact.GetComponentInParent<GNPC>() == target;
                string status = impact >= 0 ? (hit ? "DIRECT HIT" : "Other impact") : launch < 0 ? "Acquiring" : "Guiding";
                clip.Text = $"Rebel RPG  /  {(air ? "Gunship" : "Moving target")}  /  {status}\nAim updates {updates}    Turn {change:F1} deg    Target HP {target.CurrentHealth:F0}";
            });
            if (impact >= 0 && frame - impact >= 15) break;
        }
        string report = $"{name}: launch {launch}, impact {impact}, contact {ExplosiveObject.LastImpact?.name}, HP {target.CurrentHealth}, updates {updates}, initial angle {initialAngle:F1}, turn {change:F1}";
        Done.Add(report);
        Require(launch >= 0 && updates > 2 && change > 1 && (!air || initialAngle > 3), report);
        Require(impact >= 0 && Mathf.Approximately(target.CurrentHealth, 800) && ExplosiveObject.LastImpact.GetComponentInParent<GNPC>() == target, report);
        await Cut();
    }

    static async Task ClipGunshipSquad(GameObject prefab)
    {
        await Cut();
        using var clip = new Clip("rpg-gunship-squad");
        Require(prefab, "Gunship_P is missing from the bundle.");
        var ship = Track(Object.Instantiate(prefab, new Vector3(14f, 9f, 9f), Quaternion.Euler(0, 180, 0)));
        var shipCollider = ship.GetComponent<Collider>() ?? ship.AddComponent<BoxCollider>();
        var shipNpc = ship.AddComponent<GunShip>();
        shipNpc.IsDangerous = true;
        shipNpc.maxHealth = 1200f;
        shipNpc.SetHealth(1200f);
        foreach (var particle in ship.GetComponentsInChildren<ParticleSystem>(true)) particle.Play(true);
        foreach (var source in ship.GetComponentsInChildren<AudioSource>(true)) source.enabled = true;

        var rebels = new List<Citizen>();
        for (int i = 0; i < 3; i++)
            rebels.Add(Spawn(new Vector3(-4f + i * 2.4f, 0, -4f), 35f, Citizen.CitizenType.Rebel,
                weapon: GPlayerCompanion.WeaponKind.Rpg, head: i));
        foreach (var rebel in rebels) await Ready(rebel);

        var brain = ship.AddComponent<GunshipFixtureBrain>();
        brain.Targets = rebels;
        brain.Ship = shipNpc;
        brain.EffectSystems = ship.GetComponentsInChildren<ParticleSystem>(true);
        var path = Track(new GameObject("Gunship cannon tracer")).AddComponent<LineRenderer>();
        path.material = new Material(Shader.Find("Sprites/Default"));
        path.startColor = new Color(1f, .18f, .04f, .9f); path.endColor = new Color(1f, .8f, .16f, .05f);
        path.startWidth = .08f; path.endWidth = .015f; path.positionCount = 2; path.enabled = false;
        brain.Tracer = path;

        int launched = 0, intercepted = 0, impacts = 0, cannonBursts = 0;
        for (int frame = 0; frame < 360; frame++)
        {
            var center = shipNpc.WorldSpaceCenter();
            Vector3 cam = center + new Vector3(-17f, 8.5f, -19f);
            await clip.Shot(cam, center, null, () =>
            {
                var rockets = Rocket.activeRockets;
                launched = Mathf.Max(launched, rockets.Count + brain.RocketsSeen);
                intercepted = brain.Intercepts;
                cannonBursts = brain.CannonBursts;
                if (shipNpc.CurrentHealth < 1200f) impacts++;
                clip.Text = $"REAL GUNSHIP PREFAB + EFFECTS  |  3 RPG REBELS\nGunship AI driver: cannon {cannonBursts}  |  rockets launched {launched}  |  intercepted {intercepted}\nGunship HP {shipNpc.CurrentHealth:0}/1200  |  Rebel rockets active {rockets.Count}  |  impacts {impacts}";
            });
            if (shipNpc.IsDead) break;
        }
        string report = $"gunship squad: {launched} rockets, {intercepted} intercepted, {cannonBursts} cannon bursts, HP {shipNpc.CurrentHealth:0}/1200";
        Done.Add(report);
        Require(launched >= 3, report);
        Require(intercepted >= 1, report);
        Require(cannonBursts >= 3, report);
        Require(shipNpc.CurrentHealth < 1200f, report);
    }

    static async Task ClipCombat()
    {
        await Cut();
        AllySpeechManager.NoTalkDelay = true;
        using (var clip = new Clip("combat"))
        {
            async Task CutStage()
            {
                ClearOwned();
                AllySpeechManager.NoTalkDelay = true;
                PlacePlayer(new Vector3(0, 0, 10f), 0f);
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
            }
            async Task ShootStage(string label, GPlayerCompanion.WeaponKind kind, BulletType expected, Vector3 enemyPos, Vector3 cam, Vector3 look)
            {
                await CutStage();
                var rebel = Spawn(new Vector3(0, 0, 0), 90f, Citizen.CitizenType.Rebel, weapon: kind, head: 1);
                var enemy = SpawnEnemy(enemyPos, 180f);
                await Ready(rebel);
                enemy.SetHealth(enemy.maxHealth);
                int maxShots = 0, attackFrames = 0;
                bool typeOk = true;
                for (int frame = 0; frame < 72; frame++)
                {
                    await clip.Shot(cam, look, null, () =>
                    {
                        CheckProp(rebel, rebel.Activity);
                        var mine = ShootLibrary.Instance.Shots.Where(s => s.owner == rebel.transform).ToList();
                        maxShots = Mathf.Max(maxShots, mine.Count);
                        if (mine.Count > 0 && mine.Any(s => s.type != expected)) typeOk = false;
                        if (rebel.Activity != null && rebel.Activity.StartsWith("ACT_RANGE_ATTACK", StringComparison.Ordinal)) attackFrames++;
                        clip.Text = string.Format("Combat: {0} ({1} bullets)\nstate {2} | activity {3} | shots {4} | clip {5}/{6}\nbullet type ok: {7} | enemy hp {8:0}",
                            label, expected, rebel.State, rebel.Activity, mine.Count, WeaponFieldInt(rebel, "Clip"), WeaponFieldInt(rebel, "MaxClip"), typeOk, enemy.CurrentHealth);
                    });
                    if (frame == 71 && maxShots == 0) throw new FixtureFailure(label + ": no shots in 72 frames.");
                }
                Require(rebel.State == GActor.NpcState.Combat, label + ": the rebel never entered combat.");
                Require(maxShots > 0, label + ": the rebel fired no shots.");
                Require(typeOk, label + ": the rebel fired the wrong BulletType (expected " + expected + ").");
                Require(attackFrames > 0, label + ": ACT_RANGE_ATTACK_* never played.");
                Require(WeaponFieldInt(rebel, "Clip") < WeaponFieldInt(rebel, "MaxClip") || maxShots >= WeaponFieldInt(rebel, "MaxClip"), label + ": the clip never went down.");
                Done.Add("combat " + label + ": " + maxShots + " shots, " + expected + ", " + attackFrames + " attack frames");
            }
            await ShootStage("SMG1", GPlayerCompanion.WeaponKind.Smg1, BulletType.Pistol, new Vector3(3.1f, 0, .2f), new Vector3(1.5f, 1.65f, 3.8f), new Vector3(1.5f, 1.0f, 0));
            await ShootStage("AR2", GPlayerCompanion.WeaponKind.Ar2, BulletType.AR2, new Vector3(3.2f, 0, .25f), new Vector3(1.5f, 1.65f, 3.8f), new Vector3(1.5f, 1.0f, 0));
            await ShootStage("Pistol", GPlayerCompanion.WeaponKind.Pistol, BulletType.Pistol, new Vector3(2.8f, 0, .2f), new Vector3(1.4f, 1.65f, 3.7f), new Vector3(1.4f, 1.0f, 0));

            await CutStage();
            {
                var rebel = Spawn(new Vector3(0, 0, 0), 90f, Citizen.CitizenType.Rebel, weapon: GPlayerCompanion.WeaponKind.Rpg, head: 1);
                var strider = await SpawnStriderTarget(new Vector3(11f, 14.5f, 0), 180f);
                await Ready(rebel);
                float startHp = strider.CurrentHealth;
                bool sawAttack = false, sawRocket = false, rocketHit = false;
                float closest = float.MaxValue;
                Vector3 cam = new Vector3(5.5f, 7.5f, 19f), look = new Vector3(5.5f, 7.5f, 0f);
                for (int frame = 0; frame < 160; frame++)
                {
                    await clip.Shot(cam, look, null, () =>
                    {
                        CheckProp(rebel, "RPG " + rebel.Activity);
                        if (rebel.Activity == "ACT_RANGE_ATTACK_RPG" || rebel.Activity == "ACT_GESTURE_RANGE_ATTACK_RPG") sawAttack = true;
                        var rocket = UnityEngine.Object.FindAnyObjectByType<Rocket>();
                        if (rocket)
                        {
                            sawRocket = true;
                            closest = Mathf.Min(closest, Vector3.Distance(rocket.transform.position, strider.WorldSpaceCenter()));
                        }
                        if (strider.CurrentHealth < startHp - 100f) rocketHit = true;
                        clip.Text = string.Format("Combat: Rebels can use RPG on a Strider (ACT_RANGE_ATTACK_RPG)\nstate {0} | activity {1} | weapon {2}\nrocket spawned {3} | closest to Strider {4} m\nStrider hp {5:0}/{6:0} (started {7:0})",
                            rebel.State, rebel.Activity, GPlayerCompanion.WeaponKind.Rpg, sawRocket, closest < 999 ? closest.ToString("0.0") : "(none)",
                            strider.CurrentHealth, strider.maxHealth, startHp);
                    });
                    if (rocketHit && frame > 20) break;
                }
                Require(rebel.State == GActor.NpcState.Combat, "RPG stage: the rebel never entered combat.");
                Require(sawAttack, "RPG stage: ACT_RANGE_ATTACK_RPG never played.");
                Require(sawRocket, "RPG stage: no Rocket was launched.");
                Require(rocketHit, "RPG stage: the rocket did not blast the Strider (hp " + strider.CurrentHealth + ").");
                Done.Add("combat RPG vs Strider: rocket launched, Strider hp " + startHp + " -> " + strider.CurrentHealth);
            }

            await CutStage();
            {
                var rebel = Spawn(new Vector3(0, 0, 0), 90f, Citizen.CitizenType.Rebel, weapon: GPlayerCompanion.WeaponKind.Smg1, head: 2);
                var enemy = SpawnEnemy(new Vector3(3.4f, 0, .1f), 180f);
                await Ready(rebel);
                for (int i = 0; i < 50 && !ShootLibrary.Instance.Shots.Any(s => s.owner == rebel.transform); i++)
                {
                    await Awaitable.NextFrameAsync();
                    TickThinkers();
                }
                Require(ShootLibrary.Instance.Shots.Any(s => s.owner == rebel.transform), "Reload stage: the rebel never fired first.");
                SetWeaponClip(rebel, 0);
                int maxClip = WeaponFieldInt(rebel, "MaxClip");
                bool sawReload = false, sawInCover = false, sawCoverActivity = false;
                int reloadedAt = -1;
                Vector3 cam = new Vector3(1.6f, 1.8f, 4.3f), look = new Vector3(1.4f, .95f, 0);
                for (int frame = 0; frame < 240; frame++)
                {
                    await clip.Shot(cam, look, null, () =>
                    {
                        if (rebel.Activity != null && rebel.Activity.StartsWith("ACT_RELOAD", StringComparison.Ordinal))
                        {
                            CheckProp(rebel, rebel.Activity);
                            sawReload = true;
                        }
                        if (rebel.Activity != null && rebel.Activity.StartsWith("ACT_COVER", StringComparison.Ordinal)) sawCoverActivity = true;
                        if ((bool)InCoverField.GetValue(rebel)) sawInCover = true;
                        if (reloadedAt < 0 && WeaponFieldInt(rebel, "Clip") >= maxClip) reloadedAt = frame;
                        clip.Text = string.Format("Combat: reload + cover (SMG1)\nstate {0} | activity {1} | clip {2}/{3}\nin cover {4} | reload played {5} | shots {6}\ncover activity {7}",
                            rebel.State, rebel.Activity, WeaponFieldInt(rebel, "Clip"), maxClip, InCoverField.GetValue(rebel), sawReload,
                            ShootLibrary.Instance.Shots.Count(s => s.owner == rebel.transform), sawCoverActivity);
                    });
                    if (reloadedAt >= 0 && frame > reloadedAt + 10) break;
                    if (frame == 239) throw new FixtureFailure("Reload stage: clip never refilled (clip " + WeaponFieldInt(rebel, "Clip") + ", activity " + rebel.Activity + ").");
                }
                Require(sawReload || sawInCover || sawCoverActivity, "Reload stage: neither cover nor reload was observed.");
                Require(reloadedAt >= 0, "Reload stage: the clip never refilled.");
                Done.Add("combat reload: reload activity " + sawReload + ", cover " + (sawInCover || sawCoverActivity) + ", refilled at frame " + reloadedAt);
            }

            await CutStage();
            {
                var rebel = Spawn(new Vector3(0, 0, 0), 90f, Citizen.CitizenType.Rebel, weapon: GPlayerCompanion.WeaponKind.Smg1, head: 3);
                var enemy = SpawnEnemy(new Vector3(1.05f, 0, 0), 180f);
                await Ready(rebel);
                float startHp = enemy.CurrentHealth;
                bool sawSwing = false;
                Vector3 cam = new Vector3(.6f, 1.5f, 3.1f), look = new Vector3(.6f, 1.05f, 0);
                for (int frame = 0; frame < 100; frame++)
                {
                    await clip.Shot(cam, look, null, () =>
                    {
                        if (rebel.Activity == "ACT_MELEE_ATTACK_SWING") sawSwing = true;
                        clip.Text = string.Format("Combat: kick / melee (ACT_MELEE_ATTACK_SWING)\nstate {0} | activity {1} | swing seen {2}\nenemy hp {3:0}/{4:0} (melee hit event 3001)",
                            rebel.State, rebel.Activity, sawSwing, enemy.CurrentHealth, enemy.maxHealth);
                    });
                    if (sawSwing && enemy.CurrentHealth <= startHp - 10f && frame > 25) break;
                }
                Require(sawSwing, "Kick stage: ACT_MELEE_ATTACK_SWING never played.");
                Require(enemy.CurrentHealth <= startHp - 10f, "Kick stage: the kick did no damage (enemy hp " + enemy.CurrentHealth + ").");
                Done.Add("combat kick: ACT_MELEE_ATTACK_SWING, enemy hp " + startHp + " -> " + enemy.CurrentHealth);
            }

            await CutStage();
            {
                PlacePlayer(new Vector3(0, 0, 1.5f), 180f);
                GTHealth.Instance.maxHealth = 100f;
                GTHealth.Instance.currentHealth = 20f;
                var ally = Spawn(new Vector3(1.05f, 0, .45f), 180f, Citizen.CitizenType.Rebel, head: 4);
                var medic = Spawn(new Vector3(0, 0, 0), 0f, Citizen.CitizenType.Rebel, medic: true, weapon: GPlayerCompanion.WeaponKind.Smg1, head: 5);
                await Ready(ally);
                await Ready(medic);
                ally.SetHealth(15f);
                float playerStart = GTHealth.Instance.currentHealth, allyStart = ally.Health;
                int playerHealFrame = -1, allyHealFrame = -1;
                bool sawHeal = false;
                Vector3 cam = new Vector3(2.6f, 1.55f, 3.6f), look = new Vector3(.35f, 1.0f, .75f);
                for (int frame = 0; frame < 260; frame++)
                {
                    await clip.Shot(cam, look, null, () =>
                    {
                        if (medic.Activity == "ACT_CIT_HEAL") sawHeal = true;
                        if (playerHealFrame < 0 && GTHealth.Instance.currentHealth > playerStart) playerHealFrame = frame;
                        if (allyHealFrame < 0 && ally.Health > allyStart) allyHealFrame = frame;
                        clip.Text = string.Format("Combat: medic heals (ACT_CIT_HEAL / AE_CITIZEN_HEAL)\nmedic activity {0} | heal gesture seen {1}\nplayer {2:0} -> {3:0} (frame {4}) | ally {5:0} -> {6:0} (frame {7})\nplayer healed first: {8}",
                            medic.Activity, sawHeal, playerStart, GTHealth.Instance.currentHealth, playerHealFrame, allyStart, ally.Health, allyHealFrame,
                            playerHealFrame >= 0 && allyHealFrame >= 0 && playerHealFrame < allyHealFrame);
                    });
                    if (playerHealFrame >= 0 && allyHealFrame >= 0 && frame > Mathf.Max(playerHealFrame, allyHealFrame) + 10) break;
                }
                Require(sawHeal, "Medic: ACT_CIT_HEAL never played.");
                Require(playerHealFrame >= 0, "Medic: the hurt player was not healed (" + GTHealth.Instance.currentHealth + ").");
                Require(allyHealFrame >= 0, "Medic: the hurt ally was not healed (" + ally.Health + ").");
                Require(playerHealFrame < allyHealFrame, "Medic: the ally was healed before the player.");
                Done.Add("combat medic: player 20 -> " + GTHealth.Instance.currentHealth + " first, ally 15 -> " + ally.Health);
            }

            await CutStage();
            {
                PlacePlayer(new Vector3(0, 0, 1.5f), 180f);
                var gunner = Spawn(new Vector3(.8f, 0, .5f), 180f, Citizen.CitizenType.Rebel, weapon: GPlayerCompanion.WeaponKind.Smg1, head: 6);
                var ammo = Spawn(new Vector3(0, 0, 0), 0f, Citizen.CitizenType.Rebel, ammo: true, head: 7);
                await Ready(gunner);
                await Ready(ammo);
                SetWeaponClip(gunner, 2);
                int maxClip = WeaponFieldInt(gunner, "MaxClip");
                bool sawHeal = false, refilled = false;
                int refillFrame = -1;
                Vector3 cam = new Vector3(2.5f, 1.55f, 3.5f), look = new Vector3(.3f, 1.0f, .75f);
                for (int frame = 0; frame < 170; frame++)
                {
                    await clip.Shot(cam, look, null, () =>
                    {
                        if (ammo.Activity == "ACT_CIT_HEAL") sawHeal = true;
                        if (!refilled && WeaponFieldInt(gunner, "Clip") >= maxClip) { refilled = true; refillFrame = frame; }
                        clip.Text = string.Format("Combat: ammo resupplier (ACT_CIT_HEAL / AE_CITIZEN_HEAL)\nactivity {0} | gesture seen {1}\ngunner clip {2}/{3} (started at 2) | refilled {4}",
                            ammo.Activity, sawHeal, WeaponFieldInt(gunner, "Clip"), maxClip, refilled);
                    });
                    if (refilled && frame > refillFrame + 8) break;
                }
                Require(sawHeal, "Ammo resupplier never played ACT_CIT_HEAL.");
                Require(refilled, "Ammo resupplier did not refill the nearby rebel's clip (still " + WeaponFieldInt(gunner, "Clip") + "/" + maxClip + ").");
                Done.Add("combat ammo: gunner clip 2 -> " + WeaponFieldInt(gunner, "Clip") + "/" + maxClip);
            }

            await CutStage();
            {
                PlacePlayer(new Vector3(0, 0, 12f), 0f);
                var victim = Spawn(new Vector3(0, 0, 0), 0f, Citizen.CitizenType.Downtrodden, head: 8);
                var zombie = SpawnEnemy(new Vector3(2.3f, 0, 0), 0f, 500f);
                await Ready(victim);
                float startDist = FlatDist(victim.transform.position, zombie.transform.position);
                float maxDist = startDist;
                bool enteredCombat = false;
                for (int frame = 0; frame < 80; frame++)
                {
                    Vector3 mid = Vector3.Lerp(victim.transform.position, zombie.transform.position, .5f);
                    Vector3 cam = mid + new Vector3(0, 2.0f, 5.6f), look = mid + Vector3.up * .8f;
                    await clip.Shot(cam, look, null, () =>
                    {
                        if (victim.State == GActor.NpcState.Combat) enteredCombat = true;
                        float d = FlatDist(victim.transform.position, zombie.transform.position);
                        maxDist = Mathf.Max(maxDist, d);
                        clip.Text = string.Format("Combat: downtrodden flees a hostile zombie\nstate {0} | activity {1} | readiness {2}\ndistance from zombie {3:0.00} m (started {4:0.00}) | fleeing {5}",
                            victim.State, victim.Activity, victim.CurrentReadiness, d, startDist, maxDist > startDist + .3f);
                    });
                }
                Require(enteredCombat, "Downtrodden did not react to the zombie as a hostile.");
                Require(maxDist > startDist + 1.0f, "Downtrodden did not flee the zombie (distance " + startDist.ToString("0.00") + " -> " + maxDist.ToString("0.00") + ").");
                Done.Add("combat flee: downtrodden " + startDist.ToString("0.0") + "m -> " + maxDist.ToString("0.0") + "m from zombie");
            }
        }
        await Cut();
    }


    static async Task ClipSquad()
    {
        await Cut();
        AllySpeechManager.NoTalkDelay = true;
        PlacePlayer(new Vector3(0, 0, -1.5f), 0f);
        var a = Spawn(new Vector3(1.15f, 0, .7f), 180f, Citizen.CitizenType.Rebel, head: 1);
        var b = Spawn(new Vector3(-1.15f, 0, .7f), 180f, Citizen.CitizenType.Rebel, head: 2);
        var medic = Spawn(new Vector3(0, 0, 1.5f), 180f, Citizen.CitizenType.Rebel, medic: true, weapon: GPlayerCompanion.WeaponKind.Smg1, head: 3);
        var refused = Spawn(new Vector3(2.2f, 0, 1.7f), 180f, Citizen.CitizenType.Rebel, head: 4);
        await Ready(a);
        await Ready(b);
        await Ready(medic);
        await Ready(refused);
        foreach (var citizen in new[] { a, b, medic, refused }) NextIdleSpeechField.SetValue(citizen, float.MaxValue);
        var counts = new List<string>();

        a.FollowCommand("follow", null);
        var squad = HEVSuit.Instance.currentSquad;
        Require(squad != null && squad.Type == Squad.SquadType.HostedByPlayer, "follow did not create the player's HEV squad.");
        Require(squad.Leader != null && squad.Leader.Player == HEVSuit.Instance && squad.Leader.Transform == playerHead, "The player is not the squad leader.");
        Require(squad.MaxMembers == Citizen.MaxPlayerSquad, "MAX_PLAYER_SQUAD was not applied (" + squad.MaxMembers + ").");
        Require(squad.NumMembers == 2 && squad.Contains(a) && a.currentSquad == squad && a.InPlayerSquad,
            "Recruit A failed: " + squad.NumMembers + " members " + SquadDump(squad) + ", A squad " + (a.currentSquad != null ? a.currentSquad.Type + "/" + a.currentSquad.NumMembers : "none") + ", A in player squad " + a.InPlayerSquad + ", A said " + (a.Expresser.LastConcept ?? "nothing") + ".");
        Require(a.Expresser.LastConcept == Concepts.StartFollow, "A spoke " + (a.Expresser.LastConcept ?? "nothing") + " instead of TLK_STARTFOLLOW.");
        counts.Add("A=" + squad.NumMembers);
        b.FollowCommand("follow", null);
        Require(squad.NumMembers == 3 && squad.Contains(b),
            "Recruit B failed: " + squad.NumMembers + " members " + SquadDump(squad) + ", B squad " + (b.currentSquad != null ? b.currentSquad.Type + "/" + b.currentSquad.NumMembers : "none") + ", B said " + (b.Expresser.LastConcept ?? "nothing") + ".");
        counts.Add("B=" + squad.NumMembers);
        medic.FollowCommand("follow", null);
        Require(squad.NumMembers == 4 && squad.Contains(medic),
            "Recruit Medic failed: " + squad.NumMembers + " members " + SquadDump(squad) + ", medic squad " + (medic.currentSquad != null ? medic.currentSquad.Type + "/" + medic.currentSquad.NumMembers : "none") + ", medic said " + (medic.Expresser.LastConcept ?? "nothing") + ".");
        Require(squad.IsFull, "The squad should be full at 4 members.");
        counts.Add("Medic=" + squad.NumMembers);
        refused.FollowCommand("follow", null);
        Require(squad.NumMembers == 4, "The 5th recruit changed the squad to " + squad.NumMembers + " members.");
        Require(!squad.Contains(refused) && refused.currentSquad == null && !refused.InPlayerSquad, "The over-cap recruit joined the player's squad.");
        counts.Add("Refused=" + squad.NumMembers);
        string refusedLine = refused.Expresser.LastConcept ?? "(no TLK_DENY_COMMAND rule)";

        int playerHealFrame = -1, allyHealFrame = -1;
        using (var clip = new Clip("squad"))
        {
            Vector3 camOffset = new Vector3(4.2f, 7.6f, -5.6f);
            async Task Frame(string step, Action tick = null)
            {
                Vector3 cam = playerRoot.position + camOffset;
                Vector3 look = playerRoot.position + new Vector3(0, .3f, .9f);
                await clip.Shot(cam, look, null, () =>
                {
                    tick?.Invoke();
                    clip.Text = string.Format("Squad: {0}\nmembers {1}/{2} (player + {3} NPCs) | counts {4}\nA {5} B {6} Medic {7} | refused {8} ({9})\ndist to player: A {10:0.0}m B {11:0.0}m Medic {12:0.0}m",
                        step, squad.NumMembers, squad.MaxMembers, squad.SquadMembers.Count(m => m.NPC != null), string.Join(" ", counts),
                        a.currentSquad == squad ? "in" : "out", b.currentSquad == squad ? "in" : "out", medic.currentSquad == squad ? "in" : "out",
                        refused.currentSquad == squad ? "IN" : "out", refusedLine,
                        FlatDist(a.transform.position, playerHead.position), FlatDist(b.transform.position, playerHead.position), FlatDist(medic.transform.position, playerHead.position));
                });
            }
            var startPositions = new[] { a.transform.position, b.transform.position, medic.transform.position };
            for (int frame = 0; frame < 80; frame++)
            {
                float u = frame / 79f;
                PlacePlayer(new Vector3(0, 0, Mathf.Lerp(-1.5f, 1.8f, u)), 0f);
                await Frame("follow: walking in formation");
            }
            for (int frame = 0; frame < 24; frame++) await Frame("follow: settling");
            var members = new[] { a, b, medic };
            foreach (var member in members)
            {
                float d = FlatDist(member.transform.position, playerHead.position);
                Require(d > 1.0f && d < 3.6f, "Follower settled " + d.ToString("0.00") + "m from the player (expected ~1.2-3.0m formation ring).");
            }
            for (int i = 0; i < members.Length; i++)
            {
                Require(FlatDist(members[i].transform.position, startPositions[i]) > .5f, "Follower " + i + " did not follow the player.");
                for (int j = i + 1; j < members.Length; j++)
                    Require(FlatDist(members[i].transform.position, members[j].transform.position) > .4f, "Followers " + i + "/" + j + " stacked on each other.");
            }
            Require(squad.NumMembers == 4, "Squad membership changed while following.");
            Done.Add("squad follow: " + string.Join(" ", counts));

            squad.Leader_SquadDoAction("goto", new[] { "-3.0", "0", "4.0" });
            Vector3 gotoPoint = new Vector3(-3f, 0, 4f);
            var goals = new Dictionary<Citizen, Vector3>();
            foreach (var member in members)
            {
                object goal = CommandGoal(member);
                Require(goal is Vector3, "No command goal was set on " + member.name + ".");
                goals[member] = (Vector3)goal;
            }
            Require(FlatDist(goals[a], goals[b]) > .7f && FlatDist(goals[b], goals[medic]) > .7f && FlatDist(goals[a], goals[medic]) > .7f,
                "goto goals are not spread out (formation offsets missing).");
            Citizen closest = members.OrderBy(m => FlatDist(m.transform.position, playerHead.position)).First();
            Require(closest.Expresser.LastConcept == Concepts.Commanded, "The closest member (" + closest.name + ") did not acknowledge with TLK_COMMANDED (spoke " + (closest.Expresser.LastConcept ?? "nothing") + ").");
            bool arrived = false;
            for (int frame = 0; frame < 170; frame++)
            {
                await Frame("goto: moving to the command point (spread offsets)");
                arrived = members.All(m => FlatDist(m.transform.position, goals[m]) < .65f && m.Velocity.magnitude < .35f);
                if (arrived && frame > 20) break;
            }
            Require(arrived, "Members did not arrive at their goto points: " + string.Join(", ", members.Select(m => m.name + " " + FlatDist(m.transform.position, goals[m]).ToString("0.0") + "m")));
            for (int frame = 0; frame < 10; frame++) await Frame("goto: arrived, holding position");
            foreach (var member in members)
                Require(FlatDist(member.transform.position, gotoPoint) > .25f && FlatDist(member.transform.position, gotoPoint) < 1.45f,
                    "Member did not stop in the spread ring around the goto point: " + FlatDist(member.transform.position, gotoPoint).ToString("0.0") + "m");
            for (int i = 0; i < members.Length; i++)
                for (int j = i + 1; j < members.Length; j++)
                    Require(FlatDist(members[i].transform.position, members[j].transform.position) > .5f, "Members stacked at the goto point.");
            Require(squad.NumMembers == 4, "Squad membership changed during goto.");
            Done.Add("squad goto: goals spread " + FlatDist(goals[a], goals[b]).ToString("0.00") + "m, ack by closest " + closest.name);

            squad.Leader_SquadDoAction("follow", null);
            foreach (var member in members) Require(CommandGoal(member) == null, "follow after goto did not clear the command goal on " + member.name + ".");
            for (int frame = 0; frame < 70; frame++)
            {
                float u = frame / 69f;
                PlacePlayer(new Vector3(Mathf.Lerp(0, 2.6f, u), 0, Mathf.Lerp(1.8f, -.2f, u)), -45f);
                await Frame("follow again: returning to the leader in formation");
            }
            for (int frame = 0; frame < 25; frame++) await Frame("follow again: settling");
            foreach (var member in members)
            {
                float d = FlatDist(member.transform.position, playerHead.position);
                Require(d < 4.2f, "Follower " + member.name + " did not come back to the leader (" + d.ToString("0.00") + "m).");
            }
            Require(squad.NumMembers == 4, "Squad membership changed while returning.");

            GTHealth.Instance.currentHealth = 20f;
            b.SetHealth(10f);
            float playerStart = 20f, allyStart = 10f;
            bool sawHealActivity = false;
            for (int frame = 0; frame < 330; frame++)
            {
                await Frame("hurt: medic heals the player first, then the ally", () =>
                {
                    if (medic.Activity == "ACT_CIT_HEAL") sawHealActivity = true;
                    if (playerHealFrame < 0 && GTHealth.Instance.currentHealth > playerStart) playerHealFrame = frame;
                    if (allyHealFrame < 0 && b.Health > allyStart) allyHealFrame = frame;
                });
                if (playerHealFrame >= 0 && allyHealFrame >= 0 && frame > Mathf.Max(playerHealFrame, allyHealFrame) + 12) break;
            }
            Require(sawHealActivity, "The medic never played ACT_CIT_HEAL.");
            Require(playerHealFrame >= 0, "The medic did not heal the hurt player.");
            Require(allyHealFrame >= 0, "The medic did not heal the hurt squad ally (B health " + b.Health + ").");
            Require(playerHealFrame < allyHealFrame, "The medic healed the ally (frame " + allyHealFrame + ") before the player (frame " + playerHealFrame + ").");
            Done.Add("squad heal: player first at frame " + playerHealFrame + " -> " + GTHealth.Instance.currentHealth + ", ally at frame " + allyHealFrame + " -> " + b.Health);

            a.FollowCommand("follow", null);
            Require(squad.NumMembers == 3, "Dismissing A left " + squad.NumMembers + " members instead of 3.");
            Require(!squad.Contains(a) && !a.InPlayerSquad && a.currentSquad == null, "A is still a squad member after dismissal.");
            counts.Add("dismissed A=" + squad.NumMembers);
            for (int frame = 0; frame < 16; frame++) await Frame("dismissed A: left squad and formation");
            Require(squad.NumMembers == 3, "Squad membership changed after dismissal.");

            var r1 = Spawn(new Vector3(-.3f, 0, 19.8f), 180f, Citizen.CitizenType.Rebel, head: 5);
            var r2 = Spawn(new Vector3(.35f, 0, 20.3f), 180f, Citizen.CitizenType.Rebel, head: 6);
            await Ready(r1);
            await Ready(r2);
            Vector3 npcCam = new Vector3(2.4f, 4.4f, 16.2f), npcLook = new Vector3(0, .8f, 20.1f);
            bool hosted = false;
            for (int frame = 0; frame < 60; frame++)
            {
                await clip.Shot(npcCam, npcLook, null, () =>
                {
                    hosted = r1.currentSquad != null && r1.currentSquad == r2.currentSquad && r1.currentSquad.Type == Squad.SquadType.HostedByNPC;
                    clip.Text = string.Format("NPC-hosted squad (separate from the player's)\nR1 squad: {0} | R2 squad: {1}\ntype: {2} | members {3}/{4}\nplayer squad: {5} members, R1/R2 in it: {6}",
                        r1.currentSquad != null ? r1.currentSquad.Type.ToString() : "none", r2.currentSquad != null ? r2.currentSquad.Type.ToString() : "none",
                        hosted ? "HostedByNPC" : "-", hosted ? r1.currentSquad.NumMembers : 0, hosted ? r1.currentSquad.MaxMembers : 0,
                        squad.NumMembers, squad.Contains(r1) || squad.Contains(r2));
                });
                if (hosted && frame > 6) break;
            }
            Require(hosted, "Two loose rebels did not form an NPC-hosted squad.");
            Require(r1.currentSquad.MaxMembers == 6 && r1.currentSquad.NumMembers == 2, "NPC-hosted squad has unexpected size/cap: " + r1.currentSquad.NumMembers + "/" + r1.currentSquad.MaxMembers);
            Require(r1.currentSquad != squad && !squad.Contains(r1) && !squad.Contains(r2), "NPC-hosted squad mixed into the player's squad.");
            Require(squad.NumMembers == 3, "The player's squad changed when the NPC-hosted squad formed (" + squad.NumMembers + ").");
            for (int frame = 0; frame < 14; frame++) await Frame("player squad intact after NPC-hosted squad formed");
        }
        Done.Add("squad: " + string.Join(", ", counts) + "; player squad members at end " + HEVSuit.Instance.currentSquad.NumMembers);
        await Cut();
    }


    static async Task ClipDeath()
    {
        await Cut();
        AllySpeechManager.NoTalkDelay = true;
        using (var clip = new Clip("death"))
        {
            async Task Stage(string label, GPlayerCompanion.WeaponKind kind, GTHealth.DamageType damage, Vector3 cam, Vector3 look)
            {
                ClearOwned();
                AllySpeechManager.NoTalkDelay = true;
                PlacePlayer(new Vector3(0, 0, 10f), 0f);
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                var victim = Spawn(new Vector3(0, 0, 0), 90f, Citizen.CitizenType.Rebel, weapon: kind, head: 5);
                await Ready(victim);
                await Awaitable.NextFrameAsync();
                Vector3 chest = victim.WorldSpaceCenter();
                victim.TakeDamage(200f, damage, chest, victim.transform.right);
                Require(victim.IsDead, label + ": the citizen is not dead after lethal " + damage + " damage.");
                var corpse = Plugin.Instance.createdObjects.LastOrDefault(go => go && go.name.Contains("ragdoll"));
                Require(corpse != null, label + ": no ragdoll was created.");
                Owned.Add(corpse);
                var drop = Plugin.Instance.LastDroppedWeapon;
                Require(drop == null, label + ": npc dropped " + (drop ? drop.name : "something") + ".");
                var bodies = corpse.GetComponentsInChildren<Rigidbody>();
                var colliders = corpse.GetComponentsInChildren<Collider>();
                Require(bodies.Length >= 4 && colliders.Length >= 4, label + ": the ragdoll has too few bodies/colliders (" + bodies.Length + "/" + colliders.Length + ").");
                Require(corpse.GetComponentInChildren<StudioRig>() != null, label + ": the ragdoll lost its studio rig/face.");
                for (int frame = 0; frame < 68; frame++)
                {
                    await clip.Shot(cam, look, null, () =>
                    {
                        int moving = 0;
                        float lowest = float.MaxValue;
                        foreach (var body in bodies)
                        {
                            if (!body) continue;
                            if (body.linearVelocity.magnitude > .1f) moving++;
                            lowest = Mathf.Min(lowest, body.position.y);
                        }
                        clip.Text = string.Format("Death: {0} ({1} damage)\nragdoll bodies {2} | colliders {3} | moving {4} | lowest body y {5:0.00}\nnpc drops: none | citizen alive: {6}",
                            label, damage, bodies.Length, colliders.Length, moving, lowest, victim != null && victim);
                    });
                }
                Done.Add("death " + label + ": " + damage + " -> " + bodies.Length + " ragdoll bodies, no drop");
            }
            await Stage("Bullet", GPlayerCompanion.WeaponKind.Smg1, GTHealth.DamageType.Bullet, new Vector3(2.7f, 1.6f, 3.3f), new Vector3(.2f, .7f, 0));
            await Stage("Blast", GPlayerCompanion.WeaponKind.Ar2, GTHealth.DamageType.Blast, new Vector3(2.7f, 1.6f, 3.3f), new Vector3(.2f, .7f, 0));
            await Stage("RPG", GPlayerCompanion.WeaponKind.Rpg, GTHealth.DamageType.Blast, new Vector3(2.7f, 1.6f, 3.3f), new Vector3(.2f, .7f, 0));
        }
        await Cut();
    }
}

sealed class GunshipFixtureBrain : MonoBehaviour
{
    public List<Citizen> Targets;
    public GunShip Ship;
    public ParticleSystem[] EffectSystems;
    public LineRenderer Tracer;
    public int Intercepts, CannonBursts, RocketsSeen;
    float nextCannon, nextDefense;
    readonly List<AudioSource> audio = new();

    void Start()
    {
        audio.AddRange(GetComponentsInChildren<AudioSource>(true));
        nextCannon = Time.time + .6f;
        nextDefense = Time.time + .2f;
    }

    void Update()
    {
        if (!Ship || Ship.IsDead) return;
        float now = Time.time;
        float orbit = now * .35f;
        transform.position = new Vector3(14f + Mathf.Sin(orbit) * 9f, 9f + Mathf.Sin(orbit * .7f) * 1.4f, 9f + Mathf.Cos(orbit) * 7f);
        transform.rotation = Quaternion.LookRotation((Vector3.zero - transform.position).normalized, Vector3.up);
        foreach (var ps in EffectSystems) if (ps && !ps.isPlaying) ps.Play(true);

        if (now >= nextDefense)
        {
            nextDefense = now + .08f;
            foreach (var rocket in Rocket.activeRockets.ToArray())
            {
                if (!rocket || rocket.isAuger) continue;
                RocketsSeen++;
                if ((rocket.transform.position - transform.position).sqrMagnitude < 18f * 18f)
                {
                    rocket.ShotDown();
                    Intercepts++;
                    PlayEffects(rocket.transform.position);
                }
            }
        }

        if (now < nextCannon) return;
        nextCannon = now + 1.2f;
        var target = Targets.Where(x => x && !x.IsDead).OrderBy(x => (x.transform.position - transform.position).sqrMagnitude).FirstOrDefault();
        if (!target) return;
        Vector3 start = transform.position + transform.forward * 2f;
        Vector3 end = target.WorldSpaceCenter();
        Tracer.SetPosition(0, start); Tracer.SetPosition(1, end); Tracer.enabled = true;
        Invoke(nameof(HideTracer), .16f);
        target.TakeDamage(40f, GTHealth.DamageType.Bullet, "Gunship");
        CannonBursts++;
        PlayEffects(start);
        foreach (var source in audio) if (source && source.clip) { source.PlayOneShot(source.clip, .35f); break; }
    }

    void HideTracer() { if (Tracer) Tracer.enabled = false; }
    void PlayEffects(Vector3 point)
    {
        foreach (var ps in EffectSystems)
        {
            if (!ps) continue;
            ps.transform.position = point;
            ps.Play(true);
        }
    }
}
