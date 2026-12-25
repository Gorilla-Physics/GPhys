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

using UnityEngine;

namespace GPhys.Types.PlayerAnims
{
    // puts a gmod player's upper body on a gorilla. no game code in here, so the fixture runs the exact same maths.
    internal sealed class GModGorillaRetarget
    {
        internal struct Rig
        {
            public Transform root, leftUpperArm, rightUpperArm, leftTarget, rightTarget;
            public Vector3 headBodyOffset;
            // the full body tracking route: only the torso bone leans. without a bone the whole rig does.
            public Transform bodyBone;
            public Quaternion bodyRest;
            public float scale;
        }

        internal struct Grip
        {
            public bool armed, aims, twoHanded;
            // where the support hand goes, relative to the right hand target. from the gun itself when it knows.
            public bool hasSupport;
            public Pose support;
            public Vector3 shoulder;
            public bool reloading;
            // arms that belong to the camera instead of the body.
            public bool hasView;
            public Vector3 eye;
            public GModFistsView.Pose viewArms;
        }

        // a gun in the hand points along the fingers with its top at the thumb. see HLVRWeaponBase.HandFromGun.
        private static readonly Quaternion GunFromHand = Quaternion.Inverse(Quaternion.LookRotation(Vector3.up, Vector3.forward));
        private const float HumanArm = (11.69f + 11.48f) * Studio.StudioAnimLibrary.HU;
        private const float GorillaArm = .4061671f + .3816895f;
        private const float ArmRatio = GorillaArm / HumanArm;
        private const float MaxAimFix = 30f, MaxBob = .06f, Knuckles = .05f;

        private Vector3 neckRest;
        private bool hasNeck;
        private float aimWeight, supportWeight, viewWeight;
        private Vector3 leftBend, rightBend;

        // GorillaIK's targetBodyRot and elbow directions, only filled in when the rig came with a body bone.
        internal Quaternion BodyRotation { get; private set; }
        internal Vector3 LeftElbow { get; private set; }
        internal Vector3 RightElbow { get; private set; }

        internal void Reset()
        {
            hasNeck = false;
            aimWeight = supportWeight = viewWeight = 0f;
            leftBend = rightBend = Vector3.zero;
        }

        internal void Apply(in Rig rig, in GModPlayerAnimState.Result steady, in GModPlayerAnimState.Result pose, Quaternion feet,
            Quaternion view, in Grip grip, LayerMask ground, float weight, float dt)
        {
            float scale = rig.scale;
            Quaternion before = rig.root.rotation;
            Pose leftBefore = new(rig.leftTarget.localPosition, rig.leftTarget.localRotation);
            Pose rightBefore = new(rig.rightTarget.localPosition, rig.rightTarget.localRotation);

            // the chest. the rig's root and the torso bone both sit at the neck, so either one swings the torso under the head.
            Quaternion body = Quaternion.Slerp(before, feet * pose.chest, weight);
            if (!hasNeck) neckRest = pose.neck;
            hasNeck = true;
            neckRest = Vector3.Lerp(neckRest, pose.neck, 1f - Mathf.Exp(-3f * dt));
            Vector3 bob = Vector3.ClampMagnitude(pose.neck - neckRest, MaxBob) * weight;
            if (rig.bodyBone)
            {
                rig.root.position += feet * bob * scale;
                Quaternion space = rig.bodyBone.parent.rotation;
                BodyRotation = Quaternion.Inverse(space) * body * Quaternion.Inverse(before) * space * rig.bodyRest;
                rig.bodyBone.localRotation = BodyRotation;
            }
            else rig.root.SetPositionAndRotation(rig.root.position + (body * rig.headBodyOffset - before * rig.headBodyOffset + feet * bob) * scale, body);

            Vector3 right = rig.rightUpperArm.position + feet * (pose.right.position - pose.rightShoulder) * (ArmRatio * scale);
            Vector3 left = rig.leftUpperArm.position + feet * (pose.left.position - pose.leftShoulder) * (ArmRatio * scale);
            Quaternion rightRot = feet * pose.right.rotation, leftRot = feet * pose.left.rotation;

            aimWeight = Mathf.MoveTowards(aimWeight, grip.armed && grip.aims ? 1f : 0f, dt / .2f);
            if (aimWeight > 0f)
            {
                Quaternion gun = feet * pose.weapon;
                // measured without the gestures so recoil still kicks.
                Quaternion fix = Quaternion.FromToRotation(feet * steady.weapon * Vector3.forward, view * Vector3.forward);
                gun = Quaternion.RotateTowards(Quaternion.identity, fix, MaxAimFix) * gun;
                rightRot = Quaternion.Slerp(rightRot, gun * GunFromHand, aimWeight);
                right += gun * grip.shoulder * (aimWeight * scale);
            }

            bool support = grip.armed && grip.twoHanded;
            supportWeight = Mathf.MoveTowards(supportWeight, support ? grip.reloading ? 0f : 1f : 0f, dt / .18f);
            if (support || supportWeight > 0f)
            {
                // the arms are longer but the gun isn't, so keep the hands a gun apart.
                Vector3 apart = feet * (pose.left.position - pose.right.position) * (1.15f * scale);
                Vector3 held = right + apart;
                Quaternion heldRot = leftRot;
                if (grip.hasSupport)
                {
                    held = Vector3.Lerp(held, right + rightRot * grip.support.position, supportWeight);
                    heldRot = Quaternion.Slerp(leftRot, rightRot * grip.support.rotation, supportWeight);
                }
                float near = support ? 1f : supportWeight;
                left = Vector3.Lerp(left, held, near);
                leftRot = Quaternion.Slerp(leftRot, heldRot, near);
            }

            viewWeight = Mathf.MoveTowards(viewWeight, grip.hasView ? 1f : 0f, dt / .12f);
            if (grip.hasView)
            {
                right = Vector3.Lerp(right, grip.eye + view * grip.viewArms.right.hand * scale, viewWeight);
                left = Vector3.Lerp(left, grip.eye + view * grip.viewArms.left.hand * scale, viewWeight);
                rightRot = Quaternion.Slerp(rightRot, view * grip.viewArms.right.rotation * GModPlayerAnimState.RightPalm, viewWeight);
                leftRot = Quaternion.Slerp(leftRot, view * grip.viewArms.left.rotation * GModPlayerAnimState.LeftPalm, viewWeight);
            }

            Reach(rig.rightUpperArm.position, ref right, scale);
            Reach(rig.leftUpperArm.position, ref left, scale);
            if (!grip.armed) StayAbove(rig.rightUpperArm.position, ref right, ground, scale);
            if (!support) StayAbove(rig.leftUpperArm.position, ref left, ground, scale);

            if (weight < 1f)
            {
                Transform space = rig.rightTarget.parent;
                right = Vector3.Lerp(space.TransformPoint(rightBefore.position), right, weight);
                rightRot = Quaternion.Slerp(space.rotation * rightBefore.rotation, rightRot, weight);
                space = rig.leftTarget.parent;
                left = Vector3.Lerp(space.TransformPoint(leftBefore.position), left, weight);
                leftRot = Quaternion.Slerp(space.rotation * leftBefore.rotation, leftRot, weight);
            }
            rig.rightTarget.SetPositionAndRotation(right, rightRot);
            rig.leftTarget.SetPositionAndRotation(left, leftRot);

            if (!rig.bodyBone) return;
            if (grip.hasView)
            {
                // a viewmodel's elbows are off screen. ours are the size of your head, so they stay down and out of the way.
                RightElbow = Quaternion.Inverse(rig.rightUpperArm.parent.rotation) * view * new Vector3(.45f, -1f, -.2f);
                LeftElbow = Quaternion.Inverse(rig.leftUpperArm.parent.rotation) * view * new Vector3(-.45f, -1f, -.2f);
                rightBend = leftBend = Vector3.zero;
                return;
            }
            RightElbow = Elbow(rig.rightUpperArm, right, feet, pose.rightShoulder, pose.rightElbow, pose.right.position, ref rightBend, dt);
            LeftElbow = Elbow(rig.leftUpperArm, left, feet, pose.leftShoulder, pose.leftElbow, pose.left.position, ref leftBend, dt);
        }

        // which way kleiner's elbow sticks out, carried over to wherever our hand ended up. in the shoulder's space like GorillaIK wants.
        private static Vector3 Elbow(Transform upperArm, Vector3 hand, Quaternion feet, Vector3 shoulder, Vector3 elbow, Vector3 wrist, ref Vector3 bend, float dt)
        {
            Vector3 arm = wrist - shoulder, outward = Vector3.ProjectOnPlane(elbow - shoulder, arm);
            // a straight arm has no idea which way its elbow points, so the last good answer stands.
            if (bend == Vector3.zero) bend = outward.normalized;
            else if (outward.magnitude > .01f) bend = Vector3.Slerp(bend, outward.normalized, 1f - Mathf.Exp(-20f * dt)).normalized;
            Vector3 world = Quaternion.FromToRotation(feet * arm, hand - upperArm.position) * (feet * bend);
            return Quaternion.Inverse(upperArm.parent.rotation) * world;
        }

        // the ik goes dead straight past this and the hand comes off the arm.
        private static void Reach(Vector3 shoulder, ref Vector3 hand, float scale)
        {
            Vector3 arm = Vector3.ClampMagnitude(hand - shoulder, GorillaArm * .985f * scale);
            hand = shoulder + arm;
        }

        private static void StayAbove(Vector3 shoulder, ref Vector3 hand, LayerMask ground, float scale)
        {
            if (ground.value == 0) return;
            Vector3 arm = hand - shoulder;
            float length = arm.magnitude, pad = Knuckles * scale;
            if (length < pad || !Physics.Raycast(shoulder, arm / length, out var hit, length + pad, ground, QueryTriggerInteraction.Ignore)) return;
            hand = Vector3.ProjectOnPlane(hand - hit.point, hit.normal) + hit.point + hit.normal * pad;
        }
    }
}
