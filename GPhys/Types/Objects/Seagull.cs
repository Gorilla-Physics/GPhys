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
    public sealed class Seagull : Crow
    {
        static readonly string[] SeagullHopClips = { "seagull_hop1", "seagull_hop2" };
        static readonly string[] SeagullIdleClips = { "seagull_idle1", "seagull_idle2", "seagull_idle3", "seagull_idle4" };
        static readonly string[] SeagullAlertClips = { "seagull_alert1", "seagull_alert2", "seagull_alert3" };
        static readonly string[] SeagullPainClips = { "seagull_pain1", "seagull_pain2" };
        static readonly string[] SeagullDieClips = { "seagull_die1", "seagull_die2" };
        static readonly string[] SeagullFlapClips = { "seagull_flap2" };
        static readonly string[] SeagullSquawkClips = { "seagull_squawk2", "seagull_squawk3" };
        static readonly string[] SeagullGibClips = { "seagull_gib" };

        public override string ClassName => "npc_seagull";
        protected override string FaceName => "SeagullFace";
        protected override string LibraryName => "SeagullAnims";
        protected override string FlyClip => "Fly";
        protected override string[] HopClips => SeagullHopClips;
        protected override string[] IdleClips => SeagullIdleClips;
        protected override string[] AlertClips => SeagullAlertClips;
        protected override string[] PainClips => SeagullPainClips;
        protected override string[] DieClips => SeagullDieClips;
        protected override string[] FlapClips => SeagullFlapClips;
        protected override string[] SquawkClips => SeagullSquawkClips;
        protected override string[] GibClips => SeagullGibClips;
    }
}
