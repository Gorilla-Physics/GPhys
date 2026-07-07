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

using GorillaLocomotion;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.HEVModules
{
    public class HEVLaserEyes : HEVExtension
    {
        public LaserController retardicTherom;

        public override void OnExtensionEquiped()
        {
            Debug.Log("[HEVLaserEyes] Laser Eyes equipped!");
        }

        public override void OnHEVSuitUpdate()
        {
            if (!hevSuit.hevEquiped) return;

            if((ControllerInputPoller.instance.rightControllerTriggerButton && ControllerInputPoller.instance.leftControllerTriggerButton) || Keyboard.current.digit0Key.isPressed)
            {
                if (retardicTherom == null)
                {
                    retardicTherom = ShootLibrary.Instance.FireLaser(BulletType.Laser, GorillaTagger.Instance.headCollider.transform.position, GorillaTagger.Instance.headCollider.transform.forward, GTPlayer.Instance.transform);
                }
                else
                {
                    retardicTherom.SetTarget(GorillaTagger.Instance.headCollider.transform.position + GorillaTagger.Instance.headCollider.transform.forward * 900);
                    retardicTherom.SetOrigin(GorillaTagger.Instance.headCollider.transform.position);
                }
            }
            else
            {
                if (retardicTherom != null)
                {
                    retardicTherom.Deactivate();
                    retardicTherom = null;
                }
            }
        }
    }
}
