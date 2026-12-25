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

public static class StoryNpcFixture
{
    private const string Key = "GPhys.TestStoryNpc";
    private const string Output = "StoryNpcOutput";
    internal static string OutputRoot => Path.GetFullPath(Output);
    private static readonly List<string> Done = new List<string>();

    sealed class FixtureFailure : Exception { public FixtureFailure(string message) : base(message) { } }

    static void Require(bool valid, string failure)
    {
        if (!valid) throw new FixtureFailure(failure);
    }

    sealed class NpcInfo
    {
        public string Label, Simple, Face, Library, Scene, Key;
        public Type Type;
        public int Bones;
        public bool Female;
        public string[] Aliases;
    }

    static readonly NpcInfo[] Npcs =
    {
        new NpcInfo { Label = "Eli Vance", Simple = "eli", Key = "npc_eli", Type = typeof(EliVance), Face = "EliFace", Library = "EliAnims", Scene = "scenes/eli_lab/eli_photo.vcd", Bones = 57, Aliases = new[] { "eli" } },
        new NpcInfo { Label = "Isaac Kleiner", Simple = "kleiner", Key = "npc_kleiner", Type = typeof(IsaacKleiner), Face = "KleinerFace", Library = "KleinerAnims", Scene = "scenes/episode_1/c17/kleinercast02.vcd", Bones = 71, Aliases = new[] { "Kleiner" } },
        new NpcInfo { Label = "Judith Mossman", Simple = "mossman", Key = "npc_mossman", Type = typeof(JudithMossman), Face = "MossmanFace", Library = "MossmanAnims", Scene = "scenes/eli_lab/mosstour01.vcd", Bones = 73, Female = true, Aliases = new[] { "Mossman", "Mossman2" } },
        new NpcInfo { Label = "Wallace Breen", Simple = "breen", Key = "npc_breen", Type = typeof(WallaceBreen), Face = "BreenFace", Library = "BreenAnims", Scene = "scenes/breencast/welcome.vcd", Bones = 69, Aliases = new[] { "Breen", "Breen_01", "Breen_monitor" } },
        new NpcInfo { Label = "G-Man", Simple = "gman", Key = "npc_gman", Type = typeof(GMan), Face = "GManFace", Library = "GManAnims", Scene = "scenes/npc/gman/gman_intro.vcd", Bones = 72, Aliases = new[] { "gman" } },
        new NpcInfo { Label = "Arne Magnusson", Simple = "magnusson", Key = "npc_magnusson", Type = typeof(ArneMagnusson), Face = "MagnussonFace", Library = "MagnussonAnims", Scene = "scenes/outland_12/mag_training1.vcd", Bones = 71, Aliases = new[] { "Magnusson" } },
    };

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

    internal static void VerifyAssets()
    {
        string story = Path.Combine(AssetsRoot, "NPCs/StoryNpcs");
        foreach (string face in new[] { "EliFace", "KleinerFace", "MossmanFace", "BreenFace", "GManFace", "MagnussonFace", "gman_briefcase" })
            Require(File.Exists(Path.Combine(story, "Faces", face + ".bytes")), "Missing " + face + ".bytes.");
        foreach (string anims in new[] { "EliAnims", "KleinerAnims", "MossmanAnims", "BreenAnims", "GManAnims", "MagnussonAnims" })
            Require(File.Exists(Path.Combine(story, anims + ".bytes")), "Missing " + anims + ".bytes.");
        Require(Directory.GetFiles(Path.Combine(story, "Textures"), "*.png").Length == 50, "Expected 50 story textures.");
        Require(Directory.GetFiles(Path.Combine(story, "Audio"), "*.wav").Length == 4, "Expected 4 story footstep clips.");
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
        Require(Directory.GetFiles(Path.Combine(AssetsRoot, "Choreo", "Voice"), "*.wav").Length >= 100,
            "The story voice lines were not copied into the fixture.");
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
        Add("BundledAssets/GPhys/NPCs/StoryNpcs", new[] { ".bytes", ".wav", ".png", ".mat" });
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

    internal static void BuildFixtureBundle()
    {
        string[] assets = BundleAssetPaths();
        Require(assets.Length > 100, "Only " + assets.Length + " story assets were found to pack.");
        foreach (string asset in assets)
            Require(File.Exists(Path.GetFullPath(asset)), "Bundle asset does not exist: " + asset);
        var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "Could not pack the story npc gphys bundle.");
    }

    static Transform playerRoot, playerHead;
    static GorillaTagger tagger;
    static AssetBundle bundle;
    static NavMeshData navMesh;
    static readonly List<GameObject> Owned = new List<GameObject>();
    static readonly Dictionary<string, int> FrameCounts = new Dictionary<string, int>();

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
            camera = new GameObject("Story npc test capture").AddComponent<Camera>();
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
        readonly string name;
        readonly string framesDir;

        public Clip(string name)
        {
            this.name = name;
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
            FrameCounts[name] = Directory.Exists(framesDir) ? Directory.GetFiles(framesDir, "*.jpg").Length : 0;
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
    }

    static async Task Cut()
    {
        ClearOwned();
        PlacePlayer(new Vector3(0, 0, 10f), 180f);
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
    }

    static GameObject Track(GameObject go)
    {
        Owned.Add(go);
        return go;
    }

    static T Spawn<T>(Vector3 position, float yaw) where T : StoryNpc
    {
        var go = Track(new GameObject(typeof(T).Name + " fixture"));
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        return go.AddComponent<T>();
    }

    static StoryNpc Spawn(NpcInfo info, Vector3 position, float yaw)
    {
        var go = Track(new GameObject(info.Simple + " fixture"));
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        return (StoryNpc)go.AddComponent(info.Type);
    }

    static async Task Ready(StoryNpc npc, string label)
    {
        for (int i = 0; i < 30 && (!npc || npc.Body == null || npc.Body.Rig == null); i++) await Awaitable.NextFrameAsync();
        Require(npc && npc.Body != null && npc.Body.Rig != null, label + " built no body.");
        VerifyBodyMaterial(npc.Body, label);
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
                if (face.Meshes[i].texture == "story_kleiner_glasslens")
                    Require(mat.renderQueue >= 3000 && mat.GetFloat("_Surface") == 1 &&
                        mat.GetFloat("_ZWrite") == 0 && mat.GetFloat("_Opacity") > 0 &&
                        mat.GetFloat("_Opacity") < .4f && mat.GetFloat("_CubeMap_Strength") > 0,
                        "Kleiner lenses must have alpha blending, probe reflections and disabled depth writes.");
                else Require(mat.renderQueue < 3000, label + " body or frames became transparent.");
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

    static string BindingReport(StudioActor body)
    {
        return body.Bindings.actors == null ? "" : string.Join(",", body.Bindings.actors.Where(a => a != null).Select(a => a.name));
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

            foreach (var info in Npcs)
            {
                var face = StudioAssets.Face(info.Face);
                Require(face != null, info.Face + " did not load from the bundle.");
                Require(face.Key == info.Simple, info.Face + " has key " + face.Key + ", expected " + info.Simple + ".");
                Require(face.Female == info.Female, info.Face + " female flag is " + face.Female + ".");
                Require(face.Bones.Length == info.Bones, info.Face + " has " + face.Bones.Length + " bones, expected " + info.Bones + ".");
                Require(face.Meshes.Length >= 5, info.Face + " has " + face.Meshes.Length + " meshes.");
                Require(face.Flex != null && face.Flex.Rules.Length > 0, info.Face + " has no flex rules.");
                Require(face.Flex.Lids.Length >= 4, info.Face + " has " + face.Flex.Lids.Length + " eyelid rules.");
                int shapes = 0, eyes = 0;
                foreach (var md in face.Meshes)
                {
                    Require(md.mesh && md.mesh.vertexCount > 0, info.Face + " mesh " + md.material + " is empty.");
                    Require(StudioAssets.Texture(md.texture) != null, "Missing texture " + md.texture + " for " + info.Face + ".");
                    shapes += md.mesh.blendShapeCount;
                    if (md.eye != null)
                    {
                        eyes++;
                        Require(StudioAssets.Texture(md.eye.iris) != null, "Missing iris texture " + md.eye.iris + " for " + info.Face + ".");
                    }
                }
                Require(shapes > 0, info.Face + " has no blend shapes.");
                Require(eyes == 2, info.Face + " has " + eyes + " eye meshes, expected 2.");
                var lib = StudioAssets.Library(info.Library);
                Require(lib != null, info.Library + " did not load from the bundle.");
                Require(lib.Bones.Length == face.Bones.Length, info.Library + " bone count " + lib.Bones.Length + " does not match " + info.Face + ".");
                Require(lib.Sequences.Length > 100, info.Library + " has only " + lib.Sequences.Length + " sequences.");
                Require(lib.HasActivity("ACT_IDLE"), info.Library + " lacks ACT_IDLE.");
                Require(lib.HasActivity("ACT_WALK"), info.Library + " lacks ACT_WALK.");
                var phonemes = BoundPhonemes(face);
                Require(phonemes.bound >= SourceTables.Keys.Length - 2,
                    info.Face + " has only " + phonemes.bound + "/" + SourceTables.Keys.Length + " phoneme controllers driving shapes.");
                Done.Add(info.Simple + ": " + face.Bones.Length + " bones, " + face.Meshes.Length + " meshes, " + face.Flex.Rules.Length +
                    " flex rules, " + shapes + " blend shapes, " + phonemes.bound + "/" + SourceTables.Keys.Length + " phonemes, " +
                    lib.Sequences.Length + " sequences");
            }
            var briefcaseFace = StudioAssets.Face("gman_briefcase");
            Require(briefcaseFace != null && briefcaseFace.Meshes.Length == 1 && briefcaseFace.Meshes[0].mesh && briefcaseFace.Meshes[0].mesh.vertexCount > 0,
                "G-Man briefcase prop did not load from the bundle.");
            Require(StudioAssets.Texture(briefcaseFace.Meshes[0].texture) != null, "G-Man briefcase texture did not load.");
            Done.Add("briefcase: 1 bone, 1 mesh, " + briefcaseFace.Meshes[0].mesh.vertexCount + " vertices");

            foreach (int i in Enumerable.Range(1, 4))
            {
                var clip = bundle.LoadAsset<AudioClip>("story_step" + i);
                Require(clip && clip.length > 0f, "Missing bundled footstep story_step" + i + ".");
            }
            Done.Add("audio: 4 story footstep clips");

            var bank = ChoreoAssets.Bank;
            Require(bank != null, "No scene bank.");
            foreach (string scene in new[] { "scenes/Expressions/CitizenIdle.vcd", "scenes/Expressions/CitizenAlert_loop.vcd", "scenes/Expressions/CitizenCombat_loop.vcd" })
                Require(bank.SubScene(scene) != null, "Scene bank lacks " + scene + ".");
            foreach (var info in Npcs)
                Require(bank.SubScene(info.Scene) != null, "Scene bank lacks " + info.Label + " scene " + info.Scene + ".");
            Done.Add("scenes: expression scenes and 6 story scenes present");

            SetUpScene();
            Time.captureFramerate = 20;
            if (SourceArrivalFixture.Requested)
            {
                foreach (var info in Npcs)
                {
                    await Cut();
                    var npc = Spawn(info, Vector3.zero, 0f);
                    await Ready(npc, info.Label);
                    await SourceArrivalFixture.Verify(npc, info.Label, npc.Body.Animator.Library.HasActivity("ACT_RUN"));
                }
                Require(runtimeFailure == null, "Unity logged an error: " + runtimeFailure);
                File.WriteAllText(Path.Combine(OutputRoot, "result.txt"), "PASS\nSource arrival verified");
                exit = 0;
                return;
            }

            using (var clip = new Clip("gallery"))
            {
                PlacePlayer(new Vector3(0, 0, 7f), 180f);
                var spawned = new List<StoryNpc>();
                for (int i = 0; i < Npcs.Length; i++)
                {
                    var info = Npcs[i];
                    var npc = Spawn(info, new Vector3((i - (Npcs.Length - 1) * .5f) * 1.15f, 0, 0), 0f);
                    await Ready(npc, info.Label);
                    Require(npc.ClassName == info.Key, info.Label + " ClassName is " + npc.ClassName + ".");
                    Require(npc.FaceName == info.Face && npc.LibraryName == info.Library, info.Label + " face or library name is wrong.");
                    Require(npc.MaxHealth == StoryNpc.StoryHealth && npc.Health == StoryNpc.StoryHealth, info.Label + " health is " + npc.Health + "/" + npc.MaxHealth + ".");
                    Require(!npc.IsDangerous, info.Label + " is dangerous.");
                    Require(npc.Body.Rig.Face == StudioAssets.Face(info.Face), info.Label + " rig did not use " + info.Face + ".");
                    Require(npc.Body.Bindings.actors != null && npc.Body.Bindings.actors.Any(a => a != null && a.name == "Actor1" && a.target == npc.transform),
                        info.Label + " did not bind Actor1.");
                    Require(npc.Body.Bindings.actors.Any(a => a != null && string.Equals(a.name, info.Key, StringComparison.OrdinalIgnoreCase) && a.target == npc.transform),
                        info.Label + " did not bind " + info.Key + ".");
                    foreach (string alias in info.Aliases)
                        Require(npc.Body.Bindings.actors.Any(a => a != null && string.Equals(a.name, alias, StringComparison.OrdinalIgnoreCase) && a.target == npc.transform),
                            info.Label + " did not bind alias " + alias + ".");
                    Require(npc.Body.Rig.Bones.All(b => b != null), info.Label + " rig has missing bones.");
                    spawned.Add(npc);
                    Done.Add(info.Label + " spawn: " + info.Key + ", bindings " + BindingReport(npc.Body) + ", 8 HP, passive");
                }
                var hands = spawned.Select(n => n.Body.Rig.Bone("ValveBiped.Bip01_R_Hand")).ToArray();
                var heads = spawned.Select(n => n.Body.Rig.Bone("ValveBiped.Bip01_Head1")).ToArray();
                var handPos = hands.Select(h => h ? h.position : Vector3.zero).ToArray();
                var handRot = hands.Select(h => h ? h.rotation : Quaternion.identity).ToArray();
                var headPos = heads.Select(h => h ? h.position : Vector3.zero).ToArray();
                var headRot = heads.Select(h => h ? h.rotation : Quaternion.identity).ToArray();
                float maxPose = 0f;
                for (int frame = 0; frame < 36; frame++)
                {
                    float x = Mathf.Sin(frame / 35f * Mathf.PI) * 4.2f;
                    float z = 5.4f - Mathf.Abs(x) * .25f;
                    var cam = new Vector3(x, 1.42f, z);
                    await clip.Shot(cam, new Vector3(0, 1.02f, 0), null, () =>
                    {
                        for (int i = 0; i < spawned.Count; i++)
                        {
                            if (hands[i]) maxPose = Mathf.Max(maxPose, Vector3.Distance(handPos[i], hands[i].position) * 100f + Quaternion.Angle(handRot[i], hands[i].rotation));
                            if (heads[i]) maxPose = Mathf.Max(maxPose, Vector3.Distance(headPos[i], heads[i].position) * 100f + Quaternion.Angle(headRot[i], heads[i].rotation));
                        }
                        clip.Text = "Passive HL2 story NPCs | Idle\nEli Vance | Isaac Kleiner | Judith Mossman | Wallace Breen | G-Man | Arne Magnusson\nministrider_shader body meshes | eye tracking + flexes | pose delta " + maxPose.ToString("0.0");
                    }, frame == 18 ? "story-gallery" : null);
                }
                Require(maxPose > .5f, "Gallery idle skeletons did not move (" + maxPose.ToString("0.000") + ").");
                Done.Add("gallery: idle skeleton moved, pose delta " + maxPose.ToString("0.0"));

                foreach (var npc in spawned)
                {
                    var info = Npcs[Array.IndexOf(spawned.ToArray(), npc)];
                    Vector3 eye = npc.Body.EyePosition();
                    var cam = eye + npc.transform.forward * .72f + Vector3.up * .02f;
                    for (int frame = 0; frame < 8; frame++)
                        await clip.Shot(cam, eye + Vector3.up * -.015f, null, () =>
                        {
                            clip.Text = info.Label + " (" + info.Key + ")\n" + info.Face + " | " + info.Library + "\nstate " + npc.State + " | activity " + npc.Activity;
                        }, frame == 4 ? "story-" + info.Simple : null);
                }
                foreach (var npc in spawned)
                {
                    var info = Npcs[Array.IndexOf(spawned.ToArray(), npc)];
                    foreach (var expr in new[] { ("Alert", true), ("Combat", true), ("Idle", false) })
                    {
                        npc.ForceChangeState(expr.Item1);
                        await Awaitable.NextFrameAsync();
                        Require(npc.Body.Expression.Playing && npc.Body.Expression.Duration > 0f, info.Label + " " + expr.Item1 + " expression scene did not start.");
                        if (!expr.Item2) continue;
                        float exprScene = 0f, exprShape = 0f;
                        for (int frame = 0; frame < 30; frame++)
                        {
                            await Awaitable.NextFrameAsync();
                            exprScene = Mathf.Max(exprScene, MaxSceneWeight(npc.Body.Lip));
                            exprShape = Mathf.Max(exprShape, MaxBlendWeight(npc.Body.Rig));
                            if (exprScene > .01f && exprShape > .005f) break;
                        }
                        Require(exprScene > .01f, info.Label + " " + expr.Item1 + " expression produced no scene weights.");
                        Require(exprShape > .005f, info.Label + " " + expr.Item1 + " expression produced no blend shape movement.");
                    }
                    Done.Add(info.Simple + " expressions: Alert and Combat flex weights, Idle playing on " + info.Face);
                }
            }
            await Cut();

            foreach (var info in Npcs)
            {
                await Cut();
                PlacePlayer(new Vector3(0, 0, 3), 180f);
                var speaker = Spawn(info, Vector3.zero, 0f);
                await Ready(speaker, info.Label);
                speaker.SpeakIdleLine(playerHead);
                Done.Add(await NpcVoiceClip.Record(speaker.Body, info.Simple, OutputRoot));
            }
            await Cut();

            using (var clip = new Clip("choreo"))
            {
                foreach (var info in Npcs)
                {
                    await Cut();
                    PlacePlayer(new Vector3(0, 0, 6f), 180f);
                    var npc = Spawn(info, Vector3.zero, 0f);
                    await Ready(npc, info.Label);
                    Require(npc.HasChoreo(info.Scene), info.Label + " does not have choreography " + info.Scene + ".");
                    float duration = npc.PlayChoreo(info.Scene);
                    Require(duration > .3f, info.Label + " choreography duration is " + duration.ToString("0.00") + "s.");
                    Require(npc.State == GActor.NpcState.Script, info.Label + " choreography did not enter Script state.");
                    Require(npc.IsInChoreo, info.Label + " choreography is not speaking.");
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
                            clip.Text = info.Label + " | choreography " + info.Scene + "\nduration " + duration.ToString("0.00") + "s | depth " + npc.Body.Speech.Duration.ToString("0.00") +
                                "s | state " + npc.State + " | voice " + voiceFrames + "f | flex " + maxScene.ToString("0.00") + " | pose " + maxPose.ToString("0.0");
                        }, frame == 14 ? "story-choreo-" + info.Simple : null);
                    }
                    Require(speakingFrames >= 5, info.Label + " choreography did not play (" + speakingFrames + " speaking frames).");
                    Require(maxScene > .01f, info.Label + " choreography produced no facial scene weights.");
                    Require(maxShape > .005f, info.Label + " choreography produced no facial blend shape movement.");
                    Require(maxPose > .05f, info.Label + " choreography produced no skeleton movement.");
                    npc.StopChoreo();
                    await Awaitable.NextFrameAsync();
                    Require(!npc.IsInChoreo, info.Label + " choreography did not stop.");
                    Done.Add(info.Simple + " choreo: " + info.Scene + " " + duration.ToString("0.00") + "s, " + voiceFrames + " voice frames, flex " +
                        maxScene.ToString("0.00") + ", pose " + maxPose.ToString("0.0"));
                }
            }
            await Cut();

            using (var clip = new Clip("lookat"))
            {
                foreach (var info in Npcs)
                {
                    await Cut();
                    PlacePlayer(new Vector3(0, 0, 6f), 180f);
                    var npc = Spawn(info, Vector3.zero, 0f);
                    await Ready(npc, info.Label);
                    var target = Track(new GameObject("Look target")).transform;
                    target.position = new Vector3(1.7f, 1.35f, 1.15f);
                    npc.Body.ClearExpression();
                    npc.LookAt(target, 1f, 4f, .1f);
                    int targetFrames = 0;
                    float previousYaw = 0, previousDelta = 0, reversal = 0;
                    float maxCorrection = 0f, maxHeadYaw = 0f, minEyeError = 180f;
                    var anim = npc.Body.Animator;
                    int yawParam = anim ? anim.LookupPoseParameter("head_yaw") : -1;
                    for (int frame = 0; frame < 42; frame++)
                    {
                        await clip.Shot(new Vector3(1.4f, 1.36f, 2.5f), new Vector3(0, 1.06f, 0), null, () =>
                        {
                            if (npc.LookTarget == target) targetFrames++;
                            maxCorrection = Mathf.Max(maxCorrection, npc.Body.HeadCorrection.magnitude);
                            if (yawParam >= 0)
                            {
                                float yaw = anim.GetPoseParameter(yawParam);
                                maxHeadYaw = Mathf.Max(maxHeadYaw, Mathf.Abs(yaw));
                                float delta = Mathf.DeltaAngle(previousYaw, yaw);
                                if (frame >= 20 && delta * previousDelta < 0)
                                    reversal = Mathf.Max(reversal, Mathf.Min(Mathf.Abs(delta), Mathf.Abs(previousDelta)));
                                previousYaw = yaw;
                                previousDelta = delta;
                            }
                            Vector3 eyePos = npc.Body.EyePosition();
                            float err = Vector3.Angle(npc.Body.ViewTarget - eyePos, target.position - eyePos);
                            minEyeError = Mathf.Min(minEyeError, err);
                            clip.Text = "Eye tracking | " + info.Label + "\nlook target " + (npc.LookTarget == target ? "tracked" : "searching") +
                                " | eye error " + err.ToString("0.0") + " | head correction " + maxCorrection.ToString("0.00") + " | head yaw " + maxHeadYaw.ToString("0.0");
                        }, frame == 12 ? "story-lookat-" + info.Simple : null);
                    }
                    Require(reversal < 2f, info.Label + " stationary gaze oscillated by " + reversal + " degrees.");
                    Require(targetFrames >= 2, info.Label + " did not track the look target (" + targetFrames + " frames).");
                    Require(minEyeError < 12f, info.Label + " eyes did not aim at the target (error " + minEyeError.ToString("0.0") + " deg).");
                    Require(yawParam < 0 || maxCorrection > .02f || maxHeadYaw > 1f, info.Label + " did not turn its head toward the target.");
                    Done.Add(info.Simple + " lookat: reversal " + reversal.ToString("0.00") + " deg, tracked " + targetFrames + "f, eye error " + minEyeError.ToString("0.0") +
                        " deg, correction " + maxCorrection.ToString("0.00") + ", head yaw " + maxHeadYaw.ToString("0.0"));
                }
            }
            await Cut();

            using (var clip = new Clip("invulnerable"))
            {
                PlacePlayer(new Vector3(0, 0, 7f), 180f);
                var spawned = new List<StoryNpc>();
                for (int i = 0; i < Npcs.Length; i++)
                    spawned.Add(Spawn(Npcs[i], new Vector3((i - (Npcs.Length - 1) * .5f) * 1.15f, 0, 0), 0f));
                foreach (var npc in spawned) await Ready(npc, "Invulnerable");
                foreach (GTHealth.DamageType damage in Enum.GetValues(typeof(GTHealth.DamageType)))
                {
                    foreach (var npc in spawned)
                    {
                        Require(!npc.CanTakeDamageOfType(damage), npc.ClassName + " accepts " + damage + " damage.");
                        float before = npc.Health;
                        npc.TakeDamage(9999f, damage, "Fixture");
                        npc.TakeDamage(9999f, damage, npc.Body.EyePosition(), Vector3.up, "Fixture");
                        Require(npc.Health == before && !npc.IsDead, npc.ClassName + " took " + damage + " damage (" + npc.Health + ").");
                    }
                }
                foreach (var npc in spawned)
                {
                    float before = npc.Health;
                    npc.TakeDamage(9999f);
                    npc.TakeDamage(9999f, "Fixture");
                    Require(npc.Health == before && !npc.IsDead, npc.ClassName + " died to untyped damage.");
                }
                for (int frame = 0; frame < 20; frame++)
                    await clip.Shot(new Vector3(Mathf.Sin(frame * .15f) * 2.2f, 1.45f, 4.8f), new Vector3(0, 1.02f, 0), null, () =>
                    {
                        clip.Text = "Invulnerability | all 6 story NPCs\n8 HP | passive | no damage type accepted\n9999 damage x " + Enum.GetValues(typeof(GTHealth.DamageType)).Length + " types: health unchanged";
                    }, frame == 10 ? "story-invulnerable" : null);
                Done.Add("invulnerable: all 6 story NPCs kept 8 HP through every damage type and untyped damage");
            }
            await Cut();

            using (var clip = new Clip("gman"))
            {
                PlacePlayer(new Vector3(0, 0, 4f), 180f);
                var gman = Spawn<GMan>(Vector3.zero, 0f);
                await Ready(gman, "G-Man");
                Require(gman.HasBriefcase && gman.BriefcaseHeld && gman.Briefcase != null, "G-Man did not build or hold his briefcase.");
                var briefcase = gman.Briefcase;
                var briefcaseRig = briefcase.GetComponent<StudioRig>();
                Require(briefcaseRig != null && briefcaseRig.Face == briefcaseFace, "G-Man briefcase is not the baked prop.");
                VerifyBodyMaterial(gman.Body, "G-Man");
                foreach (var renderer in briefcase.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Require(renderer && renderer.sharedMaterial && renderer.sharedMaterial.shader && renderer.sharedMaterial.shader.name == StudioFace.BodyShaderName,
                        "G-Man briefcase does not use " + StudioFace.BodyShaderName + ".");
                }
                var heldParent = briefcase.transform.parent;
                Require(heldParent != null && heldParent.IsChildOf(gman.transform), "G-Man briefcase is not attached to his hand.");
                var rightHand = gman.Body.Rig.Bone("ValveBiped.Bip01_R_Hand");
                Require(rightHand != null && Vector3.Distance(briefcase.transform.position, rightHand.position) < .45f, "G-Man briefcase is not on his right hand.");
                Done.Add("gman briefcase: prop attached to " + heldParent.name + " on right hand");

                Vector3 dropStart = briefcase.transform.position;
                gman.DropBriefcase();
                Require(!gman.BriefcaseHeld && briefcase.transform.parent == null, "DropBriefcase did not detach the briefcase.");
                var body = briefcase.GetComponent<Rigidbody>();
                Require(body != null && !body.isKinematic && body.useGravity && briefcase.GetComponent<Collider>() != null, "Dropped briefcase is not a physics prop.");
                float lowest = dropStart.y;
                for (int frame = 0; frame < 24; frame++)
                    await clip.Shot(new Vector3(1.2f, 1.2f, 2.6f), new Vector3(0, .8f, 0), null, () =>
                    {
                        lowest = Mathf.Min(lowest, briefcase.transform.position.y);
                        clip.Text = "G-Man briefcase | dropped\nparent: " + (briefcase.transform.parent ? briefcase.transform.parent.name : "world") +
                            " | rigidbody " + (!body.isKinematic ? "dynamic" : "kinematic") + " | y " + briefcase.transform.position.y.ToString("0.000");
                    }, frame == 12 ? "story-gman-briefcase-drop" : null);
                Require(lowest < dropStart.y - .05f, "Dropped briefcase did not fall.");
                gman.PickupBriefcase();
                requireHeld(gman, briefcase, heldParent);
                for (int frame = 0; frame < 12; frame++)
                    await clip.Shot(new Vector3(-1.1f, 1.32f, 2.7f), new Vector3(0, 1.02f, 0), null, () =>
                    {
                        clip.Text = "G-Man briefcase | picked up\nparent: " + (briefcase.transform.parent ? briefcase.transform.parent.name : "world") +
                            " | held " + gman.BriefcaseHeld + " | kinematic " + body.isKinematic;
                    }, frame == 6 ? "story-gman-briefcase-pickup" : null);
                Done.Add("gman briefcase: drop physics + picked back up onto " + heldParent.name);

                PlacePlayer(new Vector3(0, 0, 4f), 180f);
                for (int frame = 0; frame < 28; frame++)
                    await clip.Shot(new Vector3(-1.1f, 1.32f, 2.7f), new Vector3(0, 1.02f, 0), null, () =>
                    {
                        clip.Text = "G-Man | watched by player\nvanished: " + gman.IsVanished + " | vanish count " + gman.VanishCount +
                            " | briefcase held " + gman.BriefcaseHeld;
                    });
                Require(!gman.IsVanished && gman.VanishCount == 0, "G-Man vanished while the player was watching him.");

                PlacePlayer(new Vector3(0, 0, 4f), 0f);
                bool vanished = false;
                for (int frame = 0; frame < 36; frame++)
                    await clip.Shot(new Vector3(-1.1f, 1.32f, 2.7f), new Vector3(0, 1.02f, 0), null, () =>
                    {
                        vanished = gman.IsVanished;
                        clip.Text = "G-Man | out of sight\nplayer facing away | vanished " + gman.IsVanished + " | vanish count " + gman.VanishCount +
                            " | rig active " + gman.Body.Rig.gameObject.activeSelf + " | briefcase active " + briefcase.activeSelf;
                    }, frame == 28 ? "story-gman-vanish" : null);
                Require(vanished && gman.IsVanished && gman.VanishCount == 1, "G-Man did not vanish out of sight (count " + gman.VanishCount + ").");
                Require(!gman.Body.Rig.gameObject.activeSelf && !briefcase.activeSelf, "G-Man vanish left the body or briefcase visible.");
                Done.Add("gman vanish: auto vanished out of sight, count " + gman.VanishCount);
                gman.Reappear();
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                Require(!gman.IsVanished && gman.Body.Rig.gameObject.activeSelf && briefcase.activeSelf, "G-Man did not reappear.");
                Require(gman.BriefcaseHeld && briefcase.transform.parent == heldParent, "G-Man vanish/reappear broke the briefcase attach.");
                for (int frame = 0; frame < 12; frame++)
                    await clip.Shot(new Vector3(-1.1f, 1.32f, 2.7f), new Vector3(0, 1.02f, 0), null, () =>
                    {
                        clip.Text = "G-Man | reappeared\nvanished: " + gman.IsVanished + " | vanish count " + gman.VanishCount +
                            " | briefcase held " + gman.BriefcaseHeld;
                    }, frame == 6 ? "story-gman-reappear" : null);
                Done.Add("gman reappear: body, briefcase and hand attachment restored");
            }
            await Cut();

            Require(runtimeFailure == null, "Unity logged an error: " + runtimeFailure);
            Done.Add("clips: " + string.Join(", ", FrameCounts.Select(p => p.Key + " " + p.Value + "f")));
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

    static void requireHeld(GMan gman, GameObject briefcase, Transform heldParent)
    {
        Require(gman.BriefcaseHeld && briefcase.transform.parent == heldParent, "PickupBriefcase did not reattach the briefcase.");
        var body = briefcase.GetComponent<Rigidbody>();
        Require(body != null && body.isKinematic && !body.useGravity, "Picked up briefcase is not kinematic.");
    }
}
