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

public static class ShockTrooperFixture
{
    private const string Key = "GPhys.TestShockTrooper";
    private const string Output = "ShockTrooperOutput";

    public static void Begin()
    {
        ShockTrooperAssets.Configure();
        VerifyScriptedTimings();
        VerifySoundEvents();
        BuildFixtureBundle(Output);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void VerifyScriptedTimings()
    {
        foreach (string file in Directory.GetFiles(ShockTrooperAssets.Model, "strooper.qc_skeleton_*Action.anim"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            name = name.Substring("strooper.qc_skeleton_".Length);
            name = name.Substring(0, name.Length - "Action".Length);

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file.Replace('\\', '/'));
            var state = ShockTrooperAssets.StateFor(name);
            Require(state != null, $"The controller has no {name} state.");
            float runtime = ShockTrooper.ScriptDuration(name, clip.length);
            float authored = state.speed > 0f ? clip.length / state.speed : clip.length;
            Require(Mathf.Abs(runtime - authored) < 1e-4f,
                $"{name}: the runtime expects {runtime:0.####}s but the controller plays {authored:0.####}s.");
            Require(ShockTrooper.LoopingSequence(name) == clip.isLooping,
                $"{name}: the runtime and the clip disagree about looping.");
        }
    }

    private static void VerifySoundEvents()
    {
        foreach (string name in new[]
                 { "frontkick", "dieback1", "dieforward", "diesimple",
                   "diebackwards", "dieheadshot", "diegutshot" })
        {
            string file = $"{ShockTrooperAssets.Model}strooper.qc_skeleton_{name}Action.anim";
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
            ShockTrooperAssets.Prefab, ShockTrooperAssets.Controller, ShockTrooperAssets.SpriteGraph,
            ShockTrooperAssets.BeamMaterial, ShockTrooperAssets.FlareMaterial,
            ShockTrooperAssets.MuzzleMaterial, ShockTrooperAssets.GlowMaterial,
            ShockTrooperAssets.SporeBurstMaterial, ShockTrooperAssets.SporeBurstSmallMaterial,
            ShockTrooperAssets.SporeSpitMaterial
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
            Require(bundle && bundle.LoadAsset<GameObject>("ShockTrooper_P"),
                "The packed Shock Trooper assets could not load.");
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

            var trooper = Object.Instantiate(bundle.LoadAsset<GameObject>("ShockTrooper_P")).AddComponent<ShockTrooper>();
            trooper.transform.position = Vector3.zero;

            var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            target.transform.localScale = new Vector3(.35f, .35f, .35f);
            target.transform.position = Vector3.forward * 2.9f + Vector3.up * .18f;
            var victim = target.AddComponent<TrooperBiteTarget>();
            victim.maxHealth = 400f;
            target.SetActive(false);

            Time.captureFramerate = 30;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            await Awaitable.NextFrameAsync();

            var animator = trooper.GetComponentInChildren<Animator>();
            Require(animator.runtimeAnimatorController, "The Shock Trooper shipped without its controller.");
            Require(animator.runtimeAnimatorController.animationClips.Count(clip => clip.isLooping &&
                (clip.name.EndsWith("_walk1Action", StringComparison.Ordinal) ||
                 clip.name.EndsWith("_runAction", StringComparison.Ordinal) ||
                 clip.name.EndsWith("_limpingwalkAction", StringComparison.Ordinal) ||
                 clip.name.EndsWith("_limpingrunAction", StringComparison.Ordinal))) == 4,
                "The gait clips were not packaged as loops.");

            var heard = new HashSet<string>();
            var probe = animator.gameObject.AddComponent<AnimSoundProbe>();
            probe.heard = heard;

            var think = typeof(ShockTrooper).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            var agentField = typeof(ShockTrooper).GetField("agent", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(think != null && agentField != null, "Shocktrooper.Think or its agent field moved.");

            var states = new HashSet<string>();
            var ammo = typeof(ShockTrooper).GetProperty("AmmoLoaded",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            Require(ammo != null, "ShockTrooper.AmmoLoaded moved.");
            var enemyField = typeof(ShockTrooper).GetField("enemy", BindingFlags.Instance | BindingFlags.NonPublic);
            var attackField = typeof(ShockTrooper).GetField("attackTarget", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(enemyField != null && attackField != null, "ShockTrooper's enemy fields moved.");

            int lastAmmo = (int)ammo.GetValue(trooper);
            int firedShots = 0;
            bool reloaded = false, droppedRoach = false;
            bool sawBolt = false, sawBoltBeams = false, sawMuzzleFlash = false;
            bool sawSpore = false, sawSporeGlow = false, sawSporeBurst = false;

            for (int frame = 0; frame < 800; frame++)
            {
                var agent = (NavMeshAgent)agentField.GetValue(trooper);

                switch (frame)
                {
                    case 20: Drive(agent, ShockTrooper.WalkSpeed, Vector3.forward * 1.6f); break;
                    case 120: Drive(agent, ShockTrooper.RunSpeed, Vector3.forward * 3.2f); break;
                    case 200:
                        target.SetActive(true);
                        enemyField.SetValue(trooper, target.transform);
                        attackField.SetValue(trooper, target.transform);
                        break;
                    case 240: trooper.ForceChangeState("Signal"); break;
                    case 300: trooper.ForceChangeState("Shoot"); break;
                    case 340: trooper.ForceChangeState("Shoot"); break;
                    case 370: target.transform.position = Vector3.forward * 11f + Vector3.up; break;
                    case 380: trooper.ForceChangeState("Grenade"); break;
                    case 520: trooper.ForceChangeState("Reload"); break;
                    case 600: trooper.ForceChangeState("Kick"); break;
                    case 660: trooper.TakeDamage(12f, GTHealth.DamageType.Bullet, "fixture"); break;
                    case 730: trooper.TakeDamage(500f, GTHealth.DamageType.Bullet, "fixture"); break;
                }

                if (frame >= 200 && frame % 3 == 0 && trooper.canThink) think.Invoke(trooper, null);

                if (frame >= 580 && frame < 660 && frame % 20 == 0)
                {
                    target.transform.position = trooper.transform.position +
                        trooper.transform.forward * .8f + Vector3.up * .6f;
                    Physics.SyncTransforms();
                }

                int currentAmmo = (int)ammo.GetValue(trooper);
                if (currentAmmo < lastAmmo) firedShots += lastAmmo - currentAmmo;
                else if (currentAmmo > lastAmmo) reloaded = true;
                lastAmmo = currentAmmo;
                if (!droppedRoach && Object.FindObjectsByType<Shockroach>(FindObjectsSortMode.None).Length > 0)
                    droppedRoach = true;

                var bolt = GameObject.Find("ShockBeam");
                if (bolt)
                {
                    sawBolt = true;
                    var core = bolt.transform.Find("Core");
                    if (core && core.TryGetComponent<Renderer>(out var coreRenderer) &&
                        coreRenderer.enabled && coreRenderer.sharedMaterial) sawBolt = true;
                    int live = 0;
                    foreach (var line in bolt.GetComponentsInChildren<LineRenderer>())
                        if (line.enabled && line.positionCount >= 2) live++;
                    if (live >= 2) sawBoltBeams = true;
                }
                if (GameObject.Find("ShockMuzzleFlash")) sawMuzzleFlash = true;

                var spore = GameObject.Find("Spore");
                if (spore)
                {
                    sawSpore = true;
                    if (spore.transform.Find("SporeGlow")) sawSporeGlow = true;
                }
                if (GameObject.Find("SporeBurst")) sawSporeBurst = true;

                states.Add(trooper.GetCurrentState());
                var focus = trooper.transform.position + Vector3.up * .75f;
                var view = focus + new Vector3(2.4f, 1.05f, 1.75f);
                frames.Capture(view, Quaternion.LookRotation(focus - view));
                await Awaitable.NextFrameAsync();
            }

            string seen = string.Join(", ", states.OrderBy(value => value));
            Require(states.IsSupersetOf(new[] { "Walk", "Run", "Signal", "Shoot", "Grenade", "Reload", "Kick", "Dead" }),
                $"Missing activities. Saw: {seen}.");
            Require(firedShots > 0, "The Shock Trooper never fired its shock beam.");
            Require(reloaded, "The Shock Trooper never refilled its clip.");
            Require(victim.CurrentHealth < victim.maxHealth,
                $"The Shock Trooper never damaged its target ({victim.CurrentHealth}/{victim.maxHealth}).");
            Require(heard.Count > 0, "The Shock Trooper never fired a sound event.");
            Require(sawBolt, "The shock beam never appeared on screen.");
            Require(sawBoltBeams, "The shock beam flew without its two trailing arcs.");
            Require(sawMuzzleFlash, "STROOPER_AE_SHOOT never showed its muzzle flash.");
            Require(sawSpore, "STROOPER_AE_GREN_TOSS never produced a spore.");
            Require(sawSporeGlow, "The spore flew without its glow sprite.");
            Require(sawSporeBurst, "The spore never cooked off at the end of its fuse.");
            Require(droppedRoach, "Death never dropped the shock roach the trooper carries as a gun.");
            Require(trooper.IsDead, "The Shock Trooper survived five hundred points of damage.");
            Debug.Log($"Shock Trooper activities: {seen}. Shots {firedShots}, reloaded {reloaded}, " +
                $"roach dropped {droppedRoach}. Sounds heard: " + string.Join(", ", heard.OrderBy(v => v)) +
                $". Target at {victim.CurrentHealth}/{victim.maxHealth}.");

            nav.Remove();
            Object.Destroy(data);
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            EditorApplication.Exit(0);

            void Drive(NavMeshAgent agent, float speed, Vector3 destination)
            {
                if (!agent) return;
                if (!agent.enabled || !agent.isOnNavMesh)
                {
                    if (!NavMesh.SamplePosition(agent.transform.position, out var spot, 2f, NavMesh.AllAreas)) return;
                    agent.enabled = true;
                    if (!agent.Warp(spot.position)) return;
                }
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

public sealed class TrooperBiteTarget : GNPC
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
