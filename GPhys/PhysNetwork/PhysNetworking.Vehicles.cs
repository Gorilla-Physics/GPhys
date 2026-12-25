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

using System.Collections.Generic;
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types.Networking;
using GPhys.Types.Objects.Vehicles;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private static readonly Dictionary<string, float> vehicleClaimRequests = new();

        private static bool VehicleTransport(GVehicle vehicle, out NetworkedObject owner, out string id)
        {
            owner = null;
            id = null;
            return vehicle && server && weaponRoom != null && !string.IsNullOrEmpty(LocalNetworkId) &&
                vehicle.TryGetComponent(out owner) && owner.PublishedRoom == weaponRoom &&
                SpawnedObjectAndIDs.TryGetValue(vehicle.gameObject, out id) && IsLegacySpawnId(id);
        }

        internal static bool PublishLegacyVehicleAim(GVehicle vehicle, string action, string rotation) =>
            VehicleTransport(vehicle, out var owner, out var id) && owner.isMine &&
            server.TrySendSnapshot(FormatWeaponPacket("caraction", id, action, rotation));

        internal static void PublishVehicleShot(GVehicle vehicle, string action, string[] data)
        {
            if (!VehicleTransport(vehicle, out var owner, out var id) || !owner.isMine) return;
            server.SendMessage(FormatWeaponPacket("caraction", new[] { id, action }.Concat(data).Append("owner-carshoot").ToArray()));
            server.SendMessage(FormatWeaponPacket("carshoot", weaponRoom, LocalNetworkId, id, action, data.FirstOrDefault() ?? ""));
        }

        internal static void PublishVehicleState(GVehicle vehicle)
        {
            if (Time.unscaledTime < vehicle.NextNetworkVehicleState || !vehicle.isPlayerControlling ||
                !VehicleTransport(vehicle, out var owner, out var id) || !owner.isMine) return;
            vehicle.NextNetworkVehicleState = Time.unscaledTime + .1f;
            server.TrySendSnapshot(FormatWeaponPacket("carstate", weaponRoom, LocalNetworkId, id,
                WeaponNetworkMessage.FormatVector(vehicle.movementInput)));
        }

        internal static bool CanDriveVehicle(GVehicle vehicle)
        {
            if (vehicle.SimulatesVehicle) return true;
            if (!VehicleTransport(vehicle, out var owner, out var id)) return false;
            string target = owner.OwnerId;
            if (string.IsNullOrEmpty(target) || FindRoomPlayer(target) == null) return false;
            if (vehicleClaimRequests.TryGetValue(id, out float expires) && expires > Time.unscaledTime) return false;
            vehicleClaimRequests[id] = Time.unscaledTime + 3f;
            server.SendMessage(FormatWeaponPacket("carclaim", weaponRoom, LocalNetworkId, id, "request", target));
            return false;
        }

        private static bool ReceiveVehiclePacket(string[] fields)
        {
            string command = fields[0];
            if (command is not ("carclaim" or "carstate" or "carshoot")) return false;
            if (fields.Length != (command == "carstate" ? 5 : 6) || weaponRoom == null || fields[1] != weaponRoom ||
                fields[2].Length is < 1 or > 128 || fields[2] == LocalNetworkId || FindRoomPlayer(fields[2]) == null ||
                !IsLegacySpawnId(fields[3]) || !SpendCommandBudget(fields[2], command, 24f, 15f))
                return true;
            if (!FindVehicleReplica(fields[3], out var vehicle, out var owner)) return true;
            string sender = fields[2];
            if (command == "carclaim")
            {
                ApplyVehicleClaim(fields, vehicle, owner);
                return true;
            }
            if (owner.isMine || owner.OwnerId != sender) return true;
            if (command == "carshoot") ApplyVehicleAction(vehicle, fields[4], fields[5]);
            else if (WeaponNetworkMessage.TryReadVector(fields[4], out var input))
                vehicle.movementInput = Vector3.ClampMagnitude(input, 2f);
            return true;
        }

        private static void ApplyVehicleClaim(string[] fields, GVehicle vehicle, NetworkedObject owner)
        {
            if (!server || !GPhys.Types.ModdingLockedMeasures.isInModdedLobby || !vehicle.TryGetComponent<Rigidbody>(out var body)) return;
            string sender = fields[2], id = fields[3], target = fields[5];
            if (fields[4] == "request" && target == LocalNetworkId && owner.isMine &&
                !vehicle.isPlayerControlling && !vehicle.drivingGNPC)
            {
                var rig = FindRemoteRig(FindRoomPlayer(sender));
                if (!rig || (rig.transform.position - vehicle.transform.position).sqrMagnitude > 64f) return;
                owner.OwnerId = sender;
                owner.isMine = false;
                body.isKinematic = true;
                server.SendMessage(FormatWeaponPacket("carclaim", weaponRoom, LocalNetworkId, id, "grant", sender));
            }
            else if (fields[4] == "grant" && !owner.isMine && owner.OwnerId == sender && FindRoomPlayer(target) != null)
            {
                owner.OwnerId = target;
                if (target != LocalNetworkId) return;
                owner.isMine = true;
                owner.LegacyPublished = true;
                body.isKinematic = false;
                if (vehicleClaimRequests.Remove(id, out var expires) && expires > Time.unscaledTime)
                    vehicle.FinishRemoteVehicleClaim();
            }
        }

        private static bool FindVehicleReplica(string id, out GVehicle vehicle, out NetworkedObject owner)
        {
            vehicle = null;
            owner = null;
            var obj = SpawnedObjectAndIDs.FirstOrDefault(entry => entry.Key && entry.Value == id).Key;
            return obj && obj.TryGetComponent(out vehicle) && obj.TryGetComponent(out owner);
        }

        private static void ReceiveLegacyVehicleAction(string[] args)
        {
            if (args.Length < 3 || args[^1] == "owner-carshoot" ||
                !FindVehicleReplica(args[1], out var vehicle, out var owner) || owner.isMine ||
                !SpendCommandBudget("legacy", "caraction", 60f, 45f)) return;
            ApplyVehicleAction(vehicle, args[2], args.Length > 3 ? args[3] : "");
        }

        private static void ApplyVehicleAction(GVehicle vehicle, string action, string data)
        {
            switch (vehicle)
            {
                case Airboat airboat:
                    if (action == "startshoot") airboat.isShooting = true;
                    else if (action == "stopshoot") airboat.isShooting = false;
                    else if (action == "rotateweapon" && airboat.WeaponAim && TryReadWorldRotation(data, out var boatAim))
                        airboat.WeaponAim.rotation = boatAim;
                    break;
                case Apache apache:
                    if (action == "startshootapache") apache.isShooting = true;
                    else if (action == "stopshootapache") apache.isShooting = false;
                    else if (action == "startfiringrockets") apache.isFiringRockets = true;
                    else if (action == "stopfiringrockets") apache.isFiringRockets = false;
                    else if (action == "rotateweaponapache" && apache.WeaponAim && TryReadWorldRotation(data, out var helicopterAim))
                        apache.WeaponAim.rotation = helicopterAim;
                    break;
                case APC apc when action == "ShootRocket" && TryReadWorldVector(data, out var target):
                    apc.FireRocket(target);
                    break;
            }
        }
    }
}
