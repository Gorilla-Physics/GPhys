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
using UnityEngine;

namespace GPhys.Types
{
    internal sealed class VehicleHandCollisions
    {
        private static readonly HashSet<Collider> hands = new();
        private static readonly Dictionary<Collider, int> vehicles = new();
        private static readonly HashSet<(Collider Hand, Collider Vehicle)> applied = new();
        private readonly HashSet<Collider> colliders = new();
        private readonly List<Collider> found = new();

        internal static bool Contains(Collider collider) => collider && vehicles.ContainsKey(collider);

        internal static void AddHand(Collider hand)
        {
            if (!hand) return;
            hands.Add(hand);
            foreach (var vehicle in vehicles.Keys) Ignore(hand, vehicle, true);
        }

        internal static void RemoveHand(Collider hand)
        {
            if (ReferenceEquals(hand, null) || !hands.Remove(hand)) return;
            foreach (var vehicle in vehicles.Keys) Ignore(hand, vehicle, false);
        }

        internal void Refresh(Transform root)
        {
            root.GetComponentsInChildren(true, found);
            foreach (var collider in found)
            {
                if (colliders.Add(collider))
                {
                    vehicles.TryGetValue(collider, out int count);
                    vehicles[collider] = count + 1;
                }
                foreach (var hand in hands) Ignore(hand, collider, true);
            }
            colliders.RemoveWhere(RemoveMissing);
            found.Clear();
        }

        private bool RemoveMissing(Collider collider)
        {
            if (collider && found.Contains(collider)) return false;
            Remove(collider);
            return true;
        }

        internal void Clear()
        {
            foreach (var collider in colliders) Remove(collider);
            colliders.Clear();
        }

        private static void Remove(Collider collider)
        {
            int count = vehicles[collider];
            if (count > 1)
            {
                vehicles[collider] = count - 1;
                return;
            }

            vehicles.Remove(collider);
            foreach (var hand in hands) Ignore(hand, collider, false);
        }

        private static void Ignore(Collider hand, Collider vehicle, bool enabled)
        {
            if (!enabled && !applied.Remove((hand, vehicle))) return;
            if (hand == vehicle || !PlayerPropCarry.IsActiveCollider(hand) ||
                !PlayerPropCarry.IsActiveCollider(vehicle) || Physics.GetIgnoreCollision(hand, vehicle) == enabled) return;
            Physics.IgnoreCollision(hand, vehicle, enabled);
            if (enabled) applied.Add((hand, vehicle));
        }
    }
}
