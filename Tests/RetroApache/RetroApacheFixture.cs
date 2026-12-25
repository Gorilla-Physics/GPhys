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

public static class RetroApacheFixture
{
    private const string Root = "Assets/BundledAssets/GPhys/";
    private const string Model = Root + "Models/retroapache/";
    private const string Prefab = Root + "Prefabs/RetroApache_P.prefab";
    private const string Key = "GPhys.TestRetroApache";
    private const string Output = "RetroApacheOutput";

    public static void Begin()
    {
        ConfigureAssets();
        RetroBullsquidFixture.BuildFixtureBundle(Output);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    private static void ConfigureAssets()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Model + "apache.controller");
        var clip = AssetDatabase.LoadAllAssetsAtPath(Model + "apache.fbx").OfType<AnimationClip>()
            .Single(animation => animation.name == "loop");
        Require(clip.isLooping, "The embedded rotor animation must loop.");
        var state = controller.layers[0].stateMachine.defaultState;
        state.motion = clip;
        state.speed = clip.length * 17f / 6f;
        EditorUtility.SetDirty(state);

        var apache = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var animator = apache.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var audio = apache.GetComponent<AudioSource>();
            audio.spatialBlend = 1;
            audio.minDistance = 6;
            audio.maxDistance = 155;
            audio.playOnAwake = false;
            PrefabUtility.SaveAsPrefabAsset(apache, Prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(apache); }

        if (!AssetDatabase.IsValidFolder(Model + "Effects")) AssetDatabase.CreateFolder(Model.TrimEnd('/'), "Effects");
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "Models/bettergarg/Effects/Gargantua Sprite.shadergraph");
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Icons/particle/smokestackfallback.png");
        Require(shader && texture && !ShaderUtil.ShaderHasError(shader), "The shared sprite material inputs were unavailable.");
        var smoke = AssetDatabase.LoadAssetAtPath<Material>(RetroApache.Effects + "Apache Smoke.mat");
        if (!smoke)
        {
            smoke = new Material(shader);
            AssetDatabase.CreateAsset(smoke, RetroApache.Effects + "Apache Smoke.mat");
        }
        smoke.SetTexture("_Sprite", texture);
        smoke.SetColor("_Tint", Color.white);
        EditorUtility.SetDirty(smoke);

        SaveEffect("Retro Apache Smoke", root => AddParticles(root, smoke, new Color(.23f, .24f, .24f, .58f), 1.1f, .9f, 6, 0));
        SaveEffect("Retro Apache Blast", root =>
        {
            AddParticles(root, smoke, new Color(.55f, .19f, .025f, .85f), .55f, 3.3f, 10, 0);
            var cloud = new GameObject("Dark smoke");
            cloud.transform.SetParent(root.transform, false);
            AddParticles(cloud, smoke, new Color(.12f, .11f, .10f, .62f), 1.7f, 2.8f, 17, 0);
        });
        SaveEffect("Retro Apache Rocket", root =>
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localRotation = Quaternion.Euler(90, 0, 0);
            body.transform.localScale = new Vector3(.12f, .41f, .12f);
            var engine = root.AddComponent<AudioSource>();
            engine.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "Audio/Weapons/rocket1.wav");
            engine.spatialBlend = 1f;
            engine.playOnAwake = false;
            engine.loop = true;
            engine.minDistance = 3f;
            engine.maxDistance = 100f;
            var trail = new GameObject("Rocket smoke trail");
            trail.transform.SetParent(root.transform, false);
            trail.transform.localPosition = Vector3.back * .39f;
            AddParticles(trail, smoke, new Color(.78f, .78f, .76f, .55f), 1.14f, .34f, 0, 65);
        });
        var debrisModel = AssetDatabase.LoadAssetAtPath<GameObject>(Model + "metalplategibs_green.fbx");
        Require(debrisModel, "The supplied metal aircraft debris model was unavailable.");
        SaveEffect("Retro Apache Debris", root =>
        {
            var model = Object.Instantiate(debrisModel);
            try
            {
                var parts = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Require(parts.Length > 0, "The metal debris model has no fragments.");
                for (int i = 0; i < parts.Length; i++)
                {
                    var source = parts[i];
                    var mesh = new Mesh { name = $"Apache Debris {i:D2}" };
                    source.BakeMesh(mesh);
                    Vector3 center = mesh.bounds.center;
                    var vertices = mesh.vertices;
                    for (int v = 0; v < vertices.Length; v++) vertices[v] -= center;
                    mesh.vertices = vertices;
                    mesh.RecalculateBounds();
                    string path = RetroApache.Effects + mesh.name + ".asset";
                    var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (saved)
                    {
                        EditorUtility.CopySerialized(mesh, saved);
                        Object.DestroyImmediate(mesh);
                    }
                    else
                    {
                        AssetDatabase.CreateAsset(mesh, path);
                        saved = mesh;
                    }
                    var piece = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider), typeof(Rigidbody));
                    piece.transform.SetParent(root.transform, false);
                    piece.transform.SetLocalPositionAndRotation(source.transform.TransformPoint(center), source.transform.rotation);
                    piece.transform.localScale = source.transform.lossyScale;
                    piece.GetComponent<MeshFilter>().sharedMesh = saved;
                    piece.GetComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
                    piece.GetComponent<BoxCollider>().size = Vector3.Max(saved.bounds.size, Vector3.one * .025f);
                    var body = piece.GetComponent<Rigidbody>();
                    body.mass = 2f;
                    body.linearDamping = .12f;
                    body.angularDamping = .65f;
                }
            }
            finally { Object.DestroyImmediate(model); }
        });
        AssetDatabase.SaveAssets();
    }

    private static void SaveEffect(string name, Action<GameObject> configure)
    {
        var root = new GameObject(name);
        try
        {
            configure(root);
            PrefabUtility.SaveAsPrefabAsset(root, RetroApache.Effects + name + ".prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void AddParticles(GameObject root, Material material, Color color, float life, float size, int burst, float rate)
    {
        var system = root.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = system.main;
        main.duration = 2;
        main.loop = rate > 0;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * .7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.25f, burst > 0 ? 2.6f : .55f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * .5f, size);
        main.startColor = color;
        main.startRotation = new ParticleSystem.MinMaxCurve(-Mathf.PI, Mathf.PI);
        main.maxParticles = 96;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = system.emission;
        emission.rateOverTime = rate;
        if (burst > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)burst) });
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = size * .24f;
        var fade = system.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.58f, .55f), new GradientAlphaKey(0, 1) });
        fade.color = gradient;
        var renderer = root.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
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
            Require(bundle && bundle.LoadAsset<GameObject>("RetroApache_P") &&
                bundle.LoadAsset<GameObject>(RetroApache.Effects + "Retro Apache Rocket.prefab"), "Apache assets were unavailable in gphys.");
            GPhys.Plugin.Instance.NPCBundle = bundle;
            var shader = bundle.LoadAsset<Shader>(GoldSrcGeometry.GraphPath);
            Require(shader && shader.isSupported, "The bundled map shader was unavailable.");
            typeof(GoldSrcGeometry).GetField("mapShader", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, shader);
            GoldSrcGeometry.SkyBrushShader = bundle.LoadAsset<Shader>(GoldSrcGeometry.SkyBrushPath);
            var install = SteamGoldSrcMaps.Discover();
            string file = install.Maps.First(path => Path.GetFileNameWithoutExtension(path) == "c2a5a" && install.Collection(path) == "Half-Life");
            var room = new GoldSrcRoom(file, install);
            var scene = await room.LoadFixture(null);
            var io = scene.GetRootGameObjects().Select(root => root.GetComponent<GoldSrcEntityIO>()).First(value => value);
            var binding = io.Find("apache");
            Require(binding && binding.BoundNpc is RetroApache, "The map did not spawn its bound Apache.");
            var apache = (RetroApache)binding.BoundNpc;
            Require(apache.disableThinking && !binding.IsOn && apache.NextCorner == "apache_p1",
                "The Apache did not wait for its authored startup trigger.");
            Require(apache.GetComponentInChildren<Animator>().runtimeAnimatorController.animationClips.Single().isLooping &&
                apache.GetComponentsInChildren<Transform>().Any(child => child.name == "Bone05"), "The rotor animation or chin gun bone was missing.");

            var trigger = io.Actors.First(actor => actor.Entity.ClassName == "trigger_once" && actor.Entity.Get("target") == "apache");
            var think = typeof(RetroApache).GetMethod("Think", BindingFlags.Instance | BindingFlags.NonPublic);
            var route = new List<string>();
            var spawn = apache.transform.position;
            var cameraCenter = spawn;
            Vector3 cameraOffset = new(10.3f, 5.1f, 11.1f);
            var listener = new GameObject("Apache test listener").AddComponent<AudioListener>();
            Time.captureFramerate = 30;
            AudioListener.volume = .28f;
            using var frames = new GoldSrcCampaignVideo.Frames(Path.Combine(output, "frames"));
            using var wav = new RetroHoundeyeFixture.CaptureAudio(Path.Combine(output, "listener.wav"));

            await Awaitable.NextFrameAsync();
            int hoverAt = -1;
            float startingHealth = apache.CurrentHealth;
            bool rotorWasPlaying = false;
            float lowestUp = 1f;
            Vector3 settledPosition = default;
            Vector3 previousHeading = apache.transform.forward;
            for (int i = 0; i < 2300; i++)
            {
                if (i == 24)
                {
                    Require((apache.transform.position - spawn).sqrMagnitude < .002f, "The Apache moved before activation.");
                    trigger.Receive(GoldSrcUse.On, null, null);
                    Require(!apache.disableThinking && binding.IsOn, "The authored trigger did not activate the Apache.");
                }
                if (i == 55)
                {
                    var second = io.Actors.First(actor => actor != trigger && actor.Entity.ClassName == "trigger_once" && actor.Entity.Get("target") == "apache");
                    second.Receive(GoldSrcUse.On, null, null);
                    Require(binding.IsOn && !apache.disableThinking, "The second trigger incorrectly stopped the Apache.");
                }
                if (apache.canThink && i % 3 == 0) think.Invoke(apache, null);
                Require(apache && !apache.IsDead && apache.CurrentHealth == startingHealth, "The undamaged Apache died or lost health on its route.");
                lowestUp = Mathf.Min(lowestUp, Vector3.Dot(apache.transform.up, Vector3.up));
                Require(Vector3.Angle(previousHeading, apache.transform.forward) < 6f, "The Apache snapped around instead of turning.");
                previousHeading = apache.transform.forward;
                if (apache.CornersReached > route.Count)
                {
                    route.Add(apache.LastCorner);
                    Debug.Log($"Apache reached {apache.LastCorner} on frame {i} (next {apache.NextCorner}).");
                    if (route.Count == 4)
                    {
                        Require(route.SequenceEqual(new[] { "apache_p1", "apache_p2", "apache_p3", "apache_p2" }),
                            $"Unexpected c2a5a route {string.Join(", ", route)}.");
                        io.Find("apache_p3").Entity.Remove("target");
                        rotorWasPlaying = apache.GetComponent<AudioSource>().isPlaying;
                    }
                    else if (route.Count == 5 && apache.NextCorner.Length == 0)
                    {
                        Require(apache.GetCurrentState() == "Hover", "The Apache did not switch to hover after its final corner.");
                        hoverAt = i;
                    }
                }
                if (hoverAt >= 0 && i == hoverAt + 150) settledPosition = apache.transform.position;
                if (hoverAt >= 0 && i == hoverAt + 240)
                {
                    Require((apache.transform.position - settledPosition).sqrMagnitude < .25f, "The Apache drifted after settling into a hover.");
                    break;
                }
                if (i == 2299)
                    throw new InvalidOperationException($"Timed out in c2a5a. Reached [{string.Join(", ", route)}], next {apache.NextCorner}, at {apache.transform.position}.");
                Vector3 focus = apache.WorldSpaceCenter();
                cameraCenter = Vector3.Lerp(cameraCenter, focus, .3f);
                Vector3 view = FindCamera(cameraCenter, cameraOffset, apache ? apache.transform : null);
                var rotation = Quaternion.LookRotation(cameraCenter - view);
                listener.transform.SetPositionAndRotation(view, rotation);
                frames.Capture(view, rotation);
                wav.Capture();
                await Awaitable.NextFrameAsync();
            }

            Require(lowestUp > .73f && rotorWasPlaying && wav.HasSound,
                $"The Apache lost its upright attitude or rotor audio. Lowest up dot {lowestUp:F3}.");
            apache.TakeDamage(27f, GTHealth.DamageType.Bullet, apache.WorldSpaceCenter(), -apache.transform.forward);
            Require(apache.CurrentHealth == startingHealth - 27f && apache.DeflectProjectiles() && !apache.CanBleed,
                "The Apache must still take full bullet damage and never bleed.");
            Debug.Log($"Apache survived the loop and terminal hover. Lowest up dot {lowestUp:F3}.");
            wav.Dispose();
            await room.UnloadFixture(scene);
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), failure.ToString());
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static Vector3 FindCamera(Vector3 focus, Vector3 offset, Transform helicopter)
    {
        for (int i = 0; i < 8; i++)
        {
            var candidate = focus + Quaternion.AngleAxis(i * 45, Vector3.up) * offset;
            if (Physics.CheckSphere(candidate, .3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Linecast(candidate, focus, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                helicopter && hit.transform.IsChildOf(helicopter)) return candidate;
        }
        return focus + Vector3.up * 5f - Vector3.forward * 3f;
    }

    private static void Require(bool valid, string failure)
    {
        if (!valid) throw new InvalidOperationException(failure);
    }
}
