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
using System.Collections.Generic;
using Object = UnityEngine.Object;

public static class RetroISlaveFixture
{
    private const string Root = "Assets/BundledAssets/GPhys/";
    private const string Model = Root + "Models/retroslave/";
    private const string Prefab = Root + "Prefabs/RetroASlave_P.prefab";
    private const string Output = "RetroISlaveOutput";

    public static void Begin()
    {
        string path = Model + "retroslave.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
            ?? AnimatorController.CreateAnimatorControllerAtPath(path);
        var machine = controller.layers[0].stateMachine;
        if (!controller.parameters.Any(parameter => parameter.name == "Gait"))
            controller.AddParameter(new AnimatorControllerParameter { name = "Gait", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        foreach (var (name, duration, loops) in new[]
        {
            ("idle1", 32f / 15f, true),
            ("idle2", 32f / 15f, true),
            ("idle3", 19f / 15f, true),
            ("crouch", 24f / 15f, false),
            ("walk1", 33f / 15f, true),
            ("walk2", 33f / 15f, true),
            ("run1", 25f / 25f, true),
            ("right", 19f / 15f, false),
            ("left", 14f / 15f, false),
            ("jump", 44f / 15f, false),
            ("stairsup", 25f / 15f, true),
            ("attack1", 32f / 22f, false),
            ("zapattack1", 34f / 15f, false),
            ("flinch2", 7f / 15f, false),
            ("laflinch", 10f / 15f, false),
            ("raflinch", 10f / 15f, false),
            ("llflinch", 10f / 15f, false),
            ("rlflinch", 10f / 15f, false),
            ("dieheadshot", 39f / 20f, false),
            ("diesimple", 19f / 20f, false),
            ("diebackward", 34f / 20f, false),
            ("dieforward", 29f / 40f, false),
            ("collar1", 59f / 18f, false),
            ("collar2", 29f / 18f, false),
            ("pushup", 49f / 20f, false),
            ("grab", 64f / 20f, false),
            ("updown", 49f / 20f, false),
            ("downup", 64f / 20f, false),
            ("jibber", 59f / 30f, true),
            ("jabber", 59f / 30f, true),
        })
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Model + $"islave.qc_skeleton_{name}Action.anim");
            Require(clip, $"Missing clip {name}.");
            var state = machine.states.Select(x => x.state).FirstOrDefault(x => x.name == name) ?? machine.AddState(name);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loops;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (name is "walk1" or "walk2" or "run1" or "stairsup")
            {
                state.speedParameter = "Gait";
                state.speedParameterActive = true;
                foreach (var binding in AnimationUtility.GetCurveBindings(clip).Where(binding =>
                    binding.path == "islave.qc_skeleton/Bip01" && (binding.propertyName == "m_LocalPosition.y" ||
                    name == "stairsup" && binding.propertyName == "m_LocalPosition.z")))
                {
                    var curve = AnimationUtility.GetEditorCurve(clip, binding);
                    var keys = curve.keys;
                    float speed = (keys[^1].value - keys[0].value) / (keys[^1].time - keys[0].time);
                    for (int i = 0; i < keys.Length; i++)
                    {
                        keys[i].value -= speed * (keys[i].time - keys[0].time);
                        keys[i].inTangent -= speed;
                        keys[i].outTangent -= speed;
                    }
                    curve.keys = keys;
                    AnimationUtility.SetEditorCurve(clip, binding, curve);
                }
            }
            state.motion = clip;
            state.speed = clip.length / duration;
            if (name == "idle1") machine.defaultState = state;
            EditorUtility.SetDirty(state);
        }
        var root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var model = root.GetComponentsInChildren<Transform>().First(t => t.Find("islave.qc_skeleton"));
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var agent = root.GetComponent<NavMeshAgent>();
            if (!agent) agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = .29f;
            agent.height = 1.368f;
            agent.stoppingDistance = .93f;
            var audio = root.GetComponent<AudioSource>();
            audio.spatialBlend = 1;
            audio.playOnAwake = false;
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        BuildBeams();
        RetroBullsquidFixture.BuildFixtureBundle(Output);
        SessionState.SetBool(Output, true);
        EditorApplication.EnterPlaymode();
    }

    private static void BuildBeams()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "Models/bettergarg/Effects/Gargantua Sprite.shadergraph");
        string texturePath = Model + "Lightning.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.wrapModeU = TextureWrapMode.Repeat;
        importer.wrapModeV = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        Require(shader && texture && !ShaderUtil.ShaderHasError(shader), "Missing lightning texture or shared graph.");
        string path = Model + "Retro ISlave Lightning.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
        material.SetTexture("_Sprite", texture);
        material.SetColor("_Tint", new Color(2f, 2f, 2f, 1f));
        material.SetFloat("_ScrollSpeed", 2.8f);
        EditorUtility.SetDirty(material);
        var effect = new GameObject("Retro ISlave Beams");
        try
        {
            for (int i = 0; i < 2; i++)
            {
                var child = new GameObject(i == 0 ? "Left" : "Right");
                child.transform.SetParent(effect.transform, false);
                var line = child.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.positionCount = 2;
                line.useWorldSpace = true;
                line.textureMode = LineTextureMode.Tile;
                line.widthMultiplier = .042f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                line.receiveShadows = false;
            }
            PrefabUtility.SaveAsPrefabAsset(effect, Model + "Retro ISlave Beams.prefab");
        }
        finally { Object.DestroyImmediate(effect); }
        AssetDatabase.SaveAssets();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Output, false)) return;
            SessionState.SetBool(Output, false);
            Verify();
        };
    }

    private static async void Verify()
    {
        string output = Path.GetFullPath(Output);
        try
        {
            var bundle = AssetBundle.LoadFromFile(Path.Combine(output, "gphys"));
            Require(bundle && bundle.LoadAsset<GameObject>("RetroASlave_P"), "Retro Barnacle must load from gphys.");
            GPhys.Plugin.Instance.NPCBundle = bundle;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, -.12f, 5);
            floor.transform.localScale = new Vector3(14, .24f, 24);
            floor.GetComponent<Renderer>().material.color = new Color(.28f, .34f, .39f);
            var nav = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Box, size = Vector3.one, transform = floor.transform.localToWorldMatrix }
            }, new Bounds(Vector3.forward * 5f, new Vector3(16, 6, 26)), Vector3.zero, Quaternion.identity));
            var sun = new GameObject("Fixture lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2f;
            sun.transform.rotation = Quaternion.Euler(36, -32, 0);
            var listener = new GameObject("Fixture listener").AddComponent<AudioListener>();
            var slave = GPhys.Plugin.Instance.SpawnRetroISlave(Vector3.zero, Quaternion.identity);
            var actor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            actor.transform.position = new Vector3(0, .75f, 5.5f);
            actor.transform.localScale = Vector3.one * .7f;
            actor.GetComponent<Renderer>().material.color = new Color(.52f, .30f, .15f);
            var target = actor.AddComponent<RetroISlaveTarget>();
            actor.SetActive(false);
            var think = typeof(RetroISlave).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            Time.captureFramerate = 30;
            AudioListener.volume = .35f;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            using var audio = new RetroHoundeyeFixture.CaptureAudio(Path.Combine(output, "listener.wav"));
            await Awaitable.NextFrameAsync();
            var animator = slave.GetComponentInChildren<Animator>();
            foreach (var material in slave.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(renderer => renderer.sharedMaterials))
                Require(material && material.shader && material.shader.isSupported && material.shader.name != "Hidden/InternalErrorShader",
                    $"Missing a packaged shader on {material?.name}.");
            Require(animator.runtimeAnimatorController.animationClips.Length == 30 &&
                animator.GetComponentsInChildren<Transform>().Count(t => t.name is "Bip01 L Hand" or "Bip01 R Hand") == 2,
                "The packaged controller or hand bindings are incomplete.");
            foreach (string scripted in new[] { "walk", "run", "grab", "pushup", "updown", "downup", "jibber", "jabber" })
                Require(GoldSrcNpcScripts.FindClip(slave, animator, scripted), $"GoldSrc could not resolve the {scripted} sequence.");
            var agent = slave.GetComponent<NavMeshAgent>();
            agent.enabled = true;
            agent.Warp(Vector3.zero);
            agent.speed = RetroISlave.WalkSpeed;
            agent.SetDestination(Vector3.forward * 3f);
            var states = new HashSet<string>();
            int zapStart = -1, zapHit = -1, clawStart = -1;
            bool beams = false;
            var updateBeam = typeof(Beam).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            float before = slave.CurrentHealth;
            slave.TakeDamage(12f, GTHealth.DamageType.Shock);
            Require(slave.CurrentHealth == before, "Shock damage reached the ISlave.");
            for (int i = 0; i < 290; i++)
            {
                if (i == 28) { agent.speed = RetroISlave.RunSpeed; agent.SetDestination(Vector3.forward * 2f); }
                if (i == 58) { actor.SetActive(true); Physics.SyncTransforms(); }
                if (i >= 60 && i < 208 && i % 3 == 0) think.Invoke(slave, null);
                var state = slave.GetCurrentState();
                states.Add(state);
                if (zapStart < 0 && state == "Charge") zapStart = i;
                var effect = GameObject.Find("Retro ISlave Beams(Clone)");
                if (effect)
                {
                    var bolts = effect.GetComponentsInChildren<Beam>();
                    Require(bolts.Length == 2, "Expected one shared Beam component per hand.");
                    foreach (var bolt in bolts)
                    {
                        updateBeam.Invoke(bolt, null);
                        var info = bolt.beamInfo;
                        var line = bolt.GetComponent<LineRenderer>();
                        Require(info.m_nType == Beam.BeamInfo_t.BeamType.TE_BEAMENTPOINT && info.m_pStartEnt &&
                            (line.GetPosition(0) - info.m_pStartEnt.position).sqrMagnitude < .00001f &&
                            (line.GetPosition(1) - info.m_vecEnd).sqrMagnitude < .00001f,
                            "Lightning must follow the animated hand and end at the traced world point.");
                    }
                    beams = true;
                }
                if (zapHit < 0 && zapStart >= 0 && target.CurrentHealth < 100)
                {
                    zapHit = i;
                    Require(Math.Abs(zapHit - zapStart - 48) <= 1 && target.CurrentHealth == 80f,
                        $"The two beams hit on frame {zapHit - zapStart} and left {target.CurrentHealth} health.");
                }
                if (i == 139)
                {
                    actor.transform.position = slave.transform.position + slave.transform.forward * 1.01f + Vector3.up * .68f;
                    Physics.SyncTransforms();
                }
                if (clawStart < 0 && state == "Claw") clawStart = i;
                if (i == 204) Require(clawStart >= 0 && target.CurrentHealth <= 50f, "Three claw events did not land.");
                if (i == 213) slave.TakeDamage(5f, GTHealth.DamageType.Bullet);
                if (i == 243) slave.TakeDamage(100f, GTHealth.DamageType.Bullet);
                var focus = slave.transform.position + new Vector3(0, .72f, state == "Charge" ? 1.15f : .48f);
                bool shotView = i is >= 100 and <= 120;
                if (shotView) focus = Vector3.Lerp(slave.transform.position + Vector3.up * .8f, actor.transform.position, .5f);
                var view = focus + (shotView ? new Vector3(4.9f, 1.05f, .75f) : new Vector3(2.1f, .65f, 1.12f));
                var rotation = Quaternion.LookRotation(focus - view);
                listener.transform.SetPositionAndRotation(view, rotation);
                frames.Capture(view, rotation);
                audio.Capture();
                await Awaitable.NextFrameAsync();
            }
            Require(states.IsSupersetOf(new[] { "Walk", "Run", "Charge", "Claw", "Flinch", "Dead" }) && beams && audio.HasSound,
                $"Missing coverage: {string.Join(", ", states)}; beams {beams}, audio {audio.HasSound}.");
            audio.Dispose();
            nav.Remove();
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            Debug.Log($"Retro ISlave verified: {string.Join(", ", states)}, zap at frame {zapHit - zapStart}.");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), failure.ToString());
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static void Require(bool condition, string failure)
    {
        if (!condition) throw new InvalidOperationException(failure);
    }
}

public sealed class RetroISlaveTarget : GNPC
{
    public override Vector3 WorldSpaceCenter() => transform.position;
}
