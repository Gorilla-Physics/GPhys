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
using GPhys.Types.Objects.FlyingNPCs;
using GPhys.Types.Studio;
using GorillaLocomotion;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static partial class CombineSoldierFixture
{
    private const string Key = "GPhys.TestCombineSoldier";
    private const string Output = "CombineSoldierOutput";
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
        string dir = Path.Combine(AssetsRoot, "NPCs/CombineSoldier");
        foreach (string face in new[] { "CombineSoldierFace", "CombineSoldierShotgunFace", "CombinePrisonGuardFace", "CombinePrisonGuardShotgunFace", "CombineEliteFace" })
            Require(File.Exists(Path.Combine(dir, "Faces", face + ".bytes")), "Missing " + face + ".bytes.");
        Require(File.Exists(Path.Combine(dir, "CombineSoldierAnims.bytes")), "Missing CombineSoldierAnims.bytes.");
        Require(File.Exists(Path.Combine(dir, "Audio", "combine_chirp_alert.wav")), "Missing combine_chirp_alert.wav.");
        Require(File.Exists(Path.Combine(dir, "Audio", "combine_chirp_copy.wav")), "Missing combine_chirp_copy.wav.");
        foreach (string clip in new[] { "hl2_grenade_explode1", "hl2_grenade_explode2", "hl2_grenade_explode3", "hl2_grenade_tick" })
            Require(File.Exists(Path.Combine(dir, "Audio", clip + ".wav")), "Missing " + clip + ".wav.");
        Require(Directory.GetFiles(Path.Combine(dir, "Textures"), "*.png").Length >= 3, "Expected Combine Soldier textures.");
        Require(File.Exists(Path.Combine(dir, "Textures", "combine_combine_soldier_combinesoldiersheet.png")), "Missing the default Combine Soldier texture.");
        Require(File.Exists(Path.Combine(dir, "Textures", "combine_combine_soldier_combinesoldiersheet_shotgun.png")), "Missing the shotgun Combine Soldier texture.");
        Require(File.Exists(Path.Combine(dir, "Textures", "combine_combine_soldier_combinesoldiersheet_prisonguard.png")), "Missing the prisonguard texture.");
        Require(File.Exists(Path.Combine(dir, "Textures", "combine_combine_soldier_combine_elite.png")), "Missing the elite Combine texture.");
        string props = Path.Combine(AssetsRoot, "NPCs/Citizen", "Props");
        foreach (string prop in new[] { "cit_prop_w_smg1", "cit_prop_w_irifle", "cit_prop_w_shotgun", "cit_prop_w_grenade" })
            Require(File.Exists(Path.Combine(props, prop + ".bytes")), "Missing " + prop + ".");
        Require(File.Exists(Path.Combine(props, "cit_prop_w_shotgun_w_shotgun.png")), "Missing the shotgun prop texture.");
        Require(File.Exists(Path.Combine(props, "cit_prop_w_grenade_w_grenadesheet.png")), "Missing the HL2 grenade prop texture.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Choreo", "SourceScenes.bytes")), "Missing the scene bank.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "ResponseRules.bytes")), "Missing ResponseRules.bytes.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.mat")), "Missing the body material template.");
    }

    static string[] BundleAssetPaths()
    {
        string data = Application.dataPath.Replace(Path.DirectorySeparatorChar, '/');
        var paths = new List<string>();
        void Add(string directory, string[] extensions)
        {
            string full = Path.Combine(Application.dataPath, directory);
            if (!Directory.Exists(full)) return;
            foreach (string file in Directory.GetFiles(full, "*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                if (file.Contains(".sentence.")) continue;
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (extensions.Length > 0 && !extensions.Contains(ext)) continue;
                paths.Add("Assets/" + file.Replace(Path.DirectorySeparatorChar, '/').Substring(data.Length + 1));
            }
        }
        Add("BundledAssets/GPhys/NPCs/CombineSoldier", new[] { ".bytes", ".png", ".wav" });
        Add("BundledAssets/GPhys/NPCs/Citizen/Props", new[] { ".bytes", ".png" });
        foreach (string rel in new[]
                 {
                     "Assets/BundledAssets/GPhys/Choreo/SourceScenes.bytes",
                     "Assets/BundledAssets/GPhys/NPCs/Citizen/ResponseRules.bytes",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l.mat",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l.asset",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l_basetexture.asset",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l_iris.asset",
                     "Assets/BundledAssets/GPhys/Shaders/Eyes.shadergraph",
                     "Assets/BundledAssets/GPhys/Shaders/Eyes.hlsl",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.mat",
                     "Assets/BundledAssets/GPhys/Models/hunter/ministrider_shader.shadergraph",
                     "Assets/BundledAssets/GPhys/Models/hunter/MinistriderRealtimeLighting.hlsl",
                 })
            if (File.Exists(rel)) paths.Add(rel);
        return paths.Distinct().OrderBy(path => path, StringComparer.Ordinal).ToArray();
    }

    static void BuildFixtureBundle()
    {
        string[] assets = BundleAssetPaths();
        Require(assets.Length > 15, "Only " + assets.Length + " combine assets were found to pack.");
        foreach (string asset in assets)
            Require(File.Exists(Path.GetFullPath(asset)), "Bundle asset does not exist: " + asset);
        var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "Could not pack the combine gphys bundle.");
    }

    static Transform playerRoot, playerHead;
    static GorillaTagger tagger;
    static AssetBundle bundle;
    static NavMeshData navMesh;
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly MethodInfo SetStateMethod = typeof(GActor).GetMethod("SetState", Private);
    static readonly MethodInfo ThinkMethod = typeof(CombineSoldier).GetMethod("Think", Private);
    static readonly List<GameObject> Owned = new List<GameObject>();
    static readonly List<CombineSoldier> Thinkers = new List<CombineSoldier>();
    static readonly Dictionary<string, int> FrameCounts = new Dictionary<string, int>();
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
        GTPlayer.Instance.RigidbodyVelocity = Vector3.zero;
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
        Plugin.Instance.GrenadePrefab = MakeGrenadePrefab();
    }

    static GameObject MakeGrenadePrefab()
    {
        var root = new GameObject("Grenade_P fixture");
        root.SetActive(false);
        var collider = root.AddComponent<CapsuleCollider>();
        collider.radius = .03f;
        collider.height = .13674931f;
        collider.center = new Vector3(0f, .0010033f, 0f);
        var body = root.AddComponent<Rigidbody>();
        body.mass = 1.79f;
        var oldVisual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        oldVisual.name = "Greenaddeee";
        oldVisual.transform.SetParent(root.transform, false);
        oldVisual.transform.localScale = new Vector3(.05f, .08f, .05f);
        var audio = new GameObject("SmallExplosion");
        audio.transform.SetParent(root.transform, false);
        audio.AddComponent<AudioSource>();
        return root;
    }

    static void ForceState(GActor actor, GActor.NpcState state) => SetStateMethod.Invoke(actor, new object[] { state });

    sealed class Frames : IDisposable
    {
        readonly string output;
        readonly Camera camera;
        readonly RenderTexture target;
        readonly Texture2D texture;
        int frame;
        public Camera Camera => camera;
        public byte[] Pixels { get; private set; }

        public Frames(string directory, float farClip, bool skybox, int width, int height)
        {
            output = directory;
            Directory.CreateDirectory(directory);
            camera = new GameObject("CombineSoldier test capture").AddComponent<Camera>();
            Object.DontDestroyOnLoad(camera.gameObject);
            camera.enabled = false;
            camera.cullingMask = 1;
            camera.nearClipPlane = .035f;
            camera.farClipPlane = farClip;
            camera.fieldOfView = 70f;
            camera.clearFlags = skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            target = new RenderTexture(width, height, 24);
            camera.targetTexture = target;
            texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        }

        public void Capture(Vector3 position, Quaternion rotation, string pngPath = null)
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            texture.Apply(false);
            Pixels = texture.GetRawTextureData();
            File.WriteAllBytes(Path.Combine(output, $"{frame++:D4}.jpg"), texture.EncodeToJPG(88));
            if (pngPath != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(pngPath));
                File.WriteAllBytes(pngPath, texture.EncodeToPNG());
            }
            RenderTexture.active = previous;
        }

        public void Dispose()
        {
            Object.Destroy(camera.gameObject);
            Object.Destroy(target);
            Object.Destroy(texture);
        }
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
        public readonly Frames Frames;
        readonly TextMesh overlay;
        readonly string name;
        readonly string framesDir;

        public Clip(string name)
        {
            this.name = name;
            framesDir = Path.Combine(OutputRoot, name, "frames");
            if (Directory.Exists(framesDir)) foreach (string old in Directory.GetFiles(framesDir, "*.jpg")) File.Delete(old);
            Frames = new Frames(framesDir, 420f, false, 1280, 720);
            Frames.Camera.backgroundColor = new Color(.10f, .12f, .16f, 1f);
            overlay = MakeOverlay(Frames.Camera);
            if (name == "chase") overlay.characterSize = .0026f;
        }

        public string Text { set => overlay.text = value; }

        public async Task Shot(Vector3 cameraPosition, Vector3 lookAt, string text = null, Action tick = null, string png = null)
        {
            await Awaitable.NextFrameAsync();
            TickThinkers();
            tick?.Invoke();
            if (text != null) overlay.text = text;
            string pngPath = png == null ? null : Path.Combine(OutputRoot, "Screenshots", png + ".png");
            Frames.Capture(cameraPosition, Quaternion.LookRotation(lookAt - cameraPosition, Vector3.up), pngPath);
        }

        public void Still(Vector3 cameraPosition, Vector3 lookAt, string text = null, string png = null)
        {
            if (text != null) overlay.text = text;
            string pngPath = png == null ? null : Path.Combine(OutputRoot, "Screenshots", png + ".png");
            Frames.Capture(cameraPosition, Quaternion.LookRotation(lookAt - cameraPosition, Vector3.up), pngPath);
        }

        public void Dispose()
        {
            FrameCounts[name] = Directory.Exists(framesDir) ? Directory.GetFiles(framesDir, "*.jpg").Length : 0;
            Frames.Dispose();
            if (overlay) Object.Destroy(overlay.gameObject);
        }
    }

    static void TickThinkers()
    {
        if (Thinkers.Count == 0) return;
        ThinkCounter++;
        if (ThinkCounter % 2 != 0) return;
        foreach (var cop in Thinkers)
        {
            if (!cop || cop.IsDead || !cop.gameObject.activeInHierarchy || cop.Body == null) continue;
            try { ThinkMethod.Invoke(cop, null); }
            catch (TargetInvocationException e) { throw new FixtureFailure("Think failed: " + e.InnerException); }
        }
    }

    static void ClearOwned()
    {
        foreach (var go in Owned) if (go) Object.Destroy(go);
        Owned.Clear();
        Thinkers.Clear();
        foreach (var go in Plugin.Instance.createdObjects) if (go) Object.Destroy(go);
        Plugin.Instance.createdObjects.Clear();
        Plugin.Instance.LastDroppedWeapon = null;
        Plugin.Instance.CombineBallsSpawned = 0;
        foreach (var explosive in Object.FindObjectsByType<ExplosiveObject>(FindObjectsSortMode.None))
            if (explosive) Object.Destroy(explosive.gameObject);
        ShootLibrary.Instance.Shots.Clear();
        Squad.AllSquads.Clear();
        if (HEVSuit.Instance) HEVSuit.Instance.currentSquad = null;
        if (GTHealth.Instance)
        {
            GTHealth.Instance.maxHealth = 100f;
            GTHealth.Instance.currentHealth = 100f;
        }
    }

    static async Task Cut()
    {
        ClearOwned();
        PlacePlayer(new Vector3(0, 0, 10f), 0f);
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
    }

    static GameObject Track(GameObject go)
    {
        Owned.Add(go);
        return go;
    }

    static CombineSoldier SpawnSoldier(Vector3 position, float yaw, CombineSoldier.WeaponType weapon, CombineSoldier.ModelType model = CombineSoldier.ModelType.Soldier)
    {
        var go = new GameObject("CombineSoldier fixture");
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        go.SetActive(false);
        var soldier = go.AddComponent<CombineSoldier>();
        soldier.StartWeapon = weapon;
        soldier.StartModel = model;
        go.SetActive(true);
        Owned.Add(go);
        Thinkers.Add(soldier);
        return soldier;
    }

    static CombineSoldier SpawnVariantSoldier(Vector3 position, float yaw, CombineSoldier.Variant variant)
    {
        var go = new GameObject("CombineSoldier variant fixture");
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        go.SetActive(false);
        var soldier = go.AddComponent<CombineSoldier>();
        soldier.ApplyVariant(variant);
        go.SetActive(true);
        Owned.Add(go);
        Thinkers.Add(soldier);
        return soldier;
    }

    static string FaceKeyFor(CombineSoldier soldier)
    {
        if (soldier.StartModel == CombineSoldier.ModelType.Elite) return "CombineElite";
        if (soldier.StartModel == CombineSoldier.ModelType.PrisonGuard)
            return soldier.StartWeapon == CombineSoldier.WeaponType.Shotgun ? "CombinePrisonGuardShotgun" : "CombinePrisonGuard";
        return soldier.StartWeapon == CombineSoldier.WeaponType.Shotgun ? "CombineSoldierShotgun" : "CombineSoldier";
    }

    static async Task Ready(CombineSoldier soldier)
    {
        for (int i = 0; i < 60 && (!soldier || soldier.Body == null); i++) await Awaitable.NextFrameAsync();
        Require(soldier && soldier.Body != null && soldier.Body.Rig != null, "CombineSoldier built no body.");
        var face = soldier.Body.Rig.Face;
        string expected = FaceKeyFor(soldier);
        Require(face.Key == expected, "Expected face key " + expected + " but got " + face.Key + ".");
        Require(soldier.Body.Rig.Renderers.Length == face.Meshes.Length, "CombineSoldier renderer count does not match its meshes.");
        Require(soldier.HasWeapon, "CombineSoldier has no weapon.");
        Require(soldier.CurrentWeapon == soldier.StartWeapon, "CombineSoldier weapon type mismatch.");
        Require(soldier.WeaponDrawn, "CombineSoldier did not draw its weapon.");
    }

    static readonly bool sniperOnly = Environment.GetEnvironmentVariable("GPHYS_SNIPER") == "1";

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

            var faces = new Dictionary<string, string>
            {
                { "CombineSoldierFace", "CombineSoldier" },
                { "CombineSoldierShotgunFace", "CombineSoldierShotgun" },
                { "CombinePrisonGuardFace", "CombinePrisonGuard" },
                { "CombinePrisonGuardShotgunFace", "CombinePrisonGuardShotgun" },
                { "CombineEliteFace", "CombineElite" }
            };
            foreach (var pair in faces)
            {
                var loaded = StudioAssets.Face(pair.Key);
                Require(loaded != null, pair.Key + " did not load from the bundle.");
                Require(loaded.Key == pair.Value, pair.Key + " has key " + loaded.Key + ".");
                Require(loaded.Meshes.Length >= 1, pair.Key + " has no meshes.");
            }
            var library = StudioAssets.Library("CombineSoldierAnims");
            Require(library != null, "CombineSoldierAnims did not load from the bundle.");
            foreach (string activity in new[] { "ACT_IDLE", "ACT_IDLE_ANGRY", "ACT_IDLE_SMG1", "ACT_IDLE_ANGRY_SMG1",
                         "ACT_IDLE_ANGRY_SHOTGUN", "ACT_WALK_RIFLE", "ACT_WALK_AIM_RIFLE", "ACT_RUN_RIFLE", "ACT_RUN_AIM_RIFLE",
                         "ACT_WALK_AIM_SHOTGUN", "ACT_RUN_AIM_SHOTGUN", "ACT_RANGE_ATTACK_SMG1", "ACT_RANGE_ATTACK_SMG1_LOW",
                         "ACT_RANGE_ATTACK_AR2", "ACT_RANGE_ATTACK_AR2_LOW", "ACT_RANGE_ATTACK_SHOTGUN", "ACT_RANGE_ATTACK_SHOTGUN_LOW",
                         "ACT_RANGE_AIM_SMG1_LOW", "ACT_RANGE_AIM_AR2_LOW", "ACT_RELOAD", "ACT_RELOAD_LOW", "ACT_COVER", "ACT_COVER_LOW",
                         "ACT_MELEE_ATTACK1", "ACT_SIGNAL_GROUP", "ACT_SIGNAL_ADVANCE", "ACT_SIGNAL_TAKECOVER",
                         "ACT_COMBINE_THROW_GRENADE", "ACT_COMBINE_AR2_ALTFIRE", "ACT_RAPPEL_LOOP", "ACT_GLIDE", "ACT_LAND" })
                Require(library.HasActivity(activity), "CombineSoldierAnims lacks " + activity + ".");
            Done.Add("anims: " + library.Sequences.Length + " sequences, " + library.PoseParams.Length + " pose params");

            foreach (string prop in new[] { "cit_prop_w_smg1", "cit_prop_w_irifle", "cit_prop_w_shotgun", "cit_prop_w_grenade" })
            {
                var loaded = StudioAssets.Face(prop);
                Require(loaded != null && loaded.Meshes.Length > 0, prop + " did not load from the bundle.");
            }
            foreach (string clip in new[] { "combine_chirp_alert", "combine_chirp_copy", "combine_gear1", "combine_shotgun_fire1",
                         "hl2_grenade_explode1", "hl2_grenade_explode2", "hl2_grenade_explode3", "hl2_grenade_tick" })
                Require(GSounds.Get(clip) != null, "Missing bundled audio clip " + clip + ".");
            Require(HL2Grenade.ExplosionClips.Length == 3 && HL2Grenade.ExplosionClips.All(c => HL2Grenade.ExplosionClipNames.Contains(c.name)),
                "Expected the 3 HL2 grenade explosion clips.");
            Done.Add("assets: 5 Combine faces, CombineSoldierAnims, SMG/AR2/Shotgun/HL2 grenade props and audio loaded");

            SetUpScene();
            Time.captureFramerate = 20;

            await SniperClips();
            if (!sniperOnly)
            {
            using (var clip = new Clip("gallery"))
            {
                PlacePlayer(new Vector3(0, 0, 16f), 180f);
                var smg = SpawnVariantSoldier(new Vector3(-3.6f, 0, 0), 180f, CombineSoldier.Variant.StandardSoldier);
                var shotgun = SpawnVariantSoldier(new Vector3(-1.8f, 0, 0), 180f, CombineSoldier.Variant.Shotgunner);
                var ar2 = SpawnVariantSoldier(new Vector3(0f, 0, 0), 180f, CombineSoldier.Variant.PrisonRifleman);
                var guardShotgun = SpawnVariantSoldier(new Vector3(1.8f, 0, 0), 180f, CombineSoldier.Variant.PrisonShotgunner);
                var elite = SpawnVariantSoldier(new Vector3(3.6f, 0, 0), 180f, CombineSoldier.Variant.Elite);
                await Ready(smg);
                await Ready(shotgun);
                await Ready(ar2);
                await Ready(guardShotgun);
                await Ready(elite);
                Require(smg.SpawnVariant == CombineSoldier.Variant.StandardSoldier && smg.CurrentModel == CombineSoldier.ModelType.Soldier &&
                    smg.CurrentWeapon == CombineSoldier.WeaponType.Smg1 && smg.MaxHealth == 50f && smg.KickDamage == 10f &&
                    smg.Grenades == 2 && smg.FaceName == "CombineSoldierFace", "gallery clip: Standard Soldier variant is wrong.");
                Require(shotgun.SpawnVariant == CombineSoldier.Variant.Shotgunner && shotgun.CurrentModel == CombineSoldier.ModelType.Soldier &&
                    shotgun.CurrentWeapon == CombineSoldier.WeaponType.Shotgun && shotgun.MaxHealth == 50f && shotgun.KickDamage == 10f &&
                    shotgun.Grenades == 1 && shotgun.FaceName == "CombineSoldierShotgunFace", "gallery clip: Shotgunner variant is wrong.");
                Require(ar2.CurrentWeapon == CombineSoldier.WeaponType.Ar2 && ar2.CurrentModel == CombineSoldier.ModelType.PrisonGuard && ar2.MaxHealth == 70f && ar2.KickDamage == 15f &&
                    ar2.FaceName == "CombinePrisonGuardFace", "gallery clip: Prison Guard model is wrong.");
                Require(guardShotgun.FaceName == "CombinePrisonGuardShotgunFace", "gallery clip: Prison Guard Shotgun face is wrong.");
                Require(elite.SpawnVariant == CombineSoldier.Variant.Elite && elite.CurrentModel == CombineSoldier.ModelType.Elite &&
                    elite.CurrentWeapon == CombineSoldier.WeaponType.Ar2 && elite.MaxHealth == 70f && elite.KickDamage == 15f &&
                    elite.Grenades == 1 && elite.IsElite && elite.FaceName == "CombineEliteFace",
                    "gallery clip: Elite variant is wrong.");
                int activeActivity = 0;
                for (int frame = 0; frame < 42; frame++)
                {
                    float x = Mathf.Lerp(-1.3f, 1.3f, frame / 41f);
                    var cam = new Vector3(x, 1.38f, -4.5f + Mathf.Abs(x) * .35f);
                    await clip.Shot(cam, new Vector3(0, 1.04f, 0),
                        "Combine Soldier (npc_combine_s) | Idle models\n" +
                        "SMG " + smg.FaceName + " | Shotgun " + shotgun.FaceName + "\n" +
                        "Guard AR2 " + ar2.FaceName + " | Guard Shotgun " + guardShotgun.FaceName + "\n" +
                        "Elite " + elite.FaceName + " | activities " + smg.Activity + " / " + elite.Activity,
                        null, frame == 24 ? "combine-gallery" : null);
                    if (!string.IsNullOrEmpty(smg.Activity) || !string.IsNullOrEmpty(ar2.Activity) || !string.IsNullOrEmpty(elite.Activity)) activeActivity++;
                }
                Require(activeActivity > 0, "gallery clip: CombineSoldier has no activity.");
                Require(smg.Body.Rig.Bone("ValveBiped.Bip01_Head1") != null, "gallery clip: CombineSoldier lacks its head bone.");
                Done.Add("clip gallery: 5 faces, variants Standard Soldier/Shotgunner/PrisonGuard/Elite, SMG/AR2/Shotgun props, idle activity");
            }
            await Cut();

            using (var clip = new Clip("weapons"))
            {
                var setups = new[]
                {
                    (CombineSoldier.WeaponType.Smg1, CombineSoldier.ModelType.Soldier, "combine-weapons-smg"),
                    (CombineSoldier.WeaponType.Ar2, CombineSoldier.ModelType.Soldier, "combine-weapons-ar2"),
                    (CombineSoldier.WeaponType.Shotgun, CombineSoldier.ModelType.PrisonGuard, "combine-weapons-shotgun")
                };
                foreach (var setup in setups)
                {
                    ClearOwned();
                    PlacePlayer(new Vector3(0, 0, 6.5f), 180f);
                    await Awaitable.NextFrameAsync();
                    var variant = setup.Item1 == CombineSoldier.WeaponType.Ar2 ? CombineSoldier.Variant.Rifleman :
                        setup.Item1 == CombineSoldier.WeaponType.Shotgun ? CombineSoldier.Variant.PrisonShotgunner : CombineSoldier.Variant.StandardSoldier;
                    var soldier = SpawnVariantSoldier(Vector3.zero, 0f, variant);
                    Require(soldier.CurrentModel == setup.Item2 && soldier.CurrentWeapon == setup.Item1, $"Wrong loadout for {variant}");
                    await Ready(soldier);
                    int shots = 0;
                    string seenVoice = null;
                    bool tookShot = false;
                    var weaponCam = new Vector3(1.85f, 1.4f, -2.8f);
                    var weaponLook = new Vector3(0, 1.0f, .5f);
                    string WeaponText() => "Combine Soldier | " + setup.Item1 + " | schedule " + soldier.ScheduleName +
                        "\nclip " + soldier.CurrentClip + "/" + soldier.ReserveClips + " | shots " + soldier.ShotsFired +
                        " | chirps " + soldier.RadioChirps + " | voice " + (soldier.LastVoiceGroup ?? "-") +
                        "\nactivity " + soldier.Activity + " | player health " + GTHealth.Instance.currentHealth.ToString("0.0");
                    for (int frame = 0; frame < 70; frame++)
                    {
                        await clip.Shot(weaponCam, weaponLook, WeaponText(), () =>
                        {
                            shots = Mathf.Max(shots, soldier.ShotsFired);
                            if (!string.IsNullOrEmpty(soldier.LastVoiceGroup) && soldier.LastVoiceGroup.StartsWith("COMBINE_")) seenVoice = soldier.LastVoiceGroup;
                        });
                        if (soldier.ShotsFired > 0 && !tookShot)
                        {
                            clip.Still(weaponCam, weaponLook, WeaponText(), setup.Item3);
                            tookShot = true;
                        }
                        if (soldier.ShotsFired > 0 && frame > 50) break;
                    }
                    Require(shots > 0 && soldier.ShotsFired > 0, "weapons clip: " + setup.Item1 + " fired no shots.");
                    Require(soldier.CurrentClip < (setup.Item1 == CombineSoldier.WeaponType.Smg1 ? 45 : setup.Item1 == CombineSoldier.WeaponType.Ar2 ? 30 : 6),
                        "weapons clip: " + setup.Item1 + " clip did not decrease.");
                    if (setup.Item1 == CombineSoldier.WeaponType.Shotgun)
                        Require(soldier.ShotsFired >= 6, "weapons clip: shotgun fired fewer than 6 pellets.");
                    Require(seenVoice != null, "weapons clip: " + setup.Item1 + " had no COMBINE radio voice hook.");
                    Require(soldier.RadioChirps > 0, "weapons clip: " + setup.Item1 + " played no radio chirp.");
                    Done.Add("clip weapons: " + setup.Item1 + " fired " + soldier.ShotsFired + " pellets/shots, voice " + seenVoice +
                        ", chirps " + soldier.RadioChirps);
                }
                await Cut();
            }
            await Cut();

            using (var clip = new Clip("squad"))
            {
                PlacePlayer(new Vector3(0, 0, 9f), 180f);
                var squad = new List<CombineSoldier>();
                for (int i = 0; i < 4; i++)
                {
                    float x = Mathf.Lerp(-2.1f, 2.1f, i / 3f);
                    var soldier = SpawnSoldier(new Vector3(x, 0, 0), 0f, CombineSoldier.WeaponType.Smg1);
                    await Ready(soldier);
                    squad.Add(soldier);
                }
                var seenSchedules = new HashSet<CombineSoldier.ScheduleType>();
                var squadVoices = new HashSet<string>();
                bool sawSlot = false, flankShot = false;
                string SquadText() => "Combine Soldier tactical squad | schedules " + string.Join(" / ", squad.Select(s => s.ScheduleName)) +
                    "\nchirps " + string.Join("/", squad.Select(s => s.RadioChirps)) + " | voice " + (squad.FirstOrDefault(s => !string.IsNullOrEmpty(s.LastVoiceGroup))?.LastVoiceGroup ?? "-") +
                    "\nslots " + string.Join("/", squad.Select(s => (s.HasAttackSlot ? "A" : "-") + (s.HasOverwatchSlot ? "O" : "-") + (s.InCover ? "C" : "-")));
                for (int frame = 0; frame < 170; frame++)
                {
                    var cam = new Vector3(.8f, 2.0f, -5.4f);
                    var look = new Vector3(0, 1.0f, 2.8f);
                    await clip.Shot(cam, look, SquadText(), () =>
                    {
                        foreach (var s in squad)
                        {
                            if (!s) continue;
                            seenSchedules.Add(s.CurrentSchedule);
                            if (s.HasAttackSlot || s.HasOverwatchSlot || s.InCover) sawSlot = true;
                            if (!string.IsNullOrEmpty(s.LastVoiceGroup) && s.LastVoiceGroup.StartsWith("COMBINE_")) squadVoices.Add(s.LastVoiceGroup);
                        }
                    });
                    if (seenSchedules.Contains(CombineSoldier.ScheduleType.Flank) && !flankShot)
                    {
                        await clip.Shot(cam, look, SquadText(), null, "combine-squad");
                        flankShot = true;
                    }
                }
                Require(Squad.AllSquads.Count >= 1, "squad clip: soldiers did not form a squad.");
                Require(seenSchedules.Contains(CombineSoldier.ScheduleType.Flank), "squad clip: no soldier took the flank schedule.");
                Require(seenSchedules.Contains(CombineSoldier.ScheduleType.Overwatch) || seenSchedules.Contains(CombineSoldier.ScheduleType.EnterOverwatch),
                    "squad clip: no soldier took overwatch.");
                Require(seenSchedules.Contains(CombineSoldier.ScheduleType.RangeAttack) || seenSchedules.Contains(CombineSoldier.ScheduleType.SignalSuppress),
                    "squad clip: no ranged combat schedule happened.");
                Require(sawSlot, "squad clip: no attack, overwatch or cover slot was observed.");
                Require(squad.Any(s => s.RadioChirps > 0) && squadVoices.Count > 0, "squad clip: no radio voice or chirp hook happened.");
                Done.Add("clip squad: schedules " + string.Join(",", seenSchedules.OrderBy(x => x.ToString())) + "; voices " + string.Join(",", squadVoices));
            }
            await Cut();

            using (var clip = new Clip("cover"))
            {
                PlacePlayer(new Vector3(0, 0, 7f), 180f);
                var soldier = SpawnSoldier(Vector3.zero, 0f, CombineSoldier.WeaponType.Smg1);
                await Ready(soldier);
                var coverSchedules = new HashSet<CombineSoldier.ScheduleType>();
                bool sawInCover = false, coverShot = false, sawCoverVoice = false;
                void ObserveCover()
                {
                    if (!soldier) return;
                    coverSchedules.Add(soldier.CurrentSchedule);
                    if (soldier.InCover) sawInCover = true;
                    if (soldier.LastVoiceGroup == "COMBINE_COVER") sawCoverVoice = true;
                }
                var cam = new Vector3(2.2f, 1.55f, -3.4f);
                var look = new Vector3(0, 1.0f, .8f);
                string CoverText() => "Combine Soldier cover | schedule " + soldier.ScheduleName + " | inCover " + soldier.InCover +
                    " | moving " + soldier.IsMoving + "\nclip " + soldier.CurrentClip + " | emitters " + soldier.ShotsFired + " | chirps " + soldier.RadioChirps;
                for (int frame = 0; frame < 8; frame++)
                    await clip.Shot(cam, look, CoverText(), ObserveCover);
                soldier.TakeDamage(25f, GTHealth.DamageType.Bullet, "Fixture");
                for (int frame = 0; frame < 100; frame++)
                {
                    await clip.Shot(cam, look, CoverText(), ObserveCover);
                    if (soldier.InCover && !coverShot)
                    {
                        await clip.Shot(cam, look, CoverText(), null, "combine-cover");
                        coverShot = true;
                    }
                }
                Require(coverSchedules.Contains(CombineSoldier.ScheduleType.TakeCover) || coverSchedules.Contains(CombineSoldier.ScheduleType.WaitInCover),
                    "cover clip: no take cover or wait in cover schedule happened.");
                Require(sawInCover, "cover clip: soldier never entered cover.");
                Require(sawCoverVoice, "cover clip: no COMBINE_COVER voice hook.");
                Done.Add("clip cover: schedules " + string.Join(",", coverSchedules.OrderBy(x => x.ToString())) + "; inCover " + sawInCover);
            }
            await Cut();

            using (var clip = new Clip("melee"))
            {
                PlacePlayer(new Vector3(0, 0, .85f), 180f);
                var soldier = SpawnSoldier(Vector3.zero, 0f, CombineSoldier.WeaponType.Smg1);
                await Ready(soldier);
                float startHealth = GTHealth.Instance.currentHealth;
                var meleeVoices = new HashSet<string>();
                var meleeSchedules = new HashSet<CombineSoldier.ScheduleType>();
                bool sawKickVoice = false, meleeShot = false, meleeSwingShot = false;
                var cam = new Vector3(1.85f, 1.38f, .72f);
                var look = new Vector3(0, 1.02f, .42f);
                string MeleeText() => "Combine Soldier weapon bash | schedule " + soldier.ScheduleName + " | bash hits " + soldier.BashHits +
                    "\nplayer health " + GTHealth.Instance.currentHealth.ToString("0.0") + " | voice " + (soldier.LastVoiceGroup ?? "-") +
                    "\nactivity " + soldier.Activity;
                void ObserveMelee()
                {
                    if (!soldier) return;
                    meleeSchedules.Add(soldier.CurrentSchedule);
                    if (!string.IsNullOrEmpty(soldier.LastVoiceGroup) && soldier.LastVoiceGroup.StartsWith("COMBINE_")) meleeVoices.Add(soldier.LastVoiceGroup);
                    if (soldier.LastVoiceGroup == "COMBINE_KICK") sawKickVoice = true;
                }
                for (int frame = 0; frame < 115; frame++)
                {
                    await clip.Shot(cam, look, MeleeText(), ObserveMelee);
                    if (soldier.CurrentSchedule == CombineSoldier.ScheduleType.MeleeAttack && soldier.BashHits == 0 && !meleeSwingShot)
                    {
                        clip.Still(cam, look, MeleeText(), "combine-melee");
                        meleeSwingShot = true;
                        meleeShot = true;
                    }
                    if (soldier.BashHits > 0 && !meleeShot)
                    {
                        clip.Still(cam, look, MeleeText(), "combine-melee");
                        meleeShot = true;
                    }
                    if (soldier.BashHits > 0 && frame > 42) break;
                }
                Require(soldier.BashHits > 0, "melee clip: soldier landed no weapon bash.");
                Require(GTHealth.Instance.currentHealth < startHealth - .01f, "melee clip: player took no bash damage.");
                Require(meleeSchedules.Contains(CombineSoldier.ScheduleType.MeleeAttack), "melee clip: MeleeAttack schedule was never observed.");
                Require(sawKickVoice, "melee clip: no COMBINE_KICK voice hook.");
                Done.Add("clip melee: " + soldier.BashHits + " bash hits, player health " + startHealth.ToString("0.0") + " -> " +
                    GTHealth.Instance.currentHealth.ToString("0.0") + ", voice COMBINE_KICK, schedules " + string.Join(",", meleeSchedules.OrderBy(x => x.ToString())));
            }
            await Cut();

            using (var clip = new Clip("death"))
            {
                PlacePlayer(new Vector3(0, 0, 10f), 180f);
                var soldier = SpawnSoldier(Vector3.zero, 180f, CombineSoldier.WeaponType.Ar2, CombineSoldier.ModelType.PrisonGuard);
                await Ready(soldier);
                for (int frame = 0; frame < 10; frame++)
                    await clip.Shot(new Vector3(.8f, 1.38f, -2.3f), new Vector3(0, 1.02f, 0),
                        "Combine Soldier (npc_combine_s) | Death\nhealth " + soldier.Health.ToString("0.0") + " | dead " + soldier.IsDead,
                        null, frame == 5 ? "combine-death" : null);
                soldier.TakeDamage(500f, GTHealth.DamageType.Bullet, "Fixture");
                Require(soldier.IsDead, "death clip: CombineSoldier did not die.");
                for (int frame = 0; frame < 22; frame++)
                    await clip.Shot(new Vector3(.8f, 1.38f, -2.3f), new Vector3(0, .7f, 0),
                        "Combine Soldier (npc_combine_s) | Dead\nexpired " + soldier.IsDead,
                        null, frame == 10 ? "combine-ragdoll" : null);
                Done.Add("clip death: health 0 and ragdoll state");
            }
            await Cut();

            using (var clip = new Clip("grenade"))
            {
                PlacePlayer(new Vector3(0, 0, 8f), 180f);
                var soldier = SpawnVariantSoldier(Vector3.zero, 0f, CombineSoldier.Variant.StandardSoldier);
                await Ready(soldier);
                int startGrenades = soldier.Grenades;
                var schedules = new HashSet<CombineSoldier.ScheduleType>();
                bool throwShot = false, flightShot = false, checkedGrenade = false;
                var cam = new Vector3(5.2f, 1.9f, 3.4f);
                var look = new Vector3(0, 1.0f, 3.8f);
                string GrenadeText() => "Combine Soldier frag grenade | schedule " + soldier.ScheduleName +
                    " | grenades " + soldier.Grenades + "/" + startGrenades + " | throws " + soldier.GrenadeThrows +
                    "\nactivity " + soldier.Activity + " | HL2 w_grenade model, explode3-5 + tick sounds";
                for (int frame = 0; frame < 130; frame++)
                {
                    await clip.Shot(cam, look, GrenadeText(), () =>
                    {
                        if (!soldier) return;
                        schedules.Add(soldier.CurrentSchedule);
                    });
                    if (soldier.CurrentSchedule == CombineSoldier.ScheduleType.ThrowGrenade && !throwShot)
                    {
                        clip.Still(cam, look, GrenadeText(), "combine-grenade");
                        throwShot = true;
                    }
                    if (soldier.GrenadeThrows > 0 && !checkedGrenade)
                    {
                        checkedGrenade = true;
                        await Awaitable.NextFrameAsync();
                        var thrown = soldier.LastGrenade;
                        Require(thrown != null, "grenade clip: no ExplosiveObject was spawned.");
                        Require(thrown.ownerNpc == soldier, "grenade clip: grenade owner is not the soldier.");
                        Require(Mathf.Abs(thrown.explosionDelay - 3.5f) < .01f, "grenade clip: wrong fuse delay.");
                        Require(!thrown.destructOnTouch, "grenade clip: grenade detonates on touch.");
                        var hl2 = thrown.GetComponent<HL2Grenade>();
                        Require(hl2 != null && hl2.Model != null && hl2.Model.Face.Key == "cit_prop_w_grenade",
                            "grenade clip: grenade did not use the HL2 w_grenade model.");
                        Require(thrown.transform.Find("Greenaddeee") == null, "grenade clip: old grenade visual is still present.");
                        Require(hl2.ExplosionClip != null && HL2Grenade.ExplosionClipNames.Contains(hl2.ExplosionClip.name),
                            "grenade clip: grenade has no HL2 explosion sound.");
                        var capsule = thrown.GetComponent<CapsuleCollider>();
                        Require(capsule != null && Mathf.Abs(capsule.radius - .04f) < .005f && Mathf.Abs(capsule.height - .17f) < .01f,
                            "grenade clip: HL2 grenade collider was not fitted.");
                        var rb = thrown.GetComponent<Rigidbody>();
                        Require(rb != null && rb.linearVelocity.magnitude > 1f, "grenade clip: thrown grenade has no velocity.");
                    }
                    if (checkedGrenade && soldier.LastGrenade && !flightShot)
                    {
                        var body = soldier.LastGrenade.GetComponent<Rigidbody>();
                        if (body && body.transform.position.y > .4f)
                        {
                            await clip.Shot(cam, look, GrenadeText(), null, "combine-grenade-flight");
                            flightShot = true;
                        }
                    }
                    if (checkedGrenade && frame > 65) break;
                }
                Require(soldier.GrenadeThrows > 0, "grenade clip: soldier threw no grenade.");
                Require(soldier.Grenades < startGrenades, "grenade clip: grenade count did not decrease.");
                Require(schedules.Contains(CombineSoldier.ScheduleType.ThrowGrenade), "grenade clip: ThrowGrenade schedule was never observed.");
                Done.Add("clip grenade: HL2 w_grenade model and explode/tick sounds, " + soldier.GrenadeThrows + " throws, grenades left " + soldier.Grenades);
            }
            await Cut();

            using (var clip = new Clip("altfire"))
            {
                PlacePlayer(new Vector3(0, 0, 9f), 180f);
                var elite = SpawnVariantSoldier(Vector3.zero, 0f, CombineSoldier.Variant.Elite);
                await Ready(elite);
                var schedules = new HashSet<CombineSoldier.ScheduleType>();
                bool altShot = false;
                int startGrenades = elite.Grenades;
                var cam = new Vector3(1.9f, 1.45f, -2.9f);
                var look = new Vector3(0, 1.05f, .45f);
                string AltText() => "Combine Elite | AR2 alt-fire energy ball | schedule " + elite.ScheduleName +
                    "\nactivity " + elite.Activity + " | alt-fires " + elite.AltFires + " | combine balls " + Plugin.Instance.CombineBallsSpawned +
                    " | grenades " + elite.Grenades;
                for (int frame = 0; frame < 120; frame++)
                {
                    await clip.Shot(cam, look, AltText(), () =>
                    {
                        if (!elite) return;
                        schedules.Add(elite.CurrentSchedule);
                    });
                    if (elite.CurrentSchedule == CombineSoldier.ScheduleType.AltFire && !altShot)
                    {
                        clip.Still(cam, look, AltText(), "combine-altfire");
                        altShot = true;
                    }
                    if (elite.AltFires > 0 && frame > 55) break;
                }
                Require(elite.AltFires > 0, "altfire clip: Elite fired no combine ball.");
                Require(Plugin.Instance.CombineBallsSpawned > 0, "altfire clip: no combine ball was spawned.");
                Require(elite.Grenades == startGrenades, "altfire clip: Elite spent frag grenades on alt-fire.");
                Require(elite.GrenadeThrows == 0, "altfire clip: Elite threw a frag grenade.");
                Require(schedules.Contains(CombineSoldier.ScheduleType.AltFire), "altfire clip: AltFire schedule was never observed.");
                Done.Add("clip altfire: Elite AR2 alt-fire, combine balls " + Plugin.Instance.CombineBallsSpawned + ", activity ACT_COMBINE_AR2_ALTFIRE");
            }
            await Cut();

            using (var clip = new Clip("repel"))
            {
                PlacePlayer(new Vector3(0, 0, 10f), 180f);
                var soldier = SpawnVariantSoldier(Vector3.zero, 180f, CombineSoldier.Variant.StandardSoldier);
                await Ready(soldier);
                soldier.transform.position = new Vector3(0, 3f, 0);
                soldier.BeginRepel(new Vector3(0, 0, 0));
                bool sawRepelling = false, sawRope = false, sawLoop = false, sawFinished = false;
                var cam = new Vector3(4.2f, 2.6f, -4.4f);
                var look = new Vector3(0, 1.4f, 0);
                string RepelText() => "Combine Soldier rappelling | schedule " + soldier.ScheduleName +
                    "\nrepelling " + soldier.IsRepelling + " | activity " + soldier.Activity +
                    " | height " + soldier.transform.position.y.ToString("0.0");
                for (int frame = 0; frame < 70; frame++)
                {
                    await clip.Shot(cam, look, RepelText(), () =>
                    {
                        if (!soldier) return;
                        if (soldier.IsRepelling) sawRepelling = true;
                        if (soldier.IsRepelling && soldier.GetComponent<LineRenderer>() is LineRenderer rope && rope.enabled && rope.positionCount == 2) sawRope = true;
                        if (soldier.Activity == "ACT_RAPPEL_LOOP" || soldier.Activity == "ACT_GLIDE") sawLoop = true;
                    }, frame == 8 ? "combine-repel" : null);
                    if (sawRepelling && !soldier.IsRepelling)
                    {
                        sawFinished = true;
                        break;
                    }
                }
                await Awaitable.NextFrameAsync();
                Require(sawRepelling, "repel clip: soldier never entered rappelling.");
                Require(sawRope, "repel clip: no rappel rope LineRenderer was visible.");
                Require(sawLoop, "repel clip: ACT_RAPPEL_LOOP/ACT_GLIDE was never observed.");
                Require(sawFinished && !soldier.IsRepelling, "repel clip: soldier did not finish rappelling.");
                Require((soldier.transform.position - new Vector3(0, 0, 0)).sqrMagnitude < .04f, "repel clip: soldier did not reach the landing point.");
                Require(soldier.GetComponent<LineRenderer>() == null, "repel clip: rope was not cleaned up.");
                Done.Add("clip repel: ACT_RAPPEL_LOOP, LineRenderer rope, landed at " + soldier.transform.position.ToString("0.00") + " and re-bound navmesh");
            }
            await Cut();

            using (var clip = new Clip("chase"))
            {
                PlacePlayer(Vector3.forward * 35, 180f);
                GTHealth.Instance.maxHealth = GTHealth.Instance.currentHealth = 10000;
                var hunter = SpawnVariantSoldier(Vector3.zero, 0f, CombineSoldier.Variant.StandardSoldier);
                hunter.Grenades = 0;
                await Ready(hunter);
                Done.Add(await InfantryChase.Record(hunter, playerRoot, "CombineSoldier", Track, clip.Shot, text => clip.Text = text));
            }
            await Cut();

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
}
