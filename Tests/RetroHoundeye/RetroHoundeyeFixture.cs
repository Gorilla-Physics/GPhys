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
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Objects;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class RetroHoundeyeFixture
{
    private const string Model = "Assets/BundledAssets/GPhys/Models/retrohoundeye/";
    private const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/RetroHoundeye_P.prefab";
    private const string Effect = Model + "Effects/Retro Houndeye Rings";
    private const string Output = "RetroHoundeyeOutput";
    private const string Key = "GPhys.TestRetroHoundeye";

    public static void Begin()
    {
        ConfigureAssets();
        RetroBullsquidFixture.BuildFixtureBundle(Output);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void ConfigureAssets()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Model + "retrohoundeye.controller");
        var machine = controller.layers[0].stateMachine;
        if (!controller.parameters.Any(p => p.name == "Gait"))
            controller.AddParameter(new AnimatorControllerParameter { name = "Gait", type = AnimatorControllerParameterType.Float, defaultFloat = 1 });
        var timings = new (string Name, float Frames, float Fps)[]
        {
            ("idle1", 45, 30), ("idle2", 100, 30), ("idle3", 60, 30),
            ("run", 18, 30), ("run_2", 18, 30), ("run_3", 18, 30),
            ("die", 10, 20), ("die1", 18, 20), ("die2", 16, 20), ("die3", 16, 20), ("die_crumple", 30, 30),
            ("attack", 59, 25), ("flinch_small", 18, 30), ("flinch_small2", 9, 30),
            ("walk_limp", 22, 30), ("walk2", 35, 30), ("leaderlook", 120, 30),
            ("sleep", 40, 30), ("gotosleep", 300, 30), ("sleeptostand", 23, 30), ("wakefast", 23, 30),
            ("madidle", 30, 30), ("madidle2", 45, 37), ("madidle3", 30, 30), ("inspect", 60, 10), ("eat", 247, 30),
            ("180l", 20, 30), ("180r", 20, 30), ("jumpback", 28, 30), ("whimper", 30, 35), ("jumpwindow", 36, 28)
        };

        foreach (var (name, frames, fps) in timings)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Model + $"houndeye.qc_skeleton_{name}Action.anim");
            Require(clip, $"Missing Houndeye clip {name}.");
            var state = machine.states.Select(child => child.state).FirstOrDefault(value => value.name == name) ?? machine.AddState(name);
            state.motion = clip;
            state.speed = clip.length * fps / frames;
            bool gait = name is "run" or "run_2" or "run_3" or "walk2" or "walk_limp";
            state.speedParameter = "Gait";
            state.speedParameterActive = gait;
            if (name == "idle1") machine.defaultState = state;

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = gait || name is "idle1" or "idle2" or "idle3" or "madidle" or "sleep";
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (gait)
            {
                var binding = AnimationUtility.GetCurveBindings(clip).Single(b =>
                    b.path == "houndeye.qc_skeleton/Bip01" && b.propertyName == "m_LocalPosition.y");
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                var keys = curve.keys;
                float rate = (keys[^1].value - keys[0].value) / (keys[^1].time - keys[0].time);
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].value -= rate * (keys[i].time - keys[0].time);
                    keys[i].inTangent -= rate;
                    keys[i].outTangent -= rate;
                }
                curve.keys = keys;
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
            EditorUtility.SetDirty(state);
        }

        var prefab = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var agent = prefab.GetComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = .304f;
            agent.height = .684f;
            agent.autoTraverseOffMeshLink = false;
            var animator = prefab.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(prefab, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }

        ConfigureRings();
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
    }

    private static void ConfigureRings()
    {
        string path = Model + "Effects/Shockwave.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        Require(importer, "Missing the authored shockwave texture.");
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.wrapModeU = TextureWrapMode.Clamp;
        importer.wrapModeV = TextureWrapMode.Repeat;
        importer.SaveAndReimport();
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/BundledAssets/GPhys/Models/bettergarg/Effects/Gargantua Sprite.shadergraph");
        Require(shader && !ShaderUtil.ShaderHasError(shader), "The shared Gargantua sprite graph failed to compile.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(Effect + ".mat");
        if (!material)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, Effect + ".mat");
        }
        material.shader = shader;
        material.SetTexture("_Sprite", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        material.SetFloat("_ScrollSpeed", 0);
        material.SetColor("_Tint", Color.white);
        EditorUtility.SetDirty(material);

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Effect + ".asset");
        if (!mesh)
        {
            mesh = new Mesh { name = "Retro Houndeye Ring" };
            AssetDatabase.CreateAsset(mesh, Effect + ".asset");
        }
        const int segments = 96;
        var points = new List<Vector3>();
        var uv = new List<Vector2>();
        var colors = new List<Color>();
        var indices = new List<int>();
        for (int i = 0; i <= segments; i++)
        {
            float phase = (float)i / segments;
            float angle = phase * Mathf.PI * 2;
            Vector3 radial = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            points.Add(radial - Vector3.up * .292f);
            points.Add(radial * .993f - Vector3.up * .275f);
            points.Add(radial * .979f - Vector3.up * .09f);
            points.Add(radial * .96f + Vector3.up * .23f);
            float along = phase * 19f;
            uv.Add(new Vector2(0f, along));
            uv.Add(new Vector2(.034f, along));
            uv.Add(new Vector2(.39f, along));
            uv.Add(new Vector2(1f, along));
            colors.Add(new Color(2.6f, 2.6f, 2.6f, 1f));
            colors.Add(new Color(2.5f, 2.5f, 2.5f, 1f));
            colors.Add(new Color(1.1f, 1.1f, 1.1f, .64f));
            colors.Add(new Color(.78f, .78f, .78f, 0f));
            if (i == segments) continue;
            for (int band = 0; band < 3; band++)
            {
                int a = i * 4 + band;
                indices.AddRange(new[] { a, a + 1, a + 4, a + 4, a + 1, a + 5 });
            }
        }
        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetUVs(0, uv);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);

        var root = new GameObject("Retro Houndeye Rings");
        try
        {
            AddRing("Outer Ring", 1);
            AddRing("Inner Ring", .5f);
            PrefabUtility.SaveAsPrefabAsset(root, Effect + ".prefab");
        }
        finally { Object.DestroyImmediate(root); }

        void AddRing(string name, float scale)
        {
            var ring = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(root.transform, false);
            ring.transform.localScale = new Vector3(scale, 1f, scale);
            ring.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = ring.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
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

    private static async void Record()
    {
        string output = Path.GetFullPath(Output);
        try
        {
            var bundle = AssetBundle.LoadFromFile(Path.Combine(output, "gphys"));
            var effect = bundle ? bundle.LoadAsset<GameObject>(Effect + ".prefab") : null;
            Require(effect && bundle.LoadAsset<GameObject>("RetroHoundeye_P"), "The NPC and sonic beams must load from gphys.");
            var beams = effect.GetComponentsInChildren<MeshFilter>();
            var beamMesh = beams[0].sharedMesh;
            Require(beams.Length == 2 && beamMesh.bounds.size.y > .5f && beamMesh.colors32.Any(c => c.a == 0) &&
                beamMesh.colors32.Any(c => c.a == 255), "The shockwave needs two upright beams with transparent upper edges.");
            var beamTexture = (Texture2D)beams[0].GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_Sprite");
            Require(beamTexture && beamTexture.name == "Shockwave" &&
                UnityEngine.Experimental.Rendering.GraphicsFormatUtility.HasAlphaChannel(beamTexture.graphicsFormat),
                "The beam must sample the original shockwave texture with alpha enabled.");
            GPhys.Plugin.Instance.NPCBundle = bundle;
            await CheckMapEyes(bundle, output);
            var listener = new GameObject("Test listener").AddComponent<AudioListener>();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, -.15f, 5);
            floor.transform.localScale = new Vector3(21, .3f, 33);
            floor.GetComponent<Renderer>().material.color = new Color(.20f, .28f, .34f);
            var sun = new GameObject("Test lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(53, -25, 0);
            var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Box, size = Vector3.one, transform = floor.transform.localToWorldMatrix }
            }, new Bounds(Vector3.forward * 5, new Vector3(22, 6, 34)), Vector3.zero, Quaternion.identity);
            var nav = NavMesh.AddNavMeshData(data);
            var hound = GPhys.Plugin.Instance.SpawnRetroHoundeye(Vector3.zero, Quaternion.identity);
            var packmate = GPhys.Plugin.Instance.SpawnRetroHoundeye(new Vector3(-1.4f, 0, 0), Quaternion.identity);
            packmate.gameObject.SetActive(false);
            var dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            dummy.name = "Visible target";
            dummy.transform.localScale = Vector3.one * .7f;
            dummy.transform.position = new Vector3(.4f, .7f, 5.7f);
            dummy.GetComponent<Renderer>().material.color = new Color(.9f, .32f, .09f);
            var victim = dummy.AddComponent<RetroHoundeyeFixtureTarget>();
            victim.maxHealth = 100;
            dummy.SetActive(false);

            Time.captureFramerate = 30;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            AudioListener.volume = .28f;
            using var wav = new CaptureAudio(Path.Combine(output, "listener.wav"));
            await Awaitable.NextFrameAsync();
            var animator = hound.GetComponentInChildren<Animator>();
            Require(animator.runtimeAnimatorController.animationClips.Count(clip => clip.isLooping &&
                (clip.name.Contains("_walk") || clip.name.Contains("_run"))) == 5, "Five gait loops were expected.");
            var agent = hound.GetComponent<NavMeshAgent>();
            agent.enabled = true;
            agent.Warp(Vector3.zero);
            agent.speed = RetroHoundeye.WalkSpeed;
            Require(agent.SetDestination(Vector3.forward * 2), "The walk path was unavailable.");

            var think = typeof(RetroHoundeye).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            var blast = typeof(RetroHoundeye).GetMethod("SonicAttack", BindingFlags.Instance | BindingFlags.NonPublic);
            var states = new HashSet<string>();
            float solo = 0;
            bool sawRings = false;
            for (int i = 0; i < 265; i++)
            {
                if (i == 40) dummy.SetActive(true);
                if (i >= 40 && i % 3 == 0)
                {
                    if (hound.canThink) think.Invoke(hound, null);
                    if (packmate.gameObject.activeSelf && packmate.canThink) think.Invoke(packmate, null);
                }
                if (i >= 40 && i < 155 && solo == 0 && victim.CurrentHealth < 100)
                {
                    solo = 100 - victim.CurrentHealth;
                    float expected = RetroHoundeye.BlastDamage * (1 - Vector3.Distance(hound.transform.position, victim.WorldSpaceCenter()) / RetroHoundeye.BlastRadius);
                    Require(Mathf.Abs(solo - expected) < .05f, $"Solo damage was {solo}, expected {expected}.");
                    RequireBeamColor(new Color32(188, 220, 255, 255));
                }
                if (i == 154)
                {
                    Require(solo > 0, "The Houndeye never reached and hit its target.");
                    Require(sawRings, "The timed blast never displayed its rings.");
                    dummy.SetActive(false);
                    hound.HandleForceChangeState("Sleep");
                    packmate.transform.position = hound.transform.position + Vector3.left * 1.3f;
                    packmate.gameObject.SetActive(true);
                }
                if (i == 175)
                {
                    dummy.transform.position = hound.transform.position + new Vector3(.25f, .7f, 2.25f);
                    dummy.SetActive(true);
                    Physics.SyncTransforms();
                    float before = victim.CurrentHealth;
                    float friend = packmate.CurrentHealth;
                    blast.Invoke(hound, null);
                    float expected = 2.1f * RetroHoundeye.BlastDamage *
                        (1 - Vector3.Distance(hound.transform.position, victim.WorldSpaceCenter()) / RetroHoundeye.BlastRadius);
                    Require(Mathf.Abs(before - victim.CurrentHealth - expected) < .05f, $"Pack damage was {before - victim.CurrentHealth}, expected {expected}.");
                    Require(packmate.CurrentHealth == friend, "The blast damaged a fellow Houndeye.");
                    RequireBeamColor(new Color32(101, 133, 221, 255));
                }
                if (i == 186)
                {
                    var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.transform.position = hound.transform.position + new Vector3(0, .7f, 1.3f);
                    wall.transform.localScale = new Vector3(2f, 1.4f, .22f);
                    var player = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    player.transform.position = dummy.transform.position + Vector3.right * .5f;
                    player.transform.localScale = Vector3.one * .35f;
                    GTHealth.Instance = player.AddComponent<GTHealth>();
                    GorillaLocomotion.GTPlayer.Instance.headCollider = player.GetComponent<Collider>();
                    Physics.SyncTransforms();
                    float before = victim.CurrentHealth;
                    float playerHealth = GTHealth.Instance.currentHealth;
                    blast.Invoke(hound, null);
                    float expected = 2.1f * RetroHoundeye.BlastDamage * .5f *
                        (1 - Vector3.Distance(hound.transform.position, player.transform.position) / RetroHoundeye.BlastRadius);
                    Require(victim.CurrentHealth == before, "The blast injured an NPC through a wall.");
                    Require(Mathf.Abs(playerHealth - GTHealth.Instance.currentHealth - expected) < .05f, "The shielded player did not take half damage.");
                    Object.Destroy(wall);
                    Object.Destroy(player);
                    GorillaLocomotion.GTPlayer.Instance.headCollider = null;
                }
                if (i == 248)
                {
                    Require(states.Contains("Wake"), "The approaching target did not wake the sleeping Houndeye.");
                    hound.TakeDamage(100f, GTHealth.DamageType.Slash);
                }

                states.Add(hound.GetCurrentState());
                sawRings |= GameObject.Find("Retro Houndeye Rings(Clone)") != null;
                var focus = hound.transform.position + new Vector3(-.35f, .42f, .65f);
                var view = focus + new Vector3(1.65f, 1.05f, 2.15f);
                var rotation = Quaternion.LookRotation(focus - view);
                listener.transform.SetPositionAndRotation(view, rotation);
                frames.Capture(view, rotation);
                wav.Capture();
                await Awaitable.NextFrameAsync();
            }
            Require(states.IsSupersetOf(new[] { "Walk", "Run", "Charge", "Recover", "Sleep", "Wake", "Dead" }),
                $"Missing behaviors. Saw {string.Join(", ", states)}.");
            Require(wav.HasSound, "The video captured no Houndeye audio.");
            nav.Remove();
            Object.Destroy(data);
            wav.Dispose();
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            Debug.Log($"Retro Houndeye verified: {string.Join(", ", states)}, solo damage {solo:F2}.");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), failure.ToString());
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static async Awaitable CheckMapEyes(AssetBundle bundle, string output)
    {
        var shader = bundle.LoadAsset<Shader>(GoldSrcGeometry.GraphPath);
        Require(shader && shader.isSupported, "The bundled GoldSrc map shader was unavailable.");
        typeof(GoldSrcGeometry).GetField("mapShader", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, shader);
        GoldSrcGeometry.SkyBrushShader = bundle.LoadAsset<Shader>(GoldSrcGeometry.SkyBrushPath);
        var install = SteamGoldSrcMaps.Discover();
        string file = install.Maps.First(path => Path.GetFileNameWithoutExtension(path) == "c2a4f" && install.Collection(path) == "Half-Life");
        var room = new GoldSrcRoom(file, install);
        var scene = await room.LoadFixture(null);
        try
        {
            var hounds = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RetroHoundeye>()).ToArray();
            Require(hounds.Length >= 2, "c2a4f did not spawn its Retro Houndeyes.");
            await Awaitable.NextFrameAsync();
            foreach (var houndeye in hounds) houndeye.disableThinking = true;

            var hound = hounds[0];
            var renderer = EyeRenderer(hound, out int slot);
            var other = EyeRenderer(hounds[1], out int otherSlot);
            for (int attempt = 0; attempt < 60 && renderer.lightProbeUsage != LightProbeUsage.CustomProvided; attempt++)
                await Awaitable.WaitForSecondsAsync(.025f);
            Require(renderer.lightProbeUsage == LightProbeUsage.CustomProvided, "The map did not provide probes to the Houndeye.");
            var blocks = new MaterialPropertyBlock();
            int sh = Shader.PropertyToID("unity_SHAr");
            int eye = Shader.PropertyToID("_Base_Texture");
            renderer.GetPropertyBlock(blocks);
            Vector4 light = blocks.GetVector(sh);
            Require(light != Vector4.zero, "The map assigned an empty light probe.");

            var setEye = typeof(RetroHoundeye).GetMethod("SetEye", BindingFlags.Instance | BindingFlags.NonPublic);
            setEye.Invoke(hounds[1], new object[] { 0 });
            var originalOtherTexture = other.sharedMaterials[otherSlot].GetTexture(eye);
            Vector3 focus = hound.EyePosition() + hound.transform.forward * .21f;
            Vector3 view = FindEyeView(hound, focus);
            Quaternion rotation = Quaternion.LookRotation(focus - view);
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "map-eye-frames"));
            var names = new[] { "eye", "eye1", "eye2", "eye" };
            var actual = new List<string>();
            for (int i = 0; i < names.Length; i++)
            {
                setEye.Invoke(hound, new object[] { i % 3 });
                await Awaitable.NextFrameAsync();
                frames.Capture(view, rotation);

                renderer.GetPropertyBlock(blocks, slot);
                bool indexedOverride = !blocks.isEmpty;
                var texture = renderer.sharedMaterials[slot].GetTexture(eye);
                actual.Add(indexedOverride ? "indexed override" : texture ? texture.name : "(none)");
                renderer.GetPropertyBlock(blocks);
                Require(blocks.GetVector(sh) == light && renderer.lightProbeUsage == LightProbeUsage.CustomProvided,
                    "Cycling the eye texture changed the map light probe.");
                Require(other.sharedMaterials[otherSlot].GetTexture(eye) == originalOtherTexture,
                    "Cycling the eye texture changed another Houndeye.");
            }
            Require(actual.SequenceEqual(names), $"The map eye frames were {string.Join(", ", actual)}.");
            Debug.Log("c2a4f Retro Houndeye eyes retained their map probe across open, closing, closed, and reopened frames.");
        }
        finally { await room.UnloadFixture(scene); }
    }

    private static SkinnedMeshRenderer EyeRenderer(RetroHoundeye hound, out int slot)
    {
        foreach (var renderer in hound.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] && materials[i].name.StartsWith("eye.bmp", StringComparison.Ordinal))
                {
                    slot = i;
                    return renderer;
                }
        }
        throw new InvalidOperationException("Could not find the Houndeye eye material.");
    }

    private static Vector3 FindEyeView(RetroHoundeye hound, Vector3 focus)
    {
        var offset = hound.transform.forward * 1.03f + Vector3.up * .13f;
        foreach (float angle in new[] { 0f, 20f, -20f, 40f, -40f })
        {
            var candidate = focus + Quaternion.AngleAxis(angle, Vector3.up) * offset;
            if (Physics.CheckSphere(candidate, .1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Linecast(candidate, focus, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                hit.transform.IsChildOf(hound.transform)) return candidate;
        }
        return focus + offset * .5f;
    }

    private static void RequireBeamColor(Color expected)
    {
        var wave = GameObject.Find("Retro Houndeye Rings(Clone)");
        Require(wave, "The sonic attack did not spawn a beam.");
        var properties = new MaterialPropertyBlock();
        wave.GetComponentInChildren<MeshRenderer>().GetPropertyBlock(properties);
        var actual = properties.GetColor("_Tint");
        Require(Mathf.Abs(actual.r - expected.r) < .005f && Mathf.Abs(actual.g - expected.g) < .005f &&
            Mathf.Abs(actual.b - expected.b) < .005f, $"Expected the stock beam color {expected}, got {actual}.");
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }

    internal sealed class CaptureAudio : IDisposable
    {
        private readonly BinaryWriter file;
        private readonly int sampleRate;
        private bool disposed;
        internal bool HasSound { get; private set; }

        internal CaptureAudio(string path)
        {
            sampleRate = AudioSettings.outputSampleRate;
            Require(AudioSettings.speakerMode == AudioSpeakerMode.Stereo && AudioRenderer.Start(), "Stereo capture could not start.");
            file = new BinaryWriter(File.Create(path));
            file.Write(new byte[44]);
        }

        internal void Capture()
        {
            using var buffer = new NativeArray<float>(2 * AudioRenderer.GetSampleCountForCaptureFrame(), Allocator.Temp);
            Require(AudioRenderer.Render(buffer), "Unity could not render audio for this frame.");
            foreach (float sample in buffer)
            {
                HasSound |= Mathf.Abs(sample) > .001f;
                file.Write((short)(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            AudioRenderer.Stop();
            file.Flush();
            int size = checked((int)file.BaseStream.Length);
            file.Seek(0, SeekOrigin.Begin);
            file.Write(0x46464952);
            file.Write(size - 8);
            file.Write(0x45564157);
            file.Write(0x20746d66);
            file.Write(16);
            file.Write((short)1);
            file.Write((short)2);
            file.Write(sampleRate);
            file.Write(sampleRate * 4);
            file.Write((short)4);
            file.Write((short)16);
            file.Write(0x61746164);
            file.Write(size - 44);
            file.Dispose();
        }
    }
}

public sealed class RetroHoundeyeFixtureTarget : GNPC
{
    public override Vector3 WorldSpaceCenter() => transform.position;
}

