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
    internal sealed class GoldSrcWallTexture : MonoBehaviour
    {
        internal Dictionary<int, Texture2D> Alternates;

        internal void SetAlternate(bool active)
        {
            var renderer = GetComponent<MeshRenderer>();
            var properties = new MaterialPropertyBlock();
            foreach (var pair in Alternates)
            {
                if (active) properties.SetTexture(GoldSrcGeometry.BaseMap, pair.Value);
                renderer.SetPropertyBlock(active ? properties : null, pair.Key);
            }
        }
    }
}
