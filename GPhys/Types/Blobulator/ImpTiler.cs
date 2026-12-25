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
using static GPhys.Types.Blobulator.BlobulatorDefines;

namespace GPhys.Types.Blobulator
{
    public sealed class ImpTile
    {
        public int X, Y, Z;
        public Vector3 Center;
        public float Dist;
        public readonly List<int> Particles = new List<int>(64);
    }

    public sealed class ImpTiler
    {
        readonly BlobSectionRenderer m_pRenderer;
        readonly List<ImpTile> m_Tiles = new List<ImpTile>();
        readonly Dictionary<long, ImpTile> m_TileLookup = new Dictionary<long, ImpTile>();
        readonly Stack<ImpTile> m_FreeTiles = new Stack<ImpTile>();

        float m_fCubeWidth;
        float m_fRenderRadius;
        float m_fCuttoffRadius;
        Vector3 m_Offset;
        bool m_bTileMode;
        Vector3 m_RenderDimension;
        float m_fRenderMargin;
        Vector3 m_CornerOffset;
        ImpParticle[] m_pParticles;
        BlobPortalMatrix[] m_pMatrices;
        int m_nNumberOfMatrices;
        int m_nTileIndexToDraw = -1;

        public ImpTiler(BlobSectionRenderer renderer)
        {
            m_pRenderer = renderer;
        }

        public BlobSectionRenderer Renderer => m_pRenderer;
        public int NumberOfTiles => m_Tiles.Count;
        public ImpTile GetTile(int i) => m_Tiles[i];
        public Vector3 RenderDimension => m_RenderDimension;

        public void SetCubeWidth(float cubeWidth) => m_fCubeWidth = cubeWidth;
        public void SetRenderRadius(float renderRadius) => m_fRenderRadius = renderRadius;
        public void SetCutoffRadius(float cutoffRadius) => m_fCuttoffRadius = cutoffRadius;
        public void SetTileIndexToDraw(int index) => m_nTileIndexToDraw = index;

        public void SetPortalMatrices(BlobPortalMatrix[] matrices, int numberOfMatrices)
        {
            m_pMatrices = matrices;
            m_nNumberOfMatrices = numberOfMatrices;
        }

        public void BeginFrame(Vector3 offset, bool tileMode, ImpParticle[] particles)
        {
            m_pRenderer.SetCubeWidth(m_fCubeWidth);
            m_pRenderer.SetRenderRadius(m_fRenderRadius);
            m_pRenderer.SetCutoffRadius(m_fCuttoffRadius);
            m_Offset = offset;
            m_bTileMode = tileMode;
            m_RenderDimension = m_pRenderer.GetInnerDimensions();
            m_fRenderMargin = m_pRenderer.GetMarginWidth();
            m_CornerOffset = offset - (m_RenderDimension * 0.5f);
            m_pParticles = particles;
        }

        public void InsertParticle(int particleIndex)
        {
            Vector3 center = m_pParticles[particleIndex].Center;
            Vector3 voxel = new Vector3(
                (center.x - m_CornerOffset.x) / m_RenderDimension.x,
                (center.y - m_CornerOffset.y) / m_RenderDimension.y,
                (center.z - m_CornerOffset.z) / m_RenderDimension.z);
            int x = RoundDown(voxel.x);
            int y = RoundDown(voxel.y);
            int z = RoundDown(voxel.z);

            Vector3 tileMins = CalcTileCorner(x, y, z);
            Vector3 tileMaxs = tileMins + m_RenderDimension;

            bool x0 = center.x <= tileMins.x + m_fRenderMargin, x2 = center.x >= tileMaxs.x - m_fRenderMargin;
            bool y0 = center.y <= tileMins.y + m_fRenderMargin, y2 = center.y >= tileMaxs.y - m_fRenderMargin;
            bool z0 = center.z <= tileMins.z + m_fRenderMargin, z2 = center.z >= tileMaxs.z - m_fRenderMargin;

            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == -1 ? x0 : dx == 1 ? x2 : true)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        if (dy == -1 ? y0 : dy == 1 ? y2 : true)
                        {
                            for (int dz = -1; dz <= 1; dz++)
                            {
                                if (dz == -1 ? z0 : dz == 1 ? z2 : true)
                                {
                                    AddParticleToTile(particleIndex, x + dx, y + dy, z + dz);
                                }
                            }
                        }
                    }
                }
            }
        }

        static long TileKey(int x, int y, int z) => ((long)(x & 0x1fffff) << 42) | ((long)(y & 0x1fffff) << 21) | (long)(z & 0x1fffff);

        void AddParticleToTile(int particleIndex, int x, int y, int z)
        {
            CreateTile(x, y, z).Particles.Add(particleIndex);
        }

        ImpTile CreateTile(int x, int y, int z)
        {
            long key = TileKey(x, y, z);
            if (m_TileLookup.TryGetValue(key, out ImpTile tile))
            {
                return tile;
            }
            tile = m_FreeTiles.Count > 0 ? m_FreeTiles.Pop() : new ImpTile();
            tile.X = x;
            tile.Y = y;
            tile.Z = z;
            tile.Center = CalcTileOffset(x, y, z);
            tile.Particles.Clear();
            m_TileLookup.Add(key, tile);
            m_Tiles.Add(tile);
            return tile;
        }

        Vector3 CalcTileCorner(int x, int y, int z)
        {
            Vector3 corner = m_CornerOffset;
            corner.x += m_RenderDimension.x * x;
            corner.y += m_RenderDimension.y * y;
            corner.z += m_RenderDimension.z * z;
            return corner;
        }

        Vector3 CalcTileOffset(int x, int y, int z)
        {
            Vector3 offset = m_Offset;
            offset.x += m_RenderDimension.x * x;
            offset.y += m_RenderDimension.y * y;
            offset.z += m_RenderDimension.z * z;
            return offset;
        }

        void DrawTile(ImpTile tile)
        {
            BlobSectionRenderer renderer = m_pRenderer;
            renderer.SetPortalMatrices(m_pMatrices, m_nNumberOfMatrices);
            renderer.BeginFrame(m_bTileMode);
            renderer.BeginTile(tile.Center);
            List<int> particles = tile.Particles;
            for (int j = 0; j < particles.Count; j++)
            {
                renderer.AddParticle(ref m_pParticles[particles[j]], false);
            }
            renderer.DrawTile();
            renderer.EndTile();
            renderer.EndFrame();
        }

        public void DrawSurface()
        {
            for (int i = 0; i < m_Tiles.Count; i++)
            {
                if (m_nTileIndexToDraw != -1 && i != m_nTileIndexToDraw)
                {
                    continue;
                }
                DrawTile(m_Tiles[i]);
            }
        }

        public void DrawSurfaceSorted(Vector3 eye)
        {
            for (int i = 0; i < m_Tiles.Count; i++)
            {
                m_Tiles[i].Dist = (m_Tiles[i].Center - eye).magnitude;
            }
            m_Tiles.Sort((a, b) => a.Dist.CompareTo(b.Dist));
            DrawSurface();
        }

        public void EndFrame()
        {
            for (int i = 0; i < m_Tiles.Count; i++)
            {
                m_FreeTiles.Push(m_Tiles[i]);
            }
            m_Tiles.Clear();
            m_TileLookup.Clear();
            m_pParticles = null;
        }
    }
}
