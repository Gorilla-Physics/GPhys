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
using GPhys.Types.Objects;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class RetroHeadcrabFixture
{
    private const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/RetroHeadcrab_P.prefab";
    private const string Model = "Assets/BundledAssets/GPhys/Models/retroheadcrab/";
    private const string SessionKey = "GPhys.RetroHeadcrabTest";

    public static void Begin()
    {
        ConfigureAssets();
        RetroBullsquidFixture.BuildFixtureBundle("RetroHeadcrabOutput");
        SessionState.SetBool(SessionKey, true);
        EditorApplication.EnterPlaymode();
    }

    public static void ConfigureAssets()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Model + "retrocrab.controller");
        var machine = controller.layers[0].stateMachine;
        foreach (string name in new[] { "idle1", "idle2", "idle3", "walk", "run", "jump", "jump_variation1", "jump_variation2",
                     "flinch", "dieback", "angry", "180_left", "180_right", "yaw_adjustment", "headidle",
                     "headcrabbed#1", "headcrabbed#2", "crash", "crashidle", "hstruggle", "hstruggleidle" })
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Model + $"headcrab.qc_skeleton_{name}Action.anim");
            Require(clip, $"Missing the supplied {name} animation.");
            var state = machine.states.Select(entry => entry.state).FirstOrDefault(entry => entry.name == name) ?? machine.AddState(name);
            state.motion = clip;
            state.speed = name switch
            {
                "walk" => clip.length / (34f / 30f),
                "run" => clip.length / (28f / 30f),
                "jump" or "jump_variation1" or "jump_variation2" => clip.length,
                _ => 1f
            };
            if (name == "idle1") machine.defaultState = state;
            bool gait = name is "walk" or "run";
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = gait || name.StartsWith("idle") || name is "headidle" or "crashidle" or "hstruggleidle";
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            if (gait)
            {
                var root = AnimationUtility.GetCurveBindings(clip).Single(binding =>
                    binding.path == "headcrab.qc_skeleton/Bip01" && binding.propertyName == "m_LocalPosition.y");
                var curve = AnimationUtility.GetEditorCurve(clip, root);
                var keys = curve.keys;
                var distance = keys[^1].value - keys[0].value;
                float rate = distance / (keys[^1].time - keys[0].time);
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].value -= rate * (keys[i].time - keys[0].time);
                    keys[i].inTangent -= rate;
                    keys[i].outTangent -= rate;
                }
                curve.keys = keys;
                AnimationUtility.SetEditorCurve(clip, root, curve);
            }
            EditorUtility.SetDirty(state);
        }
        var rootObject = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var agent = rootObject.GetComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = .228f;
            agent.height = .456f;
            var animator = rootObject.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            var collider = rootObject.GetComponent<CapsuleCollider>();
            collider.direction = 1;
            collider.radius = .225f;
            collider.height = .456f;
            collider.center = new Vector3(0f, .228f, 0f);
            var body = rootObject.GetComponent<Rigidbody>();
            if (!body) body = rootObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.mass = 8f;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            PrefabUtility.SaveAsPrefabAsset(rootObject, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(rootObject); }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(SessionKey, false)) return;
            SessionState.SetBool(SessionKey, false);
            Record();
        };
    }

    private static async void Record()
    {
        string output = Path.GetFullPath("RetroHeadcrabOutput");
        Directory.CreateDirectory(output);
        try
        {
            var bundle = AssetBundle.LoadFromFile(Path.Combine(output, "gphys"));
            Require(bundle && bundle.LoadAsset<GameObject>("RetroHeadcrab_P") &&
                bundle.LoadAsset<AudioClip>("assets/bundledassets/gphys/audio/headcrab/retro/hc_headbite.wav"),
                "The packaged prefab or bite sound was missing.");
            GPhys.Plugin.Instance.NPCBundle = bundle;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, -.15f, 4);
            floor.transform.localScale = new Vector3(10, .3f, 20);
            floor.GetComponent<Renderer>().material.color = new Color(.3f, .35f, .39f);
            var sun = new GameObject("Test lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.45f;
            sun.transform.rotation = Quaternion.Euler(52, -27, 0);
            var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Box, size = Vector3.one, transform = floor.transform.localToWorldMatrix }
            }, new Bounds(Vector3.forward * 4, new Vector3(12, 6, 24)), Vector3.zero, Quaternion.identity);
            var nav = NavMesh.AddNavMeshData(data);
            try
            {
                var crab = GPhys.Plugin.Instance.SpawnRetroHeadcrab(Vector3.zero, Quaternion.identity);
                var victim = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                victim.transform.position = new Vector3(0f, 1f, 6.25f);
                var target = victim.AddComponent<RetroHeadcrabTarget>();
                new GameObject("Test listener").AddComponent<AudioListener>();
                Physics.SyncTransforms();
                using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
                Time.captureFramerate = 30;
                var think = typeof(RetroHeadcrab).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
                await Awaitable.NextFrameAsync();
                var animator = crab.GetComponentInChildren<Animator>();
                Require(animator.runtimeAnimatorController.animationClips.Any(clip => clip.name.Contains("_walk") && clip.isLooping) &&
                    animator.runtimeAnimatorController.animationClips.Any(clip => clip.name.Contains("_run") && clip.isLooping), "The locomotion clips do not loop.");
                var visited = new HashSet<string>();
                float top = 0f;
                var agent = crab.GetComponent<NavMeshAgent>();
                agent.speed = 10.807f * .019f * 30f / 34f;
                Require(agent.isOnNavMesh && agent.SetDestination(Vector3.forward), "The walking fixture could not start a path.");
                for (int i = 0; i < 255; i++)
                {
                    if (i >= 30 && i % 3 == 0 && crab.canThink) think.Invoke(crab, null);
                    top = Mathf.Max(top, crab.transform.position.y);
                    visited.Add(crab.GetCurrentState());
                    if (!target.IsDead && target.CurrentHealth < 100f) target.KillFixture();
                    if (i == 205)
                    {
                        Require(target.CurrentHealth == 90f, $"Expected a single contact bite, target health {target.CurrentHealth}, states {string.Join(", ", visited)}.");
                        float previous = crab.CurrentHealth;
                        crab.TakeDamage(5f, GTHealth.DamageType.Acid);
                        Require(crab.CurrentHealth == previous, "Acid damage reached the RetroHeadcrab.");
                        crab.TakeDamage(2f, GTHealth.DamageType.Slash);
                        Require(crab.CurrentHealth == previous - 2f, "Normal damage did not reach the RetroHeadcrab.");
                    }
                    if (i == 220) crab.TakeDamage(100f, GTHealth.DamageType.Slash);
                    var focus = crab.transform.position + Vector3.up * .21f;
                    var view = focus + new Vector3(1.05f, .55f, .8f);
                    frames.Capture(view, Quaternion.LookRotation(focus - view));
                    await Awaitable.NextFrameAsync();
                }
                Require(visited.IsSupersetOf(new[] { "Walk", "Run", "Leap", "Recover", "Flinch", "Dead" }) && top > .45f,
                    $"Movement and attack coverage was incomplete at height {top:F2}: {string.Join(", ", visited)}.");
                await CheckMissedLeap(floor, think);
                File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
                EditorApplication.Exit(0);
            }
            finally { nav.Remove(); Object.Destroy(data); }
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), failure.ToString());
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static async Awaitable CheckMissedLeap(GameObject floor, MethodInfo think)
    {
        var start = new Vector3(-2f, 0, 1f);
        var crab = GPhys.Plugin.Instance.SpawnRetroHeadcrab(start, Quaternion.identity);
        var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        target.transform.position = start + new Vector3(0f, .95f, 2f);
        var victim = target.AddComponent<RetroHeadcrabTarget>();
        var surface = new PhysicsMaterial("Missed leap test")
        {
            staticFriction = 0f,
            dynamicFriction = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };
        floor.GetComponent<Collider>().sharedMaterial = surface;
        crab.GetComponent<Collider>().sharedMaterial = surface;
        var body = crab.GetComponent<Rigidbody>();
        var agent = crab.GetComponent<NavMeshAgent>();

        await Awaitable.NextFrameAsync();
        Physics.SyncTransforms();
        think.Invoke(crab, null);
        Require(crab.GetCurrentState() == "Leap" && !agent.enabled, "The miss fixture could not start a leap.");
        float launchedForwardSpeed = body.linearVelocity.z;

        target.transform.position += Vector3.right * 3f;
        Physics.SyncTransforms();
        float measuredAirSpeed = launchedForwardSpeed;
        for (int frame = 0; frame < 80 && !agent.enabled; frame++)
        {
            measuredAirSpeed = body.linearVelocity.z;
            await Awaitable.NextFrameAsync();
        }

        Require(measuredAirSpeed > 1f && measuredAirSpeed > launchedForwardSpeed * .8f &&
            Mathf.Approximately(victim.CurrentHealth, 100f), "Missing the dodging target removed airborne momentum or dealt damage.");
        Require(agent.isOnNavMesh && body.isKinematic && crab.GetCurrentState() == "Recover",
            "The missed leap did not return to the NavMesh after contact.");
        for (int frame = 0; frame < 3 && agent.velocity.z < .1f; frame++)
            await Awaitable.NextFrameAsync();
        Require(Mathf.Abs(agent.velocity.z - measuredAirSpeed) < .85f,
            $"The landing velocity was lost during handoff. Rigidbody {measuredAirSpeed:F2}, agent {agent.velocity.z:F2}.");
        float touchdownZ = crab.transform.position.z;
        await Awaitable.NextFrameAsync();
        await Awaitable.NextFrameAsync();
        Require(crab.transform.position.z > touchdownZ + .04f, "The agent did not carry momentum away from the landing.");
        Debug.Log($"Missed leap preserved {measuredAirSpeed:F2} m/s into NavMesh recovery.");
        Object.Destroy(surface);
    }

    private static void Require(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }
}

public sealed class RetroHeadcrabTarget : GNPC
{
    public override Vector3 EyePosition() => transform.position;
}
