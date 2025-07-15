using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace GPhys.Types.Objects
{
    public static class MapEffects
    {
        public static void SetTime(double time)
        {
            var instance = BetterDayNightManager.instance;

            Traverse.Create(instance).Field("currentTime").SetValue(time);
            instance.currentSetting = TimeSettings.Static;
        }
    }
}
