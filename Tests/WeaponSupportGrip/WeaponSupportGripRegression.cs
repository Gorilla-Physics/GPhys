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
using GPhys.Types;
using UnityEditor;
using UnityEngine;

public static class WeaponSupportGripRegression
{
    private const string Result = "weapon-support-grip-result.txt";

    public static void Run()
    {
        try
        {
            TestColliderContacts();
            TestTurnAndRelease();
            TestPumpSlide();
            TestOffHandLock();
            string[] args = Environment.GetCommandLineArgs();
            int path = Array.IndexOf(args, "-gripTestBundle") + 1;
            Require(path > 0 && path < args.Length, "The test needs a GPhys bundle path.");
            TestAR2(args[path]);
            File.WriteAllText(Result, "PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            File.WriteAllText(Result, $"FAIL {ex}");
            Debug.LogException(ex);
            EditorApplication.Exit(1);
        }
    }

    private static void TestColliderContacts()
    {
        Transform weapon = new GameObject("Weapon contact fixture").transform;
        var front = new GameObject("Front grip").AddComponent<BoxCollider>();
        front.transform.SetParent(weapon, false);
        front.transform.localPosition = new Vector3(0f, 0f, .42f);
        front.transform.localRotation = Quaternion.Euler(20f, 10f, 35f);
        front.transform.localScale = new Vector3(1.2f, .8f, 1.4f);
        front.size = new Vector3(.12f, .11f, .2f);
        front.isTrigger = true;

        var back = new GameObject("Stock grip").AddComponent<SphereCollider>();
        back.transform.SetParent(weapon, false);
        back.transform.localPosition = new Vector3(0f, 0f, -.24f);
        back.radius = .06f;

        var rail = new GameObject("Mesh grip").AddComponent<MeshCollider>();
        rail.transform.SetParent(weapon, false);
        rail.transform.localPosition = Vector3.right * .32f;
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-.1f, 0f, -.1f), new Vector3(-.1f, 0f, .1f),
                new Vector3(.1f, 0f, .1f), new Vector3(.1f, 0f, -.1f) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        rail.sharedMesh = mesh;
        Physics.SyncTransforms();

        var geometry = new WeaponGripGeometry(weapon);
        Vector3 frontSide = front.transform.TransformPoint(Vector3.right * (front.size.x * .5f));
        Vector3 outward = front.transform.right;
        Require(geometry.TryGetPalm(frontSide + outward * .035f, .085f, .026f, out var palm) &&
            Vector3.Distance(palm, frontSide + outward * .026f) < .001f, "The rotated trigger collider missed the foregrip.");
        float rightSurface = front.transform.InverseTransformPoint(frontSide).x;
        Require(geometry.TryGetPalm(frontSide - outward * .008f, .085f, .026f, out palm) &&
            front.transform.InverseTransformPoint(palm).x > rightSurface, "A hand inside a box was left inside the surface.");

        Require(geometry.TryGetPalm(back.transform.position + Vector3.up * .08f, .085f, .026f, out palm) &&
            Vector3.Distance(palm, back.transform.position + Vector3.up * .086f) < .001f,
            "A separate collider on the weapon stock could not be gripped.");
        Require(geometry.TryGetPalm(rail.transform.position + Vector3.up * .045f, .085f, .026f, out palm) &&
            Vector3.Distance(palm, rail.transform.position + Vector3.up * .026f) < .001f,
            "The non-convex collider did not use its actual surface.");
        Require(!geometry.TryGetPalm(Vector3.up, .085f, .026f, out _), "An out-of-reach hand attached to the weapon.");
        UnityEngine.Object.DestroyImmediate(weapon.gameObject);
        UnityEngine.Object.DestroyImmediate(mesh);
        Debug.Log("WEAPON_GRIP_PASS rotated trigger, stock, and triangle collider contacts with palm clearance");
    }

    private static void TestTurnAndRelease()
    {
        var grip = new WeaponSupportGrip();
        var right = new Pose(new Vector3(2f, 1f, 3f), Quaternion.Euler(5f, 20f, -4f));
        var anchor = new Vector3(-.06f, -.02f, .42f);
        var wrist = Quaternion.Euler(32f, -15f, 13f);
        var left = new Pose(right.position + right.rotation * anchor, right.rotation * wrist);

        var pulledLeft = new Pose(left.position + Vector3.right * .10f + Vector3.up * .045f, left.rotation);
        grip.Grab(right, right, left, left.position);
        for (int frame = 0; frame < 15; frame++)
            grip.Solve(right, pulledLeft, 1f, 1f / 90f, out _, out _);
        grip.Solve(right, pulledLeft, 1f, 1f / 90f, out var aimed, out var anchoredLeft);
        Require(aimed.position == right.position, "Two-handed aim moved the gun hand's grip.");
        RequireAim(aimed, anchor, pulledLeft.position, right.position, "The barrel did not swing onto the support hand.");
        Require(Quaternion.Angle(aimed.rotation, right.rotation) > 13f, "The support hand only nudged the gun.");
        Require(Twist(aimed.rotation, right.rotation, aimed.rotation * anchor) < .5f, "Aiming with the off hand rolled the gun.");
        RequireAnchor(aimed, anchoredLeft, anchor, wrist);

        var rolledRight = new Pose(right.position, Quaternion.AngleAxis(35f, right.rotation * anchor) * right.rotation);
        for (int frame = 0; frame < 15; frame++)
            grip.Solve(rolledRight, pulledLeft, 1f, 1f / 90f, out _, out _);
        grip.Solve(rolledRight, pulledLeft, 1f, 1f / 90f, out var rolled, out _);
        RequireAim(rolled, anchor, pulledLeft.position, right.position, "Rolling the gun hand changed where the barrel points.");
        float roll = Twist(rolled.rotation, aimed.rotation, rolled.rotation * anchor);
        Require(Mathf.Abs(roll - 35f) < 3f, $"Twisting the gun hand by 35 degrees rolled the gun by {roll:F1}.");

        foreach (float fps in new[] { 72f, 90f, 120f })
        {
            var turnGrip = new WeaponSupportGrip();
            turnGrip.Grab(right, right, left, left.position);
            for (int i = 0; i < 20; i++) turnGrip.Solve(right, left, 1f, 1f / fps, out _, out _);
            var turned = new Pose(right.position + Vector3.right * .14f, Quaternion.Euler(0f, 90f, 0f) * right.rotation);
            for (int i = 0; i < 8; i++) turnGrip.Solve(turned, left, 1f, 1f / fps, out _, out _);
            turnGrip.Solve(turned, left, 1f, 1f / fps, out var turnedRight, out var turnedLeft);
            Require(turnedRight.position == turned.position, "The gun hand's grip moved during a turn.");
            RequireAim(turnedRight, anchor, left.position, turned.position, $"At {fps} Hz the gun stopped pointing at the support hand.");
            RequireAnchor(turnedRight, turnedLeft, anchor, wrist);

            turnGrip.Release();
            turnGrip.Solve(turned, left, 1f, 1f / fps, out _, out var releasing);
            Require(!turnGrip.IsHeld && Vector3.Distance(releasing.position, turnedLeft.position) < .065f,
                "Opening the support grip snapped the left hand.");
            for (int i = 0; i < 20; i++) turnGrip.Solve(turned, left, 1f, 1f / fps, out turnedRight, out turnedLeft);
            Require(!turnGrip.IsBlending && turnedRight.position == turned.position && turnedRight.rotation == turned.rotation &&
                turnedLeft.position == left.position, "Releasing the support grip left a stale offset.");
        }
        grip.Reset();
        Require(!grip.IsBlending, "Changing weapons did not clear the active grip.");
        Debug.Log("WEAPON_GRIP_PASS full two-handed yaw/pitch from the off hand, roll from the gun hand, turns at 72/90/120 Hz, and release");
    }

    private static void TestPumpSlide()
    {
        var grip = new WeaponSupportGrip();
        var right = new Pose(new Vector3(.3f, 1.2f, .4f), Quaternion.Euler(-8f, 15f, 3f));
        var anchor = new Vector3(0f, .03f, .38f);
        var left = new Pose(right.position + right.rotation * anchor, right.rotation);
        grip.Grab(right, right, left, left.position);
        for (int i = 0; i < 15; i++) grip.Solve(right, left, 1f, 1f / 90f, out _, out _);
        grip.Solve(right, left, 1f, 1f / 90f, out var before, out var leftBefore);

        Vector3 back = -(right.rotation * anchor).normalized * .10f;
        var pumped = new Pose(left.position + back, left.rotation);
        grip.AnchorSlide = Quaternion.Inverse(right.rotation) * back;
        for (int i = 0; i < 15; i++) grip.Solve(right, pumped, 1f, 1f / 90f, out _, out _);
        grip.Solve(right, pumped, 1f, 1f / 90f, out var after, out var leftAfter);
        Require(Quaternion.Angle(before.rotation, after.rotation) < .5f, "Pumping the shotgun turned the gun.");
        Require(Vector3.Distance(leftAfter.position, leftBefore.position + back) < .005f,
            $"The support hand did not ride the pump ({Vector3.Distance(leftAfter.position, leftBefore.position + back):F3} m off).");
        Debug.Log("WEAPON_GRIP_PASS shotgun pump slides the support hand along the bore without changing the aim");
    }

    private static void TestOffHandLock()
    {
        var leftTarget = new GameObject("leftTarget").transform;
        var rightTarget = new GameObject("rightTarget").transform;
        var handBone = new GameObject("hand.L").transform;
        var gun = new GameObject("gun").transform;
        var ik = new Pose(new Vector3(.01f, -.02f, .03f), Quaternion.Euler(10f, -20f, 5f));
        var gunInRight = new Pose(new Vector3(.02f, .08f, .05f), Quaternion.Euler(-80f, 0f, 90f));
        var handOnGun = new Pose(new Vector3(0f, -.03f, .2f), Quaternion.Euler(0f, 90f, -30f));
        var lockOn = new OffHandLock();
        float worst = 0f, worstAngle = 0f;
        for (int frame = 0; frame < 60; frame++)
        {
            lockOn.Calibrate(handBone);
            var right = new Pose(new Vector3(.3f + .1f * Mathf.Sin(frame * .2f), 1.2f + .05f * frame / 60f, .4f), Quaternion.Euler(-10f + frame, 15f + 2f * frame, 3f));
            var tracked = new Pose(new Vector3(-.1f, 1.1f, .3f + .002f * frame), Quaternion.Euler(0f, frame, 0f));
            rightTarget.SetPositionAndRotation(right.position, right.rotation);
            var onGunLastFrame = OffHandLock.Compose(new Pose(gun.position, gun.rotation), handOnGun);
            Pose? locked = frame >= 2 ? lockOn.TargetForHand(lockOn.Carry(onGunLastFrame, right)) : null;
            var target = lockOn.Apply(tracked, locked, right, 1f / 30f);
            leftTarget.SetPositionAndRotation(target.position, target.rotation);
            lockOn.Record(leftTarget, rightTarget);
            var hand = OffHandLock.Compose(target, ik);
            handBone.SetPositionAndRotation(hand.position, hand.rotation);
            var g = OffHandLock.Compose(right, gunInRight);
            gun.SetPositionAndRotation(g.position, g.rotation);
            if (frame >= 10)
            {
                var want = OffHandLock.Compose(g, handOnGun);
                worst = Mathf.Max(worst, Vector3.Distance(want.position, hand.position));
                worstAngle = Mathf.Max(worstAngle, Quaternion.Angle(want.rotation, hand.rotation));
            }
        }
        foreach (var t in new[] { leftTarget, rightTarget, handBone, gun }) UnityEngine.Object.DestroyImmediate(t.gameObject);
        Require(worst < .001f && worstAngle < .5f, $"The locked off hand drifted off the gun ({worst * 1000f:F2} mm, {worstAngle:F2} degrees).");
        Debug.Log($"WEAPON_GRIP_PASS the locked off hand stays on the gun through the arm solver's offset ({worst * 1000f:F3} mm, {worstAngle:F3} degrees)");
    }

    private static void RequireAim(Pose solved, Vector3 anchor, Vector3 support, Vector3 grip, string message)
    {
        float error = Vector3.Angle(solved.rotation * anchor, support - grip);
        Require(error < 1f, $"{message} ({error:F2} degrees off)");
    }

    private static float Twist(Quaternion a, Quaternion b, Vector3 axis)
    {
        var delta = a * Quaternion.Inverse(b);
        axis.Normalize();
        float angle = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(delta.x, delta.y, delta.z), axis), delta.w) * Mathf.Rad2Deg;
        return Mathf.Abs(Mathf.DeltaAngle(0f, angle));
    }

    private static void TestAR2(string path)
    {
        var bundle = AssetBundle.LoadFromFile(path);
        Require(bundle != null, "The installed GPhys bundle could not be loaded.");
        var asset = bundle.LoadAsset<GameObject>("AR2_P");
        Require(asset != null, "The installed bundle did not contain AR2_P.");
        var rightHand = new GameObject("AR2 grip fixture right hand").transform;
        var weapon = UnityEngine.Object.Instantiate(asset, rightHand);
        var holdPoint = weapon.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "HoldPoint");
        Require(holdPoint != null, "The AR2 has no HoldPoint.");
        weapon.transform.SetLocalPositionAndRotation(holdPoint.localPosition, holdPoint.localRotation);
        var body = weapon.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(x => x.name == "Body");
        var foregripPoint = weapon.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "foregrip");
        Require(body != null && body.enabled && foregripPoint != null, "The AR2 rifle mesh or foregrip was unavailable.");

        var geometry = new WeaponGripGeometry(weapon.transform);
        var posed = new Mesh();
        body.BakeMesh(posed, useScale: false);
        var vertices = posed.vertices;
        var triangles = posed.triangles;
        var foregrip = Vector3.zero;
        var outward = Vector3.zero;
        float score = float.PositiveInfinity;
        Vector3 wanted = foregripPoint.position;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            Vector3 a = body.transform.TransformPoint(vertices[triangles[i]]);
            Vector3 b = body.transform.TransformPoint(vertices[triangles[i + 1]]);
            Vector3 c = body.transform.TransformPoint(vertices[triangles[i + 2]]);
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            Vector3 center = (a + b + c) / 3f;
            float distance = (center - wanted).sqrMagnitude;
            if (distance >= score || Vector3.Dot(normal, -weapon.transform.up) < .35f) continue;
            score = distance;
            foregrip = center;
            outward = normal;
        }
        UnityEngine.Object.DestroyImmediate(posed);
        Require(score < .12f * .12f, "The posed rifle mesh did not have a surface near the foregrip.");
        var trackedLeft = new Pose(foregrip + outward * .026f, Quaternion.Euler(24f, -14f, 5f));
        Require(geometry.TryGetPalm(trackedLeft.position, .085f, .026f, out var palm) &&
            Vector3.Distance(trackedLeft.position, palm) < .04f,
            "The installed AR2 grip did not settle on the posed mesh near the barrel.");
        var right = new Pose(rightHand.position, rightHand.rotation);
        var turn = new Pose(right.position + new Vector3(.11f, .06f, .02f), Quaternion.Euler(20f, 75f, 0f));
        foreach (float fps in new[] { 72f, 90f, 120f })
        {
            var grip = new WeaponSupportGrip();
            grip.Grab(right, right, trackedLeft, palm);
            for (int i = 0; i < 10; i++) grip.Solve(right, trackedLeft, 1f, 1f / fps, out _, out _);
            for (int i = 0; i < 8; i++) grip.Solve(turn, trackedLeft, 1f, 1f / fps, out _, out _);
            grip.Solve(turn, trackedLeft, 1f, 1f / fps, out var turnedRight, out var renderedLeft);
            rightHand.SetPositionAndRotation(turnedRight.position, turnedRight.rotation);
            Require(Vector3.Distance(renderedLeft.position, rightHand.TransformPoint(palm)) < .001f,
                "The rendered support hand slipped along the installed AR2 during the turn.");
            Require(Vector3.Angle(rightHand.TransformPoint(palm) - turn.position, trackedLeft.position - turn.position) < 1f,
                "The AR2 did not keep pointing at the support hand through the turn.");
        }
        UnityEngine.Object.DestroyImmediate(rightHand.gameObject);
        bundle.Unload(true);
        Debug.Log("WEAPON_GRIP_PASS installed AR2 barrel grip stays on the weapon through a right-hand turn");
    }

    private static void RequireAnchor(Pose right, Pose left, Vector3 anchor, Quaternion wrist)
    {
        Require(Vector3.Distance(left.position, right.position + right.rotation * anchor) < .001f &&
            Quaternion.Angle(left.rotation, right.rotation * wrist) < .1f, "The support hand drifted off its weapon-space grip.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
