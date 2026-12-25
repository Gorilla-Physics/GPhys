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

using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types
{
    // puts each held weapon's recoil animation onto the hand holding it.
    // the kick is read from the muzzle's pose relative to the weapon root, so moving the hand
    // (which carries the weapon) never changes the measurement: no hand/weapon feedback loop.
    // the offset goes on after the live xr pose is written, is clamped,
    // fades out shortly after each shot, and is dropped at once when the weapon leaves the hand.
    internal static class WeaponRecoilHands
    {
        private const float Follow = .6f;
        private const float MaxShift = .06f;
        private const float MaxTurn = 15f;
        private const float Hold = .45f;
        private const float Fade = .35f;

        private sealed class Side
        {
            public GWeapon weapon;
            public Transform muzzle;
            public bool hasRest;
            public Vector3 restPos;
            public Quaternion restRot = Quaternion.identity;
            public bool wrote;
            public Pose written, live;
            public Transform target, support;
            public bool supportWrote;
            public Pose supportWritten, supportLive;

            public void Reset()
            {
                weapon = null;
                muzzle = null;
                hasRest = false;
                Unwrite();
                target = null;
                support = null;
            }

            public void Unwrite()
            {
                if (wrote && target && target.position == written.position && target.rotation == written.rotation)
                    target.SetPositionAndRotation(live.position, live.rotation);
                wrote = false;
                if (supportWrote && support && support.position == supportWritten.position && support.rotation == supportWritten.rotation)
                    support.SetPositionAndRotation(supportLive.position, supportLive.rotation);
                supportWrote = false;
            }
        }

        private static readonly Side left = new Side(), right = new Side();

        internal static void Apply(VRRig rig)
        {
            Run(right, rig, rig.rightHandTransform, rig.rightHand?.rigTarget, rig.leftHand?.rigTarget);
            Run(left, rig, rig.leftHandTransform, rig.leftHand?.rigTarget, null);
        }

        private static void Run(Side side, VRRig rig, Transform handBone, Transform target, Transform supportTarget)
        {
            var weapon = handBone ? handBone.GetComponentInChildren<GWeapon>() : null;
            var holdable = weapon ? weapon.devHoldable : null;
            bool valid = weapon && weapon.isActiveAndEnabled && holdable && holdable.isHeld && holdable.isMine && target;
            if (!valid || side.weapon != weapon || side.target != target)
            {
                side.Reset();
                if (!valid) return;
                side.weapon = weapon;
                side.target = target;
            }

            side.Unwrite();
            side.support = supportTarget;

            if (!side.muzzle) side.muzzle = weapon.shootPoint;
            if (!side.muzzle || side.muzzle == weapon.transform) return;

            Transform root = weapon.transform;
            Vector3 pos = root.InverseTransformPoint(side.muzzle.position);
            Quaternion rot = Quaternion.Inverse(root.rotation) * side.muzzle.rotation;
            float since = Time.time - weapon.LastShotTime;
            float weight = since < 0f ? 0f : since <= Hold ? 1f : 1f - Mathf.Clamp01((since - Hold) / Fade);
            if (weight <= 0f || !side.hasRest)
            {
                side.restPos = pos;
                side.restRot = rot;
                side.hasRest = true;
                return;
            }

            float scale = rig.scaleFactor > 0f ? rig.scaleFactor : 1f;
            Vector3 shift = root.TransformVector(pos - side.restPos) * (Follow * weight);
            shift = Vector3.ClampMagnitude(shift, MaxShift * scale);
            Quaternion localTurn = rot * Quaternion.Inverse(side.restRot);
            localTurn.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            angle = Mathf.Clamp(angle * Follow * weight, -MaxTurn, MaxTurn);
            if (!IsFinite(shift) || !IsFinite(axis) || float.IsNaN(angle)) return;
            Quaternion turn = Quaternion.AngleAxis(angle, root.rotation * axis);

            var live = new Pose(target.position, target.rotation);
            var kicked = new Pose(live.position + shift, turn * live.rotation);
            side.live = live;
            side.written = kicked;
            side.wrote = true;
            target.SetPositionAndRotation(kicked.position, kicked.rotation);

            if (supportTarget && holdable.HasSupportGrip)
            {
                side.supportLive = new Pose(supportTarget.position, supportTarget.rotation);
                side.supportWritten = new Pose(kicked.position + turn * (supportTarget.position - live.position),
                    turn * supportTarget.rotation);
                side.supportWrote = true;
                supportTarget.SetPositionAndRotation(side.supportWritten.position, side.supportWritten.rotation);
            }
        }

        private static bool IsFinite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
            !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }
}
