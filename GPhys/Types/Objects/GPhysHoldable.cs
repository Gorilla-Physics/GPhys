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

using GorillaLocomotion;
using GPhys.PhysNetwork;
using GPhys.Types.Networking;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class GPhysHoldable : MonoBehaviour
    {
        public struct HoldPoint
        {
            public Transform point;
        }

        public HoldPoint[] holdPoints;
        public bool isHeld = false;
        public bool isMine = true;
        public GPhysNetworkPlayer owner;

        public void Setup(HoldPoint[] holdPoints, Transform parent = null)
        {
            transform.SetParent(parent ?? GorillaTagger.Instance.offlineVRRig.rightHandTransform, true); // we no longer use physics.
            this.holdPoints = holdPoints;
            transform.localPosition = holdPoints[0].point.localPosition;
            transform.localRotation = holdPoints[0].point.localRotation;

            // calculate localScale so lossyScale is 1, 1, 1,
            transform.localScale = new Vector3(
    transform.localScale.x / transform.lossyScale.x,
    transform.localScale.y / transform.lossyScale.y,
    transform.localScale.z / transform.lossyScale.z
);


            // the rest of the hold points are for two handed weapons, idk if i want to implement them though.
            gameObject.SetActive(false);
            // since we set everything up in the init, we really just, disable it til we need it.
            // it might cause issues with weapon inits and stuff, but we can fix that later.
        }

        public void Update()
        {
            // update scale
            transform.localScale = new Vector3(
                transform.localScale.x / transform.lossyScale.x,
                transform.localScale.y / transform.lossyScale.y,
                transform.localScale.z / transform.lossyScale.z
            );
        }

        public void OnSelect()
        {
            if (Photon.Pun.PhotonNetwork.InRoom && isMine)
            {
                PhysNetworking.SendNetwEvent(
                    "selectweapon",
                    PhotonNetwork.LocalPlayer.UserId,
                    HEVSuit.Instance.allHoldables.ToList().IndexOf(this).ToString()
                );
            }
            isHeld = true;
            gameObject.SetActive(true);
        }

        public void OnDeselect()
        {
            isHeld = false;
            gameObject.SetActive(false);
        }

        public void ForceHold()
        {
        }
    }
}
