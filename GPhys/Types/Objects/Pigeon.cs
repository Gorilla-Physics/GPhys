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

namespace GPhys.Types.Objects
{
    public sealed class Pigeon : Crow
    {
        static readonly string[] PigeonHopClips = { "pigeon_hop1", "pigeon_hop2" };
        static readonly string[] PigeonIdleClips = { "pigeon_idle1", "pigeon_idle2", "pigeon_idle3", "pigeon_idle4" };
        static readonly string[] PigeonAlertClips = { "pigeon_alert1", "pigeon_alert2", "pigeon_alert3" };
        static readonly string[] PigeonPainClips = { "pigeon_pain1", "pigeon_pain2" };
        static readonly string[] PigeonDieClips = { "pigeon_die1", "pigeon_die2" };
        static readonly string[] PigeonFlapClips = { "pigeon_flap2" };
        static readonly string[] PigeonSquawkClips = { "pigeon_squawk2", "pigeon_squawk3" };
        static readonly string[] PigeonGibClips = { "pigeon_gib" };

        public override string ClassName => "npc_pigeon";
        protected override string FaceName => "PigeonFace";
        protected override string LibraryName => "PigeonAnims";
        protected override string[] HopClips => PigeonHopClips;
        protected override string[] IdleClips => PigeonIdleClips;
        protected override string[] AlertClips => PigeonAlertClips;
        protected override string[] PainClips => PigeonPainClips;
        protected override string[] DieClips => PigeonDieClips;
        protected override string[] FlapClips => PigeonFlapClips;
        protected override string[] SquawkClips => PigeonSquawkClips;
        protected override string[] GibClips => PigeonGibClips;
    }
}
