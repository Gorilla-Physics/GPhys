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

public static class PitwormAssets
{
    internal const string Model = "Assets/BundledAssets/GPhys/Models/betterpitworm/";
    internal const string Controller = Model + "pit_worm_controller.controller";
    internal const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/Pitworm_P.prefab";
    private const string ClipPrefix = "pit_worm_up.qc_skeleton_";
    internal const string Effects = Model + "Effects/";
    internal const string SpriteGraph = Effects + "Pitworm Sprite.shadergraph";
    internal const string BeamMaterial = Effects + "Pitworm Beam.mat";
    internal const string GlowMaterial = Effects + "Pitworm Eye Glow.mat";

    internal const float Unit = .019f;
    private const float HullRadius = 32f * Unit;
    private const float HullHeight = 64f * Unit;

    private static readonly Dictionary<string, float> Durations = new()
    {
        ["idle"] = 190f / 35f,
        ["idle2"] = 60f / 35f,
        ["attack"] = 50f / 35f,
        ["attacklow"] = 60f / 35f,
        ["scream"] = 70f / 30f,
        ["doorclaw1"] = 90f / 30f,
        ["doorclaw2"] = 90f / 30f,
        ["doorclaw3"] = 80f / 30f,
        ["eyeblast"] = 60f / 30f,
        ["platclaw1"] = 45f / 30f,
        ["platclaw2"] = 40f / 30f,
        ["flinch1"] = 60f / 30f,
        ["flinch2"] = 60f / 30f,
        ["death"] = 300f / 30f
    };

    private static readonly string[] Looping = { "idle", "idle2" };

    private static readonly string[] Gaits =
    {
        "idle", "idle2", "attack", "attacklow", "scream", "doorclaw1", "doorclaw2", "doorclaw3",
        "eyeblast", "platclaw1", "platclaw2", "flinch1", "flinch2", "death"
    };

    private static readonly Dictionary<string, (int Frame, string Sound)[]> SoundEvents = new()
    {
        ["scream"] = new[] { (1, "pit_worm_alert") },
        ["flinch1"] = new[] { (1, "pit_worm_flinch1") },
        ["flinch2"] = new[] { (1, "pit_worm_flinch2") },
        ["death"] = new[] { (1, "pit_worm_death") }
    };

    private static readonly Dictionary<string, int> Span = new()
    {
        ["scream"] = 70, ["flinch1"] = 60, ["flinch2"] = 60, ["death"] = 300
    };

    [MenuItem("GPhys/Author Pit Worm Assets")]
    public static void Configure()
    {
        ConfigureSprites();
        ConfigureEffects();
        ConfigurePrefab(ConfigureController());
        AssetDatabase.SaveAssets();
    }

    public static void Apply()
    {
        try
        {
            Configure();
            Debug.Log("Pit Worm assets authored.");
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
        foreach (var (sprite, repeat) in new[] { ("PitwormBeam", true), ("PitwormEyeGlow", false) })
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
        Require(shader && !ShaderUtil.ShaderHasError(shader), "The Pit Worm sprite graph was unavailable.");

        MakeMaterial(BeamMaterial, "PitwormBeam", 1.5f);
        MakeMaterial(GlowMaterial, "PitwormEyeGlow", 0f);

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
            if (name == "idle") machine.defaultState = state;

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
        const string root = "pit_worm_up.qc_skeleton/Master";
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
            var strayAgent = root.GetComponent<NavMeshAgent>();
            if (strayAgent) UnityEngine.Object.DestroyImmediate(strayAgent, true);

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
            voice.maxDistance = 140f;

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
