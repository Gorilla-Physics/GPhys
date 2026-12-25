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
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

public static class ShockroachAssets
{
    internal const string Model = "Assets/BundledAssets/GPhys/Models/bettershockrifle/";
    internal const string Controller = Model + "shockcontroller.controller";
    internal const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/Shockroach_P.prefab";
    private const string ClipPrefix = "w_shock_rifle.qc_skeleton_";

    internal const float Unit = .019f;
    private const float HullRadius = 12f * Unit;
    private const float HullHeight = 20f * Unit;

    private static readonly Dictionary<string, float> Durations = new()
    {
        ["idle1"] = 30f / 20f,
        ["idle2"] = 30f / 20f,
        ["idle3"] = 30f / 30f,
        ["walk"] = 20f / 30f,
        ["run"] = 20f / 50f,
        ["angry"] = 90f / 30f,
        ["flinch"] = 9f / 30f,
        ["dieback"] = 30f / 30f,
        ["180_left"] = 22f / 15f,
        ["180_right"] = 22f / 15f,
        ["jump"] = 30f / 30f,
        ["jump_variation1"] = 30f / 30f,
        ["jump_variation2"] = 30f / 30f
    };

    private static readonly string[] Looping = { "idle1", "idle2", "idle3", "walk", "run" };
    private static readonly string[] Gaits = { "walk", "run" };

    private static readonly Dictionary<string, (int Frame, string Sound)[]> SoundEvents = new()
    {
        ["idle1"] = new[] { (1, "shock_idle1") },
        ["idle2"] = new[] { (1, "shock_idle2") },
        ["idle3"] = new[] { (1, "shock_idle3") },
        ["walk"] = new[] { (1, "shock_walk") },
        ["run"] = new[] { (1, "shock_walk") },
        ["angry"] = new[] { (1, "shock_angry") },
        ["flinch"] = new[] { (1, "shock_flinch") },
        ["dieback"] = new[] { (1, "shock_die") },
        ["jump"] = new[] { (1, "shock_jump1") },
        ["jump_variation1"] = new[] { (1, "shock_jump1") },
        ["jump_variation2"] = new[] { (1, "shock_jump2") }
    };

    private static readonly Dictionary<string, int> Span = new()
    {
        ["idle1"] = 30, ["idle2"] = 30, ["idle3"] = 30,
        ["walk"] = 20, ["run"] = 20,
        ["angry"] = 90, ["flinch"] = 9, ["dieback"] = 30,
        ["180_left"] = 22, ["180_right"] = 22,
        ["jump"] = 30, ["jump_variation1"] = 30, ["jump_variation2"] = 30
    };

    [MenuItem("GPhys/Author Shock Roach Assets")]
    public static void Configure()
    {
        ConfigurePrefab(ConfigureController());
        AssetDatabase.SaveAssets();
    }

    public static void Apply()
    {
        try
        {
            Configure();
            Debug.Log("Shock Roach assets authored.");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static AnimatorController ConfigureController()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
        Require(controller, $"Missing {Controller}.");
        if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
        var machine = controller.layers[0].stateMachine;
        var found = new List<string>();

        foreach (string file in Directory.GetFiles(Model, ClipPrefix + "*Action.anim"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            Require(name.StartsWith(ClipPrefix, StringComparison.Ordinal), $"Unexpected clip name {name}.");
            name = name.Substring(ClipPrefix.Length);
            name = name.Substring(0, name.Length - "Action".Length);

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file.Replace('\\', '/'));
            Require(clip, $"Missing animation {name}.");

            var state = machine.states.Select(entry => entry.state).FirstOrDefault(entry => entry.name == name)
                ?? machine.AddState(name);
            state.motion = clip;
            state.speed = Durations.TryGetValue(name, out float scripted) && scripted > 0f ? clip.length / scripted : 1f;
            if (name == "idle1") machine.defaultState = state;

            if (Looping.Contains(name))
            {
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
            }

            if (Gaits.Contains(name)) RequireFlatRoot(clip, name);
            ApplySoundEvents(clip, name);

            found.Add(name);
            EditorUtility.SetDirty(state);
        }

        foreach (string name in Durations.Keys)
            Require(found.Contains(name), $"The controller is missing the {name} sequence.");
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void ApplySoundEvents(AnimationClip clip, string name)
    {
        if (!SoundEvents.TryGetValue(name, out var events))
        {
            if (AnimationUtility.GetAnimationEvents(clip).Length > 0)
                AnimationUtility.SetAnimationEvents(clip, Array.Empty<AnimationEvent>());
            return;
        }

        int span = Span[name];
        var authored = events.Select(entry => new AnimationEvent
        {
            functionName = "PlayAnimSound",
            stringParameter = entry.Sound,
            time = Mathf.Clamp01((float)entry.Frame / span) * clip.length,
            messageOptions = SendMessageOptions.DontRequireReceiver
        }).ToArray();

        AnimationUtility.SetAnimationEvents(clip, authored);
        EditorUtility.SetDirty(clip);
    }

    internal static void RequireFlatRoot(AnimationClip clip, string name)
    {
        const string root = "w_shock_rifle.qc_skeleton/Bone01";
        foreach (string axis in new[] { "m_LocalPosition.x", "m_LocalPosition.y" })
        {
            var binding = AnimationUtility.GetCurveBindings(clip)
                .FirstOrDefault(bind => bind.path == root && bind.propertyName == axis);
            if (string.IsNullOrEmpty(binding.path)) continue;
            var keys = AnimationUtility.GetEditorCurve(clip, binding).keys;
            if (keys.Length == 0) continue;
            float travel = keys.Max(key => key.value) - keys.Min(key => key.value);
            Require(travel < 1e-6f,
                $"{name} still carries {travel:0.######} of root {axis} travel; it would slide against the agent.");
        }
    }

    private static void ConfigurePrefab(AnimatorController controller)
    {
        var root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var agent = root.GetComponent<NavMeshAgent>();
            if (!agent) agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = HullRadius;
            agent.height = HullHeight;
            agent.stoppingDistance = .2f;
            agent.acceleration = 8f;
            agent.angularSpeed = 480f;
            agent.updateRotation = false;

            var body = root.GetComponent<Rigidbody>();
            if (!body) body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = true;
            body.mass = 6f;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var capsule = root.GetComponent<CapsuleCollider>();
            if (!capsule) capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = HullRadius;
            capsule.height = HullHeight;
            capsule.direction = 1;
            capsule.center = new Vector3(0f, HullHeight * .5f, 0f);

            var voice = root.GetComponent<AudioSource>();
            if (!voice) voice = root.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.maxDistance = 40f;

            var animator = root.GetComponentInChildren<Animator>();
            Require(animator, "Shockroach_P has no Animator.");
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var surface in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                surface.updateWhenOffscreen = true;

            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    internal static AnimatorState StateFor(string name)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
        if (!controller || controller.layers.Length == 0) return null;
        return controller.layers[0].stateMachine.states
            .Select(entry => entry.state).FirstOrDefault(entry => entry.name == name);
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
