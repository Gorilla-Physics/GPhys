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

using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcTextureAnimation : MonoBehaviour
    {
        internal List<(Material Material, Texture2D[] Frames)> Sequences;
        private int previousTick = -1;

        private void Update()
        {
            int tick = (int)(Time.timeAsDouble * 5);
            if (tick == previousTick) return;
            previousTick = tick;
            foreach (var sequence in Sequences)
                sequence.Material.SetTexture(GoldSrcGeometry.BaseMap, sequence.Frames[tick % sequence.Frames.Length]);
        }
    }
}
