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
using System.Collections.Generic;
using UnityEngine;
using static GPhys.Types.Blobulator.BlobulatorDefines;

namespace GPhys.Types.Blobulator
{
    public sealed class BlobSectionRenderer
    {
        float m_fCubeWidth = 1.0f;
        float m_RenderRadius = 1.0f;
        float m_fCutoffRadius = 1.0f;
        bool m_bConstantsCalculated;

        float m_fOneOverCubeWidth;
        float m_fCutoffRadiusSq;
        float m_fScaler;
        float m_fScalerSq;
        float m_fThreshold;
        int m_nFieldCalcSteps;
        int m_nMarginNCubes;
        float m_fMarginWidth;
        Vector3 m_OuterDimensions;
        Vector3 m_InnerDimensions;
        bool m_bTileMode;
        Vector3 m_offset;

        static readonly BlobSection s_ZeroSection = CreateZeroSection();

        static BlobSection CreateZeroSection()
        {
            BlobSection zero = new BlobSection();
            zero.Initialize();
            return zero;
        }

        readonly BlobSectionPool m_SectionPool;
        readonly List<BlobSection> m_CacheSections = new List<BlobSection>(256);
        int m_nCurrentCacheSection;
        readonly short[] m_nSectionIndices = new short[TOTAL_NUMBER_OF_SECTIONS];

        readonly ImpParticle[] m_Particles = new ImpParticle[MAX_NUMBER_OF_PARTICLES];
        int m_nNumberOfParticles;

        Vector3 m_OuterBBMins, m_OuterBBMaxs, m_InnerBBMins, m_InnerBBMaxs;

        BlobPortalMatrix[] m_pPortalMatrices;
        int m_nNumberOfMatrices;
        bool m_bPolygonizationEnabled = true;

        readonly BlobJobCache m_JobCache = new BlobJobCache();

        readonly Stack<int> m_JobSectionStack = new Stack<int>(256);
        readonly Stack<int> m_GlobalSectionStack = new Stack<int>(256);
        readonly SectionSorter m_Sorter = new SectionSorter();

        public BlobSectionRenderer(BlobSectionPool sectionPool)
        {
            m_SectionPool = sectionPool ?? new BlobSectionPool();
            m_CacheSections.Add(s_ZeroSection);
        }

        public BlobMeshBuffer Output
        {
            get => m_JobCache.Output;
            set => m_JobCache.Output = value;
        }

        public int NumberOfParticles => m_nNumberOfParticles;
        public int NumberOfSections => m_nCurrentCacheSection;

        public void SetCubeWidth(float cubeWidth) { m_fCubeWidth = cubeWidth; m_bConstantsCalculated = false; }
        public float GetCubeWidth() => m_fCubeWidth;
        public void SetRenderRadius(float renderRadius) { m_RenderRadius = renderRadius; m_bConstantsCalculated = false; }
        public float GetRenderRadius() => m_RenderRadius;
        public void SetCutoffRadius(float cutoffRadius) { m_fCutoffRadius = cutoffRadius; m_bConstantsCalculated = false; }
        public float GetCutoffRadius() => m_fCutoffRadius;
        public float Threshold { get { EnsureConstants(); return m_fThreshold; } }
        public int MarginNCubes { get { EnsureConstants(); return m_nMarginNCubes; } }

        public Vector3 GetInnerDimensions()
        {
            EnsureConstants();
            return m_InnerDimensions;
        }

        public Vector3 GetOuterDimensions()
        {
            EnsureConstants();
            return m_OuterDimensions;
        }

        public float GetMarginWidth()
        {
            EnsureConstants();
            return m_fMarginWidth;
        }

        void EnsureConstants()
        {
            if (m_bConstantsCalculated == false)
            {
                RecalculateConstants();
            }
        }

        void RecalculateConstants()
        {
            m_fOneOverCubeWidth = 1.0f / m_fCubeWidth;
            if (m_RenderRadius >= m_fCutoffRadius)
            {
                m_RenderRadius = m_fCutoffRadius;
            }
            m_fCutoffRadiusSq = m_fCutoffRadius * m_fCutoffRadius;
            m_fScaler = 1.0f / (Mathf.Sqrt(2.0f) * m_fCutoffRadius);
            m_fScalerSq = m_fScaler * m_fScaler;
            float scaledRenderRSq = m_RenderRadius * m_RenderRadius * m_fScalerSq;
            m_fThreshold = 0.25f + scaledRenderRSq * scaledRenderRSq - scaledRenderRSq;
            m_nFieldCalcSteps = (int)(m_fCutoffRadius * m_fOneOverCubeWidth);
            const float fudgeFactor = 0.001f;                   
            m_nMarginNCubes = RoundUp(m_fCutoffRadius / m_fCubeWidth + fudgeFactor);
            m_fMarginWidth = m_nMarginNCubes * m_fCubeWidth;
            m_OuterDimensions = new Vector3(X_SIZE * m_fCubeWidth, Y_SIZE * m_fCubeWidth, Z_SIZE * m_fCubeWidth);
            m_InnerDimensions = new Vector3((X_SIZE - m_nMarginNCubes * 2) * m_fCubeWidth, (Y_SIZE - m_nMarginNCubes * 2) * m_fCubeWidth, (Z_SIZE - m_nMarginNCubes * 2) * m_fCubeWidth);
            m_bConstantsCalculated = true;
        }

        public void SetPortalMatrices(BlobPortalMatrix[] matrices, int numberOfMatrices)
        {
            m_pPortalMatrices = matrices;
            m_nNumberOfMatrices = numberOfMatrices;
        }

        public void BeginFrame(bool tileMode)
        {
            m_bTileMode = tileMode;
            RecalculateConstants();
            m_JobCache.SetConstants(m_fScalerSq, m_fCutoffRadiusSq, m_fThreshold);
            m_JobCache.SetPortalMatrices(m_pPortalMatrices, m_nNumberOfMatrices);
            m_JobCache.BeginFrame();
        }

        public void EndFrame()
        {
            ReleaseSections(1);
        }

        public void BeginTile(Vector3 offset)
        {
            m_offset = offset;
            RecalculateBoundingBoxes();
            m_nNumberOfParticles = 0;
            m_nCurrentCacheSection = 1;
            Array.Clear(m_nSectionIndices, 0, m_nSectionIndices.Length);
        }

        public void DrawTile()
        {
            BuildCache();
            SeedSurface();
            SortSections();
            m_JobCache.ResetBetweenFrames(m_OuterBBMins, m_fCubeWidth, m_fThreshold, m_Particles, m_nMarginNCubes, m_bPolygonizationEnabled, m_bTileMode);
            StartRenderSlices();
        }

        public void EndTile()
        {
            m_JobCache.EndTile();
        }

        public bool AddParticle(ref ImpParticle particle, bool skipBoundsCheck)
        {
            if (skipBoundsCheck || IsParticleWithinBounds(ref particle))
            {
                if (m_nNumberOfParticles < MAX_NUMBER_OF_PARTICLES)
                {
                    m_Particles[m_nNumberOfParticles++] = particle;
                    return true;
                }
            }
            return false;
        }

        void RecalculateBoundingBoxes()
        {
            m_OuterBBMins = m_offset - (m_OuterDimensions * 0.5f);
            m_OuterBBMaxs = m_offset + (m_OuterDimensions * 0.5f);
            m_InnerBBMins = m_offset - (m_InnerDimensions * 0.5f);
            m_InnerBBMaxs = m_offset + (m_InnerDimensions * 0.5f);
        }

        bool IsParticleWithinBounds(ref ImpParticle particle)
        {
            Vector3 c = particle.Center;
            return c.x > m_OuterBBMins.x && c.x < m_OuterBBMaxs.x &&
                   c.y > m_OuterBBMins.y && c.y < m_OuterBBMaxs.y &&
                   c.z > m_OuterBBMins.z && c.z < m_OuterBBMaxs.z;
        }

        BlobSection GetSection(int globalX, int globalY, int globalZ)
        {
            int arrayIndex = GetSectionArrayIndex(globalX, globalY, globalZ);
            return m_CacheSections[m_nSectionIndices[arrayIndex]];
        }

        int GetSectionIndex(int globalX, int globalY, int globalZ)
        {
            return m_nSectionIndices[GetSectionArrayIndex(globalX, globalY, globalZ)];
        }

        void BuildCache()
        {
            for (int particleIndex = 0; particleIndex < m_nNumberOfParticles; ++particleIndex)
            {
                ref ImpParticle p = ref m_Particles[particleIndex];
                Vector3 c = (p.Center - m_OuterBBMins) / m_fCubeWidth;
                float fr = (m_fCutoffRadius * p.Scale) / m_fCubeWidth;        
                int minX = Math.Max(RoundUp(c.x - fr), 0 + 1);
                int maxX = Math.Min(RoundDown(c.x + fr), X_SIZE - 1);
                int minY = Math.Max(RoundUp(c.y - fr), 0 + 1);
                int maxY = Math.Min(RoundDown(c.y + fr), Y_SIZE - 1);
                int minZ = Math.Max(RoundUp(c.z - fr), 0 + 1);
                int maxZ = Math.Min(RoundDown(c.z + fr), Z_SIZE - 1);
                FillSections(particleIndex, minX - BUCKET_FACTOR, maxX + BUCKET_FACTOR, minY - BUCKET_FACTOR, maxY + BUCKET_FACTOR, minZ - BUCKET_FACTOR, maxZ + BUCKET_FACTOR);
            }
        }

        void FillSections(int particleIndex, int minX, int maxX, int minY, int maxY, int minZ, int maxZ)
        {
            int indexSectionMinX = Math.Max(minX / SECTION_X_SIZE, 0);
            int indexSectionMinY = Math.Max(minY / SECTION_Y_SIZE, 0);
            int indexSectionMinZ = Math.Max(minZ / SECTION_Z_SIZE, 0);
            int indexSectionMaxX = Math.Min((maxX + SECTION_X_SIZE - 1) / SECTION_X_SIZE, NUMBER_OF_SECTIONS_IN_X - 1);
            int indexSectionMaxY = Math.Min((maxY + SECTION_Y_SIZE - 1) / SECTION_Y_SIZE, NUMBER_OF_SECTIONS_IN_Y - 1);
            int indexSectionMaxZ = Math.Min((maxZ + SECTION_Z_SIZE - 1) / SECTION_Z_SIZE, NUMBER_OF_SECTIONS_IN_Z - 1);

            for (int x = indexSectionMinX; x <= indexSectionMaxX; ++x)
            {
                for (int y = indexSectionMinY; y <= indexSectionMaxY; ++y)
                {
                    for (int z = indexSectionMinZ; z <= indexSectionMaxZ; ++z)
                    {
                        int arrayIndex = GetSectionArrayIndex(x * SECTION_X_SIZE, y * SECTION_Y_SIZE, z * SECTION_Z_SIZE);
                        int sectionIndex = m_nSectionIndices[arrayIndex];
                        if (sectionIndex == 0)
                        {
                            while (m_nCurrentCacheSection >= m_CacheSections.Count)
                            {
                                m_CacheSections.Add(m_SectionPool.Acquire());
                            }
                            BlobSection section = m_CacheSections[m_nCurrentCacheSection];
                            section.SectionIndex = m_nCurrentCacheSection;
                            m_nSectionIndices[arrayIndex] = (short)m_nCurrentCacheSection++;
                            section.ResetXYZ(x * SECTION_X_SIZE, y * SECTION_Y_SIZE, z * SECTION_Z_SIZE);
                            section.OnAStack = false;
                            section.NumberOfParticles = 1;
                            section.ParticleIndices[0] = (byte)particleIndex;
                        }
                        else
                        {
                            BlobSection section = m_CacheSections[sectionIndex];
                            int numberOfParticles = section.NumberOfParticles;
                            if (numberOfParticles < BlobSection.MAX_NUMBER_OF_PARTICLES_IN_SECTION)
                            {
                                section.ParticleIndices[numberOfParticles] = (byte)particleIndex;
                                section.NumberOfParticles = numberOfParticles + 1;
                            }
                        }
                    }
                }
            }
        }

        void ReleaseSections(int keep)
        {
            for (int i = m_CacheSections.Count - 1; i >= keep; --i)
            {
                m_SectionPool.Release(m_CacheSections[i]);
                m_CacheSections.RemoveAt(i);
            }
        }

        bool CalcSign(BlobSection section, float x, float y, float z)
        {
            float total = 0;
            int numberOfParticles = section.NumberOfParticles;
            for (int i = 0; i < numberOfParticles; ++i)
            {
                ref ImpParticle p = ref m_Particles[section.ParticleIndices[i]];
                float diffX = x - p.Center.x;
                float diffY = y - p.Center.y;
                float diffZ = z - p.Center.z;
                float rSq = (diffX * diffX + diffY * diffY + diffZ * diffZ) * p.FieldRScaleSq;
                if (m_fCutoffRadiusSq >= rSq)
                {
                    rSq *= m_fScalerSq;
                    float f = 0.25f + rSq * rSq - rSq;
                    total += f;
                    if (total > m_fThreshold)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        bool SeedAxis(int axis, int step, int startX, int startY, int startZ, int maxIterations, float fX, float fY, float fZ)
        {
            int start, size, sizeA, sizeB, a, b;
            float pos;
            switch (axis)
            {
                case 0: start = startX; size = X_SIZE; a = startY; sizeA = Y_SIZE; b = startZ; sizeB = Z_SIZE; pos = fX; break;
                case 1: start = startY; size = Y_SIZE; a = startX; sizeA = X_SIZE; b = startZ; sizeB = Z_SIZE; pos = fY; break;
                default: start = startZ; size = Z_SIZE; a = startX; sizeA = X_SIZE; b = startY; sizeB = Y_SIZE; pos = fZ; break;
            }
            if ((a < 0) || (a > sizeA) || (b < 0) || (b > sizeB))
            {
                return false;
            }

            pos += m_fCubeWidth * step;
            int min = start + step;
            int max = start + (step * maxIterations);
            if (min < max)
            {
                if (min > size) return false;
                if (min < 0)
                {
                    pos += m_fCubeWidth * (-min);
                    min = 0;
                }
                if (max > size) max = size;
                if (min > max) return false;              
            }
            else
            {
                if (min < 0) return false;
                if (min > size)
                {
                    pos -= m_fCubeWidth * (min - size);
                    min = size;
                }
                if (max < 0) max = 0;
                if (min < max) return false;              
            }

            for (int i = min; i != max; i += step)
            {
                int x = axis == 0 ? i : startX;
                int y = axis == 1 ? i : startY;
                int z = axis == 2 ? i : startZ;
                BlobSection section = GetSection(x, y, z);
                if (section != s_ZeroSection)
                {
                    bool result = axis == 0 ? CalcSign(section, pos, fY, fZ)
                                : axis == 1 ? CalcSign(section, fX, pos, fZ)
                                : CalcSign(section, fX, fY, pos);
                    if (result == false)
                    {
                        BlobSection seedSection = section;
                        int seedI;
                        if (step < 0)
                        {
                            seedI = i;                
                        }
                        else
                        {
                            seedI = i - step;
                            if ((seedI < 0) || (seedI > size))
                            {
                                section.PushSeed(MakeXYZ(x, y, z));
                                return true;
                            }
                            int mask = (i ^ seedI) & ~SECTION_X_MASK;           
                            if (mask != 0)
                            {
                                int sx = axis == 0 ? seedI : startX;
                                int sy = axis == 1 ? seedI : startY;
                                int sz = axis == 2 ? seedI : startZ;
                                seedSection = GetSection(sx, sy, sz);
                                if (seedSection == s_ZeroSection)
                                {
                                    section.PushSeed(MakeXYZ(x, y, z));
                                    return true;
                                }
                            }
                        }
                        int seedX = axis == 0 ? seedI : startX;
                        int seedY = axis == 1 ? seedI : startY;
                        int seedZ = axis == 2 ? seedI : startZ;
                        seedSection.PushSeed(MakeXYZ(seedX, seedY, seedZ));
                        return true;
                    }
                }
                pos += m_fCubeWidth * step;
            }
            return false;
        }

        bool SeedSurface(Vector3 center, bool largerSeeding)
        {
            Vector3 localCenter = (center - m_OuterBBMins) * m_fOneOverCubeWidth;
            int startX = Round(localCenter.x);
            int startY = Round(localCenter.y);
            int startZ = Round(localCenter.z);
            int maxIterations = m_nFieldCalcSteps + 2;
            if (largerSeeding)
            {
                maxIterations += 16;     
            }

            float fX = (startX * m_fCubeWidth) + m_OuterBBMins.x;
            float fY = (startY * m_fCubeWidth) + m_OuterBBMins.y;
            float fZ = (startZ * m_fCubeWidth) + m_OuterBBMins.z;
            if (SeedAxis(0, -1, startX, startY, startZ, maxIterations, fX, fY, fZ)) return true;
            if (SeedAxis(1, -1, startX, startY, startZ, maxIterations, fX, fY, fZ)) return true;
            if (SeedAxis(2, -1, startX, startY, startZ, maxIterations, fX, fY, fZ)) return true;
            if (SeedAxis(0, +1, startX, startY, startZ, maxIterations, fX, fY, fZ)) return true;
            if (SeedAxis(1, +1, startX, startY, startZ, maxIterations, fX, fY, fZ)) return true;
            if (SeedAxis(2, +1, startX, startY, startZ, maxIterations, fX, fY, fZ)) return true;
            return false;
        }

        void SeedSurface()
        {
            bool seeded = false;
            for (int i = 0; i < m_nNumberOfParticles; i++)
            {
                seeded |= SeedSurface(m_Particles[i].Center, false);
            }
            if (seeded == false)
            {
                for (int i = 0; i < m_nNumberOfParticles; i++)
                {
                    SeedSurface(m_Particles[i].Center, true);
                }
            }
        }

        sealed class SectionSorter : IComparer<BlobSection>
        {
            public int Axis0, Axis1, Axis2;

            static int Get(BlobSection s, int axis) => axis == 0 ? s.X : axis == 1 ? s.Y : s.Z;

            public int Compare(BlobSection a, BlobSection b)
            {
                int diff = Get(a, Axis0) - Get(b, Axis0);
                if (diff != 0) return diff;
                diff = Get(a, Axis1) - Get(b, Axis1);
                if (diff != 0) return diff;
                return Get(a, Axis2) - Get(b, Axis2);
            }
        }

        static readonly int[,] s_SortCombinations =
        {
            { 2, 1, 0 },           
            { 2, 0, 1 },           
            { 0, 1, 2 },            
            { 0, 2, 1 },           
            { 1, 2, 0 },           
            { 0, 1, 2 },            
            { 1, 0, 2 },           
            { 0, 1, 2 },           
        };

        void SortSections()
        {
            int minX = int.MaxValue, maxX = int.MinValue;
            int minY = int.MaxValue, maxY = int.MinValue;
            int minZ = int.MaxValue, maxZ = int.MinValue;
            for (int i = 0; i < m_nCurrentCacheSection; ++i)
            {
                BlobSection section = m_CacheSections[i];
                minX = Math.Min(minX, section.X);
                maxX = Math.Max(maxX, section.X);
                minY = Math.Min(minY, section.Y);
                maxY = Math.Max(maxY, section.Y);
                minZ = Math.Min(minZ, section.Z);
                maxZ = Math.Max(maxZ, section.Z);
            }
            int diffX = maxX - minX;
            int diffY = maxY - minY;
            int diffZ = maxZ - minY;          
            int index = diffX > diffY ? 1 : 0;
            index |= diffX > diffZ ? 2 : 0;
            index |= diffY > diffZ ? 4 : 0;

            m_Sorter.Axis0 = s_SortCombinations[index, 0];
            m_Sorter.Axis1 = s_SortCombinations[index, 1];
            m_Sorter.Axis2 = s_SortCombinations[index, 2];
            if (m_nCurrentCacheSection > 3)
            {
                m_CacheSections.Sort(1, m_nCurrentCacheSection - 1, m_Sorter);
            }
            for (int i = 1; i < m_nCurrentCacheSection; ++i)
            {
                BlobSection section = m_CacheSections[i];
                m_nSectionIndices[GetSectionArrayIndex(section.X, section.Y, section.Z)] = (short)i;
                section.SectionIndex = i;
            }
        }

        void StartRenderSlices()
        {
            if (m_nNumberOfParticles == 0)
            {
                return;
            }
            m_bPolygonizationEnabled = true;
            m_JobSectionStack.Clear();
            m_GlobalSectionStack.Clear();
            for (int j = 1; j < m_nCurrentCacheSection; ++j)
            {
                BlobSection section = m_CacheSections[j];
                if (section.SeedCount != 0)
                {
                    section.OnAStack = true;
                    m_JobSectionStack.Push(j);
                }
            }

            ExecuteSections(m_JobSectionStack, m_GlobalSectionStack);
            for (;;)
            {
                bool workRemaining = ExecuteSections(m_GlobalSectionStack, m_JobSectionStack);
                workRemaining |= ExecuteSections(m_JobSectionStack, m_GlobalSectionStack);
                if (workRemaining == false)
                {
                    break;
                }
            }
        }

        bool TryLock(BlobSection section)
        {
            if (section.Init == false)
            {
                section.Initialize();
            }
            return true;
        }

        bool ExecuteSections(Stack<int> sourceSectionStack, Stack<int> destinationSectionStack)
        {
            bool workRemaining = false;
            while (sourceSectionStack.Count > 0)
            {
                int sectionIndex = sourceSectionStack.Pop();
                BlobSection section = m_CacheSections[sectionIndex];
                TryLock(section);
                section.OnAStack = false;
                if (section.SeedCount != 0)
                {
                    m_JobCache.RenderSection(section);
                    workRemaining = true;         
                }
                workRemaining |= CrawlOneSection(section, destinationSectionStack);
            }
            return workRemaining;
        }

        static void SeedFromFlags(int x, int y, int z, int axis, ulong flags, BlobSection destinationSection)
        {
            while (flags != 0)
            {
                int bit = TrailingZeroCount(flags);
                flags &= flags - 1;
                int i = bit >> 3;
                int b = bit & 7;
                int xyz;
                switch (axis)
                {
                    case 0: xyz = MakeXYZ(x, y + i, z + b); break;      
                    case 1: xyz = MakeXYZ(x + i, y, z + b); break;      
                    default: xyz = MakeXYZ(x + i, y + b, z); break;     
                }
                destinationSection.PushSeed(xyz);
            }
        }

        static int TrailingZeroCount(ulong v)
        {
            int n = 0;
            while ((v & 1UL) == 0)
            {
                v >>= 1;
                ++n;
            }
            return n;
        }

        void CrawlFace(ref ulong flags, int x, int y, int z, bool inRange, int axis, Stack<int> destinationSectionStack)
        {
            if (inRange)
            {
                int outSectionIndex = GetSectionIndex(x, y, z);
                if (outSectionIndex != 0)
                {
                    BlobSection neighbor = m_CacheSections[outSectionIndex];
                    TryLock(neighbor);
                    SeedFromFlags(x, y, z, axis, flags, neighbor);
                    if (neighbor.OnAStack == false)
                    {
                        neighbor.OnAStack = true;
                        destinationSectionStack.Push(outSectionIndex);
                    }
                }
            }
            flags = 0;        
        }

        bool CrawlOneSection(BlobSection section, Stack<int> destinationSectionStack)
        {
            bool workRemaining = false;
            if (section.SectionXM != 0)
            {
                workRemaining = true;
                int x = section.X - 1;
                CrawlFace(ref section.SectionXM, x, section.Y, section.Z, x >= 0, 0, destinationSectionStack);
            }
            if (section.SectionXP != 0)
            {
                workRemaining = true;
                int x = section.X + SECTION_X_SIZE;
                CrawlFace(ref section.SectionXP, x, section.Y, section.Z, x < X_SIZE, 0, destinationSectionStack);
            }
            if (section.SectionYM != 0)
            {
                workRemaining = true;
                int y = section.Y - 1;
                CrawlFace(ref section.SectionYM, section.X, y, section.Z, y >= 0, 1, destinationSectionStack);
            }
            if (section.SectionYP != 0)
            {
                workRemaining = true;
                int y = section.Y + SECTION_Y_SIZE;
                CrawlFace(ref section.SectionYP, section.X, y, section.Z, y < Y_SIZE, 1, destinationSectionStack);
            }
            if (section.SectionZM != 0)
            {
                workRemaining = true;
                int z = section.Z - 1;
                CrawlFace(ref section.SectionZM, section.X, section.Y, z, z >= 0, 2, destinationSectionStack);
            }
            if (section.SectionZP != 0)
            {
                workRemaining = true;
                int z = section.Z + SECTION_Z_SIZE;
                CrawlFace(ref section.SectionZP, section.X, section.Y, z, z < Z_SIZE, 2, destinationSectionStack);
            }
            return workRemaining;
        }
    }
}
