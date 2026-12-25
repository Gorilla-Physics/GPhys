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

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// films every headcrab prefab playing its controller states, so the baked clips and the
// ministrider_shader materials can be eyeballed. checks the states + shader exist first and fails loudly.
public static class HeadcrabVideoFixture
{
    const string G = "Assets/BundledAssets/GPhys/";
    const int W = 1280, H = 720, Fps = 30;
    const string Shader = "Shader Graphs/ministrider_shader";

    static readonly (string prefab, string label, string[] states)[] Crabs =
    {
        ("SlowHeadcrab_P", "classic", new[] { "Idle", "Run", "TurnLeft", "TurnRight", "Drown", "BurrowIn", "BurrowIdle", "BurrowOut" }),
        ("PoisonHeadcrab_P", "poison", new[] { "Idle", "Walk", "TurnLeft", "TurnRight", "Drown" }),
        ("Headcrab_P", "fast", null),   // null = every state its controller has
        ("BabyHeadcrab_P", "baby", null),
    };

    static string Arg(string name)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    public static void Run()
    {
        var problems = new List<string>();
        try
        {
            string outDir = Arg("-hcOut") ?? Path.GetFullPath("HeadcrabFrames");
            Directory.CreateDirectory(outDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.45f, .5f, .58f);
            RenderSettings.ambientEquatorColor = new Color(.3f, .3f, .3f);
            RenderSettings.ambientGroundColor = new Color(.15f, .13f, .12f);
            var sun = new GameObject("sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.6f; sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(40, -35, 0);
            var fill = new GameObject("fill").AddComponent<Light>();
            fill.type = LightType.Point; fill.range = 3; fill.intensity = 1.2f; fill.color = new Color(1f, .85f, .7f);
            fill.transform.position = new Vector3(-.5f, .5f, -.6f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * .5f;
            var fm = new Material(UnityEngine.Shader.Find("Universal Render Pipeline/Lit")); fm.color = new Color(.32f, .32f, .3f);
            floor.GetComponent<Renderer>().sharedMaterial = fm;

            var cam = new GameObject("cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.08f, .09f, .11f);
            cam.fieldOfView = 35; cam.nearClipPlane = .01f;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);

            foreach (var crab in Crabs)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(G + "Prefabs/" + crab.prefab + ".prefab");
                if (!prefab) { problems.Add(crab.prefab + " missing"); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;

                // shader check: every body renderer on ministrider, eyes excepted
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m && m.shader.name != Shader && !m.name.ToLower().Contains("eye"))
                            problems.Add($"{crab.label}: {r.name}/{m.name} uses {m.shader.name}");

                var anim = go.GetComponentInChildren<Animator>(true);
                var ctrl = anim ? anim.runtimeAnimatorController as AnimatorController : null;
                if (!ctrl) { problems.Add(crab.label + ": no AnimatorController"); UnityEngine.Object.DestroyImmediate(go); continue; }
                var all = ctrl.layers[0].stateMachine.states.Select(s => s.state).ToList();
                var names = crab.states ?? all.Where(s => s.motion is AnimationClip).Select(s => s.name).ToArray();

                var bounds = new Bounds(go.transform.position, Vector3.zero);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                float dist = Mathf.Max(bounds.extents.magnitude, .08f) * 4.2f;
                Vector3 focus = bounds.center;

                int frame = 0;
                string dir = Path.Combine(outDir, crab.label); Directory.CreateDirectory(dir);
                foreach (var n in names)
                {
                    var st = all.FirstOrDefault(s => s.name == n);
                    var clip = st?.motion as AnimationClip;
                    if (!clip) { problems.Add($"{crab.label}: no state/clip '{n}'"); continue; }
                    // loops play twice so you can see the seam, one-shots once plus a beat of hold
                    float len = Mathf.Max(clip.length, 1f / Fps);
                    float total = clip.isLooping ? Mathf.Max(len * 2, 2f) : len + .6f;
                    int frames = Mathf.CeilToInt(total * Fps);
                    for (int f = 0; f < frames; f++, frame++)
                    {
                        float t = f / (float)Fps;
                        clip.SampleAnimation(anim.gameObject, clip.isLooping ? t % len : Mathf.Min(t, len));
                        float yaw = 30 + frame * .6f;   // slow orbit to show off the phong
                        var off = Quaternion.Euler(18, yaw, 0) * new Vector3(0, 0, -dist);
                        cam.transform.position = focus + off; cam.transform.LookAt(focus);
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                        RenderTexture.active = null;
                        File.WriteAllBytes(Path.Combine(dir, $"f{frame:D5}.png"), tex.EncodeToPNG());
                    }
                    File.AppendAllText(Path.Combine(dir, "segments.txt"), $"{n}\t{clip.length:0.00}s\t{(clip.isLooping ? "loop" : "once")}\t{frames}\n");
                    Debug.Log($"headcrab fixture: {crab.label} {n} ({frames} frames)");
                }
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
        catch (Exception e) { problems.Add(e.ToString()); }

        foreach (var p in problems) Debug.LogError("headcrab fixture: " + p);
        File.WriteAllText(Arg("-hcResult") ?? "hc-result.txt", problems.Count == 0 ? "PASS" : string.Join("\n", problems));
        EditorApplication.Exit(problems.Count == 0 ? 0 : 1);
    }
}
#endif
