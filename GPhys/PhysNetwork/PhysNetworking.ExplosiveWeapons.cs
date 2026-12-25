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
using GPhys.Types.Networking;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        internal readonly struct ExplosiveLaunch
        {
            internal readonly Vector3 Origin, Velocity;
            internal readonly int Seed, Slot;
            internal readonly string Room;

            internal ExplosiveLaunch(Vector3 origin, Vector3 velocity, int seed = 0, int slot = -1, string room = null)
            {
                (Origin, Velocity, Seed, Slot, Room) = (origin, velocity, seed, slot, room);
            }
        }

        private sealed class ExplosiveReplica
        {
            internal GameObject Object;
            internal Action<Vector3> Detonate, Aim;
            internal float Expires;
        }

        private static readonly Dictionary<(string Sender, int Seed), ExplosiveReplica> explosiveReplicas = new();
        private static readonly Dictionary<(string Sender, int Seed), (Vector3 Position, float Expires)> pendingDetonations = new();
        private static readonly Dictionary<(string Sender, int Seed), float> completedExplosions = new();
        private static int nextExplosiveSeed;

        internal static ExplosiveLaunch AnnounceExplosiveLaunch(GPhysHoldable weapon, string action, Vector3 origin, Vector3 velocity)
        {
            if (!server) return new ExplosiveLaunch(origin, velocity);
            RefreshWeaponRoom();
            int slot = GetWeaponSlot(weapon);
            if (weaponRoom == null || slot < 0 || string.IsNullOrEmpty(LocalNetworkId) || !server)
                return new ExplosiveLaunch(origin, velocity);
            int seed = nextExplosiveSeed = nextExplosiveSeed == int.MaxValue ? 1 : nextExplosiveSeed + 1;
            SendWeaponAction(weapon, action, $"{WeaponNetworkMessage.FormatVector(origin)};{WeaponNetworkMessage.FormatVector(velocity)};{WeaponNetworkMessage.FormatSlot(seed)}");
            return new ExplosiveLaunch(origin, velocity, seed, slot, weaponRoom);
        }

        internal static void PublishExplosiveEvent(ExplosiveLaunch launch, string action, Vector3 point, bool snapshot = false)
        {
            if (!server || launch.Seed <= 0 || launch.Room != weaponRoom ||
                NetworkSystem.Instance?.RoomName != launch.Room || string.IsNullOrEmpty(LocalNetworkId)) return;
            string packet = FormatWeaponPacket(WeaponNetworkMessage.Action, WeaponNetworkMessage.FormatSlot(launch.Slot),
                action, LocalNetworkId, $"{WeaponNetworkMessage.FormatSlot(launch.Seed)};{WeaponNetworkMessage.FormatVector(point)}");
            if (snapshot) server.TrySendSnapshot(packet);
            else server.SendMessage(packet);
        }

        private static bool ReadExplosiveLaunch(WeaponNetworkMessage message, out ExplosiveLaunch launch)
        {
            launch = default;
            if (string.IsNullOrEmpty(message.ActionPayload)) return true;
            var fields = message.ActionPayload.Split(';');
            if (fields.Length != 7 || !ReadProjectileVector(fields, 0, out var origin) ||
                !ReadProjectileVector(fields, 3, out var velocity) || velocity.sqrMagnitude is < .001f or > 10000f ||
                !int.TryParse(fields[6], out int seed) || seed <= 0) return false;
            var key = (message.Sender, seed);
            if (explosiveReplicas.ContainsKey(key) || completedExplosions.ContainsKey(key)) return false;
            launch = new ExplosiveLaunch(origin, velocity, seed);
            return true;
        }

        internal static void TrackExplosiveReplica(string sender, ExplosiveLaunch launch, GameObject obj,
            Action<Vector3> detonate, Action<Vector3> aim = null)
        {
            if (launch.Seed <= 0) return;
            var key = (sender, launch.Seed);
            if (explosiveReplicas.Count >= 256)
            {
                DestroyReplica(obj);
                return;
            }
            var flight = new ExplosiveReplica { Object = obj, Detonate = detonate, Aim = aim, Expires = Time.unscaledTime + 35f };
            explosiveReplicas[key] = flight;
            if (pendingDetonations.Remove(key, out var pending) && pending.Expires > Time.unscaledTime)
                FinishExplosiveReplica(key, flight, pending.Position);
        }

        private static void FinishExplosiveReplica((string Sender, int Seed) key, ExplosiveReplica flight, Vector3 position)
        {
            explosiveReplicas.Remove(key);
            if (completedExplosions.Count < 512) completedExplosions[key] = Time.unscaledTime + 35f;
            if (flight.Object) flight.Detonate(position);
        }

        private static void ReplayExplosiveEvent(WeaponNetworkMessage message)
        {
            var fields = (message.ActionPayload ?? "").Split(';');
            if (fields.Length != 4 || !int.TryParse(fields[0], out int seed) || seed <= 0 ||
                !ReadProjectileVector(fields, 1, out var point)) return;
            var key = (message.Sender, seed);
            if (completedExplosions.ContainsKey(key)) return;
            bool detonate = message.ActionName == "detonate";
            if (!SpendCommandBudget(message.Sender, message.ActionName, detonate ? 8f : 24f, detonate ? 4f : 20f)) return;
            if (explosiveReplicas.TryGetValue(key, out var flight))
            {
                if (detonate) FinishExplosiveReplica(key, flight, point);
                else if (flight.Object) flight.Aim?.Invoke(point);
            }
            else if (detonate && pendingDetonations.Count < 192)
                pendingDetonations.TryAdd(key, (point, Time.unscaledTime + 4f));
        }

        private static bool ReadProjectileVector(string[] fields, int offset, out Vector3 point)
        {
            point = default;
            if (offset < 0 || fields.Length - offset < 3 || !TryParseNetworkFloat(fields[offset], out float x) || !TryParseNetworkFloat(fields[offset + 1], out float y) ||
                !TryParseNetworkFloat(fields[offset + 2], out float z)) return false;
            point = new Vector3(x, y, z);
            return point.sqrMagnitude < 1000000000f;
        }

        private static void CleanupExplosiveReplicas(bool reset = false)
        {
            float now = Time.unscaledTime;
            foreach (var item in explosiveReplicas.Where(entry => reset || !entry.Value.Object || entry.Value.Expires <= now).ToArray())
            {
                explosiveReplicas.Remove(item.Key);
                DestroyReplica(item.Value.Object);
            }
            foreach (var key in pendingDetonations.Where(entry => reset || entry.Value.Expires <= now).Select(entry => entry.Key).ToArray())
                pendingDetonations.Remove(key);
            foreach (var key in completedExplosions.Where(entry => reset || entry.Value <= now).Select(entry => entry.Key).ToArray())
                completedExplosions.Remove(key);
        }

        private static void DestroyReplica(GameObject obj)
        {
            if (obj) UnityEngine.Object.Destroy(obj);
        }
    }
}
