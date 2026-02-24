// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using UnityEngine;
using UnityEngine.Pool;
using GPhys.Abstracts;

namespace GPhys.Types
{
    public class PooledNPCSpawns : Singleton<PooledNPCSpawns>
    {
        private readonly Dictionary<string, Func<Vector3, Quaternion, object[], GNPC>> npcFactories = new();

        public class PooledNPCSpawn
        {
            public class PooledNPCGroup
            {
                public List<string> PossibleNPCNames = new();
            }
            public string Name;
            public List<PooledNPCGroup> NPCGroups = new();
        }

        public List<PooledNPCSpawn> Spawns = new();

        public void RegisterGNPC(string name, Func<Vector3, Quaternion, object[], GNPC> factory)
        {
            if (npcFactories.ContainsKey(name))
                return;

            npcFactories[name] = factory;
        }

        public void AddSpawn(string name, List<List<string>> npcGroups)
        {
            var spawn = new PooledNPCSpawn { Name = name };
            foreach (var group in npcGroups)
            {
                var npcGroup = new PooledNPCSpawn.PooledNPCGroup();
                npcGroup.PossibleNPCNames.AddRange(group);
                spawn.NPCGroups.Add(npcGroup);
            }
            Spawns.Add(spawn);
        }

        public void RemoveSpawn(string name) => Spawns.RemoveAll(s => s.Name == name);

        public void Spawn(string name, Vector3 position, Quaternion rotation, params object[] args)
        {
            var spawn = Spawns.Find(s => s.Name == name);
            if (spawn == null) return;

            foreach (var group in spawn.NPCGroups)
            {
                if (group.PossibleNPCNames.Count == 0) continue;
                var npcName = group.PossibleNPCNames[UnityEngine.Random.Range(0, group.PossibleNPCNames.Count)];
                if (npcFactories.TryGetValue(npcName, out var factory))
                {
                    var npc = factory(position, rotation, args);
                }
                else
                {
                    Debug.LogWarning($"No GNPC factory registered for '{npcName}'");
                }
            }
        }

        public void ReleaseGNPC(GNPC npc)
        {
            if (npc != null)
                GameObject.Destroy(npc.gameObject);
        }
    }
}
