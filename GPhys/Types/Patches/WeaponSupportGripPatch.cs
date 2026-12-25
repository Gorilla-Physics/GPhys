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

using GPhys.Types.PlayerAnims;
using HarmonyLib;

namespace GPhys.Types.Patches
{
    [HarmonyPatch(typeof(VRRig), nameof(VRRig.PostTick))]
    internal static class WeaponSupportGripPatch
    {
        private static void Prefix(VRRig __instance)
        {
            if (__instance.isOfflineVRRig) GModPlayerAnimator.BeforeTick(__instance);
        }

        // PostTick stands the body back up and BodyImprovements turns it after that, so get the last word.
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(VRRig __instance)
        {
            if (!__instance.isOfflineVRRig) return;
            HEVSuit.WeaponGripSuit?.UpdateWeaponGrip(__instance);
            GModPlayerAnimator.Apply(__instance);
            WeaponRecoilHands.Apply(__instance);
        }
    }
}
