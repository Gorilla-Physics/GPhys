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

public static class GenewormAssets
{
    internal const string Model = "Assets/BundledAssets/GPhys/Models/bettergeneworm/";
    internal const string Controller = Model + "geneworm_controller.controller";
    internal const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/Geneworm_P.prefab";
    private const string ClipPrefix = "geneworm.qc_skeleton_";
    internal const string Effects = Model + "Effects/";
    internal const string SpriteGraph = Effects + "GeneWorm Sprite.shadergraph";
    internal static readonly (string Material, string Texture, int Columns, int Rows, bool Repeat)[] Sprites =
    {
        ("geneworm cloud.mat", "GeneWormCloud", 4, 4, false),
        ("geneworm orfice.mat", "GeneWormOrifice", 5, 5, false),
        ("geneworm spit.mat", "GeneWormSpit", 2, 2, false),
        ("geneworm teleport.mat", "GeneWormTeleport", 5, 5, false),
        ("geneworm beam.mat", "GeneWormBeam", 1, 1, true),
        ("geneworm spark.mat", "GeneWormSpark", 4, 3, false)
    };

    internal const float Unit = .019f;
    private const float HullRadius = 430f * Unit;
    private const float HullHeight = 690f * Unit;

    private static readonly Dictionary<string, float> Durations = new()
    {
        ["idle"] = 120f / 30f,
        ["idlepain"] = 120f / 35f,
        ["idlepain2"] = 120f / 45f,
        ["idlepain3"] = 120f / 60f,
        ["melee1"] = 74f / 45f,
        ["melee2"] = 90f / 35f,
        ["melee3"] = 50f / 27f,
        ["dattack1"] = 132f / 25f,
        ["dattack2"] = 132f / 25f,
        ["dattack3"] = 132f / 25f,
        ["eyepain1"] = 60f / 28f,
        ["eyepain2"] = 60f / 28f,
        ["bigpain1"] = 75f / 30f,
        ["bigpain2"] = 140f / 20f,
        ["bigpain3"] = 130f / 23f,
        ["bigpain4"] = 165f / 25f,
        ["mad"] = 60f / 35f,
        ["scream1"] = 132f / 25f,
        ["scream2"] = 132f / 25f,
        ["death"] = 163f / 8f,
        ["entry"] = 180f / 13f
    };

    private static readonly string[] Looping = { "idle", "idlepain", "idlepain2", "idlepain3" };

    private static readonly string[] Gaits =
    {
        "idle", "melee1", "melee2", "melee3", "dattack1", "death", "entry", "mad"
    };

    private static readonly Dictionary<string, (int Frame, string Sound)[]> SoundEvents = new()
    {
        ["melee1"] = new[] { (1, "geneworm_attack_mounted_gun") },
        ["melee2"] = new[] { (1, "geneworm_attack_mounted_rocket") },
        ["melee3"] = new[] { (1, "geneworm_big_attack_forward") },
        ["dattack1"] = new[] { (1, "geneworm_beam_attack") },
        ["dattack2"] = new[] { (1, "geneworm_beam_attack") },
        ["dattack3"] = new[] { (1, "geneworm_beam_attack") },
        ["eyepain1"] = new[] { (1, "geneworm_shot_in_eye") },
        ["eyepain2"] = new[] { (1, "geneworm_shot_in_eye") },
        ["bigpain1"] = new[] { (1, "geneworm_final_pain1") },
        ["bigpain2"] = new[] { (1, "geneworm_final_pain2") },
        ["bigpain3"] = new[] { (1, "geneworm_final_pain3") },
        ["bigpain4"] = new[] { (1, "geneworm_final_pain4") },
        ["death"] = new[] { (1, "geneworm_death") },
        ["entry"] = new[] { (1, "geneworm_entry") }
    };

    private static readonly Dictionary<string, int> Span = new()
    {
        ["melee1"] = 74, ["melee2"] = 90, ["melee3"] = 50,
        ["dattack1"] = 132, ["dattack2"] = 132, ["dattack3"] = 132,
        ["eyepain1"] = 60, ["eyepain2"] = 60,
        ["bigpain1"] = 75, ["bigpain2"] = 140, ["bigpain3"] = 130, ["bigpain4"] = 165,
        ["death"] = 163, ["entry"] = 180
    };

    [MenuItem("GPhys/Author Gene Worm Assets")]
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
            Debug.Log("Gene Worm assets authored.");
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
        foreach (var (_, sprite, _, _, repeat) in Sprites)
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

        foreach (var (material, texture, columns, rows, _) in Sprites)
            MakeMaterial(Effects + material, texture, columns, rows);

        void MakeMaterial(string path, string texture, int columns, int rows)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                Require(shader && !ShaderUtil.ShaderHasError(shader),
                    $"{path} does not exist and the Gene Worm sprite graph was unavailable to make it.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            if (!material.shader || ShaderUtil.ShaderHasError(material.shader))
            {
                Debug.LogWarning($"{path} points at a sprite shader that is not in the project; " +
                    "falling back to the Gene Worm sprite graph.");
                Require(shader && !ShaderUtil.ShaderHasError(shader),
                    $"{path} has no working sprite shader and no fallback.");
                material.shader = shader;
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Texture2D>(Effects + texture + ".png");
            Require(sprite, $"Missing sprite texture {texture}.png.");
            material.SetTexture("_Sprite", sprite);
            if (material.HasFloat("_FrameCount")) material.SetFloat("_FrameCount", columns);
            if (material.HasFloat("_FrameCount_Y")) material.SetFloat("_FrameCount_Y", rows);
            if (material.HasFloat("_ScrollSpeed")) material.SetFloat("_ScrollSpeed", 0f);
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

        foreach (var entry in machine.states.ToArray())
            if (!found.Contains(entry.state.name))
                machine.RemoveState(entry.state);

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
        const string root = "geneworm.qc_skeleton/Master";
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
            if (!animator)
            {
                var rig = root.transform.childCount > 0 ? root.transform.GetChild(0).gameObject : root;
                animator = rig.AddComponent<Animator>();
            }
            Require(animator, "Geneworm_P has no rig to animate.");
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
