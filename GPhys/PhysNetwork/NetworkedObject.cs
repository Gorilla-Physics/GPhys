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

using UnityEngine;

namespace GPhys.PhysNetwork
{
    public class NetworkedObject : MonoBehaviour
    {
        public bool isMine;
        internal string OwnerId;
        internal bool MonsterMatchObject;
        internal string SpawnPrefab;
        internal bool LegacyPublished;

        internal string PublishedRoom, SceneKey;
        internal bool Gibbed, HasIdUpdates;

        private void OnDestroy()
        {
            PhysNetworking.ObjectDestroyed(this);
            PhysNetworking.SpawnedObjectAndIDs.Remove(gameObject);
        }
    }

    public sealed class LocalOnlyObject : MonoBehaviour
    {
    }
}
