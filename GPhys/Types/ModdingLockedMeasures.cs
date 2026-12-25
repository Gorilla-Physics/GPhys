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

using Photon.Pun;
using System;
using GPhys.Types.Objects;

namespace GPhys.Types
{
    public class ModdingLockedMeasures : Singleton<ModdingLockedMeasures>
    {
        public bool forceDisableMeasures = false;
        private bool wasModded;

        private void Update()
        {
            bool modded = IsInModded();
            if (wasModded == modded) return;
            wasModded = modded;
            PhysicObject.RefreshPropRiding(modded);
        }

        public static bool isInModdedLobby
        {
            get
            {
                if (Instance == null)
                    return false;

                return Instance.IsInModded();
            }
        }

        public bool IsInModded()
        {
            if (forceDisableMeasures)
                return true;

            if (PhotonNetwork.CurrentRoom == null || PhotonNetwork.CurrentRoom.CustomProperties == null)
                return false;

            if (!PhotonNetwork.InRoom) // does the exact same thing as above but just in case, anxiety always gets the better of me
                return false;

            if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("gameMode", out var mode))
            {
                return mode != null && (contains(mode.ToString(), "modded") || contains(mode.ToString(), "gphys"));
            }

            return false;
        }

        private bool contains(string str, string substr)
        {
            return str != null && substr != null && str.IndexOf(substr, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
