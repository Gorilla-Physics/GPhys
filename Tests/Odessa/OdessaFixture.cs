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

public static class OdessaFixture
{
    private const string Key = "GPhys.TestOdessa";
    private const string Output = "OdessaOutput";
    private const string Scene = "scenes/coast/odessa/male01/nlo_opengate.vcd";
    private static string OutputRoot => Path.GetFullPath(Output);
    private static readonly List<string> Done = new List<string>();

    sealed class FixtureFailure : Exception { public FixtureFailure(string message) : base(message) { } }

    static void Require(bool valid, string failure)
    {
        if (!valid) throw new FixtureFailure(failure);
    }

    static readonly FieldInfo WeaponField = typeof(GPlayerCompanion).GetField("weapon", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo GrenadesField = typeof(GPlayerCompanion).GetField("grenades", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly MethodInfo GiveWeaponMethod = typeof(GPlayerCompanion).GetMethod("GiveWeapon", BindingFlags.Instance | BindingFlags.NonPublic);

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
        string odessa = Path.Combine(AssetsRoot, "NPCs/Odessa");
        Require(File.Exists(Path.Combine(odessa, "Faces", "OdessaFace.bytes")), "Missing OdessaFace.bytes.");
        Require(File.Exists(Path.Combine(odessa, "OdessaAnims.bytes")), "Missing OdessaAnims.bytes.");
        Require(Directory.GetFiles(Path.Combine(odessa, "Textures"), "*.png").Length == 8, "Expected 8 Odessa textures.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "Props", "cit_prop_w_rocket_launcher.bytes")), "Missing RPG prop.");
        Require(File.Exists(Path.Combine(AssetsRoot, "NPCs/Citizen", "Props", "cit_prop_w_rocket_launcher_w_rpg_sheet.png")), "Missing RPG prop texture.");
        foreach (string rel in new[]
                 {
                     "Choreo/SourceScenes.bytes",
                     "NPCs/Citizen/ResponseRules.bytes",
                     "Choreo/Citizen/dark_eyeball_l.mat",
                     "Choreo/Citizen/dark_eyeball_l.asset",
                     "Choreo/Citizen/dark_eyeball_l_basetexture.asset",
                     "Choreo/Citizen/dark_eyeball_l_iris.asset",
                     "Shaders/Eyes.shadergraph",
                     "Shaders/Eyes.hlsl",
                     "Models/hunter/ministrider_shader.mat",
                     "Models/hunter/ministrider_shader.shadergraph",
                     "Models/hunter/MinistriderRealtimeLighting.hlsl"
                 })
            Require(File.Exists(Path.Combine(AssetsRoot, rel)), "Missing " + rel + ".");
        Require(Directory.GetFiles(Path.Combine(AssetsRoot, "Choreo", "Voice"), "*.wav").Length >= 50,
            "The Odessa voice lines were not copied into the fixture.");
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
        Add("BundledAssets/GPhys/NPCs/Odessa", new[] { ".bytes", ".wav", ".png" });
        Add("BundledAssets/GPhys/NPCs/Citizen/Props", new[] { ".bytes", ".png" });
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
        Require(assets.Length > 60, "Only " + assets.Length + " Odessa assets were found to pack.");
        foreach (string asset in assets)
            Require(File.Exists(Path.GetFullPath(asset)), "Bundle asset does not exist: " + asset);
        var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "Could not pack the Odessa gphys bundle.");
    }

    static Transform playerRoot, playerHead;
    static GorillaTagger tagger;
    static AssetBundle bundle;
    static NavMeshData navMesh;
    static readonly List<GameObject> Owned = new List<GameObject>();

    static void MakePlayer()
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

    sealed class Frames : IDisposable
    {
        readonly string output;
        readonly Camera camera;
        readonly RenderTexture target;
        readonly Texture2D texture;
        int frame;

        public Frames(string directory, float farClip, int width, int height)
        {
            output = directory;
            Directory.CreateDirectory(directory);
            camera = new GameObject("Odessa test capture").AddComponent<Camera>();
            Object.DontDestroyOnLoad(camera.gameObject);
            camera.enabled = false;
            camera.cullingMask = 1;
            camera.nearClipPlane = .035f;
            camera.farClipPlane = farClip;
            camera.fieldOfView = 70f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.10f, .12f, .16f, 1f);
            target = new RenderTexture(width, height, 24);
            camera.targetTexture = target;
            texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        }

        public Camera Camera => camera;

        public void Capture(Vector3 position, Quaternion rotation, string pngPath = null)
        {
            camera.transform.SetPositionAndRotation(position, rotation);
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            texture.Apply(false);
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
        readonly string framesDir;

        public Clip(string name)
        {
            framesDir = Path.Combine(OutputRoot, name, "frames");
            if (Directory.Exists(framesDir)) foreach (string old in Directory.GetFiles(framesDir, "*.jpg")) File.Delete(old);
            Frames = new Frames(framesDir, 420f, 1280, 720);
            overlay = MakeOverlay(Frames.Camera);
        }

        public string Text { set => overlay.text = value; }

        public async Task Shot(Vector3 cameraPosition, Vector3 lookAt, string text = null, Action tick = null, string png = null)
        {
            await Awaitable.NextFrameAsync();
            tick?.Invoke();
            if (text != null) overlay.text = text;
            string pngPath = png == null ? null : Path.Combine(OutputRoot, "Screenshots", png + ".png");
            Frames.Capture(cameraPosition, Quaternion.LookRotation(lookAt - cameraPosition, Vector3.up), pngPath);
        }

        public void Dispose()
        {
            Frames.Dispose();
            if (overlay) Object.Destroy(overlay.gameObject);
        }
    }

    static void ClearOwned()
    {
        foreach (var go in Owned) if (go) Object.Destroy(go);
        Owned.Clear();
        if (Plugin.Instance) Plugin.Instance.createdObjects.Clear();
        AllySpeechManager.Reset();
        AllySpeechManager.NoTalkDelay = false;
        TalkMonster.RoomVoiceReady = 0f;
        TimedSemaphore.Friendlies.Release();
        if (HEVSuit.Instance) HEVSuit.Instance.currentSquad = null;
        Squad.AllSquads.Clear();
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

    static OdessaCubbage SpawnOdessa(Vector3 position, float yaw)
    {
        var go = Track(new GameObject("Odessa fixture"));
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        return go.AddComponent<OdessaCubbage>();
    }

    static async Task Ready(OdessaCubbage npc)
    {
        for (int i = 0; i < 30 && (!npc || npc.Body == null || npc.Body.Rig == null); i++) await Awaitable.NextFrameAsync();
        Require(npc && npc.Body != null && npc.Body.Rig != null, "Odessa built no body.");
        VerifyBodyMaterial(npc.Body, "Odessa");
    }

    static void VerifyBodyMaterial(StudioActor body, string label)
    {
        var face = body.Rig.Face;
        Require(body.Rig.Renderers.Length == face.Meshes.Length, label + " renderer count does not match its meshes.");
        for (int i = 0; i < face.Meshes.Length; i++)
        {
            var mat = body.Rig.Renderers[i] ? body.Rig.Renderers[i].sharedMaterial : null;
            Require(mat && mat.shader, label + " mesh " + face.Meshes[i].material + " has no material.");
            if (face.Meshes[i].eye != null)
            {
                Require(mat.HasProperty("_Iris") && mat.GetTexture("_Iris") != null, label + " eye mesh has no iris.");
                Require(mat.shader.name != StudioFace.BodyShaderName, label + " eye mesh uses the body shader.");
            }
            else
            {
                Require(mat.shader.name == StudioFace.BodyShaderName,
                    label + " body mesh " + face.Meshes[i].material + " uses " + mat.shader.name + " instead of " + StudioFace.BodyShaderName + ".");
            }
        }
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

    static (int bound, int descs) BoundPhonemes(StudioFace face)
    {
        var shapeDescs = new HashSet<int>();
        foreach (var md in face.Meshes)
        {
            var mesh = md.mesh;
            if (!mesh) continue;
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string shape = mesh.GetBlendShapeName(i);
                if (shape.StartsWith("V44:", StringComparison.Ordinal) && int.TryParse(shape.Split(':')[1], out int desc)) shapeDescs.Add(desc);
            }
        }
        var controllers = new float[SourceTables.Controllers.Length];
        var descs = new float[SourceTables.Descs.Length];
        int bound = 0;
        foreach (int index in SourceTables.Keys)
        {
            Array.Clear(controllers, 0, controllers.Length);
            controllers[index] = 1f;
            face.Flex.Run(controllers, descs);
            bool drives = false;
            for (int d = 0; d < descs.Length; d++)
                if (descs[d] > .01f && shapeDescs.Contains(d)) { drives = true; break; }
            if (drives) bound++;
        }
        return (bound, shapeDescs.Count);
    }

    static object WeaponOf(OdessaCubbage npc) => WeaponField.GetValue(npc);

    static GPlayerCompanion.WeaponKind WeaponKindOf(object weapon) =>
        (GPlayerCompanion.WeaponKind)weapon.GetType().GetField("Kind").GetValue(weapon);

    static string WeaponClassOf(object weapon) => (string)weapon.GetType().GetField("ClassName").GetValue(weapon);

    static GameObject WeaponModelOf(object weapon) => weapon.GetType().GetField("Model").GetValue(weapon) as GameObject;

    static void VerifyRpgOnly(OdessaCubbage npc)
    {
        Require(npc.HasWeapon, "Odessa spawned without a weapon.");
        var weapon = WeaponOf(npc);
        Require(weapon != null && WeaponKindOf(weapon) == GPlayerCompanion.WeaponKind.Rpg && WeaponClassOf(weapon) == "weapon_rpg",
            "Odessa did not spawn with weapon_rpg.");
        Require((int)GrenadesField.GetValue(npc) == 0, "Odessa spawned with grenades.");
        var hand = npc.Body.Rig.Bone("ValveBiped.Bip01_R_Hand");
        var model = WeaponModelOf(weapon);
        Require(hand != null && model != null && model.transform.IsChildOf(hand), "Odessa RPG prop is not attached to the right hand.");
        foreach (GPlayerCompanion.WeaponKind kind in Enum.GetValues(typeof(GPlayerCompanion.WeaponKind)))
        {
            GiveWeaponMethod.Invoke(npc, new object[] { kind });
            weapon = WeaponOf(npc);
            Require(weapon != null && WeaponKindOf(weapon) == GPlayerCompanion.WeaponKind.Rpg && WeaponClassOf(weapon) == "weapon_rpg",
                "Odessa accepted forbidden weapon " + kind + ".");
            model = WeaponModelOf(weapon);
            Require(model != null && hand != null && model.transform.IsChildOf(hand), "Odessa weapon prop missing after " + kind + ".");
        }
        Done.Add("weapon: only weapon_rpg accepted; all other WeaponKind requests ignored; RPG prop on right hand; 0 grenades");
    }

    static async Task VerifyVoiceAndSquadBlocked(OdessaCubbage npc)
    {
        Require(!npc.Speak(Concepts.Idle), "Odessa spoke a generic idle line.");
        Require(!npc.Speak(Concepts.Hello), "Odessa spoke a generic hello line.");
        Require(!npc.Speak(Concepts.StartFollow), "Odessa spoke a generic follow line.");
        Require(!npc.SpeakIfAllowed(Concepts.Idle, null, false, playerRoot), "Odessa spoke a generic allowed line.");
        var idle = typeof(GPlayerAlly).GetMethod("SelectIdleSpeech", BindingFlags.Instance | BindingFlags.NonPublic);
        var alert = typeof(GPlayerAlly).GetMethod("SelectAlertSpeech", BindingFlags.Instance | BindingFlags.NonPublic);
        Require(idle != null && alert != null, "Missing ally speech selectors.");
        Require(!(bool)idle.Invoke(npc, new object[] { playerRoot }), "Odessa selected random idle chatter.");
        Require(!(bool)alert.Invoke(npc, new object[] { playerRoot }), "Odessa selected alert chatter.");
        var deathLine = typeof(Citizen).GetProperty("PlayCitizenDeathLine", BindingFlags.Instance | BindingFlags.NonPublic);
        Require(deathLine != null && !(bool)deathLine.GetValue(npc), "Odessa still uses the generic citizen death line.");
        npc.ForceChangeState("Alert");
        for (int i = 0; i < 12; i++) await Awaitable.NextFrameAsync();
        Require(!npc.Expresser.IsSpeaking && !npc.Body.IsSpeaking, "Odessa started generic speech while alert.");
        var squad = new Squad(Squad.SquadType.HostedByPlayer, new Squad.Member(playerRoot, HEVSuit.Instance));
        Squad.AllSquads.Add(squad);
        HEVSuit.Instance.currentSquad = squad;
        int before = squad.NumMembers;
        npc.CommanderUse();
        npc.HandleFindSquad();
        npc.FollowCommand("follow", null);
        npc.FollowCommand("stay", null);
        npc.FollowCommand("goto", new[] { "0", "0", "2" });
        npc.JoinSquad(squad);
        Require(!npc.InPlayerSquad, "Odessa joined the player squad.");
        Require(squad.NumMembers == before && !squad.Contains(npc), "Odessa was added to a player squad.");
        Require(HEVSuit.Instance.currentSquad == squad, "Odessa changed the player squad.");
        HEVSuit.Instance.currentSquad = null;
        Squad.AllSquads.Clear();
        Done.Add("voice: generic citizen voice lines, idle/alert chatter and death line blocked");
        Done.Add("squad: CommanderUse, HandleFindSquad, FollowCommand and JoinSquad blocked from player squad");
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

            var face = StudioAssets.Face("OdessaFace");
            Require(face != null, "OdessaFace did not load from the bundle.");
            Require(face.Key == "odessa", "OdessaFace has key " + face.Key + ", expected odessa.");
            Require(!face.Female, "OdessaFace is marked female.");
            Require(face.Bones.Length == 68, "OdessaFace has " + face.Bones.Length + " bones, expected 68.");
            Require(face.Meshes.Length >= 5, "OdessaFace has " + face.Meshes.Length + " meshes.");
            Require(face.Flex != null && face.Flex.Rules.Length > 0, "OdessaFace has no flex rules.");
            Require(face.Flex.Lids.Length >= 4, "OdessaFace has " + face.Flex.Lids.Length + " eyelid rules.");
            int shapes = 0, eyes = 0;
            foreach (var md in face.Meshes)
            {
                Require(md.mesh && md.mesh.vertexCount > 0, "Odessa mesh " + md.material + " is empty.");
                Require(StudioAssets.Texture(md.texture) != null, "Missing texture " + md.texture + " for Odessa.");
                shapes += md.mesh.blendShapeCount;
                if (md.eye != null)
                {
                    eyes++;
                    Require(StudioAssets.Texture(md.eye.iris) != null, "Missing iris texture " + md.eye.iris + " for Odessa.");
                }
            }
            Require(shapes > 0, "OdessaFace has no blend shapes.");
            Require(eyes == 2, "OdessaFace has " + eyes + " eye meshes, expected 2.");
            var lib = StudioAssets.Library("OdessaAnims");
            Require(lib != null, "OdessaAnims did not load from the bundle.");
            Require(lib.Bones.Length == face.Bones.Length, "OdessaAnims bone count " + lib.Bones.Length + " does not match OdessaFace.");
            Require(lib.Sequences.Length > 100, "OdessaAnims has only " + lib.Sequences.Length + " sequences.");
            Require(lib.HasActivity("ACT_IDLE") && lib.HasActivity("ACT_WALK") && lib.HasActivity("ACT_RUN"), "OdessaAnims lacks locomotion activities.");
            var phonemes = BoundPhonemes(face);
            Require(phonemes.bound >= SourceTables.Keys.Length - 2,
                "OdessaFace has only " + phonemes.bound + "/" + SourceTables.Keys.Length + " phoneme controllers driving shapes.");
            Done.Add("assets: odessa.mdl 68 bones, " + face.Meshes.Length + " meshes, " + face.Flex.Rules.Length + " flex rules, " +
                shapes + " blend shapes, " + phonemes.bound + "/" + SourceTables.Keys.Length + " phonemes, " + lib.Sequences.Length + " sequences");

            SetUpScene();
            await Cut();

            using (var clip = new Clip("gallery"))
            {
                PlacePlayer(new Vector3(0, 0, 6f), 180f);
                var npc = SpawnOdessa(Vector3.zero, 0f);
                await Ready(npc);
                Require(npc.FaceName == "OdessaFace" && npc.LibraryName == "OdessaAnims",
                    "Odessa face/library names are wrong: " + npc.FaceName + " / " + npc.LibraryName);
                Require(npc.Type == Citizen.CitizenType.Unique && npc.Expression == Citizen.ExpressionType.Normal,
                    "Odessa appearance is not unique/normal.");
                Require(!npc.Female, "Odessa is marked female.");
                VerifyRpgOnly(npc);
                for (int frame = 0; frame < 24; frame++)
                {
                    float x = Mathf.Sin(frame / 23f * Mathf.PI) * 1.6f;
                    var cam = new Vector3(x, 1.36f, 2.65f);
                    await clip.Shot(cam, new Vector3(0, 1.02f, 0), null, () =>
                    {
                        clip.Text = "Odessa Cubbage (npc_citizen) | odessa.mdl | ministrider_shader\nRPG only: weapon_rpg in right hand | no generic voice lines | cannot join squads";
                    }, frame == 12 ? "odessa-idle" : null);
                }
                Done.Add("gallery: idle Odessa with ministrider_shader body and RPG prop");
                await VerifyVoiceAndSquadBlocked(npc);
                npc.ForceChangeState("Idle");
                await Awaitable.NextFrameAsync();
                foreach (var expr in new[] { ("Alert", true), ("Combat", true), ("Idle", false) })
                {
                    npc.ForceChangeState(expr.Item1);
                    await Awaitable.NextFrameAsync();
                    Require(npc.Body.Expression.Playing && npc.Body.Expression.Duration > 0f, "Odessa " + expr.Item1 + " expression scene did not start.");
                    if (!expr.Item2) continue;
                    float exprScene = 0f, exprShape = 0f;
                    for (int frame = 0; frame < 24; frame++)
                    {
                        await clip.Shot(new Vector3(.45f, 1.35f, 2.35f), new Vector3(0, 1.06f, 0), null, () =>
                        {
                            exprScene = Mathf.Max(exprScene, MaxSceneWeight(npc.Body.Lip));
                            exprShape = Mathf.Max(exprShape, MaxBlendWeight(npc.Body.Rig));
                            clip.Text = "Odessa | " + expr.Item1 + " expression\nflex scene " + exprScene.ToString("0.00") + " | blend shape " + exprShape.ToString("0.00");
                        }, frame == 12 ? "odessa-" + expr.Item1.ToLowerInvariant() : null);
                        if (exprScene > .01f && exprShape > .005f) break;
                    }
                    Require(exprScene > .01f, "Odessa " + expr.Item1 + " expression produced no scene weights.");
                    Require(exprShape > .005f, "Odessa " + expr.Item1 + " expression produced no blend shape movement.");
                }
                Done.Add("expressions: Alert and Combat flex weights, Idle playing on OdessaFace");
            }
            await Cut();

            using (var clip = new Clip("choreo"))
            {
                PlacePlayer(new Vector3(0, 0, 6f), 180f);
                var npc = SpawnOdessa(Vector3.zero, 0f);
                await Ready(npc);
                Require(npc.HasChoreo(Scene), "Odessa does not have story scene " + Scene + ".");
                float duration = npc.PlayChoreo(Scene);
                Require(duration > .3f, "Odessa choreography duration is " + duration.ToString("0.00") + "s.");
                Require(npc.State == GActor.NpcState.Script, "Odessa choreography did not enter Script state.");
                Require(npc.IsInChoreo, "Odessa choreography is not speaking.");
                var head = npc.Body.Rig.Bone("ValveBiped.Bip01_Head1");
                var hand = npc.Body.Rig.Bone("ValveBiped.Bip01_R_Hand");
                Vector3 h0 = head ? head.position : Vector3.zero;
                Quaternion q0 = head ? head.rotation : Quaternion.identity;
                Vector3 g0 = hand ? hand.position : Vector3.zero;
                float maxScene = 0f, maxShape = 0f, maxPose = 0f;
                int voiceFrames = 0, speakingFrames = 0;
                for (int frame = 0; frame < 24; frame++)
                {
                    await clip.Shot(new Vector3(1.05f, 1.34f, 2.4f), new Vector3(0, 1.04f, 0), null, () =>
                    {
                        maxScene = Mathf.Max(maxScene, MaxSceneWeight(npc.Body.Lip));
                        maxShape = Mathf.Max(maxShape, MaxBlendWeight(npc.Body.Rig));
                        if (head) maxPose = Mathf.Max(maxPose, Vector3.Distance(h0, head.position) * 100f + Quaternion.Angle(q0, head.rotation));
                        if (hand) maxPose = Mathf.Max(maxPose, Vector3.Distance(g0, hand.position) * 100f);
                        if (npc.Body.Voice && npc.Body.Voice.isPlaying) voiceFrames++;
                        if (npc.Body.IsSpeaking) speakingFrames++;
                        clip.Text = "Odessa | story scene " + Scene + "\nduration " + duration.ToString("0.00") + "s | state " + npc.State +
                            " | voice " + voiceFrames + "f | flex " + maxScene.ToString("0.00") + " | pose " + maxPose.ToString("0.0");
                    }, frame == 14 ? "odessa-scene" : null);
                }
                Require(speakingFrames >= 5, "Odessa choreography did not play (" + speakingFrames + " speaking frames).");
                Require(maxScene > .01f, "Odessa choreography produced no facial scene weights.");
                Require(maxShape > .005f, "Odessa choreography produced no facial blend shape movement.");
                Require(maxPose > .05f, "Odessa choreography produced no skeleton movement.");
                Require(voiceFrames > 0, "Odessa choreography produced no voice audio.");
                npc.StopChoreo();
                await Awaitable.NextFrameAsync();
                Require(!npc.IsInChoreo, "Odessa choreography did not stop.");
                Done.Add("choreo: " + Scene + " " + duration.ToString("0.00") + "s, " + voiceFrames + " voice frames, flex " +
                    maxScene.ToString("0.00") + ", pose " + maxPose.ToString("0.0"));
            }
            await Cut();

            using (var clip = new Clip("lookat"))
            {
                PlacePlayer(new Vector3(0, 0, 6f), 180f);
                var npc = SpawnOdessa(Vector3.zero, 0f);
                await Ready(npc);
                var target = Track(new GameObject("Look target")).transform;
                target.position = new Vector3(1.7f, 1.35f, 1.15f);
                npc.Body.ClearExpression();
                npc.Body.AddLookTarget(target, 1f, 4f, .1f);
                int targetFrames = 0;
                float maxCorrection = 0f, maxHeadYaw = 0f, minEyeError = 180f;
                var anim = npc.Body.Animator;
                int yawParam = anim ? anim.LookupPoseParameter("head_yaw") : -1;
                for (int frame = 0; frame < 18; frame++)
                {
                    await clip.Shot(new Vector3(1.4f, 1.36f, 2.5f), new Vector3(0, 1.06f, 0), null, () =>
                    {
                        if (npc.Body.LookTarget == target) targetFrames++;
                        maxCorrection = Mathf.Max(maxCorrection, npc.Body.HeadCorrection.magnitude);
                        if (yawParam >= 0) maxHeadYaw = Mathf.Max(maxHeadYaw, Mathf.Abs(anim.GetPoseParameter(yawParam)));
                        Vector3 eyePos = npc.Body.EyePosition();
                        float err = Vector3.Angle(npc.Body.ViewTarget - eyePos, target.position - eyePos);
                        minEyeError = Mathf.Min(minEyeError, err);
                        clip.Text = "Odessa eye tracking\nlook target " + (npc.Body.LookTarget == target ? "tracked" : "searching") +
                            " | eye error " + err.ToString("0.0") + " | head correction " + maxCorrection.ToString("0.00") + " | head yaw " + maxHeadYaw.ToString("0.0");
                    }, frame == 12 ? "odessa-lookat" : null);
                }
                Require(targetFrames >= 2, "Odessa did not track the look target (" + targetFrames + " frames).");
                Require(minEyeError < 12f, "Odessa eyes did not aim at the target (error " + minEyeError.ToString("0.0") + " deg).");
                Require(yawParam < 0 || maxCorrection > .02f || maxHeadYaw > 1f, "Odessa did not turn its head toward the target.");
                Done.Add("lookat: tracked " + targetFrames + "f, eye error " + minEyeError.ToString("0.0") +
                    " deg, correction " + maxCorrection.ToString("0.00") + ", head yaw " + maxHeadYaw.ToString("0.0"));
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
