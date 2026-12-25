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

public static class VoltigoreAssets
{
    internal const string Model = "Assets/BundledAssets/GPhys/Models/bettervoltigore/";
    internal const string Effects = Model + "Effects/";
    internal const string Controller = Model + "voltigorecontroller.controller";
    internal const string BabyController = Model + "babyvoltigorecontroller.controller";
    internal const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/Voltigore_P.prefab";
    internal const string BabyPrefab = "Assets/BundledAssets/GPhys/Prefabs/VoltigoreBaby_P.prefab";
    internal const string SpriteGraph = Effects + "Voltigore Sprite.shadergraph";
    internal const string BeamMaterial = Effects + "Voltigore Beam.mat";
    internal const string CoreMaterial = Effects + "Voltigore Bolt Core.mat";
    internal const string SparkMaterial = Effects + "Voltigore Spark.mat";

    internal const float Unit = .019f;

    private static readonly Dictionary<string, float> Durations = new()
    {
        ["idle1"] = 49f / 40f,
        ["idle2"] = 160f / 40f,
        ["walk"] = 48f / 25f,
        ["run"] = 36f / 50f,
        ["turnl"] = 48f / 20f,
        ["turnr"] = 48f / 20f,
        ["mattack2"] = 40f / 45f,
        ["mattack3"] = 43f / 37f,
        ["victoryeat"] = 110f / 30f,
        ["victorysniff"] = 110f / 30f,
        ["distanceattack"] = 80f / 45f,
        ["dieforward"] = 35f / 25f,
        ["diesimple"] = 46f / 40f,
        ["diesideways"] = 34f / 45f
    };

    private static readonly Dictionary<string, (int Frame, string Sound)[]> SoundEvents = new()
    {
        ["walk"] = new[]
        {
            (22, "voltigore_footstep1"),
            (23, "voltigore_footstep2"),
            (46, "voltigore_footstep3"),
            (48, "voltigore_footstep1")
        },
        ["run"] = new[]
        {
            (7, "voltigore_run_grunt1"),
            (7, "voltigore_footstep1"),
            (13, "voltigore_run_grunt2"),
            (13, "voltigore_footstep3")
        }
    };

    private static readonly Dictionary<string, int> SoundEventSpan = new()
    {
        ["walk"] = 48,
        ["run"] = 36
    };

    private static readonly string[] Looping = { "idle1", "idle2", "walk", "run" };
    private static readonly string[] Gaits = { "walk", "run", "turnl", "turnr" };

    private readonly struct Rig
    {
        internal readonly string Prefix, Controller, Prefab;
        internal readonly float HullRadiusUnits, HullHeightUnits;
        internal Rig(string prefix, string controller, string prefab, float radius, float height)
        {
            Prefix = prefix; Controller = controller; Prefab = prefab;
            HullRadiusUnits = radius; HullHeightUnits = height;
        }
    }

    private static readonly Rig[] Rigs =
    {
        new("voltigore", Controller, Prefab, 80f, 90f),
        new("baby_voltigore", BabyController, BabyPrefab, 16f, 32f)
    };

    [MenuItem("GPhys/Author Voltigore Assets")]
    public static void Configure()
    {
        ConfigureSprites();
        ConfigureEffects();
        foreach (var rig in Rigs) ConfigurePrefab(rig, ConfigureController(rig));
        AssetDatabase.SaveAssets();
    }

    public static void Apply()
    {
        try
        {
            Configure();
            Debug.Log("Voltigore assets authored.");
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
        foreach (var (sprite, repeat) in new[]
                 { ("VoltigoreBeam", true), ("VoltigoreBoltCore", false), ("VoltigoreSpark", false) })
        {
            var texture = (TextureImporter)AssetImporter.GetAtPath(Effects + sprite + ".png");
            Require(texture, $"Missing sprite {sprite}.png.");
            texture.mipmapEnabled = false;
            texture.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
            texture.alphaIsTransparency = true;
            texture.SaveAndReimport();
        }
    }

    private static void ConfigureEffects()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(SpriteGraph);
        Require(shader && !ShaderUtil.ShaderHasError(shader), "The Voltigore sprite graph was unavailable.");

        MakeMaterial(BeamMaterial, "VoltigoreBeam", 2.5f);
        MakeMaterial(CoreMaterial, "VoltigoreBoltCore", 0f);
        MakeMaterial(SparkMaterial, "VoltigoreSpark", 0f);

        void MakeMaterial(string path, string texture, float scroll)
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
        }
    }

    private static AnimatorController ConfigureController(Rig rig)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(rig.Controller);
        Require(controller, $"Missing {rig.Controller}.");
        if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
        var machine = controller.layers[0].stateMachine;
        string prefix = rig.Prefix + ".qc_skeleton_";
        var found = new List<string>();

        foreach (string file in Directory.GetFiles(Model, rig.Prefix + ".qc_skeleton_*Action.anim"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            if (rig.Prefix == "voltigore" && name.StartsWith("baby_", StringComparison.Ordinal)) continue;
            Require(name.StartsWith(prefix, StringComparison.Ordinal), $"Unexpected clip name {name}.");
            name = name.Substring(prefix.Length);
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

            if (Gaits.Contains(name)) RequireFlatRoot(clip, rig.Prefix, name);
            ApplySoundEvents(clip, name);

            found.Add(name);
            EditorUtility.SetDirty(state);
        }

        foreach (string name in Durations.Keys)
            Require(found.Contains(name), $"{rig.Prefix}'s controller is missing the {name} sequence.");
        foreach (string name in new[] { "flinch", "flinch_2" })
            Require(found.Contains(name), $"{rig.Prefix}'s controller is missing the {name} sequence.");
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

        int span = SoundEventSpan[name];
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

    internal static void RequireFlatRoot(AnimationClip clip, string prefix, string name)
    {
        string root = prefix + ".qc_skeleton/Dummy01";
        foreach (string axis in new[] { "m_LocalPosition.x", "m_LocalPosition.y" })
        {
            var binding = AnimationUtility.GetCurveBindings(clip)
                .FirstOrDefault(bind => bind.path == root && bind.propertyName == axis);
            if (string.IsNullOrEmpty(binding.path)) continue;
            var keys = AnimationUtility.GetEditorCurve(clip, binding).keys;
            if (keys.Length == 0) continue;
            float travel = keys.Max(key => key.value) - keys.Min(key => key.value);
            Require(travel < 1e-6f,
                $"{prefix} {name} still carries {travel:0.######} of root {axis} travel; it would slide against the agent.");
        }
    }

    private static void ConfigurePrefab(Rig rig, AnimatorController controller)
    {
        float radius = rig.HullRadiusUnits * Unit, height = rig.HullHeightUnits * Unit;
        var root = PrefabUtility.LoadPrefabContents(rig.Prefab);
        try
        {
            var agent = root.GetComponent<NavMeshAgent>();
            if (!agent) agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            agent.radius = radius;
            agent.height = height;
            agent.stoppingDistance = .5f;
            agent.angularSpeed = 480f;
            agent.acceleration = 12f;

            var capsule = root.GetComponent<CapsuleCollider>();
            if (!capsule) capsule = root.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.height = height;
            capsule.direction = 1;
            capsule.center = new Vector3(0f, height * .5f, 0f);

            var voice = root.GetComponent<AudioSource>();
            if (!voice) voice = root.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.maxDistance = 90f;

            var animator = root.GetComponentInChildren<Animator>();
            Require(animator, $"{rig.Prefab} has no Animator.");
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            foreach (var surface in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                surface.updateWhenOffscreen = true;

            PrefabUtility.SaveAsPrefabAsset(root, rig.Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    internal static AnimatorState StateFor(string controllerPath, string name)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
        if (!controller || controller.layers.Length == 0) return null;
        return controller.layers[0].stateMachine.states
            .Select(entry => entry.state).FirstOrDefault(entry => entry.name == name);
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
