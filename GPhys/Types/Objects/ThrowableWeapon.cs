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
using GPhys.Abstracts;
using GPhys.Types;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Objects
{
    /// <summary>
    /// can be stuff like bugbait or grenades.
    /// </summary>
    public abstract class ThrowableWeapon : GWeapon
    {
        public bool wasGripping = false;
        public bool isGripping = false;
        public bool wasTriggered = false;
        public bool isTriggered = false;

        public GorillaVelocityEstimator handVelocityEstimator;

        public override int GetCurrentAmmo() => 0;
        public override int GetMaxAmmo() => 0;
        public override bool IsReloading() => false;
        public override void Shoot(bool leftHand) { }
        public override void StartReload() { }
        public override void DoRecoil(Transform hand) { }

        private void Update()
        {
            Vector3 handVelocity = Vector3.zero;
            if (handVelocityEstimator == null)
            {
                handVelocityEstimator = gameObject.AddComponent<GorillaVelocityEstimator>();
            }
            else
            {
                handVelocity = handVelocityEstimator.linearVelocity;
            }

            // since left hand isnt a thing anymore we shouldn't need to worry about it
            if (devHoldable != null && devHoldable.isHeld && devHoldable.isMine)
            {
                // hev instance to make code shorter
                var hev = HEVSuit.Instance;
                if (hev != null)
                {
                    float triggerValue = !Keyboard.current.xKey.isPressed ? ControllerInputPoller.TriggerFloat(UnityEngine.XR.XRNode.RightHand) : 1f;
                    bool rightGrip = ControllerInputPoller.instance.rightGrab;
                    bool rightTrigger = triggerValue > 0.5f;

                    if (rightGrip)
                    {
                        isGripping = true;
                    }
                    else
                    {
                        isGripping = false;
                    }

                    if (rightTrigger)
                    {
                        isTriggered = true;
                    }
                    else
                    {
                        isTriggered = false;
                    }
                }
            }
            else
            {
                Debug.LogWarning("[GPhys] ThrowableWeapon is not held, resetting grip and trigger states.");
                if (devHoldable == null)
                {
                    Debug.LogWarning("[GPhys] devHoldable is null on " + gameObject.name);
                }
                isGripping = false;
                isTriggered = false;
            }

            if (isGripping && !wasGripping)
            {
                OnGrip(handVelocity);
                Debug.Log("[GPhys] Grip detected on " + gameObject.name);
            }
            else if (!isGripping && wasGripping)
            {
                OnGripRelease(handVelocity);
                Debug.Log("[GPhys] Grip release detected on " + gameObject.name);
            }

            if (isTriggered && !wasTriggered)
            {
                OnTrigger(handVelocity);
                Debug.Log("[GPhys] Trigger detected on " + gameObject.name);
            }
            else if (!isTriggered && wasTriggered)
            {
                OnTriggerRelease(handVelocity);
                Debug.Log("[GPhys] Trigger release detected on " + gameObject.name);
            }

            wasGripping = isGripping;
            wasTriggered = isTriggered;
        }

        public virtual void OnGrip(Vector3 velocity)
        {

        }

        public virtual void OnGripRelease(Vector3 velocity)
        {

        }

        public virtual void OnTrigger(Vector3 velocity)
        {
        }

        public virtual void OnTriggerRelease(Vector3 velocity)
        {
        }
    }
}
