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

namespace GPhys.Types.Objects.NPCForks
{
    public class Ka_27 : AttackChopper
    {
        internal static AudioClip Ka12Charge => GSounds.Get("attackchoppicharge");
        internal static AudioClip Ka12GunSound => GSounds.Get("aheli_weapon_fire_loop4");
        private static AudioClip[] _Ka12AlertAndDeathClips;
        internal static AudioClip[] Ka12AlertAndDeath => _Ka12AlertAndDeathClips ??= new AudioClip[]
        {
            GSounds.Get("apc_alarm_pass1"),
        };

        protected override void Start()
        {
            base.Start(); 
            this.ammoType = BulletType.Chopper;
            this.isAllowedToFireBomb = false;
        }
    }
}
