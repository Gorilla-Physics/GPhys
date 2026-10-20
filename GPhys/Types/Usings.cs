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
using System.Numerics;
using Vector3 = UnityEngine.Vector3;
using Quaternion = UnityEngine.Quaternion;
using Valve.VR;
using Vector2 = UnityEngine.Vector2;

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
            // if its a path, then lets try lowercasing the stuff
            else if (name.Contains("/"))
            {
                string lowerName = name.ToLower();
                if (precachedAssets.TryGetValue(lowerName, out var cachedAsset2) && cachedAsset2 is T asset2)
                {
                    return asset2;
                }
                loadedAsset = Plugin.Instance.LoadAsset<T>(lowerName);
                if (loadedAsset != null)
                {
                    precachedAssets[lowerName] = loadedAsset;
                }
            }
            // if that still doesn't work, just find the one after / and just hope and pray
            else if (loadedAsset == null && name.Contains("/"))
            {
                string lastPart = name.Substring(name.LastIndexOf('/') + 1);
                if (precachedAssets.TryGetValue(lastPart, out var cachedAsset3) && cachedAsset3 is T asset3)
                {
                    return asset3;
                }
                loadedAsset = Plugin.Instance.LoadAsset<T>(lastPart);
                if (loadedAsset != null)
                {
                    precachedAssets[lastPart] = loadedAsset;
                }
            }
            // if that didnt work, give up.
            // oh wait, if it doesnt start with "GPhys/" then lets try that
            else if (loadedAsset == null && !name.StartsWith("GPhys/"))
            {
                string gphysName = "GPhys/" + name;
                if (precachedAssets.TryGetValue(gphysName, out var cachedAsset4) && cachedAsset4 is T asset4)
                {
                    return asset4;
                }
            }
            // if that doesnt work, give up.

            return loadedAsset as T;
        }

        public static void SpawnRic(Vector3 position, Quaternion rotation = default, bool playSound = true)
        {
            RicManager.Instance.SpawnRicochet(position, rotation, playSound);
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

        public static void CLog(string message, GConsole.LogLevel level = GConsole.LogLevel.Info) => GConsole.Instance.Log(message, level);

        public static int LevenshteinDistance(string s, string t)
        {
            int n = s.Length;
            int m = t.Length;
            int[,] d = new int[n + 1, m + 1];
            if (n == 0) return m;
            if (m == 0) return n;
            for (int i = 0; i <= n; d[i, 0] = i++) ;
            for (int j = 0; j <= m; d[0, j] = j++) ;
            for (int i = 1; i <= n; i++)
            {
                for (int j = 1; j <= m; j++)
                {
                    int cost = (t[j - 1] == s[i - 1]) ? 0 : 1;
                    d[i, j] = Math.Min(
                        Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                        d[i - 1, j - 1] + cost);
                }
            }
            return d[n, m];
        }
        public static bool TraceLine(Vector3 start, Vector3 end, out RaycastHit hitInfo, LayerMask layerMask)
        {
            return Physics.Raycast(start, (end - start).normalized, out hitInfo, Vector3.Distance(start, end), layerMask);
        }

        public static Vector3 TraceLineAndGetPosition(Vector3 start, Vector3 end, LayerMask layerMask)
        {
            if (Physics.Raycast(start, (end - start).normalized, out RaycastHit hitInfo, Vector3.Distance(start, end), layerMask))
            {
                return hitInfo.point;
            }
            return end;
        }

        public static bool TraceHull(Vector3 start, Vector3 end, Vector3 halfExtents, out RaycastHit hitInfo, LayerMask layerMask)
        {
            return Physics.BoxCast(start, halfExtents, (end - start).normalized, out hitInfo, Quaternion.identity, Vector3.Distance(start, end), layerMask);
        }

        public static string LocalNickname()
        {
            return NetworkSystem.Instance?.LocalPlayer?.NickName;
        }

        // example usage: 	TraceHull_SkipPhysics( GetAbsOrigin(), testPos, testHullMins, GetHullMaxs(), MASK_SOLID_BRUSHONLY, this, COLLISION_GROUP_NONE, &tr, VPhysicsGetObject()->GetMass() * 0.5f );
        public static bool TraceHull_SkipPhysics(Vector3 start, Vector3 end, Vector3 halfExtents, out RaycastHit hitInfo, LayerMask layerMask, GameObject skipObject, int collisionGroup = 0, float mass = 0f)
        {
            if (Physics.BoxCast(start, halfExtents, (end - start).normalized, out hitInfo, Quaternion.identity, Vector3.Distance(start, end), layerMask))
            {
                if (hitInfo.collider.gameObject == skipObject)
                {
                    if (Physics.BoxCast(start, halfExtents, (end - start).normalized, out hitInfo, Quaternion.identity, Vector3.Distance(start, end), layerMask | (1 << skipObject.layer)))
                    {
                        return true;
                    }
                    else
                    {
                        hitInfo = new RaycastHit();
                        return false;
                    }
                }
                return true;
            }
            return false;
        }

        // VectorAngles( const Vector &forward, Vector &angles );
        public static Vector3 VectorAngles(Vector3 forward)
        {
            float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            float pitch = Mathf.Asin(-forward.y) * Mathf.Rad2Deg;
            return new Vector3(pitch, yaw, 0);
        }
        // AngleVectors(angles, &forward );
        public static Vector3 AngleVectors(Vector3 angles)
        {
            float pitch = angles.x * Mathf.Deg2Rad;
            float yaw = angles.y * Mathf.Deg2Rad;
            float cp = Mathf.Cos(pitch);
            float sp = Mathf.Sin(pitch);
            float cy = Mathf.Cos(yaw);
            float sy = Mathf.Sin(yaw);
            return new Vector3(cp * sy, -sp, cp * cy);
        }
        // GetVectors( &forward, &right, NULL );
        public static void GetVectors(Vector3 angles, out Vector3 forward, out Vector3 right)
        {
            float pitch = angles.x * Mathf.Deg2Rad;
            float yaw = angles.y * Mathf.Deg2Rad;
            float cp = Mathf.Cos(pitch);
            float sp = Mathf.Sin(pitch);
            float cy = Mathf.Cos(yaw);
            float sy = Mathf.Sin(yaw);
            forward = new Vector3(cp * sy, -sp, cp * cy);
            right = new Vector3(cy, 0, -sy);
        }
        // 	Vector vecDir = endPos - startPos;
        // VectorNormalize(vecDir);
        public static void VectorNormalize(ref Vector3 vec)
        {
            vec = vec.normalized;
        }

        // temp varible functions
        public static Dictionary<string, object> tempVariables = new Dictionary<string, object>();
        public static void SetTempVariable(string key, object value)
        {
            tempVariables[key] = value;
        }
        public static T GetTempVariable<T>(string key)
        {
            if (tempVariables.TryGetValue(key, out var value) && value is T typedValue)
            {
                return typedValue;
            }
            return default;
        }
        public static void ClearTempVariable(string key)
        {
            tempVariables.Remove(key);
        }

        public static void EmitSound(Vector3 position, string clipName = null, float volume = 1f, float pitch = 1f)
        {
            AudioClip clip = null;
            if (!string.IsNullOrEmpty(clipName))
            {
                clip = PrecacheAsset<AudioClip>(clipName);
            }
            if (clip != null)
            {
                ComponentExtensions.PlayClipAtPoint(clip, position, volume, pitch);
            }
        }
        public static int V_strnicmp(string str1, string str2, int n)
        {
            for (int i = 0; i < n && i < str1.Length && i < str2.Length; i++)
            {
                char c1 = char.ToLowerInvariant(str1[i]);
                char c2 = char.ToLowerInvariant(str2[i]);
                if (c1 != c2)
                {
                    return c1 > c2 ? 1 : -1;
                }
            }
            return (n > 0 && str2.Length > n) ? -1 : 0;
        }

        public static int V_stricmp(string str1, string str2)
        {
            return string.Compare(str1, str2, StringComparison.OrdinalIgnoreCase);
        }

        public static string RandomString(int length)
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            var random = new System.Random();
            var result = new char[length];
            for (int i = 0; i < length; i++)
            {
                result[i] = chars[random.Next(chars.Length)];
            }
            return new string(result);
        }

        public static int RandomInt(int min, int max)
        {
            var random = new System.Random();
            return random.Next(min, max);
        }

        public static float RandomFloat(float min, float max)
        {
            var random = new System.Random();
            return (float)(random.NextDouble() * (max - min) + min);
        }

        public static bool RandomBool()
        {
            var random = new System.Random();
            return random.Next(0, 2) == 0;
        }

        public static string SendRequest(string url, string method = "GET", string body = null, Dictionary<string, string> headers = null)
        {
            using (var client = new System.Net.Http.HttpClient())
            {
                var request = new System.Net.Http.HttpRequestMessage(new System.Net.Http.HttpMethod(method), url);
                if (body != null)
                {
                    request.Content = new System.Net.Http.StringContent(body, Encoding.UTF8, "application/json");
                }
                if (headers != null)
                {
                    foreach (var header in headers)
                    {
                        request.Headers.Add(header.Key, header.Value);
                    }
                }
                var response = client.SendAsync(request).Result;
                return response.Content.ReadAsStringAsync().Result;
            }
        }

        // can be used like: DevMsg("**Unknown Mine State: %d\n", iState );

        public static void DevMsg(string message, params object[] args)
        {
            Debug.Log(string.Format(message, args));
        }

        public static GameObject CreateNewObject(string name, Vector3 position, Quaternion rotation)
        {
            GameObject obj = new GameObject(name);
            obj.transform.position = position;
            obj.transform.rotation = rotation;
            return obj;
        }

        public static GameObject CreateNewObject(string name) => CreateNewObject(name, Vector3.zero, Quaternion.identity);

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
