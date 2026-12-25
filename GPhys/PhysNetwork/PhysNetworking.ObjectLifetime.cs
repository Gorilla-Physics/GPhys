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
using System.Linq;
using GPhys.Abstracts;
using GPhys.Types.Maps;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private static readonly Queue<(GameObject Object, string Target, float Expires)> pendingCreates = new();
        private static readonly HashSet<string> objectTombstones = new();
        private static readonly Queue<string> objectTombstoneOrder = new();
        private static float nextLifetimeTick;
        private static string lifetimeScene;

        private static readonly HashSet<string> announcedPlayers = new();
        private static readonly Dictionary<string, float> pendingAnnounce = new(), lastAnnounce = new();
        private static float nextCreateRequest;
        private static int createRequestsLeft;
        private const float AnnounceGrace = 4f, CreateRequestInterval = 8f, AnnounceCooldown = 5f;
        private const int CreateRequestBurst = 3;

        private static string ObjectSceneKey()
        {
            var map = MapManager.Instance;
            return (map?.LoadingMap ?? map?.CurrentMap)?.RoomSceneName ?? SceneManager.GetActiveScene().name;
        }

        private static bool IsLegacySpawnId(string id) => id != null && id.Length == 44 &&
            id.StartsWith("created_obj_", StringComparison.Ordinal) && Guid.TryParseExact(id[12..], "N", out _);

        private static string[] LegacyCreateFields(GameObject obj, NetworkedObject ownership, string id)
        {
            var position = obj.transform.position;
            var rotation = obj.transform.rotation;
            return new[] { ownership.SpawnPrefab ?? obj.name, $"{position.x};{position.y};{position.z}",
                $"{rotation.x};{rotation.y};{rotation.z};{rotation.w}", id, LocalNetworkId ?? "",
                ownership.MonsterMatchObject ? "monster" : "npc", ownership.SceneKey ?? ObjectSceneKey() };
        }

        private static void RememberDeletedObject(string id)
        {
            if (!objectTombstones.Add(id)) return;
            objectTombstoneOrder.Enqueue(id);
            if (objectTombstoneOrder.Count > 2048)
                objectTombstones.Remove(objectTombstoneOrder.Dequeue());
        }

        internal static void MarkObjectGibbed(GameObject obj)
        {
            if (obj.TryGetComponent<NetworkedObject>(out var owner) && owner.isMine)
                owner.Gibbed = true;
        }

        internal static void PublishNpcDeath(GNPC npc)
        {
            if (!server || weaponRoom == null || string.IsNullOrEmpty(LocalNetworkId) ||
                !npc.TryGetComponent<NetworkedObject>(out var owner) || !owner.isMine || !owner.LegacyPublished ||
                owner.PublishedRoom != weaponRoom || !SpawnedObjectAndIDs.TryGetValue(npc.gameObject, out var id)) return;
            server.SendMessage(FormatWeaponPacket("npcdeath", weaponRoom, LocalNetworkId, id));
        }

        internal static void ObjectDestroyed(NetworkedObject owner)
        {
            if (!owner.isMine || !owner.LegacyPublished || !server || weaponRoom == null ||
                owner.PublishedRoom != weaponRoom || NetworkSystem.Instance?.RoomName != weaponRoom ||
                string.IsNullOrEmpty(LocalNetworkId) || !SpawnedObjectAndIDs.TryGetValue(owner.gameObject, out var id) ||
                !IsLegacySpawnId(id)) return;
            RememberDeletedObject(id);
            server.SendMessage(FormatWeaponPacket("deleteid", weaponRoom, LocalNetworkId, id, owner.Gibbed ? "gib" : "destroy"));
        }

        internal static void PublishLegacyCleanup(GameObject obj)
        {
            if (weaponRoom != null && obj.TryGetComponent<NetworkedObject>(out var owner) &&
                owner.isMine && owner.LegacyPublished && owner.PublishedRoom == weaponRoom)
                SendNetwEvent("delete", obj.name);
        }

        private static void SendCreateSync(GameObject obj, NetworkedObject owner, string id, string target)
        {
            if (!server || weaponRoom == null || string.IsNullOrEmpty(LocalNetworkId)) return;
            var fields = new List<string> { weaponRoom, LocalNetworkId, target };
            fields.AddRange(LegacyCreateFields(obj, owner, id));
            server.SendMessage(FormatWeaponPacket("createsync", fields.ToArray()));
        }

        private static string CurrentObjectOwner(GameObject obj, NetworkedObject net) =>
            obj.TryGetComponent<NetPropSync>(out var sync) && sync.CanChangeHands && !string.IsNullOrEmpty(sync.Owner) ? sync.Owner : net.OwnerId;

        private static bool ReceiveObjectLifetime(string[] fields)
        {
            string command = fields[0];
            if (command is not ("deleteid" or "npcdeath" or "createrequest" or "createsync")) return false;
            string local = LocalNetworkId;
            if (fields.Length < 4 || weaponRoom == null || weaponRoom != fields[1] ||
                NetworkSystem.Instance?.RoomName != weaponRoom || string.IsNullOrEmpty(local) ||
                fields[2].Length is < 1 or > 128 || fields[2] == local || FindRoomPlayer(fields[2]) == null) return true;
            string sender = fields[2];
            if (command == "npcdeath")
            {
                if (fields.Length != 4 || !IsLegacySpawnId(fields[3]) || !SpendCommandBudget(sender, command, 48f, 24f)) return true;
                var obj = SpawnedObjectAndIDs.FirstOrDefault(entry => entry.Key && entry.Value == fields[3]).Key;
                if (obj && obj.TryGetComponent<NetworkedObject>(out var owner) && !owner.isMine &&
                    CurrentObjectOwner(obj, owner) == sender && obj.TryGetComponent<GNPC>(out var npc))
                    npc.SetHealth(0f);
                return true;
            }
            if (command == "deleteid")
            {
                if (fields.Length != 5 || !IsLegacySpawnId(fields[3]) || fields[4] is not ("destroy" or "gib") ||
                    !SpendCommandBudget(sender, command, 96f, 32f)) return true;
                var obj = SpawnedObjectAndIDs.FirstOrDefault(entry => entry.Key && entry.Value == fields[3]).Key;
                if (!obj || !obj.TryGetComponent<NetworkedObject>(out var ownership) || ownership.isMine ||
                    CurrentObjectOwner(obj, ownership) != sender) return true;
                RememberDeletedObject(fields[3]);
                if (fields[4] == "gib" && obj.TryGetComponent<GNPC>(out var npc)) npc.Gib();
                UnityEngine.Object.Destroy(obj);
            }
            else if (command == "createrequest")
            {
                if (fields.Length != 4 || fields[3] != ObjectSceneKey() || !SpendCommandBudget(sender, command, 6f, .5f))
                    return true;
                announcedPlayers.Add(sender);
                pendingAnnounce.Remove(sender);
                QueueCreateSyncFor(sender, fields[3]);
            }
            else if (fields.Length == 11 && (fields[3].Length == 0 || fields[3] == local) && fields[8] == sender &&
                fields[10] == ObjectSceneKey() && IsLegacySpawnId(fields[7]) && !KnowsSpawnId(fields[7]) &&
                !objectTombstones.Contains(fields[7]) && SpendCommandBudget(sender, command, 96f, 40f))
            {
                NetwEventReceived(FormatWeaponPacket("create", fields.Skip(4).ToArray()));
            }
            return true;
        }

        private static void ResetObjectLifetime()
        {
            pendingCreates.Clear();
            npcBodies.Clear();
            vehicleClaimRequests.Clear();
            objectTombstones.Clear();
            objectTombstoneOrder.Clear();
            lifetimeScene = null;
            nextLifetimeTick = 0;
            announcedPlayers.Clear();
            pendingAnnounce.Clear();
            lastAnnounce.Clear();
            nextCreateRequest = 0;
            createRequestsLeft = CreateRequestBurst;
            if (gpInst == null) return;
            foreach (var obj in gpInst.createdObjects)
                if (obj && obj.TryGetComponent<NetworkedObject>(out var state) && !state.isMine &&
                    state.PublishedRoom != null && state.PublishedRoom != weaponRoom)
                    UnityEngine.Object.Destroy(obj);
        }

        private static void AnnounceToNewPlayers(string scene)
        {
            var members = NetworkSystem.Instance?.AllNetPlayers;
            if (members == null) return;
            float now = Time.unscaledTime;
            foreach (var member in members)
            {
                string id = member?.UserId;
                if (string.IsNullOrEmpty(id) || id == LocalNetworkId || announcedPlayers.Contains(id)) continue;
                if (!pendingAnnounce.TryGetValue(id, out float due)) { pendingAnnounce[id] = now + AnnounceGrace; continue; }
                if (now < due) continue;
                pendingAnnounce.Remove(id);
                announcedPlayers.Add(id);
                QueueCreateSyncFor(id, scene);
            }
            if (announcedPlayers.Count > 64)
            {
                announcedPlayers.RemoveWhere(id => FindRoomPlayer(id) == null);
                foreach (var stale in pendingAnnounce.Where(entry => FindRoomPlayer(entry.Key) == null)
                         .Select(entry => entry.Key).ToArray())
                    pendingAnnounce.Remove(stale);
            }
        }

        private static void QueueCreateSyncFor(string target, string scene)
        {
            float now = Time.unscaledTime;
            if (lastAnnounce.TryGetValue(target, out float sent) && now - sent < AnnounceCooldown) return;
            lastAnnounce[target] = now;
            if (lastAnnounce.Count > 64)
                foreach (var stale in lastAnnounce.Where(entry => now - entry.Value > 60f)
                         .Select(entry => entry.Key).ToArray())
                    lastAnnounce.Remove(stale);

            foreach (var obj in gpInst.createdObjects)
            {
                if (pendingCreates.Count >= 2048) break;
                if (obj && !IsBlobulatorObject(obj) && !IsLocalOnlyObject(obj) &&
                    obj.TryGetComponent<NetworkedObject>(out var owner) && owner.isMine && owner.LegacyPublished &&
                    owner.SceneKey == scene && owner.PublishedRoom == weaponRoom)
                    pendingCreates.Enqueue((obj, target, Time.unscaledTime + 25f));
            }
        }

        private static void UpdateObjectLifetime()
        {
            if (!server || weaponRoom == null || gpInst == null || string.IsNullOrEmpty(LocalNetworkId) ||
                Time.unscaledTime < nextLifetimeTick) return;
            nextLifetimeTick = Time.unscaledTime + .25f;
            string scene = ObjectSceneKey();
            if (lifetimeScene != scene)
            {
                lifetimeScene = scene;
                announcedPlayers.Clear();
                pendingAnnounce.Clear();
                lastAnnounce.Clear();
                createRequestsLeft = CreateRequestBurst;
                nextCreateRequest = 0f;
            }
            if (createRequestsLeft > 0 && Time.unscaledTime >= nextCreateRequest)
            {
                createRequestsLeft--;
                nextCreateRequest = Time.unscaledTime + CreateRequestInterval;
                server.SendMessage(FormatWeaponPacket("createrequest", weaponRoom, LocalNetworkId, scene));
            }
            AnnounceToNewPlayers(scene);

            foreach (var obj in gpInst.createdObjects)
            {
                if (!obj || !obj.TryGetComponent<NetworkedObject>(out var owner) || owner.isMine ||
                    string.IsNullOrEmpty(owner.PublishedRoom)) continue;
                string player = CurrentObjectOwner(obj, owner);
                if (owner.PublishedRoom != weaponRoom || (owner.SceneKey != null && owner.SceneKey != scene) ||
                    (!string.IsNullOrEmpty(player) && FindRoomPlayer(player) == null))
                    UnityEngine.Object.Destroy(obj);
            }

            for (int i = 0; i < 8 && pendingCreates.Count > 0; i++)
            {
                var request = pendingCreates.Dequeue();
                var obj = request.Object;
                if (Time.unscaledTime > request.Expires || !obj || FindRoomPlayer(request.Target) == null ||
                    !obj.TryGetComponent<NetworkedObject>(out var owner) || !owner.isMine ||
                    owner.PublishedRoom != weaponRoom || owner.SceneKey != scene ||
                    !SpawnedObjectAndIDs.TryGetValue(obj, out var id) || !IsLegacySpawnId(id)) continue;
                SendCreateSync(obj, owner, id, request.Target);
            }
        }
    }
}
