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
using GPhys.Types;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        internal static bool TryReadWorldVector(string value, out Vector3 point)
        {
            point = default;
            if (string.IsNullOrEmpty(value) || value.Length > 192) return false;
            var fields = value.Split(';');
            return fields.Length == 3 && ReadProjectileVector(fields, 0, out point);
        }

        internal static bool TryReadWorldRotation(string value, out Quaternion rotation)
        {
            rotation = default;
            if (string.IsNullOrEmpty(value) || value.Length > 256) return false;
            var fields = value.Split(';');
            if (fields.Length != 4 || !TryParseNetworkFloat(fields[0], out float x) ||
                !TryParseNetworkFloat(fields[1], out float y) || !TryParseNetworkFloat(fields[2], out float z) ||
                !TryParseNetworkFloat(fields[3], out float w)) return false;
            rotation = new Quaternion(x, y, z, w);
            return Valid(rotation);
        }

        private static bool AcceptFlamePacket(string[] fields, int legacyCount)
        {
            if (fields.Length == legacyCount) return SpendCommandBudget("legacy", fields[0], 18f, 12f);
            if (fields.Length != legacyCount + 2) return false;
            string sender = fields[^1];
            return sender.Length is > 0 and <= 128 && sender != LocalNetworkId && FindRoomPlayer(sender) != null &&
                SpendCommandBudget(sender, fields[0], 18f, 12f);
        }

        internal static void PublishIgnition(GameObject entity, bool player)
        {
            if (!server || weaponRoom == null || string.IsNullOrEmpty(LocalNetworkId)) return;
            if (player)
            {
                server.SendMessage(FormatWeaponPacket("igniteplayer", weaponRoom, LocalNetworkId));
                return;
            }
            var owner = entity.GetComponentInParent<NetworkedObject>();
            if (!owner || !owner.isMine || !owner.LegacyPublished || owner.PublishedRoom != weaponRoom ||
                !SpawnedObjectAndIDs.TryGetValue(owner.gameObject, out var id)) return;
            SendNetwEvent("igniteentity", $"npc_{entity.name}_{entity.GetInstanceID()}", bool.FalseString,
                Vector3ToString(entity.transform.position), id, LocalNetworkId);
        }

        private static void ReceiveIgnitePlayer(string[] fields)
        {
            if (fields.Length != 3 || fields[1] != weaponRoom || fields[2] == LocalNetworkId ||
                FindRoomPlayer(fields[2]) is not { } member || !SpendCommandBudget(fields[2], "igniteplayer", 2f, .5f))
                return;
            var rig = FindRemoteRig(member);
            if (rig && !rig.isLocal) FlameManager.ShowRemoteIgnition(rig.gameObject, true);
        }

        private static void ReceiveIgniteEntity(string[] fields)
        {
            if (fields.Length == 4)
            {
                if (SpendCommandBudget("legacy", "igniteentity", 12f, 6f))
                    FlameManager.HandleIgniteEntityReceived(fields[1], fields[2], fields[3]);
                return;
            }
            if (fields.Length != 6 || !bool.TryParse(fields[2], out bool player) || player ||
                !IsLegacySpawnId(fields[4]) || fields[5] == LocalNetworkId || FindRoomPlayer(fields[5]) == null ||
                !SpendCommandBudget(fields[5], "igniteentity", 20f, 12f)) return;
            var obj = SpawnedObjectAndIDs.FirstOrDefault(entry => entry.Key && entry.Value == fields[4]).Key;
            if (!obj || !obj.TryGetComponent<NetworkedObject>(out var owner) || owner.isMine ||
                owner.PublishedRoom != weaponRoom || CurrentObjectOwner(obj, owner) != fields[5]) return;
            FlameManager.ShowRemoteIgnition(obj, false);
        }
    }
}
