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

using Photon.Pun;
using System;

namespace GPhys.Types
{
    public class ModdingLockedMeasures : Singleton<ModdingLockedMeasures>
    {
        public bool forceDisableMeasures = false;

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
                return mode.ToString().ToLower().Contains("modded");
            }

            return false;
        }
    }
}
