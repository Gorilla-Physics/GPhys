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
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class BarneyCalhounFixture
{
    private const string Key = "GPhys.TestBarneyCalhoun";
    private const string Output = "BarneyCalhounOutput";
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
        string barney = Path.Combine(AssetsRoot, "NPCs/BarneyCalhoun");
        Require(File.Exists(Path.Combine(barney, "Faces", "BarneyFace.bytes")), "Missing BarneyFace.bytes.");
        Require(File.Exists(Path.Combine(barney, "BarneyAnims.bytes")), "Missing BarneyAnims.bytes.");
        Require(Directory.GetFiles(Path.Combine(barney, "Textures"), "*.png").Length == 7, "Expected 7 barney textures.");
        Require(Directory.GetFiles(Path.Combine(barney, "Audio"), "*.wav").Length == 13, "Expected 13 barney audio clips.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Choreo", "SourceScenes.bytes")), "Missing the scene bank.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "ResponseRules.bytes")), "Missing ResponseRules.bytes.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "Props", "cit_prop_w_irifle.bytes")), "Missing the AR2 prop.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "Props", "cit_prop_w_irifle_w_irifle.png")), "Missing the AR2 prop texture.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Choreo", "Citizen", "dark_eyeball_l.mat")), "Missing the eye material template.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.mat")), "Missing the body material template.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.shadergraph")), "Missing the body shader graph.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "MinistriderRealtimeLighting.hlsl")), "Missing the body shader custom function.");
        Require(Directory.GetFiles(Path.Combine(AssetsRoot, "Choreo", "Voice"), "*.wav").Length >= 60,
            "The barney voice lines were not copied into the fixture.");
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
        Add("BundledAssets/GPhys/NPCs/BarneyCalhoun", Array.Empty<string>());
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
        Require(assets.Length > 80, "Only " + assets.Length + " barney assets were found to pack.");
        foreach (string asset in assets)
            Require(File.Exists(Path.GetFullPath(asset)), "Bundle asset does not exist: " + asset);
        var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "Could not pack the barney gphys bundle.");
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
    static readonly List<BarneyCalhoun> Thinkers = new List<BarneyCalhoun>();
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
        GorillaLocomotion.GTPlayer.Instance.RigidbodyVelocity = Vector3.zero;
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

    static float MaxMixedWeight(FlexLipSync lip)
    {
        float max = 0f;
        var mixed = lip.Mixed;
        for (int i = 0; i < mixed.Length; i++) max = Mathf.Max(max, Mathf.Abs(mixed[i]));
        return max;
    }

    static string MouthDiffReport(StudioRig rig, HashSet<int> onlyDescs, Dictionary<int, float> baseline)
    {
        var current = MouthWeights(rig, onlyDescs);
        var lines = new List<string>();
        foreach (int desc in onlyDescs)
        {
            float now = current.TryGetValue(desc, out float w) ? w : 0f;
            float then = baseline.TryGetValue(desc, out float b) ? b : 0f;
            if (Mathf.Abs(now - then) > .005f)
                lines.Add(SourceTables.Descs[desc] + " " + now.ToString("0.000") + " vs " + then.ToString("0.000"));
        }
        lines.Sort();
        return string.Join(", ", lines);
    }

    static void ForceState(GActor actor, GActor.NpcState state) => SetStateMethod.Invoke(actor, new object[] { state });


    static int WeaponFieldInt(BarneyCalhoun barney, string name)
    {
        var weapon = WeaponField.GetValue(barney);
        return weapon == null ? 0 : (int)weapon.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(weapon);
    }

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
            camera = new GameObject("Barney test capture").AddComponent<Camera>();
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
        foreach (var barney in Thinkers)
        {
            if (!barney || barney.IsDead || !barney.gameObject.activeInHierarchy || barney.Body == null) continue;
            try { ThinkMethod.Invoke(barney, null); }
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
        PlacePlayer(new Vector3(0, 0, 10f), 0f);
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
    }

    static GameObject Track(GameObject go)
    {
        Owned.Add(go);
        return go;
    }

    static BarneyCalhoun SpawnBarney(Vector3 position, float yaw)
    {
        var go = new GameObject("Barney fixture");
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var barney = go.AddComponent<BarneyCalhoun>();
        Owned.Add(go);
        Thinkers.Add(barney);
        return barney;
    }

    static async Task Ready(BarneyCalhoun barney)
    {
        for (int i = 0; i < 30 && (!barney || barney.Body == null); i++) await Awaitable.NextFrameAsync();
        Require(barney && barney.Body != null && barney.Body.Rig != null, "Barney built no body for a clip.");
        VerifyBodyMaterial(barney.Body, "Barney");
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

    static async Task RecordClips(StudioFace face, string voiceKey, AudioClip voiceClip, SentenceData voiceData)
    {
        foreach (var old in Object.FindObjectsByType<BarneyCalhoun>(FindObjectsSortMode.None)) Object.Destroy(old.gameObject);
        ClearOwned();
        await Awaitable.NextFrameAsync();
        AllySpeechManager.NoTalkDelay = true;
        var mouthDescs = PhonemeDescs(face);

        using (var clip = new Clip("gallery"))
        {
            PlacePlayer(new Vector3(0, 0, 10f), 0f);
            var barney = SpawnBarney(Vector3.zero, 180f);
            await Ready(barney);
            for (int frame = 0; frame < 30; frame++)
            {
                float x = Mathf.Lerp(-.95f, .95f, frame / 29f);
                var cam = new Vector3(x, 1.32f, -2.45f + Mathf.Abs(x) * .25f);
                await clip.Shot(cam, new Vector3(0, 1.02f, 0), "Barney Calhoun (npc_barney) | Idle\nBarneyFace: 57 bones, 63 flex rules | AR2 in hand",
                    null, frame == 14 ? "barney-idle" : null);
            }
            ForceState(barney, GActor.NpcState.Alert);
            for (int frame = 0; frame < 24; frame++)
                await clip.Shot(new Vector3(.35f, 1.32f, -2.2f), new Vector3(0, 1.04f, 0),
                    "Alert | expression BarneyAlert.vcd\nstate " + barney.State + " | activity " + barney.Activity,
                    null, frame == 12 ? "barney-alert" : null);
            ForceState(barney, GActor.NpcState.Combat);
            for (int frame = 0; frame < 24; frame++)
                await clip.Shot(new Vector3(-.5f, 1.3f, -2.1f), new Vector3(0, 1.04f, 0),
                    "Combat | expression BarneyCombat.vcd\nstate " + barney.State + " | activity " + barney.Activity,
                    null, frame == 12 ? "barney-combat" : null);
            Done.Add("clip gallery: orbit + alert + combat expressions");
        }
        await Cut();

        using (var clip = new Clip("lipsync"))
        {
            PlacePlayer(new Vector3(0, 0, 10f), 0f);
            var barney = SpawnBarney(Vector3.zero, 180f);
            await Ready(barney);
            barney.Body.ClearExpression();
            for (int frame = 0; frame < 60; frame++) await Awaitable.NextFrameAsync();
            var lip = barney.Body.Lip;
            var voice = barney.Body.Voice;
            var baseline = MouthWeights(barney.Body.Rig, mouthDescs);
            lip.Play(voiceClip, voiceData);
            Vector3 eye = barney.Body.EyePosition();
            Vector3 cam = eye + barney.transform.forward * .5f + Vector3.up * .02f;
            Vector3 look = eye + Vector3.up * -.01f;
            int moving = 0, speaking = 0;
            float maxDelta = 0f;
            bool started = false;
            for (int frame = 0; frame < 260; frame++)
            {
                bool playing = false;
                float delta = 0f, time = 0f;
                await clip.Shot(cam, look, null, () =>
                {
                    playing = voice.isPlaying;
                    time = voiceClip.frequency > 0 ? voice.timeSamples / (float)voiceClip.frequency : 0f;
                    delta = MouthDelta(barney.Body.Rig, mouthDescs, baseline);
                    maxDelta = Mathf.Max(maxDelta, delta);
                    if (playing) { speaking++; if (delta > .08f) moving++; }
                    clip.Text = string.Format("Lip sync | {0}\nt={1:0.00}/{2:0.00}s | mouth delta {3:0.00} | voice: {4}",
                        voiceKey, time, voiceClip.length, delta, voice.isPlaying ? "playing" : "rest");
                }, frame == 10 ? "barney-lipsync" : null);
                if (voice.isPlaying) started = true;
                if (started && !playing && delta <= .025f) break;
            }
            Require(started, "lipsync clip: voice never started.");
            Require(moving >= 5, "lipsync clip: mouth did not move (" + moving + " frames).");
            Done.Add("clip lipsync: " + speaking + " speaking frames, " + moving + " moving, max delta " + maxDelta.ToString("0.00"));
        }
        await Cut();

        using (var clip = new Clip("squad"))
        {
            PlacePlayer(new Vector3(0, 0, 2.6f), 180f);
            var barney = SpawnBarney(new Vector3(-1.4f, 0, 1.2f), 0f);
            await Ready(barney);
            for (int i = 0; i < 10; i++) await Awaitable.NextFrameAsync();
            barney.CommanderUse();
            Require(barney.InPlayerSquad, "squad clip: CommanderUse did not join the player squad.");
            Vector3 start = barney.transform.position;
            float moved = 0f;
            bool sawWalk = false;
            int advancingFrames = 0;
            float lastCycle = 0;
            for (int frame = 0; frame < 96; frame++)
            {
                Vector3 target = Vector3.Lerp(new Vector3(0, 0, 2.6f), new Vector3(0, 0, 5.2f), Mathf.Clamp01(frame / 80f));
                PlacePlayer(target, 180f);
                Vector3 mid = (target + barney.transform.position) * .5f;
                Vector3 cam = mid + new Vector3(2.4f, 1.45f, -1.0f);
                await clip.Shot(cam, mid + Vector3.up * .95f, null, () =>
                {
                    moved = Mathf.Max(moved, Vector3.Distance(start, barney.transform.position));
                    if (barney.Activity != null && (barney.Activity.StartsWith("ACT_WALK") || barney.Activity.StartsWith("ACT_RUN")))
                    {
                        sawWalk = true;
                        float cycle = barney.Body.Animator.Cycle;
                        if (barney.IsMoving && cycle > lastCycle + .001f) advancingFrames++;
                        lastCycle = cycle;
                    }
                    clip.Text = string.Format("Squad follow (use key / CommanderUse)\nin player squad: {0} | state {1} | activity {2}\nfollow distance {3:0.00} m | Barney moved {4:0.00} m",
                        barney.InPlayerSquad, barney.State, barney.Activity, Vector3.Distance(barney.transform.position, playerRoot.position), moved);
                }, frame == 44 ? "barney-follow" : null);
            }
            Require(advancingFrames >= 4, "Follow stride failed to advance: " + advancingFrames);
            Require(sawWalk, "squad clip: Barney never walked or ran after the player.");
            Require(moved > .4f, "squad clip: Barney did not move to follow (" + moved.ToString("0.00") + " m).");
            Done.Add("clip squad: followed " + moved.ToString("0.00") + " m");
        }
        await Cut();

        using (var clip = new Clip("combat"))
        {
            PlacePlayer(new Vector3(0, 0, 10f), 0f);
            var barney = SpawnBarney(Vector3.zero, 90f);
            SpawnEnemy(new Vector3(4.2f, 0, .2f), 180f, 500f);
            await Ready(barney);
            int shots = 0, attackFrames = 0;
            bool correctType = true;
            for (int frame = 0; frame < 96; frame++)
            {
                Vector3 cam = new Vector3(2.0f, 1.5f, -2.9f);
                await clip.Shot(cam, new Vector3(2.0f, 1.0f, .1f), null, () =>
                {
                    var mine = ShootLibrary.Instance.Shots.Where(s => s.owner == barney.transform).ToList();
                    shots = Mathf.Max(shots, mine.Count);
                    if (mine.Any(s => s.type != BulletType.AR2)) correctType = false;
                    if (barney.Activity == "ACT_RANGE_ATTACK_AR2" || barney.Activity == "ACT_RANGE_ATTACK_AR2_LOW") attackFrames++;
                    clip.Text = string.Format("Combat | AR2 (ACT_RANGE_ATTACK_AR2)\nstate {0} | activity {1} | shots {2}\nclip {3}/{4} | bullet type AR2: {5}",
                        barney.State, barney.Activity, mine.Count, WeaponFieldInt(barney, "Clip"), WeaponFieldInt(barney, "MaxClip"), correctType);
                }, frame == 30 ? "barney-ar2" : null);
            }
            Require(barney.State == GActor.NpcState.Combat, "combat clip: Barney never entered combat.");
            Require(shots > 0, "combat clip: Barney fired no AR2 shots.");
            Require(correctType, "combat clip: wrong bullet type.");
            Require(attackFrames > 0, "combat clip: ACT_RANGE_ATTACK_AR2 never played.");
            Done.Add("clip combat: " + shots + " AR2 shots, " + attackFrames + " attack frames");
        }
        await Cut();

        using (var clip = new Clip("death"))
        {
            PlacePlayer(new Vector3(0, 0, 10f), 0f);
            var barney = SpawnBarney(Vector3.zero, 180f);
            await Ready(barney);
            for (int frame = 0; frame < 12; frame++)
                await clip.Shot(new Vector3(.75f, 1.35f, -2.4f), new Vector3(0, .95f, 0),
                    "Barney Calhoun | 80 health\nAR2 equipped | 200 blast damage next", null, frame == 0 ? "barney-before-death" : null);
            Vector3 chest = barney.WorldSpaceCenter();
            barney.TakeDamage(200f, GTHealth.DamageType.Blast, chest, barney.transform.right);
            Require(barney.IsDead, "death clip: Barney is not dead after 200 blast damage.");
            var drop = Plugin.Instance.LastDroppedWeapon;
            Require(drop == null, "death clip: npc dropped " + (drop ? drop.name : "nothing") + ".");
            var corpse = Plugin.Instance.createdObjects.LastOrDefault(go => go && go.name.ToLowerInvariant().Contains("ragdoll"));
            if (corpse) Owned.Add(corpse);
            for (int frame = 0; frame < 44; frame++)
                await clip.Shot(new Vector3(1.1f, 1.45f, -2.6f), new Vector3(.1f, .55f, 0), null, () =>
                {
                    clip.Text = string.Format("Death | ragdoll, no weapon drop\nragdoll: {0} | corpse bodies moving: {1}",
                        corpse ? corpse.name : "(none)",
                        corpse ? corpse.GetComponentsInChildren<Rigidbody>().Count(b => b && b.linearVelocity.magnitude > .05f) : 0);
                }, frame == 10 ? "barney-ragdoll" : null);
            Done.Add("clip death: ragdoll, no drop");
        }
        await Cut();
        Done.Add("clips: " + string.Join(", ", FrameCounts.Select(p => p.Key + " " + p.Value + "f")));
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

            var face = StudioAssets.Face("BarneyFace");
            Require(face != null, "BarneyFace did not load from the bundle.");
            Require(face.Key == "barney", "BarneyFace has key " + face.Key + ", expected barney.");
            Require(!face.Female, "BarneyFace is marked female.");
            Require(face.Bones.Length == 57, "BarneyFace has " + face.Bones.Length + " bones, expected 57.");
            Require(face.Meshes.Length == 5, "BarneyFace has " + face.Meshes.Length + " meshes, expected 5.");
            Require(face.Flex != null && face.Flex.Rules.Length == 63, "BarneyFace has " + (face.Flex?.Rules.Length ?? 0) + " flex rules, expected 63.");
            Require(face.Flex.Lids.Length >= 4, "BarneyFace has " + face.Flex.Lids.Length + " eyelid rules, expected at least 4.");
            int shapes = 0, eyeMeshes = 0;
            foreach (var meshData in face.Meshes)
            {
                Require(meshData.mesh && meshData.mesh.vertexCount > 0, "BarneyFace mesh " + meshData.material + " is empty.");
                Require(StudioAssets.Texture(meshData.texture) != null, "Missing barney texture " + meshData.texture + ".");
                shapes += meshData.mesh.blendShapeCount;
                if (meshData.eye != null)
                {
                    eyeMeshes++;
                    Require(StudioAssets.Texture(meshData.eye.iris) != null, "Missing barney iris texture " + meshData.eye.iris + ".");
                }
            }
            Require(shapes > 0, "BarneyFace has no blend shapes.");
            Require(eyeMeshes == 2, "BarneyFace has " + eyeMeshes + " eye meshes, expected 2.");
            foreach (string tex in new[] { "bar_police_barneyface", "bar_police_bmouth", "bar_police_metrocop_sheet",
                         "bar_police_eyeball_l", "bar_police_eyeball_r", "bar_police_pupil_l", "bar_police_pupil_r" })
                Require(bundle.LoadAsset<Texture2D>(tex) != null, "Missing bundled texture " + tex + ".");
            Done.Add("face: 57 bones, 5 meshes, 63 flex rules, " + shapes + " blend shapes, " + face.Flex.Lids.Length + " lids");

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
                "Only " + bound + "/" + SourceTables.Keys.Length + " phoneme controllers drive barney shapes; unbound: " + string.Join(",", unbound));
            Done.Add("phonemes: " + bound + "/" + SourceTables.Keys.Length + " controllers drive " + mouthDescs.Count + " mouth descs" +
                (unbound.Count > 0 ? " (unbound: " + string.Join(",", unbound) + ")" : ""));

            var library = StudioAssets.Library("BarneyAnims");
            Require(library != null, "BarneyAnims did not load from the bundle.");
            Require(library.Bones.Length == 57, "BarneyAnims has " + library.Bones.Length + " bones, expected 57.");
            Require(library.Sequences.Length == 786, "BarneyAnims has " + library.Sequences.Length + " sequences, expected 786.");
            foreach (string pose in new[] { "move_yaw", "aim_yaw", "aim_pitch", "body_yaw", "spine_yaw", "neck_trans", "head_yaw", "head_pitch", "head_roll" })
                Require(library.LookupPoseParameter(pose) >= 0, "BarneyAnims lacks pose parameter " + pose + ".");
            foreach (string activity in new[] { "ACT_IDLE", "ACT_WALK", "ACT_RUN", "ACT_RANGE_ATTACK_AR2", "ACT_RELOAD_AR2",
                         "ACT_IDLE_ANGRY_AR2", "ACT_IDLE_AR2_RELAXED", "ACT_IDLE_AR2_STIMULATED", "ACT_WALK_AIM_AR2",
                         "ACT_WALK_AR2_RELAXED", "ACT_WALK_AR2_STIMULATED", "ACT_RUN_AIM_AR2_STIMULATED", "ACT_RUN_AR2_RELAXED",
                         "ACT_RUN_AR2_STIMULATED", "ACT_MELEE_ATTACK_SWING", "ACT_RANGE_ATTACK_THROW", "ACT_COWER",
                         "ACT_WALK_PANICKED", "ACT_RUN_PROTECTED", "ACT_COVER_LOW" })
                Require(library.HasActivity(activity), "BarneyAnims lacks " + activity + ".");
            Done.Add("anims: 57 bones, " + library.Sequences.Length + " sequences, " + library.PoseParams.Length + " pose params");

            foreach (string clipName in new[] { "barney_tile1", "barney_tile2", "barney_tile3", "barney_tile4",
                         "barney_gear1", "barney_gear2", "barney_gear3", "barney_gear4", "barney_gear5", "barney_gear6",
                         "barney_ohshit03", "barney_pain03", "barney_pain10" })
            {
                var clip = bundle.LoadAsset<AudioClip>(clipName);
                Require(clip && clip.length > 0f, "Missing or empty bundled audio " + clipName + ".");
            }
            Done.Add("audio: 13 footstep and death clips");

            var bank = ChoreoAssets.Bank;
            Require(bank != null, "No scene bank.");
            foreach (string scene in new[] { "scenes/Expressions/BarneyIdle.vcd", "scenes/Expressions/BarneyAlert.vcd", "scenes/Expressions/BarneyCombat.vcd" })
                Require(bank.SubScene(scene) != null, "Scene bank lacks " + scene + ".");
            var lines = (System.Collections.Generic.Dictionary<string, string[]>)typeof(BarneyCalhoun)
                .GetField("FallbackLines", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
            foreach (var group in lines.Values)
                foreach (var line in group)
                    Require((line.StartsWith("npc_barney.ba_") || line.StartsWith("ep_01.ba_")) &&
                        bank.Resolve(line, false, out var take, out var sentence) && take && sentence != null,
                        "Missing HL2 Barney recording or sentence: " + line);
            string voiceKey = null;
            AudioClip voiceClip = null;
            SentenceData voiceData = null;
            foreach (string candidate in new[] { "npc_barney.ba_bringiton", "npc_barney.ba_covermegord", "npc_barney.ba_damnit",
                         "npc_barney.ba_danger02", "npc_barney.ba_letsgo", "npc_barney.ba_letsdoit", "npc_barney.ba_imwithyou",
                         "npc_barney.ba_lookout", "npc_barney.ba_getdown", "npc_barney.ba_hurryup", "npc_barney.ba_ohyeah" })
            {
                if (bank.Resolve(candidate, false, out var clip, out var data) && clip && data != null && data.Phones.Length > 8 && clip.length > .5f)
                {
                    voiceKey = candidate; voiceClip = clip; voiceData = data;
                    break;
                }
            }
            Require(voiceKey != null, "No barney voice line with baked phonemes resolved from the bank.");
            Done.Add("voice: " + voiceKey + " " + voiceClip.length.ToString("0.00") + "s, " + voiceData.Phones.Length + " phonemes");

            SetUpScene();
            Time.captureFramerate = 20;
            PlacePlayer(new Vector3(0, 0, 1.7f), 180f);
            var go = new GameObject("Barney fixture");
            go.transform.SetPositionAndRotation(new Vector3(0, 0, 0), Quaternion.identity);
            var barney = go.AddComponent<BarneyCalhoun>();
            for (int i = 0; i < 30 && barney.Body == null; i++) await Awaitable.NextFrameAsync();
            Require(barney.Body != null && barney.Body.Rig != null, "Barney built no body.");
            Require(barney.ClassName == "npc_barney", "Barney ClassName is " + barney.ClassName + ".");
            Require(barney.FaceName == "BarneyFace" && barney.LibraryName == "BarneyAnims", "Barney face or library name is wrong.");
            Require(barney.MaxHealth == 80f && barney.Health == 80f, "Barney health is " + barney.Health + "/" + barney.MaxHealth + ", expected 80.");
            var rig = barney.Body.Rig;
            Require(rig.Face == face, "Barney's rig did not use BarneyFace.");
            Require(rig.Bones.Length == 57, "Barney's rig has " + rig.Bones.Length + " bones.");
            Require(rig.Renderers.Length == 5, "Barney's rig has " + rig.Renderers.Length + " renderers.");
            foreach (var renderer in rig.Renderers)
            {
                Require(renderer && renderer.sharedMesh, "Barney has an empty skinned mesh.");
                Require(renderer.sharedMesh.boneWeights.Length == renderer.sharedMesh.vertexCount && renderer.bones.Length == face.Bones.Length,
                    "Barney mesh is not skinned to the face skeleton.");
            }
            Require(barney.Body.Bindings.actors != null && barney.Body.Bindings.actors.Any(a => a != null && a.name == "Actor1" && a.target == barney.transform),
                "Barney did not bind Actor1 for his expression scenes.");
            Require(barney.HasWeapon, "Barney has no weapon.");
            var weapon = WeaponField.GetValue(barney);
            var kind = weapon?.GetType().GetField("Kind").GetValue(weapon)?.ToString();
            Require(kind == "Ar2", "Barney's weapon is " + kind + ", expected Ar2.");
            var weaponModel = weapon?.GetType().GetField("Model").GetValue(weapon) as GameObject;
            Require(weaponModel != null, "Barney's AR2 model was not attached.");
            var ar2Prop = StudioAssets.Face("cit_prop_w_irifle");
            Require(ar2Prop != null && ar2Prop.Meshes.Length > 0 && ar2Prop.Meshes.All(part => StudioAssets.Texture(part.texture) != null),
                "The AR2 prop did not load from the bundle.");
            Done.Add("spawn: body built, Actor1 bound, AR2 attached");

            async Task<(string text, float scene, float shape)> CheckExpression(GActor.NpcState state, string label)
            {
                ForceState(barney, state);
                await Awaitable.NextFrameAsync();
                Require(barney.Body.Expression.Playing, label + " expression scene did not start.");
                Require(barney.Body.Expression.Duration > 0f, label + " expression scene has no duration.");
                float maxScene = 0f, maxShape = 0f;
                for (int frame = 0; frame < 60; frame++)
                {
                    await Awaitable.NextFrameAsync();
                    maxScene = Mathf.Max(maxScene, MaxSceneWeight(barney.Body.Lip));
                    maxShape = Mathf.Max(maxShape, MaxBlendWeight(rig));
                    if (maxScene > .01f && maxShape > .005f) break;
                }
                Require(maxScene > .01f, label + " expression scene never produced flex weights.");
                Require(maxShape > .005f, label + " expression scene never moved a blend shape.");
                string text = label + ": scene " + barney.Body.Expression.Duration.ToString("0.00") + "s, max scene weight " +
                    maxScene.ToString("0.00") + ", max shape " + maxShape.ToString("0.00");
                return (text, maxScene, maxShape);
            }
            var alert = await CheckExpression(GActor.NpcState.Alert, "Alert");
            var combat = await CheckExpression(GActor.NpcState.Combat, "Combat");
            ForceState(barney, GActor.NpcState.Idle);
            await Awaitable.NextFrameAsync();
            Require(barney.Body.Expression.Playing, "Idle expression scene did not start.");
            Done.Add("expressions: " + alert.text + "; " + combat.text + "; Idle playing");

            barney.Body.ClearExpression();
            for (int frame = 0; frame < 60; frame++) await Awaitable.NextFrameAsync();
            var lip = barney.Body.Lip;
            var voice = barney.Body.Voice;
            var baseline = MouthWeights(rig, mouthDescs);
            lip.Play(voiceClip, voiceData);
            Require(voice.clip == voiceClip, "Barney's voice source did not take the clip.");
            int speakingFrames = 0, movingFrames = 0, restFrames = 0, frames = 0;
            float maxWeight = 0f, maxController = 0f, maxAfterStop = 0f, lastTime = 0f, playReal = 0f, stopTime = -1f;
            float startReal = Time.realtimeSinceStartup, lastReal = startReal;
            bool finished = false;
            for (frames = 0; !finished && frames < 500000 && Time.realtimeSinceStartup - startReal < 30f; frames++)
            {
                await Awaitable.NextFrameAsync();
                float nowReal = Time.realtimeSinceStartup;
                float realDelta = Mathf.Max(0f, nowReal - lastReal);
                lastReal = nowReal;
                bool playing = voice.isPlaying;
                float time = voiceClip.frequency > 0 ? voice.timeSamples / (float)voiceClip.frequency : 0f;
                float delta = MouthDelta(rig, mouthDescs, baseline);
                maxController = Mathf.Max(maxController, MaxMixedWeight(lip));
                if (playing)
                {
                    speakingFrames++;
                    playReal += realDelta;
                    lastTime = time;
                    if (delta > .08f) movingFrames++;
                    maxWeight = Mathf.Max(maxWeight, delta);
                    Require(time <= voiceClip.length + .1f, "Voice timeSamples passed clip length.");
                }
                else if (speakingFrames > 0)
                {
                    if (stopTime < 0f) stopTime = Time.time;
                    maxAfterStop = Mathf.Max(maxAfterStop, delta);
                    if (delta <= .025f) restFrames++;
                    if (Time.time - stopTime > 2f && restFrames < 6)
                        throw new FixtureFailure("Barney's mouth did not rest after the line within 2s (max " + maxAfterStop.ToString("0.000") +
                            ", dt " + Time.deltaTime.ToString("0.0000") + ", rest " + restFrames + ", diff: " +
                            MouthDiffReport(rig, mouthDescs, baseline) + ").");
                    if (restFrames >= 6) finished = true;
                }
                else if (nowReal - startReal > 2f)
                {
                    throw new FixtureFailure("Barney's voice AudioSource never started playing (frames " + frames + ").");
                }
            }
            Require(finished, "Barney's voice did not finish in time (frames " + frames + ", simulated " + (Time.time - stopTime).ToString("0.00") +
                "s after stop, speaking " + speakingFrames + ", playing " + voice.isPlaying + ", time " + lastTime.ToString("0.00") + "/" +
                voiceClip.length.ToString("0.00") + ", real " + playReal.ToString("0.00") + ", rest frames " + restFrames +
                ", max after stop " + maxAfterStop.ToString("0.000") + ", dt " + Time.deltaTime.ToString("0.0000") + ").");
            Require(movingFrames >= 5, "Barney's mouth did not move during speech (" + movingFrames + " frames).");
            Require(Mathf.Abs(lastTime - playReal) < .35f, "Barney's lip sync drifted from AudioSource.timeSamples (clip " +
                lastTime.ToString("0.00") + "s vs real " + playReal.ToString("0.00") + "s).");
            Require(maxWeight > .3f, "Barney's phoneme weights stayed low (" + maxWeight.ToString("0.000") + ").");
            Require(maxController > .05f, "Barney's phoneme controllers stayed at zero.");
            Done.Add("lipsync: " + voiceKey + ", " + speakingFrames + " speaking frames, " + movingFrames + " moving, max mouth " +
                maxWeight.ToString("0.00") + ", max controller " + maxController.ToString("0.00") + ", clip " +
                lastTime.ToString("0.00") + "s vs real " + playReal.ToString("0.00") + "s, rested after " + restFrames + " frames");

            var locomotion = typeof(GActor).GetMethod("Locomotion", BindingFlags.Instance | BindingFlags.NonPublic);
            object[] moveArgs = { "ACT_IDLE", barney.transform.forward, .05f, false };
            locomotion.Invoke(barney, moveArgs);
            Require(barney.Activity == "ACT_WALK", "Stationary sequence did not fall back to walking.");
            barney.Body.Animator.Cycle = .43f;
            locomotion.Invoke(barney, moveArgs);
            Require(Mathf.Abs(barney.Body.Animator.Cycle - .43f) < .001f, "Walk cycle restarted on fallback.");
            barney.SetActivity("ACT_IDLE");
            Done.Add("locomotion: repeated stationary request preserved walk cycle");

            Require(!barney.InPlayerSquad, "Barney started in a squad.");
            barney.CommanderUse();
            Require(barney.InPlayerSquad, "CommanderUse did not put Barney in the player squad.");
            Require(barney.Expresser.LastConcept == Concepts.Use && barney.Expresser.LastDuration > 0f,
                "Barney did not speak TLK_USE (concept " + (barney.Expresser.LastConcept ?? "none") + ").");
            Require(barney.Body.Voice.clip != null && barney.Body.Voice.clip.length > 0f, "Barney did not start a TLK_USE voice clip.");
            Done.Add("voice: TLK_USE line " + barney.Expresser.LastDuration.ToString("0.00") + "s");
            Require(HEVSuit.Instance.currentSquad != null && HEVSuit.Instance.currentSquad.NumMembers >= 2,
                "CommanderUse did not create a squad with Barney in it.");
            barney.CommanderUse();
            Require(!barney.InPlayerSquad, "A second CommanderUse did not make Barney leave the squad.");
            Done.Add("use: CommanderUse joins and leaves the player squad");

            await RecordClips(face, voiceKey, voiceClip, voiceData);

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
