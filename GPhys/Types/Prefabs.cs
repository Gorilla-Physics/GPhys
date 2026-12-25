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

namespace GPhys
{
    public static class Prefabs
    {
        private static readonly Dictionary<string, GameObject> shelf = new(256);

        public static GameObject Get(string name)
        {
            if (shelf.TryGetValue(name, out var prefab)) return prefab;
            var bundle = Plugin.Instance ? Plugin.Instance.AssetBundle : null;
            if (!bundle) return null;
            prefab = bundle.LoadAsset<GameObject>(name);
            if (!prefab) Log.Warn($"prefab '{name}' isnt in the bundle, did someone rename it again");
            shelf[name] = prefab;
            return prefab;
        }

        public static void Preload(params string[] names)
        {
            foreach (var name in names) Get(name);
        }

        public static void Forget() => shelf.Clear();
    }
}
