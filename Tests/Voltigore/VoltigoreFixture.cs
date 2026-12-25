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
using GPhys.Types.Objects.RaceX.ShockFamily.Heavy;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class VoltigoreFixture
{
    private const string Key = "GPhys.TestVoltigore";
    private const string Output = "VoltigoreOutput";

    public static void Begin()
    {
        VoltigoreAssets.Configure();
        VerifyScriptedTimings();
        VerifySoundEvents();
        BuildFixtureBundle(Output);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void VerifyScriptedTimings()
    {
        foreach (var (prefix, controller) in new[]
                 { ("voltigore", VoltigoreAssets.Controller), ("baby_voltigore", VoltigoreAssets.BabyController) })
        {
            string clipPrefix = prefix + ".qc_skeleton_";
            foreach (string file in Directory.GetFiles(VoltigoreAssets.Model, prefix + ".qc_skeleton_*Action.anim"))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (prefix == "voltigore" && name.StartsWith("baby_", StringComparison.Ordinal)) continue;
                name = name.Substring(clipPrefix.Length);
                name = name.Substring(0, name.Length - "Action".Length);

                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file.Replace('\\', '/'));
                var state = VoltigoreAssets.StateFor(controller, name);
                Require(state != null, $"{prefix}'s controller has no {name} state.");
                float runtime = VoltigoreFamily.ScriptDuration(name, clip.length);
                float authored = state.speed > 0f ? clip.length / state.speed : clip.length;
                Require(Mathf.Abs(runtime - authored) < 1e-4f,
                    $"{prefix} {name}: the runtime expects {runtime:0.####}s but the controller plays {authored:0.####}s.");
                Require(VoltigoreFamily.LoopingSequence(name) == clip.isLooping,
                    $"{prefix} {name}: the runtime and the clip disagree about looping.");
            }
        }
    }

    private static void VerifySoundEvents()
    {
        foreach (string prefix in new[] { "voltigore", "baby_voltigore" })
            foreach (var (clipName, expected) in new[] { ("walk", 4), ("run", 4) })
            {
                string file = $"{VoltigoreAssets.Model}{prefix}.qc_skeleton_{clipName}Action.anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file);
                Require(clip, $"Missing {prefix} {clipName}.");
                var events = AnimationUtility.GetAnimationEvents(clip);
                Require(events.Length == expected,
                    $"{prefix} {clipName} should carry {expected} sound events, has {events.Length}.");
                foreach (var entry in events)
                {
                    Require(entry.functionName == "PlayAnimSound",
                        $"{prefix} {clipName} has an event calling {entry.functionName}.");
                    Require(!string.IsNullOrEmpty(entry.stringParameter),
                        $"{prefix} {clipName} has a sound event with no clip name.");
                    Require(entry.time >= 0f && entry.time <= clip.length + 1e-4f,
                        $"{prefix} {clipName} has an event at {entry.time:0.###}s, outside the clip.");
                }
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
            VoltigoreAssets.Prefab, VoltigoreAssets.BabyPrefab, VoltigoreAssets.SpriteGraph,
            VoltigoreAssets.Controller, VoltigoreAssets.BabyController,
            VoltigoreAssets.BeamMaterial, VoltigoreAssets.CoreMaterial, VoltigoreAssets.SparkMaterial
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
            Require(bundle && bundle.LoadAsset<GameObject>("Voltigore_P") && bundle.LoadAsset<GameObject>("VoltigoreBaby_P"),
                "The packed Voltigore assets could not load.");
            Require(bundle.LoadAsset<Material>("Voltigore Beam") && bundle.LoadAsset<Material>("Voltigore Bolt Core"),
                "The packed beam or bolt-core material could not load.");
            GPhys.Plugin.Instance.NPCBundle = bundle;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -.15f, 6f);
            floor.transform.localScale = new Vector3(20f, .3f, 40f);
            floor.GetComponent<Renderer>().material.color = new Color(.3f, .32f, .36f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(-4f, 1.5f, 6f);
            wall.transform.localScale = new Vector3(.4f, 3f, 40f);
            wall.GetComponent<Renderer>().material.color = new Color(.26f, .28f, .3f);
            var sun = new GameObject("Test lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Box, size = Vector3.one, transform = floor.transform.localToWorldMatrix }
            }, new Bounds(Vector3.forward * 6f, new Vector3(24f, 8f, 44f)), Vector3.zero, Quaternion.identity);
            var nav = NavMesh.AddNavMeshData(data);
            new GameObject("Test listener").AddComponent<AudioListener>();

            var adult = Object.Instantiate(bundle.LoadAsset<GameObject>("Voltigore_P")).AddComponent<Voltigore>();
            var baby = Object.Instantiate(bundle.LoadAsset<GameObject>("VoltigoreBaby_P")).AddComponent<BabyVoltigore>();

            var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            target.transform.position = Vector3.forward * 12f + Vector3.up;
            var victim = target.AddComponent<VoltigoreTarget>();
            victim.maxHealth = 4000f;
            target.SetActive(false);

            Time.captureFramerate = 30;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            await Awaitable.NextFrameAsync();

            foreach (var (npc, label) in new (VoltigoreFamily, string)[] { (adult, "Voltigore"), (baby, "Baby Voltigore") })
            {
                var animator = npc.GetComponentInChildren<Animator>();
                Require(animator.runtimeAnimatorController, $"{label} shipped without its controller.");
                Require(animator.runtimeAnimatorController.animationClips.Count(clip => clip.isLooping &&
                    (clip.name.EndsWith("_walkAction", StringComparison.Ordinal) ||
                     clip.name.EndsWith("_runAction", StringComparison.Ordinal))) == 2,
                    $"{label}'s gait clips were not packaged as loops.");
            }

            var adultAgent = adult.GetComponent<NavMeshAgent>();
            var babyAgent = baby.GetComponent<NavMeshAgent>();
            adultAgent.enabled = true;
            babyAgent.enabled = true;
            adultAgent.Warp(Vector3.zero);
            babyAgent.Warp(new Vector3(2.5f, 0f, 0f));

            var think = typeof(VoltigoreFamily).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(think != null, "VoltigoreFamily.Think moved.");

            var adultStates = new HashSet<string>();
            var babyStates = new HashSet<string>();
            bool sawCore = false, sawArc = false;
            var heardSounds = new HashSet<string>();
            foreach (var npc in new VoltigoreFamily[] { adult, baby })
            {
                var relayHost = npc.GetComponentInChildren<Animator>().gameObject;
                var probe = relayHost.AddComponent<AnimSoundProbe>();
                probe.heard = heardSounds;
            }

            for (int frame = 0; frame < 900; frame++)
            {
                switch (frame)
                {
                    case 5:
                        Drive(adultAgent, Voltigore.Walk, Vector3.forward * 2.5f);
                        Drive(babyAgent, BabyVoltigore.Walk, new Vector3(2.5f, 0f, 2.5f));
                        break;
                    case 110:
                        Drive(adultAgent, Voltigore.Run, Vector3.forward * 7f);
                        Drive(babyAgent, BabyVoltigore.Run, new Vector3(2.5f, 0f, 7f));
                        break;
                    case 190: adult.ForceChangeState("TurnLeft"); baby.ForceChangeState("TurnRight"); break;
                    case 260: target.SetActive(true); break;
                    case 300: adult.ForceChangeState("Shock"); break;
                    case 480: adult.ForceChangeState("Melee"); break;
                    case 560: baby.ForceChangeState("Melee"); break;
                    case 640: adult.ForceChangeState("VictorySniff"); break;
                    case 760: baby.TakeDamage(1000f, GTHealth.DamageType.Slash, "fixture"); break;
                    case 800: adult.TakeDamage(10000f, GTHealth.DamageType.Slash, "fixture"); break;
                }

                if (frame >= 260 && frame % 3 == 0)
                {
                    if (adult.canThink) think.Invoke(adult, null);
                    if (baby.canThink) think.Invoke(baby, null);
                }

                if (frame >= 440 && frame < 640 && frame % 30 == 0)
                {
                    target.transform.position = adult.transform.position + adult.transform.forward * 1.6f + Vector3.up * .5f;
                    Physics.SyncTransforms();
                }

                adultStates.Add(adult.GetCurrentState());
                babyStates.Add(baby.GetCurrentState());

                var bolt = GameObject.Find("VoltigoreChargedBolt");
                if (bolt)
                {
                    var core = bolt.transform.Find("Core");
                    if (core && core.TryGetComponent<Renderer>(out var coreRenderer) &&
                        coreRenderer.enabled && coreRenderer.sharedMaterial)
                        sawCore = true;
                    foreach (var line in bolt.GetComponentsInChildren<LineRenderer>())
                        if (line.enabled && line.positionCount > 2) sawArc = true;
                }

                var subject = adult ? adult.transform : baby.transform;
                var focus = subject.position + Vector3.up * .85f + subject.forward * .5f;
                var view = focus + new Vector3(3.3f, .95f, 1.9f);
                frames.Capture(view, Quaternion.LookRotation(focus - view));
                await Awaitable.NextFrameAsync();
            }

            string adultSeen = string.Join(", ", adultStates.OrderBy(value => value));
            string babySeen = string.Join(", ", babyStates.OrderBy(value => value));
            Require(adultStates.IsSupersetOf(new[] { "Walk", "Run", "Shock", "Melee", "Dead" }),
                $"The Voltigore missed activities. Saw: {adultSeen}.");
            Require(babyStates.IsSupersetOf(new[] { "Walk", "Run", "Melee", "Dead" }),
                $"The Baby Voltigore missed activities. Saw: {babySeen}.");
            Require(victim.CurrentHealth < victim.maxHealth,
                $"Neither Voltigore damaged the target (health {victim.CurrentHealth}/{victim.maxHealth}).");
            Require(adult.IsDead && baby.IsDead, "A Voltigore survived its killing blow.");
            Require(sawCore, "The charged bolt never showed its sprite core.");
            Require(sawArc, "The charged bolt never threw a lightning arc.");
            Require(heardSounds.Count > 0,
                "The gaits never fired a footstep or run-grunt animation event.");
            Require(heardSounds.Any(sound => sound.Contains("footstep")),
                "No footstep event fired. Heard: " + string.Join(", ", heardSounds));
            Require(heardSounds.Any(sound => sound.Contains("run_grunt")),
                "No run-grunt event fired. Heard: " + string.Join(", ", heardSounds));
            Debug.Log("Gait sound events heard: " + string.Join(", ", heardSounds.OrderBy(v => v)));
            Debug.Log($"Voltigore: {adultSeen}. Baby: {babySeen}. Target took {victim.maxHealth - victim.CurrentHealth} damage.");

            nav.Remove();
            Object.Destroy(data);
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            EditorApplication.Exit(0);

            void Drive(NavMeshAgent agent, float speed, Vector3 destination)
            {
                agent.speed = speed;
                agent.isStopped = false;
                Require(agent.SetDestination(destination), "A locomotion route was unavailable.");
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

public sealed class VoltigoreTarget : GNPC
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
