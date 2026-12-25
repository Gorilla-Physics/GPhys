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
using GPhys.Types;
using UnityEngine;

namespace GPhys
{
    public partial class Plugin
    {
        public class CustomSpawnable
        {
            public string name;
            public Func<Vector3, Quaternion, GameObject> spawnFunction;
            public Texture2D icon;
            public CustomSpawnable(string name, Func<Vector3, Quaternion, GameObject> spawnFunction)
            {
                this.name = name;
                this.spawnFunction = spawnFunction;
            }
            public CustomSpawnable(string name, Func<Vector3, Quaternion, GameObject> spawnFunction, Texture2D icon)
            {
                this.name = name;
                this.spawnFunction = spawnFunction;
                this.icon = icon;
            }
        }

        public Dictionary<string, CustomSpawnable> customSpawnables =
            new Dictionary<string, CustomSpawnable>();

        public void RegisterCustomSpawnable(
            string name,
            Func<Vector3, Quaternion, GameObject> spawnFunction, Texture2D texture = null
        )
        {
            if (string.IsNullOrEmpty(name) || spawnFunction == null)
            {
                Log.Error("Invalid spawnable registration");
                return;
            }

            customSpawnables[name] = new CustomSpawnable(name, spawnFunction, texture);
            SpawnMenu.RefreshCustomSpawnables();
            Log.Info($"Registered custom spawnable: {name}");
        }

        public void RegisterCustomSpawnable(
            string name,
            Func<Vector3, Quaternion, GameObject> spawnFunction
        )
        {
            if (string.IsNullOrEmpty(name) || spawnFunction == null)
            {
                Log.Error("Invalid spawnable registration");
                return;
            }

            customSpawnables[name] = new CustomSpawnable(name, spawnFunction);
            SpawnMenu.RefreshCustomSpawnables();
            Log.Info($"Registered custom spawnable: {name}");
        }

        public void UnregisterCustomSpawnable(string name)
        {
            if (customSpawnables.Remove(name)) SpawnMenu.RefreshCustomSpawnables();
        }

        public GameObject SpawnCustomObject(string name, Vector3 position, Quaternion rotation)
        {
            if (customSpawnables.TryGetValue(name, out var spawnFunction))
            {
                GameObject obj = spawnFunction.spawnFunction(position, rotation);
                if (obj != null)
                {
                    if (!createdObjects.Contains(obj)) createdObjects.Add(obj);
                    return obj;
                }
            }
            Log.Error($"Custom spawnable '{name}' not found");
            return null;
        }

    }
}