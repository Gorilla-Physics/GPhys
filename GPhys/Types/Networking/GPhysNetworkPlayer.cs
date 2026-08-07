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

using GPhys.Types.Objects;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Networking
{
    public class GPhysNetworkPlayer : MonoBehaviour
    {
        public VRRig ParentVRRig;

        public GPhysHoldable[] allHoldables;
        public GPhysHoldable currentHoldable;

        public void SetHoldable(GPhysHoldable h)
        {
            if (currentHoldable != null)
                currentHoldable.OnDeselect();

            if (h != null)
                h.OnSelect();

            currentHoldable = h;
        }

        public void NoHoldable()
        {
            currentHoldable.OnDeselect();
        }

        public void Init()
        {
            Debug.Log("[GPhys] Initializing GPhysNetworkPlayer for " + ParentVRRig.playerNameVisible);
        }
    }
}
