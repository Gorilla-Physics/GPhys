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
    public sealed class ArneMagnusson : StoryNpc
    {
        protected override string[] IdleLines { get; } = new[] { "ep_02.mag_silo_excuseme01", "ep_02.mag_silo_needyouhere", "ep_02.mag_silo_thisway" };
        public override string ClassName => "npc_magnusson";
        public override string FaceName => "MagnussonFace";
        public override string LibraryName => "MagnussonAnims";
        protected override string[] ActorAliases => new[] { "Magnusson" };
    }
}
