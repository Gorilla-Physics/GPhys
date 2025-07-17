using HarmonyLib;
using System;
using UnityEngine;

namespace GPhys.Types.Patches
{
    [HarmonyPatch]
    public class BundleLoadPatch
    {
        [HarmonyPatch(typeof(AssetBundle), "LoadAsset", new Type[] { typeof(string) })]
        [HarmonyPatch(MethodType.Normal)]        
        static bool Prefix<T>(AssetBundle __instance, string name, ref T __result) where T : UnityEngine.Object
        {
            if (typeof(T) != typeof(GameObject))
                return true;

            var asset = __instance.LoadAsset<T>(name);

            if (asset == null)
            {
                __result = Plugin.Instance.ErrorPrefab as T;
                return false;
            }

            return true;
        }
    }
}