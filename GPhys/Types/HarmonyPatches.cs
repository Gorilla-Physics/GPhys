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

using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace GPhys.Types
{
    public class HarmonyPatches
    {
        private static Harmony instance;

        public static bool IsPatched { get; private set; }
        public const string InstanceId = PluginInfo.GUID;

        private static readonly HashSet<string> DisabledPatchTypes = new HashSet<string>
        {
            "DebugView",
            "BundleLoadPatch"
        };

        internal static void ApplyHarmonyPatches()
        {
            if (!IsPatched)
            {
                if (instance == null)
                    instance = new Harmony(InstanceId);

                var allTypes = Assembly.GetExecutingAssembly().GetTypes();

                foreach (var type in allTypes)
                {
                    if (DisabledPatchTypes.Contains(type.FullName) || DisabledPatchTypes.Contains(type.Name))
                        continue;

                    var patchAttr = type.GetCustomAttribute<HarmonyPatch>();
                    if (patchAttr != null)
                    {
                        try
                        {
                            instance.CreateClassProcessor(type).Patch();
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"uh oh stinky {type.FullName}: {ex}");
                        }
                    }
                }

                IsPatched = true;
            }
        }

        internal static void RemoveHarmonyPatches()
        {
            if (instance != null && IsPatched)
            {
                instance.UnpatchSelf();
                IsPatched = false;
            }
        }
    }
}
