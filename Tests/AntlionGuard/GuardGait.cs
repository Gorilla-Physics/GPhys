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
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Drives the guard's body at the speeds the game uses and measures what the feet and knees really do.
public static class GuardGait
{
    const float Dt = 1f / 72f, HU = .019f;

    public static void Run()
    {
        SessionState.SetBool("GuardGait", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("GuardGait", false)) return;
            SessionState.SetBool("GuardGait", false);
            try { Measure(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        };
    }

    static object Call(AntlionGuard guard, string method, params object[] args) =>
        typeof(AntlionGuard).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(guard, args);

    sealed class Leg
    {
        public AntlionGuardFootIK ik;
        public Transform tip, foot, knee, hip;
        public Vector3 plant;
        public bool was;
        public float slip, drag, twist, sink, flip;
        public Vector3 bend;
    }

    static Vector3 Bend(Leg l) => Vector3.ProjectOnPlane(l.knee.position - l.hip.position, (l.foot.position - l.hip.position).normalized).normalized;

    static float Ground(Vector3 at, Transform self) => Physics.RaycastAll(at + Vector3.up * 2, Vector3.down, 6)
        .Where(h => !h.transform.IsChildOf(self)).Select(h => h.point.y).DefaultIfEmpty(-10).Max();

    static void Block(Vector3 at, Vector3 size)
    {
        var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.transform.position = at;
        b.transform.localScale = size;
    }

    static void Measure()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/AntlionGuard_P.prefab");
        Block(new Vector3(0, -.5f, 0), new Vector3(400, 1, 400));
        for (int i = 0; i < 60; i++) Block(new Vector3(100 + (i % 2) * 1.2f, 0, i * 1.7f), new Vector3(1.6f, .3f, .8f));
        var root = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
        Object.DestroyImmediate(root.GetComponent<UnityEngine.AI.NavMeshAgent>());
        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>()) ps.Stop();
        var guard = root.AddComponent<AntlionGuard>();
        guard.enabled = false;
        Call(guard, "Start");
        var animator = guard.animator;
        animator.enabled = true;
        var update = typeof(AntlionGuard).GetMethod("UpdateLocomotion", BindingFlags.Instance | BindingFlags.NonPublic);

        var trace = Environment.GetEnvironmentVariable("GUARD_TRACE") == null ? null : new List<string>();
        var report = new List<string> { "case                 leg       slip   drag  twist   sink   flip" };
        void Case(string name, AntlionGuard.State state, float speedHU, Vector3 dir, float turn, Vector3 from, float hurt, float seconds)
        {
            root.transform.SetPositionAndRotation(from, Quaternion.identity);
            animator.SetFloat("HurtAmount", hurt);
            Call(guard, "StartTask", state, 0);
            var legs = guard.GetComponentsInChildren<AntlionGuardFootIK>().Select(ik =>
            {
                var tip = ik.follow.data.sourceObjects[0].transform;
                var foot = tip.name.EndsWith("_ending") ? tip.parent : tip;
                return new Leg { ik = ik, tip = tip, foot = foot, knee = foot.parent, hip = foot.parent.parent };
            }).ToArray();
            var velocity = dir * (speedHU * HU);
            for (int i = 0; i < seconds / Dt; i++)
            {
                root.transform.Rotate(0, turn * Dt, 0);
                if (turn != 0) velocity = root.transform.rotation * dir * (speedHU * HU);
                root.transform.position += velocity * Dt;
                Physics.SyncTransforms();
                if (update != null) update.Invoke(guard, new object[] { velocity, false, 1f });
                else
                {
                    animator.SetFloat("MoveX", Mathf.Clamp(velocity.x / AntlionGuard.RunSpeed, -1, 1));
                    animator.SetFloat("MoveZ", Mathf.Clamp(velocity.z / AntlionGuard.RunSpeed, -1, 1));
                }
                animator.Update(Dt);
                var pose = legs.Select(l => (tip: l.tip.position, bend: Bend(l), rot: l.foot.rotation)).ToArray();
                typeof(AntlionGuardFootIK).GetNestedType("Driver", BindingFlags.NonPublic).GetMethod("Evaluate").Invoke(
                    typeof(AntlionGuard).GetField("footTiming", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(guard), new object[] { Dt });
                if (trace != null && i < 60)
                    trace.Add($"{name} {i} n={animator.GetCurrentAnimatorStateInfo(0).normalizedTime:F3} trans={animator.IsInTransition(0)} clips={string.Join("|", animator.GetCurrentAnimatorClipInfo(0).Select(c => c.clip.name.Split('_').Last() + ":" + c.weight.ToString("F2")))} " +
                        string.Join(" ", legs.Select(l => $"[{l.ik.Contact:F2} {(l.ik.Planted ? "P" : "-")}{l.ik.PlantBlend:F2} {l.tip.position.y:F2}]")));
                for (int n = 0; n < legs.Length; n++)
                {
                    var l = legs[n];
                    var bend = Bend(l);
                    if (i > .5f / Dt)
                    {
                        // the lock starts while the claw's still swinging in, it only counts as slipping once it's down
                        bool down = l.tip.position.y - Ground(l.tip.position, root.transform) < (l.foot == l.tip ? 10 : 2) * HU;
                        bool locked = down && l.ik.Planted && l.ik.PlantBlend > .99f && !l.ik.Stepping;
                        if (locked && !l.was) l.plant = l.tip.position;
                        if (locked)
                        {
                            var d = l.tip.position - l.plant; d.y = 0;
                            l.slip = Mathf.Max(l.slip, d.magnitude);
                        }
                        l.was = locked;
                        l.drag = Mathf.Max(l.drag, Vector3.Distance(l.tip.position, pose[n].tip));
                        // a straight leg has no knee direction worth measuring
                        if (Vector3.ProjectOnPlane(l.knee.position - l.hip.position, (l.foot.position - l.hip.position).normalized).magnitude > .05f)
                        {
                            l.twist = Mathf.Max(l.twist, Vector3.Angle(bend, pose[n].bend));
                            l.flip = Mathf.Max(l.flip, Vector3.Angle(bend, l.bend) / Dt);
                        }
                        l.sink = Mathf.Max(l.sink, Ground(l.tip.position, root.transform) - l.tip.position.y);
                    }
                    l.bend = bend;
                }
            }
            foreach (var l in legs)
                report.Add($"{name,-20} {l.ik.name,-9} {l.slip,5:F3}  {l.drag,5:F3}  {l.twist,5:F0}  {l.sink,5:F3}  {l.flip,5:F0}");
        }

        float run = AntlionGuard.RunSpeed / HU;
        Case("chase", AntlionGuard.State.Hunting, run, Vector3.forward, 0, Vector3.zero, 0, 4);
        Case("chase diagonal", AntlionGuard.State.Hunting, 180, new Vector3(.707f, 0, .707f), 0, Vector3.zero, 0, 4);
        Case("chase slow", AntlionGuard.State.Hunting, 90, Vector3.forward, 0, Vector3.zero, 0, 4);
        Case("chase turning", AntlionGuard.State.Hunting, run, Vector3.forward, 60, Vector3.zero, 0, 4);
        Case("strafe", AntlionGuard.State.Hunting, 180, Vector3.right, 0, Vector3.zero, 0, 4);
        Case("chase over blocks", AntlionGuard.State.Hunting, run, Vector3.forward, 0, new Vector3(100, 0, 0), 0, 6);
        Case("turn on the spot", AntlionGuard.State.FaceCharge, 0, Vector3.zero, 200, Vector3.zero, 0, 3);
        Case("charge", AntlionGuard.State.ChargeLoop, AntlionGuard.ChargeSpeed / HU, Vector3.forward, 0, Vector3.zero, 0, 3);
        if (trace != null) File.WriteAllLines("trace.txt", trace);
        File.WriteAllLines("gait.txt", report);
        Debug.Log("GAIT DONE\n" + string.Join("\n", report));
    }
}
