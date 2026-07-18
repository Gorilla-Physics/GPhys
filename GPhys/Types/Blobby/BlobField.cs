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
using GPhys.Types.Blobby;
using System.Collections.Generic;
using UnityEngine;
namespace GPhys.Types.Blobby
{
    /// <summary>
    /// Implicit isosurface field function used to derive smooth blend weights across nearby particles for skinning and gooeyness checks
    /// </summary>
    public static class BlobField
    {
        public static float Sample(Vector3 point, Vector3 particlePosition, float cutoffRadius)
        {
            float r = Vector3.Distance(point, particlePosition);
            if (r >= cutoffRadius) return 0f;
            float t = r / (Mathf.Sqrt(2f) * cutoffRadius);
            float t2 = t * t;
            return (t2 * t2) - t2 + 0.25f;
        }

        public static float SampleField(Vector3 point, IReadOnlyList<BlobParticle> particles, float cutoffRadius)
        {
            float total = 0f;
            for (int i = 0; i < particles.Count; i++)
                total += Sample(point, particles[i].Position, cutoffRadius);
            return total;
        }

        public static bool IsInsideSurface(Vector3 point, IReadOnlyList<BlobParticle> particles, float cutoffRadius, float threshold)
        {
            return SampleField(point, particles, cutoffRadius) >= threshold;
        }
    }
}