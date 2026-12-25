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

using System.Linq;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private static bool TryGetPublishedExplosive(ExplosiveObject explosive, out NetworkedObject owner, out string id)
        {
            owner = explosive.GetComponentInParent<NetworkedObject>();
            id = null;
            return server && weaponRoom != null && !string.IsNullOrEmpty(LocalNetworkId) && owner &&
                owner.PublishedRoom == weaponRoom && SpawnedObjectAndIDs.TryGetValue(owner.gameObject, out id) && IsLegacySpawnId(id);
        }

        internal static void PublishObjectExplosion(ExplosiveObject explosive, Vector3 position)
        {
            if (TryGetPublishedExplosive(explosive, out var owner, out var id) && owner.isMine && owner.LegacyPublished)
                server.SendMessage(FormatWeaponPacket("objexplode", weaponRoom, LocalNetworkId, id,
                    WeaponNetworkMessage.FormatVector(position)));
        }

        internal static void RequestExplosiveDamage(ExplosiveObject explosive, string effect)
        {
            if (!TryGetPublishedExplosive(explosive, out var owner, out var id) || owner.isMine) return;
            string target = CurrentObjectOwner(owner.gameObject, owner);
            if (string.IsNullOrEmpty(target) || FindRoomPlayer(target) == null) return;
            server.SendMessage(FormatWeaponPacket("objdamage", weaponRoom, LocalNetworkId, id, target, effect));
        }

        private static bool ReceiveObjectExplosion(string[] fields)
        {
            string command = fields[0];
            if (command is not ("objexplode" or "objdamage")) return false;
            if (fields.Length != (command == "objexplode" ? 5 : 6) || weaponRoom == null || fields[1] != weaponRoom ||
                NetworkSystem.Instance?.RoomName != weaponRoom || fields[2].Length is < 1 or > 128 ||
                fields[2] == LocalNetworkId || FindRoomPlayer(fields[2]) == null || !IsLegacySpawnId(fields[3]) ||
                !SpendCommandBudget(fields[2], command, 36f, 16f)) return true;
            var obj = SpawnedObjectAndIDs.FirstOrDefault(entry => entry.Key && entry.Value == fields[3]).Key;
            if (!obj || !obj.TryGetComponent<NetworkedObject>(out var owner) || owner.PublishedRoom != weaponRoom)
                return true;
            var explosive = obj.GetComponentInChildren<ExplosiveObject>();
            if (!explosive || explosive.hasExploded) return true;
            if (command == "objexplode")
            {
                var point = fields[4].Split(';');
                if (!owner.isMine && CurrentObjectOwner(obj, owner) == fields[2] && point.Length == 3 &&
                    ReadProjectileVector(point, 0, out var position)) explosive.DetonateAt(position);
            }
            else if (owner.isMine && fields[4] == LocalNetworkId)
            {
                switch (fields[5])
                {
                    case "impact":
                        explosive.TryExplode();
                        break;
                    case "ignite" when explosive.catchOnFire:
                        explosive.CatchOnFire();
                        break;
                }
            }
            return true;
        }
    }
}
