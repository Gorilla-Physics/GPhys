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
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using GPhys;
using GPhys.Types;
using GPhys.Types.Studio;
using GPhys.Types.Objects;
using Object = UnityEngine.Object;
using DamageType = GPhys.Types.GTHealth.DamageType;

public static class ZombiePlay
{
    const string Key = "GPhys.ZombiePlay";
    static readonly string[] Variants = { "ZombieClassic", "ZombieClassicTorso", "ZombiePoison", "ZombieFast", "ZombieFastTorso", "Zombine" };
    static Camera camera;
    static Texture2D pixels;
    static BaseZombie npc;
    static TestTarget target;
    static GameObject arena;
    static int frame;
    static string folder, previous, error;
    static bool capture;
    static readonly List<string> trace = new List<string>();
    static readonly List<string> checks = new List<string>();
    static Vector3 focus;
    static float radius;
    static float furthest, highest;
    static string variant;

    public static void Run()
    {
        try
        {
            ZombieAssets.Apply();
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            SessionState.SetBool(Key, false);
            Test();
        };
    }

    static void Require(bool ok, string reason)
    {
        if (ok) return;
        throw new Exception($"{variant} frame {frame}: {reason}. State {previous}, position {(npc ? npc.transform.position : Vector3.zero)}");
    }

    static void Mark(string message)
    {
        string line = $"{variant} | {frame / 30f:F2}s | {message}";
        checks.Add(line);
        Debug.Log("Verified " + line);
    }

    static GameObject Shape(PrimitiveType type, Vector3 at, Vector3 scale, Color color, bool solid = false)
    {
        var obj = GameObject.CreatePrimitive(type);
        obj.transform.SetParent(arena.transform);
        obj.transform.position = at;
        obj.transform.localScale = scale;
        if (!solid) obj.GetComponent<Collider>().enabled = false;
        obj.GetComponent<Renderer>().material.color = color;
        return obj;
    }

    static void SetUp()
    {
        Time.captureFramerate = 30;
        StudioAssets.Bytes = name => File.ReadAllBytes(ZombieAssets.Zombie + (name.EndsWith("Face") ? "Faces/" : "") + name + ".bytes");
        StudioAssets.Texture = name => AssetDatabase.LoadAssetAtPath<Texture2D>(ZombieAssets.Zombie + "Textures/" + name + ".png");
        StudioAssets.Material = name => AssetDatabase.LoadAssetAtPath<Material>(ZombieAssets.Shader + name + ".mat");
        Plugin.Instance.mainMixer = AssetDatabase.LoadAssetAtPath<UnityEngine.Audio.AudioMixer>(Plugin.Root + "Audio/Mixer/MainMixer.mixer");
        camera = new GameObject("Tracking camera").AddComponent<Camera>();
        camera.gameObject.AddComponent<AudioListener>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.08f,.12f,.17f);
        camera.fieldOfView = 38;
        camera.targetTexture = new RenderTexture(960,540,24);
        pixels = new Texture2D(960,540,TextureFormat.RGB24,false);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.68f,.72f,.79f);
        var light = new GameObject("Key").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(44, 235, 0);
        light.intensity = 2.5f;
        light.shadows = LightShadows.Soft;

        arena = new GameObject("Stage");
        var floor = Shape(PrimitiveType.Cube, Vector3.down * .1f, new Vector3(22,.2f,28), new Color(.28f,.34f,.39f),true);
        for (int i = -8; i <= 12; i++)
        {
            var tint = new Color(.35f,.42f,.46f);
            Shape(PrimitiveType.Cube, new Vector3(0,0,i), new Vector3(18,.002f,.012f),tint);
            Shape(PrimitiveType.Cube, new Vector3(i,0,0), new Vector3(.012f,.002f,28),tint);
        }
        var sources = new List<NavMeshBuildSource>
        {
            new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, transform = Matrix4x4.Translate(floor.transform.position),
                size = floor.transform.localScale }
        };
        var nav = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources, new Bounds(Vector3.zero, new Vector3(22,6,28)),Vector3.zero,Quaternion.identity);
        Require(nav && NavMesh.AddNavMeshData(nav).valid, "NavMesh build failed");
    }

    static TestTarget Target(float z)
    {
        var obj = new GameObject("Target");
        obj.transform.position = Vector3.forward * z;
        var col = obj.AddComponent<CapsuleCollider>();
        col.radius = .23f;
        col.height = 1.4f;
        col.center = Vector3.up * .7f;
        var orange = new Color(1f,.46f,.12f);
        var steel = new Color(.11f,.15f,.19f);
        void Part(PrimitiveType type, float y, Vector3 size, Color tint)
        {
            var part = Shape(type, obj.transform.position + Vector3.up * y, size, tint);
            part.transform.SetParent(obj.transform);
        }
        Part(PrimitiveType.Cylinder,.05f,new Vector3(.52f,.05f,.52f),steel);
        Part(PrimitiveType.Cylinder,.32f,new Vector3(.12f,.29f,.12f),steel);
        Part(PrimitiveType.Capsule,.82f,new Vector3(.45f,.36f,.45f),orange);
        Part(PrimitiveType.Cylinder,.86f,new Vector3(.46f,.04f,.46f),Color.white);
        Part(PrimitiveType.Sphere,1.31f,Vector3.one*.32f,orange);
        var dummy = obj.AddComponent<TestTarget>();
        dummy.maxHealth = 500;
        dummy.IsDangerous = true;
        return dummy;
    }

    static async Awaitable Step(int count = 1)
    {
        for (int i = 0; i < count; i++)
        {
            await Awaitable.NextFrameAsync();
            Require(error == null, error);
            string state = npc && !npc.IsDead ? npc.GetCurrentState() : "Dead";
            string line = $"{state}|{target.ZombieHits}|{target.ZombieDamage:0.#}|{Plugin.Instance.createdObjects.Count(o => o && o.GetComponent<Headcrab>())}";
            if (line != previous)
            {
                trace.Add($"{frame}|{line}");
                previous = line;
            }
            if (npc)
            {
                var p = npc.transform.position;
                furthest = Mathf.Max(furthest, p.z);
                highest = Mathf.Max(highest, p.y);
                var t = target.transform.position;
                float height = variant.EndsWith("Torso") ? .44f : .72f;
                focus = Vector3.Lerp(focus,(p+t)*.5f + Vector3.up*height, .14f);
                radius = Mathf.Lerp(radius, Mathf.Max(height < .5f ? 2.85f : 3.35f, (t-p).magnitude * 1.07f + 1.1f), .12f);
            }
            if (capture)
            {
                camera.transform.position = focus + new Vector3(.91f,.32f,.32f) * radius;
                camera.transform.LookAt(focus);
                camera.Render();
                RenderTexture.active = camera.targetTexture;
                pixels.ReadPixels(new Rect(0,0,960,540),0,0);
                RenderTexture.active = null;
                File.WriteAllBytes(folder + "/f" + frame.ToString("D5") + ".jpg",pixels.EncodeToJPG(95));
            }
            frame++;
        }
    }

    static async Awaitable Until(Func<bool> condition, string message, int timeout = 390)
    {
        while (!condition() && timeout-- > 0) await Step();
        Require(condition(), message);
        Mark(message);
    }

    static async Awaitable Scenario(string key)
    {
        variant = key;
        Debug.Log("TEST " + key);
        frame = 0;
        previous = "";
        trace.Clear();
        highest = furthest = 0;
        folder = "PlayFrames/" + key;
        Directory.CreateDirectory(folder);
        bool torso = key.EndsWith("Torso"), poison = key == "ZombiePoison", fast = key.StartsWith("ZombieFast");
        bool zombine = key == "Zombine";
        float range = torso ? 2.25f : poison ? 8 : fast ? 7 : zombine ? 6 : 3.7f;
        focus = Vector3.forward * range * .5f + Vector3.up * .7f;
        radius = range * 1.07f + 1.1f;
        target = Target(range);
        Rigidbody prop = null;
        if (key == "ZombieClassic")
        {
            var box = Shape(PrimitiveType.Cube,new Vector3(.16f,.25f,1.15f),Vector3.one * .5f,new Color(.07f,.68f,.75f),true);
            prop = box.AddComponent<Rigidbody>();
            prop.mass = 8;
            prop.Sleep();
        }
        Physics.SyncTransforms();
        var obj = new GameObject(key);
        if (fast) npc = obj.AddComponent<FastZombie>();
        else if (poison) npc = obj.AddComponent<PoisonZombie>();
        else if (zombine) npc = obj.AddComponent<Zombine>();
        else npc = obj.AddComponent<Zombie>();
        GameObject player = null;
        if (zombine)
        {
            player = new GameObject("Player");
            player.transform.position = new Vector3(1.4f, 0, range - .6f);
            GPhys.Abstracts.GNPC.GlobalGorillaTransform = player.transform;
            if (!Plugin.Instance.GrenadePrefab)
            {
                var frag = Shape(PrimitiveType.Capsule, Vector3.zero, new Vector3(.07f,.09f,.07f), new Color(.2f,.27f,.16f), true);
                frag.transform.SetParent(null);
                frag.AddComponent<Rigidbody>();
                frag.SetActive(false);
                Plugin.Instance.GrenadePrefab = frag;
            }
        }
        npc.m_fIsTorso = torso;
        await Step(3);
        Require(npc.Body && npc.Body.Rig && npc.Body.Rig.Face != null && npc.FaceName == key + "Face", "incorrect body");
        Require(obj.GetComponent<NavMeshAgent>().isOnNavMesh, "missing NavMesh agent");
        await Until(() => npc.Body.Enemy == target.transform, "acquired target", 60);
        if (prop)
        {
            await Until(() => prop.linearVelocity.z > 5, "prop swatted toward target", 150);
            await Until(() => prop.position.z > 2.4f, "prop travelled through scene", 60);
            await Step(12);
            Object.Destroy(prop.gameObject);
        }
        if (fast && !torso)
        {
            await Until(() => highest > .15f, "leap left ground");
            await Until(() => npc.transform.position.y < .08f && obj.GetComponent<NavMeshAgent>().updatePosition, "landed after leap");
        }
        if (poison)
        {
            var objects = Plugin.Instance.createdObjects;
            await Until(() => objects.Any(o => o && o.GetComponent<Headcrab>()), "threw poison headcrab");
            var crab = objects.First(o => o && o.GetComponent<Headcrab>()).GetComponent<Headcrab>();
            Require(crab.headcrabType == HeadcrabType.Poison, "wrong headcrab type");
            float launch = crab.transform.position.z;
            await Until(() => crab && crab.transform.position.z > launch + .6f, "thrown crab in flight", 55);
            await Step(22);
        }
        if (zombine)
        {
            var z = (Zombine)npc;
            await Until(() => z.IsSprinting, "started sprinting", 240);
            var zr = npc.Body.Rig;
            var zh = zr.Face.Hitboxes.First(h => h.group == 1);
            float zhp = npc.Health;
            npc.TakeDamage(6, DamageType.Bullet, npc.transform.position, Vector3.back);
            npc.TakeDamage(4, DamageType.Bullet, zr.Bones[zh.bone].TransformPoint((zh.min + zh.max) * .5f), Vector3.back);
            Require(Mathf.Approximately(npc.Health, zhp - 11), "zombine bullet multipliers");
            Mark("body and head bullet damage");
            await Until(() => z.HasGrenade, "pulled grenade", 900);
            Require(z.Activity == "ACT_ZOMBINE_GRENADE_PULL" || z.Activity.Contains("GRENADE") || z.Activity == "ACT_ZOMBINE_ATTACK_FAST", "not on a grenade activity: " + z.Activity);
            int before = ExplosiveObject.Explosions;
            await Until(() => ExplosiveObject.Explosions > before, "grenade exploded", 200);
            Require(target.BlastHits > 0, "blast missed the target");
            Mark("target caught in the blast");
            if (player) Object.Destroy(player);
            GPhys.Abstracts.GNPC.GlobalGorillaTransform = null;
            if (z.IsDead)
            {
                await Until(() => Plugin.Instance.createdObjects.Any(o => o && o.GetComponent<Ragdoll>()) || Object.FindObjectsByType<Ragdoll>(FindObjectsSortMode.None).Length > 0, "zombine ragdolled by its own frag", 30);
                await Step(45);
                File.WriteAllLines(folder + "/events.txt",trace);
                File.WriteAllText(folder + "/count.txt",frame.ToString());
                return;
            }
        }
        await Until(() => target.ZombieHits > 0, "zombie damaged target", 540);
        Require(furthest > .35f, "no chase movement");
        await Step(18);
        var rig = npc.Body.Rig;
        var head = rig.Face.Hitboxes.First(h => h.group == 1);
        var point = rig.Bones[head.bone].TransformPoint((head.min + head.max)*.5f);
        float hp = npc.Health;
        npc.TakeDamage(6, DamageType.Bullet, npc.transform.position, Vector3.back);
        Require(Mathf.Approximately(npc.Health,hp-3), "body bullet multiplier");
        npc.TakeDamage(4,DamageType.Bullet,point,Vector3.back);
        Require(Mathf.Approximately(npc.Health,hp-11), "head bullet multiplier");
        Mark("body and head bullet damage");
        await Step(12);
        int liveCrabs = Plugin.Instance.createdObjects.Count(o => o && o.GetComponent<Headcrab>());
        npc.TakeDamage(npc.Health + 10, DamageType.Normal);
        if (poison)
        {
            int released = Plugin.Instance.createdObjects.Count(o => o && o.GetComponent<Headcrab>()) - liveCrabs;
            Require(released == 2, "expected two remaining nest crabs");
            Mark("released both remaining headcrabs");
        }
        await Until(() => Plugin.Instance.createdObjects.Any(o => o && o.GetComponent<Ragdoll>()), "ragdoll created", 20);
        var doll = Plugin.Instance.createdObjects.First(o => o && o.GetComponent<Ragdoll>());
        var bodies = doll.GetComponentsInChildren<Rigidbody>();
        Require(bodies.Any(b => !b.isKinematic), "no dynamic corpse bodies");
        var initial = bodies.Select(b => b.position).ToArray();
        await Step(55);
        Require(bodies.Where((b,i) => b && Vector3.Distance(b.position,initial[i]) > .08f).Any(), "corpse did not move");
        Mark("ragdoll physics");
        File.WriteAllLines(folder + "/events.txt",trace);
        File.WriteAllText(folder + "/count.txt",frame.ToString());
    }

    static async void Test()
    {
        try
        {
            capture = !Environment.GetCommandLineArgs().Contains("-checksOnly");
            Application.logMessageReceived += (message,stack,type) =>
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) error ??= message;
            };
            SetUp();
            Require(error == null, error);
            int failures = 0;
            foreach (var key in Variants)
            {
                UnityEngine.Random.InitState(734);

                try { await Scenario(key); }
                catch (Exception ex)
                {
                    failures++;
                    Debug.LogError("FAIL " + key + " " + ex + "\n" + string.Join("\n",trace.TakeLast(15)));
                }
                if (npc) Object.Destroy(npc.gameObject);
                if (target) Object.Destroy(target.gameObject);
                foreach (var obj in Plugin.Instance.createdObjects) if (obj) Object.Destroy(obj);
                Plugin.Instance.createdObjects.Clear();
                foreach (var body in arena.GetComponentsInChildren<Rigidbody>()) Object.Destroy(body.gameObject);
                error = null;
                await Awaitable.NextFrameAsync();
                await Awaitable.NextFrameAsync();
                Require(error == null, error);
            }
            File.WriteAllLines("results.txt",checks);
            if (failures == 0) Debug.Log("PASS zombie play tests");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }
}

