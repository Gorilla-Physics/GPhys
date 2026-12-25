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

using GPhys.Types.Blobulator;
using UnityEngine;

namespace GPhys.Types
{
    public static class DecalSystem
    {
        public static int MaxActiveDecals = 300;
        public static int PaintDecals;
        public static Color32 LastTint;

        internal static bool ProjectPaint(Collider receiver, Vector3 point, Vector3 normal, float diameter, Color32 tint, float lifetime)
        {
            if (PaintMapSystem.SplatNormalTexture == null) PaintMapSystem.SplatNormalTexture = Resources.Load<Texture2D>("gel_splatnormal");
            if (!PaintMapSystem.Paint(receiver, point, diameter * 0.5f, tint)) return false;
            PaintDecals++;
            LastTint = tint;
            return true;
        }
    }
}
