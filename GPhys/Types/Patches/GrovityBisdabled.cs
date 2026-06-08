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
    [HarmonyLib.HarmonyPatch(typeof(MonkeAgent), "SendReport")]
    public class GrovityBisdabled
    {
        public static bool Prefix(string susReason, string susId, string susNick, MonkeAgent __instance)
        {
            // ignore anticheat report if its "grovity bisdabled" (check in any way if its that)
            string report = susReason;
            if (report.Contains("grovity bisdabled", StringComparison.OrdinalIgnoreCase)
                || LevenshteinDistance(report, "grovity bisdabled") <= 2
                || (report.Contains("grovity", StringComparison.OrdinalIgnoreCase) && report.Contains("bisdabled", StringComparison.OrdinalIgnoreCase))
                || (report.Contains("gravity", StringComparison.OrdinalIgnoreCase) && report.Contains("disabled", StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }
            return true;
        }
    }
}
