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

using GorillaLocomotion;
using GPhys.PhysNetwork;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class GPhysHoldable : HoldableObject
    {
        public bool
            InHand = false,
            InLeftHand = false,
            PickUp = true,
            DidSwap = false,
            SwappedLeft = true;

        public float
            Distance = 0.13f,
            ThrowForce = 1.75f;

        public string ID = "";

        public Transform ownerHand;
        public Transform ownerHandLeft;
        public string ownerUserId = "";
        public bool isMine => !Photon.Pun.PhotonNetwork.InRoom || (Photon.Pun.PhotonNetwork.LocalPlayer.UserId == ownerUserId || ownerUserId == "");
        public bool isTwoHanded = false;
        public override bool TwoHanded => isTwoHanded;

        public virtual void OnGrab(bool isLeft)
        {
            if (Photon.Pun.PhotonNetwork.InRoom)
            {
                PhysNetworking.SendNetwEvent(
                    "grabholdable",
                    ID,
                    isLeft.ToString(),
                    Photon.Pun.PhotonNetwork.LocalPlayer.UserId,
                    PhysNetwork.PhysNetworking.Vector3ToString(transform.localPosition),
                    PhysNetwork.PhysNetworking.QuaternionToString(transform.localRotation)
                );
            }
        }

        public virtual void OnDrop(bool isLeft)
        {
            InLeftHand = isLeft;
            InHand = false;
            transform.SetParent(null);
            if (isLeft)
                EquipmentInteractor.instance.leftHandHeldEquipment = null;
            else
                EquipmentInteractor.instance.rightHandHeldEquipment = null;

            if (Photon.Pun.PhotonNetwork.InRoom)
            {
                PhysNetworking.SendNetwEvent(
                    "dropholdable",
                    ID,
                    isLeft.ToString(),
                    Photon.Pun.PhotonNetwork.LocalPlayer.UserId
                );
            }
        }

        public void ForceHold(bool isLeft, Transform ownerHand = null, Transform possibleOtherOwnerHand = null)
        {
            Transform finalOwnerHand = ownerHand ?? (isLeft ? GorillaTagger.Instance.offlineVRRig.leftHandTransform.parent : GorillaTagger.Instance.offlineVRRig.rightHandTransform.parent);
            Transform possibleOtherOwnerHandFinal = possibleOtherOwnerHand ?? (isLeft ? GorillaTagger.Instance.offlineVRRig.rightHandTransform.parent : GorillaTagger.Instance.offlineVRRig.leftHandTransform.parent);
            if (isLeft)
            {
                this.ownerHandLeft = finalOwnerHand;
                this.ownerHand = possibleOtherOwnerHandFinal;
            }
            else
            {
                this.ownerHand = finalOwnerHand;
                this.ownerHandLeft = possibleOtherOwnerHandFinal;
            }
            InLeftHand = isLeft;
            InHand = true;
            transform.SetParent(finalOwnerHand);
            if (isLeft)
                EquipmentInteractor.instance.leftHandHeldEquipment = this;
            else
                EquipmentInteractor.instance.rightHandHeldEquipment = this;
        }
        private Vector3 GetLateralOffset(bool isLeft)
        {
            var hand = isLeft ? HEVSuit.Instance.leftHEVHand : HEVSuit.Instance.rightHEVHand;
            return hand.handTransform.right * (isLeft ? 0.1f : -0.1f);
        }

        public void Update()
        {
            if (Photon.Pun.PhotonNetwork.InRoom)
            {
                if (ID.IsNullOrEmpty())
                {
                    Dictionary<GameObject, string> ids = PhysNetworking.SpawnedObjectAndIDs;
                    string ourNetworkID = null;
                    // find our ID in the dictionary
                    for (int i = 0; i < ids.Count; i++)
                    {
                        if (ids.ElementAt(i).Key == gameObject)
                        {
                            ourNetworkID = ids.ElementAt(i).Value;
                            break;
                        }
                    }
                    if(ourNetworkID == null) return;
                    if (Photon.Pun.PhotonNetwork.LocalPlayer.UserId.IsNullOrEmpty()) return;
                    if (isMine)
                    {
                        StringBuilder sb = new StringBuilder();
                        sb.Append("holdable_");
                        sb.Append(GetInstanceID());
                        sb.Append("_");
                        sb.Append(DateTime.Now.Ticks);
                        ID = sb.ToString();
                        // send an event to sync the ID with other players
                        PhysNetworking.SendNetwEvent(
                            "registerholdable",
                            ourNetworkID,
                            ID,
                            Photon.Pun.PhotonNetwork.LocalPlayer.UserId
                        );
                    }
                }
            }

            if (isMine)
            {
                bool leftGrip = ControllerInputPoller.instance.leftControllerGripFloat > 0.6f;
                bool rightGrip = ControllerInputPoller.instance.rightControllerGripFloat > 0.6f;

                var Distance = this.Distance * GTPlayer.Instance.scale;
                if (DidSwap && (!SwappedLeft ? !leftGrip : !rightGrip))
                    DidSwap = false;

                bool pickLeft = PickUp && leftGrip && Vector3.Distance(GTPlayer.Instance.LeftHand.controllerTransform.position, transform.position) < Distance && !InHand && EquipmentInteractor.instance.leftHandHeldEquipment == null && !DidSwap;
                bool swapLeft = InHand && leftGrip && rightGrip && !DidSwap && (Vector3.Distance(GTPlayer.Instance.LeftHand.controllerTransform.position, transform.position) < Distance) && !SwappedLeft && EquipmentInteractor.instance.leftHandHeldEquipment == null;
                if (pickLeft || swapLeft)
                {
                    DidSwap = swapLeft;
                    SwappedLeft = true;
                    InLeftHand = true;
                    InHand = true;

                    transform.SetParent(ownerHandLeft ?? GorillaTagger.Instance.offlineVRRig.leftHandTransform.parent);
                    GorillaTagger.Instance.StartVibration(true, 0.05f, 0.05f);
                    EquipmentInteractor.instance.leftHandHeldEquipment = this;
                    if (DidSwap) EquipmentInteractor.instance.rightHandHeldEquipment = null;
                    ownerUserId = Photon.Pun.PhotonNetwork.LocalPlayer.UserId;

                    OnGrab(true);
                }
                else if (!leftGrip && InHand && InLeftHand || !PickUp && InHand)
                {
                    OnDrop(true);
                    return;
                }

                bool pickRight = PickUp && rightGrip && Vector3.Distance(GTPlayer.Instance.RightHand.controllerTransform.position, transform.position) < Distance && !InHand && EquipmentInteractor.instance.rightHandHeldEquipment == null && !DidSwap;
                bool swapRight = InHand && leftGrip && rightGrip && !DidSwap && (Vector3.Distance(GTPlayer.Instance.RightHand.controllerTransform.position, transform.position) < Distance) && SwappedLeft && EquipmentInteractor.instance.rightHandHeldEquipment == null;
                if (pickRight || swapRight)
                {
                    DidSwap = swapRight;
                    SwappedLeft = false;

                    InLeftHand = false;
                    InHand = true;
                    transform.SetParent(ownerHand ?? GorillaTagger.Instance.offlineVRRig.rightHandTransform.parent);

                    GorillaTagger.Instance.StartVibration(false, 0.05f, 0.05f);
                    EquipmentInteractor.instance.rightHandHeldEquipment = this;
                    if (DidSwap) EquipmentInteractor.instance.leftHandHeldEquipment = null;
                    ownerUserId = Photon.Pun.PhotonNetwork.LocalPlayer.UserId;

                    OnGrab(false);
                }
                else if (!rightGrip && InHand && !InLeftHand || !PickUp && InHand)
                {
                    OnDrop(false);
                    return;
                }
            }
        }

        public override void OnHover(InteractionPoint pointHovered, GameObject hoveringHand)
        {
        }

        public override void OnGrab(InteractionPoint pointGrabbed, GameObject grabbingHand)
        {

        }

        public override void DropItemCleanup()
        {

        }
    }
}
