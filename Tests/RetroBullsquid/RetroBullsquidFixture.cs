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
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class RetroBullsquidFixture
{
    private const string Model = "Assets/BundledAssets/GPhys/Models/retrosquid/";
    private const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/RetroBullsquid_P.prefab";
    private const string Key = "GPhys.TestRetroBullsquid";

    public static void Begin()
    {
        ConfigureAssets();
        BuildFixtureBundle("RetroBullsquidOutput");
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private const string Effects = Model + "Effects/";
    private const string GargSprite = "Assets/BundledAssets/GPhys/Models/bettergarg/Effects/Gargantua Sprite.shadergraph";

    internal static void BuildFixtureBundle(string folder)
    {
        ConfigureEffects();
        GoldSrcStereoRegression.ConfigureLoader();
        string output = Path.GetFullPath(folder);
        Directory.CreateDirectory(output);
        const string root = "Assets/BundledAssets/GPhys";
        var assets = AssetDatabase.FindAssets("", new[] { root })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => !AssetDatabase.IsValidFolder(path) && AssetDatabase.GetImplicitAssetBundleName(path) == "gphys")
            .Distinct().ToArray();
        foreach (string path in new[] { Prefab, root + "/Prefabs/RetroHeadcrab_P.prefab", GargSprite,
            Effects + "Retro Bullsquid Projectile.prefab", Effects + "Retro Bullsquid Spray.prefab", Effects + "Retro Bullsquid Splat.mat" })
            Require(assets.Contains(path), $"{path} is missing its gphys bundle assignment.");
        var manifest = BuildPipeline.BuildAssetBundles(output, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }), "The fixture must package a single gphys bundle.");
    }

    private static void ConfigureEffects()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(GargSprite);
        Require(shader && !ShaderUtil.ShaderHasError(shader), "Gargantua's sprite graph was unavailable.");
        var projectile = MakeMaterial("Retro Bullsquid Projectile", Effects + "RetroBigSpit.png");
        var spray = MakeMaterial("Retro Bullsquid Spray", Effects + "RetroTinySpit.png");
        MakeMaterial("Retro Bullsquid Splat", "Assets/BundledAssets/GPhys/Icons/sprites/bigspit.png");
        SaveParticlePrefab("Retro Bullsquid Projectile", projectile, true);
        SaveParticlePrefab("Retro Bullsquid Spray", spray, false);
        AssetDatabase.SaveAssets();

        Material MakeMaterial(string name, string texturePath)
        {
            string path = Effects + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            Require(texture, $"Missing sprite texture {texturePath}.");
            material.SetTexture("_Sprite", texture);
            material.SetFloat("_ScrollSpeed", 0f);
            material.SetColor("_Tint", Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }

        static void SaveParticlePrefab(string name, Material material, bool projectile)
        {
            string path = Effects + name + ".prefab";
            bool existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var root = existing ? PrefabUtility.LoadPrefabContents(path) : new GameObject(name);
            try
            {
                var system = root.GetComponent<ParticleSystem>();
                if (!system) system = root.AddComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main;
                main.playOnAwake = false;
                main.startLifetime = projectile ? 4f : .4f;
                main.startSpeed = 0f;
                main.startSize = projectile ? .304f : .152f;
                main.maxParticles = projectile ? 1 : 15;
                main.gravityModifier = projectile ? 0f : .28f;
                main.simulationSpace = projectile ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
                var emission = system.emission;
                emission.enabled = false;
                var shape = system.shape;
                shape.enabled = false;
                var sheet = system.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = 4;
                sheet.numTilesY = 1;
                sheet.timeMode = ParticleSystemAnimationTimeMode.FPS;
                sheet.fps = 10f;
                var renderer = root.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.alignment = ParticleSystemRenderSpace.View;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                if (existing) PrefabUtility.UnloadPrefabContents(root);
                else Object.DestroyImmediate(root);
            }
        }
    }

    private static void ConfigureAssets()
    {
        foreach (string sprite in new[] { "RetroBigSpit", "RetroTinySpit" })
        {
            var texture = (TextureImporter)AssetImporter.GetAtPath(Model + "Effects/" + sprite + ".png");
            texture.mipmapEnabled = false;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.SaveAndReimport();
        }
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Model + "retsquid.controller");
        var machine = controller.layers[0].stateMachine;
        var timings = new Dictionary<string, float>
        {
            ["walk"] = 149f/30, ["run"] = 36f/30, ["range"] = 41f/30, ["bite"] = 28f/30, ["whip"] = 54f/30,
            ["seecrab"] = 100f/30, ["eat"] = 100f/30, ["sniff"] = 56f/15, ["flinchs"] = 7f/30,
            ["flinchb"] = 16f/30, ["idle"] = 150f/30, ["die"] = 10f/15, ["die1"] = 75f/20,
            ["suprisedhop"] = 40f/42
        };
        foreach (var file in Directory.GetFiles(Model, "*Action.anim"))
        {
            string name = Path.GetFileNameWithoutExtension(file).Substring("bullsquid.qc_skeleton_".Length);
            name = name.Substring(0, name.Length - "Action".Length);
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file.Replace('\\', '/'));
            Require(clip, $"Missing animation {name}.");
            var state = machine.states.Select(e => e.state).FirstOrDefault(e => e.name == name) ?? machine.AddState(name);
            state.motion = clip;
            state.speed = timings.TryGetValue(name, out float duration) ? clip.length / duration : 1f;
            if (name == "idle") machine.defaultState = state;
            if (name is "walk" or "run" or "idle" or "draggruntidle" or "squidfallidle")
            {
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
            }

            if (name is "walk" or "run")
            {
                var binding = AnimationUtility.GetCurveBindings(clip).Single(b =>
                    b.path == "bullsquid.qc_skeleton/Bip01" && b.propertyName == "m_LocalPosition.y");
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

        var root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var agent = root.GetComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = .28f;
            agent.height = 1.216f;
            agent.stoppingDistance = 1f;
            var animator = root.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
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
        string output = Path.GetFullPath("RetroBullsquidOutput");
        try
        {
            var bundle = AssetBundle.LoadFromFile(Path.Combine(output, "gphys"));
            Require(bundle && bundle.LoadAsset<GameObject>("RetroHeadcrab_P") && bundle.LoadAsset<Texture2D>("RetroBigSpit"),
                "The packed sprite shader or atlas could not load.");
            GPhys.Plugin.Instance.NPCBundle = bundle;
            await CheckMapScripts(bundle);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, -.15f, 4);
            floor.transform.localScale = new Vector3(12, .3f, 24);
            floor.GetComponent<Renderer>().material.color = new Color(.33f, .4f, .45f);
            var sun = new GameObject("Test lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(53, -25, 0);
            var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Box, size = Vector3.one, transform = floor.transform.localToWorldMatrix }
            }, new Bounds(Vector3.forward * 4, new Vector3(14, 6, 26)), Vector3.zero, Quaternion.identity);
            var nav = NavMesh.AddNavMeshData(data);
            var squid = Object.Instantiate(bundle.LoadAsset<GameObject>("RetroBullsquid_P")).AddComponent<RetroBullsquid>();
            var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            target.transform.position = Vector3.forward * 6f + Vector3.up;
            var victim = target.AddComponent<RetroBullsquidTarget>();
            victim.maxHealth = 65;
            target.SetActive(false);
            new GameObject("Test listener").AddComponent<AudioListener>();
            Time.captureFramerate = 30;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            await Awaitable.NextFrameAsync();
            VerifyEyeLighting(squid);
            var animator = squid.GetComponentInChildren<Animator>();
            Require(animator.runtimeAnimatorController.animationClips.Count(clip => clip.isLooping &&
                (clip.name.Contains("_walk") || clip.name.Contains("_run"))) == 2, "The gait clips were not packaged as loops.");
            var agent = squid.GetComponent<NavMeshAgent>();
            agent.enabled = true;
            agent.Warp(Vector3.zero);
            agent.speed = RetroBullsquid.WalkSpeed;
            Require(agent.SetDestination(Vector3.forward * 2), "The walking route was unavailable.");
            var think = typeof(RetroBullsquid).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            var states = new HashSet<string>();
            int firstHitAt = -1;
            bool closed = false;
            for (int i = 0; i < 230; i++)
            {
                if (i == 32) { agent.speed = RetroBullsquid.RunSpeed; agent.SetDestination(Vector3.forward * 2.6f); }
                if (i == 58) target.SetActive(true);
                if (i >= 58 && i % 3 == 0 && squid.canThink) think.Invoke(squid, null);
                if (firstHitAt < 0 && victim.CurrentHealth == 55f) firstHitAt = i;
                if (!closed && firstHitAt >= 0 && i >= firstHitAt + 10)
                {
                    closed = true;
                    target.transform.position = squid.transform.position + squid.transform.forward * 1.35f + Vector3.up;
                    Physics.SyncTransforms();
                }
                if (i == 199)
                {
                    Require(firstHitAt >= 0 && victim.IsDead, $"Expected spit then bite and tail whip. Health {victim.CurrentHealth}, states {string.Join(", ", states)}.");
                    squid.TakeDamage(5f, GTHealth.DamageType.Slash);
                }
                if (i == 215) squid.TakeDamage(100f, GTHealth.DamageType.Slash);
                states.Add(squid.GetCurrentState());
                var focus = squid.transform.position + Vector3.up * .55f + squid.transform.forward * .45f;
                var view = focus + new Vector3(2.3f, 1.45f, 1.3f);
                frames.Capture(view, Quaternion.LookRotation(focus - view));
                await Awaitable.NextFrameAsync();
            }
            Require(states.IsSupersetOf(new[] { "Walk", "Run", "Spit", "Bite", "TailWhip", "Dead" }), string.Join(", ", states));
            nav.Remove();
            Object.Destroy(data);
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), failure.ToString());
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static async Awaitable CheckMapScripts(AssetBundle bundle)
    {
        var shader = bundle.LoadAsset<Shader>(GoldSrcGeometry.GraphPath);
        Require(shader && shader.isSupported, "The GoldSrc map shader was unavailable.");
        typeof(GoldSrcGeometry).GetField("mapShader", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, shader);
        GoldSrcGeometry.SkyBrushShader = bundle.LoadAsset<Shader>(GoldSrcGeometry.SkyBrushPath);
        var install = SteamGoldSrcMaps.Discover();
        string file = install.Maps.First(path => Path.GetFileNameWithoutExtension(path) == "c2a1b" && install.Collection(path) == "Half-Life");
        var room = new GoldSrcRoom(file, install);
        var scene = await room.LoadFixture(null);
        try
        {
            var io = scene.GetRootGameObjects().Select(root => root.GetComponent<GoldSrcEntityIO>()).First(value => value);
            var squid = io.Find("scarey").BoundNpc as RetroBullsquid;
            Require(squid && squid.IsMapPrisoner, "The authored Bullsquid did not spawn a Retro Bullsquid with its prisoner flag.");
            var animator = squid.GetComponentInChildren<Animator>();
            foreach (string clip in new[] { "draggruntidle", "draggrunt", "scare" })
            {
                var sequence = GoldSrcNpcScripts.FindClip(squid, animator, clip);
                Require(sequence && sequence.name.EndsWith($"_{clip}Action", StringComparison.Ordinal), $"Missing exact retro sequence {clip}.");
            }
            for (int frame = 0; frame < 90 && !squid.disableThinking; frame++)
                await Awaitable.WaitForSecondsAsync(.02f);
            Require(squid.disableThinking, "The authored drag sequence did not take control.");
            io.Send("scarey", GoldSrcUse.Toggle, io.gameObject);
            Require(squid.MapAIEnabled && squid.disableThinking, "A map output interrupted the authored sequence.");
            io.Send("drag", GoldSrcUse.Off, io.gameObject);
            Require(!squid.disableThinking, "Cancelling the sequence failed to return control to the Retro Bullsquid.");

            var listener = new GameObject("Map speech fixture listener").AddComponent<AudioListener>();
            var speaker = new GameObject("Map speech fixture speaker");
            listener.transform.position = speaker.transform.position;
            var npc = speaker.AddComponent<GNPC>();
            var normalVoice = speaker.AddComponent<AudioSource>();
            var jaw = new GameObject("Speech fixture jaw").transform;
            jaw.SetParent(speaker.transform, false);
            var talk = speaker.AddComponent<TalkMonster>();
            talk.jawBone = jaw;
            talk.audioSource = normalVoice;
            talk.InitAnimatedJaw(Vector3.right);
            var npcActor = speaker.AddComponent<GoldSrcActor>();
            npcActor.Configure(io, new MapEntity { ["classname"] = "monster_scientist", ["targetname"] = "speech_fixture" });
            npcActor.BindNpc(npc);
            var sentence = new GameObject("Map speech fixture sentence").AddComponent<GoldSrcActor>();
            sentence.Configure(io, new MapEntity { ["classname"] = "scripted_sentence", ["targetname"] = "run_speech_fixture",
                ["entity"] = "speech_fixture", ["sentence"] = "!HG_GREN0", ["attenuation"] = "3" });

            var busy = AudioClip.Create("AI voice", 48000, 1, 48000, false);
            normalVoice.clip = busy;
            normalVoice.loop = true;
            normalVoice.Play();
            io.Send("run_speech_fixture", GoldSrcUse.On, io.gameObject);
            for (int frame = 0; frame < 100 && !talk.HasScriptedVoice; frame++)
                await Awaitable.WaitForSecondsAsync(.02f);
            Require(talk.HasScriptedVoice && !normalVoice.isPlaying, "Map dialogue did not take priority over an AI voice.");
            var rest = jaw.localRotation;
            bool mouthMoved = false;
            for (int frame = 0; frame < 100 && !mouthMoved && talk.HasScriptedVoice; frame++)
            {
                await Awaitable.WaitForSecondsAsync(.02f);
                talk.RestoreAnimatedJaw();
                talk.ApplyAnimatedJaw();
                mouthMoved = Quaternion.Angle(jaw.localRotation, rest) > .1f;
            }
            Require(mouthMoved, "The map line did not animate the jaw.");
            io.Send("run_speech_fixture", GoldSrcUse.Off, io.gameObject);
            Require(!talk.HasScriptedVoice, "Cancelling a map line did not release the speech gate.");
            Object.Destroy(busy);
            Object.Destroy(listener.gameObject);
            Debug.Log("c2a1b used and released its Retro Bullsquid script. GoldSrc I/O preempted the AI voice and drove the jaw.");
        }
        finally { await room.UnloadFixture(scene); }
    }

    private static void VerifyEyeLighting(RetroBullsquid squid)
    {
        const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Instance;
        var type = typeof(RetroBullsquid);
        var renderer = (Renderer)type.GetField("eyeRenderer", fields).GetValue(squid);
        int slot = (int)type.GetField("eyeMaterial", fields).GetValue(squid);
        var nextBlink = type.GetField("nextBlink", fields);
        var blink = type.GetMethod("Blink", fields);
        Require(renderer && renderer.sharedMaterials[slot].name == "eye.bmp", "Missing the open eye material.");
        var probe = new MaterialPropertyBlock();
        int probeKey = Shader.PropertyToID("unity_SHAr");
        for (int i = 0; i < 2; i++)
        {
            var coefficient = new Vector4(.1f, .2f, .3f, .4f + i);
            probe.SetVector(probeKey, coefficient);
            renderer.SetPropertyBlock(probe);
            nextBlink.SetValue(squid, 0f);
            blink.Invoke(squid, null);
            renderer.GetPropertyBlock(probe);
            Require(probe.GetVector(probeKey) == coefficient, "Blink overwrote the current GoldSrc probe.");
            renderer.GetPropertyBlock(probe, slot);
            Require(probe.isEmpty && renderer.sharedMaterials[slot].name == (i == 0 ? "eye2" : "eye.bmp"),
                "Blink failed to swap the eye or masked its renderer-wide lighting.");
            probe.Clear();
        }
        renderer.SetPropertyBlock(null);
        Debug.Log("Retro Bullsquid verified: both eye materials preserve updated GoldSrc probe coefficients.");
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}

public sealed class RetroBullsquidTarget : GNPC
{
    public override Vector3 WorldSpaceCenter() => transform.position;
}

