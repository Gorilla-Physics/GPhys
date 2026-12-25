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
using GPhys.Types.Objects.RaceX.ShockFamily;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class ShockroachFixture
{
    private const string Key = "GPhys.TestShockroach";
    private const string Output = "ShockroachOutput";

    public static void Begin()
    {
        ShockroachAssets.Configure();
        VerifyScriptedTimings();
        VerifySoundEvents();
        BuildFixtureBundle(Output);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void VerifyScriptedTimings()
    {
        foreach (string file in Directory.GetFiles(ShockroachAssets.Model, "w_shock_rifle.qc_skeleton_*Action.anim"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            name = name.Substring("w_shock_rifle.qc_skeleton_".Length);
            name = name.Substring(0, name.Length - "Action".Length);

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file.Replace('\\', '/'));
            var state = ShockroachAssets.StateFor(name);
            Require(state != null, $"The controller has no {name} state.");
            float runtime = Shockroach.ScriptDuration(name, clip.length);
            float authored = state.speed > 0f ? clip.length / state.speed : clip.length;
            Require(Mathf.Abs(runtime - authored) < 1e-4f,
                $"{name}: the runtime expects {runtime:0.####}s but the controller plays {authored:0.####}s.");
            Require(Shockroach.LoopingSequence(name) == clip.isLooping,
                $"{name}: the runtime and the clip disagree about looping.");
        }
    }

    private static void VerifySoundEvents()
    {
        foreach (string name in new[]
                 { "idle1", "idle2", "idle3", "walk", "run", "angry", "flinch", "dieback",
                   "jump", "jump_variation1", "jump_variation2" })
        {
            string file = $"{ShockroachAssets.Model}w_shock_rifle.qc_skeleton_{name}Action.anim";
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
        foreach (string path in new[] { ShockroachAssets.Prefab, ShockroachAssets.Controller })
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
            Require(bundle && bundle.LoadAsset<GameObject>("Shockroach_P"),
                "The packed Shock Roach assets could not load.");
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

            var roach = Object.Instantiate(bundle.LoadAsset<GameObject>("Shockroach_P")).AddComponent<Shockroach>();
            roach.transform.position = Vector3.zero;

            var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            target.transform.localScale = new Vector3(.35f, .35f, .35f);
            target.transform.position = Vector3.forward * 2.9f + Vector3.up * .18f;
            var victim = target.AddComponent<RoachBiteTarget>();
            victim.maxHealth = 400f;
            target.SetActive(false);

            Time.captureFramerate = 30;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            await Awaitable.NextFrameAsync();

            var animator = roach.GetComponentInChildren<Animator>();
            Require(animator.runtimeAnimatorController, "The Shock Roach shipped without its controller.");
            Require(animator.runtimeAnimatorController.animationClips.Count(clip => clip.isLooping &&
                (clip.name.EndsWith("_walkAction", StringComparison.Ordinal) ||
                 clip.name.EndsWith("_runAction", StringComparison.Ordinal))) == 2,
                "The gait clips were not packaged as loops.");

            var heard = new HashSet<string>();
            var probe = animator.gameObject.AddComponent<AnimSoundProbe>();
            probe.heard = heard;

            var think = typeof(Shockroach).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            var agentField = typeof(Shockroach).GetField("agent", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(think != null && agentField != null, "Shockroach.Think or its agent field moved.");

            var states = new HashSet<string>();
            bool damagedDuringGrace = false;

            for (int frame = 0; frame < 650; frame++)
            {
                var agent = (NavMeshAgent)agentField.GetValue(roach);

                switch (frame)
                {
                    case 20:
                        float before = roach.CurrentHealth;
                        roach.TakeDamage(5f, GTHealth.DamageType.Slash, "fixture");
                        damagedDuringGrace = roach.CurrentHealth < before;
                        break;
                    case 80: Drive(agent, Shockroach.WalkSpeed, Vector3.forward * 1.2f); break;
                    case 170: Drive(agent, Shockroach.RunSpeed, Vector3.forward * 2.4f); break;
                    case 260: target.SetActive(true); break;
                    case 300: roach.ForceChangeState("Leap"); break;
                    case 400: roach.ForceChangeState("Leap"); break;
                    case 480: roach.TakeDamage(2f, GTHealth.DamageType.Slash, "fixture"); break;
                    case 590: roach.TakeDamage(500f, GTHealth.DamageType.Slash, "fixture"); break;
                }

                if (frame >= 260 && frame % 3 == 0 && roach.canThink) think.Invoke(roach, null);

                if (frame >= 280 && frame < 470 && frame % 40 == 0)
                {
                    target.transform.position = roach.transform.position +
                        roach.transform.forward * .45f + Vector3.up * .18f;
                    Physics.SyncTransforms();
                }

                states.Add(roach.GetCurrentState());
                var focus = roach.transform.position + Vector3.up * .22f;
                var view = focus + new Vector3(1.25f, .75f, .95f);
                frames.Capture(view, Quaternion.LookRotation(focus - view));
                await Awaitable.NextFrameAsync();
            }

            string seen = string.Join(", ", states.OrderBy(value => value));
            Require(!damagedDuringGrace, "The Shock Roach took damage inside its two-second spawn grace.");
            Require(states.IsSupersetOf(new[] { "Walk", "Run", "Leap", "Dead" }),
                $"Missing activities. Saw: {seen}.");
            Require(heard.Count > 0, "The Shock Roach never fired a sound event.");
            Require(heard.Any(sound => sound.Contains("jump")),
                "The leap never fired its sound event. Heard: " + string.Join(", ", heard));
            Require(victim.CurrentHealth < victim.maxHealth,
                $"The leap never landed its touch attack (target {victim.CurrentHealth}/{victim.maxHealth}).");
            Require(heard.Contains("shock_bite") || victim.CurrentHealth < victim.maxHealth,
                "The touch attack landed without its bite sound.");
            Require(roach.IsDead, "The Shock Roach survived five hundred points of damage.");
            Debug.Log($"Shock Roach activities: {seen}. Sounds heard: " +
                string.Join(", ", heard.OrderBy(v => v)) +
                $". Target at {victim.CurrentHealth}/{victim.maxHealth}.");

            nav.Remove();
            Object.Destroy(data);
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

public sealed class RoachBiteTarget : GNPC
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
