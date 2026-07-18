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
    /// Uniform grid broad-phase used to quickly find nearby particles across all active blobs each substep
    /// </summary>
    public class BlobSpatialGrid
    {
        readonly float _cellSize;
        readonly Dictionary<Vector3Int, List<BlobParticle>> _cells = new Dictionary<Vector3Int, List<BlobParticle>>();

        public BlobSpatialGrid(float cellSize)
        {
            _cellSize = Mathf.Max(0.01f, cellSize);
        }

        Vector3Int CellOf(Vector3 position)
        {
            return new Vector3Int(
                Mathf.FloorToInt(position.x / _cellSize),
                Mathf.FloorToInt(position.y / _cellSize),
                Mathf.FloorToInt(position.z / _cellSize));
        }

        public void Clear()
        {
            _cells.Clear();
        }

        public void Insert(Blob blob)
        {
            var particles = blob.Particles;
            for (int i = 0; i < particles.Count; i++)
            {
                var cell = CellOf(particles[i].Position);
                if (!_cells.TryGetValue(cell, out var list))
                {
                    list = new List<BlobParticle>();
                    _cells[cell] = list;
                }
                list.Add(particles[i]);
            }
        }

        public void QueryRadius(Vector3 position, float radius, List<BlobParticle> results)
        {
            int extent = Mathf.CeilToInt(radius / _cellSize);
            var center = CellOf(position);
            float sqrRadius = radius * radius;
            for (int x = -extent; x <= extent; x++)
            {
                for (int y = -extent; y <= extent; y++)
                {
                    for (int z = -extent; z <= extent; z++)
                    {
                        var cell = new Vector3Int(center.x + x, center.y + y, center.z + z);
                        if (!_cells.TryGetValue(cell, out var list)) continue;
                        for (int i = 0; i < list.Count; i++)
                        {
                            if ((list[i].Position - position).sqrMagnitude <= sqrRadius)
                                results.Add(list[i]);
                        }
                    }
                }
            }
        }
    }
}