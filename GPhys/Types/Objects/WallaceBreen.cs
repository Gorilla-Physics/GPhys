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
    public sealed class WallaceBreen : StoryNpc
    {
        protected override string[] IdleLines { get; } = new[] { "breencast.br_tofreeman02", "citadel.br_guest_a", "citadel.br_playgame_b" };
        public override string ClassName => "npc_breen";
        public override string FaceName => "BreenFace";
        public override string LibraryName => "BreenAnims";
        protected override string[] ActorAliases => new[] { "Breen", "Breen_01", "Breen_monitor" };
    }
}
