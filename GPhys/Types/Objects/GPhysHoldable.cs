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

using GPhys.Types.Networking;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class GPhysHoldable : MonoBehaviour
    {
        public struct HoldPoint
        {
            public Transform point;
        }

        public HoldPoint[] holdPoints;
        public bool isHeld = false;
        private float nextBeamUpdate, remoteBeamExpires;
        private Vector3 remoteBeamPoint;
        private bool sentBeam;

        internal void UpdateUtilityBeam(string action, LineRenderer line)
        {
            bool visible = line && line.enabled;
            if (!visible && !sentBeam) return;
            float now = Time.unscaledTime;
            if (visible && now < nextBeamUpdate) return;
            nextBeamUpdate = now + .1f;
            GPhys.PhysNetwork.PhysNetworking.SendUtilityBeam(this, action, visible ? line.GetPosition(1) : null);
            sentBeam = visible;
        }

        internal void ReadUtilityBeam(string payload, Transform muzzle, float reach)
        {
            if (!muzzle || string.IsNullOrEmpty(payload))
            {
                remoteBeamExpires = 0f;
                return;
            }
            float limit = reach + 6f;
            if (!WeaponNetworkMessage.TryReadVector(payload, out var point) ||
                (point - muzzle.position).sqrMagnitude > limit * limit) return;
            remoteBeamPoint = point;
            remoteBeamExpires = Time.unscaledTime + .35f;
        }

        internal void DrawRemoteUtilityBeam(Transform muzzle, LineRenderer line)
        {
            if (!line) return;
            line.enabled = isHeld && muzzle && Time.unscaledTime < remoteBeamExpires;
            if (!line.enabled) return;
            line.SetPosition(0, muzzle.position);
            line.SetPosition(1, remoteBeamPoint);
        }

        public bool isMine = true;
        public GPhysNetworkPlayer owner;
        internal bool HasSupportGrip { get; set; }
        internal float RecoilScale => HasSupportGrip ? .65f : 1f;

        public void Setup(HoldPoint[] holdPoints, Transform parent = null)
        {
            transform.SetParent(parent ?? GorillaTagger.Instance.offlineVRRig.rightHandTransform, true); // we no longer use physics.
            this.holdPoints = holdPoints;
            transform.localPosition = holdPoints[0].point.localPosition;
            transform.localRotation = holdPoints[0].point.localRotation;

            transform.localScale = new Vector3(
    transform.localScale.x / transform.lossyScale.x,
    transform.localScale.y / transform.lossyScale.y,
    transform.localScale.z / transform.lossyScale.z
);


            // the rest of the hold points are for two handed weapons, idk if i want to implement them though.
            gameObject.SetActive(false);
            // since we set everything up in the init, we really just, disable it til we need it.
            // it might cause issues with weapon inits and stuff, but we can fix that later.
        }

        public void Update()
        {
            // scale time
            transform.localScale = new Vector3(
                transform.localScale.x / transform.lossyScale.x,
                transform.localScale.y / transform.lossyScale.y,
                transform.localScale.z / transform.lossyScale.z
            );
        }

        public void OnSelect()
        {
            isHeld = true;
            gameObject.SetActive(true);
        }

        public void OnDeselect()
        {
            HasSupportGrip = false;
            isHeld = false;
            gameObject.SetActive(false);
        }

        internal bool InLeftHand { get; private set; }

        internal Transform HandOn(VRRig rig) => InLeftHand ? rig.leftHandTransform : rig.rightHandTransform;

        // only for guns that came with somewhere to put the other hand.
        internal void PutInHand(bool left)
        {
            var rig = owner ? owner.ParentVRRig : GorillaTagger.Instance ? GorillaTagger.Instance.offlineVRRig : null;
            var point = left ? transform.Find("HoldPointLeft") : holdPoints != null && holdPoints.Length > 0 ? holdPoints[0].point : null;
            if (left == InLeftHand || !rig || !point) return;
            var hand = left ? rig.leftHandTransform : rig.rightHandTransform;
            if (!hand) return;
            InLeftHand = left;
            HasSupportGrip = false;
            transform.SetParent(hand, false);
            transform.localPosition = point.localPosition;
            transform.localRotation = point.localRotation;
        }

        public void ForceHold()
        {
        }
    }
}
