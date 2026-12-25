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
using System.Linq;
using System.Reflection;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

public static class GuardRegression
{
    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static object Call(AntlionGuard guard, string method, params object[] args) =>
        typeof(AntlionGuard).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(guard, args);

    public static void Run()
    {
        SessionState.SetBool("GuardRegression", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    static void Listen()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("GuardRegression", false)) return;
            SessionState.SetBool("GuardRegression", false);
            try { Test(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        };
    }

    static void Test()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BundledAssets/GPhys/Prefabs/AntlionGuard_P.prefab");
        var ground = new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box,
            transform = Matrix4x4.Translate(Vector3.down * .5f), size = new Vector3(100, 1, 100), area = 0 };
        var data = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0),
            new List<NavMeshBuildSource> { ground }, new Bounds(Vector3.zero, new Vector3(100, 5, 100)),
            Vector3.zero, Quaternion.identity);
        Check(data && NavMesh.AddNavMeshData(data).valid, "fixture navmesh");
        Check(NavMesh.SamplePosition(Vector3.zero, out var floor, 1, NavMesh.AllAreas), "fixture floor");
        var root = Object.Instantiate(prefab, floor.position, Quaternion.identity);
        var animator = root.GetComponentInChildren<Animator>();
        var importer = (ModelImporter)AssetImporter.GetAtPath("Assets/BundledAssets/GPhys/Models/hl2-antlion-guard-rig/source/NPC_Guard.fbx");
        Check(Mathf.Approximately(importer.globalScale, .019f), "FBX scale");
        Check(root.transform.localScale == Vector3.one && animator.transform.localScale == Vector3.one, "prefab scale");
        var expected = new Dictionary<string, float> {
            ["Antlion_Guard.head"] = 33.667f, ["Antlion_Guard.foot_R"] = 46.31f,
            ["Antlion_Guard.claw3_L"] = 38.311f, ["claw3_L_ending"] = 60, ["claw3_R_ending"] = 60
        };
        var bones = root.GetComponentsInChildren<Transform>().Where(t => expected.ContainsKey(t.name)).ToArray();
        Check(bones.Length == expected.Count, "missing attachment");
        var clips = animator.runtimeAnimatorController.animationClips.Distinct().ToArray();
        Check(clips.Length > 0, "empty controller");
        foreach (var clip in clips)
        for (int i = 0; i <= 4; i++)
        {
            if (clip.name.EndsWith("_charge_anticipate") || clip.name.EndsWith("_charge_hit"))
            {
                animator.Rebind();
                animator.Play("MoveLayer.ChargeLoop", 0, .5f);
                animator.Play(clip.name.EndsWith("_charge_hit") ? "Additives.ChargeHit" : "Additives.Anticipate", 2, i / 4f);
                animator.Update(.001f);
            }
            else clip.SampleAnimation(animator.gameObject, clip.length * i / 4);
            foreach (var bone in bones)
                Check(Mathf.Abs(Vector3.Distance(bone.position, bone.parent.position) - expected[bone.name] * .019f) < .01f,
                    clip.name + " changed the length of " + bone.name);
        }
        animator.Rebind();
        var guard = root.AddComponent<AntlionGuard>();
        Call(guard, "Start");
        Check(root.GetComponentsInChildren<AntlionGuardFootIK>().Count(l => l.target && l.follow) == 4, "foot bindings");
        CheckFootTiming(guard);
        CheckFootsteps(guard);
        Call(guard, "StartTask", AntlionGuard.State.ChargeStop, 0);
        animator.Update(.1f);
        var stop = animator.GetCurrentAnimatorClipInfo(0).Single().clip;
        Check(animator.GetCurrentAnimatorStateInfo(0).IsName("MoveLayer.ChargeStop")
            && stop.name.EndsWith("_charge_stop") && !stop.isLooping && stop.frameRate == 30
            && Mathf.Approximately(stop.length, 55f / 30) && animator.speed == 1, "charge stop playback");
        Call(guard, "RunTask", 54f / 30);
        Check(guard.state == AntlionGuard.State.ChargeStop, "charge stop ended early");
        Call(guard, "RunTask", 55f / 30);
        Check(guard.state == AntlionGuard.State.Idle, "charge stop did not finish");
        Check(guard.CurrentHealth == 500, "skill health");
        var target = new GameObject("victim").AddComponent<GNPC>();
        target.transform.position = Vector3.forward * 2;
        guard.currentTarget = target.transform;
        Check(guard.agent.Warp(Vector3.zero), "agent placement");
        Check(!guard.ShouldCharge(Vector3.zero, Vector3.forward * 4, false, false), "charge too close");
        Check(!guard.ShouldCharge(Vector3.zero, Vector3.forward * 40, false, false), "charge too far");
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = Vector3.forward * 3 + Vector3.up;
        Physics.SyncTransforms();
        Check(!guard.ShouldCharge(Vector3.zero, Vector3.forward * 10, false, false), "charge through wall");
        Object.DestroyImmediate(wall);
        Check(guard.ShouldCharge(Vector3.zero, Vector3.forward * 10, true, false), "clear charge");
        Check(!guard.ShouldCharge(Vector3.zero, Vector3.forward * 10, true, false), "charge cooldown");
        Check((bool)Call(guard, "MeleeAttack1Conditions", .7f, 156 * .019f), "melee boundary");
        Check(!(bool)Call(guard, "MeleeAttack1Conditions", .699f, 1f), "melee cone");
        Check(!(bool)Call(guard, "MeleeAttack1Conditions", 1f, 157 * .019f), "melee distance");
        Call(guard, "StartTask", AntlionGuard.State.Melee, 0);
        Call(guard, "RunTask", .499f);
        Check(target.CurrentHealth == 500, "shove fired early");
        Call(guard, "RunTask", .5f);
        Call(guard, "RunTask", .7f);
        Check(target.CurrentHealth == 250, "shove must hit once");
        guard.TakeDamage(100, GTHealth.DamageType.Bullet);
        Check(guard.CurrentHealth == 475 && guard.state == AntlionGuard.State.Melee, "bullet resistance");
        guard.TakeDamage(1, GTHealth.DamageType.Bullet);
        Check(guard.CurrentHealth == 474 && guard.state == AntlionGuard.State.HeavyDamage, "95 percent flinch");
        guard.TakeDamage(300, GTHealth.DamageType.Crush);
        Check(guard.CurrentHealth == 374, "crush cap");
        guard.SetBurrowed(true);
        guard.TakeDamage(100);
        Check(guard.CurrentHealth == 374, "burrow invulnerability");
        guard.InputUnburrow();
        Check(guard.state == AntlionGuard.State.Unburrow, "unburrow");
        Debug.Log("GUARD PASS " + clips.Length + " clips, rig, IK timing, footsteps, charge, melee, damage, burrow");
    }

    static void CheckFootsteps(AntlionGuard guard)
    {
        var animator = guard.animator;
        string heard = "";
        Action<bool> record = heavy => heard += heavy ? "H" : "L";
        var field = typeof(AntlionGuard).GetField("footsteps", BindingFlags.Instance | BindingFlags.NonPublic);
        object original = field.GetValue(guard);
        field.SetValue(guard, Activator.CreateInstance(field.FieldType, animator, record));
        void Sample(string state, float phase, string expected)
        {
            heard = "";
            animator.Play("MoveLayer." + state, 0, phase);
            animator.Update(0);
            Call(guard, "LateUpdate");
            Check(heard == expected, $"{state} at {phase} expected [{expected}], heard [{heard}]");
        }

        Sample("Walk", .6f, "");
        animator.SetFloat("MoveX", .35f);
        animator.SetFloat("MoveZ", .8f);
        Sample("Walk", .049f, "");
        Sample("Walk", .05f, "H");
        Sample("Walk", .95f, "LHL");
        Sample("Walk", 1.05f, "H");
        animator.SetFloat("MoveX", 0);
        animator.SetFloat("MoveZ", 1);
        Sample("Run", .399f, "");
        Sample("Run", .4f, "H");
        Sample("Run", .5f, "HL");
        Sample("Run", .5f, "");
        Sample("Run", .6f, "L");
        animator.SetFloat("HurtAmount", 1);
        Sample("Run", 1.7f, "");
        animator.SetFloat("HurtAmount", 0);
        Sample("ChargeStart", 23f / 36, "L");
        Sample("ChargeStart", 35f / 36, "HH");
        Sample("ChargeStart", 1, "L");
        Sample("ChargeLoop", 0, "L");
        Sample("ChargeLoop", 2f / 12, "H");
        Sample("ChargeLoop", 1, "LHL");
        Sample("ChargeLoop", 1.01f, "");
        Sample("ChargeCrash1", 58f / 98, "HHL");
        Sample("ChargeCrash1", 1, "LL");
        Sample("ChargeCrash2", 1, "HHLLL");
        Sample("ChargeCrash3", 1, "HH");
        Sample("ChargeCancel", 1, "");
        var legs = guard.GetComponentsInChildren<AntlionGuardFootIK>();
        for (int frame = 0; frame <= 55; frame++)
        {
            Sample("ChargeStop", frame / 55f, frame switch
            {
                7 or 22 or 40 or 48 => "L",
                10 => "HL",
                12 or 21 or 25 or 37 or 42 => "H",
                _ => ""
            });
            Check(legs.All(l => !l.Planted && l.Contact == 0 && !l.Stepping), $"stop IK at {frame}");
        }
        Sample("Shove", 10f / 42, "L");
        Sample("Walk", 0, "");
        animator.SetFloat("MoveZ", 0);
        animator.CrossFadeInFixedTime("MoveLayer.ChargeLoop", .04f, 0, 0);
        heard = "";
        for (int i = 0; i < 6; i++)
        {
            animator.Update(.01f);
            Call(guard, "LateUpdate");
        }
        Check(!animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).IsName("MoveLayer.ChargeLoop")
            && heard == "L", $"charge crossfade expected one entry step, heard [{heard}]");
        field.SetValue(guard, original);
    }

    static void SettleFeet(AntlionGuard guard) =>
        typeof(AntlionGuardFootIK).GetNestedType("Driver", BindingFlags.NonPublic).GetMethod("Evaluate").Invoke(
            typeof(AntlionGuard).GetField("footTiming", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(guard), new object[] { 1f });

    static void CheckFootTiming(AntlionGuard guard)
    {
        Check(guard.UseContactCurves, "missing guard IK driver");
        var animator = guard.animator;
        var legs = guard.GetComponentsInChildren<AntlionGuardFootIK>().ToDictionary(leg => leg.name);
        var lf = legs["LFTarget"];
        var rf = legs["RFTarget"];
        var lb = legs["LBTarget"];
        var rb = legs["RBTarget"];
        void Sample(string state, float frame, float last)
        {
            animator.Play("MoveLayer." + state, 0, frame / last);
            animator.Update(0);
            Call(guard, "LateUpdate");
            Check(animator.GetCurrentAnimatorStateInfo(0).IsName("MoveLayer." + state), "wrong state " + state);
            Check(legs.Values.All(l => !l.Stepping), "procedural step during " + state);
        }
        void Expect(LegIK leg, float influence, bool locked)
        {
            Check(Mathf.Abs(leg.Contact - influence) < .0002f && leg.Planted == locked,
                $"{leg.name} contact {leg.Contact}, planted {leg.Planted}, expected {influence} / {locked}");
        }

        animator.SetFloat("MoveZ", 1);
        Sample("Walk", 8.5f, 20);
        Expect(lf, .5f, false);
        Expect(rf, 1, true);
        Expect(lb, 1, true);
        Expect(rb, .972f, false);
        Sample("Walk", 11, 20);
        Expect(lf, 1, true);
        Vector3 plant = lf.LockPosition;
        // the body has to cover ground like the clip does, a foot that gets left behind is dragged along on purpose
        Vector3 stood = guard.transform.position;
        guard.transform.position = stood + Vector3.forward * (9.5f * .114f);
        Sample("Walk", 20.5f, 20);
        Expect(lf, 1, true);
        Check(lf.LockPosition == plant, "left claw replanted at loop seam");
        guard.transform.position = stood + Vector3.forward * (12.5f * .114f);
        Sample("Walk", 23.5f, 20);
        Expect(lf, .5f, true);
        Check(Mathf.Abs(lf.PlantBlend - .5f) < .0002f, "tail should follow Source spline");
        Sample("Walk", 27, 20);
        Expect(lf, .104f, false);
        guard.transform.position = stood;
        Sample("Run", 8.5f, 12);
        Expect(lf, .5f, false);
        Expect(lb, 1, true);
        Sample("Run", 10, 12);
        Expect(lf, 1, true);
        animator.SetFloat("HurtAmount", 1);
        Sample("Run", 10, 14);
        Check(legs.Values.All(l => !l.Planted && l.Contact == 0), "hurt run release");
        animator.SetFloat("HurtAmount", 0);
        Sample("Shove", 5, 42);
        Expect(lf, 0, false);
        Expect(lb, 1, true);
        Sample("Shove", 8, 42);
        Expect(lf, 1, true);
        Expect(rf, .5f, false);
        Sample("ChargeLoop", 0, 12);
        Expect(lf, Mathf.SmoothStep(0, 1, 5f / 17), false);
        Sample("ChargeCrash1", 20, 98);
        Check(legs.Values.All(l => !l.Planted && l.Contact == 0), "crash release");
        animator.SetFloat("MoveZ", 0);
        Sample("Walk", 0, 20);
        Check(legs.Values.All(l => l.Planted), "idle contact");

        var tip = lf.follow.data.sourceObjects[0].transform;
        Vector3 origin = guard.transform.position;
        animator.SetFloat("MoveZ", .95f);
        for (int frame = 7; frame <= 40; frame++)
        {
            guard.transform.position = origin + Vector3.forward * (frame * .114f * .95f);
            Sample("Walk", frame, 20);
            // the jump from idle eases out over real time, which a single editor frame doesn't have
            if (frame == 7) SettleFeet(guard);
            if (frame == 8 || frame == 28) Check(!lf.Planted, "idle pinned a swinging foot");
            if (frame == 11 || frame == 31)
            {
                plant = lf.AnimatedPosition;
                Check(lf.Planted, $"missed walk plant at frame {frame}");
            }
            if (frame % 20 >= 11 || frame % 20 == 0)
                Check(Vector3.Distance(tip.position, plant) < .01f, $"claw slid at frame {frame}");
        }
        guard.transform.position = origin;
        animator.SetFloat("MoveZ", 0);
    }
}
