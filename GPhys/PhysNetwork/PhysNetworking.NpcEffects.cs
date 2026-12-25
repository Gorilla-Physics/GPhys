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
using GPhys.Types;
using GPhys.Types.GameModes;
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        internal static bool DamagePlayerFromNpcShot(GNPC actor, VRRig target, float damage)
        {
            if (!actor || !target || target.isLocal || target.Creator == null || actor.IsNetworkReplica ||
                !Finite(damage) || damage <= 0f) return false;
            if (DamageFromPossession(actor, target, damage, GTHealth.DamageType.Bullet)) return true;
            if (BeTheMonster.Active) return true;
            return RetroPlayerTargets.DamageRemote(target.transform, damage, actor.name, actor, GTHealth.DamageType.Bullet);
        }

        private static readonly Dictionary<string, (float Damage, float Due)> queuedPlayerShots = new();
        private static readonly List<string> duePlayerShots = new();

        internal static bool DamagePlayerFromShot(GNPC actor, Transform shooter, VRRig target, float damage)
        {
            if (actor) return DamagePlayerFromNpcShot(actor, target, damage);
            if (!target || target.isLocal || target.Creator == null || !Finite(damage) || damage <= 0f ||
                !ShootLibrary.IsLocalPlayer(shooter)) return false;
            if (BeTheMonster.Active) return true;
            string victim = target.Creator.UserId;
            if (queuedPlayerShots.TryGetValue(victim, out var queued)) queuedPlayerShots[victim] = (queued.Damage + damage, queued.Due);
            else queuedPlayerShots[victim] = (damage, Time.unscaledTime + .1f);
            return true;
        }

        // the other end takes one hit per frame and only so many a second, so pellets and fast guns go out as one number.
        private static void SendPlayerShots()
        {
            if (queuedPlayerShots.Count == 0) return;
            duePlayerShots.Clear();
            foreach (var entry in queuedPlayerShots)
                if (Time.unscaledTime >= entry.Value.Due) duePlayerShots.Add(entry.Key);
            foreach (string victim in duePlayerShots)
            {
                queuedPlayerShots.Remove(victim, out var shot);
                SendNetwEvent("harmplayer", victim, WeaponNetworkMessage.FormatFloat(shot.Damage), LocalNickname() ?? "unknown");
            }
        }

        internal static void PublishNpcEffect(GNPC npc, string effect, Vector3 origin, Vector3 vector, Vector3 extra = default)
        {
            string payload = string.Join(";", WeaponNetworkMessage.FormatVector(origin), WeaponNetworkMessage.FormatVector(vector),
                WeaponNetworkMessage.FormatVector(extra));
            SendNpcEffect(npc, effect, payload);
        }

        internal static void PublishNpcVoice(GNPC npc, string token, float value)
        {
            if (ValidVoiceToken(token))
                SendNpcEffect(npc, "voice", token + ";" + WeaponNetworkMessage.FormatFloat(value));
        }

        private static bool ValidVoiceToken(string token) =>
            token != null && token.Length is > 0 and <= 80 && token.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' || c is '_' or '-');

        private static void SendNpcEffect(GNPC npc, string effect, string payload)
        {
            if (!server || weaponRoom == null || string.IsNullOrEmpty(LocalNetworkId) || !CanPublishNpcAttack(npc) ||
                !SpawnedObjectAndIDs.TryGetValue(npc.gameObject, out var id)) return;
            server.SendMessage(FormatWeaponPacket("npcfx", weaponRoom, LocalNetworkId, id, effect, payload));
        }

        private static bool ReceiveNpcEffect(string[] fields)
        {
            if (fields[0] != "npcfx") return false;
            if (fields.Length != 6 || weaponRoom == null || fields[1] != weaponRoom || fields[2].Length is < 1 or > 128 ||
                fields[2] == LocalNetworkId || FindRoomPlayer(fields[2]) == null || !IsLegacySpawnId(fields[3]) ||
                fields[4].Length > 32 || fields[5].Length > 256 || !SpendCommandBudget(fields[2], "npcfx", 96f, 60f)) return true;
            var obj = SpawnedObjectAndIDs.FirstOrDefault(entry => entry.Key && entry.Value == fields[3]).Key;
            if (!obj || !obj.TryGetComponent<NetworkedObject>(out var owner) || owner.isMine || owner.OwnerId != fields[2] ||
                !obj.TryGetComponent<GNPC>(out var npc)) return true;
            var parts = fields[5].Split(';');
            if (fields[4] == "voice")
            {
                if (parts.Length == 2 && ValidVoiceToken(parts[0]) && TryParseNetworkFloat(parts[1], out float value))
                    npc.ReplayNpcVoice(parts[0], value);
                return true;
            }
            if (parts.Length == 9 && ReadProjectileVector(parts, 0, out var origin) &&
                ReadProjectileVector(parts, 3, out var vector) && ReadProjectileVector(parts, 6, out var extra) &&
                (obj.transform.position - origin).sqrMagnitude < 100f)
                npc.ReplayNpcEffect(fields[4], origin, vector, extra);
            return true;
        }
    }
}
