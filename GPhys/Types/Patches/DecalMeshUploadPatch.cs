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
using HarmonyLib;
using UnityEngine;

namespace GPhys.Types.Patches
{
    [HarmonyPatch(typeof(Mesh), nameof(Mesh.UploadMeshData), typeof(bool))]
    internal static class DecalMeshUploadPatch
    {
        private static void Prefix(Mesh __instance, bool markNoLongerReadable)
        {
            try
            {
                DecalMeshReader.CaptureBeforeUpload(__instance, markNoLongerReadable);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Decal mesh snapshot failed for {__instance.name}: {exception.Message}");
            }
        }
    }
}
