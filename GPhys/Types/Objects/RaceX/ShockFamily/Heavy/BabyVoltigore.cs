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

using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.ShockFamily.Heavy
{
    public sealed class BabyVoltigore : VoltigoreFamily
    {
        internal const float Health = 60f;
        internal const float PunchDmg = 15f;
        internal const string Attacker = "Baby Voltigore";

        private const float MeleeDist = 64f;
        internal const float Walk = 23.681f * Unit * 25f / 48f;      
        internal const float Run = 80.040f * Unit * 50f / 36f;        

        protected override float MeleeDistance => MeleeDist;
        protected override float PunchDamage => PunchDmg;
        protected override bool FiresChargedBolt => false;
        protected override float WalkSpeed => Walk;
        protected override float RunSpeed => Run;
        protected override float MeleePitch => 1.30f;
        protected override float FootstepPitch => 1.30f;
        protected override float HullRadiusUnits => 16f;
        protected override float HullHeightUnits => 32f;
        protected override string AttackerName => Attacker;

        protected override void InitializeGNPC()
        {
            maxHealth = Health;
            GibType = "AlienGib";
            base.InitializeGNPC();
        }

        protected override void MeleeAttackSound() =>
            PlayVoice("voltigore_attack_melee" + Random.Range(1, 3), 1.80f);

        protected override float RunGruntPitch => 1.80f;
    }
}
