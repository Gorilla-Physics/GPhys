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
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class BarnacleFixture
{
    const string Key = "GPhys.Barnacle.Check";
    static Camera camera;
    static Texture2D pixels;
    static int frames;
    static string error;
    static Barnacle npc;

    public static void Run()
    {
        try
        {
            BarnacleImporter.Bake();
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
            Check();
        };
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message + " at frame " + frames +
            (npc ? " state=" + npc.GetCurrentState() + " tip=" + npc.m_vecTip + " altitude=" + npc.m_flAltitude : ""));
    }

    static GameObject Cube(Vector3 position, Vector3 size)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        obj.transform.position = position;
        obj.transform.localScale = size;
        return obj;
    }

    static async Awaitable Step(int count = 1)
    {
        for (int i = 0; i < count; i++)
        {
            await Awaitable.NextFrameAsync();
            Require(error == null, error);
            camera.Render();
            RenderTexture.active = camera.targetTexture;
            pixels.ReadPixels(new Rect(0, 0, 640, 720), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes("Frames/f" + frames++.ToString("D5") + ".png", pixels.EncodeToPNG());
        }
    }

    static async Awaitable Until(Func<bool> test, string label, int limit = 300)
    {
        while (!test() && limit-- > 0) await Step();
        Require(test(), label);
        Debug.Log("Verified " + label + " at " + frames);
    }

    static async void Check()
    {
        try
        {
            Application.logMessageReceived += (msg, trace, kind) =>
            {
                if (kind == LogType.Exception || kind == LogType.Error || kind == LogType.Assert) error = msg;
            };
            Time.captureFramerate = 30;
            UnityEngine.Random.InitState(1234);
            Directory.CreateDirectory("Frames");
            camera = new GameObject("Camera").AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.fieldOfView = 44;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.12f, .16f, .2f);
            camera.targetTexture = new RenderTexture(640, 720, 24);
            pixels = new Texture2D(640, 720, TextureFormat.RGB24, false);
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 3;
            light.transform.rotation = Quaternion.Euler(-30, 200, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.gray;
            Cube(Vector3.down * .1f, new Vector3(10, .2f, 10));
            Cube(Vector3.up * 4.1f, new Vector3(10, .2f, 10));
            Physics.SyncTransforms();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BarnacleImporter.Prefab);
            var host = Object.Instantiate(prefab, Vector3.up * 4, Quaternion.identity);
            npc = host.AddComponent<Barnacle>();
            npc.SpawnFlagsBits = 1 << 17;
            camera.transform.position = new Vector3(.8f, 2.7f, 1.6f);
            camera.transform.LookAt(Vector3.up * 3.55f);
            await Step(30);
            camera.transform.position = new Vector3(1, 1.5f, 5.5f);
            camera.transform.LookAt(Vector3.up * 2);
            Require(npc.m_flAltitude == 0 && !Object.FindObjectsByType<BarnacleTongueTip>(FindObjectsSortMode.None).Any(), "ambush");
            npc.InputSetDropTongueSpeed(160);
            npc.InputDropTongue();
            await Until(() => npc.m_vecTip.y < .5f, "tongue extends");
            await Step(30);
            Require(Mathf.Abs(npc.m_vecTip.y - .304f) < .25f, "tip height");
            Require(host.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("idle01"), "idle");
            var prop = Cube(Vector3.up * .48f, Vector3.one * .48f);
            var body = prop.AddComponent<Rigidbody>();
            body.mass = 80;
            await Step(15);
            Require(npc.GetCurrentState() == "Idle", "heavy prop was picked up");
            body.mass = 5;
            await Until(() => npc.GetCurrentState() == "Lifting", "prop grab");
            await Until(() => body.position.y > 2, "joint lifts prop");
            await Until(() => npc.GetCurrentState() == "Idle", "animation spits prop");
            await Step(10);
            Require(!Barnacle.Lifted.Contains(body) && !Object.FindAnyObjectByType<FixedJoint>(), "joint release");
            Object.Destroy(prop);
            await Until(() => npc.m_vecTip.y < .55f, "tongue resets");
            var prey = Cube(Vector3.up * .55f, Vector3.one * .45f).AddComponent<GNPC>();
            await Until(() => prey.IsBarnacleCaptive && prey.transform.position.y > 1, "NPC capture");
            npc.InputLetGo();
            Require(!prey.IsBarnacleCaptive && !prey.disableThinking, "NPC release");
            Object.Destroy(prey.gameObject);
            await Until(() => npc.m_vecTip.y < .55f, "tongue resets again");
            var victim = Cube(Vector3.up * .55f, Vector3.one * .4f).AddComponent<GNPC>();
            var hidden = victim.gameObject.AddComponent<SphereCollider>();
            hidden.enabled = false;
            var doll = Cube(new Vector3(15, 1, 0), Vector3.one * .35f);
            doll.name = "TestRagdoll";
            doll.AddComponent<Rigidbody>().mass = 3;
            victim.RagdollCounterpart = doll;
            await Until(() => victim.IsBarnacleCaptive && victim.transform.position.y > 1, "ragdoll joint lifts NPC");
            Require(!victim.GetComponent<Renderer>().enabled, "victim and ragdoll both visible");
            npc.InputLetGo();
            await Step(2);
            Require(!victim.IsBarnacleCaptive && victim.GetComponent<Renderer>().enabled && !hidden.enabled &&
                !GameObject.Find("TestRagdoll(Clone)"), "rescued NPC duplicated or gained a collider");
            Object.Destroy(victim.gameObject);
            Object.Destroy(doll);
            await Until(() => npc.m_vecTip.y < .55f, "ragdoll release");
            var crab = Cube(Vector3.up * .55f, Vector3.one * .4f).AddComponent<Headcrab>();
            await Until(() => crab && crab.IsDead, "bite animation kills prey");
            Require(npc.GetCurrentState() == "Idle", "release after bite");
            Object.Destroy(crab.gameObject);
            await Until(() => npc.m_vecTip.y < .55f, "reset before player");
            var player = Cube(Vector3.up * .7f, new Vector3(.35f, .8f, .35f));
            GTPlayer.Instance = player.AddComponent<GTPlayer>();
            GTPlayer.Instance.locomotionEnabledLayers = 123;
            GorillaTagger.Instance = player.AddComponent<GorillaTagger>();
            GorillaTagger.Instance.headCollider = GorillaTagger.Instance.bodyCollider = player.GetComponent<Collider>();
            GTHealth.Instance = player.AddComponent<GTHealth>();
            await Until(() => Barnacle.isABarnacleAttackingAlready && player.transform.position.y > 1.2f, "player lift");
            Require(GPhysGorTag.isInVehicle && GTPlayer.Instance.locomotionEnabledLayers.value == 0, "locomotion lock");
            await Until(() => GTHealth.Instance.currentHealth < 100, "player bite");
            Require(GTHealth.Instance.currentHealth == 85, "player bite damage");
            npc.TakeDamageClub(1);
            Require(!Barnacle.isABarnacleAttackingAlready && !GPhysGorTag.isInVehicle &&
                GTPlayer.Instance.locomotionEnabledLayers.value == 123, "player release on death");
            Object.Destroy(player);
            await Until(() => npc.GetCurrentState() == "Dead", "death settles", 450);
            Require(HL2Props.Count > 0, "death gibs");
            Require(Barnacle.Lifted.Count == 0, "orphaned captures");
            await Step(10);
            File.WriteAllText("frames.txt", frames.ToString());
            Debug.Log("Barnacle fixture passed");
            EditorApplication.Exit(0);
        }
        catch (Exception ex) { Debug.LogException(ex); EditorApplication.Exit(1); }
    }
}
