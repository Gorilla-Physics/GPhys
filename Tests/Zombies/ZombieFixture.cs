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
using GPhys.Types.Studio;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;

public static class ZombieFixture
{
    public static void Run()
    {
        ZombieAssets.Apply();
        StudioAssets.Texture = name => AssetDatabase.LoadAssetAtPath<Texture2D>(ZombieAssets.Zombie + "Textures/" + name + ".png")
            ?? throw new Exception("Missing texture " + name);
        StudioAssets.Material = name => AssetDatabase.LoadAssetAtPath<Material>(ZombieAssets.Shader + name + ".mat");
        var camera = new GameObject("Camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.12f, .16f, .19f);
        camera.fieldOfView = 40;
        camera.targetTexture = new RenderTexture(768, 640, 24);
        var pixels = new Texture2D(768, 640, TextureFormat.RGB24, false);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray;
        var light = new GameObject("Key").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(35, 210, 0);
        light.intensity = 2;
        foreach (string key in ZombieAssets.Keys)
        {
            var host = new GameObject(key);
            var face = new StudioFace(File.ReadAllBytes(ZombieAssets.Zombie + "Faces/" + key + "Face.bytes"));
            var library = new StudioAnimLibrary(File.ReadAllBytes(ZombieAssets.Zombie + key + "Anims.bytes"));
            var rig = face.Build(host.transform);
            if (rig.Renderers.Length == 0 || rig.Renderers.Any(r => r.sharedMaterial.shader.name != StudioFace.BodyShaderName))
                throw new Exception("Missing mesh or wrong shader for " + key);
            var anim = host.AddComponent<StudioAnimator>();
            anim.Init(library, rig);
            if (key.Contains("Gib") || key.EndsWith("Legs"))
            {
                UnityEngine.Object.DestroyImmediate(host);
                continue;
            }
            if (!anim.SetActivity("ACT_IDLE", true)) throw new Exception(key + " missing idle");
            anim.Tick(0);
            var head = face.Hitboxes.First(h => h.group == 1);
            var center = rig.Bones[head.bone].TransformPoint((head.min + head.max) * .5f);
            if (!ZombieHitTest.IsHead(rig, center) || ZombieHitTest.IsHead(rig, center + Vector3.up * 3))
                throw new Exception(key + " head hitbox mismatch");
            var mesh = rig.Renderers.First();
            var ray = new Ray(mesh.bounds.center - Vector3.forward * 5, Vector3.forward);
            if (!ZombieHitTest.ClosestHit(rig.Renderers, ray, 10, out var impact) ||
                ZombieHitTest.ClosestHit(rig.Renderers, ray, Vector3.Distance(ray.origin, impact) - .01f, out _))
                throw new Exception(key + " weapon ray ignored obstruction");
            mesh.enabled = false;
            if (ZombieHitTest.ClosestHit(new[] { mesh }, ray, 10, out _)) throw new Exception(key + " hidden mesh took damage");
            mesh.enabled = true;
            var events = new HashSet<string>();
            void Group(string name, bool enabled)
            {
                foreach (var r in rig.Renderers.Where(r => r.name.StartsWith(name + "/"))) r.enabled = enabled;
            }
            Group("headcrab5", false);
            anim.AnimEvent += e =>
            {
                events.Add(e.name);
                if (e.name == "AE_ZOMBIE_POISON_PICKUP_CRAB") { Group("headcrab2", false); Group("headcrab5", true); }
                if (e.name == "AE_ZOMBIE_POISON_THROW_CRAB") Group("headcrab5", false);
            };
            string dir = "Frames/" + key;
            Directory.CreateDirectory(dir);
            int frame = 0;
            var acts = new List<string> { "ACT_IDLE", key == "ZombieFast" ? "ACT_RUN" : "ACT_WALK", "ACT_MELEE_ATTACK1" };
            if (key == "ZombiePoison" || key == "ZombieFast") acts.Add("ACT_RANGE_ATTACK1");
            if (key == "ZombiePoison") acts.Add("ACT_RANGE_ATTACK2");
            foreach (var act in acts)
            {
                if (!anim.SetActivity(act, true)) throw new Exception(key + " missing " + act);
                int count = Mathf.Clamp(Mathf.CeilToInt(anim.SequenceDuration() * 30), 30, 150);
                for (int i = 0; i < count; i++)
                {
                    anim.Tick(1f / 30);
                    bool torso = key.EndsWith("Torso");
                    var focus = Vector3.up * (torso ? .25f : .66f);
                    camera.transform.position = focus + Quaternion.Euler(-12, 32 * Mathf.Sin(frame * .027f), 0) * Vector3.forward * (torso ? 1.65f : 2.75f);
                    camera.transform.LookAt(focus);
                    camera.Render();
                    RenderTexture.active = camera.targetTexture;
                    pixels.ReadPixels(new Rect(0, 0, 768, 640), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes(dir + "/f" + frame++.ToString("D5") + ".png", pixels.EncodeToPNG());
                }
            }
            Debug.Log(key + " events " + string.Join(", ", events));
            if (key == "ZombieFast" && !events.Contains("AE_FASTZOMBIE_LEAP")) throw new Exception("Missing leap");
            if (key == "ZombiePoison" && (!events.Contains("AE_ZOMBIE_POISON_PICKUP_CRAB") || !events.Contains("AE_ZOMBIE_POISON_THROW_CRAB")))
                throw new Exception("Missing crab events");
            File.WriteAllText(dir + "/count.txt", frame.ToString());
            UnityEngine.Object.DestroyImmediate(host);
        }
        Debug.Log("Zombie fixture passed");
    }
}
