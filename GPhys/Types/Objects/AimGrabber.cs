// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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

using GPhys.Types;
using System;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class AimGrabber : MonoBehaviour
    {
        public class AimGrabberSettings
        {
            public AimGrabber grabber;

            public AimGrabber[] otherGrabbers;

            public Transform baseTransform;

            public bool overrideHandPos;
        }

        public AimGrabberSettings settings;
        public bool isPrimaryHandle = true;

        public float grabRadius = 0.15f;
        public float grabThreshold = 0.6f;

        public Vector3 handPositionOffset = Vector3.zero;
        public Vector3 handRotationOffset = Vector3.zero;

        public HEVSuit.HEVHand GrabbingHand => _grabbingHand;

        public bool IsGrabbed => _grabbingHand != null;

        public event Action<HEVSuit.HEVHand> OnGrabbed;

        public event Action<HEVSuit.HEVHand> OnReleased;

        private HEVSuit.HEVHand _grabbingHand;

        private Vector3 _localHandlePosition;
        private Quaternion _localHandleRotation;

        private void Update()
        {
            PollGrabInput();

            if (!IsGrabbed) return;

            if (settings?.overrideHandPos == true)
                SnapHandToHandle();

            if (isPrimaryHandle)
                DriveWeaponTransform();
        }

        private void OnDisable()
        {
            ReleaseGrab();
        }

        private void PollGrabInput()
        {
            if (_grabbingHand == null)
            {
                if (!TryBeginGrab(HEVSuit.Instance?.leftHEVHand))
                    TryBeginGrab(HEVSuit.Instance?.rightHEVHand);
            }
            else
            {
                float grip = _grabbingHand.manager.GetInput(
                    HEVSuit.HEVHand.HEVInput.HEVHandInputType.Grab);

                if (grip < grabThreshold)
                    ReleaseGrab();
            }
        }

        private bool TryBeginGrab(HEVSuit.HEVHand hand)
        {
            if (hand == null) return false;

            if (IsHandOnOtherHandle(hand)) return false;

            float grip = hand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Grab);
            float distSqr = (hand.handTransform.position - transform.position).sqrMagnitude;

            if (grip < grabThreshold || distSqr > grabRadius * grabRadius)
                return false;

            BeginGrab(hand);
            return true;
        }

        private void BeginGrab(HEVSuit.HEVHand hand)
        {
            _grabbingHand = hand;

            if (settings?.baseTransform != null)
            {
                _localHandlePosition = settings.baseTransform.InverseTransformPoint(transform.position);
                _localHandleRotation = Quaternion.Inverse(settings.baseTransform.rotation)
                                       * transform.rotation;
            }

            if (settings?.overrideHandPos == true)
            {
                hand.overrideNormalHandPosition = true;
                hand.overrideNormalHandRotation = true;
            }

            OnGrabbed?.Invoke(hand);
        }

        private void ReleaseGrab()
        {
            if (_grabbingHand == null) return;

            if (settings?.overrideHandPos == true)
            {
                _grabbingHand.overrideNormalHandPosition = false;
                _grabbingHand.overrideNormalHandRotation = false;
            }

            OnReleased?.Invoke(_grabbingHand);
            _grabbingHand = null;
        }

        private void SnapHandToHandle()
        {
            _grabbingHand.overriddenHandPosition =
                transform.TransformPoint(handPositionOffset);

            _grabbingHand.overriddenHandRotation =
                transform.rotation * Quaternion.Euler(handRotationOffset);
        }

        private void DriveWeaponTransform()
        {
            if (settings?.baseTransform == null) return;

            AimGrabber secondary = FindActiveSecondaryHandle();

            Quaternion targetRotation;

            if (secondary != null)
            {
                Vector3 primaryPos = _grabbingHand.handTransform.position;
                Vector3 secondaryPos = secondary.GrabbingHand.handTransform.position;
                Vector3 aimDir = (secondaryPos - primaryPos);

                if (aimDir.sqrMagnitude < 0.0001f) return;

                Vector3 up = _grabbingHand.handTransform.up;
                Quaternion twoHandedWeaponRot = Quaternion.LookRotation(aimDir.normalized, up);

                targetRotation = twoHandedWeaponRot * Quaternion.Inverse(_localHandleRotation);

                settings.baseTransform.rotation = targetRotation;
                settings.baseTransform.position = primaryPos
                    - settings.baseTransform.TransformDirection(_localHandlePosition);
            }
            else
            {
                targetRotation = _grabbingHand.handTransform.rotation
                                 * Quaternion.Inverse(_localHandleRotation);

                settings.baseTransform.rotation = targetRotation;
                settings.baseTransform.position = _grabbingHand.handTransform.position
                    - settings.baseTransform.TransformDirection(_localHandlePosition);
            }
        }

        private AimGrabber FindActiveSecondaryHandle()
        {
            if (settings?.otherGrabbers == null) return null;

            for (int i = 0; i < settings.otherGrabbers.Length; i++)
            {
                AimGrabber other = settings.otherGrabbers[i];
                if (other != null && !other.isPrimaryHandle && other.IsGrabbed)
                    return other;
            }
            return null;
        }

        private bool IsHandOnOtherHandle(HEVSuit.HEVHand hand)
        {
            if (settings?.otherGrabbers == null) return false;

            for (int i = 0; i < settings.otherGrabbers.Length; i++)
            {
                if (settings.otherGrabbers[i] != null
                    && settings.otherGrabbers[i].GrabbingHand == hand)
                    return true;
            }
            return false;
        }
    }
}