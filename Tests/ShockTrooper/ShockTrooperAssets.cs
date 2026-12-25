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

public static class ShockTrooperAssets
{
    internal const string Model = "Assets/BundledAssets/GPhys/Models/betterstrooper/";
    internal const string Controller = Model + "stroopcontroller.controller";
    internal const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/ShockTrooper_P.prefab";
    private const string ClipPrefix = "strooper.qc_skeleton_";
    internal const string Effects = Model + "Effects/";
    internal const string SpriteGraph = Effects + "ShockTrooper Sprite.shadergraph";
    internal const string BeamMaterial = Effects + "Shock Beam.mat";
    internal const string FlareMaterial = Effects + "Shock Flare.mat";
    internal const string MuzzleMaterial = Effects + "Shock Muzzle Flash.mat";
    internal const string GlowMaterial = Effects + "Shock Glow.mat";
    internal const string SporeBurstMaterial = Effects + "Spore Burst.mat";
    internal const string SporeBurstSmallMaterial = Effects + "Spore Burst Small.mat";
    internal const string SporeSpitMaterial = Effects + "Spore Spit.mat";

    internal const float Unit = .019f;
    private const float HullRadius = 24f * Unit;
    private const float HullHeight = 72f * Unit;

    private static readonly Dictionary<string, float> Durations = new()
    {
        ["walk1"] = 204f / 30f,
        ["run"] = 24f / 40f,
        ["limpingwalk"] = 34f / 30f,
        ["limpingrun"] = 24f / 30f,
        ["idle1"] = 300f / 30f,
        ["idle2"] = 200f / 30f,
        ["combatidle"] = 1f / 30f,
        ["crouching_idle"] = 60f / 30f,
        ["crouching_wait"] = 6f / 30f,
        ["victorydance"] = 60f / 30f,
        ["cower"] = 60f / 30f,
        ["smflinch"] = 12f / 30f,
        ["leftlegsmflinchh"] = 12f / 30f,
        ["rightlegsmflinch"] = 12f / 30f,
        ["rightarmflinch"] = 12f / 30f,
        ["leftarmflinch"] = 12f / 30f,
        ["throwgrenade"] = 55f / 30f,
        ["frontkick"] = 36f / 30f,
        ["reload_mp5"] = 60f / 30f,
        ["advance_signal"] = 25f / 30f,
        ["flank_signal"] = 25f / 30f,
        ["retreat_signal"] = 25f / 30f,
        ["drop_grenade"] = 1f / 40f,
        ["180L"] = 12f / 30f,
        ["180R"] = 12f / 30f,
        ["dieback1"] = 51f / 30f,
        ["dieforward"] = 30f / 30f,
        ["diesimple"] = 51f / 30f,
        ["diebackwards"] = 22f / 30f,
        ["dieheadshot"] = 51f / 30f,
        ["diegutshot"] = 51f / 30f,
        ["grab_scientist"] = 100f / 35f,
        ["standing_mp5_blend01"] = 12f / 30f,
        ["standing_mp5_blend02"] = 12f / 30f,
        ["crouching_mp5_blend01"] = 12f / 30f,
        ["crouching_mp5_blend02"] = 12f / 30f
    };

    private static readonly string[] Looping =
    {
        "idle1", "idle2", "combatidle", "crouching_idle", "crouching_wait",
        "walk1", "run", "limpingwalk", "limpingrun"
    };

    private static readonly string[] Gaits = { "walk1", "run", "limpingwalk", "limpingrun" };

    private static readonly Dictionary<string, (int Frame, string Sound)[]> SoundEvents = new()
    {
        ["frontkick"] = new[] { (1, "shock_trooper_attack") },
        ["dieback1"] = new[] { (1, "shock_trooper_die1") },
        ["dieforward"] = new[] { (1, "shock_trooper_die2") },
        ["diesimple"] = new[] { (1, "shock_trooper_die3") },
        ["diebackwards"] = new[] { (1, "shock_trooper_die4") },
        ["dieheadshot"] = new[] { (1, "shock_trooper_die3") },
        ["diegutshot"] = new[] { (1, "shock_trooper_die3") }
    };

    private static readonly Dictionary<string, int> Span = new()
    {
        ["frontkick"] = 36,
        ["dieback1"] = 51, ["dieforward"] = 30, ["diesimple"] = 51,
        ["diebackwards"] = 22, ["dieheadshot"] = 51, ["diegutshot"] = 51
    };

    [MenuItem("GPhys/Author Shock Trooper Assets")]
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
            Debug.Log("Shock Trooper assets authored.");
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
                 { ("ShockBeamTexture", true), ("ShockMuzzleFlash", false),
                   ("ShockFlare", false), ("ShockGlow", false),
                   ("SporeBurst", false), ("SporeBurstSmall", false), ("SporeSpit", false) })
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
        Require(shader && !ShaderUtil.ShaderHasError(shader), "The Shock Trooper sprite graph was unavailable.");

        MakeMaterial(BeamMaterial, "ShockBeamTexture", 2f);
        MakeMaterial(FlareMaterial, "ShockFlare", 0f);
        MakeMaterial(MuzzleMaterial, "ShockMuzzleFlash", 0f);
        MakeMaterial(GlowMaterial, "ShockGlow", 0f);
        MakeMaterial(SporeBurstMaterial, "SporeBurst", 0f);
        MakeMaterial(SporeBurstSmallMaterial, "SporeBurstSmall", 0f);
        MakeMaterial(SporeSpitMaterial, "SporeSpit", 0f);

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
        const string root = "strooper.qc_skeleton/Bip01";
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
            agent.stoppingDistance = .8f;
            agent.acceleration = 8f;
            agent.angularSpeed = 480f;
            agent.updateRotation = false;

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
            voice.maxDistance = 90f;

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
