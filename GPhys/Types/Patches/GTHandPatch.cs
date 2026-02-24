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

using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Patches
{
    using HarmonyLib;
    using GorillaLocomotion;
    using UnityEngine;

    [HarmonyPatch(typeof(GTPlayer.HandState), nameof(GTPlayer.HandState.FirstIteration))]
    public class GTHandPatch
    {
        public static bool DisableLeftHand = false;
        public static bool DisableRightHand = false;
        public static bool setHandTransformPosAndRotToXRController = true;
        public static bool Prefix(ref GTPlayer.HandState __instance, ref Vector3 totalMove, ref int divisor, float paddleBoostFactor)
        {
            if (__instance.isLeftHand)
            {
                if (DisableLeftHand)
                {
                    if (setHandTransformPosAndRotToXRController)
                    {
                        if (__instance.controllerTransform != null &&
                            HEVSuit.Instance != null &&
                            HEVSuit.Instance.leftHEVHand != null)
                        {
                            __instance.controllerTransform.position = HEVSuit.Instance.leftHEVHand.controllerEquivalentPosition;
                            __instance.controllerTransform.rotation = HEVSuit.Instance.leftHEVHand.controllerEquivalentRotation;
                        }
                    }
                }
                return !DisableLeftHand;
            }
            else
            {
                if (DisableRightHand)
                {
                    if (setHandTransformPosAndRotToXRController)
                    {
                        if (__instance.controllerTransform != null &&
                            HEVSuit.Instance != null &&
                            HEVSuit.Instance.rightHEVHand != null)
                        {
                            __instance.controllerTransform.position = HEVSuit.Instance.rightHEVHand.controllerEquivalentPosition;
                            __instance.controllerTransform.rotation = HEVSuit.Instance.rightHEVHand.controllerEquivalentRotation;
                        }
                    }
                }
                return !DisableRightHand;
            }
            return true;
        }
    }
}
