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
using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// The ep2 one: materials, glows, poison, cave manners and the sounds. Leaves guardian_*.png behind when there's a GPU.
public static class GuardianRegression
{
    const string Assets = "Assets/BundledAssets/GPhys/";

    static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static object Call(object guard, string method, params object[] args) =>
        typeof(AntlionGuard).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(guard, args);
    static object Get(object from, string field) =>
        from.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(from);

    public static void Run()
    {
        SessionState.SetBool("GuardianRegression", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("GuardianRegression", false)) return;
            SessionState.SetBool("GuardianRegression", false);
            try { Test(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        };
    }

    static AntlionGuard Spawn(string prefab, bool cavern, Vector3 at)
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Assets + "Prefabs/" + prefab + ".prefab"), at, Quaternion.identity);
        Object.DestroyImmediate(root.GetComponent<UnityEngine.AI.NavMeshAgent>());
        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>()) ps.Stop();
        var guard = root.AddComponent<AntlionGuard>();
        guard.m_bCavernBreed = guard.m_bInCavern = cavern;
        guard.enabled = false;
        Call(guard, "Start");
        return guard;
    }

    static void Test()
    {
        GSounds.Load = name => AssetDatabase.FindAssets(name + " t:AudioClip").Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetFileNameWithoutExtension(p) == name).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).FirstOrDefault();
        var sprite = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        sprite.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Assets + "Materials/AntlionGrub/grubflare1.png"));
        sprite.SetFloat("_Surface", 1);
        sprite.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        sprite.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        sprite.SetFloat("_ZWrite", 0);
        sprite.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        sprite.SetOverrideTag("RenderType", "Transparent");
        sprite.renderQueue = 3000;
        AntlionGrub.Glow = sprite;

        foreach (string name in new[] { "Pain_Roar", "ShellCrack", "FrustratedRoar", "FarStepLight", "FarStepHeavy", "Anger", "Death" })
            Check(((AudioClip[])typeof(AntlionGuard).GetProperty(name, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)).All(c => c),
                name + " is missing a clip");

        var plain = Spawn("AntlionGuard_P", false, Vector3.left * 3);
        var guardian = Spawn("AntlionGuardian_P", true, Vector3.right * 3);
        var body = guardian.GetComponentInChildren<SkinnedMeshRenderer>();
        Check(body.sharedMaterials.Length == 2 && body.sharedMaterials[0].name == "antlionguardian" &&
            body.sharedMaterials[0].shader.name == "Shader Graphs/ministrider_shader", "body material");
        Check(body.sharedMaterials[1].shader.name == "GPhys/Guardian Self Illum" && body.sharedMaterials[1].shader.isSupported, "self illum material");
        Check(((MeshRenderer[])Get(guardian, "m_hCaveGlow")).All(g => g && g.enabled), "glow sprites");
        Check(((MeshRenderer[])Get(plain, "m_hCaveGlow")).All(g => !g), "the plain guard shouldn't glow");

        // down to twelve, never past it, and only in the caves
        GTHealth.Instance = new GameObject("player").AddComponent<GTHealth>();
        var player = GTHealth.Instance.transform;
        foreach (var guard in new[] { plain, guardian }) guard.GlobalGorillaTransform = player;
        GTHealth.Instance.currentHealth = 100;
        plain.ChargeDamage(player);
        Check(GTHealth.Instance.currentHealth == 80, "plain charge damage");
        GTHealth.Instance.currentHealth = 100;
        guardian.ChargeDamage(player);
        Check(GTHealth.Instance.currentHealth == 12 && GTHealth.Instance.Hits.Last().type == GTHealth.DamageType.Poison, "poison");
        GTHealth.Instance.currentHealth = 25;
        guardian.ChargeDamage(player);
        Check(GTHealth.Instance.currentHealth == 5, "no poison under twelve");

        // everyone else gets told the floor and works it out themselves
        var remote = new GameObject("remote").AddComponent<VRRig>();
        guardian.ChargeDamage(remote.transform);
        plain.ChargeDamage(remote.transform);
        Check(GPhys.PhysNetwork.PhysNetworking.Poisoned.Count == 1 && GPhys.PhysNetwork.PhysNetworking.Poisoned[0] == (remote, 12f), "remote poison");

        // he runs you down instead of charging, and swings without stopping
        player.position = guardian.transform.position + Vector3.forward * 2;
        guardian.currentTarget = plain.currentTarget = player;
        Call(guardian, "StartTask", AntlionGuard.State.Hunting, 0);
        for (int i = 0; i < 3; i++) Call(guardian, "UpdateLocomotion", Vector3.forward * AntlionGuard.ChargeSpeed, false, .02f);
        guardian.animator.Update(.2f);
        Check(guardian.animator.GetCurrentAnimatorStateInfo(0).IsName("MoveLayer.ChargeLoop"), "cavern gallop");
        Check(!guardian.ShouldCharge(Vector3.zero, Vector3.forward * 10, false, false), "cavern guards don't charge");
        GTHealth.Instance.currentHealth = 100;
        Call(guardian, "RunTask", 0f);
        Check(GTHealth.Instance.currentHealth == 12 && guardian.state == AntlionGuard.State.ChargeStop, "clothesline");

        guardian.SetBurrowed(true);
        Check(((MeshRenderer[])Get(guardian, "m_hCaveGlow")).All(g => !g.enabled), "burrowed glow");
        guardian.SetBurrowed(false);
        float before = guardian.CurrentHealth;
        guardian.TakeDamage(60, GTHealth.DamageType.Blast);
        Check(guardian.CurrentHealth < before && guardian.state != AntlionGuard.State.HeavyDamage, "cavern guards don't flinch");

        // three barks used to be three full volume roars on top of each other
        Call(plain, "StartTask", AntlionGuard.State.Melee, 0);
        var growl = Get(plain, "m_pGrowlHighSound");
        var step = growl.GetType().GetMethod("Update");
        Call(plain, "VoiceRoar");
        float peak = 0, volume = 0;
        for (int i = 0; i < 300; i++)
        {
            step.Invoke(growl, new object[] { .01f });
            volume = (float)growl.GetType().GetProperty("Volume").GetValue(growl);
            peak = Mathf.Max(peak, volume);
        }
        Check(peak > .95f && volume == 0, $"growl envelope peaked at {peak} and ended at {volume}");

        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) Shoot(plain, guardian);
        Debug.Log("GUARD PASS guardian materials, glows, poison, cave manners, sounds");
    }

    static void Shoot(AntlionGuard plain, AntlionGuard guardian)
    {
        foreach (var guard in new[] { plain, guardian })
        {
            Call(guard, "StartTask", AntlionGuard.State.Idle, 0);
            guard.animator.SetFloat("MoveX", 0);
            guard.animator.SetFloat("MoveZ", 0);
            guard.animator.Update(.5f);
        }
        guardian.GetComponentInChildren<SkinnedMeshRenderer>().enabled = true;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = Vector3.down * .5f;
        floor.transform.localScale = new Vector3(40, 1, 40);
        var sun = new GameObject("sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(45, 150, 0);
        var camera = new GameObject("camera") { tag = "MainCamera" }.AddComponent<Camera>();
        camera.backgroundColor = new Color(.03f, .04f, .04f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.fieldOfView = 45;
        var target = new RenderTexture(1280, 640, 24);
        camera.targetTexture = target;
        var image = new Texture2D(1280, 640, TextureFormat.RGB24, false);
        void Take(string name, Vector3 from, Vector3 at, float light)
        {
            sun.intensity = light;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white * (light * .25f);
            camera.transform.position = from;
            camera.transform.LookAt(at);
            foreach (var guard in new[] { plain, guardian }) Call(guard, "LateUpdate");
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 640), 0, 0);
            File.WriteAllBytes("guardian_" + name + ".png", image.EncodeToPNG());
        }
        Take("front", new Vector3(0, 2.6f, 9), new Vector3(0, 1.1f, 0), 1.2f);
        Take("back", new Vector3(0, 4, -9), new Vector3(0, 1.1f, 0), 1.2f);
        Take("dark", new Vector3(0, 4, -9), new Vector3(0, 1.1f, 0), .05f);
        Take("side", new Vector3(9, 2, 1), new Vector3(3, 1.1f, 0), .3f);
    }
}
