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
using System.Reflection;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace GPhys.Types
{
    public static class GPhysReplacerBundleSystem
    {
        public static async Task ApplyReplacementsAsync(string grbPath)
        {
            var bundleRequest = AssetBundle.LoadFromFileAsync(grbPath);
            await AwaitAsyncOperation(bundleRequest);
            var bundle = bundleRequest.assetBundle;
            if (bundle == null)
            {
                Debug.LogError($"[GPhysReplacerBundleSystem] Failed to load AssetBundle from {grbPath}");
                return;
            }

            var pluginType = typeof(GPhys.Plugin);
            var pluginInstance = GPhys.Plugin.Instance;
            if (pluginInstance == null)
            {
                Debug.LogError("[GPhysReplacerBundleSystem] GPhys.Plugin.Instance is null. Cannot apply replacements.");
                bundle.Unload(false);
                return;
            }

            var assetNames = bundle.GetAllAssetNames()
                                   .Select(n => System.IO.Path.GetFileNameWithoutExtension(n))
                                   .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var tasks = new List<Task>();

            foreach (var field in pluginType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                tasks.Add(ReplaceMemberAsync(pluginInstance, field, field.FieldType, field.Name, assetNames, bundle, isField: true));
            }

            foreach (var prop in pluginType.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (!prop.CanWrite) continue;
                tasks.Add(ReplaceMemberAsync(pluginInstance, prop, prop.PropertyType, prop.Name, assetNames, bundle, isField: false));
            }

            await Task.WhenAll(tasks);

            bundle.Unload(false);
        }

        private static async Task ReplaceMemberAsync(object instance, MemberInfo member, Type type, string name,
                                          HashSet<string> assetNames, AssetBundle bundle, bool isField)
        {
            if (type == typeof(GameObject) || type == typeof(AudioClip))
            {
                if (assetNames.Contains(name))
                {
                    var req = bundle.LoadAssetAsync(name, type);
                    await AwaitAsyncOperation(req);
                    var asset = req.asset;
                    if (asset != null)
                    {
                        if (isField)
                            ((FieldInfo)member).SetValue(instance, asset);
                        else
                            ((PropertyInfo)member).SetValue(instance, asset);
                        Debug.Log($"[GPhysReplacerBundleSystem] Replaced {member.MemberType} '{name}' with asset '{name}'");
                    }
                }
            }
            else if (type.IsArray && (type.GetElementType() == typeof(GameObject) || type.GetElementType() == typeof(AudioClip)))
            {
                var elementType = type.GetElementType();
                var matchingAssetNames = bundle
                    .GetAllAssetNames()
                    .Where(n => System.IO.Path.GetFileNameWithoutExtension(n).StartsWith(name, StringComparison.OrdinalIgnoreCase))
                    .ToArray();

                if (matchingAssetNames.Length > 0)
                {
                    var loadTasks = matchingAssetNames
                        .Select(assetName => LoadAssetAsync(bundle, assetName, elementType))
                        .ToArray();

                    var loadedAssets = await Task.WhenAll(loadTasks);
                    var filteredAssets = loadedAssets.Where(a => a != null).ToArray();

                    if (filteredAssets.Length > 0)
                    {
                        var arr = Array.CreateInstance(elementType, filteredAssets.Length);
                        for (int i = 0; i < filteredAssets.Length; i++)
                            arr.SetValue(filteredAssets[i], i);

                        if (isField)
                            ((FieldInfo)member).SetValue(instance, arr);
                        else
                            ((PropertyInfo)member).SetValue(instance, arr);

                        Debug.Log($"[GPhysReplacerBundleSystem] Replaced {member.MemberType} '{name}' with {filteredAssets.Length} assets");
                    }
                }
            }
        }

        private static async Task<object> LoadAssetAsync(AssetBundle bundle, string assetName, Type type)
        {
            var req = bundle.LoadAssetAsync(assetName, type);
            await AwaitAsyncOperation(req);
            return req.asset;
        }

        private static Task AwaitAsyncOperation(AsyncOperation op)
        {
            var tcs = new TaskCompletionSource<object>();
            op.completed += _ => tcs.SetResult(null);
            if (op.isDone) tcs.TrySetResult(null);
            return tcs.Task;
        }
    }
}
