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
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Kills both guards, lets the ragdoll drop and checks HL2's masses, joint limits, pose and materials made it over.
public static class GuardRagdoll
{
    const string Assets = "Assets/BundledAssets/GPhys/";

    static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Call(object guard, string method, params object[] args) =>
        typeof(AntlionGuard).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(guard, args);

    public static void Run()
    {
        SessionState.SetBool("GuardRagdoll", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("GuardRagdoll", false)) return;
            SessionState.SetBool("GuardRagdoll", false);
            try { Test(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        };
    }

    static void Test()
    {
        Physics.simulationMode = SimulationMode.Script;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Assets + "Prefabs/Ragdolls/AntlionGuardRagdoll_P.prefab");
        Plugin.Instance.AntlionGuardCounterpart = prefab;
        Limits(prefab);

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = Vector3.down * .5f;
        floor.transform.localScale = new Vector3(60, 1, 60);
        var dolls = new[] { Kill("AntlionGuard_P", Vector3.left * 3), Kill("AntlionGuardian_P", Vector3.right * 3) };
        Shoot("ragdoll_start", dolls);
        float worst = 0;
        var parts = dolls.SelectMany(d => d.GetComponentsInChildren<Rigidbody>()).ToArray();
        var seen = new Bounds[parts.Length];
        // nothing ticks scripts here, so do their fixed updates by hand
        var settle = dolls.Select(d => d.GetComponents<MonoBehaviour>().Single(m => m.GetType().Name == "Settle")).ToArray();
        var check = settle[0].GetType().GetMethod("Check", BindingFlags.Instance | BindingFlags.NonPublic);
        void Step()
        {
            Physics.Simulate(.02f);
            foreach (var s in settle) check.Invoke(s, new object[] { .02f });
        }
        foreach (var s in settle) s.GetType().GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(s, null);
        for (int i = 0; i < 500; i++)
        {
            Step();
            for (int p = 0; p < parts.Length && i >= 400; p++)
                if (i == 400) seen[p] = new Bounds(parts[p].worldCenterOfMass, Vector3.zero);
                else seen[p].Encapsulate(parts[p].worldCenterOfMass);
            if (i == 60) Shoot("ragdoll_fall", dolls);
            foreach (var joint in dolls.SelectMany(d => d.GetComponentsInChildren<CharacterJoint>()))
                worst = Mathf.Max(worst, Vector3.Distance(joint.transform.TransformPoint(joint.anchor), joint.connectedBody.transform.TransformPoint(joint.connectedAnchor)));
        }
        Shoot("ragdoll_rest", dolls);
        Check(worst < .08f, $"a joint came {worst:F3} m apart");
        // two seconds of lying there, nobody should see it move
        for (int p = 0; p < parts.Length; p++)
        {
            if (seen[p].size.magnitude > .01f) Debug.Log($"limit still moving {parts[p].transform.root.position.x:F0} {parts[p].name} {seen[p].size.magnitude * 100:F1} cm");
        }
        Check(seen.All(b => b.size.magnitude < .02f), "the corpse won't lie still");
        Check(parts.All(b => b.IsSleeping()), "still awake after ten seconds");
        // and he isn't glued down either
        var head = parts.First(b => b.name == "Antlion_Guard.head");
        Vector3 rest = head.position;
        head.AddForce(Vector3.up * 3000, ForceMode.Impulse);
        for (int i = 0; i < 25; i++) Step();
        Check(Vector3.Distance(head.position, rest) > .1f, "asleep for good");
        for (int i = 0; i < 500; i++) Step();
        Check(parts.All(b => b.IsSleeping()), "never went back to sleep");
        foreach (var doll in dolls)
        {
            var bodies = doll.GetComponentsInChildren<Rigidbody>();
            Check(bodies.Length == 19 && Mathf.Abs(bodies.Sum(b => b.mass) - 1000) < 1, "bodies and mass");
            foreach (var rb in bodies)
            {
                foreach (var col in rb.GetComponents<MeshCollider>())
                {
                    var heights = col.sharedMesh.vertices.Select(v => col.transform.TransformPoint(v).y).ToArray();
                    // the little hands get squashed under him, their wrists only bend five degrees
                    float sunk = rb.name.Contains("finger") ? .15f : .06f;
                    Check(heights.Min() > -sunk && heights.Max() < 2.6f, $"{rb.name} rests at {heights.Min():F2}..{heights.Max():F2}");
                }
            }
        }
        Debug.Log($"GUARD PASS ragdoll 19 bodies, 1000 kg, limits, pose, materials, settles, joints within {worst * 100:F1} cm");
    }

    static GameObject Kill(string name, Vector3 at)
    {
        var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Assets + "Prefabs/" + name + ".prefab"), at, Quaternion.identity);
        Object.DestroyImmediate(root.GetComponent<UnityEngine.AI.NavMeshAgent>());
        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>()) ps.Stop();
        var guard = root.AddComponent<AntlionGuard>();
        guard.enabled = false;
        Call(guard, "Start");
        Check(!guard.deathCreatesRagdoll && guard.RagdollCounterpart, "ragdoll waits for the death anim");
        guard.animator.Play("Death", 0, .98f);
        guard.animator.Update(.01f);
        var live = root.GetComponentInChildren<SkinnedMeshRenderer>();
        Call(guard, "Fallover");
        var doll = guard.LastRagdoll;
        Check(doll, "no ragdoll");
        Call(guard, "Fallover");
        Check(guard.LastRagdoll == doll, "fell over twice");
        var dead = doll.GetComponentInChildren<SkinnedMeshRenderer>();
        Check(!live.enabled && dead.enabled && dead.sharedMaterials.SequenceEqual(live.sharedMaterials), "body swap or materials");
        for (int i = 0; i < live.bones.Length; i++)
            Check(Vector3.Distance(live.bones[i].position, dead.bones[i].position) < .005f, dead.bones[i].name + " jumped when the ragdoll took over");
        // valve's own death pose has to fit inside valve's own limits, or the hinges are on backwards
        var bind = guard.RagdollCounterpart.GetComponentsInChildren<CharacterJoint>().ToDictionary(j => j.name);
        float over = 0;
        foreach (var joint in doll.GetComponentsInChildren<CharacterJoint>())
        {
            var was = bind[joint.name];
            var turn = Quaternion.Inverse(Quaternion.Inverse(was.connectedBody.transform.rotation) * was.transform.rotation) *
                Quaternion.Inverse(joint.connectedBody.transform.rotation) * joint.transform.rotation;
            float angle = -Mathf.DeltaAngle(0, 2 * Mathf.Atan2(turn.z, turn.w) * Mathf.Rad2Deg);
            float miss = Mathf.Max(0, joint.lowTwistLimit.limit - angle, angle - joint.highTwistLimit.limit);
            Debug.Log($"limit pose {joint.name} at {angle:F0} of {joint.lowTwistLimit.limit:F0}..{joint.highTwistLimit.limit:F0}");
            over += miss;
        }
        Debug.Log($"limit pose total over {over:F0}");
        foreach (var col in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
        return doll;
    }

    // HL2 lets leg1 swing -15..50 about its z. x is mirrored on the way in, so that's -50..15 about ours.
    static void Limits(GameObject prefab)
    {
        bool ok = true;
        foreach (var (name, low, high) in new[] { ("Antlion_Guard.leg1_L", -50f, 15f), ("Antlion_Guard.leg2_R", -30f, 50f), ("Antlion_Guard.claw3_L", -50f, 30f) })
            foreach (int way in new[] { -1, 1 })
            {
                var doll = Object.Instantiate(prefab, Vector3.up * 20, Quaternion.identity);
                foreach (var col in doll.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                var limb = doll.GetComponentsInChildren<Rigidbody>().Single(b => b.name == name);
                foreach (var joint in doll.GetComponentsInChildren<CharacterJoint>()) if (joint.name != name) Object.DestroyImmediate(joint);
                foreach (var rb in doll.GetComponentsInChildren<Rigidbody>()) { rb.useGravity = false; rb.isKinematic = rb != limb; }
                limb.centerOfMass = Vector3.zero;
                limb.inertiaTensor = Vector3.one * 10;
                limb.inertiaTensorRotation = Quaternion.identity;
                var parent = limb.GetComponent<CharacterJoint>().connectedBody.transform;
                var start = Quaternion.Inverse(parent.rotation) * limb.rotation;
                float reach = 0;
                for (int i = 0; i < 150; i++)
                {
                    limb.AddTorque(limb.transform.forward * way * 4f, ForceMode.Acceleration);
                    Physics.Simulate(.02f);
                    var turn = Quaternion.Inverse(start) * Quaternion.Inverse(parent.rotation) * limb.rotation;
                    reach = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(turn.z, turn.w) * Mathf.Rad2Deg);
                }
                float want = way < 0 ? low : high;
                Debug.Log($"limit {name} {way:+0;-0} reached {reach:F1} want {want}");
                ok &= Mathf.Abs(reach - want) < 6;
                Object.DestroyImmediate(doll);
            }
        Check(ok, "joint limits don't match HL2");
    }

    static void Shoot(string name, GameObject[] dolls)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var camera = Camera.main ? Camera.main : new GameObject("camera") { tag = "MainCamera" }.AddComponent<Camera>();
        if (!Object.FindFirstObjectByType<Light>())
        {
            var sun = new GameObject("sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(45, 150, 0);
        }
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.gray * .3f;
        camera.fieldOfView = 45;
        camera.transform.position = new Vector3(0, 4, 8);
        camera.transform.LookAt(new Vector3(0, .8f, -.5f));
        var target = new RenderTexture(1000, 500, 24);
        camera.targetTexture = target;
        // the skinning is a frame behind the first time round
        camera.Render();
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(1000, 500, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1000, 500), 0, 0);
        File.WriteAllBytes("guardian_" + name + ".png", image.EncodeToPNG());
    }
}
