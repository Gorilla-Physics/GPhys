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
using Object = UnityEngine.Object;

public static class PitDroneAssets
{
    internal const string Model = "Assets/BundledAssets/GPhys/Models/betterpitdrone/";
    internal const string Effects = Model + "Effects/";
    internal const string Controller = Model + "pitdronecontroller.controller";
    internal const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/PitDrone_P.prefab";
    internal const string SpikePrefab = "Assets/BundledAssets/GPhys/Prefabs/PitDroneSpike_P.prefab";
    internal const string SpriteGraph = Effects + "PitDrone Sprite.shadergraph";
    internal const string TrailMaterial = Effects + "PitDrone Spike Trail.mat";
    internal const string SpitMaterial = Effects + "PitDrone Spit.mat";
    internal const string SprayPrefab = Effects + "PitDrone Spit Spray.prefab";
    private const string ClipPrefix = "pit_drone.qc_skeleton_";

    internal const float Unit = .019f;
    private const float HullRadius = 16f * Unit;
    private const float HullHeight = 48f * Unit;

    private static readonly Dictionary<string, float> Durations = new()
    {
        ["idle"] = 60f / 30f,
        ["idle_2"] = 120f / 30f,
        ["walk"] = 50f / 30f,
        ["gallop"] = 30f / 30f,
        ["run"] = 24f / 50f,
        ["jump"] = 42f / 30f,
        ["jump_over_counter"] = 30f / 17f,
        ["flinchs"] = 7f / 30f,
        ["flinchb"] = 16f / 30f,
        ["turnleft"] = 20f / 30f,
        ["turnright"] = 20f / 30f,
        ["bite"] = 28f / 25f,
        ["whip"] = 60f / 30f,
        ["range"] = 41f / 30f,
        ["eat"] = 120f / 30f,
        ["reload"] = 16f / 13f,
        ["die"] = 30f / 30f,
        ["die1"] = 30f / 30f,
        ["die2"] = 40f / 30f
    };

    private static readonly string[] Looping = { "idle", "idle_2", "walk", "gallop", "run", "eat" };
    private static readonly string[] Gaits = { "walk", "run", "gallop", "jump_over_counter" };

    [MenuItem("GPhys/Author Pit Drone Assets")]
    public static void Configure()
    {
        ConfigureSprites();
        var controller = ConfigureController();
        ConfigureEffects();
        ConfigurePrefabs(controller);
        AssetDatabase.SaveAssets();
    }

    public static void Apply()
    {
        try
        {
            Configure();
            Debug.Log("Pit Drone assets authored.");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static void ConfigureSprites()
    {
        foreach (var (sprite, repeat) in new[] { ("PitDroneSpikeTrail", true), ("PitDroneSpit", false) })
        {
            var texture = (TextureImporter)AssetImporter.GetAtPath(Effects + sprite + ".png");
            Require(texture, $"Missing sprite {sprite}.png.");
            texture.mipmapEnabled = false;
            texture.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Point;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.alphaIsTransparency = true;
            texture.SaveAndReimport();
        }
    }

    private static AnimatorController ConfigureController()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
        Require(controller, $"Missing {Controller}.");
        if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
        var machine = controller.layers[0].stateMachine;
        var found = new List<string>();

        foreach (string file in Directory.GetFiles(Model, "*Action.anim"))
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
            if (name == "idle") machine.defaultState = state;

            if (Looping.Contains(name))
            {
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
            }

            if (Gaits.Contains(name)) RequireFlatRoot(clip, name);

            found.Add(name);
            EditorUtility.SetDirty(state);
        }

        foreach (string name in Durations.Keys)
            Require(found.Contains(name), $"The controller is missing the {name} sequence.");
        EditorUtility.SetDirty(controller);
        return controller;
    }

    internal static void RequireFlatRoot(AnimationClip clip, string name)
    {
        foreach (string axis in new[] { "m_LocalPosition.x", "m_LocalPosition.y" })
        {
            var binding = AnimationUtility.GetCurveBindings(clip)
                .FirstOrDefault(bind => bind.path == "pit_drone.qc_skeleton/Bip01" && bind.propertyName == axis);
            if (string.IsNullOrEmpty(binding.path)) continue;
            var keys = AnimationUtility.GetEditorCurve(clip, binding).keys;
            if (keys.Length == 0) continue;
            float travel = keys.Max(key => key.value) - keys.Min(key => key.value);
            Require(travel < 1e-6f,
                $"{name} still carries {travel:0.######} of root {axis} travel; it would slide against the agent.");
        }
    }

    private static void ConfigureEffects()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(SpriteGraph);
        Require(shader && !ShaderUtil.ShaderHasError(shader), "The Pit Drone sprite graph was unavailable.");

        MakeMaterial(TrailMaterial, "PitDroneSpikeTrail", 1.5f);
        SaveSprayPrefab(MakeMaterial(SpitMaterial, "PitDroneSpit", 0f));

        Material MakeMaterial(string path, string texture, float scroll)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            var sprite = AssetDatabase.LoadAssetAtPath<Texture2D>(Effects + texture + ".png");
            Require(sprite, $"Missing sprite texture {texture}.png.");
            material.SetTexture("_Sprite", sprite);
            material.SetFloat("_ScrollSpeed", scroll);
            material.SetColor("_Tint", Color.white);
            EditorUtility.SetDirty(material);
            return material;
        }
    }

    private static void SaveSprayPrefab(Material material)
    {
        bool existing = AssetDatabase.LoadAssetAtPath<GameObject>(SprayPrefab);
        var root = existing ? PrefabUtility.LoadPrefabContents(SprayPrefab) : new GameObject("PitDrone Spit Spray");
        try
        {
            var system = root.GetComponent<ParticleSystem>();
            if (!system) system = root.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.startLifetime = .4f;
            main.startSpeed = 0f;
            main.startSize = 8f * Unit;
            main.maxParticles = 16;
            main.gravityModifier = .28f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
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
            PrefabUtility.SaveAsPrefabAsset(root, SprayPrefab);
        }
        finally
        {
            if (existing) PrefabUtility.UnloadPrefabContents(root);
            else Object.DestroyImmediate(root);
        }
    }

    private static void ConfigurePrefabs(AnimatorController controller)
    {
        var root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var agent = root.GetComponent<NavMeshAgent>();
            if (!agent) agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = HullRadius;
            agent.height = HullHeight;
            agent.stoppingDistance = .5f;
            agent.angularSpeed = 480f;
            agent.acceleration = 12f;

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
            voice.maxDistance = 75f;

            var animator = root.GetComponentInChildren<Animator>();
            Require(animator, "PitDrone_P has no Animator.");
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            var horns = root.GetComponentsInChildren<Renderer>(true)
                .Where(surface => surface.gameObject.name.StartsWith("pit_drone_horns", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            Require(horns.Length == 6, $"Expected six horn submodels, found {horns.Length}.");
            foreach (var surface in horns)
                surface.enabled = surface.gameObject.name.EndsWith("01", StringComparison.Ordinal);
            foreach (var surface in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                surface.updateWhenOffscreen = true;

            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        var spike = PrefabUtility.LoadPrefabContents(SpikePrefab);
        try
        {
            var surfaces = spike.GetComponentsInChildren<Renderer>(true);
            Require(surfaces.Length > 0, "PitDroneSpike_P has no renderer.");
            foreach (var surface in surfaces)
            {
                surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                surface.receiveShadows = false;
            }
            PrefabUtility.SaveAsPrefabAsset(spike, SpikePrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(spike); }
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
