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

namespace GPhys.Types
{
    internal sealed class OffHandLock
    {
        private Pose lastLeft, lastRight;
        private bool recorded;
        private Pose handInTarget = Pose.identity;
        private bool calibrated;
        private float blend;
        private Pose lockedInRight = Pose.identity;

        internal bool Calibrated => calibrated && recorded;
        internal bool Active => blend > 0f;

        internal void Calibrate(Transform handBone)
        {
            if (!recorded || !handBone) return;
            var measured = Relative(lastLeft, new Pose(handBone.position, handBone.rotation));
            if (!calibrated)
            {
                handInTarget = measured;
                calibrated = true;
                return;
            }
            handInTarget = new Pose(Vector3.Lerp(handInTarget.position, measured.position, .3f), Quaternion.Slerp(handInTarget.rotation, measured.rotation, .3f));
        }

        internal void Record(Transform leftTarget, Transform rightTarget)
        {
            if (!leftTarget || !rightTarget)
            {
                recorded = false;
                return;
            }
            lastLeft = new Pose(leftTarget.position, leftTarget.rotation);
            lastRight = new Pose(rightTarget.position, rightTarget.rotation);
            recorded = true;
        }

        internal void Release() => blend = 0f;

        internal Pose Carry(Pose onGunLastFrame, Pose rightNow)
        {
            if (!recorded) return onGunLastFrame;
            return Compose(rightNow, Relative(lastRight, onGunLastFrame));
        }

        internal Pose HandForTarget(Pose target) => Compose(target, handInTarget);

        internal Pose TargetForHand(Pose hand)
        {
            var rotation = hand.rotation * Quaternion.Inverse(handInTarget.rotation);
            return new Pose(hand.position - rotation * handInTarget.position, rotation);
        }

        internal Pose Apply(Pose tracked, Pose? locked, Pose rightNow, float dt)
        {
            if (locked.HasValue)
            {
                lockedInRight = Relative(rightNow, locked.Value);
                blend = Mathf.MoveTowards(blend, 1f, dt / .07f);
            }
            else blend = Mathf.MoveTowards(blend, 0f, dt / .12f);
            if (blend <= 0f) return tracked;
            var target = Compose(rightNow, lockedInRight);
            float w = Mathf.SmoothStep(0f, 1f, blend);
            return new Pose(Vector3.Lerp(tracked.position, target.position, w), Quaternion.Slerp(tracked.rotation, target.rotation, w));
        }

        internal static Pose Relative(Pose frame, Pose pose)
        {
            var inverse = Quaternion.Inverse(frame.rotation);
            return new Pose(inverse * (pose.position - frame.position), inverse * pose.rotation);
        }

        internal static Pose Compose(Pose frame, Pose local) =>
            new Pose(frame.position + frame.rotation * local.position, frame.rotation * local.rotation);
    }
}
