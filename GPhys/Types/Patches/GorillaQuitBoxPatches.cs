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

namespace GPhys.Types.Patches
{
    public class GorillaQuitBoxPatches
    {
        [HarmonyLib.HarmonyPatch(typeof(GorillaQuitBox), "OnBoxTriggered")]
        public class ReplaceQuitWithKill
        {
            public static bool Prefix()
            {
                try
                {
                    DeathMGR.KillPlayer();
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogError($"GorillaQuitBoxPatches: Exception in Prefix: {ex}");
                }
                return false;
            }
        }
    }
}
