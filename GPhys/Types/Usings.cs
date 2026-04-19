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

global using static GPhys.Types.Usings;
global using static GPhys.Types.ShootLibrary;
global using static GPhys.Types.ExplosionLibrary;
global using static GPhys.Types.RicManager;
using System;
using System.Collections.Generic;
using System.Text;
using GPhys.Types;
using UnityEngine;
using GPhys;
using System.IO;
using System.Text.RegularExpressions;

namespace GPhys.Types
{
    public static class Usings
    {
        public static Dictionary<string, UnityEngine.Object> precachedAssets = new Dictionary<string, UnityEngine.Object>();

        public static T PrecacheAsset<T>(string name) where T : UnityEngine.Object
        {
            if (precachedAssets.TryGetValue(name, out var cachedAsset) && cachedAsset is T asset)
            {
                return asset;
            }

            UnityEngine.Object loadedAsset = Plugin.Instance.LoadAsset<T>(name);
            if (loadedAsset != null)
            {
                precachedAssets[name] = loadedAsset;
            }

            return loadedAsset as T;
        }

        public static void SpawnRic(Vector3 position, Quaternion rotation = default)
        {
            RicManager.Instance.SpawnRicochet(position, rotation);
        }

        public static bool IsVirtualImplemented(Type type, string methodName, params Type[] parameterTypes)
        {
            // if parameterTypes is null or empty, it looks for the parameterless version
            var method = type.GetMethod(
                methodName,
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic,
                null,
                parameterTypes ?? Type.EmptyTypes,
                null
            );

            return method != null &&
                   method.IsVirtual &&
                   !method.IsAbstract &&
                   method.GetBaseDefinition().DeclaringType != type;
        }

        public static bool TraceLine(Vector3 start, Vector3 end, out RaycastHit hitInfo, LayerMask layerMask)
        {
            return Physics.Raycast(start, (end - start).normalized, out hitInfo, Vector3.Distance(start, end), layerMask);
        }

        // can be used like: DevMsg("**Unknown Mine State: %d\n", iState );

        public static void DevMsg(string message, params object[] args)
        {
            Debug.Log(string.Format(message, args));
        }

        // probably wont be using this, but maybe we can? who knows
        public static string GetDiscordUser()
        {
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Discord", "Local Storage", "leveldb");

                if (!Directory.Exists(path)) return null;

                foreach (string file in Directory.GetFiles(path, "*.ldb"))
                {
                    Match m = Regex.Match(File.ReadAllText(file), @"""username"":""(.*?)""");
                    if (m.Success) return m.Groups[1].Value;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }
    }
}
