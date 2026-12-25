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
using GPhys.Types;
using GPhys.Types.Objects.RaceX.PitFamily;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityObject = UnityEngine.Object;

public static class PitwormFixture
{
    private const string Key = "GPhys.TestPitworm";
    private const string Output = "PitwormOutput";

    public static void Begin()
    {
        PitwormAssets.Configure();
        VerifyScriptedTimings();
        VerifySoundEvents();
        BuildFixtureBundle(Output);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void VerifyScriptedTimings()
    {
        foreach (string file in Directory.GetFiles(PitwormAssets.Model, "pit_worm_up.qc_skeleton_*Action.anim"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            name = name.Substring("pit_worm_up.qc_skeleton_".Length);
            name = name.Substring(0, name.Length - "Action".Length);

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file.Replace('\\', '/'));
            var state = PitwormAssets.StateFor(name);
            Require(state != null, $"The controller has no {name} state.");
            float runtime = Pitworm.ScriptDuration(name, clip.length);
            float authored = state.speed > 0f ? clip.length / state.speed : clip.length;
            Require(Mathf.Abs(runtime - authored) < 1e-4f,
                $"{name}: the runtime expects {runtime:0.####}s but the controller plays {authored:0.####}s.");
            Require(Pitworm.LoopingSequence(name) == clip.isLooping,
                $"{name}: the runtime and the clip disagree about looping.");
        }
    }

    private static void VerifySoundEvents()
    {
        foreach (string name in new[] { "scream", "flinch1", "flinch2", "death" })
        {
            string file = $"{PitwormAssets.Model}pit_worm_up.qc_skeleton_{name}Action.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file);
            Require(clip, $"Missing {name}.");
            var events = AnimationUtility.GetAnimationEvents(clip);
            Require(events.Length == 1, $"{name} should carry one sound event, has {events.Length}.");
            Require(events[0].functionName == "PlayAnimSound",
                $"{name} has an event calling {events[0].functionName}.");
            Require(!string.IsNullOrEmpty(events[0].stringParameter),
                $"{name} has a sound event with no clip name.");
        }
    }

    private static void BuildFixtureBundle(string folder)
    {
        string output = Path.GetFullPath(folder);
        Directory.CreateDirectory(output);
        const string root = "Assets/BundledAssets/GPhys";
        var assets = AssetDatabase.FindAssets("", new[] { root })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => !AssetDatabase.IsValidFolder(path) && AssetDatabase.GetImplicitAssetBundleName(path) == "gphys")
            .Distinct().ToArray();
        foreach (string path in new[]
        {
            PitwormAssets.Prefab, PitwormAssets.Controller, PitwormAssets.SpriteGraph,
            PitwormAssets.BeamMaterial, PitwormAssets.GlowMaterial
        })
            Require(assets.Contains(path), $"{path} is missing its gphys bundle assignment.");
        var manifest = BuildPipeline.BuildAssetBundles(output, new[]
        {
            new AssetBundleBuild { assetBundleName = "gphys", assetNames = assets }
        }, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        Require(manifest && manifest.GetAllAssetBundles().SequenceEqual(new[] { "gphys" }),
            "The fixture must package a single gphys bundle.");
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
            Require(bundle && bundle.LoadAsset<GameObject>("Pitworm_P"),
                "The packed Pit Worm assets could not load.");
            GPhys.Plugin.Instance.NPCBundle = bundle;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -.15f, 3f);
            floor.transform.localScale = new Vector3(12f, .3f, 20f);
            floor.GetComponent<Renderer>().material.color = new Color(.32f, .34f, .3f);
            var sun = new GameObject("Test lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(52f, -28f, 0f);

            var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Box, size = Vector3.one, transform = floor.transform.localToWorldMatrix }
            }, new Bounds(Vector3.forward * 3f, new Vector3(14f, 6f, 24f)), Vector3.zero, Quaternion.identity);
            var nav = NavMesh.AddNavMeshData(data);
            new GameObject("Test listener").AddComponent<AudioListener>();

            var worm = UnityObject.Instantiate(bundle.LoadAsset<GameObject>("Pitworm_P")).AddComponent<Pitworm>();
            worm.transform.position = new Vector3(0f, 1.1f, 0f);

            var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            var health = target.AddComponent<GTHealth>();
            health.currentHealth = 1000f;
            GTHealth.Instance = health;
            GorillaLocomotion.GTPlayer.Instance.headCollider = target.GetComponent<Collider>();
            target.SetActive(false);

            Time.captureFramerate = 30;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            await Awaitable.NextFrameAsync();

            var animator = worm.GetComponentInChildren<Animator>();
            Require(animator.runtimeAnimatorController, "The Pit Worm shipped without its controller.");
            Require(animator.runtimeAnimatorController.animationClips.Count(clip => clip.isLooping &&
                (clip.name.EndsWith("_idleAction", StringComparison.Ordinal) ||
                 clip.name.EndsWith("_idle2Action", StringComparison.Ordinal))) == 2,
                "The idle clips were not packaged as loops.");

            var heard = new HashSet<string>();
            var probe = animator.gameObject.AddComponent<AnimSoundProbe>();
            probe.heard = heard;

            var think = typeof(Pitworm).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            var torso = typeof(Pitworm).GetField("torsoYaw", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(think != null && torso != null, "Pitworm's members moved.");
            float spawnY = worm.transform.position.y;
            for (int i = 0; i < Pitworm.LevelCount; i++)
                Require(Mathf.Abs(worm.LevelHeight(i) - spawnY) < .01f, "A sandbox level moved below its placed base.");
            float[] nodeHeights = { 6.6f, 7.2f, 8.2f, 10.15f };

            var claw = animator.GetComponentsInChildren<Transform>().FirstOrDefault(bone => bone.name == "Bone33");
            Require(claw, "The fixture could not find the animated claw.");
            var eyeJoint = animator.GetComponentsInChildren<Transform>().FirstOrDefault(bone => bone.name == "Head");
            Require(eyeJoint, "The fixture could not find the eye joint.");
            var eyeRotation = eyeJoint.localRotation;
            var states = new HashSet<string>();
            bool sawBeam = false, sawEyeGlow = false, heardByEar = false;
            float startY = worm.transform.position.y;
            float healthBeforeSwipe = 0f;
            bool rode = false;

            for (int frame = 0; frame < 620; frame++)
            {
                switch (frame)
                {
                    case 30:
                        worm.HearSound(worm.transform.position + worm.transform.right * 4f + Vector3.forward * 3f);
                        break;
                    case 90: worm.ForceChangeState("Scream"); break;
                    case 170:
                        target.transform.position = worm.EyePosition() + new Vector3(3f, 0f, 12f);
                        Physics.SyncTransforms();
                        target.SetActive(true);
                        Require(worm.Look() == target.transform, "The local player was not acquired from the eye.");
                        break;
                    case 280:
                        Require(health.currentHealth < 1000f, "The swept eye beam did not damage the local player.");
                        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        wall.transform.position = Vector3.Lerp(worm.EyePosition(), target.transform.position, .5f);
                        wall.transform.localScale = new Vector3(8f, 8f, .25f);
                        Physics.SyncTransforms();
                        Require(!worm.CanSee(target.transform), "An intervening wall did not block eye visibility.");
                        var toTarget = target.transform.position - worm.EyePosition();
                        Require(worm.Trace(worm.EyePosition(), toTarget.normalized, toTarget.magnitude, .16f, out _,
                            wallsOnly: true), "The swept claw trace did not see the wall.");
                        UnityObject.Destroy(wall);
                        break;
                    case 200: worm.ForceChangeState("EyeBlast"); break;
                    case 300:
                        healthBeforeSwipe = health.currentHealth;
                        worm.ForceChangeState("Swipe");
                        break;
                    case 365:
                        Require(health.currentHealth < healthBeforeSwipe, "The swipe did not damage the player in its claw path.");
                        target.transform.position = worm.EyePosition() + new Vector3(3f, 0f, 12f);
                        break;
                    case 380: worm.ForceChangeState("Swipe"); break;
                    case 440:
                        worm.ForceChangeState("Idle");
                        worm.SetLevelHeights(nodeHeights);
                        worm.TakeDamage(300f, GTHealth.DamageType.Bullet, "fixture");
                        break;
                    case 500: worm.ForceChangeState("EyeBlast"); break;
                    case 560: worm.TakeDamage(500f, GTHealth.DamageType.Bullet, "fixture"); break;
                }

                if (frame >= 300 && frame < 365)
                {
                    target.transform.position = claw.position;
                    Physics.SyncTransforms();
                }
                if (frame >= 170 && frame % 3 == 0 && worm.canThink) think.Invoke(worm, null);
                if (frame < 560)
                    Require(Quaternion.Angle(eyeRotation, eyeJoint.localRotation) < .5f,
                        "Aim rolled the eye independently of its face.");

                if (Mathf.Abs(worm.transform.position.y - startY) > .05f) rode = true;
                if (GameObject.Find("GoldSrcBeam")) sawBeam = true;
                if (GameObject.Find("PitwormEyeGlow")) sawEyeGlow = true;
                if (frame == 60 && Mathf.Abs((float)torso.GetValue(worm)) > .5f) heardByEar = true;

                states.Add(worm.GetCurrentState());
                var bounds = new Bounds(worm.transform.position, Vector3.zero);
                foreach (var surface in worm.GetComponentsInChildren<Renderer>())
                    bounds.Encapsulate(surface.bounds);
                var focus = bounds.center;
                float reach = Mathf.Max(bounds.extents.magnitude, 2f);
                var view = focus + new Vector3(1.1f, .35f, 1.1f) * reach;
                frames.Capture(view, Quaternion.LookRotation(focus - view));
                await Awaitable.NextFrameAsync();
            }

            string seen = string.Join(", ", states.OrderBy(value => value));
            Require(states.IsSupersetOf(new[] { "Idle", "Scream", "EyeBlast", "Swipe", "Dead" }),
                $"Missing activities. Saw: {seen}.");
            Require(sawBeam, "The eye blast never drew its beam.");
            Require(sawEyeGlow, "The eye blast never lit the eye.");
            Require(heardByEar, "Hearing a sound never turned the worm.");
            Require(rode, "The worm never rode between its levels.");
            Require(worm.IsDead, "The Pit Worm survived eight hundred points of damage.");
            Debug.Log($"Pit Worm activities: {seen}. Local player health: {health.currentHealth}.");

            nav.Remove();
            UnityObject.Destroy(data);
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            EditorApplication.Exit(0);

            void Drive(NavMeshAgent agent, float speed, Vector3 destination)
            {
                if (!agent || !agent.enabled || !agent.isOnNavMesh) return;
                agent.speed = speed;
                agent.isStopped = false;
                agent.SetDestination(destination);
            }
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

public sealed class WormTarget : GNPC
{
    public override Vector3 WorldSpaceCenter() => transform.position;
}

public sealed class AnimSoundProbe : MonoBehaviour
{
    internal HashSet<string> heard;

    private void PlayAnimSound(string sound)
    {
        heard?.Add(sound);
    }
}
