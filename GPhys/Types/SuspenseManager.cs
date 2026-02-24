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
using UnityEngine;

namespace GPhys.Types
{
    public static class SuspenseManager
    {
        public static void PlaySuspense(int susIndex)
        {
            if (susIndex < 0 || susIndex >= Plugin.Instance.SuspenceClips.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(susIndex), "Invalid sus index.");
            }
            Plugin.Instance.Suspence2D.PlayOneShot(Plugin.Instance.SuspenceClips[susIndex]);
        }
    }
}
