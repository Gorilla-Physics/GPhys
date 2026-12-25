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
    // the game only lets a chest lean when full body tracking drives it, so the gmod animations pose as a body tracker.
    // everyone else's game already reads this, nobody needs gphys to see it.
    internal static class FullBodyChestPatch
    {
        [HarmonyPatch(typeof(VRRig), "ShouldUseNewIKMethod")]
        private static class Send
        {
            private static void Postfix(VRRig __instance, ref bool __result)
            {
                var ik = GModPlayerAnimator.ChestIK;
                if (ik && __instance.isOfflineVRRig && ik.myRig == __instance) __result = true;
            }
        }

        // a real tracker would write over us.
        [HarmonyPatch(typeof(GorillaIK), nameof(GorillaIK.SkeletonUpdate))]
        private static class Tracker
        {
            private static bool Prefix(GorillaIK __instance) => __instance != GModPlayerAnimator.ChestIK;
        }

        // only on while the ik runs. GTPlayer shrinks the body collider when it sees this and a leaning chest.
        [HarmonyPatch(typeof(GorillaIKMgr), nameof(GorillaIKMgr.LateUpdate))]
        private static class Solve
        {
            private static void Prefix(out (GorillaIK ik, bool was) __state)
            {
                var ik = GModPlayerAnimator.ChestIK;
                __state = (ik, ik && ik.usingUpdatedIK);
                if (ik) ik.usingUpdatedIK = true;
            }

            private static void Finalizer((GorillaIK ik, bool was) __state)
            {
                if (__state.ik) __state.ik.usingUpdatedIK = __state.was;
            }
        }
    }
}
