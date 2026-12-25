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

// the npc fixtures have no source map in them, so nobody ever gets to walk on dots.
namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceNodeWalk : MonoBehaviour
    {
        internal static SourceNodeWalk Active => null;
    }

    internal sealed class SourceNodeWalker
    {
        internal float Speed, Tolerance;
        internal SourceNodeWalker(GNPC npc, SourceNodeWalk map, float radius, float height) => Map = map;
        internal SourceNodeWalk Map { get; }
        internal Vector3 Velocity => default;
        internal Vector3 Heading => default;
        internal bool HasPath => false;
        internal float Remaining => 0;
        internal Vector3 Along(float distance) => default;
        internal bool Plan(Vector3 target, float reach, out Vector3 end) { end = target; return false; }
        internal void Take(Vector3 end, float tolerance) { }
        internal void Move(float dt) { }
        internal void Settle(float dt) { }
        internal Vector3 Slide(Vector3 delta) => delta;
        internal void Stop() { }
    }
}
