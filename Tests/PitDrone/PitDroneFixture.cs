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
using Object = UnityEngine.Object;

public static class PitDroneFixture
{
    private const string Key = "GPhys.TestPitDrone";
    private const string Output = "PitDroneOutput";

    public static void Begin()
    {
        PitDroneAssets.Configure();
        VerifyScriptedTimings();
        BuildFixtureBundle(Output);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void VerifyScriptedTimings()
    {
        foreach (string file in Directory.GetFiles(PitDroneAssets.Model, "*Action.anim"))
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file.Replace('\\', '/'));
            string name = Path.GetFileNameWithoutExtension(file);
            name = name.Substring("pit_drone.qc_skeleton_".Length);
            name = name.Substring(0, name.Length - "Action".Length);
            var state = PitDroneAssets.StateFor(name);
            Require(state != null, $"The controller has no {name} state.");
            float runtime = PitDrone.ScriptDuration(name, clip.length);
            float authored = state.speed > 0f ? clip.length / state.speed : clip.length;
            Require(Mathf.Abs(runtime - authored) < 1e-4f,
                $"{name}: the runtime expects {runtime:0.####}s but the controller plays {authored:0.####}s.");
            Require(PitDrone.LoopingSequence(name) == clip.isLooping,
                $"{name}: the runtime and the clip disagree about looping.");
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
            PitDroneAssets.Prefab, PitDroneAssets.SpikePrefab, PitDroneAssets.SpriteGraph,
            PitDroneAssets.Controller, PitDroneAssets.TrailMaterial, PitDroneAssets.SpitMaterial,
            PitDroneAssets.SprayPrefab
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
            Require(bundle && bundle.LoadAsset<GameObject>("PitDrone_P") && bundle.LoadAsset<GameObject>("PitDroneSpike_P"),
                "The packed Pit Drone assets could not load.");
            Require(bundle.LoadAsset<Material>("PitDrone Spike Trail") && bundle.LoadAsset<GameObject>("PitDrone Spit Spray"),
                "The packed spike trail or spit spray could not load.");
            GPhys.Plugin.Instance.NPCBundle = bundle;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -.15f, 5f);
            floor.transform.localScale = new Vector3(16f, .3f, 34f);
            floor.GetComponent<Renderer>().material.color = new Color(.3f, .34f, .3f);
            var sun = new GameObject("Test lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.transform.rotation = Quaternion.Euler(53f, -25f, 0f);

            var data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource>
            {
                new() { shape = NavMeshBuildSourceShape.Box, size = Vector3.one, transform = floor.transform.localToWorldMatrix }
            }, new Bounds(Vector3.forward * 5f, new Vector3(18f, 6f, 36f)), Vector3.zero, Quaternion.identity);
            var nav = NavMesh.AddNavMeshData(data);

            var drone = Object.Instantiate(bundle.LoadAsset<GameObject>("PitDrone_P")).AddComponent<PitDrone>();
            var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            target.transform.position = Vector3.forward * 11f + Vector3.up;
            var victim = target.AddComponent<PitDroneTarget>();
            victim.maxHealth = 600f;
            target.SetActive(false);
            new GameObject("Test listener").AddComponent<AudioListener>();

            Time.captureFramerate = 30;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            await Awaitable.NextFrameAsync();

            var animator = drone.GetComponentInChildren<Animator>();
            Require(animator.runtimeAnimatorController, "The Pit Drone shipped without its controller.");
            Require(animator.runtimeAnimatorController.animationClips.Count(clip => clip.isLooping &&
                (clip.name.EndsWith("_walkAction", StringComparison.Ordinal) ||
                 clip.name.EndsWith("_runAction", StringComparison.Ordinal) ||
                 clip.name.EndsWith("_gallopAction", StringComparison.Ordinal))) == 3,
                "The gait clips were not packaged as loops.");
            VerifyWeaponBodygroup(drone);

            var agent = drone.GetComponent<NavMeshAgent>();
            agent.enabled = true;
            agent.Warp(Vector3.zero);

            var think = typeof(PitDrone).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            var ammo = typeof(PitDrone).GetProperty("AmmoLoaded",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Require(think != null && ammo != null, "The Pit Drone's Think or AmmoLoaded member moved.");

            drone.isBeingMindControlled = true;
            Require(drone.UsePossessedAbility(Vector3.forward, false), "Possessed primary did not start the native range action.");
            Require(drone.GetCurrentState() == "Spit" && drone.AmmoLoaded == 6,
                "Possessed primary skipped the range animation or fired immediately.");
            for (int frame = 0; frame < 8; frame++) await Awaitable.NextFrameAsync();
            Require(drone.AmmoLoaded == 6, "Possessed primary fired before the authored spike frame.");
            for (int frame = 0; frame < 7; frame++) await Awaitable.NextFrameAsync();
            Require(drone.AmmoLoaded == 5, "The authored spike frame did not spend exactly one spike.");
            Require(drone.UsePossessedAbility(Vector3.forward, true) && drone.GetCurrentState() == "Spit",
                "Reload interrupted the native spike sequence.");
            for (int frame = 0; frame < 32; frame++) await Awaitable.NextFrameAsync();
            Require(drone.UsePossessedAbility(Vector3.forward, true) && drone.GetCurrentState() == "Reload",
                "Possessed reload did not start the authored sequence.");
            for (int frame = 0; frame < 25; frame++) await Awaitable.NextFrameAsync();
            Require(drone.AmmoLoaded == 5, "Possessed reload refilled before the authored reload frame.");
            for (int frame = 0; frame < 13; frame++) await Awaitable.NextFrameAsync();
            Require(drone.AmmoLoaded == 6, "The authored reload frame did not refill the rack.");
            drone.isBeingMindControlled = false;
            await Awaitable.NextFrameAsync();
            Debug.Log("PASS possessed Pit Drone spike and reload use the native animation and impact frames.");

            var states = new HashSet<string>();
            int spikesFired = 0, lastAmmo = (int)ammo.GetValue(drone), reloads = 0;
            Require(lastAmmo == 6, $"The Pit Drone should spawn with a full rack, not {lastAmmo}.");

            for (int frame = 0; frame < 900; frame++)
            {
                switch (frame)
                {
                    case 5: Drive(PitDrone.WalkSpeed, Vector3.forward * 2f); break;
                    case 70: Drive(PitDrone.GallopSpeed, Vector3.forward * 4.5f); break;
                    case 125: Drive(PitDrone.RunSpeed, Vector3.forward * 7f); break;
                    case 170: drone.ForceChangeState("CounterJump"); break;
                    case 240: drone.ForceChangeState("HurtHop"); break;
                    case 300: target.SetActive(true); break;
                    case 740: drone.ForceChangeState("TailWhip"); break;
                    case 810: drone.ForceChangeState("Bite"); break;
                }

                if (frame >= 300 && frame % 3 == 0 && drone.canThink) think.Invoke(drone, null);

                int current = (int)ammo.GetValue(drone);
                if (current < lastAmmo) spikesFired += lastAmmo - current;
                else if (current > lastAmmo) reloads++;
                lastAmmo = current;

                if (frame >= 690 && frame % 30 == 0)
                {
                    target.transform.position = drone.transform.position + drone.transform.forward * .85f + Vector3.up * .3f;
                    Physics.SyncTransforms();
                }
                if (frame == 870) drone.TakeDamage(1000f, GTHealth.DamageType.Slash, "fixture");

                states.Add(drone.GetCurrentState());
                var focus = drone.transform.position + Vector3.up * .4f + drone.transform.forward * .3f;
                var view = focus + new Vector3(1.15f, .7f, .65f);
                frames.Capture(view, Quaternion.LookRotation(focus - view));
                await Awaitable.NextFrameAsync();
            }

            string seen = string.Join(", ", states.OrderBy(value => value));
            Require(states.IsSupersetOf(new[] { "Walk", "Gallop", "Run", "CounterJump", "HurtHop", "Spit", "Dead" }),
                $"Missing activities. Saw: {seen}.");
            Require(states.IsSupersetOf(new[] { "Bite", "TailWhip" }), $"Both melee attacks should run. Saw: {seen}.");
            Require(states.Contains("Reload"), $"The drone never emptied its rack and reloaded. Saw: {seen}.");
            Require(spikesFired >= 6, $"The Pit Drone should empty a full rack of six, but fired {spikesFired}.");
            Require(reloads > 0, "The Pit Drone never reloaded.");
            Require(victim.CurrentHealth < victim.maxHealth,
                $"The Pit Drone never damaged its target (health {victim.CurrentHealth}).");
            Require(drone.IsDead, "The Pit Drone survived a thousand points of damage.");
            Debug.Log($"Pit Drone: {spikesFired} spike(s), {reloads} reload(s), target at " +
                $"{victim.CurrentHealth}/{victim.maxHealth}. Activities: {seen}.");

            nav.Remove();
            Object.Destroy(data);
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            EditorApplication.Exit(0);

            void Drive(float speed, Vector3 destination)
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

    private static void VerifyWeaponBodygroup(PitDrone drone)
    {
        var horns = drone.GetComponentsInChildren<Renderer>(true)
            .Where(surface => surface.gameObject.name.StartsWith("pit_drone_horns", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Require(horns.Length == 6, $"Expected six horn submodels, found {horns.Length}.");
        var shown = horns.Where(surface => surface.enabled).ToArray();
        Require(shown.Length == 1 && shown[0].gameObject.name.EndsWith("01", StringComparison.Ordinal),
            "A full rack must show pit_drone_horns01 and nothing else, but showed: " +
            string.Join(", ", shown.Select(surface => surface.gameObject.name)));
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}

public sealed class PitDroneTarget : GNPC
{
    public override Vector3 WorldSpaceCenter() => transform.position;
}
