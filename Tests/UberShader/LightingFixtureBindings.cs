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
using System.Runtime.CompilerServices;
using UnityEngine;

public enum TimeSettings { Normal, Static }

public sealed class BetterDayNightManager : MonoBehaviour
{
    public enum WeatherType { Clear, Raining }
    public static BetterDayNightManager instance;
    public string[] dayNightLightmapNames = { "night", "dawn", "morning", "day", "noon" };
    public float[] timeOfDayRange = { 1f, 1f, 1f, 1f, 1f };
    public WeatherType[] weatherCycle = { WeatherType.Clear };
    public int currentWeatherIndex, currentTimeIndex;
    public TimeSettings currentSetting;
    private double currentTime;

    [MethodImpl(MethodImplOptions.NoInlining)]
    public void UpdateTimeOfDay(bool force) => currentTimeIndex = (int)(currentTime / 3600f);

    public void ClearTimeOfDay(bool force) => currentSetting = TimeSettings.Normal;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void ChangeMaps(int from, int to) => currentTimeIndex = from;
}

namespace GPhys.Types
{
    public sealed class GConsole
    {
        public sealed class ConVar
        {
            public string Value { get; private set; }
            private readonly string defaultValue;
            internal event Action ValueChanged;

            public ConVar(string name, string initialValue, string description) => Value = defaultValue = initialValue;

            public int GetInt() => int.TryParse(Value, out int value) ? value : 0;
            public void SetValue(string value)
            {
                if (Value == value) return;
                Value = value;
                ValueChanged?.Invoke();
            }
            public void Reset() => SetValue(defaultValue);
        }
    }

    public static class HEVFlashlight { internal static bool UseSpotLight { get; set; } }
}

namespace GPhys.Types.Maps
{
    internal static class MapManager { internal static bool IsInAMap() => false; }
}

namespace BepInEx
{
    public static class Paths
    {
        public static string ConfigPath => System.IO.Path.GetTempPath();
    }
}
