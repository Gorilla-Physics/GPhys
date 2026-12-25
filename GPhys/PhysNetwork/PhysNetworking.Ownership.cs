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
using System.Linq;
using UnityEngine;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private static int replicaSpawnDepth;
        internal static bool IsSpawningReplica => replicaSpawnDepth > 0;

        internal static NetworkedObject SetObjectOwnership(GameObject obj, bool local)
        {
            var state = obj.GetComponent<NetworkedObject>() ?? obj.AddComponent<NetworkedObject>();
            state.isMine = local;
            return state;
        }

        internal static void RegisterSpawnedProp(GameObject obj, string prefab)
        {
            var state = SetObjectOwnership(obj, replicaSpawnDepth == 0);
            state.SpawnPrefab = prefab;
            if (state.isMine) EnsureSpawnId(obj);
        }

        internal static GameObject SpawnReplica(Func<GameObject> spawn)
        {
            replicaSpawnDepth++;
            try { return spawn(); }
            finally { replicaSpawnDepth--; }
        }

        internal static void RegisterRemoteObject(GameObject obj, string id)
        {
            SetObjectOwnership(obj, false);
            if (!string.IsNullOrEmpty(id)) SpawnedObjectAndIDs[obj] = id;
        }

        internal static bool KnowsSpawnId(string id) => !string.IsNullOrEmpty(id) &&
            SpawnedObjectAndIDs.Any(entry => entry.Key && entry.Value == id);

        internal static bool IsLocalOnlyObject(GameObject obj) => obj && obj.GetComponent<LocalOnlyObject>();

        internal static void MarkLocalOnly(GameObject obj)
        {
            if (obj && !obj.GetComponent<LocalOnlyObject>()) obj.AddComponent<LocalOnlyObject>();
        }

        internal static bool TryPrepareLegacySpawn(GameObject obj, ref NetworkedObject state, out string id)
        {
            id = null;
            if (IsBlobulatorObject(obj) || IsLocalOnlyObject(obj)) return false;
            if (state && (!state.isMine || state.LegacyPublished)) return false;
            state = state ? state : SetObjectOwnership(obj, true);
            id = EnsureSpawnId(obj);
            return true;
        }

        internal static string EnsureSpawnId(GameObject obj)
        {
            if (!SpawnedObjectAndIDs.TryGetValue(obj, out var id) || string.IsNullOrEmpty(id))
                SpawnedObjectAndIDs[obj] = id = $"created_obj_{Guid.NewGuid():N}";
            return id;
        }
    }
}
