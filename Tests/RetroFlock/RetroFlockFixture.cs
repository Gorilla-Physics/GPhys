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
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

public static class RetroFlockFixture
{
    private const string Root = "Assets/BundledAssets/GPhys/";
    private const string Output = "RetroFlockOutput";
    private const string Key = "GPhys.TestRetroFlock";

    public static void Begin()
    {
        Configure("retroboid", "boidanims", "boid", "RetroBoid_P", new[] { ("idle", 20f / 20, true) });
        Configure("retroaflock", "aflockanims", "aflock", "RetroAflock_P", new[]
        {
            ("idle", 36f / 24, true), ("fly", 36f / 30, true), ("fly2", 108f / 24, true),
            ("bankL", 36f / 24, true), ("bankR", 36f / 24, true), ("hit", 49f / 30, false),
            ("wounded", 110f / 24, false), ("crash", 36f / 30, false)
        });
        RetroBullsquidFixture.BuildFixtureBundle(Output);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Configure(string model, string controllerName, string clipStem, string prefabName,
        (string Name, float Duration, bool Loop)[] clips)
    {
        string folder = Root + "Models/" + model + "/";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(folder + controllerName + ".controller");
        if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
        var machine = controller.layers[0].stateMachine;
        foreach (var (name, duration, loop) in clips)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(folder + $"{clipStem}.qc_skeleton_{name}Action.anim");
            Require(clip, $"Missing supplied clip {name} in {folder}.");
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            var state = machine.states.Select(item => item.state).FirstOrDefault(item => item.name == name)
                ?? machine.AddState(name);
            state.motion = clip;
            state.speed = clip.length / duration;
            if (name == "idle") machine.defaultState = state;
            EditorUtility.SetDirty(state);
        }
        foreach (var child in machine.states)
            if (!clips.Any(clip => clip.Name == child.state.name)) machine.RemoveState(child.state);
        EditorUtility.SetDirty(controller);

        string path = Root + "Prefabs/" + prefabName + ".prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var rig = root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(child => child.Find(clipStem + ".qc_skeleton"));
            Require(rig, $"The {prefabName} prefab does not contain the {clipStem} rig.");
            var animator = rig.GetComponent<Animator>();
            if (!animator) animator = rig.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var audio = root.GetComponent<AudioSource>();
            audio.spatialBlend = 1f;
            audio.minDistance = 1.5f;
            audio.playOnAwake = false;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            Verify();
        };
    }

    private static async void Verify()
    {
        string output = Path.GetFullPath(Output);
        try
        {
            var bundle = AssetBundle.LoadFromFile(Path.Combine(output, "gphys"));
            Require(bundle && bundle.LoadAsset<GameObject>("RetroBoid_P") && bundle.LoadAsset<GameObject>("RetroAflock_P"),
                "The two NPC prefabs must load from gphys.");
            foreach (string category in new[] { "idle", "alert" })
                for (int i = 1; i <= 2; i++)
                    Require(bundle.LoadAsset<AudioClip>(Root + $"Audio/Boid/boid_{category}{i}.wav"), $"Missing shared {category} audio.");
            GPhys.Plugin.Instance.NPCBundle = bundle;
            await VerifyMap(bundle);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0, -.11f, 5);
            floor.transform.localScale = new Vector3(24, .22f, 26);
            floor.GetComponent<Renderer>().material.color = new Color(.28f, .36f, .37f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = new Vector3(-.90f, 1.55f, 3f);
            wall.transform.localScale = new Vector3(1.05f, 3.1f, .28f);
            wall.GetComponent<Renderer>().material.color = new Color(.47f, .35f, .22f);
            var sun = new GameObject("Test lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.85f;
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            var listener = new GameObject("Flock test listener").AddComponent<AudioListener>();
            var lead = GPhys.Plugin.Instance.SpawnRetroAFlock(new Vector3(0, 1.6f, .5f), Quaternion.identity);
            var follower = GPhys.Plugin.Instance.SpawnRetroAFlock(new Vector3(-.75f, 1.55f, -.2f), Quaternion.identity);
            var replacement = GPhys.Plugin.Instance.SpawnRetroAFlock(new Vector3(.65f, 1.65f, -1f), Quaternion.identity);
            var boid = GPhys.Plugin.Instance.SpawnRetroBoid(new Vector3(1.8f, 1.50f, 0), Quaternion.identity);
            follower.JoinFlock(lead);
            replacement.JoinFlock(lead);
            var flock = new RetroFlockingFlyer[] { lead, follower, replacement, boid };
            var think = typeof(RetroFlockingFlyer).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            Time.captureFramerate = 30;
            AudioListener.volume = .3f;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            using var wav = new RetroHoundeyeFixture.CaptureAudio(Path.Combine(output, "listener.wav"));
            await Awaitable.NextFrameAsync();
            Require(boid.GetComponentInChildren<Animator>().runtimeAnimatorController.animationClips.Length == 1 &&
                lead.GetComponentInChildren<Animator>().runtimeAnimatorController.animationClips.Length == 8,
                "AFlock flight clips must be exclusive to AFlock.");
            Require(boid.GetComponentInChildren<Animator>().transform.Find("boid.qc_skeleton") &&
                lead.GetComponentInChildren<Animator>().transform.Find("aflock.qc_skeleton"),
                "The packaged prefabs did not keep their distinct model rigs.");
            boid.TakeDamage(40, GTHealth.DamageType.Bullet);
            Require(!boid.IsDead && boid.CurrentHealth == 1, "The stock Boid must ignore damage.");
            var clipsUsed = new HashSet<string>();
            var wing = lead.GetComponentInChildren<Animator>().transform.Find("aflock.qc_skeleton/Bone12/Bone02");
            Require(wing, "The AFlock wing binding is missing.");
            Quaternion wingAtRest = wing.localRotation;
            bool wingAnimated = false;
            bool avoidance = false;
            float maxAltitude = follower.transform.position.y;
            for (int i = 0; i < 205; i++)
            {
                if (i % 3 == 0)
                    foreach (var flyer in flock) think.Invoke(flyer, null);
                if (i == 52) lead.TakeDamage(6f, GTHealth.DamageType.Bullet);
                if (i == 124)
                {
                    lead.TakeDamage(10f, GTHealth.DamageType.Bullet);
                    Require(lead.IsDead && follower.Leader == follower && replacement.Leader == follower,
                        "Losing the leader did not promote the next flyer.");
                }
                wingAnimated |= Quaternion.Angle(wingAtRest, wing.localRotation) > 1f;
                clipsUsed.Add(lead.FlightClip);
                clipsUsed.Add(follower.FlightClip);
                avoidance |= follower.AvoidingObstacle;
                maxAltitude = Mathf.Max(maxAltitude, follower.transform.position.y);
                Require(!wall.GetComponent<Collider>().bounds.Contains(follower.transform.position), "A follower crossed the obstacle.");
                Require(boid.FlightClip == "idle" && boid.Leader == boid && boid.FlightVelocity.magnitude > .9f,
                    "The Boid stopped flying, changed its clip, or joined the AFlock group.");
                Vector3 focus = i < 24 ? boid.transform.position : i < 124 ? Vector3.Lerp(lead.transform.position, follower.transform.position, .45f)
                    : Vector3.Lerp(lead.transform.position, follower.transform.position, .24f);
                Vector3 camera = focus + (i < 24 ? new Vector3(.55f, .38f, .8f) : new Vector3(1.9f, .94f, 1.8f));
                Quaternion rotation = Quaternion.LookRotation(focus - camera);
                listener.transform.SetPositionAndRotation(camera, rotation);
                frames.Capture(camera, rotation);
                wav.Capture();
                await Awaitable.NextFrameAsync();
            }
            Require(wingAnimated, "The supplied AFlock clips did not move the wing bone.");
            Require(avoidance && maxAltitude > 1.7f, $"AFlock takeoff or follower obstacle avoidance was missing. Altitude {maxAltitude:F2}.");
            Require(clipsUsed.Contains("hit") && clipsUsed.Contains("wounded") && clipsUsed.Contains("crash") &&
                clipsUsed.Any(clip => clip.StartsWith("bank")), $"AFlock did not play the expected flight states: {string.Join(", ", clipsUsed)}.");
            Require(lead.GetCurrentState() == "Crashed" && wav.HasSound, "The crash did not settle or the recording contains no audio.");
            wav.Dispose();
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            Debug.Log($"Retro flock verified. AFlock states {string.Join(", ", clipsUsed)}, follower altitude {maxAltitude:F2}.");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), failure.ToString());
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static async Awaitable VerifyMap(AssetBundle bundle)
    {
        var shader = bundle.LoadAsset<Shader>(GoldSrcGeometry.GraphPath);
        Require(shader && shader.isSupported, "The packaged map Shader Graph was unavailable.");
        typeof(GoldSrcGeometry).GetField("mapShader", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, shader);
        GoldSrcGeometry.SkyBrushShader = bundle.LoadAsset<Shader>(GoldSrcGeometry.SkyBrushPath);
        var install = SteamGoldSrcMaps.Discover();
        string map = install.Maps.First(path => Path.GetFileNameWithoutExtension(path) == "c5a1" && install.Collection(path) == "Half-Life");
        var room = new GoldSrcRoom(map, install);
        var scene = await room.LoadFixture(null);
        try
        {
            var birds = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<RetroBoid>()).ToArray();
            Require(birds.Length == 24 && birds.GroupBy(bird => bird.Leader).Count() == 3 &&
                birds.GroupBy(bird => bird.Leader).All(group => group.Count() == 8), "c5a1 did not preserve its three authored flocks of eight.");
            Debug.Log("c5a1 spawned three authored eight-member Retro Boid flocks.");
        }
        finally { await room.UnloadFixture(scene); }
    }

    private static void Require(bool condition, string failure)
    {
        if (!condition) throw new InvalidOperationException(failure);
    }
}
