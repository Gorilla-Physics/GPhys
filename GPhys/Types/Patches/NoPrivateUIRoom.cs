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
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Patches
{
    [HarmonyPatch(typeof(PrivateUIRoom), "StartOverlay")]
    public static class NoPrivateUIRoom_StartOverlay
    {
        static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(PrivateUIRoom), "ForceStartOverlay")]
    public static class NoPrivateUIRoom_ForceStartOverlay
    {
        static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(PrivateUIRoom), "HideHands")]
    public static class NoPrivateUIRoom_HideHands
    {
        static bool Prefix()
        {
            return false;
        }
    }
    [HarmonyPatch(typeof(PrivateUIRoom), "ShowHands")]
    public static class Allow_PrivateUIRoom_ShowHands
    {
        static bool Prefix()
        {
            return true;
        }
    }
}