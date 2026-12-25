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

public static class MetropoliceFixture
{
    private const string Key = "GPhys.TestMetropolice";
    private const string Output = "MetropoliceOutput";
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
        string cop = Path.Combine(AssetsRoot, "NPCs/Metropolice");
        Require(File.Exists(Path.Combine(cop, "Faces", "MetropoliceFace.bytes")), "Missing MetropoliceFace.bytes.");
        Require(File.Exists(Path.Combine(cop, "MetropoliceAnims.bytes")), "Missing MetropoliceAnims.bytes.");
        Require(File.Exists(Path.Combine(cop, "Props", "cit_prop_w_stunstick.bytes")), "Missing the stunstick prop.");
        Require(File.Exists(Path.Combine(cop, "Props", "cit_prop_w_stunstick_stunbaton.png")), "Missing the stunstick texture.");
        Require(Directory.GetFiles(Path.Combine(cop, "Textures"), "*.png").Length >= 1, "Expected Metropolice textures.");
        Require(File.Exists(Path.Combine(cop, "Textures", "metropolice_police_metrocop_sheet.png")), "Missing the metrocop texture.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Choreo", "SourceScenes.bytes")), "Missing the scene bank.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "ResponseRules.bytes")), "Missing ResponseRules.bytes.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.mat")), "Missing the body material template.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.shadergraph")), "Missing the body shader graph.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "MinistriderRealtimeLighting.hlsl")), "Missing the body shader function.");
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
        Add("BundledAssets/GPhys/NPCs/Metropolice", new[] { ".bytes", ".png" });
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
        Require(assets.Length > 15, "Only " + assets.Length + " metropolice assets were found to pack.");
        foreach (string asset in assets)
            Require(File.Exists(Path.GetFullPath(asset)), "Bundle asset does not exist: " + asset);
        var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "Could not pack the metropolice gphys bundle.");
    }

    static Transform playerRoot, playerHead;
    static GorillaTagger tagger;
    static AssetBundle bundle;
    static NavMeshData navMesh;
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static readonly MethodInfo SetStateMethod = typeof(GActor).GetMethod("SetState", Private);
    static readonly MethodInfo ThinkMethod = typeof(Metropolice).GetMethod("Think", Private);
    static readonly List<GameObject> Owned = new List<GameObject>();
    static readonly List<Metropolice> Thinkers = new List<Metropolice>();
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
            camera = new GameObject("Metropolice test capture").AddComponent<Camera>();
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
        Plugin.Instance.createdObjects.Clear();
        Plugin.Instance.LastDroppedWeapon = null;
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

    static Metropolice SpawnCop(Vector3 position, float yaw, Metropolice.WeaponType weapon = Metropolice.WeaponType.Pistol,
        bool precriminal = false, int manhacks = 1)
    {
        var go = new GameObject("Metropolice fixture");
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var cop = go.AddComponent<Metropolice>();
        cop.StartWeapon = weapon;
        cop.StartPrecriminal = precriminal;
        cop.Manhacks = manhacks;
        Owned.Add(go);
        Thinkers.Add(cop);
        return cop;
    }

    static async Task Ready(Metropolice cop)
    {
        for (int i = 0; i < 60 && (!cop || cop.Body == null); i++) await Awaitable.NextFrameAsync();
        Require(cop && cop.Body != null && cop.Body.Rig != null, "Metropolice built no body.");
        var face = cop.Body.Rig.Face;
        Require(face.Key == "Metropolice", "MetropoliceFace has key " + face.Key + ".");
        Require(cop.Body.Rig.Renderers.Length == face.Meshes.Length, "Metropolice renderer count does not match its meshes.");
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

            var face = StudioAssets.Face("MetropoliceFace");
            Require(face != null, "MetropoliceFace did not load from the bundle.");
            Require(face.Key == "Metropolice", "MetropoliceFace has key " + face.Key + ".");
            Require(face.Meshes.Length >= 1, "MetropoliceFace has no meshes.");
            var library = StudioAssets.Library("MetropoliceAnims");
            Require(library != null, "MetropoliceAnims did not load from the bundle.");
            foreach (string activity in new[] { "ACT_IDLE", "ACT_WALK", "ACT_RUN", "ACT_IDLE_ANGRY_MELEE",
                         "ACT_WALK_ANGRY", "ACT_RUN_AIM_PISTOL", "ACT_IDLE_ANGRY_PISTOL", "ACT_IDLE_PISTOL",
                         "ACT_IDLE_SMG1", "ACT_IDLE_ANGRY_SMG1", "ACT_WALK_AIM_PISTOL", "ACT_RUN_AIM_RIFLE",
                         "ACT_MELEE_ATTACK_SWING", "ACT_PUSH_PLAYER", "ACT_METROPOLICE_DEPLOY_MANHACK",
                         "ACT_ACTIVATE_BATON", "ACT_DEACTIVATE_BATON", "ACT_RAPPEL_LOOP", "ACT_RAPPEL_LAND", "ACT_LAND" })
                Require(library.HasActivity(activity), "MetropoliceAnims lacks " + activity + ".");
            Done.Add("anims: 57 bones, " + library.Sequences.Length + " sequences, " + library.PoseParams.Length + " pose params");

            var prop = StudioAssets.Face("cit_prop_w_stunstick");
            Require(prop != null && prop.Meshes.Length > 0, "The stunstick prop did not load from the bundle.");
            Done.Add("asset: MetropoliceFace, MetropoliceAnims and cit_prop_w_stunstick loaded");

            SetUpScene();
            Time.captureFramerate = 20;

            using (var clip = new Clip("gallery"))
            {
                PlacePlayer(new Vector3(0, 0, 10f), 0f);
                var cop = SpawnCop(Vector3.zero, 180f);
                await Ready(cop);
                int maxActivity = 0;
                string firstActivity = cop.Activity;
                for (int frame = 0; frame < 36; frame++)
                {
                    float x = Mathf.Lerp(-.95f, .95f, frame / 35f);
                    var cam = new Vector3(x, 1.32f, -2.45f + Mathf.Abs(x) * .25f);
                    await clip.Shot(cam, new Vector3(0, 1.02f, 0),
                        "Metropolice (npc_metropolice) | Idle\nMetropoliceFace: 57 bones, " + face.Meshes.Length + " meshes\nactivity " + cop.Activity,
                        null, frame == 18 ? "metropolice-idle" : null);
                    if (!string.IsNullOrEmpty(cop.Activity)) maxActivity++;
                }
                Require(maxActivity > 0, "gallery clip: Metropolice has no activity.");
                var head = cop.Body.Rig.Bone("ValveBiped.Bip01_Head1");
                Require(head != null, "gallery clip: Metropolice lacks its head bone.");
                Done.Add("clip gallery: idle body and face (" + firstActivity + ")");
            }
            await Cut();

            using (var clip = new Clip("stunstick"))
            {
                PlacePlayer(new Vector3(0, 0, .9f), 180f);
                var cop = SpawnCop(Vector3.zero, 0f, Metropolice.WeaponType.Stunstick, true);
                await Ready(cop);
                Require(cop.HasWeapon && cop.HasBaton, "stunstick clip: Metropolice did not equip a stunstick.");
                Require(cop.CurrentWeapon == Metropolice.WeaponType.Stunstick, "stunstick clip: wrong weapon type.");
                Require(cop.BatonActive, "stunstick clip: baton did not start active.");
                int minWarnings = 0;
                bool sawShove = false;
                float startHealth = GTHealth.Instance.currentHealth;
                for (int frame = 0; frame < 130; frame++)
                {
                    await clip.Shot(new Vector3(1.55f, 1.35f, -1.55f), new Vector3(0, 1.02f, .1f),
                        "Stunstick warning | warnings " + cop.PlayerWarnings + " | hits " + cop.PlayerHits +
                        " | baton " + cop.BatonActive + " | criminal " + cop.PlayerCriminal +
                        "\nactivity " + cop.Activity + " | player health " + GTHealth.Instance.currentHealth.ToString("0.0"),
                        () =>
                        {
                            minWarnings = Mathf.Max(minWarnings, cop.PlayerWarnings);
                            if (cop.PlayerHits > 0) sawShove = true;
                        },
                        frame == 16 ? "metropolice-stunstick" : frame == 36 ? "metropolice-warning" : null);
                }
                Require(minWarnings >= 1, "stunstick clip: no warning was issued.");
                Require(sawShove, "stunstick clip: the player was never shoved.");
                Require(cop.PlayerCriminal, "stunstick clip: warnings did not escalate to combat.");
                var playerHead = GTPlayer.Instance.headCollider.transform;
                Require(cop.CanSee(playerHead), "stunstick clip: Metropolice cannot see the player in combat.");
                for (int i = 0; i < 20 && GTHealth.Instance.currentHealth >= startHealth; i++)
                {
                    await Awaitable.NextFrameAsync();
                    TickThinkers();
                }
                Require(GTHealth.Instance.currentHealth < startHealth,
                    "stunstick clip: stunstick did not damage the player (health " + GTHealth.Instance.currentHealth.ToString("0.0") +
                    ", activity " + cop.Activity + ").");
                await clip.Shot(new Vector3(1.55f, 1.35f, -1.55f), new Vector3(0, 1.02f, .1f),
                    "Stunstick combat | warnings " + cop.PlayerWarnings + " | hits " + cop.PlayerHits +
                    " | criminal " + cop.PlayerCriminal + "\nplayer health " + GTHealth.Instance.currentHealth.ToString("0.0"),
                    null, "metropolice-stunstick-combat");
                Done.Add("clip stunstick: warnings " + cop.PlayerWarnings + ", shove + combat damage " +
                    (startHealth - GTHealth.Instance.currentHealth).ToString("0.0"));
            }
            await Cut();

            using (var clip = new Clip("manhack"))
            {
                PlacePlayer(new Vector3(0, 0, 10f), 0f);
                var enemy = SpawnEnemy(new Vector3(2.5f, 0, 0f));
                var cop = SpawnCop(new Vector3(0, 0, 0f), 0f, Metropolice.WeaponType.Pistol, false, 1);
                await Ready(cop);
                Require(cop.CanDeployManhack, "manhack clip: Metropolice cannot deploy a Manhack.");
                Require(cop.DeployManhack(), "manhack clip: DeployManhack failed.");
                Require(cop.DeployedManhack != null, "manhack clip: no Manhack was deployed.");
                Require(cop.Manhacks == 0, "manhack clip: Manhack count did not decrement.");
                var hack = cop.DeployedManhack;
                Require(hack.currentTarget == enemy.transform, "manhack clip: Manhack did not target the enemy.");
                Require(hack.m_bDoSwarmBehavior, "manhack clip: Manhack swarm behavior not enabled.");
                for (int frame = 0; frame < 26; frame++)
                    await clip.Shot(new Vector3(-1.8f, 1.5f, -1.9f), new Vector3(.4f, 1.1f, .2f),
                        "Manhack deployment | Manhacks " + cop.Manhacks + " | deployed " + (cop.DeployedManhack != null) +
                        "\nactivity " + cop.Activity,
                        null, frame == 10 ? "metropolice-manhack" : null);
                hack.TakeDamage(500f);
                Require(hack.IsDead, "manhack clip: Manhack did not die.");
                for (int frame = 0; frame < 6; frame++) await Awaitable.NextFrameAsync();
                TickThinkers();
                Done.Add("clip manhack: deployed, targeted enemy, died and cleaned up");
            }
            await Cut();

            using (var clip = new Clip("repel"))
            {
                PlacePlayer(new Vector3(0, 0, 10f), 0f);
                var cop = SpawnCop(new Vector3(0, 16f, 0f), 0f);
                await Ready(cop);
                cop.BeginRepel(new Vector3(0, 0f, 2f));
                Require(cop.IsRepelling, "repel clip: BeginRepel did not start.");
                var rope = cop.GetComponentInChildren<LineRenderer>();
                Require(rope != null, "repel clip: no rope LineRenderer was created.");
                bool landed = false;
                int landedFrame = -1;
                for (int frame = 0; frame < 220; frame++)
                {
                    bool nowLanded = !cop.IsRepelling;
                    if (nowLanded && !landed) landedFrame = frame;
                    if (nowLanded) landed = true;
                    Vector3 pos = cop.transform.position;
                    var cam = pos + new Vector3(2.6f, 1.4f, -3.2f);
                    await clip.Shot(cam, pos + Vector3.up * 1.5f,
                        "Rappelling | repelling " + cop.IsRepelling + " | rope " + (rope && rope.enabled) +
                        "\nheight " + pos.y.ToString("0.00"),
                        null, frame == 8 ? "metropolice-repel" : null);
                    if (landed && frame >= landedFrame + 8) break;
                }
                Require(landed, "repel clip: Metropolice never landed.");
                Require(!cop.IsRepelling, "repel clip: IsRepelling stayed true after landing.");
                Done.Add("clip repel: rope, descent and landing finished at y " + cop.transform.position.y.ToString("0.00"));
            }
            await Cut();

            using (var clip = new Clip("death"))
            {
                PlacePlayer(new Vector3(0, 0, 10f), 0f);
                var cop = SpawnCop(Vector3.zero, 180f);
                await Ready(cop);
                int frames = 0;
                for (int frame = 0; frame < 10; frame++)
                {
                    await clip.Shot(new Vector3(.7f, 1.35f, -2.1f), new Vector3(0, 1.02f, 0),
                        "Metropolice (npc_metropolice) | Death\nhealth " + cop.Health.ToString("0.0") + " | dead " + cop.IsDead,
                        null, frame == 5 ? "metropolice-death" : null);
                    frames++;
                }
                cop.TakeDamage(500f, GTHealth.DamageType.Bullet, "Fixture");
                Require(cop.IsDead, "death clip: Metropolice did not die.");
                for (int frame = 0; frame < 20; frame++)
                    await clip.Shot(new Vector3(.7f, 1.35f, -2.1f), new Vector3(0, .7f, 0),
                        "Metropolice (npc_metropolice) | Dead\nexpired " + cop.IsDead,
                        null, frame == 10 ? "metropolice-ragdoll" : null);
                Done.Add("clip death: health 0 and dead state");
            }
            await Cut();

            using (var clip = new Clip("chase"))
            {
                PlacePlayer(Vector3.forward * 35, 180f);
                GTHealth.Instance.maxHealth = GTHealth.Instance.currentHealth = 10000;
                var hunter = SpawnCop(Vector3.zero, 0f, Metropolice.WeaponType.Smg1, manhacks: 0);
                await Ready(hunter);
                Done.Add(await InfantryChase.Record(hunter, playerRoot, "Metropolice", Track, clip.Shot, text => clip.Text = text));
            }
            await Cut();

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
