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

﻿// GPhys - Gorilla Physics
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

using HarmonyLib;
using UnityEngine.XR;

namespace GPhys.Types.Patches
{
    [HarmonyPatch(typeof(VRMapThumb), nameof(VRMapThumb.LerpFinger))]
    internal static class HandPoserThumbPatch
    {
        private static void Postfix(VRMapThumb __instance, bool isOther)
        {
            if (isOther) return;
            bool left = __instance.vrTargetNode == XRNode.LeftHand;
            if (HandPoser.Weight(left) <= 0f) return;
            float t = HandPoser.Curl(left, 0, __instance.calcT);
            HandPoser.Bend(__instance.fingerBone1, __instance.startingAngle1Quat, __instance.closedAngle1Quat, t);
            HandPoser.Bend(__instance.fingerBone2, __instance.startingAngle2Quat, __instance.closedAngle2Quat, t);
        }
    }

    [HarmonyPatch(typeof(VRMapIndex), nameof(VRMapIndex.LerpFinger))]
    internal static class HandPoserIndexPatch
    {
        private static void Postfix(VRMapIndex __instance, bool isOther)
        {
            if (isOther) return;
            bool left = __instance.vrTargetNode == XRNode.LeftHand;
            if (HandPoser.Weight(left) <= 0f) return;
            float t = HandPoser.Curl(left, 1, __instance.calcT);
            HandPoser.Bend(__instance.fingerBone1, __instance.startingAngle1Quat, __instance.closedAngle1Quat, t);
            HandPoser.Bend(__instance.fingerBone2, __instance.startingAngle2Quat, __instance.closedAngle2Quat, t);
            HandPoser.Bend(__instance.fingerBone3, __instance.startingAngle3Quat, __instance.closedAngle3Quat, t);
        }
    }

    [HarmonyPatch(typeof(VRMapMiddle), nameof(VRMapMiddle.LerpFinger))]
    internal static class HandPoserMiddlePatch
    {
        private static void Postfix(VRMapMiddle __instance, bool isOther)
        {
            if (isOther) return;
            bool left = __instance.vrTargetNode == XRNode.LeftHand;
            if (HandPoser.Weight(left) <= 0f) return;
            float t = HandPoser.Curl(left, 2, __instance.calcT);
            HandPoser.Bend(__instance.fingerBone1, __instance.startingAngle1Quat, __instance.closedAngle1Quat, t);
            HandPoser.Bend(__instance.fingerBone2, __instance.startingAngle2Quat, __instance.closedAngle2Quat, t);
            HandPoser.Bend(__instance.fingerBone3, __instance.startingAngle3Quat, __instance.closedAngle3Quat, t);
        }
    }
}
