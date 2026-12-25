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
using HarmonyLib;
using UnityEngine;

namespace GPhys.Types
{
    internal sealed class VehicleRider
    {
        private static readonly AccessTools.FieldRef<GTPlayer, Vector3> LastOrigin =
            AccessTools.FieldRefAccess<GTPlayer, Vector3>("lastPosition");
        private static readonly AccessTools.FieldRef<GTPlayer, Vector3> LastOpenHead =
            AccessTools.FieldRefAccess<GTPlayer, Vector3>("lastOpenHeadPosition");
        private static readonly AccessTools.FieldRef<GTPlayer, GTPlayer.HandState> LeftHand =
            AccessTools.FieldRefAccess<GTPlayer, GTPlayer.HandState>("leftHand");
        private static readonly AccessTools.FieldRef<GTPlayer, GTPlayer.HandState> RightHand =
            AccessTools.FieldRefAccess<GTPlayer, GTPlayer.HandState>("rightHand");

        private GTPlayer player;
        private Vector3 originInSeat;
        private Quaternion originalTurn;
        private bool movementDisabled, gravity, bodyTrigger, headTrigger, kinematic, bolted;
        internal bool Active => player;

        internal bool Mount(GTPlayer rider, Pose seat, Vector3 eye, float lookYaw, Transform trackedHead = null, bool bolt = false)
        {
            if (!rider || !rider.headCollider || !rider.bodyCollider || !rider.playerRigidBody || !rider.turnParent)
                return false;

            player = rider;
            originalTurn = player.turnParent.transform.rotation;
            movementDisabled = player.disableMovement;
            gravity = player.playerRigidBody.useGravity;
            bodyTrigger = player.bodyCollider.isTrigger;
            headTrigger = player.headCollider.isTrigger;
            kinematic = player.playerRigidBody.isKinematic;
            bolted = bolt;

            player.turnParent.transform.rotation = seat.rotation * Quaternion.Euler(0f, lookYaw, 0f);
            var head = trackedHead ? trackedHead : player.headCollider.transform;
            var origin = player.transform.position + eye - head.position;
            player.TeleportTo(origin, player.transform.rotation);
            player.SetPlayerVelocity(Vector3.zero);
            player.disableMovement = true;
            player.playerRigidBody.useGravity = false;
            player.bodyCollider.isTrigger = true;
            player.headCollider.isTrigger = true;
            if (bolted) player.playerRigidBody.isKinematic = true;
            originInSeat = Quaternion.Inverse(seat.rotation) * (origin - seat.position);
            return true;
        }

        internal void Follow(Pose seat, float lookYaw, Transform trackedHead = null)
        {
            if (!player) return;
            if (bolted)
            {
                // gtag drags you a bit lower every frame no matter what gravity says, and a teleport wakes the body back up.
                player.playerRigidBody.isKinematic = true;
                CarryHand(LeftHand(player));
                CarryHand(RightHand(player));
            }
            var root = player.transform;
            var turn = player.turnParent.transform;
            var nextTurn = seat.rotation * Quaternion.Euler(0f, lookYaw, 0f);
            var nextOrigin = seat.position + seat.rotation * originInSeat;
            if (trackedHead)
            {
                Vector3 headPosition = trackedHead.position;
                if (turn.rotation != nextTurn && trackedHead.IsChildOf(turn))
                    headPosition = turn.position + nextTurn * (Quaternion.Inverse(turn.rotation) * (headPosition - turn.position));
                nextOrigin = root.position + (seat.position - headPosition);
            }
            if (!player.playerRigidBody.isKinematic) player.playerRigidBody.linearVelocity = Vector3.zero;
            if (root.position == nextOrigin && turn.rotation == nextTurn) return;

            Vector3 previousOrigin = root.position;
            var oldFrame = new Pose(previousOrigin, turn.rotation);
            var newFrame = new Pose(nextOrigin, nextTurn);
            var turnDelta = nextTurn * Quaternion.Inverse(oldFrame.rotation);
            player.lastHeadPosition = VehicleSeatPose.TransferPoint(player.lastHeadPosition, oldFrame, newFrame);
            LastOpenHead(player) = VehicleSeatPose.TransferPoint(LastOpenHead(player), oldFrame, newFrame);
            LastOrigin(player) += nextOrigin - previousOrigin;
            ShiftHand(ref LeftHand(player));
            ShiftHand(ref RightHand(player));
            root.position = nextOrigin;
            player.playerRigidBody.position = nextOrigin;
            turn.rotation = nextTurn;
            player.ForceRigidBodySync();

            void ShiftHand(ref GTPlayer.HandState hand)
            {
                hand.lastPosition = VehicleSeatPose.TransferPoint(hand.lastPosition, oldFrame, newFrame);
                hand.lastRotation = turnDelta * hand.lastRotation;
            }
        }

        // LateUpdate naps while you're bolted down, and that's what usually moves the hands.
        private static void CarryHand(GTPlayer.HandState hand)
        {
            if (hand.handFollower && hand.controllerTransform)
                hand.handFollower.SetPositionAndRotation(hand.controllerTransform.position, hand.controllerTransform.rotation * hand.handRotOffset);
        }

        internal void Dismount(Vector3? exitOrigin)
        {
            var rider = player;
            player = null;
            if (!rider) return;
            var headBefore = rider.headCollider ? rider.headCollider.transform.position : rider.transform.position;
            if (rider.turnParent) rider.turnParent.transform.rotation = originalTurn;
            if (exitOrigin.HasValue && rider.headCollider)
                exitOrigin += headBefore - rider.headCollider.transform.position;
            rider.disableMovement = movementDisabled;
            if (rider.playerRigidBody)
            {
                if (bolted) rider.playerRigidBody.isKinematic = kinematic;
                rider.playerRigidBody.useGravity = gravity;
                if (rider.headCollider && rider.bodyCollider && exitOrigin.HasValue)
                    rider.TeleportTo(exitOrigin.Value, rider.transform.rotation);
            }
            if (rider.bodyCollider) rider.bodyCollider.isTrigger = bodyTrigger;
            if (rider.headCollider) rider.headCollider.isTrigger = headTrigger;
        }
    }
}
