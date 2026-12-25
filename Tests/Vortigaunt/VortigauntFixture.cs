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

public static class VortigauntFixture
{
    private const string Key = "GPhys.TestVortigaunt";
    private const string Output = "VortigauntOutput";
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
        string vort = Path.Combine(AssetsRoot, "NPCs/Vortigaunt");
        Require(File.Exists(Path.Combine(vort, "Faces", "VortigauntFace.bytes")), "Missing VortigauntFace.bytes.");
        Require(File.Exists(Path.Combine(vort, "VortigauntAnims.bytes")), "Missing VortigauntAnims.bytes.");
        Require(Directory.GetFiles(Path.Combine(vort, "Textures"), "*.png").Length == 3, "Expected 3 Vortigaunt textures.");
        Require(Directory.GetFiles(Path.Combine(AssetsRoot, "HL2FX", "Materials"), "vortigaunt_*.mat").Length == 8,
            "Expected 8 Vortigaunt HL2FX materials.");
        Require(Directory.GetFiles(Path.Combine(AssetsRoot, "HL2FX", "Textures"), "vortigaunt_*.png").Length == 8,
            "Expected 8 Vortigaunt HL2FX textures.");
        Require(Directory.GetFiles(Path.Combine(AssetsRoot, "HL2FX", "Audio"), "vortfx_*.wav").Length == 18,
            "Expected 18 Vortigaunt HL2FX sounds.");
        foreach (string rel in new[]
                 {
                     "Prefabs/HL2FX.prefab",
                     "Choreo/SourceScenes.bytes",
                     "Choreo/Citizen/dark_eyeball_l.mat",
                     "Choreo/Citizen/dark_eyeball_l.asset",
                     "Choreo/Citizen/dark_eyeball_l_basetexture.asset",
                     "Choreo/Citizen/dark_eyeball_l_iris.asset",
                     "Shaders/Eyes.shadergraph",
                     "Shaders/Eyes.hlsl",
                     "Models/gunship/Effects/HL2 Particle NoZ.shadergraph",
                     "Models/hunter/ministrider_shader.mat",
                     "Models/hunter/ministrider_shader.shadergraph",
                     "Models/hunter/MinistriderRealtimeLighting.hlsl"
                 })
            Require(File.Exists(Path.Combine(AssetsRoot, rel)), "Missing " + rel + ".");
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
        Add("BundledAssets/GPhys/NPCs/Vortigaunt", new[] { ".bytes", ".png" });
        Add("BundledAssets/GPhys/HL2FX", new[] { ".mat", ".png", ".wav" });
        Add("BundledAssets/GPhys/Choreo/Voice", new[] { ".wav" });
        foreach (string rel in new[]
                 {
                     "Assets/BundledAssets/GPhys/Prefabs/HL2FX.prefab",
                     "Assets/BundledAssets/GPhys/Choreo/SourceScenes.bytes",
                     "Assets/BundledAssets/GPhys/NPCs/Citizen/ResponseRules.bytes",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l.mat",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l.asset",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l_basetexture.asset",
                     "Assets/BundledAssets/GPhys/Choreo/Citizen/dark_eyeball_l_iris.asset",
                     "Assets/BundledAssets/GPhys/Shaders/Eyes.shadergraph",
                     "Assets/BundledAssets/GPhys/Shaders/Eyes.hlsl",
                     "Assets/BundledAssets/GPhys/Models/gunship/Effects/HL2 Particle NoZ.shadergraph",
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
        Require(assets.Length > 30, "Only " + assets.Length + " Vortigaunt assets were found to pack.");
        foreach (string asset in assets)
            Require(File.Exists(Path.GetFullPath(asset)), "Bundle asset does not exist: " + asset);
        var manifest = BuildPipeline.BuildAssetBundles(OutputRoot, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "Could not pack the Vortigaunt gphys bundle.");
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

    static Vortigaunt SpawnVortigaunt(Vector3 position, float yaw)
    {
        var go = Track(new GameObject("Vortigaunt"));
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        return go.AddComponent<Vortigaunt>();
    }

    static async Task Ready(Vortigaunt npc)
    {
        for (int i = 0; i < 30 && (!npc || npc.Body == null || npc.Body.Rig == null); i++) await Awaitable.NextFrameAsync();
        Require(npc && npc.Body != null && npc.Body.Rig != null, "Vortigaunt built no body.");
        VerifyBodyMaterial(npc.Body, "Vortigaunt");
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

    static void InvokeEvent(Vortigaunt npc, string name, string options = "")
    {
        var handle = typeof(Vortigaunt).GetMethod("HandleAnimEvent", BindingFlags.Instance | BindingFlags.NonPublic);
        Require(handle != null, "Vortigaunt.HandleAnimEvent is missing.");
        handle.Invoke(npc, new object[] { new StudioAnimLibrary.Event { name = name, options = options } });
    }

    static HL2FXLibrary.VortigauntFX FXOf(Vortigaunt npc)
    {
        var field = typeof(Vortigaunt).GetField("vortFX", BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(npc) as HL2FXLibrary.VortigauntFX;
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

            var face = StudioAssets.Face("VortigauntFace");
            Require(face != null, "VortigauntFace did not load from the bundle.");
            Require(face.Key == "vortigaunt", "VortigauntFace has key " + face.Key + ", expected vortigaunt.");
            Require(face.Bones.Length == 54, "VortigauntFace has " + face.Bones.Length + " bones, expected 54.");
            foreach (string attachment in new[] { "eyes", "leftclaw", "rightclaw", "forward" })
                Require(face.Attachments.Any(a => string.Equals(a.name, attachment, StringComparison.OrdinalIgnoreCase)),
                    "Missing attachment " + attachment + " on VortigauntFace.");
            Require(face.Meshes.Length >= 2, "VortigauntFace has too few meshes: " + face.Meshes.Length + ".");
            int eyes = 0;
            foreach (var md in face.Meshes)
            {
                Require(md.mesh && md.mesh.vertexCount > 0, "Vortigaunt mesh " + md.material + " is empty.");
                Require(StudioAssets.Texture(md.texture) != null, "Missing texture " + md.texture + " for Vortigaunt.");
                if (md.eye != null)
                {
                    eyes++;
                    Require(StudioAssets.Texture(md.eye.iris) != null, "Missing iris texture " + md.eye.iris + " for Vortigaunt.");
                }
            }
            Require(eyes >= 2, "VortigauntFace has " + eyes + " eye meshes, expected at least 2.");

            var mainEye = face.Meshes.Select(mesh => mesh.eye).First(eye => eye != null && eye.upperLid >= 0);
            var inputs = new float[SourceTables.Controllers.Length];
            var desc = new float[SourceTables.Descs.Length];
            int blink = Array.FindIndex(SourceTables.Controllers, c => c.Name == "blink");
            float LidGap(float closure)
            {
                inputs[blink] = closure;
                face.Flex.Run(inputs, desc);
                face.Flex.ApplyLids(desc);
                return desc[mainEye.upperLid] - desc[mainEye.lowerLid];
            }
            float open = LidGap(0), closed = LidGap(1), reopened = LidGap(0);
            Require(open > 2 && closed < .25f && Mathf.Abs(reopened - open) < .01f,
                $"Vortigaunt eyelid gaps {open}, {closed}, {reopened}");
            Done.Add($"blink: {open:F2} / {closed:F2} / {reopened:F2} HU");
            var lib = StudioAssets.Library("VortigauntAnims");
            Require(lib != null, "VortigauntAnims did not load from the bundle.");
            Require(lib.Bones.Length == face.Bones.Length, "VortigauntAnims bone count does not match VortigauntFace.");
            Require(lib.Sequences.Length > 100, "VortigauntAnims has only " + lib.Sequences.Length + " sequences.");
            foreach (string activity in new[] { "ACT_IDLE", "ACT_IDLE_ANGRY", "ACT_WALK_AIM", "ACT_RUN_AIM", "ACT_MELEE_ATTACK1", "ACT_RANGE_ATTACK1", "ACT_VORTIGAUNT_DISPEL" })
                Require(lib.HasActivity(activity), "VortigauntAnims lacks activity " + activity + ".");
            foreach (string eventName in new[] { "AE_VORTIGAUNT_ZAP_POWERUP", "AE_VORTIGAUNT_ZAP_SHOOT", "AE_VORTIGAUNT_ZAP_DONE", "AE_VORTIGAUNT_SHOOT_SOUNDSTART", "AE_VORTIGAUNT_SWING_SOUND", "AE_VORTIGAUNT_CLAW_LEFT", "AE_VORTIGAUNT_CLAW_RIGHT" })
                Require(lib.Sequences.Any(s => s.events != null && s.events.Any(e => (e.name ?? "").StartsWith(eventName, StringComparison.OrdinalIgnoreCase))),
                    "VortigauntAnims lacks event " + eventName + ".");
            Done.Add("assets: vortigaunt.mdl 54 bones, " + face.Meshes.Length + " meshes, 2 eyes, " +
                face.Attachments.Length + " attachments, " + lib.Sequences.Length + " sequences");

            foreach (string clipName in new[] { "vortfx_attack_charge", "vortfx_attack_shoot", "vortfx_shoot1", "vortfx_shoot2", "vortfx_shoot3", "vortfx_shoot4",
                         "vortfx_swing1", "vortfx_swing2", "vortfx_claw_hit", "vortfx_foot1", "vortfx_foot2", "vortfx_foot3", "vortfx_foot4", "vortfx_explode1", "vortfx_explode2",
                         "vortfx_heal_loop", "vortfx_suit_charge", "vortfx_suit_on" })
                Require(GSounds.Get(clipName) != null, "Missing ported sound " + clipName + ".");
            Done.Add("audio: 18 ported HL2FX vortfx sounds load from the bundle");

            var fxPrefab = bundle.LoadAsset<GameObject>("HL2FX");
            Require(fxPrefab, "The HL2FX prefab did not load.");
            HL2FXLibrary.LoadMaterials(fxPrefab);
            Require(HL2FXLibrary.Ready, "HL2FXLibrary loaded no materials.");
            foreach (string bucketName in new[] { "vortigaunt_bendibeam", "vortigaunt_vortring1", "vortigaunt_glow_08", "vortigaunt_glow_06", "vortigaunt_glow_05", "vortigaunt_swirl_03", "vortigaunt_swirl_04", "vortigaunt_electrical_arc" })
                Require(HL2FXLibrary.Instance.transform.Find("HL2FX " + bucketName) != null, "HL2FX bucket missing: " + bucketName);
            Done.Add("hl2fx: 8 ported vortigaunt material buckets loaded from HL2FX prefab");

            Time.captureFramerate = 20;
            SetUpScene();
            await Cut();

            PlacePlayer(new Vector3(0, 0, 3f), 180f);
            var speaker = SpawnVortigaunt(Vector3.zero, 0f);
            await Ready(speaker);
            Require(speaker.Speak(Concepts.Hello, target: playerHead), "Vortigaunt greeting failed.");
            for (int i = 0; i < face.Meshes.Length; i++)
            {
                var eye = face.Meshes[i].eye;
                if (eye == null) continue;
                var mat = speaker.Body.Rig.Renderers[i].sharedMaterial;
                Require(Mathf.Approximately(mat.GetFloat("_IrisWidth"), eye.irisWidth) &&
                        Mathf.Approximately(mat.GetFloat("_Radius"), eye.radius), "Shared material lost eye-specific projection.");
            }
            Done.Add(await NpcVoiceClip.Record(speaker.Body, "vortigaunt", OutputRoot));
            await Cut();
            using (var clip = new NpcClip(OutputRoot, "gallery"))
            {
                PlacePlayer(new Vector3(0, 0, 6f), 180f);
                var npc = SpawnVortigaunt(Vector3.zero, 0f);
                await Ready(npc);
                Require(npc.ClassName == "npc_vortigaunt" && npc.FaceName == "VortigauntFace" &&
                        npc.LibraryName == "VortigauntAnims" && npc.NpcClass == "Xen-Social",
                    "Vortigaunt identity fields are wrong.");
                Require(npc is GPlayerCompanion, "Vortigaunt is not a companion.");
                Require(VortigauntManager.allVortigaunts.Contains(npc), "Vortigaunt was not registered.");
                Require(npc.transform.Find("model") != null, "Vortigaunt model is missing.");
                var left = FindDeep(npc.transform, "VortFX leftclaw");
                var right = FindDeep(npc.transform, "VortFX rightclaw");
                Require(left != null && right != null, "Vortigaunt hand FX attachments were not created.");
                Require(npc.CurrentHealth == 100f, "Vortigaunt health is " + npc.CurrentHealth + ".");
                Require(LibHasPlayback(npc), "Vortigaunt is not playing an idle animation.");

                for (int frame = 0; frame < 40; frame++)
                {
                    float x = Mathf.Sin(frame / 39f * Mathf.PI) * 1.3f;
                    var cam = new Vector3(x, 1.25f, 2.45f);
                    await clip.Shot(cam, new Vector3(0, .98f, 0), null, () =>
                    {
                        clip.Text = "Vortigaunt (npc_vortigaunt) | vortigaunt.mdl | ministrider_shader\nported hand glow, green bendibeam and claw melee from HL2FX";
                    }, frame == 8 ? "vortigaunt-idle" : null);
                }
                Done.Add("gallery: idle companion with ministrider_shader body, 54-bone rig and hand attachments");

                npc.ChangeState(Vortigaunt.State.Alert);
                Require(npc.currentState == Vortigaunt.State.Alert, "ChangeState(Alert) did not update currentState.");
                npc.isProvoked = true;
                Require(npc.Provoked && npc.isProvoked, "isProvoked alias did not set provoked.");
                npc.isProvoked = false;
                npc.ChangeState(Vortigaunt.State.Idle);

                var fx = FXOf(npc);
                Require(fx != null, "Vortigaunt has no HL2FX handle.");
                InvokeEvent(npc, "AE_VORTIGAUNT_ZAP_POWERUP", "2");
                Require((bool)typeof(HL2FXLibrary.VortigauntFX).GetField("glow", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fx),
                    "ZAP_POWERUP did not start the hand glow.");
                for (int frame = 0; frame < 10; frame++)
                    await clip.Shot(new Vector3(.7f, 1.25f, 2.2f), new Vector3(0, 1.05f, 0), null, () =>
                    {
                        clip.Text = "vortigaunt_hand_glow | ported HL2FX swirl/glow sprites on both hands";
                    }, frame == 7 ? "vortigaunt-handglow" : null);
                InvokeEvent(npc, "AE_VORTIGAUNT_ZAP_SHOOT", "2");
                Require((bool)typeof(HL2FXLibrary.VortigauntFX).GetField("beam", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fx),
                    "ZAP_SHOOT did not start the beam.");
                Require(CountBlasts(fx) > 0, "ZAP_SHOOT did not spawn a beam blast.");
                Require(GPhys.PhysNetwork.PhysNetworking.LastEffect == "vzap", "ZapBeam did not publish vzap.");
                for (int frame = 0; frame < 12; frame++)
                    await clip.Shot(new Vector3(1.2f, 1.45f, 3.4f), new Vector3(0, 1.1f, 3.2f), null, () =>
                    {
                        clip.Text = "vortigaunt_beam | green bendibeam ribbons from leftclaw/rightclaw\nvortigaunt_vortring1 + glow blast at the trace end";
                    }, frame == 1 ? "vortigaunt-beam" : null);
                InvokeEvent(npc, "AE_VORTIGAUNT_ZAP_DONE");
                Require(!(bool)typeof(HL2FXLibrary.VortigauntFX).GetField("beam", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fx),
                    "ZAP_DONE did not stop the beam.");
                InvokeEvent(npc, "AE_VORTIGAUNT_SHOOT_SOUNDSTART");
                InvokeEvent(npc, "AE_VORTIGAUNT_SWING_SOUND");
                InvokeEvent(npc, "AE_VORTIGAUNT_CLAW_LEFT");
                InvokeEvent(npc, "AE_NPC_LEFTFOOT");
                InvokeEvent(npc, "AE_NPC_RIGHTFOOT");
                Done.Add("fx: ZAP_POWERUP glow, ZAP_SHOOT bendibeam + vortring1 blast + vzap, ZAP_DONE stop; swing/claw/foot events handled");

                fx.Clear();
                var seenEvents = new List<string>();
                npc.Body.Animator.AnimEvent += e => seenEvents.Add((e.name ?? "") + "@" + e.cycle.ToString("0.00") + "[" + e.options + "]");
                var playOnce = typeof(GActor).GetMethod("PlayActivityOnce", BindingFlags.Instance | BindingFlags.NonPublic);
                Require(playOnce != null, "Missing PlayActivityOnce.");
                Require((bool)playOnce.Invoke(npc, new object[] { "ACT_RANGE_ATTACK1" }), "ACT_RANGE_ATTACK1 did not start.");
                npc.Body.Animator.PlaybackRate = 1f;
                bool glowSeen = false, beamSeen = false;
                int blastSeen = 0, framesRun = 0;
                for (int frame = 0; frame < 2500; frame++)
                {
                    bool glowNow = (bool)typeof(HL2FXLibrary.VortigauntFX).GetField("glow", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fx);
                    bool beamNow = (bool)typeof(HL2FXLibrary.VortigauntFX).GetField("beam", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fx);
                    int blastsNow = CountBlasts(fx);
                    glowSeen |= glowNow;
                    blastSeen = Mathf.Max(blastSeen, blastsNow);
                    framesRun = frame + 1;
                    clip.Capture(new Vector3(3.6f, 1.5f, 2.6f), new Vector3(0, 1.1f, 2.6f),
                        "Vortigaunt  /  ACT_RANGE_ATTACK1", beamNow && !beamSeen ? "vortigaunt-animation-zap" : null);
                    beamSeen |= beamNow;
                    if (seenEvents.Any(e => e.StartsWith("AE_VORTIGAUNT_ZAP_DONE", StringComparison.OrdinalIgnoreCase)) && frame > 10) break;
                    await Awaitable.NextFrameAsync();
                }
                npc.Body.Animator.PlaybackRate = 1f;
                Require(glowSeen && beamSeen && blastSeen > 0,
                    "ACT_RANGE_ATTACK1 did not drive the zap effects naturally (glow=" + glowSeen + ", beam=" + beamSeen + ", blasts=" + blastSeen + ", events=" + string.Join(",", seenEvents) + ").");
                Require(seenEvents.Any(e => e.StartsWith("AE_VORTIGAUNT_ZAP_SHOOT", StringComparison.OrdinalIgnoreCase)),
                    "ACT_RANGE_ATTACK1 did not fire AE_VORTIGAUNT_ZAP_SHOOT (events=" + string.Join(",", seenEvents) + ").");
                Done.Add("anim events: ACT_RANGE_ATTACK1 fired glow/beam/blast after " + framesRun + " frames (events=" + string.Join(",", seenEvents) + ")");

                fx.Clear();
                PlacePlayer(new Vector3(0, 0, 4.5f), 0f);
                npc.transform.position = Vector3.zero;
                GTHealth.Instance.maxHealth = 100f;
                GTHealth.Instance.currentHealth = 100f;
                GTHealth.Instance.maxShield = 100f;
                GTHealth.Instance.currentShield = 10f;
                HEVSuit.Instance.hevEquiped = true;
                npc.healWarmupTime = .02f;
                npc.healTokenIntervalMin = .15f;
                npc.healTokenIntervalMax = .2f;
                npc.healCooldown = 5f;
                npc.healInterruptCooldown = .05f;
                npc.nextHealCheck = 0f;
                npc.healAvailableAt = 0f;
                float startDist = Vector3.Distance(npc.transform.position, playerRoot.position);
                float minDist = startDist;
                bool healShot = false;
                float started = Time.time;
                while (Time.time - started < 8f)
                {
                    DriveThink(npc);
                    minDist = Mathf.Min(minDist, Vector3.Distance(npc.transform.position, playerRoot.position));
                    bool healNow = BoolField(fx, "heal");
                    clip.Capture(new Vector3(3.6f, 1.55f, 2.3f), new Vector3(0, 1f, 2.3f),
                        $"Suit recharge  /  {GTHealth.Instance.currentShield:0} armour",
                        healNow && !healShot ? "vortigaunt-heal" : null);
                    healShot |= healNow;
                    if (GTHealth.Instance.currentShield >= 30f && !healNow) break;
                    await Awaitable.NextFrameAsync();
                }
                Require(minDist < startDist - .15f,
                    "Vortigaunt did not seek the low-armour player (start=" + startDist + ", min=" + minDist + ").");
                Require(healShot, $"No recharge beam. Closest approach {minDist:F2} m, shield {GTHealth.Instance.currentShield}, healing {npc.isHealing}.");
                Require(GTHealth.Instance.currentShield >= 30f && GTHealth.Instance.currentShield <= 30.01f,
                    "Vortigaunt did not recharge player suit to 30 (shield=" + GTHealth.Instance.currentShield + ").");
                Require(npc.healAvailableAt > Time.time, "Vortigaunt recharge cooldown was not set after finishing.");
                GTHealth.Instance.currentShield = 5f;
                for (int frame = 0; frame < 20; frame++)
                {
                    DriveThink(npc);
                    await Awaitable.NextFrameAsync();
                }
                Require(!BoolField(fx, "heal") && GTHealth.Instance.currentShield <= 5.01f,
                    "Vortigaunt restarted recharge before its cooldown ended.");
                Done.Add("recharge: seeks low-armour player, hand beam + token interval, restores shield to 30, respects cooldown");

                GTHealth.Instance.currentShield = 100f;
                npc.healAvailableAt = 0f;
                npc.nextHealCheck = 0f;
                PlacePlayer(new Vector3(0, 0, 9f), 0f);
                var ally = SpawnVortigaunt(npc.transform.position + new Vector3(1.4f, 0f, .4f), 180f);
                await Ready(ally);
                ally.TakeDamage(60f, GTHealth.DamageType.Normal);
                Require(ally.CurrentHealth == 40f, "Ally Vortigaunt was not hurt for recharge test.");
                bool allyBeam = false;
                started = Time.time;
                while (Time.time - started < 6f)
                {
                    DriveThink(npc);
                    if (BoolField(fx, "heal")) allyBeam = true;
                    clip.Capture(npc.transform.position + new Vector3(.7f, 1.3f, 2.3f),
                        (npc.transform.position + ally.transform.position) * .5f + Vector3.up,
                        $"Ally recharge  /  {ally.CurrentHealth:0} HP");
                    if (ally.CurrentHealth > 40f && !BoolField(fx, "heal")) break;
                    await Awaitable.NextFrameAsync();
                }
                Require(allyBeam && ally.CurrentHealth > 40f,
                    "Vortigaunt did not recharge injured ally (health=" + ally.CurrentHealth + ").");
                Done.Add("recharge: injured GPlayerAlly healed with the same hand beam and token cadence");
                ally.SetHealth(ally.maxHealth);
                ally.transform.position = new Vector3(15f, 0f, 15f);

                PlacePlayer(new Vector3(npc.transform.position.x, 0f, npc.transform.position.z + 6f), 0f);
                npc.HandleFindSquad();
                Require(npc.InPlayerSquad && npc.Leader == playerHead, "Vortigaunt did not join or keep the player squad.");
                float beforeFollow = Vector3.Distance(npc.transform.position, playerRoot.position);
                float closestFollow = beforeFollow;
                started = Time.time;
                for (int frame = 0; frame < 300 && Time.time - started < 4f; frame++)
                {
                    DriveThink(npc);
                    closestFollow = Mathf.Min(closestFollow, Vector3.Distance(npc.transform.position, playerRoot.position));
                    if (closestFollow < beforeFollow - .2f) break;
                    await Awaitable.NextFrameAsync();
                }
                Require(closestFollow < beforeFollow - .2f, "Vortigaunt did not follow the player after joining the squad.");
                PlacePlayer(npc.transform.position + new Vector3(.25f, 0f, 0f), 0f);
                float crowdStart = Vector3.Distance(npc.transform.position, playerRoot.position);
                float crowdMax = crowdStart;
                started = Time.time;
                for (int frame = 0; frame < 240 && Time.time - started < 3f; frame++)
                {
                    DriveThink(npc);
                    crowdMax = Mathf.Max(crowdMax, Vector3.Distance(npc.transform.position, playerRoot.position));
                    if (crowdMax > .45f) break;
                    await Awaitable.NextFrameAsync();
                }
                Require(crowdMax > crowdStart + .1f, "Vortigaunt did not avoid crowding the player (start=" + crowdStart + ", max=" + crowdMax + ").");
                Done.Add("companion: joins player squad, follows formation, avoids crowding the player and allies");

                fx.Clear();
                var animator = npc.Body.Animator;
                var origin = npc.transform.position;
                var view = origin + npc.transform.rotation * new Vector3(1.1f, 1.35f, 2.45f);
                var focus = origin + Vector3.up * 1.15f;
                var initialClaw = npc.transform.InverseTransformPoint(right.position);
                float clawTravel = 0f;
                int chargeFrame = -1, blastFrame = -1, blastCount = 0;
                bool sawGlow = false, sawWave = false;
                void TrackDispel(StudioAnimLibrary.Event e)
                {
                    if (e.name == "AE_VORTIGAUNT_DISPEL") blastCount++;
                }
                animator.AnimEvent += TrackDispel;
                npc.Dispel();
                Require(npc.Activity == "ACT_VORTIGAUNT_DISPEL" && CountList(fx, "waves") == 0,
                    "Dispel must start the animation before the wave.");
                for (int frame = 0; frame < 80; frame++)
                {
                    await Awaitable.NextFrameAsync();
                    if (animator.Current.activity != "ACT_VORTIGAUNT_DISPEL") break;
                    if (!animator.SequenceFinished) DriveThink(npc);
                    var claw = npc.transform.InverseTransformPoint(right.position);
                    clawTravel = Mathf.Max(clawTravel, Vector3.Distance(initialClaw, claw));
                    bool glow = BoolField(fx, "glow");
                    bool wave = CountList(fx, "waves") > 0;
                    Require(!wave || blastCount == 1, "Dispel wave appeared before the animation event.");
                    if (glow && chargeFrame < 0) chargeFrame = frame;
                    if (wave && blastFrame < 0) blastFrame = frame;
                    sawGlow |= glow && blastCount == 0;
                    sawWave |= wave && !glow;
                    string still = frame == chargeFrame + 8 && chargeFrame >= 0 ? "vortigaunt-dispel-charge" :
                        frame == 33 ? "vortigaunt-dispel-leap" : frame == blastFrame ? "vortigaunt-dispel" : null;
                    clip.Capture(view, focus, $"Dispel  /  ACT_VORTIGAUNT_DISPEL  /  {animator.Cycle:P0}", still);
                    if (animator.SequenceFinished) break;
                }
                animator.AnimEvent -= TrackDispel;
                Require(clawTravel > .15f, $"Dispel pose did not move the claw ({clawTravel:F2} m).");
                Require(sawGlow && sawWave && chargeFrame < blastFrame && blastCount == 1,
                    $"Dispel timing failed (glow {chargeFrame}, wave {blastFrame}, events {blastCount}).");
                Require(GPhys.PhysNetwork.PhysNetworking.LastEffect == "vdispel", "Dispel did not publish vdispel.");
                Require(!BoolField(fx, "glow"), "DISPEL event did not stop hand glow.");
                Done.Add($"dispel: charge frame {chargeFrame}, blast frame {blastFrame}, claw travel {clawTravel:F2} m");

                npc.TakeDamage(1000f, GTHealth.DamageType.Normal);
                Require(npc.IsDead, "Vortigaunt did not die at 0 health.");
                Require(VortigauntManager.deadVortigaunts.Contains(npc), "Dead Vortigaunt was not registered.");
                Done.Add("death: ragdoll and VortigauntManager dead registry");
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

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static bool LibHasPlayback(Vortigaunt npc)
    {
        for (int i = 0; i < 5; i++)
        {
            if (npc.Body.Animator && npc.Body.Animator.Current != null) return true;
            System.Threading.Thread.Sleep(20);
        }
        return false;
    }

    static int CountBlasts(HL2FXLibrary.VortigauntFX fx)
    {
        var field = typeof(HL2FXLibrary.VortigauntFX).GetField("blasts", BindingFlags.Instance | BindingFlags.NonPublic);
        var list = field?.GetValue(fx) as System.Collections.ICollection;
        return list?.Count ?? 0;
    }

    static bool BoolField(object target, string name)
    {
        var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return field != null && field.GetValue(target) is bool value && value;
    }

    static int CountList(object target, string name)
    {
        var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        var list = field?.GetValue(target) as System.Collections.ICollection;
        return list?.Count ?? 0;
    }

    static void DriveThink(Vortigaunt npc)
    {
        var think = typeof(Vortigaunt).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
        Require(think != null, "Vortigaunt.Think is missing.");
        think.Invoke(npc, null);
    }

}
