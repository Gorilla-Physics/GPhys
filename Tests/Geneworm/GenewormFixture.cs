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
using GPhys.Types.Objects.RaceX.StandFamily;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityObject = UnityEngine.Object;

public static class GenewormFixture
{
    private const string Key = "GPhys.TestGeneworm";
    private const string Output = "GenewormOutput";

    public static void Begin()
    {
        GenewormAssets.Configure();
        VerifyScriptedTimings();
        VerifySoundEvents();
        BuildFixtureBundle(Output);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void VerifyScriptedTimings()
    {
        foreach (string file in Directory.GetFiles(GenewormAssets.Model, "geneworm.qc_skeleton_*Action.anim"))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            name = name.Substring("geneworm.qc_skeleton_".Length);
            name = name.Substring(0, name.Length - "Action".Length);

            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(file.Replace('\\', '/'));
            var state = GenewormAssets.StateFor(name);
            Require(state != null, $"The controller has no {name} state.");
            float runtime = Geneworm.ScriptDuration(name, clip.length);
            float authored = state.speed > 0f ? clip.length / state.speed : clip.length;
            Require(Mathf.Abs(runtime - authored) < 1e-4f,
                $"{name}: the runtime expects {runtime:0.####}s but the controller plays {authored:0.####}s.");
            Require(Geneworm.LoopingSequence(name) == clip.isLooping,
                $"{name}: the runtime and the clip disagree about looping.");
        }
    }

    private static void VerifySoundEvents()
    {
        foreach (string name in new[]
                 { "melee1", "melee2", "melee3", "dattack1", "eyepain1", "bigpain1", "death", "entry" })
        {
            string file = $"{GenewormAssets.Model}geneworm.qc_skeleton_{name}Action.anim";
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
                GenewormAssets.Prefab, GenewormAssets.Controller, GenewormAssets.SpriteGraph
            }
            .Concat(GenewormAssets.Sprites.Select(sprite => GenewormAssets.Effects + sprite.Material)))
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
            Require(bundle && bundle.LoadAsset<GameObject>("Geneworm_P"),
                "The packed Gene Worm assets could not load.");
            GPhys.Plugin.Instance.NPCBundle = bundle;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, -.15f, 0f);
            floor.transform.localScale = new Vector3(44f, .3f, 44f);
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

            var worm = UnityObject.Instantiate(bundle.LoadAsset<GameObject>("Geneworm_P")).AddComponent<Geneworm>();
            worm.transform.position = new Vector3(0f, 300f * Geneworm.Unit + 1.1f, 0f);

            var target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            target.transform.position = Vector3.forward * 3.2f + Vector3.up;
            var victim = target.AddComponent<WormTarget>();
            victim.maxHealth = 400f;
            target.SetActive(false);

            Time.captureFramerate = 30;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            await Awaitable.NextFrameAsync();

            var animator = worm.GetComponentInChildren<Animator>();
            Require(animator.runtimeAnimatorController, "The Gene Worm shipped without its controller.");
            Require(animator.runtimeAnimatorController.animationClips.Count(clip => clip.isLooping &&
                clip.name.Contains("_idle")) == 4, "The idle clips were not packaged as loops.");

            var heard = new HashSet<string>();
            var probe = animator.gameObject.AddComponent<AnimSoundProbe>();
            probe.heard = heard;

            var think = typeof(Geneworm).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            var enemyField = typeof(Geneworm).GetField("enemy", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(think != null && enemyField != null, "The Gene Worm members moved.");
            var origin = worm.transform.position + Vector3.up * 40f;
            var ownerCollider = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ownerCollider.transform.SetParent(worm.transform);
            ownerCollider.transform.position = origin + Vector3.forward * 2f;
            var externalCollider = GameObject.CreatePrimitive(PrimitiveType.Cube);
            externalCollider.transform.position = origin + Vector3.forward * 4f;
            Physics.SyncTransforms();
            foreach (float radius in new[] { 0f, .15f, 1f })
                Require(worm.Trace(origin, Vector3.forward, 6f, radius, out var impact) &&
                    impact.collider.gameObject == externalCollider, "An attack trace stopped on the Gene Worm's own collider.");
            UnityObject.Destroy(ownerCollider);
            UnityObject.Destroy(externalCollider);

            var states = new HashSet<string>();
            bool sawCloud = false, sawOrifice = false;
            float startHealth = worm.CurrentHealth;

            const int FightStart = 520;
            int cycles = 0, refusedWhileShut = 0;
            var healthAfterEachHit = new List<float>();
            bool bodyShotIgnored = false, orificeShutRefused = false, sawDrain = false;
            bool sawSpawn = false, sawWarpBeam = false;

            for (int frame = 0; frame < 2600 && !worm.IsDead; frame++)
            {
                switch (frame)
                {
                    case 20: worm.ForceChangeState("Idle"); break;
                    case 100:
                        var idle = animator.GetCurrentAnimatorStateInfo(0);
                        Require(idle.IsName("Base Layer.idlepain") && idle.normalizedTime > .5f,
                            "Repeated AI ticks restarted the idle animation.");
                        break;
                    case 160:
                        target.SetActive(true);
                        enemyField.SetValue(worm, target.transform);
                        break;
                    case 200: worm.ForceChangeState("Spit"); break;
                    case 340: worm.ForceChangeState("Slash"); break;
                    case 400: worm.ForceChangeState("Slash"); break;
                    case 460: worm.ForceChangeState("Slash"); break;
                    case 500:
                        worm.TakeDamage(500f, GTHealth.DamageType.Bullet, "fixture");
                        bodyShotIgnored = Mathf.Approximately(worm.CurrentHealth, startHealth);
                        worm.DamagePart(Geneworm.HitPart.Orifice, 500f);
                        orificeShutRefused = Mathf.Approximately(worm.CurrentHealth, startHealth);
                        break;
                }

                if (frame >= FightStart && !worm.IsDead)
                {
                    if (worm.HitTimes > cycles)
                    {
                        cycles = worm.HitTimes;
                        healthAfterEachHit.Add(worm.CurrentHealth);
                        float was = worm.CurrentHealth;
                        worm.DamagePart(Geneworm.HitPart.Orifice, 50f);
                        if (Mathf.Approximately(worm.CurrentHealth, was)) refusedWhileShut++;
                    }
                    else if (!worm.LeftEyeHit)
                    {
                        worm.DamagePart(Geneworm.HitPart.LeftEye, 50f);
                    }
                    else if (!worm.RightEyeHit)
                    {
                        worm.DamagePart(Geneworm.HitPart.RightEye, 50f);
                    }
                    else if (worm.OrificeOpen)
                    {
                        worm.DamagePart(Geneworm.HitPart.Orifice, 20f);
                        if (worm.CurrentHealth > 0f && worm.CurrentHealth < worm.maxHealth) sawDrain = true;
                    }
                }

                if (frame >= 20 && frame % 3 == 0 && worm.canThink) think.Invoke(worm, null);

                if (GameObject.Find("GeneWormCloud")) sawCloud = true;
                if (GameObject.Find("GeneWormOrifice")) sawOrifice = true;
                var spawn = UnityObject.FindFirstObjectByType<GenewormSpawn>();
                if (spawn && spawn.Launched) sawSpawn = true;
                if (UnityObject.FindFirstObjectByType<LineRenderer>()) sawWarpBeam = true;

                states.Add(worm.GetCurrentState());
                var bounds = new Bounds(worm.transform.position, Vector3.zero);
                foreach (var surface in worm.GetComponentsInChildren<Renderer>())
                    bounds.Encapsulate(surface.bounds);
                foreach (var effect in UnityObject.FindObjectsByType<GenewormSpawn>(FindObjectsSortMode.None))
                    if (effect) bounds.Encapsulate(effect.transform.position);
                var focus = bounds.center;
                float reach = Mathf.Max(bounds.extents.magnitude, 3f);
                var view = focus + new Vector3(.72f, .3f, .72f) * reach;
                frames.Capture(view, Quaternion.LookRotation(focus - view));
                await Awaitable.NextFrameAsync();
            }

            string seen = string.Join(", ", states.OrderBy(value => value));
            Require(states.IsSupersetOf(new[] { "Entry", "Idle", "Spit", "Slash", "EyePain", "Mad", "Spawn", "Dead" }),
                $"Missing activities. Saw: {seen}.");
            Require(sawCloud, "The acid spit never produced a cloud.");
            Require(sawOrifice, "The spawn sequence never lit the orifice.");
            Require(sawSpawn, "AE_GENEWORM_LAUNCH_SPAWN never threw a spawn out of the orifice.");
            Require(sawWarpBeam, "The spawn never tore its warp beams open.");

            Require(bodyShotIgnored, "A body shot took the Gene Worm's health down; nothing but the orifice should.");
            Require(orificeShutRefused, "The orifice took damage with both eyes still intact.");
            Require(refusedWhileShut > 0, "The orifice never refused a hit after it had already been struck.");
            Require(sawDrain, "The orifice never drained the Gene Worm's health a hit at a time.");
            Require(healthAfterEachHit.Count == Geneworm.MaxHitTimes - 1,
                $"Expected {Geneworm.MaxHitTimes - 1} orifice hits to refill its health, saw {healthAfterEachHit.Count}.");
            foreach (float restored in healthAfterEachHit)
                Require(Mathf.Approximately(restored, worm.maxHealth),
                    $"Its health came back as {restored} rather than {worm.maxHealth} after an orifice hit.");
            Require(worm.HitTimes == Geneworm.MaxHitTimes,
                $"It died after {worm.HitTimes} orifice hits rather than {Geneworm.MaxHitTimes}.");
            Require(worm.IsDead, "The Gene Worm survived all four orifice hits.");
            Debug.Log($"Gene Worm activities: {seen}. Health started at {startHealth}, " +
                $"refilled to {string.Join("/", healthAfterEachHit)} after each orifice hit and " +
                $"died on hit {worm.HitTimes} of {Geneworm.MaxHitTimes}. " +
                $"{refusedWhileShut} hits bounced off the shut orifice. " +
                $"Target at {victim.CurrentHealth}/{victim.maxHealth}.");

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
