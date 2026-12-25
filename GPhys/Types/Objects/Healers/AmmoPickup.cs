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

using System.Collections.Generic;

namespace GPhys.Types.Objects.Healers
{
    public class AmmoPickup : Battery
    {
        public const string TouchSound = "Assets/BundledAssets/GPhys/Audio/Player/HEV/ammo_pickup.wav";

        // prefab -> menu name, ammo type and rounds (item_ammo.cpp / items.h)
        public static readonly Dictionary<string, (string Name, HLVRAmmoKind Kind, int Rounds)> Items = new()
        {
            ["AmmoPistol_P"] = ("Pistol Ammo", HLVRAmmoKind.Pistol, 20),
            ["AmmoPistolLarge_P"] = ("Pistol Ammo (Large)", HLVRAmmoKind.Pistol, 100),
            ["AmmoSMG1_P"] = ("SMG Ammo", HLVRAmmoKind.SMG1, 45),
            ["AmmoSMG1Large_P"] = ("SMG Ammo (Large)", HLVRAmmoKind.SMG1, 225),
            ["AmmoSMG1Grenade_P"] = ("SMG Grenade", HLVRAmmoKind.SMG1Grenade, 1),
            ["AmmoAR2_P"] = ("AR2 Ammo", HLVRAmmoKind.AR2, 20),
            ["AmmoAR2Large_P"] = ("AR2 Ammo (Large)", HLVRAmmoKind.AR2, 100),
            ["AmmoAR2AltFire_P"] = ("AR2 Orb", HLVRAmmoKind.AR2AltFire, 1),
            ["Ammo357_P"] = (".357 Ammo", HLVRAmmoKind.Magnum, 6),
            ["Ammo357Large_P"] = (".357 Ammo (Large)", HLVRAmmoKind.Magnum, 20),
            ["AmmoCrossbow_P"] = ("Crossbow Bolts", HLVRAmmoKind.Bolt, 6),
            ["AmmoBuckshot_P"] = ("Shotgun Ammo", HLVRAmmoKind.Buckshot, 20),
            ["AmmoRPG_P"] = ("RPG Round", HLVRAmmoKind.Rocket, 1),
            ["AmmoSniper_P"] = ("Sniper Rounds", HLVRAmmoKind.Sniper, 10),
            ["AmmoGrenade_P"] = ("Frag Grenade", HLVRAmmoKind.Grenade, 1),
        };

        public HLVRAmmoKind kind;
        public int rounds;

        protected override bool MyTouch()
        {
            if (HLVRAmmo.Give(kind, rounds) <= 0) return false;
            PlayPickup(TouchSound);
            return true;
        }
    }
}
