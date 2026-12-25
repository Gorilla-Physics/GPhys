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

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Maps
{
    internal static class CubemapLayout
    {
        internal const int Minimum = 5;
        internal const int Maximum = 120;
        private const float CoverageRadius = 12f;

        internal struct Site
        {
            public Vector3 Position;
            public Bounds Influence;
        }

        private static float DistanceSquared(Vector3 a, Vector3 b)
        {
            Vector3 d = a - b;
            d.y *= 1.5f;
            return d.sqrMagnitude;
        }

        internal static IEnumerator Plan(List<Vector3> candidates, List<Site> sites)
        {
            if (candidates.Count < Minimum) yield break;
            candidates.Sort((a, b) =>
            {
                int order = a.x.CompareTo(b.x);
                if (order == 0) order = a.y.CompareTo(b.y);
                return order == 0 ? a.z.CompareTo(b.z) : order;
            });

            var bounds = new Bounds(candidates[0], Vector3.zero);
            foreach (Vector3 point in candidates) bounds.Encapsulate(point);
            var distances = new float[candidates.Count];
            var owners = new int[candidates.Count];
            int next = 0;
            float firstDistance = float.PositiveInfinity;
            for (int i = 0; i < candidates.Count; i++)
            {
                distances[i] = float.PositiveInfinity;
                float d = DistanceSquared(candidates[i], bounds.center);
                if (d < firstDistance) { firstDistance = d; next = i; }
            }

            while (sites.Count < Maximum)
            {
                int owner = sites.Count;
                Vector3 point = candidates[next];
                sites.Add(new Site { Position = point });
                float worst = 0f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    float d = DistanceSquared(point, candidates[i]);
                    if (d < distances[i]) { distances[i] = d; owners[i] = owner; }
                    if (distances[i] > worst) { worst = distances[i]; next = i; }
                }
                if (worst == 0f || (sites.Count >= Minimum && worst <= CoverageRadius * CoverageRadius)) break;
                yield return null;
            }

            var cells = new Bounds[sites.Count];
            for (int i = 0; i < cells.Length; i++) cells[i] = new Bounds(sites[i].Position, Vector3.zero);
            for (int i = 0; i < candidates.Count; i++) cells[owners[i]].Encapsulate(candidates[i]);
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i].Expand(new Vector3(6f, 4f, 6f));
                sites[i] = new Site { Position = sites[i].Position, Influence = cells[i] };
            }
        }
    }
}
