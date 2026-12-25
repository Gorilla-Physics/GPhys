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

// Editor-only fixture: bakes the turret/camera prefabs, checks them and renders a still per sequence.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class TurretFixture
{
    static void Require(bool ok, string what) { if (!ok) throw new Exception("turret fixture: " + what); }

    public static void Run()
    {
        try
        {
            var files = TurretImporter.Bake();
            Directory.CreateDirectory("Renders");
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.12f, .16f, .2f);
            camera.fieldOfView = 40;
            var rt = new RenderTexture(512, 512, 24);
            camera.targetTexture = rt;
            var pixels = new Texture2D(512, 512, TextureFormat.RGB24, false);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 2.5f;
            sun.transform.rotation = Quaternion.Euler(35, 210, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.gray;

            foreach (var npc in TurretImporter.Npcs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TurretImporter.Prefab(npc));
                Require(prefab, "prefab " + npc);
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var renderers = go.GetComponentsInChildren<SkinnedMeshRenderer>();
                Require(renderers.Length == 1, npc + " renderer count");
                foreach (var r in renderers)
                    foreach (var m in r.sharedMaterials)
                        Require(m && m.shader.name == "Shader Graphs/ministrider_shader", npc + " body shader " + (m ? m.shader.name : "null"));
                Require(!go.GetComponentsInChildren<ParticleSystem>(true).Any(), npc + " has particle systems");
                foreach (var att in new[] { "eyes", "light" })
                    Require(go.GetComponentsInChildren<Transform>(true).Any(t => t.name == att), npc + " attachment " + att);
                var animator = go.GetComponentInChildren<Animator>();
                var clips = animator.runtimeAnimatorController.animationClips;
                Require(clips.Length > 0, npc + " clips");
                var eye = go.GetComponentsInChildren<Transform>(true).First(t => t.name == "eyes");
                Debug.Log($"[turret fixture] {npc}: {clips.Length} clips, eyes at {eye.position.ToString("F3")}");

                var bounds = renderers[0].bounds;
                foreach (var clip in clips)
                {
                    clip.SampleAnimation(animator.gameObject, clip.length);
                    renderers[0].sharedMesh.RecalculateBounds();
                    camera.transform.position = bounds.center + new Vector3(.9f, .35f, 1.3f) * Mathf.Max(bounds.size.magnitude, .5f);
                    camera.transform.LookAt(bounds.center);
                    camera.Render();
                    RenderTexture.active = rt;
                    pixels.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes($"Renders/{npc}_{clip.name}.png", pixels.EncodeToPNG());
                }
                Object.DestroyImmediate(go);
            }
            foreach (var mat in new[] { "combine_gun002", "metal_gibs" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(TurretImporter.GibDir + mat + ".mat");
                Require(m && m.shader.name == "Shader Graphs/ministrider_shader", "gib material " + mat);
            }
            Video(camera, rt, pixels);
            File.WriteAllLines("turret-files.txt", files);
            Debug.Log("Turret fixture passed: " + files.Count + " assets");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    sealed class Pose
    {
        public string bone; public float start, end; public Quaternion[] grid;
        public Pose(string bone, float start, float end, params Quaternion[] grid) { this.bone = bone; this.start = start; this.end = end; this.grid = grid; }
        public void Apply(Transform root, float v)
        {
            var b = root.GetComponentsInChildren<Transform>(true).First(t => t.name == bone);
            float t = Mathf.Clamp01((v - start) / (end - start)) * (grid.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(t), grid.Length - 2);
            b.localRotation = b.localRotation * Quaternion.Slerp(grid[i], grid[i + 1], t - i);
        }
    }

    static readonly Quaternion S = new Quaternion(1, 0, 0, 0), E = new Quaternion(-0.70709229f, 0, 0, 0.70712128f), W = new Quaternion(0.70709229f, 0, 0, 0.70712128f);
    static readonly Quaternion CS = new Quaternion(0.40219116f, 0.07305908f, 0.91262817f, 0.0038021f), CE = new Quaternion(-0.28439331f, -0.05163574f, -0.64532471f, 0.70711401f),
        CW = new Quaternion(0.28439331f, 0.05163574f, 0.64532471f, 0.70711401f);

    static (Pose yaw, Pose pitch, float yMin, float yMax, float pMin, float pMax) Aim(string npc) => npc switch
    {
        "FloorTurret" => (new Pose("Leftright", -60, 60, new Quaternion(-0.5f, 0, 0, 0.8660254f), new Quaternion(0.5f, 0, 0, 0.8660254f)),
                          new Pose("Gun", -15, 15, new Quaternion(0, 0, 0.17364502f, 0.9848083f), new Quaternion(0, 0, -0.17364502f, 0.9848083f)), -60, 60, -15, 15),
        "CeilingTurret" => (new Pose("LeftRight", -180, 180, S, E, Quaternion.identity, W, S),
                          new Pose("UpDown", -45, 90, new Quaternion(0, 0, 0.48001099f, 0.87726248f), new Quaternion(0, 0, -0.70709229f, 0.70712128f)), -180, 180, -45, 90),
        "CombineCamera" => (new Pose("Combine_Camera.bone3", -180, 180, CS, CE, Quaternion.identity, CW, CS),
                          new Pose("Combine_Camera.bone1", -45, 90, new Quaternion(0, 0.47998047f, 0, 0.87727918f), new Quaternion(0, -0.70709229f, 0, 0.70712128f)), -180, 180, -45, 90),
        _ => (null, null, 0, 0, 0, 0)
    };

    static int frames;
    static SkinnedMeshRenderer skin;
    static MeshFilter proxyFilter;
    static Mesh proxyMesh;

    static void Bind(SkinnedMeshRenderer smr)
    {
        skin = smr;
        proxyMesh ??= new Mesh { name = "TurretFixturePose" };
        var proxy = new GameObject("PoseProxy");
        proxy.transform.SetParent(smr.transform.root, true);
        proxyFilter = proxy.AddComponent<MeshFilter>();
        proxy.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
        smr.enabled = false;
    }

    static void Shot(Camera camera, RenderTexture rt, Texture2D pixels)
    {
        skin.BakeMesh(proxyMesh, true);
        proxyFilter.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
        proxyFilter.transform.localScale = Vector3.one;
        proxyFilter.sharedMesh = proxyMesh;
        camera.Render();
        RenderTexture.active = rt;
        pixels.ReadPixels(new Rect(0, 0, 512, 512), 0, 0);
        RenderTexture.active = null;
        File.WriteAllBytes("Frames/f" + frames++.ToString("D5") + ".png", pixels.EncodeToPNG());
    }

    static float Pitch(Transform t) => Mathf.Asin(Mathf.Clamp(t.forward.y, -1f, 1f)) * Mathf.Rad2Deg;

    static float Yaw(Transform t) { var f = Vector3.ProjectOnPlane(t.forward, Vector3.up); return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }

    static void Video(Camera camera, RenderTexture rt, Texture2D pixels)
    {
        if (Directory.Exists("Frames")) Directory.Delete("Frames", true);
        Directory.CreateDirectory("Frames");
        foreach (var npc in TurretImporter.Npcs)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TurretImporter.Prefab(npc)));
            var animator = go.GetComponentInChildren<Animator>();
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            Bind(smr);
            var clips = animator.runtimeAnimatorController.animationClips.GroupBy(c => c.name).Select(g => g.First()).ToArray();
            var rest = clips.FirstOrDefault(c => c.name.EndsWith("_idle")) ?? clips[0];
            rest.SampleAnimation(animator.gameObject, 0);
            var b = smr.bounds;
            float size = Mathf.Max(b.size.magnitude, .5f);
            camera.transform.position = b.center + new Vector3(.9f, .35f, 1.3f) * size;
            camera.transform.LookAt(b.center);

            foreach (var clip in clips)
            {
                int n = Mathf.Clamp(Mathf.CeilToInt(clip.length * 30f), 1, 120);
                for (int f = 0; f < n; f++) { clip.SampleAnimation(animator.gameObject, clip.length * f / Mathf.Max(1, n - 1)); Shot(camera, rt, pixels); }
                Debug.Log($"[turret fixture] video {npc} {clip.name}: {n} frames");
            }

            var moving = clips.FirstOrDefault(c => c.name.EndsWith("_deploy") || c.name.EndsWith("_retract"));
            if (moving)
            {
                var all = animator.GetComponentsInChildren<Transform>(true);
                moving.SampleAnimation(animator.gameObject, 0);
                var a = all.Select(t => t.localRotation).ToArray();
                moving.SampleAnimation(animator.gameObject, moving.length);
                float most = all.Select((t, i) => Quaternion.Angle(a[i], t.localRotation)).Max();
                Debug.Log($"[turret fixture] {npc} {moving.name} turns bones up to {most:F1} deg");
                Require(most > 5f, $"{npc} {moving.name} doesn't move the rig (curve paths?)");
                foreach (var binding in AnimationUtility.GetCurveBindings(moving))
                    Require(animator.transform.Find(binding.path), $"{npc} {moving.name} curve path {binding.path} misses the rig");
            }

            foreach (var c in new[] { rest, moving ?? rest })
            {
                c.SampleAnimation(animator.gameObject, c == rest ? 0 : c.length);
                smr.BakeMesh(proxyMesh, true);
                var lo = proxyMesh.vertices.Select(v => go.transform.InverseTransformPoint(smr.transform.TransformPoint(v)));
                float minY = lo.Min(v => v.y), maxY = lo.Max(v => v.y);
                var eyesNow = go.GetComponentsInChildren<Transform>(true).First(t => t.name == "eyes");
                Debug.Log($"[turret fixture] {npc} {c.name} mesh y {minY:F2}..{maxY:F2}, eyes y {go.transform.InverseTransformPoint(eyesNow.position).y:F2}");
                float eyeY = go.transform.InverseTransformPoint(eyesNow.position).y;
                bool ceiling = npc == "CeilingTurret" || npc == "CombineCamera";
                if (npc == "GroundTurret") Require(minY > -26f * .019f - .02f && maxY < .05f, $"{npc} {c.name} no longer fits the 26 HU spawn lift (mesh y {minY:F2}..{maxY:F2})");
                else if (!ceiling) Require(minY > -.15f, $"{npc} {c.name} pokes through the floor (mesh y {minY:F2}..{maxY:F2})");
                else if (c != rest) Require(eyeY < 0f && minY > -(80f * .019f), $"{npc} {c.name} doesn't hang its eyes below the mount (eyes y {eyeY:F2})");
            }

            var aim = Aim(npc);
            if (aim.yaw == null) { Object.DestroyImmediate(go); continue; }
            var open = clips.FirstOrDefault(c => c.name.EndsWith("_idlealert")) ?? clips.FirstOrDefault(c => c.name.EndsWith("_deploy")) ?? rest;
            float openT = open.name.EndsWith("_deploy") ? open.length : 0f;
            var eyes = go.GetComponentsInChildren<Transform>(true).First(t => t.name == "eyes");
            void Pose(float y, float p) { open.SampleAnimation(animator.gameObject, openT); aim.yaw.Apply(go.transform, y); aim.pitch.Apply(go.transform, p); }

            Pose(0, 0); float y0 = Yaw(eyes); float p0 = Pitch(eyes);
            float facing = Mathf.DeltaAngle(Yaw(go.transform), y0);
            Debug.Log($"[turret fixture] {npc} aim: at pose 0 the eyes face {facing:F1} deg off the turret's forward");
            Require(Mathf.Abs(facing) < 10f, $"{npc} eyes face {facing:F1} deg off forward at pose 0");
            Pose(30, 0); float y30 = Mathf.DeltaAngle(y0, Yaw(eyes));
            Pose(0, 10); float p10 = Pitch(eyes) - p0;
            Debug.Log($"[turret fixture] {npc} aim: yaw pose +30 turns eyes {y30:F1} deg (want -30), pitch pose +10 tilts eyes {p10:F1} deg (want negative)");
            Require(Mathf.Abs(y30 + 30f) < 6f, $"{npc} yaw pose +30 turned eyes {y30:F1} deg, want -30");
            Require(p10 < -3f, $"{npc} pitch pose +10 tilted eyes {p10:F1} deg, want down");

            for (int f = 0; f < 90; f++) { Pose(Mathf.Lerp(aim.yMin, aim.yMax, Mathf.PingPong(f / 45f, 1f)), 0); Shot(camera, rt, pixels); }
            for (int f = 0; f < 60; f++) { Pose(0, Mathf.Lerp(aim.pMin, aim.pMax, Mathf.PingPong(f / 30f, 1f))); Shot(camera, rt, pixels); }
            Object.DestroyImmediate(go);
        }
        File.WriteAllText("frames.txt", frames.ToString());
    }
}
