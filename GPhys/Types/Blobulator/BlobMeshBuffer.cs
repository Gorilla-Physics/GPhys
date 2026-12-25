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
using UnityEngine;

namespace GPhys.Types.Blobulator
{
    public sealed class BlobMeshBuffer
    {
        public Vector3[] Positions = new Vector3[4096];
        public Vector3[] Normals = new Vector3[4096];
        public int[] Indices = new int[8192];
        public int VertexCount;
        public int IndexCount;

        public float OutputScale = 1.0f;

        public bool FlipWinding = true;

        public int MaxVertices = 1 << 20;

        public Vector3 BoundsMin;
        public Vector3 BoundsMax;

        public bool IsFull => VertexCount >= MaxVertices - 16;

        public void Clear()
        {
            VertexCount = 0;
            IndexCount = 0;
            BoundsMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            BoundsMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        }

        public int AddVertex(float px, float py, float pz, float nx, float ny, float nz)
        {
            if (VertexCount == Positions.Length)
            {
                int newSize = Positions.Length * 2;
                Array.Resize(ref Positions, newSize);
                Array.Resize(ref Normals, newSize);
            }
            float s = OutputScale;
            Vector3 p = new Vector3(px * s, py * s, pz * s);
            Positions[VertexCount] = p;
            Normals[VertexCount] = new Vector3(nx, ny, nz);
            if (p.x < BoundsMin.x) BoundsMin.x = p.x;
            if (p.y < BoundsMin.y) BoundsMin.y = p.y;
            if (p.z < BoundsMin.z) BoundsMin.z = p.z;
            if (p.x > BoundsMax.x) BoundsMax.x = p.x;
            if (p.y > BoundsMax.y) BoundsMax.y = p.y;
            if (p.z > BoundsMax.z) BoundsMax.z = p.z;
            return VertexCount++;
        }

        public void AddIndex(int index)
        {
            if (IndexCount == Indices.Length)
            {
                Array.Resize(ref Indices, Indices.Length * 2);
            }
            Indices[IndexCount++] = index;
            if (FlipWinding && (IndexCount % 3) == 0)
            {
                int tmp = Indices[IndexCount - 1];
                Indices[IndexCount - 1] = Indices[IndexCount - 2];
                Indices[IndexCount - 2] = tmp;
            }
        }

        public Bounds GetBounds()
        {
            if (VertexCount == 0)
            {
                return new Bounds(Vector3.zero, Vector3.zero);
            }
            Bounds b = new Bounds();
            b.SetMinMax(BoundsMin, BoundsMax);
            return b;
        }
    }
}
