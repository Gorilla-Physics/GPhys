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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.GameModes;
using GPhys.Types.Networking;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const string PossessionCommand = "gphyspossess";
        private static readonly ConcurrentQueue<string[]> possessionPackets = new();
        private static readonly Dictionary<string, RemotePossessionView> remotePossessions = new();
        private static readonly Dictionary<string, int> receivedHit = new();
        private static readonly List<(string[] Packet, float Until)> pendingPossessionShots = new();
        private static string possessionRoom;
        private static int hitSequence;
        private static string PossessionLocalId => NetworkSystem.Instance?.LocalPlayer?.UserId;

        [Serializable]
        internal sealed class PossessionPose
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public Quaternion[] Left, Right;
            public int Animation;
            public float Health, MoveX, MoveY, MoveZ, Gait;
        }

        internal static bool CanPublishPossession => server && weaponRoom != null && ModdingLockedMeasures.isInModdedLobby &&
            !string.IsNullOrEmpty(PossessionLocalId);

        internal static void PublishPossession(GNPC npc, NpcPossessionRig rig, Animator animator, bool arms, bool announce)
        {
            if (!CanPublishPossession || !npc.TryGetComponent<NetworkedObject>(out var owner) || !owner.isMine ||
                !SpawnedObjectAndIDs.TryGetValue(npc.gameObject, out var id)) return;
            if (announce && owner.LegacyPublished)
                SendCreateSync(npc.gameObject, owner, id, "");
            var pose = new PossessionPose
            {
                Position = npc.transform.position, Rotation = npc.transform.rotation, Health = npc.CurrentHealth,
                Left = arms ? rig.Left?.CapturePose() : null,
                Right = arms ? rig.Right?.CapturePose() : null
            };
            if (animator && animator.isInitialized && animator.layerCount > 0)
            {
                pose.Animation = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0).fullPathHash :
                    animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
                pose.MoveX = ReadMovement("MoveX");
                pose.MoveY = ReadMovement("MoveY");
                pose.MoveZ = ReadMovement("MoveZ");
                pose.Gait = ReadMovement("BIG_AE_MOVE");
            }
            if (weaponRoom != null)
                server.TrySendSnapshot(FormatWeaponPacket(PossessionCommand, weaponRoom, PossessionLocalId, id, "pose",
                    Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(pose)))));

            float ReadMovement(string name)
            {
                int hash = Animator.StringToHash(name);
                return animator.parameters.Any(parameter => parameter.nameHash == hash &&
                    parameter.type == AnimatorControllerParameterType.Float) ? animator.GetFloat(hash) : 0f;
            }
        }

        internal static void EndPossession(GNPC npc)
        {
            if (CanPublishPossession && npc && SpawnedObjectAndIDs.TryGetValue(npc.gameObject, out var id))
                SendWeaponPacket(PossessionCommand, weaponRoom, PossessionLocalId, id, "end", "");
        }

        internal static void RemoveMonsterReplica(string id, string owner)
        {
            var obj = SpawnedObjectAndIDs.FirstOrDefault(item => item.Value == id).Key;
            if (obj && obj.TryGetComponent<NetworkedObject>(out var state) && !state.isMine &&
                state.MonsterMatchObject && state.OwnerId == owner) UnityEngine.Object.Destroy(obj);
        }

        internal static void DespawnPossessed(GNPC npc)
        {
            if (npc && SpawnedObjectAndIDs.TryGetValue(npc.gameObject, out var id)) DespawnPossessed(id);
        }

        internal static void DespawnPossessed(string id)
        {
            if (CanPublishPossession) SendWeaponPacket(PossessionCommand, weaponRoom, PossessionLocalId, id, "despawn", "");
        }

        private static bool ReceivePossessionPacket(string[] packet)
        {
            if (packet[0] != PossessionCommand) return false;
            if (packet.Length == 6 && packet[1].Length <= 128 && packet[2].Length is > 0 and <= 128 &&
                packet[3].Length is > 0 and <= 80 && packet[4] is "pose" or "end" or "hit" or "despawn" or "shot" or "hornet" &&
                packet[5].Length <= 4096 && possessionPackets.Count < 256)
                possessionPackets.Enqueue(packet);
            return true;
        }

        private static void UpdatePossessionNetworking()
        {
            if (possessionRoom != weaponRoom)
            {
                foreach (var replica in remotePossessions.Values)
                    if (replica) replica.StopFollowing();
                remotePossessions.Clear();
                receivedHit.Clear();
                pendingPossessionShots.Clear();
                possessionRoom = weaponRoom;
            }
            for (int i = 0; i < pendingPossessionShots.Count;)
            {
                var pending = pendingPossessionShots[i];
                if (Time.unscaledTime >= pending.Until)
                    pendingPossessionShots.RemoveAt(i);
                else if (SpawnedObjectAndIDs.Any(entry => entry.Key && entry.Value == pending.Packet[3]))
                {
                    possessionPackets.Enqueue(pending.Packet);
                    pendingPossessionShots.RemoveAt(i);
                }
                else i++;
            }
            for (int i = 0; i < 64 && possessionPackets.TryDequeue(out var packet); i++)
            {
                if (!CanPublishPossession || packet[1] != weaponRoom || packet[2] == PossessionLocalId ||
                    FindRoomPlayer(packet[2]) == null) continue;
                if (packet[4] == "hit") { ApplyPossessionHit(packet); continue; }
                string id = packet[3];
                if (packet[4] == "despawn")
                {
                    var obj = SpawnedObjectAndIDs.FirstOrDefault(item => item.Value == id).Key;
                    if (obj && obj.TryGetComponent<NetworkedObject>(out var owner) && !owner.isMine && owner.OwnerId == packet[2])
                        UnityEngine.Object.Destroy(obj);
                    if (!obj || obj.GetComponent<NetworkedObject>()?.OwnerId == packet[2])
                        remotePossessions.Remove(id);
                    continue;
                }
                if (packet[4] == "end")
                {
                    if (remotePossessions.TryGetValue(id, out var previous) && previous && previous.Owner == packet[2])
                        previous.StopFollowing();
                    continue;
                }
                if (!remotePossessions.TryGetValue(id, out var replica) || !replica)
                {
                    var obj = SpawnedObjectAndIDs.FirstOrDefault(item => item.Value == id).Key;
                    if (!obj)
                    {
                        if (packet[4] is "shot" or "hornet" && pendingPossessionShots.Count < 128)
                            pendingPossessionShots.Add((packet, Time.unscaledTime + 2f));
                        continue;
                    }
                    if (!obj.TryGetComponent<NetworkedObject>(out var owner) || owner.isMine ||
                        owner.OwnerId != packet[2] || !obj.TryGetComponent<GNPC>(out var npc)) continue;
                    replica = obj.GetComponent<RemotePossessionView>() ?? obj.AddComponent<RemotePossessionView>();
                    replica.Bind(npc, id, packet[2]);
                    remotePossessions[id] = replica;
                }
                if (replica.Owner != packet[2]) continue;
                if (packet[4] == "shot")
                {
                    if (SpendCommandBudget(packet[2], "npcshot", 96f, 64f)) ApplyPossessionShot(replica, packet[5]);
                    continue;
                }
                if (packet[4] == "hornet")
                {
                    var effect = packet[5].Split('|');
                    if (SpendCommandBudget(packet[2], "npchornet", 24f, 16f) && effect.Length == 2 && TryReadShotVectors(replica.transform.position, effect[0], effect[1], out var origin, out var direction))
                        replica.GetComponent<GNPC>()?.ReplayPossessionHornet(origin, direction);
                    continue;
                }
                try
                {
                    var pose = JsonUtility.FromJson<PossessionPose>(Encoding.UTF8.GetString(Convert.FromBase64String(packet[5])));
                    if (pose == null || !ValidPossessionPose(pose)) continue;
                    if (!replica.Following)
                        foreach (var other in remotePossessions.Values)
                            if (other && other != replica && other.Following && other.Owner == replica.Owner) other.StopFollowing();
                    replica.Accept(pose);
                }
                catch (Exception e) when (e is ArgumentException or FormatException) { }
            }
        }

        internal static bool ValidPossessionPose(PossessionPose pose) =>
            Finite(pose.Position.x) && Finite(pose.Position.y) && Finite(pose.Position.z) &&
            pose.Position.sqrMagnitude < 100000000f && Finite(pose.Health) && pose.Health >= 0f &&
            Finite(pose.MoveX) && Finite(pose.MoveY) && Finite(pose.MoveZ) && Finite(pose.Gait) && Valid(pose.Rotation) && ValidArm(pose.Left) && ValidArm(pose.Right);

        private static bool ValidArm(Quaternion[] values) => values == null || values.Length == 0 ||
            values.Length == 3 && values.All(Valid);
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Valid(Quaternion rotation)
        {
            float length = Quaternion.Dot(rotation, rotation);
            return length is > .95f and < 1.05f;
        }

        private static bool CanPublishNpcAttack(GNPC npc) => npc &&
            npc.TryGetComponent<NetworkedObject>(out var owner) && owner.isMine && owner.LegacyPublished &&
            (npc.ExternalDriver is not GhostMonsterDriver ||
                BeTheMonster.Active is { } mode && mode.AllowsGhostMonsterAttacks(npc));

        internal static void PublishPossessionShot(GNPC npc, BulletType type, Vector3 origin, Vector3 direction, float multiplier = 1f)
        {
            if (!CanPublishNpcAttack(npc) || !CanPublishPossession ||
                !SpawnedObjectAndIDs.TryGetValue(npc.gameObject, out var id)) return;
            SendWeaponPacket(PossessionCommand, weaponRoom, PossessionLocalId, id, "shot",
                string.Join("|", (int)type, WeaponNetworkMessage.FormatVector(origin),
                    WeaponNetworkMessage.FormatVector(direction), multiplier.ToString(CultureInfo.InvariantCulture)));
        }

        internal static void PublishPossessionHornet(GNPC npc, Vector3 origin, Vector3 direction)
        {
            if (!CanPublishNpcAttack(npc) || !CanPublishPossession ||
                !SpawnedObjectAndIDs.TryGetValue(npc.gameObject, out var id)) return;
            SendWeaponPacket(PossessionCommand, weaponRoom, PossessionLocalId, id, "hornet",
                string.Join("|", WeaponNetworkMessage.FormatVector(origin), WeaponNetworkMessage.FormatVector(direction)));
        }

        private static void ApplyPossessionShot(RemotePossessionView replica, string data)
        {
            string[] fields = data.Split('|');
            float multiplier = 1f;
            if (fields.Length is not (3 or 4) || !int.TryParse(fields[0], out int type) || !Enum.IsDefined(typeof(BulletType), type) ||
                !TryReadShotVectors(replica.transform.position, fields[1], fields[2], out var origin, out var direction) ||
                fields.Length == 4 && (!float.TryParse(fields[3], NumberStyles.Float, CultureInfo.InvariantCulture, out multiplier) ||
                    !(multiplier >= 0f && multiplier <= 500f))) return;
            ShootLibrary.Instance?.ReplayPossessionShot((BulletType)type, origin, direction, replica.transform, multiplier);
        }

        private static bool TryReadShotVectors(Vector3 actor, string encodedOrigin, string encodedDirection,
            out Vector3 origin, out Vector3 direction)
        {
            direction = default;
            return WeaponNetworkMessage.TryReadVector(encodedOrigin, out origin) &&
                WeaponNetworkMessage.TryReadVector(encodedDirection, out direction) &&
                Vector3.Distance(actor, origin) <= 15f && direction.sqrMagnitude is >= .9f and <= 1.1f;
        }

        internal static VRRig FindPossessionPlayer(Vector3 origin, Vector3 direction, float distance, float radius)
        {
            if (GlobalPlayerManager.Instance == null) return null;
            VRRig nearest = null;
            foreach (var rig in GlobalPlayerManager.Instance.ActiveRigs)
            {
                if (!rig || rig.isLocal || !rig.headMesh || !rig.headMesh.activeInHierarchy || rig.Creator == null) continue;
                Vector3 center = rig.headMesh.transform.position - Vector3.up * .12f;
                Vector3 offset = center - origin;
                float projection = Vector3.Dot(offset, direction);
                if (projection < 0f || projection >= distance ||
                    (offset - direction * projection).sqrMagnitude > (.30f + radius) * (.30f + radius)) continue;
                distance = projection;
                nearest = rig;
            }
            return nearest;
        }

        internal static GNPC ResolvePossessionTarget(VRRig rig)
        {
            if (!rig || rig.isLocal || rig.Creator == null) return null;
            var mode = BeTheMonster.Active;
            foreach (var view in remotePossessions.Values)
                if (view && view.Following && view.Owner == rig.Creator.UserId &&
                    !(mode && mode.MonsterOwnerId != mode.MonsterId && mode.MonsterObjectId == view.ObjectId))
                    return view.GetComponent<GNPC>();
            return null;
        }

        internal static bool IsOwnedNpcReplica(GNPC actor)
        {
            if (!actor) return false;
            var view = actor.GetComponent<RemotePossessionView>();
            string owner = view && view.Following ? view.Owner :
                actor.TryGetComponent<NetworkedObject>(out var state) && !state.isMine ? state.OwnerId : null;
            return !string.IsNullOrEmpty(owner) && owner != PossessionLocalId && FindRoomPlayer(owner) != null;
        }

        internal static bool DamageFromPossession(GNPC actor, VRRig target, float damage, GTHealth.DamageType type)
        {
            if (!actor || !actor.isBeingMindControlled || !target || target.isLocal || target.Creator == null) return false;
            string victim = target.Creator.UserId;
            bool hasId = SpawnedObjectAndIDs.TryGetValue(actor.gameObject, out var id);
            var mode = BeTheMonster.Active;
            bool ghostActor = actor.ExternalDriver is GhostMonsterDriver;
            string attacker = ghostActor && mode ? mode.MonsterId : PossessionLocalId;
            if (mode && (!hasId || !mode.CanDamage(attacker, victim, id, false)))
                return true;
            if (GhostPlayers.TryDamageLocal(victim, damage, actor.name)) return true;
            return hasId && SendPossessionHit(id, victim, damage, type, false) != PossessionHitResult.Unavailable;
        }

        private enum PossessionHitResult { Sent, Refused, Unavailable }
        private const float MaxPossessionDamage = 500f, MaxNpcNetworkDamage = 10000f;
        private static readonly Dictionary<(string Sender, string Command), (float Tokens, float Time)> commandBudgets = new();
        private static string budgetRoom;

        internal static bool RouteDamageToPossession(GNPC actor, float damage, GTHealth.DamageType type,
            string attacker = null, string context = null)
        {
            string id;
            string owner;
            var view = actor.GetComponent<RemotePossessionView>();
            if (view && view.Following)
            {
                id = view.ObjectId;
                owner = view.Owner;
            }
            else
            {
                if (!actor.TryGetComponent<NetworkedObject>(out var ownership) || ownership.isMine ||
                    !SpawnedObjectAndIDs.TryGetValue(actor.gameObject, out id)) return false;
                owner = ownership.OwnerId;
            }

            if (string.IsNullOrEmpty(owner) || owner == PossessionLocalId || FindRoomPlayer(owner) == null) return false;
            if (!Finite(damage) || damage <= 0f) return true;

            var result = SendPossessionHit(id, owner, damage, type, true, context != null);
            if (result == PossessionHitResult.Unavailable && server && NetworkSystem.Instance?.InRoom == true &&
                !string.IsNullOrEmpty(PossessionLocalId))
            {
                var arguments = new List<string>
                {
                    actor.name,
                    Mathf.Min(damage, MaxNpcNetworkDamage).ToString(CultureInfo.InvariantCulture),
                    SafeDamageSource(attacker),
                    id,
                    PossessionLocalId,
                    ((int)type).ToString(CultureInfo.InvariantCulture)
                };
                if (context != null) arguments.Add(context);
                SendNetwEvent("harm", arguments.ToArray());
            }
            return true;
        }

        private static PossessionHitResult SendPossessionHit(string id, string target, float damage, GTHealth.DamageType type,
            bool toMonster, bool hasContext = false)
        {
            if (!Finite(damage) || damage <= 0f) return PossessionHitResult.Refused;
            if (BeTheMonster.Active is { } mode && !mode.CanTransportDamage(PossessionLocalId, target, id, toMonster))
                return PossessionHitResult.Refused;
            if (!CanPublishPossession || string.IsNullOrEmpty(target) || FindRoomPlayer(target) == null ||
                toMonster && (damage > MaxPossessionDamage || hasContext)) return PossessionHitResult.Unavailable;

            SendWeaponPacket(PossessionCommand, weaponRoom, PossessionLocalId, id, "hit",
                string.Join(";", target, Mathf.Min(damage, MaxPossessionDamage).ToString(CultureInfo.InvariantCulture),
                    ((int)type).ToString(CultureInfo.InvariantCulture), toMonster ? "1" : "0",
                    (++hitSequence).ToString(CultureInfo.InvariantCulture)));
            return PossessionHitResult.Sent;
        }

        private static string SafeDamageSource(string source)
        {
            if (string.IsNullOrEmpty(source)) return "unknown";
            return (source.Length > 128 ? source[..128] : source).Replace("[/]", " ");
        }

        private static bool SpendCommandBudget(string sender, string command, float burst, float refill)
        {
            string room = NetworkSystem.Instance?.RoomName;
            if (budgetRoom != room)
            {
                commandBudgets.Clear();
                budgetRoom = room;
            }
            var key = (sender, command);
            float now = Time.unscaledTime;
            if (!commandBudgets.TryGetValue(key, out var state))
            {
                if (commandBudgets.Count >= 512)
                    foreach (var stale in commandBudgets.Where(entry => now - entry.Value.Time > 30f).Select(entry => entry.Key).ToArray())
                        commandBudgets.Remove(stale);
                if (commandBudgets.Count >= 512) return false;
                state = (burst, now);
            }
            float tokens = Mathf.Min(burst, state.Tokens + (now - state.Time) * refill);
            bool allowed = tokens >= 1f;
            commandBudgets[key] = (allowed ? tokens - 1f : tokens, now);
            return allowed;
        }

        internal static bool TryParseNetworkFloat(string value, out float number) =>
            float.TryParse(value?.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out number) && Finite(number);

        private static void ApplyLegacyNpcDamage(string[] args)
        {
            if (args.Length is < 7 or > 8 || !TryParseNetworkFloat(args[2], out float damage) ||
                damage <= 0f || !int.TryParse(args[6], NumberStyles.None, CultureInfo.InvariantCulture, out int kind) ||
                !Enum.IsDefined(typeof(GTHealth.DamageType), kind)) return;
            string id = args[4], sender = args[5];
            if (sender.Length is < 1 or > 128 || sender == PossessionLocalId || FindRoomPlayer(sender) == null ||
                id.Length != 44 || !id.StartsWith("created_obj_", StringComparison.Ordinal) ||
                !Guid.TryParseExact(id[12..], "N", out _) || !SpendCommandBudget(sender, "harm", 48f, 32f)) return;
            if (BeTheMonster.Active is { } mode && !mode.CanTransportDamage(sender, PossessionLocalId, id, true)) return;

            var obj = SpawnedObjectAndIDs.FirstOrDefault(entry => entry.Value == id && entry.Key).Key;
            if (!obj || !obj.TryGetComponent<NetworkedObject>(out var ownership) || !ownership.isMine ||
                !obj.TryGetComponent<GNPC>(out var npc)) return;
            string context = args.Length > 7 ? args[7] : null;
            if (context == "gib")
            {
                if (npc.maxHealth <= 120f && !npc.IsCombine && !npc.isMachineryOrPowerful) npc.Gib();
                return;
            }
            npc.ApplyNetworkDamage(Mathf.Min(damage, MaxNpcNetworkDamage), (GTHealth.DamageType)kind,
                SafeDamageSource(args[3]), context);
        }

        private static void ApplyPossessionHit(string[] packet)
        {
            var data = packet[5].Split(';');
            string sequenceKey = packet[2] + ":" + packet[3];
            if (data.Length != 5 || data[0] != PossessionLocalId ||
                !float.TryParse(data[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float damage) ||
                !(damage is > 0f and <= 500f) || !int.TryParse(data[2], out int kind) ||
                !Enum.IsDefined(typeof(GTHealth.DamageType), kind) || data[3] is not ("0" or "1") ||
                !int.TryParse(data[4], out int sequence) || sequence <= receivedHit.GetValueOrDefault(sequenceKey)) return;
            bool toMonster = data[3] == "1";
            string source = packet[2], id = packet[3];
            var mode = BeTheMonster.Active;
            if (mode && !mode.CanTransportDamage(source, PossessionLocalId, id, toMonster)) return;
            if (toMonster)
            {
                var obj = SpawnedObjectAndIDs.FirstOrDefault(entry => entry.Value == id && entry.Key).Key;
                if (!obj || !obj.TryGetComponent<NetworkedObject>(out var ownership) || !ownership.isMine ||
                    !obj.TryGetComponent<GNPC>(out var npc) || npc.IsDead) return;
                receivedHit[sequenceKey] = sequence;
                npc.ApplyNetworkDamage(damage, (GTHealth.DamageType)kind, "Survivor");
            }
            else
            {
                if (!GTHealth.Instance) return;
                remotePossessions.TryGetValue(id, out var replica);
                if (!mode && (!replica || !replica.Following || replica.Owner != source)) return;
                receivedHit[sequenceKey] = sequence;
                GTHealth.Instance.Damage(damage, (GTHealth.DamageType)kind, replica ? replica.gameObject.name : "Monster");
            }
        }
    }
}
