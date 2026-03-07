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

namespace GPhys.Types.Networking
{
    public class GPhysNetworkPlayerHolder : Singleton<GPhysNetworkPlayerHolder>
    {
        public List<GPhysNetworkPlayer> players = new List<GPhysNetworkPlayer>();

        public void FindPlayers(bool reset = false)
        {
            if (reset)
                players.Clear();

            GlobalPlayerManager.Instance.ActiveRigs.ForEach(vrrig =>
            {
                if (vrrig.isLocal)
                    return;

                /*bool hasGPhysInstalled = vrrig.OwningNetPlayer.GetPlayerRef().CustomProperties.ContainsKey("GPhys");
                if (hasGPhysInstalled)
                {
                    GPhysNetworkPlayer gPhysPlayer = vrrig.gameObject.GetOrAddComponent<GPhysNetworkPlayer>();
                    gPhysPlayer.ParentVRRig = vrrig;
                    gPhysPlayer.Init();
                    players.Add(gPhysPlayer);
                }*/
                // the gphys prop was retired in favour for the WS network system
            });
        }

        public void ClearPlayers() => players.Clear();
    }

    public class GPhysNetworkPlayer : MonoBehaviour
    {
        public VRRig ParentVRRig;

        public void Init()
        {
            Debug.Log("[GPhys] Initializing GPhysNetworkPlayer for " + ParentVRRig.playerNameVisible);
        }
    }
}
