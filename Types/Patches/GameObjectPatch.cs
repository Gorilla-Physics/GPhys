using HarmonyLib;
using UnityEngine;

namespace GPhys.Types.Patches
{
    [HarmonyPatch(typeof(GameObject))]
    [HarmonyPatch("CreatePrimitive", MethodType.Normal)]
    internal class GameObjectPatch
    {
        private static void Postfix(GameObject __result)
        {
            __result.GetComponent<Renderer>().material = Plugin.Instance.ErrorMaterial;
        }
    }
}
