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

public static class AlyxVanceFixture
{
    private const string Key = "GPhys.TestAlyxVance";
    private const string Output = "AlyxVanceOutput";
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
        string alyx = Path.Combine(AssetsRoot, "NPCs/AlyxVance");
        Require(File.Exists(Path.Combine(alyx, "Faces", "AlyxFace.bytes")), "Missing AlyxFace.bytes.");
        Require(File.Exists(Path.Combine(alyx, "AlyxAnims.bytes")), "Missing AlyxAnims.bytes.");
        Require(File.Exists(Path.Combine(alyx, "alyx_prop_emptool.bytes")), "Missing alyx_prop_emptool.bytes.");
        Require(File.Exists(Path.Combine(alyx, "alyx_prop_emptool_anims.bytes")), "Missing alyx_prop_emptool_anims.bytes.");
        Require(Directory.GetFiles(Path.Combine(alyx, "Textures"), "*.png").Length == 10, "Expected 10 alyx textures.");
        Require(Directory.GetFiles(Path.Combine(alyx, "Audio"), "*.wav").Length == 36, "Expected 36 alyx audio clips.");
        Require(File.Exists(Path.Combine(alyx, "Audio", "alyx_gun_fire5.wav")), "Missing alyx_gun_fire5.wav.");
        Require(File.Exists(Path.Combine(alyx, "Audio", "alyx_gun_fire6.wav")), "Missing alyx_gun_fire6.wav.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Choreo", "SourceScenes.bytes")), "Missing the scene bank.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "ResponseRules.bytes")), "Missing ResponseRules.bytes.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "Props", "cit_prop_w_pistol.bytes")), "Missing the pistol prop.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "Props", "cit_prop_w_pistol_pistol.png")), "Missing the pistol prop texture.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "Props", "cit_prop_w_alyx_gun.bytes")), "Missing the Alyx gun prop.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "Props", "cit_prop_w_alyx_gun_alexgun.png")), "Missing the Alyx gun prop texture.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Choreo", "Citizen", "dark_eyeball_l.mat")), "Missing the eye material template.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.mat")), "Missing the body material template.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "ministrider_shader.shadergraph")), "Missing the body shader graph.");
        Require(File.Exists(Path.Combine(AssetsRoot, "Models", "hunter", "MinistriderRealtimeLighting.hlsl")), "Missing the body shader custom function.");
        Require(Directory.GetFiles(Path.Combine(AssetsRoot, "Choreo", "Voice"), "*.wav").Length >= 20,
            "The alyx voice lines were not copied into the fixture.");
    }

    static string[] BundleAssetPaths()
    {
        string data = Application.dataPath.Replace(System.IO.Path.DirectorySeparatorChar, '/');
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
                paths.Add("Assets/" + file.Replace(System.IO.Path.DirectorySeparatorChar, '/').Substring(data.Length + 1));
            }
        }
        Add("BundledAssets/GPhys/NPCs/AlyxVance", new[] { ".bytes", ".wav", ".png" });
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
        Require(assets.Length > 60, "Only " + assets.Length + " alyx assets were found to pack.");
        foreach (string asset in assets)
            Require(File.Exists(Path.GetFullPath(asset)), "Bundle asset does not exist: " + asset);
        var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "Could not pack the alyx gphys bundle.");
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
    static readonly FieldInfo EmpField = typeof(AlyxVance).GetField("empTool", Private);
    static readonly MethodInfo AnimEventMethod = typeof(GActor).GetMethod("HandleAnimEvent", Private);
    static readonly List<GameObject> Owned = new List<GameObject>();
    static readonly List<AlyxVance> Thinkers = new List<AlyxVance>();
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


    static object WeaponFieldValue(AlyxVance alyx, string name)
    {
        var weapon = WeaponField.GetValue(alyx);
        return weapon == null ? null : weapon.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(weapon);
    }

    static int WeaponFieldInt(AlyxVance alyx, string name) => WeaponFieldValue(alyx, name) is int value ? value : 0;

    static Vector3 EmpCamera(Transform actor, Vector3 point) => point + actor.forward * .58f + actor.right * .36f + Vector3.up * .08f;
    static Vector3 FootCamera(Transform actor) => actor.position + actor.forward * 1.9f + actor.right * .8f + Vector3.up * .75f;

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
            camera = new GameObject("Alyx test capture").AddComponent<Camera>();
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
        foreach (var alyx in Thinkers)
        {
            if (!alyx || alyx.IsDead || !alyx.gameObject.activeInHierarchy || alyx.Body == null) continue;
            try { ThinkMethod.Invoke(alyx, null); }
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

    static AlyxVance SpawnAlyx(Vector3 position, float yaw)
    {
        var go = new GameObject("Alyx fixture");
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var alyx = go.AddComponent<AlyxVance>();
        Owned.Add(go);
        Thinkers.Add(alyx);
        return alyx;
    }

    static async Task Ready(AlyxVance alyx)
    {
        for (int i = 0; i < 30 && (!alyx || alyx.Body == null); i++) await Awaitable.NextFrameAsync();
        Require(alyx && alyx.Body != null && alyx.Body.Rig != null, "Alyx built no body for a clip.");
        VerifyBodyMaterial(alyx.Body, "Alyx");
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
        foreach (var old in Object.FindObjectsByType<AlyxVance>(FindObjectsSortMode.None)) Object.Destroy(old.gameObject);
        ClearOwned();
        await Awaitable.NextFrameAsync();
        AllySpeechManager.NoTalkDelay = true;
        var mouthDescs = PhonemeDescs(face);

        using (var clip = new Clip("gallery"))
        {
            PlacePlayer(new Vector3(0, 0, 10f), 0f);
            var alyx = SpawnAlyx(Vector3.zero, 180f);
            await Ready(alyx);
            var hand = alyx.Body.Rig.Bone("ValveBiped.Bip01_R_Hand");
            var head = alyx.Body.Rig.Bone("ValveBiped.Bip01_Head1");
            Vector3 handPos = hand ? hand.position : Vector3.zero;
            Quaternion handRot = hand ? hand.rotation : Quaternion.identity;
            Vector3 headPos = head ? head.position : Vector3.zero;
            Quaternion headRot = head ? head.rotation : Quaternion.identity;
            float maxPose = 0f;
            for (int frame = 0; frame < 40; frame++)
            {
                float x = Mathf.Lerp(-.95f, .95f, frame / 39f);
                var cam = new Vector3(x, 1.32f, -2.45f + Mathf.Abs(x) * .25f);
                await clip.Shot(cam, new Vector3(0, 1.02f, 0), null, () =>
                {
                    float handDelta = hand ? Vector3.Distance(handPos, hand.position) * 100f + Quaternion.Angle(handRot, hand.rotation) : 0f;
                    float headDelta = head ? Vector3.Distance(headPos, head.position) * 100f + Quaternion.Angle(headRot, head.rotation) : 0f;
                    maxPose = Mathf.Max(maxPose, Mathf.Max(handDelta, headDelta));
                    clip.Text = string.Format("Alyx Vance (npc_alyx) | Idle\nAlyxFace: 85 bones, 7 meshes, 102 flex rules\npistol in right hand | EMP tool on hip | idle pose delta {0:0.0}", maxPose);
                }, frame == 20 ? "alyx-idle" : null);
            }
            Require(maxPose > .5f, "gallery clip: Alyx's idle skeleton did not move (" + maxPose.ToString("0.000") + ").");
            Done.Add("clip gallery: idle skeleton moved, pose delta " + maxPose.ToString("0.0"));

            Vector3 eye = alyx.Body.EyePosition();
            Vector3 faceCam = eye + alyx.transform.forward * .62f + Vector3.up * .01f;
            Vector3 faceLook = eye + Vector3.up * -.015f;
            for (int frame = 0; frame < 20; frame++)
                await clip.Shot(faceCam, faceLook, "Face close-up | AlyxFace: 85 bones, 7 meshes, 102 flex rules\nstate " + alyx.State +
                    " | activity " + alyx.Activity + " | look-at eyes + phoneme shapes", null, frame == 10 ? "alyx-face" : null);

            ForceState(alyx, GActor.NpcState.Alert);
            for (int frame = 0; frame < 24; frame++)
                await clip.Shot(new Vector3(.35f, 1.32f, -2.2f), new Vector3(0, 1.04f, 0),
                    "Alert | expression CitizenAlert_loop.vcd\nstate " + alyx.State + " | activity " + alyx.Activity,
                    null, frame == 12 ? "alyx-alert" : null);
            ForceState(alyx, GActor.NpcState.Combat);
            for (int frame = 0; frame < 24; frame++)
                await clip.Shot(new Vector3(-.5f, 1.3f, -2.1f), new Vector3(0, 1.04f, 0),
                    "Combat | expression CitizenCombat_loop.vcd\nstate " + alyx.State + " | activity " + alyx.Activity,
                    null, frame == 12 ? "alyx-combat" : null);
            Done.Add("clip gallery: face close-up + alert + combat expressions");
        }
        await Cut();

        using (var clip = new Clip("emptool"))
        {
            PlacePlayer(new Vector3(0, 0, 10f), 0f);
            var alyx = SpawnAlyx(Vector3.zero, 180f);
            await Ready(alyx);
            var emp = EmpField.GetValue(alyx) as GameObject;
            Require(emp != null, "emptool clip: Alyx created no EMP tool.");
            var prop = StudioAssets.Face("alyx_prop_emptool");
            Require(prop != null && prop.Meshes.Length > 0 && prop.Meshes.All(part => StudioAssets.Texture(part.texture) != null),
                "The EMP prop did not load from the bundle.");
            var empRenderers = emp.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Require(empRenderers.Length > 0 && empRenderers.All(r => r && r.sharedMesh && r.sharedMesh.vertexCount > 0),
                "emptool clip: EMP prop has no skinned mesh.");
            var holster = alyx.Body.Rig.Bone("ValveBiped.Bip01_Pelvis");
            Require(holster && emp.transform.parent == holster, "emptool clip: EMP tool did not start on the pelvis holster.");
            var empAnim = emp.GetComponent<StudioAnimator>();
            var boneTransforms = emp.GetComponentsInChildren<Transform>(true);
            var extender = boneTransforms.FirstOrDefault(t => t.name == "EMP_tool.extender");
            var cubeA = boneTransforms.FirstOrDefault(t => t.name == "EMP_tool.cube");
            var cubeB = boneTransforms.FirstOrDefault(t => t.name == "EMP_tool.cube1");
            Require(empAnim != null && empAnim.Library != null && extender != null && cubeA != null && cubeB != null,
                "emptool clip: EMP prop has no animation library or prong bones.");
            int idleSeq = empAnim.Library.LookupSequence("idle"), openSeq = empAnim.Library.LookupSequence("open"), closeSeq = empAnim.Library.LookupSequence("close");
            Require(idleSeq >= 0 && openSeq >= 0 && closeSeq >= 0 && empAnim.Library.LookupSequence("openstate") >= 0,
                "emptool clip: EMP prop is missing idle/open/openstate/close sequences.");
            Require(empAnim.Sequence == idleSeq, "emptool clip: EMP prop did not start on idle.");
            float idleExt = extender.localPosition.y;
            Vector3 idleExtLocal = emp.transform.InverseTransformPoint(extender.position);
            Vector3 idleCubeLocal = emp.transform.InverseTransformPoint(cubeA.position);
            for (int frame = 0; frame < 24; frame++)
            {
                Vector3 point = emp.transform.position;
                await clip.Shot(EmpCamera(alyx.transform, point), point, null, () =>
                {
                    clip.Text = string.Format("EMP tool | holster (Emp_Holster)\nparent: {0} | meshes {1} | textures {2}\nattachment {3}",
                        emp.transform.parent ? emp.transform.parent.name : "(none)", prop.Meshes.Length,
                        prop.Meshes.Count(part => StudioAssets.Texture(part.texture) != null), EmpField.GetValue(alyx));
                }, frame == 10 ? "alyx-emptool-holster" : null);
            }
            AnimEventMethod.Invoke(alyx, new object[] { new StudioAnimLibrary.Event
            {
                name = "AE_ALYX_EMPTOOL_ATTACHMENT", options = "anim_attachment_RH", id = 0
            } });
            var rightHandAttachment = alyx.Body.Rig.Bone("ValveBiped.Anim_Attachment_RH");
            Require(rightHandAttachment && emp.transform.parent == rightHandAttachment,
                "emptool clip: AE_ALYX_EMPTOOL_ATTACHMENT did not move the EMP tool to the right hand (" +
                (emp.transform.parent ? emp.transform.parent.name : "(none)") + ").");
            AnimEventMethod.Invoke(alyx, new object[] { new StudioAnimLibrary.Event
            {
                name = "AE_ALYX_EMPTOOL_SEQUENCE", options = "open", id = 0
            } });
            for (int frame = 0; frame < 30; frame++)
            {
                Vector3 point = emp.transform.position;
                await clip.Shot(EmpCamera(alyx.transform, point), point, null, () =>
                {
                    clip.Text = string.Format("EMP tool | right hand (anim_attachment_RH)\nparent: {0} | event AE_ALYX_EMPTOOL_ATTACHMENT\nsequence open | extender {1:0.000} m",
                        emp.transform.parent ? emp.transform.parent.name : "(none)", extender.localPosition.y);
                }, frame == 20 ? "alyx-emptool-hand" : null);
            }
            Require(empAnim.Sequence == openSeq && empAnim.SequenceFinished,
                "emptool clip: EMP open sequence did not play to the end (sequence " + empAnim.Sequence + ", finished " + empAnim.SequenceFinished + ").");
            Require(extender.localPosition.y - idleExt > .04f, "emptool clip: EMP open sequence did not extend the prongs (delta " +
                (extender.localPosition.y - idleExt).ToString("0.000") + " m).");
            Vector3 openExtLocal = emp.transform.InverseTransformPoint(extender.position);
            Vector3 openCubeLocal = emp.transform.InverseTransformPoint(cubeA.position);
            Require(openExtLocal.z - idleExtLocal.z > .04f && openCubeLocal.z - idleCubeLocal.z > .04f &&
                Mathf.Abs(openCubeLocal.x) > Mathf.Abs(idleCubeLocal.x) + .015f,
                "emptool clip: EMP open prongs did not slide forward and spread (extender " + openExtLocal.z.ToString("0.000") +
                " m, cube forward " + (openCubeLocal.z - idleCubeLocal.z).ToString("0.000") + " m, spread " +
                (Mathf.Abs(openCubeLocal.x) - Mathf.Abs(idleCubeLocal.x)).ToString("0.000") + " m).");
            AnimEventMethod.Invoke(alyx, new object[] { new StudioAnimLibrary.Event
            {
                name = "AE_ALYX_EMPTOOL_SEQUENCE", options = "close", id = 0
            } });
            for (int frame = 0; frame < 30; frame++)
            {
                Vector3 point = emp.transform.position;
                await clip.Shot(EmpCamera(alyx.transform, point), point, null, () =>
                {
                    clip.Text = "EMP tool | closing\nsequence close | extender " + extender.localPosition.y.ToString("0.000") + " m";
                });
            }
            Require(empAnim.Sequence == closeSeq && Mathf.Abs(extender.localPosition.y - idleExt) < .015f,
                "emptool clip: EMP close sequence did not return the prongs (delta " + (extender.localPosition.y - idleExt).ToString("0.000") + " m).");
            AnimEventMethod.Invoke(alyx, new object[] { new StudioAnimLibrary.Event
            {
                name = "AE_ALYX_EMPTOOL_ATTACHMENT", options = "Emp_Holster", id = 0
            } });
            AnimEventMethod.Invoke(alyx, new object[] { new StudioAnimLibrary.Event
            {
                name = "AE_ALYX_EMPTOOL_SEQUENCE", options = "idle", id = 0
            } });
            Require(emp.transform.parent == holster, "emptool clip: EMP tool did not return to the holster.");
            for (int frame = 0; frame < 20; frame++)
            {
                Vector3 point = emp.transform.position;
                await clip.Shot(EmpCamera(alyx.transform, point), point, null, () =>
                {
                    clip.Text = "EMP tool | back on the holster\nparent: " + (emp.transform.parent ? emp.transform.parent.name : "(none)") + " | sequence idle";
                }, frame == 8 ? "alyx-emptool-return" : null);
            }
            Require(empAnim.Sequence == idleSeq, "emptool clip: EMP prop did not return to idle.");
            Done.Add("clip emptool: holster -> right hand -> open -> close -> holster, " + prop.Meshes.Length + " prop mesh(es), 4 prop sequences");
        }
        await Cut();

        using (var clip = new Clip("footik"))
        {
            PlacePlayer(new Vector3(0, 0, 10f), 0f);
            var alyx = SpawnAlyx(Vector3.zero, 0f);
            await Ready(alyx);
            var anim = alyx.Body.Animator;
            var lf = alyx.Body.Rig.Bone("ValveBiped.Bip01_L_Foot");
            var rf = alyx.Body.Rig.Bone("ValveBiped.Bip01_R_Foot");
            Require(lf && rf && anim && anim.FootIK, "footik clip: Alyx has no foot bones or foot IK.");
            for (int i = 0; i < 12; i++) await Awaitable.NextFrameAsync();
            Vector3 localL0 = alyx.transform.InverseTransformPoint(lf.position);
            Vector3 localR0 = alyx.transform.InverseTransformPoint(rf.position);
            Quaternion rotL0 = Quaternion.Inverse(alyx.transform.rotation) * lf.rotation;
            Quaternion rotR0 = Quaternion.Inverse(alyx.transform.rotation) * rf.rotation;
            alyx.transform.position += alyx.transform.right * .2f;
            for (int frame = 0; frame < 90; frame++)
                await clip.Shot(FootCamera(alyx.transform), alyx.transform.position + Vector3.up * .65f, null, () =>
                {
                    clip.Text = "Foot IK | idle release\nfeet return to the animated stance, then plant again";
                }, frame == 80 ? "alyx-footik-idle" : null);
            Vector3 localL1 = alyx.transform.InverseTransformPoint(lf.position);
            Vector3 localR1 = alyx.transform.InverseTransformPoint(rf.position);
            float idleL = Vector2.Distance(new Vector2(localL0.x, localL0.z), new Vector2(localL1.x, localL1.z));
            float idleR = Vector2.Distance(new Vector2(localR0.x, localR0.z), new Vector2(localR1.x, localR1.z));
            Require(idleL < .07f && idleR < .07f, "footik clip: idle feet stayed latched (L " +
                idleL.ToString("0.000") + " m, R " + idleR.ToString("0.000") + " m from the default stance).");
            var faceTowards = typeof(GActor).GetMethod("FaceTowards", Private);
            Require(faceTowards != null, "footik clip: GActor.FaceTowards is missing.");
            faceTowards.Invoke(alyx, new object[] { alyx.transform.position + Quaternion.Euler(0, 70f, 0) * Vector3.forward * 4f });
            for (int frame = 0; frame < 45; frame++)
                await clip.Shot(FootCamera(alyx.transform), alyx.transform.position + Vector3.up * .65f, null, () =>
                {
                    clip.Text = "Foot IK | turn release\nyaw " + alyx.transform.eulerAngles.y.ToString("0") + " deg";
                }, frame == 40 ? "alyx-footik-turn" : null);
            float yawOff = Mathf.Abs(Mathf.DeltaAngle(alyx.transform.eulerAngles.y, 70f));
            Require(yawOff < 8f, "footik clip: Alyx did not turn to 70 degrees (at " + alyx.transform.eulerAngles.y.ToString("0.0") + ").");
            float turnL = Quaternion.Angle(rotL0, Quaternion.Inverse(alyx.transform.rotation) * lf.rotation);
            float turnR = Quaternion.Angle(rotR0, Quaternion.Inverse(alyx.transform.rotation) * rf.rotation);
            Vector3 localL2 = alyx.transform.InverseTransformPoint(lf.position);
            Vector3 localR2 = alyx.transform.InverseTransformPoint(rf.position);
            float turnPos = Mathf.Max(Vector2.Distance(new Vector2(localL0.x, localL0.z), new Vector2(localL2.x, localL2.z)),
                Vector2.Distance(new Vector2(localR0.x, localR0.z), new Vector2(localR2.x, localR2.z)));
            Require(turnL < 15f && turnR < 15f && turnPos < .09f, "footik clip: feet did not return to the default stance after the turn (L " +
                turnL.ToString("0.0") + " deg, R " + turnR.ToString("0.0") + " deg, pos " + turnPos.ToString("0.000") + " m).");
            Done.Add("clip footik: idle feet returned " + Mathf.Max(idleL, idleR).ToString("0.000") + " m to default, turn returned " +
                Mathf.Max(turnL, turnR).ToString("0.0") + " deg / " + turnPos.ToString("0.000") + " m");
        }
        await Cut();

        using (var clip = new Clip("lipsync"))
        {
            PlacePlayer(new Vector3(0, 0, 10f), 0f);
            var alyx = SpawnAlyx(Vector3.zero, 180f);
            await Ready(alyx);
            alyx.Body.ClearExpression();
            for (int frame = 0; frame < 60; frame++) await Awaitable.NextFrameAsync();
            var lip = alyx.Body.Lip;
            var voice = alyx.Body.Voice;
            var baseline = MouthWeights(alyx.Body.Rig, mouthDescs);
            lip.Play(voiceClip, voiceData);
            Vector3 eye = alyx.Body.EyePosition();
            Vector3 cam = eye + alyx.transform.forward * .5f + Vector3.up * .02f;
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
                    delta = MouthDelta(alyx.Body.Rig, mouthDescs, baseline);
                    maxDelta = Mathf.Max(maxDelta, delta);
                    if (playing) { speaking++; if (delta > .08f) moving++; }
                    clip.Text = string.Format("Lip sync | {0}\nt={1:0.00}/{2:0.00}s | mouth delta {3:0.00} | voice: {4}",
                        voiceKey, time, voiceClip.length, delta, voice.isPlaying ? "playing" : "rest");
                }, frame == 10 ? "alyx-lipsync" : null);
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
            var alyx = SpawnAlyx(new Vector3(-1.4f, 0, 1.2f), 0f);
            await Ready(alyx);
            for (int i = 0; i < 10; i++) await Awaitable.NextFrameAsync();
            alyx.CommanderUse();
            Require(alyx.InPlayerSquad, "squad clip: CommanderUse did not join the player squad.");
            Vector3 start = alyx.transform.position;
            float moved = 0f;
            bool sawWalk = false;
            for (int frame = 0; frame < 96; frame++)
            {
                Vector3 target = Vector3.Lerp(new Vector3(0, 0, 2.6f), new Vector3(0, 0, 5.2f), Mathf.Clamp01(frame / 80f));
                PlacePlayer(target, 180f);
                Vector3 mid = (target + alyx.transform.position) * .5f;
                Vector3 cam = mid + new Vector3(2.4f, 1.45f, -1.0f);
                await clip.Shot(cam, mid + Vector3.up * .95f, null, () =>
                {
                    moved = Mathf.Max(moved, Vector3.Distance(start, alyx.transform.position));
                    if (alyx.Activity != null && (alyx.Activity.StartsWith("ACT_WALK") || alyx.Activity.StartsWith("ACT_RUN"))) sawWalk = true;
                    clip.Text = string.Format("Squad follow (use key / CommanderUse)\nin player squad: {0} | state {1} | activity {2}\nfollow distance {3:0.00} m | Alyx moved {4:0.00} m",
                        alyx.InPlayerSquad, alyx.State, alyx.Activity, Vector3.Distance(alyx.transform.position, playerRoot.position), moved);
                }, frame == 44 ? "alyx-follow" : null);
            }
            Require(sawWalk, "squad clip: Alyx never walked or ran after the player.");
            Require(moved > .4f, "squad clip: Alyx did not move to follow (" + moved.ToString("0.00") + " m).");
            Done.Add("clip squad: followed " + moved.ToString("0.00") + " m");
        }
        await Cut();

        using (var clip = new Clip("pistol"))
        {
            PlacePlayer(new Vector3(0, 0, 10f), 0f);
            var alyx = SpawnAlyx(Vector3.zero, 90f);
            SpawnEnemy(new Vector3(4.2f, 0, .2f), 180f, 500f);
            await Ready(alyx);
            int shots = 0, attackFrames = 0, reloadFrames = 0;
            bool correctType = true;
            for (int frame = 0; frame < 140; frame++)
            {
                Vector3 cam = new Vector3(2.0f, 1.5f, -2.9f);
                await clip.Shot(cam, new Vector3(2.0f, 1.0f, .1f), null, () =>
                {
                    var mine = ShootLibrary.Instance.Shots.Where(s => s.owner == alyx.transform).ToList();
                    shots = Mathf.Max(shots, mine.Count);
                    if (mine.Any(s => s.type != BulletType.Pistol)) correctType = false;
                    if (alyx.Activity == "ACT_RANGE_ATTACK_PISTOL" || alyx.Activity == "ACT_RANGE_ATTACK_PISTOL_LOW") attackFrames++;
                    if (alyx.Activity == "ACT_RELOAD_PISTOL") reloadFrames++;
                    clip.Text = string.Format("Alyx gun | weapon_alyxgun (ACT_RANGE_ATTACK_PISTOL)\nstate {0} | activity {1} | shots {2}\nclip {3}/{4} | bullet type Pistol: {5} | reload frames {6}",
                        alyx.State, alyx.Activity, mine.Count, WeaponFieldInt(alyx, "Clip"), WeaponFieldInt(alyx, "MaxClip"), correctType, reloadFrames);
                }, frame == 40 ? "alyx-pistol" : null);
            }
            Require(alyx.State == GActor.NpcState.Combat, "pistol clip: Alyx never entered combat.");
            Require(shots > 0, "pistol clip: Alyx fired no pistol shots.");
            Require(correctType, "pistol clip: wrong bullet type.");
            Require(attackFrames > 0, "pistol clip: ACT_RANGE_ATTACK_PISTOL never played.");
            Done.Add("clip pistol: " + shots + " pistol shots, " + attackFrames + " attack frames, " + reloadFrames + " reload frames");
        }
        await Cut();

        using (var clip = new Clip("death"))
        {
            PlacePlayer(new Vector3(0, 0, 10f), 0f);
            var alyx = SpawnAlyx(Vector3.zero, 180f);
            await Ready(alyx);
            var emp = EmpField.GetValue(alyx) as GameObject;
            for (int frame = 0; frame < 12; frame++)
                await clip.Shot(new Vector3(.75f, 1.35f, -2.4f), new Vector3(0, .95f, 0),
                    "Alyx Vance | 80 health\nweapon_alyxgun | EMP tool on hip | 200 blast damage next", null, frame == 0 ? "alyx-before-death" : null);
            Vector3 chest = alyx.WorldSpaceCenter();
            alyx.TakeDamage(200f, GTHealth.DamageType.Blast, chest, alyx.transform.right);
            Require(alyx.IsDead, "death clip: Alyx is not dead after 200 blast damage.");
            var corpse = Plugin.Instance.createdObjects.LastOrDefault(go => go && go.name.ToLowerInvariant().Contains("ragdoll"));
            Require(corpse != null, "death clip: Alyx left no ragdoll corpse.");
            Owned.Add(corpse);
            bool heardVoice = false;
            for (int frame = 0; frame < 50; frame++)
                await clip.Shot(new Vector3(1.1f, 1.45f, -2.6f), new Vector3(.1f, .55f, 0), null, () =>
                {
                    if (corpse.GetComponents<AudioSource>().Any(s => s && s.isPlaying)) heardVoice = true;
                    clip.Text = string.Format("Death | ragdoll + death voice, EMP tool removed\nragdoll: {0} | death voice playing: {1} | corpse bodies moving: {2}",
                        corpse ? corpse.name : "(none)", heardVoice,
                        corpse ? corpse.GetComponentsInChildren<Rigidbody>().Count(b => b && b.linearVelocity.magnitude > .05f) : 0);
                }, frame == 12 ? "alyx-ragdoll" : null);
            Require(heardVoice, "death clip: the death voice clip did not play on the corpse.");
            Require(emp == null, "death clip: the EMP tool was not removed.");
            Done.Add("clip death: ragdoll, death voice, EMP removed");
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

            var face = StudioAssets.Face("AlyxFace");
            Require(face != null, "AlyxFace did not load from the bundle.");
            Require(face.Key == "alyx", "AlyxFace has key " + face.Key + ", expected alyx.");
            Require(face.Female, "AlyxFace is not marked female.");
            Require(face.Bones.Length == 85, "AlyxFace has " + face.Bones.Length + " bones, expected 85.");
            Require(face.Meshes.Length == 7, "AlyxFace has " + face.Meshes.Length + " meshes, expected 7.");
            Require(face.Flex != null && face.Flex.Rules.Length == 102, "AlyxFace has " + (face.Flex?.Rules.Length ?? 0) + " flex rules, expected 102.");
            Require(face.Flex.Lids.Length >= 4, "AlyxFace has " + face.Flex.Lids.Length + " eyelid rules, expected at least 4.");
            int shapes = 0, eyeMeshes = 0;
            foreach (var meshData in face.Meshes)
            {
                Require(meshData.mesh && meshData.mesh.vertexCount > 0, "AlyxFace mesh " + meshData.material + " is empty.");
                Require(StudioAssets.Texture(meshData.texture) != null, "Missing alyx texture " + meshData.texture + ".");
                shapes += meshData.mesh.blendShapeCount;
                if (meshData.eye != null)
                {
                    eyeMeshes++;
                    Require(StudioAssets.Texture(meshData.eye.iris) != null, "Missing alyx iris texture " + meshData.eye.iris + ".");
                }
            }
            Require(shapes > 0, "AlyxFace has no blend shapes.");
            Require(eyeMeshes == 2, "AlyxFace has " + eyeMeshes + " eye meshes, expected 2.");
            foreach (string tex in new[] { "alyx_alyx_alyx_faceandhair", "alyx_alyx_alyx_sheet", "alyx_alyx_eyeball_l", "alyx_alyx_eyeball_r",
                         "alyx_alyx_fmouth", "alyx_alyx_hairbits", "alyx_alyx_pupil_l", "alyx_alyx_pupil_r",
                         "alyx_prop_emptool_emptool_sheet", "alyx_prop_emptool_emptool_glow" })
                Require(bundle.LoadAsset<Texture2D>(tex) != null, "Missing bundled texture " + tex + ".");
            Done.Add("face: 85 bones, 7 meshes, 102 flex rules, " + shapes + " blend shapes, " + face.Flex.Lids.Length + " lids");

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
                "Only " + bound + "/" + SourceTables.Keys.Length + " phoneme controllers drive alyx shapes; unbound: " + string.Join(",", unbound));
            Done.Add("phonemes: " + bound + "/" + SourceTables.Keys.Length + " controllers drive " + mouthDescs.Count + " mouth descs" +
                (unbound.Count > 0 ? " (unbound: " + string.Join(",", unbound) + ")" : ""));

            var library = StudioAssets.Library("AlyxAnims");
            Require(library != null, "AlyxAnims did not load from the bundle.");
            Require(library.Bones.Length == 85, "AlyxAnims has " + library.Bones.Length + " bones, expected 85.");
            Require(library.Sequences.Length == 1015, "AlyxAnims has " + library.Sequences.Length + " sequences, expected 1015.");
            foreach (string pose in new[] { "move_yaw", "aim_yaw", "aim_pitch", "body_yaw", "spine_yaw", "neck_trans", "head_yaw", "head_pitch", "head_roll" })
                Require(library.LookupPoseParameter(pose) >= 0, "AlyxAnims lacks pose parameter " + pose + ".");
            foreach (string activity in new[] { "ACT_IDLE", "ACT_WALK", "ACT_RUN", "ACT_IDLE_PISTOL", "ACT_WALK_AIM_PISTOL",
                         "ACT_RUN_AIM_PISTOL", "ACT_RANGE_ATTACK_PISTOL", "ACT_RELOAD_PISTOL", "ACT_IDLE_ANGRY_PISTOL",
                         "ACT_GESTURE_RANGE_ATTACK_PISTOL", "ACT_IDLE_ANGRY", "ACT_MELEE_ATTACK_SWING", "ACT_RANGE_ATTACK_THROW",
                         "ACT_COWER", "ACT_WALK_PANICKED", "ACT_RUN_PROTECTED" })
                Require(library.HasActivity(activity), "AlyxAnims lacks " + activity + ".");
            Done.Add("anims: 85 bones, " + library.Sequences.Length + " sequences, " + library.PoseParams.Length + " pose params");

            foreach (string clipName in new[] { "alyx_tile1", "alyx_tile2", "alyx_tile3", "alyx_tile4",
                         "alyx_no01", "alyx_no02", "alyx_no03", "alyx_uggh02", "alyx_gordon_dist01", "alyx_ohgod01",
                         "alyx_al_excuse01", "alyx_hurt04", "alyx_getback01", "alyx_youreload01", "alyx_brutal02",
                         "alyx_gun_fire5", "alyx_gun_fire6" })
            {
                var clip = bundle.LoadAsset<AudioClip>(clipName);
                Require(clip && clip.length > 0f, "Missing or empty bundled audio " + clipName + ".");
            }
            Done.Add("audio: 36 footstep, death, casual and alyx gun clips");

            var bank = ChoreoAssets.Bank;
            Require(bank != null, "No scene bank.");
            foreach (string scene in new[] { "scenes/Expressions/CitizenIdle.vcd", "scenes/Expressions/CitizenAlert_loop.vcd", "scenes/Expressions/CitizenCombat_loop.vcd" })
                Require(bank.SubScene(scene) != null, "Scene bank lacks " + scene + ".");
            string voiceKey = null;
            AudioClip voiceClip = null;
            SentenceData voiceData = null;
            foreach (string candidate in new[] { "npc_alyx.youreload01", "npc_alyx.youreload02", "npc_alyx.excuseme01",
                         "npc_alyx.excuseme02", "npc_alyx.gordon_dist01", "npc_alyx.watchout01", "npc_alyx.coverme01",
                         "npc_alyx.getback01", "npc_alyx.lookout01", "npc_alyx.brutal02" })
            {
                if (bank.Resolve(candidate, false, out var clip, out var data) && clip && data != null && data.Phones.Length > 8 && clip.length > .5f)
                {
                    voiceKey = candidate; voiceClip = clip; voiceData = data;
                    break;
                }
            }
            Require(voiceKey != null, "No alyx voice line with baked phonemes resolved from the bank.");
            Done.Add("voice: " + voiceKey + " " + voiceClip.length.ToString("0.00") + "s, " + voiceData.Phones.Length + " phonemes");
            var looseVoice = Plugin.Instance.LoadAssetFromPath<AudioClip>("assets/bundledassets/gphys/npcs/alyxvance/audio/alyx_al_excuse01.wav");
            Require(looseVoice && looseVoice.length > 0f, "The loose alyx fallback wave did not load by path.");
            Done.Add("voice: loose fallback wave " + looseVoice.name + " " + looseVoice.length.ToString("0.00") + "s");

            SetUpScene();
            Time.captureFramerate = 20;
            PlacePlayer(new Vector3(0, 0, 1.7f), 180f);
            var go = new GameObject("Alyx fixture");
            go.transform.SetPositionAndRotation(new Vector3(0, 0, 0), Quaternion.identity);
            var alyx = go.AddComponent<AlyxVance>();
            for (int i = 0; i < 30 && alyx.Body == null; i++) await Awaitable.NextFrameAsync();
            Require(alyx.Body != null && alyx.Body.Rig != null, "Alyx built no body.");
            Require(alyx.ClassName == "npc_alyx", "Alyx ClassName is " + alyx.ClassName + ".");
            Require(alyx.FaceName == "AlyxFace" && alyx.LibraryName == "AlyxAnims", "Alyx face or library name is wrong.");
            Require(alyx.MaxHealth == 80f && alyx.Health == 80f, "Alyx health is " + alyx.Health + "/" + alyx.MaxHealth + ", expected 80.");
            var rig = alyx.Body.Rig;
            Require(rig.Face == face, "Alyx's rig did not use AlyxFace.");
            Require(rig.Bones.Length == 85, "Alyx's rig has " + rig.Bones.Length + " bones.");
            Require(rig.Renderers.Length == 7, "Alyx's rig has " + rig.Renderers.Length + " renderers.");
            foreach (var renderer in rig.Renderers)
            {
                Require(renderer && renderer.sharedMesh, "Alyx has an empty skinned mesh.");
                Require(renderer.sharedMesh.boneWeights.Length == renderer.sharedMesh.vertexCount && renderer.bones.Length == face.Bones.Length,
                    "Alyx mesh is not skinned to the face skeleton.");
            }
            Require(alyx.Body.Bindings.actors != null && alyx.Body.Bindings.actors.Any(a => a != null && a.name == "Actor1" && a.target == alyx.transform),
                "Alyx did not bind Actor1 for her expression scenes.");
            Require(alyx.Body.Bindings.actors.Any(a => a != null && a.name == "Alyx" && a.target == alyx.transform),
                "Alyx did not bind the Alyx speaker actor.");
            Require(alyx.HasWeapon, "Alyx has no weapon.");
            var weapon = WeaponField.GetValue(alyx);
            var kind = WeaponFieldValue(alyx, "Kind")?.ToString();
            Require(kind == "AlyxGun", "Alyx's weapon is " + kind + ", expected AlyxGun.");
            Require(WeaponFieldValue(alyx, "ClassName") as string == "weapon_alyxgun", "Alyx's weapon class is not weapon_alyxgun.");
            Require(WeaponFieldInt(alyx, "MaxClip") == 30 && WeaponFieldInt(alyx, "Clip") == 30, "Alyx's gun clip is not 30/30.");
            Require(Mathf.Abs((float)WeaponFieldValue(alyx, "FireRate") - .1f) < .001f &&
                (int)WeaponFieldValue(alyx, "MinBurst") == 4 && (int)WeaponFieldValue(alyx, "MaxBurst") == 7,
                "Alyx's gun does not use the weapon_alyxgun fire rate and burst.");
            var weaponModel = WeaponFieldValue(alyx, "Model") as GameObject;
            Require(weaponModel != null, "Alyx's gun model was not attached.");
            var alyxGunProp = StudioAssets.Face("cit_prop_w_alyx_gun");
            Require(alyxGunProp != null && alyxGunProp.Meshes.Length > 0 && alyxGunProp.Meshes.All(part => StudioAssets.Texture(part.texture) != null),
                "The Alyx gun prop did not load from the bundle.");
            var gunRig = weaponModel.GetComponent<StudioRig>();
            Require(gunRig != null && gunRig.Face == alyxGunProp, "Alyx is not holding the baked w_alyx_gun prop.");
            var muzzle = WeaponFieldValue(alyx, "Muzzle") as Transform;
            Require(muzzle != null && string.Equals(muzzle.name, "ValveBiped.GunControl_muzzle", StringComparison.OrdinalIgnoreCase),
                "Alyx's gun muzzle bone was not attached.");
            var handBone = rig.Bone("ValveBiped.Bip01_R_Hand");
            Require(handBone != null && Vector3.Distance(muzzle.position, handBone.position) < .35f,
                "Alyx's gun muzzle is not on the gun in her hand.");
            var emp = EmpField?.GetValue(alyx) as GameObject;
            Require(emp != null, "Alyx built no EMP tool.");
            var empProp = StudioAssets.Face("alyx_prop_emptool");
            Require(empProp != null && empProp.Meshes.Length > 0 && empProp.Meshes.All(part => StudioAssets.Texture(part.texture) != null),
                "The EMP prop did not load from the bundle.");
            var holster = rig.Bone("ValveBiped.Bip01_Pelvis");
            Require(holster && emp.transform.parent == holster, "Alyx's EMP tool did not attach to the holster.");
            Done.Add("spawn: body built, Actor1/Alyx bound, weapon_alyxgun + w_alyx_gun model, EMP tool on holster");

            async Task<(string text, float scene, float shape)> CheckExpression(GActor.NpcState state, string label)
            {
                ForceState(alyx, state);
                await Awaitable.NextFrameAsync();
                Require(alyx.Body.Expression.Playing, label + " expression scene did not start.");
                Require(alyx.Body.Expression.Duration > 0f, label + " expression scene has no duration.");
                float maxScene = 0f, maxShape = 0f;
                for (int frame = 0; frame < 60; frame++)
                {
                    await Awaitable.NextFrameAsync();
                    maxScene = Mathf.Max(maxScene, MaxSceneWeight(alyx.Body.Lip));
                    maxShape = Mathf.Max(maxShape, MaxBlendWeight(rig));
                    if (maxScene > .01f && maxShape > .005f) break;
                }
                Require(maxScene > .01f, label + " expression scene never produced flex weights.");
                Require(maxShape > .005f, label + " expression scene never moved a blend shape.");
                string text = label + ": scene " + alyx.Body.Expression.Duration.ToString("0.00") + "s, max scene weight " +
                    maxScene.ToString("0.00") + ", max shape " + maxShape.ToString("0.00");
                return (text, maxScene, maxShape);
            }
            var alert = await CheckExpression(GActor.NpcState.Alert, "Alert");
            var combat = await CheckExpression(GActor.NpcState.Combat, "Combat");
            ForceState(alyx, GActor.NpcState.Idle);
            await Awaitable.NextFrameAsync();
            Require(alyx.Body.Expression.Playing, "Idle expression scene did not start.");
            Done.Add("expressions: " + alert.text + "; " + combat.text + "; Idle playing");

            alyx.Body.ClearExpression();
            for (int frame = 0; frame < 60; frame++) await Awaitable.NextFrameAsync();
            var lip = alyx.Body.Lip;
            var voice = alyx.Body.Voice;
            var baseline = MouthWeights(rig, mouthDescs);
            lip.Play(voiceClip, voiceData);
            Require(voice.clip == voiceClip, "Alyx's voice source did not take the clip.");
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
                        throw new FixtureFailure("Alyx's mouth did not rest after the line within 2s (max " + maxAfterStop.ToString("0.000") +
                            ", dt " + Time.deltaTime.ToString("0.0000") + ", rest " + restFrames + ", diff: " +
                            MouthDiffReport(rig, mouthDescs, baseline) + ").");
                    if (restFrames >= 6) finished = true;
                }
                else if (nowReal - startReal > 2f)
                {
                    throw new FixtureFailure("Alyx's voice AudioSource never started playing (frames " + frames + ").");
                }
            }
            Require(finished, "Alyx's voice did not finish in time (frames " + frames + ", simulated " + (Time.time - stopTime).ToString("0.00") +
                "s after stop, speaking " + speakingFrames + ", playing " + voice.isPlaying + ", time " + lastTime.ToString("0.00") + "/" +
                voiceClip.length.ToString("0.00") + ", real " + playReal.ToString("0.00") + ", rest frames " + restFrames +
                ", max after stop " + maxAfterStop.ToString("0.000") + ", dt " + Time.deltaTime.ToString("0.0000") + ").");
            Require(movingFrames >= 5, "Alyx's mouth did not move during speech (" + movingFrames + " frames).");
            Require(Mathf.Abs(lastTime - playReal) < .35f, "Alyx's lip sync drifted from AudioSource.timeSamples (clip " +
                lastTime.ToString("0.00") + "s vs real " + playReal.ToString("0.00") + "s).");
            Require(maxWeight > .3f, "Alyx's phoneme weights stayed low (" + maxWeight.ToString("0.000") + ").");
            Require(maxController > .05f, "Alyx's phoneme controllers stayed at zero.");
            Done.Add("lipsync: " + voiceKey + ", " + speakingFrames + " speaking frames, " + movingFrames + " moving, max mouth " +
                maxWeight.ToString("0.00") + ", max controller " + maxController.ToString("0.00") + ", clip " +
                lastTime.ToString("0.00") + "s vs real " + playReal.ToString("0.00") + "s, rested after " + restFrames + " frames");

            Require(!alyx.InPlayerSquad, "Alyx started in a squad.");
            alyx.CommanderUse();
            Require(alyx.InPlayerSquad, "CommanderUse did not put Alyx in the player squad.");
            Require(alyx.Expresser.LastConcept == Concepts.Use && alyx.Expresser.LastDuration > 0f,
                "Alyx did not speak TLK_USE (concept " + (alyx.Expresser.LastConcept ?? "none") + ").");
            Require(alyx.Body.Voice.clip != null && alyx.Body.Voice.clip.length > 0f, "Alyx did not start a TLK_USE voice clip.");
            Done.Add("voice: TLK_USE line " + alyx.Expresser.LastDuration.ToString("0.00") + "s, clip " +
                (alyx.Body.Voice.clip ? alyx.Body.Voice.clip.name : "(none)"));
            Require(HEVSuit.Instance.currentSquad != null && HEVSuit.Instance.currentSquad.NumMembers >= 2,
                "CommanderUse did not create a squad with Alyx in it.");
            alyx.CommanderUse();
            Require(!alyx.InPlayerSquad, "A second CommanderUse did not make Alyx leave the squad.");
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
