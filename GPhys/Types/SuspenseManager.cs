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
using UnityEngine;

namespace GPhys.Types
{
    public static class SuspenseManager
    {
        private static AudioClip[] _SuspenceClipsClips;
        internal static AudioClip[] SuspenceClips => _SuspenceClipsClips ??= new AudioClip[]
        {
            GSounds.Get("Suspense01"),
            GSounds.Get("Suspense02"),
            GSounds.Get("Suspense03"),
            GSounds.Get("Suspense05"),
            GSounds.Get("Suspense07"),
        };

        public static void PlaySuspense(int susIndex)
        {
            if (susIndex < 0 || susIndex >= SuspenseManager.SuspenceClips.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(susIndex), "Invalid sus index.");
            }
            Plugin.Instance.Suspence2D.PlayOneShot(SuspenseManager.SuspenceClips[susIndex]);
        }
    }
}
