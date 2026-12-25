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

using UnityEngine;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcClipHull
    {
        private readonly (Vector3 Normal, float Distance)[] planes;
        private readonly (int Plane, short Front, short Back)[] nodes;
        private readonly int standing, crouching;

        internal GoldSrcClipHull((Vector3 Normal, float Distance)[] planes, (int Plane, short Front, short Back)[] nodes,
            int standing, int crouching) => (this.planes, this.nodes, this.standing, this.crouching) = (planes, nodes, standing, crouching);

        internal bool Trace(Vector3 from, Vector3 to, bool crouched, out float fraction, out Vector3 normal)
        {
            int root = crouched ? crouching : standing;
            if (PointBlocked(root, from)) { fraction = 1f; normal = Vector3.zero; return false; }
            return Intersect(root, from, to, 0f, 1f, Vector3.zero, 0, out fraction, out normal);
        }

        private bool PointBlocked(int node, Vector3 position)
        {
            for (int i = 0; node >= 0 && i < 512; i++)
            {
                if (!TryPlane(node, out var plane)) return false;
                node = Vector3.Dot(plane.Normal, position) >= plane.Distance ? nodes[node].Front : nodes[node].Back;
            }
            return node == -2;
        }

        private bool Intersect(int node, Vector3 from, Vector3 to, float first, float last, Vector3 entry, int depth,
            out float fraction, out Vector3 normal)
        {
            fraction = node == -2 ? first : 1f;
            normal = node == -2 ? entry : Vector3.zero;
            if (node < 0) return node == -2;
            if (depth >= 512 || !TryPlane(node, out var plane)) return false;
            float a = Vector3.Dot(plane.Normal, from) - plane.Distance;
            float b = Vector3.Dot(plane.Normal, to) - plane.Distance;
            var branch = nodes[node];
            int near = a >= 0f ? branch.Front : branch.Back;
            if ((a >= 0f) == (b >= 0f))
                return Intersect(near, from, to, first, last, entry, depth + 1, out fraction, out normal);
            float split = Mathf.Clamp01(a / (a - b));
            float at = Mathf.Lerp(first, last, split);
            var middle = Vector3.Lerp(from, to, split);
            if (Intersect(near, from, middle, first, at, entry, depth + 1, out fraction, out normal)) return true;
            return Intersect(a >= 0f ? branch.Back : branch.Front, middle, to, at, last,
                a >= 0f ? plane.Normal : -plane.Normal, depth + 1, out fraction, out normal);
        }

        private bool TryPlane(int node, out (Vector3 Normal, float Distance) plane)
        {
            if ((uint)node < (uint)nodes.Length && (uint)nodes[node].Plane < (uint)planes.Length)
            {
                plane = planes[nodes[node].Plane];
                return true;
            }
            plane = default;
            return false;
        }
    }
}
