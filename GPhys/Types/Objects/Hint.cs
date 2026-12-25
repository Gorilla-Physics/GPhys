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
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Hint : MonoBehaviour
    {
        public enum Hint_e : int
        {
            #region Built Into Source, Ported To GPhys
            HINT_ANY = -1,
            HINT_NONE = 0,
            HINT_NOT_USED_WORLD_DOOR,
            HINT_WORLD_WINDOW,
            HINT_NOT_USED_WORLD_BUTTON,
            HINT_NOT_USED_WORLD_MACHINERY,
            HINT_NOT_USED_WORLD_LEDGE,
            HINT_NOT_USED_WORLD_LIGHT_SOURCE,
            HINT_NOT_USED_WORLD_HEAT_SOURCE,
            HINT_NOT_USED_WORLD_BLINKING_LIGHT,
            HINT_NOT_USED_WORLD_BRIGHT_COLORS,
            HINT_NOT_USED_WORLD_HUMAN_BLOOD,
            HINT_NOT_USED_WORLD_ALIEN_BLOOD,

            HINT_WORLD_WORK_POSITION,
            HINT_WORLD_VISUALLY_INTERESTING,
            HINT_WORLD_VISUALLY_INTERESTING_DONT_AIM,
            HINT_WORLD_INHIBIT_COMBINE_MINES,
            HINT_WORLD_VISUALLY_INTERESTING_STEALTH,

            HINT_TACTICAL_COVER_MED = 100,
            HINT_TACTICAL_COVER_LOW,
            HINT_TACTICAL_SPAWN,
            HINT_TACTICAL_PINCH,                // way in or out of an arena
            HINT_NOT_USED_TACTICAL_GUARD,
            HINT_TACTICAL_ENEMY_DISADVANTAGED,  // bad spot for the enemy to be stood in
            HINT_NOT_USED_HEALTH_KIT,

            HINT_NOT_USED_URBAN_STREETCORNER = 200,
            HINT_NOT_USED_URBAN_STREETLAMP,
            HINT_NOT_USED_URBAN_DARK_SPOT,
            HINT_NOT_USED_URBAN_POSTER,
            HINT_NOT_USED_URBAN_SHELTER,

            HINT_NOT_USED_ASSASSIN_SECLUDED = 300,
            HINT_NOT_USED_ASSASSIN_RAFTERS,
            HINT_NOT_USED_ASSASSIN_GROUND,
            HINT_NOT_USED_ASSASSIN_MONKEYBARS,

            HINT_ANTLION_BURROW_POINT = 400,
            HINT_ANTLION_THUMPER_FLEE_POINT,

            HINT_HEADCRAB_BURROW_POINT = 450,
            HINT_HEADCRAB_EXIT_POD_POINT,

            HINT_NOT_USED_ROLLER_PATROL_POINT = 500,
            HINT_NOT_USED_ROLLER_CLEANUP_POINT,

            HINT_NOT_USED_PSTORM_ROCK_SPAWN = 600,

            HINT_CROW_FLYTO_POINT = 700,

            // HL2 Hints
            HINT_FOLLOW_WAIT_POINT = 900,
            HINT_JUMP_OVERRIDE = 901,
            HINT_PLAYER_SQUAD_TRANSITON_POINT = 902,
            HINT_NPC_EXIT_POINT = 903,
            HINT_STRIDER_NODE = 904,

            HINT_PLAYER_ALLY_MOVE_AWAY_DEST = 950,
            HINT_PLAYER_ALLY_FEAR_DEST,

            // hints for the cs maps
            HINT_CSTRIKE_HOSTAGE_ESCAPE = 1100,
            #endregion

            #region Custom GPhys Hints
            HINT_HUNTER_SHOOTUS = 2000,
            HINT_STRIDER_CANNON = 2001,
            HINT_HUNTER_MELEE = 2002,
            HINT_HUNTER_DESTROYDOOR = 2003,

            // hunter jumps
            HINT_HUNTER_JUMPFROM = 2100,
            HINT_HUNTER_JUMPTO = 2101,

            // gunship death stuff
            HINT_GUNSHIP_DEATH = 2200,

            HINT_ANTLION_FLIGHT = 2300,
            #endregion
        };
        public Hint_e hintType;
        public object[] hintData;
        public Type[] hintTypeTargets;
        public static List<Hint> activeHints = new List<Hint>();
        public float noticeRange = float.MaxValue;

        public void Start() => activeHints.Add(this);
        public void OnDestroy() => activeHints.Remove(this);
    }
}
