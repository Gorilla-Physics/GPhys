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

namespace GPhys.Types
{
    public static class HorrorSoundManager
    {
        public static void PlayHorror(int index)
        {
            if (index < 0 || index >= Plugin.Instance.horrorSFX.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index), "Invalid horror sound index.");
            }
            Plugin.Instance.Horror2D.PlayOneShot(Plugin.Instance.horrorSFX[index]);
        }
    }
}
