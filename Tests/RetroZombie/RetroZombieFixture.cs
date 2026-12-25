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

public static class RetroZombieFixture
{
    private const string Assets = "Assets/BundledAssets/GPhys/";
    private const string Model = Assets + "Models/retrozombie/";
    private const string Prefab = Assets + "Prefabs/RetroZombie_P.prefab";
    private const string Key = "GPhys.TestRetroZombie";
    private const string Output = "RetroZombieOutput";

    public static void Begin()
    {
        ConfigureAssets();
        RetroBullsquidFixture.BuildFixtureBundle(Output);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void ConfigureAssets()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Model + "retrozombie.controller");
        var machine = controller.layers[0].stateMachine;
        if (!controller.parameters.Any(parameter => parameter.name == "Gait"))
            controller.AddParameter(new AnimatorControllerParameter { name = "Gait", type = AnimatorControllerParameterType.Float, defaultFloat = 1 });

        foreach (var (name, duration) in RetroZombie.SequenceDurations)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Model + $"zombie.qc_skeleton_{name}Action.anim");
            Require(clip, $"Missing animation {name}.");
            var state = machine.states.Select(child => child.state).FirstOrDefault(candidate => candidate.name == name) ?? machine.AddState(name);
            state.motion = clip;
            state.speed = clip.length > 0 ? clip.length / duration : 1f;
            bool gait = name == "walk";
            state.speedParameter = "Gait";
            state.speedParameterActive = gait;
            if (name == "idle1") machine.defaultState = state;

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = gait || name is "idle1" or "falling" or "slideidle" or "ventclimbidle" or
                "deadidle" or "deadwall" or "vent_zidle" or "eatbody" or "eatbodytable" or "zombie_eating";
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (gait)
            {
                var binding = AnimationUtility.GetCurveBindings(clip).Single(curve =>
                    curve.path == "zombie.qc_skeleton/Bip01" && curve.propertyName == "m_LocalPosition.y");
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
                Require(Mathf.Abs(keys[^1].value - keys[0].value) < .00001f, "The animation still adds forward travel.");
            }
            EditorUtility.SetDirty(state);
        }

        var root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var agent = root.GetComponent<NavMeshAgent>();
            agent.radius = .30f;
            agent.height = 1.368f;
            agent.acceleration = 10f;
            agent.stoppingDistance = .9f;
            agent.enabled = false;
            agent.autoTraverseOffMeshLink = false;
            var animator = root.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            var capsule = root.GetComponent<CapsuleCollider>();
            capsule.height = 1.368f;
            capsule.radius = .30f;
            capsule.center = Vector3.up * (.5f * capsule.height);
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
        string output = Path.GetFullPath(Output);
        try
        {
            var bundle = AssetBundle.LoadFromFile(Path.Combine(output, "gphys"));
            Require(bundle && bundle.LoadAsset<GameObject>("RetroZombie_P"), "Retro Zombie is missing from gphys.");
            for (int i = 1; i <= 4; i++)
                Require(bundle.LoadAsset<AudioClip>($"{Assets}Audio/Zombie/npc_step{i}.wav"), $"Missing footstep {i}.");
            GPhys.Plugin.Instance.NPCBundle = bundle;
            var listener = new GameObject("Fixture listener").AddComponent<AudioListener>();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, -.15f, 4);
            floor.transform.localScale = new Vector3(18, .3f, 24);
            floor.GetComponent<Renderer>().material.color = new Color(.22f, .28f, .32f);
            var sun = new GameObject("Test lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(48, -35, 0);
            var nav = NavMesh.AddNavMeshData(NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Box, size = Vector3.one, transform = floor.transform.localToWorldMatrix }
            }, new Bounds(Vector3.forward * 4, new Vector3(20, 6, 26)), Vector3.zero, Quaternion.identity));

            var zombie = GPhys.Plugin.Instance.SpawnRetroZombie(Vector3.zero, Quaternion.identity);
            var dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            dummy.transform.localScale = Vector3.one * .66f;
            dummy.transform.position = new Vector3(0, .66f, 3.5f);
            dummy.GetComponent<Renderer>().material.color = new Color(.40f, .65f, .85f);
            var target = dummy.AddComponent<RetroZombieFixtureTarget>();
            target.maxHealth = 200;
            dummy.SetActive(false);
            Time.captureFramerate = 30;
            AudioListener.volume = .3f;

            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            using var wav = new RetroHoundeyeFixture.CaptureAudio(Path.Combine(output, "listener.wav"));
            await Awaitable.NextFrameAsync();
            var animator = zombie.GetComponentInChildren<Animator>();
            Require(animator.runtimeAnimatorController.animationClips.Length == RetroZombie.SequenceDurations.Count, "The prefab is missing sequence clips.");
            Require(animator.runtimeAnimatorController.animationClips.Single(clip => clip.name.EndsWith("_walkAction")).isLooping,
                "The walk clip does not loop.");
            foreach (string script in new[] { "bust_window", "vent_c1a3", "zombie_pull_scientist", "c2a3_snack_getup" })
                Require(GoldSrcNpcScripts.FindClip(zombie, animator, script), $"GoldSrc could not resolve {script}.");

            var type = typeof(RetroZombie);
            const BindingFlags privateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            var think = type.GetMethod("Think", privateInstance);
            var action = type.GetMethod("StartAction", privateInstance);
            var activity = type.GetNestedType("Activity", BindingFlags.NonPublic);
            var doubleClaw = type.GetField("doubleClaw", privateInstance);
            var nextClaw = type.GetField("nextClaw", privateInstance);
            var claw = Enum.Parse(activity, "Claw");
            var states = new HashSet<string>();
            int firstAttack = -1;
            int firstHit = -1;
            Vector3 priorPush = default;
            GameObject wall = null;

            for (int i = 0; i < 305; i++)
            {
                if (i == 15) dummy.SetActive(true);
                if (i is >= 15 and < 145 && i % 3 == 0) think.Invoke(zombie, null);
                if (zombie.GetCurrentState() == "Claw" && firstAttack < 0) firstAttack = i;
                if (firstAttack >= 0 && firstHit < 0 && target.CurrentHealth < 200)
                {
                    firstHit = i;
                    int expectedFrames = doubleClaw.GetValue(zombie) is true ? 12 : 20;
                    Require(Math.Abs(firstHit - firstAttack - expectedFrames) <= 1,
                        $"The first claw landed {firstHit - firstAttack} frames after starting, expected {expectedFrames}.");
                }
                if (i == 145)
                {
                    Require(firstHit >= 0 && zombie.transform.position.z > 1f, "The zombie did not walk up to its target and land a claw.");
                    target.CurrentHealth = 200f;
                    dummy.transform.position = zombie.transform.position + zombie.transform.forward * 1.05f + Vector3.up * .66f;
                    Physics.SyncTransforms();
                    var io = new GameObject("Script fixture").AddComponent<GoldSrcEntityIO>();
                    io.Scripts = io.gameObject.AddComponent<GoldSrcNpcScripts>();
                    io.Scripts.Initialize(io);
                    var subject = new GameObject("Named zombie").AddComponent<GoldSrcActor>();
                    subject.Configure(io, new MapEntity { ["classname"] = "monster_zombie", ["targetname"] = "test-zombie" });
                    subject.BindNpc(zombie);
                    var script = new GameObject("GoldSrc claw sequence").AddComponent<GoldSrcActor>();
                    script.Configure(io, new MapEntity
                    {
                        ["classname"] = "scripted_sequence",
                        ["targetname"] = "claw",
                        ["m_iszEntity"] = "test-zombie",
                        ["m_iszPlay"] = "attack2"
                    });
                    io.Send("claw", GoldSrcUse.On, io.gameObject);
                    Require(zombie.disableThinking, "The scripted claw did not take control of the zombie.");
                }
                if (i == 158) Require(target.CurrentHealth == 160 && zombie.disableThinking,
                    "The scripted two-handed claw must deal 40 damage and keep control until the original clip finishes.");
                if (i == 187) Require(!zombie.disableThinking, "The scripted claw did not return control to the zombie.");
                if (i == 189)
                {
                    doubleClaw.SetValue(zombie, false);
                    nextClaw.SetValue(zombie, 0);
                    action.Invoke(zombie, new[] { claw, "attack1" });
                }
                if (i == 211)
                {
                    Require(target.CurrentHealth == 140, "The first alternating claw must deal 20 damage.");
                    wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    wall.transform.position = zombie.transform.position + zombie.transform.forward * .65f + Vector3.up * .68f;
                    wall.transform.rotation = zombie.transform.rotation;
                    wall.transform.localScale = new Vector3(1.3f, 1.36f, .10f);
                    Physics.SyncTransforms();
                }
                if (i == 230)
                {
                    Require(target.CurrentHealth == 140, "The second claw went through a wall.");
                    Object.Destroy(wall);
                }
                if (i == 264)
                {
                    priorPush = zombie.transform.position;
                    zombie.TakeDamage(20f, GTHealth.DamageType.Bullet, zombie.EyePosition() + zombie.transform.forward * .3f, -zombie.transform.forward);
                    Require(zombie.CurrentHealth == 44, "A bullet must deal 30 percent of its raw damage.");
                }
                if (i == 275)
                {
                    Require((zombie.transform.position - priorPush).sqrMagnitude > .0025f, "A bullet must push the zombie back.");
                    zombie.TakeDamage(10f, GTHealth.DamageType.Slash);
                    Require(zombie.CurrentHealth == 34, "Other damage must pass through at full strength.");
                }
                if (i == 284)
                {
                    zombie.TakeDamage(150f, GTHealth.DamageType.Bullet, zombie.EyePosition() + zombie.transform.forward * .3f, -zombie.transform.forward);
                    Require(zombie.IsDead, "Lethal damage did not kill the zombie.");
                }

                states.Add(zombie.GetCurrentState());
                var focus = zombie.transform.position + new Vector3(0, .60f, .42f);
                var view = focus + new Vector3(1.95f, .77f, 1.40f);
                var rotation = Quaternion.LookRotation(focus - view);
                listener.transform.SetPositionAndRotation(view, rotation);
                frames.Capture(view, rotation);
                wav.Capture();
                await Awaitable.NextFrameAsync();
            }
            Require(states.IsSupersetOf(new[] { "Idle", "Walk", "Claw", "Flinch", "Dead" }), $"Unexpected states: {string.Join(", ", states)}.");
            Require(wav.HasSound, "The capture contains no game audio.");
            wav.Dispose();
            nav.Remove();
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            Debug.Log($"Retro Zombie verified: {string.Join(", ", states)}. First claw at frame {firstHit}.");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), failure.ToString());
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}

public sealed class RetroZombieFixtureTarget : GNPC
{
    public override Vector3 WorldSpaceCenter() => transform.position;
}
