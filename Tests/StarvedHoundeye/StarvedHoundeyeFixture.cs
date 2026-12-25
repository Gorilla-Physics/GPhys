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

// Films the starved houndeye's ragdoll in a bare project: StarvedHoundeyeRagdoll.cs (the shipped
// builder, copied in by Run.ps1) runs on the real HD Houndeye.fbx, laid out like StarvedHoundeye_P.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class StarvedHoundeyeFixture
{
    const string Fbx = "Assets/M/HD Houndeye.fbx";

    public static void Run()
    {
        string outDir = Environment.GetEnvironmentVariable("FIXTURE_OUT");
        Directory.CreateDirectory(outDir);
        var failures = new List<string>();
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            Physics.gravity = new Vector3(0, -9.81f, 0);

            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 2f;
            var groundMat = new Material(Shader.Find("Standard")) { color = new Color(.35f, .37f, .33f) };
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;
            var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
            step.transform.position = new Vector3(.9f, .15f, 0);
            step.transform.localScale = new Vector3(.6f, .3f, 2f);
            step.GetComponent<Renderer>().sharedMaterial = groundMat;

            var light = new GameObject("sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50, -30, 0);
            RenderSettings.ambientLight = new Color(.45f, .45f, .5f);

            GameObject live = MakeHoundeye(new Vector3(0, .02f, 0), Quaternion.Euler(0, 90, 0));
            Shoot(live, outDir, "0_live", failures);
            foreach (var r in live.GetComponentsInChildren<SkinnedMeshRenderer>()) Debug.Log($"[fixture] skin {r.name} bounds {r.bounds.center:F3} size {r.bounds.size:F3}");
            foreach (var bt in live.GetComponentsInChildren<Transform>()) if (bt.name.StartsWith("HoundEye.")) Debug.Log($"[fixture] bone {bt.name} {live.transform.InverseTransformPoint(bt.position) * 0.012575399f:F3}");

            GameObject corpse = MakeHoundeye(live.transform.position + Vector3.up * .25f, live.transform.rotation);
            live.SetActive(false);
            GPhys.Types.Objects.StarvedHoundeyeRagdoll.Build(corpse, live.transform, new Vector3(2.2f, .6f, .3f));

            var bodies = corpse.GetComponentsInChildren<Rigidbody>();
            var joints = corpse.GetComponentsInChildren<CharacterJoint>();
            Debug.Log($"[fixture] bodies={bodies.Length} joints={joints.Length}");
            if (bodies.Length != 9) failures.Add($"expected 9 bodies, got {bodies.Length}");
            if (joints.Length != 8) failures.Add($"expected 8 joints, got {joints.Length}");
            if (corpse.GetComponent<Collider>() || corpse.GetComponent<Rigidbody>()) failures.Add("walker root body survived");

            Shoot(corpse, outDir, "1_built", failures);
            ShootColliders(corpse, outDir, "1_colliders", failures);
            float t = 0;
            int frame = 0;
            for (int i = 1; i <= 240; i++)
            {
                Physics.Simulate(1f / 60f);
                t += 1f / 60f;
                if (i % 30 == 0) Shoot(corpse, outDir, $"2_t{++frame}", failures);
            }
            ShootColliders(corpse, outDir, "3_settled_colliders", failures);

            foreach (var rb in bodies)
            {
                if (rb.position.y < -.05f) failures.Add($"{rb.name} fell through the floor ({rb.position.y:F2})");
                if (rb.position.magnitude > 6f) failures.Add($"{rb.name} flew off ({rb.position})");
                if (rb.linearVelocity.magnitude > .5f) failures.Add($"{rb.name} still moving {rb.linearVelocity.magnitude:F2} m/s");
            }
            float lowest = float.MaxValue;
            foreach (var c in corpse.GetComponentsInChildren<Collider>()) lowest = Mathf.Min(lowest, c.bounds.min.y);
            Debug.Log($"[fixture] settled, lowest collider at {lowest:F3}, body at {bodies[0].position:F2}");
            if (lowest > .04f) failures.Add($"corpse is hovering, lowest collider {lowest:F3} m up");
            foreach (var j in joints)
            {
                float gap = Vector3.Distance(j.transform.TransformPoint(j.anchor), j.connectedBody.transform.TransformPoint(j.connectedAnchor));
                if (gap > .05f) failures.Add($"{j.name} joint pulled apart {gap:F3} m");
            }
        }
        catch (Exception e)
        {
            failures.Add(e.ToString());
        }

        File.WriteAllText(Path.Combine(outDir, "result.txt"), failures.Count == 0 ? "PASS" : "FAIL\n" + string.Join("\n", failures));
        Debug.Log(failures.Count == 0 ? "[fixture] PASS" : "[fixture] FAIL\n" + string.Join("\n", failures));
        EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
    }

    static GameObject MakeHoundeye(Vector3 pos, Quaternion rot)
    {
        var root = new GameObject("StarvedHoundeye_P");
        root.transform.SetPositionAndRotation(pos, rot);
        root.transform.localScale = Vector3.one * 0.012575399f;
        var rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        var box = root.AddComponent<BoxCollider>();
        box.size = new Vector3(41.48f, 5.7f, 71.8f);
        box.center = new Vector3(0, 1.17f, 0);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Fbx));
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition = new Vector3(0, 0, 26.6f);
        model.transform.localScale = Vector3.one * 2f;
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/M/houndeye_skeleton_run.anim");
        if (clip) clip.SampleAnimation(model, .2f);
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            if (r.name.Contains("_lod")) r.gameObject.SetActive(false);
        return root;
    }

    static void ShootColliders(GameObject subject, string dir, string name, List<string> failures)
    {
        var skins = subject.GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach (var r in skins) r.enabled = false;
        var mat = new Material(Shader.Find("Standard")) { color = new Color(.9f, .35f, .2f) };
        var made = new List<GameObject>();
        foreach (var col in subject.GetComponentsInChildren<Collider>())
        {
            GameObject g;
            float unit = col.transform.lossyScale.x;
            if (col is CapsuleCollider cap)
            {
                g = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                g.transform.SetPositionAndRotation(col.transform.TransformPoint(cap.center), col.transform.rotation * Quaternion.Euler(90, 0, 0));
                g.transform.localScale = new Vector3(cap.radius * 2 * unit, cap.height * .5f * unit, cap.radius * 2 * unit);
            }
            else if (col is SphereCollider sph)
            {
                g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.transform.position = col.transform.TransformPoint(sph.center);
                g.transform.localScale = Vector3.one * sph.radius * 2 * unit;
            }
            else continue;
            UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            g.GetComponent<Renderer>().sharedMaterial = mat;
            g.transform.SetParent(subject.transform, true);
            made.Add(g);
        }
        Shoot(subject, dir, name, failures);
        foreach (var g in made) UnityEngine.Object.DestroyImmediate(g);
        foreach (var r in skins) r.enabled = true;
    }

    static void Shoot(GameObject subject, string dir, string name, List<string> failures)
    {
        Bounds b = new Bounds(subject.transform.position, Vector3.one * .1f);
        foreach (var r in subject.GetComponentsInChildren<Renderer>()) if (r.enabled && r.gameObject.activeInHierarchy) b.Encapsulate(r.bounds);
        var cam = new GameObject("cam").AddComponent<Camera>();
        cam.backgroundColor = new Color(.12f, .13f, .16f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.fieldOfView = 40;
        var rt = new RenderTexture(1280, 640, 24);
        cam.targetTexture = rt;
        var tex = new Texture2D(1280, 640, TextureFormat.RGB24, false);
        var shots = new[] { new Vector3(.2f, .6f, -1f), new Vector3(1f, .9f, .3f) };
        var panel = new Texture2D(1280, 1280, TextureFormat.RGB24, false);
        for (int s = 0; s < shots.Length; s++)
        {
            cam.transform.position = b.center + shots[s].normalized * Mathf.Max(1.2f, b.extents.magnitude * 3.2f);
            cam.transform.LookAt(b.center);
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1280, 640), 0, 0);
            tex.Apply();
            panel.SetPixels(0, (1 - s) * 640, 1280, 640, tex.GetPixels());
        }
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), panel.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(cam.gameObject);
        rt.Release();
    }
}
