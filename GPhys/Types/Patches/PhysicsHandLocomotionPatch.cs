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

using System.Collections.Generic;
using System.Reflection;
using GorillaLocomotion;
using HarmonyLib;

namespace GPhys.Types.Patches
{
    [HarmonyPatch]
    internal static class PhysicsHandLocomotionPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (string name in new[] { "BodyCollider", "LateUpdate", "StuckHandsCheckFixedUpdate",
                         "CollisionsSphereCast", "MaxSphereSizeForNoOverlap", "NonAllocRaycast" })
            {
                var method = AccessTools.DeclaredMethod(typeof(GTPlayer), name);
                if (method != null) yield return method;
            }
        }

        [HarmonyPriority(Priority.Last)]
        private static void Prefix(GTPlayer __instance, out bool __state)
        {
            int layers = __instance.locomotionEnabledLayers.value;
            __state = PlayerPhysicsHand.AnyActive && (layers & PlayerPhysicsHand.LayerBit) != 0;
            if (__state) __instance.locomotionEnabledLayers = layers & ~PlayerPhysicsHand.LayerBit;
        }

        private static void Finalizer(GTPlayer __instance, bool __state)
        {
            if (__state) __instance.locomotionEnabledLayers |= PlayerPhysicsHand.LayerBit;
        }
    }

    [HarmonyPatch(typeof(GTPlayer.HandState), nameof(GTPlayer.HandState.PositionHandFollower))]
    internal static class CarryHandFollowerPatch
    {
        private static void Postfix(ref GTPlayer.HandState __instance) =>
            PlayerPhysicsHand.UpdateFollower(__instance.handFollower);
    }
}
