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
            if (TrackUnconstrainedHand(ref __instance)) return false;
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

        internal static bool TrackUnconstrainedHand(ref GTPlayer.HandState hand)
        {
            var player = GTPlayer.Instance;
            if (!player || player.InReportMenu || !player.headCollider || !hand.controllerTransform || !hand.handFollower || hand.isHolding ||
                Time.time < hand.tempFreezeUntilTimestamp) return false;
            var localHand = hand.isLeftHand ? player.LeftHand : player.RightHand;
            if (localHand.handFollower != hand.handFollower) return false;
            Vector3 position = hand.GetCurrentHandPosition();
            bool seated = GPhysGorTag.Vehicle && GPhysGorTag.Vehicle.isPlayerControlling;
            if (!seated && !Portal.CanTrackHand(player.headCollider.transform.position, hand.lastPosition, position,
                Mathf.Max(.005f, player.minimumRaycastDistance * player.scale), player.locomotionEnabledLayers)) return false;
            hand.finalPositionThisFrame = position;
            hand.isColliding = hand.wasColliding = hand.isSliding = hand.wasSliding = false;
            hand.slipPercentage = 0f;
            hand.surfaceOverride = null;
            hand.materialTouchIndex = 0;
            return true;
        }
    }

    [HarmonyPatch(typeof(GTPlayer.HandState), nameof(GTPlayer.HandState.FinalizeHandPosition))]
    internal static class FinalizePortalHandPatch
    {
        private static bool Prefix(ref GTPlayer.HandState __instance) => !GTHandPatch.TrackUnconstrainedHand(ref __instance);
    }
}
