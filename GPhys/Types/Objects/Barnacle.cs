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
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Barnacle : GNPC
    {
        public override string NpcClass => "Xalien"; // Xen-Alien, thought it was tuff lowk

        protected override void Start()
        {
            base.Start();
        }

        public override string GetCurrentState()
        {
            throw new NotImplementedException();
        }

        public override void HandleForceChangeState(string newState)
        {
            throw new NotImplementedException();
        }

        protected override void HandleStateChange()
        {
            throw new NotImplementedException();
        }

        protected override void OnDie()
        {
            throw new NotImplementedException();
        }

        protected override void Think()
        {
        }
    }
}
