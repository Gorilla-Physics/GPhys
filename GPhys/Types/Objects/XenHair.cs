// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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

using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Objects
{
    /// <summary>
    /// the only xen creature that doesn't do anything, lol
    /// </summary>
    public class XenHair : GNPC
    {
        public override string NpcClass => "Friendly";

        public override string GetCurrentState()
        {
            return "Idle";
        }

        protected override void HandleStateChange()
        {
        }

        protected override void OnDie()
        {
        }

        protected override void Think()
        {
        }

        public override void HandleForceChangeState(string newState)
        {
        }
    }
}
