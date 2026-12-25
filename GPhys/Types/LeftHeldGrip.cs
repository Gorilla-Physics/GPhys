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
using GorillaLocomotion;
using GPhys.Types.Objects;
using UnityEngine;
using UnityEngine.XR;

namespace GPhys.Types
{
    // HEVSuit's two-handed grip is for guns in the right hand. this is the same one the other way round.
    internal sealed class LeftHeldGrip
    {
        private readonly WeaponSupportGrip grip = new();
        private WeaponGripGeometry shape;
        private GPhysHoldable weapon;
        private bool wasDown;

        internal bool IsHeld => grip.IsHeld;
        internal bool IsBlending => grip.IsBlending;

        internal void Update(GPhysHoldable held, VRRig rig, bool blocked)
        {
            bool down = ControllerInputPoller.GetGrab(XRNode.RightHand);
            bool pressed = down && !wasDown;
            wasDown = down;
            var main = rig.leftHand?.rigTarget;
            var off = rig.rightHand?.rigTarget;
            var player = GTPlayer.Instance;
            if (blocked || !main || !off || !player || !held.isMine || !held.isHeld || !held.isActiveAndEnabled)
            {
                Clear();
                return;
            }
            if (weapon != held)
            {
                Clear();
                weapon = held;
            }
            var mainPose = new Pose(main.position, main.rotation);
            var offPose = new Pose(off.position, off.rotation);
            float scale = Mathf.Max(.01f, player.scale);
            if (pressed)
            {
                shape ??= new WeaponGripGeometry(weapon.transform);
                if (shape.TryGetPalm(offPose.position, .085f * scale, .026f * scale, out var palm))
                {
                    grip.Grab(new Pose(rig.leftHandTransform.position, rig.leftHandTransform.rotation), mainPose, offPose, palm);
                    weapon.HasSupportGrip = true;
                    GorillaTagger.Instance.StartVibration(false, .1f, .045f);
                }
            }
            if (!down)
            {
                grip.Release();
                weapon.HasSupportGrip = false;
            }
            if (!grip.IsBlending) return;
            grip.Solve(mainPose, offPose, scale, Time.unscaledDeltaTime, out var solvedMain, out var solvedOff);
            if (grip.IsHeld) HandPoser.Request(false, FingerCurl.Cradle);
            main.SetPositionAndRotation(solvedMain.position, solvedMain.rotation);
            off.SetPositionAndRotation(solvedOff.position, solvedOff.rotation);
        }

        internal void Clear()
        {
            if (weapon) weapon.HasSupportGrip = false;
            weapon = null;
            shape = null;
            grip.Reset();
        }
    }
}
