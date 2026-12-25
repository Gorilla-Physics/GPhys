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

// fixture-only stand-ins for the game singletons Headcrab.cs leans on (convars, fire, achievements,
// possession, screen shake). just enough to let the real crab brain run in a bare editor.
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Achievements
{
    public class AchievementsManager
    {
        public static readonly AchievementsManager Instance = new AchievementsManager();
        public readonly List<string> Progress = new List<string>();
        public void AddProgress(string id) => Progress.Add(id);
    }
}

namespace GPhys.Types
{
    public static class HL2Props { public const float HU = .019f; }

    public static class GConsole
    {
        public sealed class ConVar
        {
            public string Name { get; }
            public string Value;
            public ConVar(string name, string value, string help = "") { Name = name; Value = value; }
            public float GetFloat() => float.Parse(Value, System.Globalization.CultureInfo.InvariantCulture);
            public int GetInt() => (int)GetFloat();
            public bool GetBool() => GetFloat() != 0;
        }
    }

    public class FlameManager
    {
        public static readonly HashSet<GameObject> Burning = new HashSet<GameObject>();
        public static bool IsEntityBurning(GameObject go) => go && Burning.Contains(go);
        public static void IgniteEntity(GameObject go, bool b) { if (go) Burning.Add(go); }
    }


    public static class GlobalEffects
    {
        public class ScreenEffects
        {
            public static ScreenEffects Instance;
            public void INTERN_SCREENSHAKE(Vector3 o, float a, float f, float d, float r, bool air) { }
        }
    }
}

namespace GPhys.Types.Objects
{
    public class ClassicScientist : GPhys.Abstracts.GNPC { }
    public class ClassicBarneyCalhoun : GPhys.Abstracts.GNPC { }
}
