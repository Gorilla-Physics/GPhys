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
using System.IO;
using System.Linq;
using System.Reflection;
using GPhys.Abstracts;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Playables;

public static class RetroBarnacleFixture
{
    private const string Root = "Assets/BundledAssets/GPhys/";
    private const string Model = Root + "Models/retrobarnacle/";
    private const string Prefab = Root + "Prefabs/RetroBarnacle_P.prefab";
    private const string Output = "RetroBarnacleOutput";

    public static void BeginNpcChecks()
    {
        SessionState.SetBool(Output + "NpcChecks", true);
        Begin();
    }

    public static void BeginChecks()
    {
        SessionState.SetBool(Output + "Checks", true);
        Begin();
    }

    public static void Begin()
    {
        string path = Model + "retrobarnacle.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
            ?? AnimatorController.CreateAnimatorControllerAtPath(path);
        var machine = controller.layers[0].stateMachine;
        foreach (var (name, duration, loops) in new[]
        {
            ("idle1", 4f, true), ("idle2", 4f, true), ("idle3", 10f, true), ("flinch_sm", .5f, false),
            ("attack1", 50f / 30f, false), ("chewcycle", 2f, true), ("death", 100f / 15f, false)
        })
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Model + $"barnacle.qc_skeleton_{name}Action.anim");
            Require(clip, $"Missing clip {name}.");
            var state = machine.states.Select(x => x.state).FirstOrDefault(x => x.name == name) ?? machine.AddState(name);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loops;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            state.motion = clip;
            state.speed = clip.length / duration;
            if (name == "idle1") machine.defaultState = state;
            EditorUtility.SetDirty(state);
        }
        var root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var model = root.GetComponentsInChildren<Transform>().First(t => t.Find("barnacle.qc_skeleton"));
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var body = root.GetComponent<BoxCollider>();
            if (!body) body = root.AddComponent<BoxCollider>();
            body.center = Vector3.down * .304f;
            body.size = Vector3.one * .608f;
            var audio = root.GetComponent<AudioSource>();
            audio.spatialBlend = 1;
            audio.playOnAwake = false;
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        RetroBullsquidFixture.BuildFixtureBundle(Output);
        SessionState.SetBool(Output, true);
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    private static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Output, false)) return;
            SessionState.SetBool(Output, false);
            Verify();
        };
    }

    private static async void Verify()
    {
        string output = Path.GetFullPath(Output);
        try
        {
            var bundle = AssetBundle.LoadFromFile(Path.Combine(output, "gphys"));
            Require(bundle && bundle.LoadAsset<GameObject>("RetroBarnacle_P"), "Retro Barnacle must load from gphys.");
            GPhys.Plugin.Instance.NPCBundle = bundle;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = Vector3.down * .12f;
            floor.transform.localScale = new Vector3(12, .24f, 12);
            floor.GetComponent<Renderer>().material.color = new Color(.28f, .34f, .39f);
            var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.transform.position = Vector3.up * 4.12f;
            ceiling.transform.localScale = new Vector3(12, .24f, 12);
            if (SessionState.GetBool(Output + "NpcChecks", false))
            {
                SessionState.SetBool(Output + "NpcChecks", false);
                await CheckNpcAnimations();
                File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
                Debug.Log("Retro Barnacle verified: all four captive phases and AI lock for Scientist, HGrunt and Barney.");
                EditorApplication.Exit(0);
                return;
            }
            if (SessionState.GetBool(Output + "Checks", false))
            {
                SessionState.SetBool(Output + "Checks", false);
                await CheckPlayerGrab();
                File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
                Debug.Log("Retro Barnacle verified: player grab, head lift, release, and bite death.");
                EditorApplication.Exit(0);
                return;
            }
            var sun = new GameObject("Fixture lighting").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2f;
            sun.transform.rotation = Quaternion.Euler(28, -37, 0);
            var listener = new GameObject("Fixture listener").AddComponent<AudioListener>();
            var barnacle = GPhys.Plugin.Instance.SpawnRetroBarnacle(Vector3.up * 4f, Quaternion.identity);
            var victimObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            victimObject.transform.position = new Vector3(.07f, .75f, 0);
            victimObject.transform.localScale = Vector3.one * .7f;
            var victim = victimObject.AddComponent<RetroBarnacleTarget>();
            var body = victimObject.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            var think = typeof(RetroBarnacle).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            Time.captureFramerate = 30;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            using var audio = new RetroHoundeyeFixture.CaptureAudio(Path.Combine(output, "listener.wav"));
            await Awaitable.NextFrameAsync();
            var tongue = barnacle.GetComponentInChildren<Animator>().transform.Find("barnacle.qc_skeleton/Bone14/Bone15");
            Require(tongue, "The tongue animation binding is missing.");
            var pose = barnacle.gameObject.AddComponent<RetroBarnaclePoseProbe>();
            pose.Tongue = tongue;
            float maxLength = 0f;
            bool lifting = false, feeding = false;
            for (int i = 0; i < 565; i++)
            {
                if (i % 3 == 0 && !barnacle.IsDead) think.Invoke(barnacle, null);
                lifting |= barnacle.GetCurrentState() == "Lifting" && victim.disableThinking && body.isKinematic;
                feeding |= barnacle.GetCurrentState() == "Feeding";
                if (!barnacle.IsDead)
                {
                    maxLength = Mathf.Max(maxLength, barnacle.TongueLength);
                }
                if (i == 476)
                {
                    Require(victim.IsDead && !victim.disableThinking && !body.isKinematic, "Feeding failed to finish or release the prey.");
                    barnacle.TakeDamage(1f, GTHealth.DamageType.Crush);
                    Require(barnacle.IsDead, "A club hit must kill the Barnacle.");
                }
                var focus = new Vector3(0f, i < 80 ? 2.3f : 2.9f, 0);
                var view = focus + new Vector3(2.55f, -.2f, 2.5f);
                var rotation = Quaternion.LookRotation(focus - view);
                listener.transform.SetPositionAndRotation(view, rotation);
                frames.Capture(view, rotation);
                audio.Capture();
                await Awaitable.NextFrameAsync();
            }
            Require(lifting && feeding && maxLength > 2f && pose.MaxY - pose.MinY > 1f && audio.HasSound,
                $"Missing coverage. Tongue length {maxLength:F2}, tip range {pose.MinY:F2} to {pose.MaxY:F2}, lifting {lifting}, feeding {feeding}, audio {audio.HasSound}.");
            await CheckReleaseOnDeath(think);
            audio.Dispose();
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            Debug.Log("Retro Barnacle verified: extended tongue, captured and lifted prey, fed, released, and died from a club hit.");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), failure.ToString());
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static async Awaitable CheckNpcAnimations()
    {
        var phaseField = typeof(RetroBarnacle).GetField("captivePhase", BindingFlags.Instance | BindingFlags.NonPublic);
        var motionField = typeof(RetroBarnacle).GetField("captiveMotion", BindingFlags.Instance | BindingFlags.NonPublic);
        var think = typeof(RetroBarnacle).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
        Time.captureFramerate = 30;
        foreach (var (type, folder, names) in new[]
        {
            (typeof(Scientist), "betterscience", new[] { "barnacled1", "barnacled2", "barnacled3", "barnacled4" }),
            (typeof(HGrunt), "betterhgrunt", new[] { "barnacled1", "barnacled2", "barnacled3", "barnacled4" }),
            (typeof(Barney), "betterbarney/Clips", new[] { "barnaclehit", "barnaclepull", "barnaclecrunch", "barnaclechew" })
        })
        {
            string path = $"Assets/Editor/{type.Name}Captive.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            var clips = AssetDatabase.FindAssets("t:AnimationClip", new[] { Root + "Models/" + folder })
                .Select(guid => AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            foreach (string name in names)
            {
                var clip = clips.Single(candidate => candidate.name == name || candidate.name.EndsWith("_" + name + "Action"));
                controller.AddMotion(clip);
            }
            var actor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            actor.transform.position = Vector3.up * .75f;
            actor.AddComponent<Animator>().runtimeAnimatorController = controller;
            var body = actor.AddComponent<Rigidbody>();
            body.useGravity = false;
            var npc = (GNPC)actor.AddComponent(type);
            var barnacle = GPhys.Plugin.Instance.SpawnRetroBarnacle(Vector3.up * 4f, Quaternion.identity);
            var seen = new bool[4];
            bool repeated = false;
            double lastTime = 0;
            await Awaitable.NextFrameAsync();
            for (int frame = 0; frame < 450 && !repeated; frame++)
            {
                if (frame % 3 == 0) think.Invoke(barnacle, null);
                if (barnacle.Captive == actor.transform)
                {
                    Require(npc.IsBarnacleCaptive && !npc.canThink, $"{type.Name} could think while captured.");
                    var motion = (UnityEngine.Animations.AnimationClipPlayable)motionField.GetValue(barnacle);
                    if (motion.IsValid())
                    {
                        int phase = (int)phaseField.GetValue(barnacle);
                        seen[phase] = true;
                        if (phase == 3)
                        {
                            repeated |= motion.GetTime() < lastTime;
                            lastTime = motion.GetTime();
                        }
                    }
                }
                await Awaitable.NextFrameAsync();
            }
            Require(seen.All(value => value) && repeated, $"{type.Name} phases {string.Join(", ", seen)}, chew loop {repeated}.");
            barnacle.TakeDamage(1f, GTHealth.DamageType.Crush);
            Require(!npc.IsBarnacleCaptive && !barnacle.Captive, $"{type.Name} stayed captured after release.");
            UnityEngine.Object.Destroy(barnacle.gameObject);
            UnityEngine.Object.Destroy(actor);
            await Awaitable.NextFrameAsync();
        }
    }

    private static async Awaitable CheckPlayerGrab()
    {
        var player = GorillaLocomotion.GTPlayer.Instance;
        var actor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        actor.transform.position = Vector3.up;
        player.transform = actor.transform;
        var head = new GameObject("Fixture head");
        head.transform.SetParent(actor.transform, false);
        head.transform.localPosition = Vector3.up * .5f;
        head.transform.localRotation = Quaternion.Euler(0, 35, 0);
        var rotation = head.transform.rotation;
        player.turnParent = head.transform;
        player.locomotionEnabledLayers = 17;
        var tagger = GorillaTagger.Instance = actor.AddComponent<GorillaTagger>();
        tagger.bodyCollider = actor.GetComponent<Collider>();
        tagger.headCollider = head.AddComponent<SphereCollider>();
        tagger.rigidbody = actor.AddComponent<Rigidbody>();
        tagger.rigidbody.isKinematic = true;
        GTHealth.Instance = actor.AddComponent<GTHealth>();
        var think = typeof(RetroBarnacle).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
        Time.captureFramerate = 30;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            actor.transform.position = Vector3.up;
            Physics.SyncTransforms();
            var barnacle = GPhys.Plugin.Instance.SpawnRetroBarnacle(Vector3.up * 4f, Quaternion.identity);
            await Awaitable.NextFrameAsync();
            for (int frame = 0; frame < 540; frame++)
            {
                if (frame % 3 == 0) think.Invoke(barnacle, null);
                if (attempt == 0 && barnacle.Captive && actor.transform.position.y > 1.8f)
                {
                    Require(GPhys.Types.GPhysGorTag.isInVehicle && ClassicBarnacle.isABarnacleAttackingAlready &&
                        player.lastHeadPosition == actor.transform.position && EZBHaptic.GPhysHaptics.Grabs == 1,
                        "The player grab did not apply ClassicBarnacle locomotion and haptics.");
                    barnacle.TakeDamage(1f, GTHealth.DamageType.Crush);
                    Require(barnacle.IsDead && GTHealth.Instance.currentHealth == 100f, "Killing the barnacle must save the captive.");
                    break;
                }
                if (attempt == 1 && GTHealth.Instance.currentHealth == 0f) break;
                await Awaitable.NextFrameAsync();
            }
            Require((attempt == 0 ? barnacle.IsDead : GTHealth.Instance.currentHealth == 0f) &&
                !barnacle.Captive && !GPhys.Types.GPhysGorTag.isInVehicle && !ClassicBarnacle.isABarnacleAttackingAlready &&
                player.locomotionEnabledLayers.value == 17 && tagger.rigidbody.isKinematic &&
                Quaternion.Angle(player.turnParent.rotation, rotation) < .01f,
                "The barnacle did not finish and restore the player's locomotion state.");
            UnityEngine.Object.Destroy(barnacle.gameObject);
            await Awaitable.NextFrameAsync();
        }
    }

    private static async Awaitable CheckReleaseOnDeath(MethodInfo think)
    {
        var barnacle = GPhys.Plugin.Instance.SpawnRetroBarnacle(new Vector3(3f, 4f, 0f), Quaternion.identity);
        var actor = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        actor.transform.position = new Vector3(3f, .75f, 0f);
        actor.transform.localScale = Vector3.one * .7f;
        var victim = actor.AddComponent<RetroBarnacleTarget>();
        await Awaitable.NextFrameAsync();
        for (int frame = 0; frame < 170 && actor.transform.position.y < 1.5f; frame++)
        {
            if (frame % 3 == 0) think.Invoke(barnacle, null);
            await Awaitable.NextFrameAsync();
        }
        Require(barnacle.Captive == victim.transform && actor.transform.position.y >= 1.5f,
            "The release fixture could not raise prey without a Rigidbody.");
        barnacle.TakeDamage(1f, GTHealth.DamageType.Crush);
        for (int frame = 0; frame < 100 && victim.disableThinking; frame++) await Awaitable.NextFrameAsync();
        Require(!victim.IsDead && !victim.disableThinking && actor.transform.position.y < 1f && actor.GetComponent<Collider>().bounds.min.y >= -.03f,
            "A dying Barnacle failed to drop its surviving captive.");
    }

    private static void Require(bool condition, string failure)
    {
        if (!condition) throw new InvalidOperationException(failure);
    }
}

public sealed class RetroBarnacleTarget : GNPC
{
    public override Vector3 EyePosition() => transform.position + Vector3.up * .45f;
}

[DefaultExecutionOrder(1000)]
public sealed class RetroBarnaclePoseProbe : MonoBehaviour
{
    internal Transform Tongue;
    internal float MinY = float.PositiveInfinity;
    internal float MaxY = float.NegativeInfinity;

    private void LateUpdate()
    {
        if (!Tongue) return;
        MinY = Mathf.Min(MinY, Tongue.position.y);
        MaxY = Mathf.Max(MaxY, Tongue.position.y);
    }
}
