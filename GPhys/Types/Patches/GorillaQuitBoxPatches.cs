using System;

namespace GPhys.Types.Patches
{
    public class GorillaQuitBoxPatches
    {
        [HarmonyLib.HarmonyPatch(typeof(GorillaQuitBox), "OnBoxTriggered")]
        public class ReplaceQuitWithKill
        {
            public static bool Prefix()
            {
                try
                {
                    DeathMGR.KillPlayer();
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogError($"GorillaQuitBoxPatches: Exception in Prefix: {ex}");
                }
                return false;
            }
        }
    }
}