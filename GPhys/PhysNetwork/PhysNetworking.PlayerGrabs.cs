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
using GorillaLocomotion;
using GPhys.Types;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const float GrabLease = 1.2f;
        private const float CapabilityLifetime = 12f;
        internal const float GravityGunPlayerReach = 6f, PhysicsGunPlayerReach = 20f;
        private static readonly Dictionary<string, float> playerGrabPeers = new();
        private static readonly RaycastHit[] grabObstacles = new RaycastHit[32];
        private static OutgoingGrab outgoingGrab;
        private static IncomingGrab incomingGrab;

        private sealed class OutgoingGrab
        {
            internal GPhysHoldable Weapon;
            internal string Player, Token;
            internal VRRig Rig;
            internal float Expires, NextUpdate;
            internal bool Acknowledged;
        }

        private sealed class IncomingGrab
        {
            internal string Player, Token;
            internal int Slot;
            internal Rigidbody Body;
            internal VRRig Holder;
            internal Vector3 Destination;
            internal float Expires, NextAck;
        }

        private static void ResetPlayerGrabNetworking()
        {
            outgoingGrab = null;
            incomingGrab = null;
            playerGrabPeers.Clear();
        }

        private static void PublishPlayerGrabCapability()
        {
            string user = NetworkSystem.Instance?.LocalPlayer?.UserId;
            if (!string.IsNullOrEmpty(user) && weaponRoom != null)
                SendWeaponPacket(PlayerGrabMessage.Capability, weaponRoom, user);
        }

        private static bool HasGrabCapability(string id) => !string.IsNullOrEmpty(id) &&
            playerGrabPeers.TryGetValue(id, out var until) && until > Time.unscaledTime;

        private static NetPlayer FindRoomPlayer(string id)
        {
            var members = NetworkSystem.Instance?.AllNetPlayers;
            return (members == null ? null : Array.Find(members, player => player?.UserId == id)) ??
                GPhys.Types.Networking.GhostPlayers.FindPlayer(id);
        }

        private static bool IsGrabSlot(int slot) => slot is GPhysNetworkPlayer.GravityGunSlot or GPhysNetworkPlayer.PhysicsGunSlot;
        private static float GrabRange(int slot) => slot == GPhysNetworkPlayer.GravityGunSlot ? GravityGunPlayerReach : PhysicsGunPlayerReach;

        internal static bool IsGrabbingPlayer(GPhysHoldable weapon) => outgoingGrab != null &&
            outgoingGrab.Weapon == weapon && Time.unscaledTime < outgoingGrab.Expires &&
            ModdingLockedMeasures.isInModdedLobby && outgoingGrab.Rig && outgoingGrab.Rig.isActiveAndEnabled;

        internal static bool TryGrabPlayer(GPhysHoldable weapon, Ray ray, float reach, float pointDistance, RaycastHit firstHit)
        {
            if (!ModdingLockedMeasures.isInModdedLobby || string.IsNullOrEmpty(weaponRoom) ||
                outgoingGrab != null || incomingGrab != null || !IsGrabSlot(GetWeaponSlot(weapon))) return false;
            var roster = NetworkSystem.Instance?.AllNetPlayers;
            if (roster == null) return false;

            float nearest = reach;
            VRRig target = null;
            foreach (var member in roster)
            {
                if (member == null || member.UserId == NetworkSystem.Instance.LocalPlayer?.UserId) continue;
                var rig = FindRemoteRig(member);
                if (!rig) continue;
                float limit = firstHit.collider && firstHit.collider.GetComponentInParent<VRRig>() != rig
                    ? Mathf.Min(nearest, firstHit.distance) : nearest;
                float selected = limit;
                float scale = Mathf.Clamp(rig.scaleFactor, .12f, 4f);
                if (rig.headMesh) TestSphere(rig.headMesh.transform.position, .29f * scale);
                if (rig.bodyTransform) TestSphere(rig.bodyTransform.position, .38f * scale);
                if (firstHit.collider && firstHit.collider.GetComponentInParent<VRRig>() == rig && firstHit.distance < selected)
                    selected = firstHit.distance;
                if (selected < limit)
                {
                    nearest = selected;
                    target = rig;
                }

                void TestSphere(Vector3 center, float radius)
                {
                    var relative = center - ray.origin;
                    float ahead = Vector3.Dot(relative, ray.direction);
                    float gap = radius * radius - (relative.sqrMagnitude - ahead * ahead);
                    if (ahead > 0f && gap >= 0f) selected = Mathf.Min(selected, Mathf.Max(0f, ahead - Mathf.Sqrt(gap)));
                }
            }
            string user = target ? target.Creator?.UserId : null;
            if (!HasGrabCapability(user)) return false;

            outgoingGrab = new OutgoingGrab
            {
                Weapon = weapon, Player = user, Rig = target, Token = Guid.NewGuid().ToString("N"),
                Expires = Time.unscaledTime + GrabLease, NextUpdate = Time.unscaledTime + .12f
            };
            SendGrab(user, outgoingGrab.Token, "grab", ray.GetPoint(pointDistance));
            return true;
        }

        internal static bool UpdateGrabbedPlayer(GPhysHoldable weapon, Vector3 point, out Vector3 beamEnd)
        {
            beamEnd = default;
            if (!IsGrabbingPlayer(weapon)) return false;
            var grab = outgoingGrab;
            beamEnd = grab.Rig.bodyTransform ? grab.Rig.bodyTransform.position : grab.Rig.transform.position;
            if (Time.unscaledTime >= grab.NextUpdate)
            {
                grab.NextUpdate = Time.unscaledTime + (grab.Acknowledged ? .07f : .20f);
                SendGrab(grab.Player, grab.Token, grab.Acknowledged ? "hold" : "grab", point, snapshot: true);
            }
            return true;
        }

        internal static void ReleaseGrabbedPlayer(GPhysHoldable weapon, Vector3 launchDirection = default)
        {
            var grab = outgoingGrab;
            if (grab == null || grab.Weapon != weapon) return;
            outgoingGrab = null;
            bool launch = grab.Acknowledged && launchDirection.sqrMagnitude > .01f;
            SendGrab(grab.Player, grab.Token, launch ? "throw" : "release", launch ? launchDirection.normalized : Vector3.zero);
        }

        private static void SendGrab(string target, string token, string action, Vector3 point, bool snapshot = false)
        {
            string user = NetworkSystem.Instance?.LocalPlayer?.UserId;
            if (server == null || string.IsNullOrEmpty(weaponRoom) || string.IsNullOrEmpty(user)) return;
            string packet = FormatWeaponPacket(PlayerGrabMessage.Command, weaponRoom, user, target, token, action,
                WeaponNetworkMessage.FormatVector(point));
            if (snapshot) server.TrySendSnapshot(packet);
            else server.SendMessage(packet);
        }

        private static bool ReceivePlayerGrabPacket(string[] fields)
        {
            if (fields[0] is not (PlayerGrabMessage.Command or PlayerGrabMessage.Capability)) return false;
            if (!PlayerGrabMessage.TryRead(fields, weaponRoom, NetworkSystem.Instance?.LocalPlayer?.UserId, out var message)) return true;
            var member = FindRoomPlayer(message.Sender);
            if (member == null) return true;

            if (message.Action == PlayerGrabMessage.Capability)
            {
                playerGrabPeers[message.Sender] = Time.unscaledTime + CapabilityLifetime;
                return true;
            }

            if (ModdingLockedMeasures.isInModdedLobby && HasGrabCapability(message.Sender))
                HandlePlayerGrab(message, member);
            return true;
        }

        private static void HandlePlayerGrab(PlayerGrabMessage message, NetPlayer member)
        {
            bool matchesOutgoing = outgoingGrab != null && outgoingGrab.Player == message.Sender && outgoingGrab.Token == message.Token;
            if (matchesOutgoing && message.Action is "ack" or "release")
            {
                if (message.Action == "release") outgoingGrab = null;
                else if (IsGrabbingPlayer(outgoingGrab.Weapon))
                {
                    outgoingGrab.Acknowledged = true;
                    outgoingGrab.Expires = Time.unscaledTime + GrabLease;
                }
                return;
            }

            var player = GTPlayer.Instance;
            if (!CanMovePlayer(player)) return;
            var body = player.playerRigidBody;
            var holder = FindRemoteRig(member);
            if (!holder) return;

            if (incomingGrab != null && Time.unscaledTime >= incomingGrab.Expires) incomingGrab = null;
            if (incomingGrab is { } current)
            {
                if (current.Player != message.Sender || current.Token != message.Token || current.Body != body) return;
                if (message.Action is "release" or "throw")
                {
                    incomingGrab = null;
                    if (message.Action == "throw" && IsCurrentGrabWeapon(current))
                        body.AddForce(message.Vector * 6f, ForceMode.VelocityChange);
                    return;
                }
                if (message.Action is not ("grab" or "hold") || !IsCurrentGrabWeapon(current) ||
                    !WithinHolderReach(holder, message.Vector, GrabRange(current.Slot) + 1.5f)) return;
                current.Destination = message.Vector;
                current.Expires = Time.unscaledTime + GrabLease;
                Acknowledge(current);
                return;
            }

            if (message.Action != "grab" || outgoingGrab != null ||
                !remoteWeaponSlots.TryGetValue(message.Sender, out int slot) || !IsGrabSlot(slot)) return;
            float reach = GrabRange(slot);
            Vector3 center = GrabCenter(player);
            Vector3 from = HolderAnchor(holder, center);
            if ((from - center).sqrMagnitude > (reach + .8f) * (reach + .8f) ||
                !WithinHolderReach(holder, message.Vector, reach + 1.5f) ||
                Blocked(from, center, 0f, player, holder)) return;

            incomingGrab = new IncomingGrab
            {
                Player = message.Sender, Token = message.Token, Slot = slot, Body = body, Holder = holder,
                Destination = message.Vector, Expires = Time.unscaledTime + GrabLease
            };
            Acknowledge(incomingGrab);
        }

        private static void Acknowledge(IncomingGrab grab)
        {
            if (Time.unscaledTime < grab.NextAck) return;
            bool renewal = grab.NextAck > 0f;
            grab.NextAck = Time.unscaledTime + .24f;
            SendGrab(grab.Player, grab.Token, "ack", Vector3.zero, snapshot: renewal);
        }

        private static bool CanMovePlayer(GTPlayer player) => player && player.playerRigidBody &&
            !player.playerRigidBody.isKinematic && !player.disableMovement && !GPhysGorTag.isInVehicle;

        private static Vector3 GrabCenter(GTPlayer player) => player.bodyCollider
            ? player.bodyCollider.bounds.center : player.playerRigidBody.worldCenterOfMass;

        private static Vector3 HolderAnchor(VRRig holder, Vector3 point)
        {
            Vector3 head = holder.headMesh ? holder.headMesh.transform.position :
                holder.bodyTransform ? holder.bodyTransform.position : holder.transform.position;
            if (!holder.rightHandTransform) return head;
            Vector3 hand = holder.rightHandTransform.position;
            return (hand - point).sqrMagnitude <= (head - point).sqrMagnitude ? hand : head;
        }

        private static bool WithinHolderReach(VRRig holder, Vector3 point, float max) =>
            (HolderAnchor(holder, point) - point).sqrMagnitude <= max * max;

        private static bool IsCurrentGrabWeapon(IncomingGrab grab) =>
            remoteWeaponSlots.TryGetValue(grab.Player, out int slot) && slot == grab.Slot;

        private static bool Blocked(Vector3 origin, Vector3 end, float radius, GTPlayer player, VRRig holder)
        {
            Vector3 path = end - origin;
            float length = path.magnitude;
            if (length < .01f) return false;
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, path / length, grabObstacles, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, path / length, grabObstacles, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = grabObstacles[i].collider;
                if (!hit || hit.attachedRigidbody == player.playerRigidBody || hit.transform.IsChildOf(player.transform) ||
                    hit.transform.IsChildOf(holder.transform)) continue;
                return true;
            }
            return count == grabObstacles.Length;
        }

        private static void UpdatePlayerGrabNetworking()
        {
            if (outgoingGrab is { } outgoing && (!outgoing.Weapon || !outgoing.Weapon.isHeld ||
                !IsGrabbingPlayer(outgoing.Weapon) || FindRoomPlayer(outgoing.Player) == null))
                ReleaseGrabbedPlayer(outgoing.Weapon);
        }

        internal static void ApplyNetworkPlayerGrab(GTPlayer player)
        {
            if (incomingGrab is not { } grab) return;
            if (!ModdingLockedMeasures.isInModdedLobby || !CanMovePlayer(player) || grab.Body != player.playerRigidBody ||
                Time.unscaledTime >= grab.Expires || !grab.Holder || !grab.Holder.isActiveAndEnabled ||
                grab.Holder.Creator?.UserId != grab.Player || !IsCurrentGrabWeapon(grab) || FindRoomPlayer(grab.Player) == null)
            {
                incomingGrab = null;
                SendGrab(grab.Player, grab.Token, "release", Vector3.zero);
                return;
            }

            Vector3 center = GrabCenter(player);
            float reach = GrabRange(grab.Slot);
            Vector3 from = HolderAnchor(grab.Holder, center);
            Vector3 goal = grab.Destination;
            if (!WithinHolderReach(grab.Holder, center, reach + 3f) || Blocked(from, center, 0f, player, grab.Holder))
            {
                incomingGrab = null;
                SendGrab(grab.Player, grab.Token, "release", Vector3.zero);
                return;
            }

            Vector3 step = Vector3.ClampMagnitude(goal - center, .7f);
            if (Blocked(center, center + step, .14f, player, grab.Holder)) step = Vector3.zero;
            Vector3 desiredVelocity = Vector3.ClampMagnitude(step * 13f, grab.Slot == GPhysNetworkPlayer.GravityGunSlot ? 6f : 8f);
            Vector3 acceleration = (desiredVelocity - grab.Body.linearVelocity) * 11f;
            if (grab.Body.useGravity) acceleration -= Physics.gravity;
            grab.Body.AddForce(Vector3.ClampMagnitude(acceleration, 32f), ForceMode.Acceleration);
        }
    }
}
