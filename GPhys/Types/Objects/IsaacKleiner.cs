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
    public sealed class IsaacKleiner : StoryNpc
    {
        protected override string[] IdleLines { get; } = new[] { "k_lab.kl_almostforgot", "k_lab.kl_fewmoments02", "k_lab2.kl_greatscott" };
        public override string ClassName => "npc_kleiner";
        public override string FaceName => "KleinerFace";
        public override string LibraryName => "KleinerAnims";
        protected override string[] ActorAliases => new[] { "Kleiner" };
    }
}
