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
using SurfaceType = GPhys.Types.ImpactSoundManager.SurfaceType;

namespace GPhys.Types.SourceDsp
{
    internal static class SourceDspProbeBindings
    {
        internal static void Install()
        {
            SourceDspProbes.SurfaceReflectivity = ReflectivityOfCollider;
        }

        private static float ReflectivityOfCollider(Collider c)
        {
            return ReflectivityOf(BulletDecals.GetSurface(c));
        }

        internal static float ReflectivityOf(SurfaceType surface)
        {
            switch (surface)
            {
                case SurfaceType.Metal: return 0.83f;
                case SurfaceType.Concrete: return 0.66f;
                case SurfaceType.Glass: return 0.66f;
                case SurfaceType.Plaster: return 0.66f;
                case SurfaceType.Wood: return 0.33f;
                case SurfaceType.Plastic: return 0.33f;
                case SurfaceType.Cardboard: return 0.33f;
                case SurfaceType.Rubber: return 0.03f;
                case SurfaceType.Flesh: return 0.03f;
                case SurfaceType.Body: return 0.03f;
                default: return 0.5f;
            }
        }
    }
}
