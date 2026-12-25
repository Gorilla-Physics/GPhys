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

using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Objects
{
    // just enough of a ball for alyx to poke at.
    public class RollerMine : GNPC
    {
        public bool m_bHeld, m_bHackedByAlyx;
        public void Hack() => m_bHackedByAlyx = true;
    }

    internal static class CombineTurrets
    {
        internal static void DoSpark(Vector3 at, Vector3 way) { }
    }
}
