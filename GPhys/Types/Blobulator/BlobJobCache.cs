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
using static GPhys.Types.Blobulator.BlobulatorDefines;

namespace GPhys.Types.Blobulator
{
    public sealed class BlobJobCache
    {
        public const int NUM_CORNERS_GROUP_ALLOCATED = 64;
        public const int NUM_CORNERINFOS_PER_CORNER_GROUP = 8;
        const int NUM_CORNERS = NUM_CORNERS_GROUP_ALLOCATED * NUM_CORNERINFOS_PER_CORNER_GROUP;

        const int STACK_SIZE_XYZ = SECTION_X_SIZE * SECTION_Y_SIZE * SECTION_Z_SIZE;

        readonly float[] m_NormalX = new float[NUM_CORNERS];
        readonly float[] m_NormalY = new float[NUM_CORNERS];
        readonly float[] m_NormalZ = new float[NUM_CORNERS];
        readonly float[] m_Value = new float[NUM_CORNERS];
        readonly int[] m_EdgeTime = new int[NUM_CORNERS * 3];
        readonly int[] m_EdgeId = new int[NUM_CORNERS * 3];
        readonly int[] m_GroupSectionIndex = new int[NUM_CORNERS_GROUP_ALLOCATED];
        readonly int[] m_GroupBucketIndex = new int[NUM_CORNERS_GROUP_ALLOCATED];
        readonly int[] m_GroupX = new int[NUM_CORNERS_GROUP_ALLOCATED];
        readonly int[] m_GroupY = new int[NUM_CORNERS_GROUP_ALLOCATED];
        readonly int[] m_GroupZ = new int[NUM_CORNERS_GROUP_ALLOCATED];

        readonly int[] m_Stack = new int[STACK_SIZE_XYZ];
        readonly int[] m_CubeCorners = new int[8];

        readonly BlobPortalMatrix[] m_PortalMatrices = new BlobPortalMatrix[MAX_NUMBER_OF_EXCLUSION_MATRICES];
        readonly BlobPortalMatrix[] m_InvertedPortalMatrices = new BlobPortalMatrix[MAX_NUMBER_OF_EXCLUSION_MATRICES];
        int m_nNumberOfMatrices;

        float m_OuterBBMinsX, m_OuterBBMinsY, m_OuterBBMinsZ;
        float m_fCubeWidth;
        float m_fThreshold;
        float m_fScalerSq;
        float m_fCutoffRSq;
        ImpParticle[] m_pParticles;
        int m_nMarginNCubes;
        bool m_bPolygonizationEnabled;
        bool m_bTileMode;
        uint m_nCurrentCornerIndex;
        int m_nCurTime;

        public BlobMeshBuffer Output;

        public void SetConstants(float scalerSq, float cutoffRSq, float threshold)
        {
            m_fScalerSq = scalerSq;
            m_fCutoffRSq = cutoffRSq;
            m_fThreshold = threshold;
        }

        public void SetPortalMatrices(BlobPortalMatrix[] matrices, int numberOfMatrices)
        {
            if (numberOfMatrices > MAX_NUMBER_OF_EXCLUSION_MATRICES)
            {
                numberOfMatrices = MAX_NUMBER_OF_EXCLUSION_MATRICES;
            }
            if (matrices == null)
            {
                numberOfMatrices = 0;
            }
            m_nNumberOfMatrices = numberOfMatrices;
            for (int i = 0; i < numberOfMatrices; ++i)
            {
                m_PortalMatrices[i] = matrices[i];
                m_InvertedPortalMatrices[i] = matrices[i].Inverted();
            }
        }

        public void BeginFrame()
        {
            m_nCurTime = 1;
        }

        public void ResetBetweenFrames(Vector3 outerBBMins, float cubeWidth, float threshold, ImpParticle[] particles, int marginNCubes, bool polygonizationEnabled, bool tileMode)
        {
            m_OuterBBMinsX = outerBBMins.x;
            m_OuterBBMinsY = outerBBMins.y;
            m_OuterBBMinsZ = outerBBMins.z;
            m_fCubeWidth = cubeWidth;
            m_fThreshold = threshold;
            m_pParticles = particles;
            m_nMarginNCubes = marginNCubes;
            m_bPolygonizationEnabled = polygonizationEnabled;
            m_bTileMode = tileMode;
            for (int i = 0; i < NUM_CORNERS_GROUP_ALLOCATED; ++i)
            {
                m_GroupSectionIndex[i] = 0;
                m_GroupBucketIndex[i] = -1;
                m_GroupX[i] = -1;
                m_GroupY[i] = -1;
                m_GroupZ[i] = -1;
            }
            m_nCurrentCornerIndex = 1;
        }

        void Calculate(BlobSection section, int group, int x, int y, int z)
        {
            float cw = m_fCubeWidth;
            float x0 = cw * x + m_OuterBBMinsX;
            float y0 = cw * y + m_OuterBBMinsY;
            float z0 = cw * z + m_OuterBBMinsZ;
            float x1 = x0 + cw;
            float y1 = y0 + cw;
            float z1 = z0 + cw;

            float scalerSq = m_fScalerSq;
            float cutoffRSq = m_fCutoffRSq;
            int baseCorner = group * NUM_CORNERINFOS_PER_CORNER_GROUP;

            for (int k = 0; k < 8; ++k)
            {
                m_NormalX[baseCorner + k] = 0.0f;
                m_NormalY[baseCorner + k] = 0.0f;
                m_NormalZ[baseCorner + k] = 0.0f;
                m_Value[baseCorner + k] = -m_fThreshold;
            }

            ImpParticle[] particles = m_pParticles;
            int numParticles = section.NumberOfParticles;
            byte[] indices = section.ParticleIndices;
            for (int i = 0; i < numParticles; ++i)
            {
                ref ImpParticle p = ref particles[indices[i]];
                float pRSq = p.FieldRScaleSq;
                float dx0 = x0 - p.Center.x, dx1 = x1 - p.Center.x;
                float dy0 = y0 - p.Center.y, dy1 = y1 - p.Center.y;
                float dz0 = z0 - p.Center.z, dz1 = z1 - p.Center.z;
                float dx0Sq = dx0 * dx0, dx1Sq = dx1 * dx1;
                float dy0Sq = dy0 * dy0, dy1Sq = dy1 * dy1;
                float dz0Sq = dz0 * dz0, dz1Sq = dz1 * dz1;

                for (int k = 0; k < 8; ++k)
                {
                    bool bx = (k & X_FLAG) != 0;
                    bool by = (k & Y_FLAG) != 0;
                    bool bz = (k & Z_FLAG) != 0;
                    float rSq = ((bx ? dx1Sq : dx0Sq) + (by ? dy1Sq : dy0Sq) + (bz ? dz1Sq : dz0Sq)) * pRSq;
                    if (cutoffRSq >= rSq)
                    {
                        rSq *= scalerSq;
                        float f = (rSq * rSq + 0.25f) - rSq;
                        int c = baseCorner + k;
                        m_NormalX[c] += (bx ? dx1 : dx0) * f;
                        m_NormalY[c] += (by ? dy1 : dy0) * f;
                        m_NormalZ[c] += (bz ? dz1 : dz0) * f;
                        m_Value[c] += f;
                    }
                }
            }

            int edgeBase = baseCorner * 3;
            for (int i = 0; i < NUM_CORNERINFOS_PER_CORNER_GROUP * 3; ++i)
            {
                m_EdgeTime[edgeBase + i] = 0;
            }
        }

        int FindNewCornerInfo(BlobSection section, int x, int y, int z, int bucketIndex)
        {
            uint offset = m_nCurrentCornerIndex++;           
            for (int probes = 0; probes < NUM_CORNERS_GROUP_ALLOCATED; ++probes)
            {
                offset %= NUM_CORNERS_GROUP_ALLOCATED;
                if (offset == 0)
                {
                    offset = 1;               
                }
                if (section.SectionIndex != m_GroupSectionIndex[offset])
                {
                    break;
                }
                int diffX = FastAbs(x - m_GroupX[offset]);
                int diffY = FastAbs(y - m_GroupY[offset]);
                int diffZ = FastAbs(z - m_GroupZ[offset]);
                if ((diffX | diffY | diffZ) >= 2 * BUCKET_FACTOR)
                {
                    break;
                }
                offset += 11;
            }
            offset %= NUM_CORNERS_GROUP_ALLOCATED;                   
            if (offset == 0)
            {
                offset = 1;
            }
            section.CornerIndices[bucketIndex] = (sbyte)offset;
            m_GroupSectionIndex[offset] = section.SectionIndex;
            m_GroupBucketIndex[offset] = bucketIndex;
            m_GroupX[offset] = x;
            m_GroupY[offset] = y;
            m_GroupZ[offset] = z;
            return (int)offset;
        }

        int RetrieveCorner(BlobSection section, int x, int y, int z, int bucketIndex)
        {
            int cornerIndex = section.CornerIndices[bucketIndex];
            if (cornerIndex != BlobSection.EMPTY_CORNER)
            {
                if (m_GroupSectionIndex[cornerIndex] == section.SectionIndex && m_GroupBucketIndex[cornerIndex] == bucketIndex)
                {
                    return cornerIndex;
                }
            }
            int group = FindNewCornerInfo(section, x, y, z, bucketIndex);
            Calculate(section, group, x, y, z);
            return group;
        }

        static bool IsPointInBox(float x, float y, float z)
        {
            return !(x > g_ExclusionXMax || y > g_ExclusionYMax || z > g_ExclusionZMax ||
                     x < g_ExclusionXMin || y < g_ExclusionYMin || z < g_ExclusionZMin);
        }

        public static void PortalBoxProjection(BlobPortalMatrix[] matrices, BlobPortalMatrix[] invMatrices, int count, ref float px, ref float py, ref float pz)
        {
            float ox = px, oy = py, oz = pz;
            for (int i = 0; i < count; ++i)
            {
                ref BlobPortalMatrix inv = ref invMatrices[i];
                float lx = ox * inv.M00 + oy * inv.M01 + oz * inv.M02 + inv.M03;
                float ly = ox * inv.M10 + oy * inv.M11 + oz * inv.M12 + inv.M13;
                float lz = ox * inv.M20 + oy * inv.M21 + oz * inv.M22 + inv.M23;
                if (IsPointInBox(lx, ly, lz))
                {
                    ref BlobPortalMatrix m = ref matrices[i];
                    px = ly * m.M01 + lz * m.M02 + m.M03;
                    py = ly * m.M11 + lz * m.M12 + m.M13;
                    pz = ly * m.M21 + lz * m.M22 + m.M23;
                }
            }
        }

        public void PortalBoxProjection(ref float px, ref float py, ref float pz)
        {
            PortalBoxProjection(m_PortalMatrices, m_InvertedPortalMatrices, m_nNumberOfMatrices, ref px, ref py, ref pz);
        }

        void CalcVertex(float px, float py, float pz, int axis, int c0, int c1)
        {
            float v0 = m_Value[c0];
            float v1 = m_Value[c1];
            float pct = v0 / (v0 - v1);
            float omPct = 1.0f - pct;
            float nx = m_NormalX[c0] * omPct + m_NormalX[c1] * pct;
            float ny = m_NormalY[c0] * omPct + m_NormalY[c1] * pct;
            float nz = m_NormalZ[c0] * omPct + m_NormalZ[c1] * pct;
            float lenSq = nx * nx + ny * ny + nz * nz;
            float rcp = lenSq > 0.0f ? 1.0f / Mathf.Sqrt(lenSq) : 0.0f;
            nx *= rcp;
            ny *= rcp;
            nz *= rcp;

            float step = m_fCubeWidth * pct;
            if (axis == 0) px += step;
            else if (axis == 1) py += step;
            else pz += step;

            if (m_nNumberOfMatrices != 0)
            {
                PortalBoxProjection(ref px, ref py, ref pz);
            }

            Output.AddVertex(px, py, pz, nx, ny, nz);
        }

        public bool RenderSection(BlobSection section)
        {
            int[] stack = m_Stack;
            int sp = 0;
            int[] cubeCorners = m_CubeCorners;
            sbyte[] drawTable = BlobulatorTables.DrawTable;
            byte[] crawlTable = BlobulatorTables.CrawlTable;
            byte[] doneState = section.InternalDoneState;
            BlobMeshBuffer output = Output;

            for (;;)
            {
                if (section.SeedCount == 0)
                {
                    break;
                }
                int temp = section.SeedList[--section.SeedCount];
                int x = XYZ_GetX(temp);
                int y = XYZ_GetY(temp);
                int z = XYZ_GetZ(temp);

                {
                    int doneIndex = ((x & SECTION_X_MASK) << SECTION_Y_POWER_OF_2) | (y & SECTION_Y_MASK);
                    byte flag = (byte)(1 << (z & SECTION_Z_MASK));
                    byte parsedState = doneState[doneIndex];
                    if ((parsedState & flag) != 0)
                    {
                        continue;
                    }
                    doneState[doneIndex] = (byte)(parsedState | flag);
                }

                for (;;)
                {
                    int x1 = x + 1;
                    int y1 = y + 1;
                    int z1 = z + 1;

                    bool polygonizeCube = m_bPolygonizationEnabled;
                    if (m_bTileMode)
                    {
                        if (x < m_nMarginNCubes || x >= X_SIZE - m_nMarginNCubes ||
                            y < m_nMarginNCubes || y >= Y_SIZE - m_nMarginNCubes ||
                            z < m_nMarginNCubes || z >= Z_SIZE - m_nMarginNCubes)
                        {
                            polygonizeCube = false;
                        }
                    }

                    int cubeFlags;
                    {
                        int maskedX = x & ~1;
                        int maskedXp1 = x1 & ~1;
                        int maskedY = y & ~1;
                        int maskedYp1 = y1 & ~1;
                        int maskedZ = z & ~1;
                        int maskedZp1 = z1 & ~1;

                        int indexX = BlobSection.GetBucketIndexX((x - section.X) / BUCKET_FACTOR);
                        int indexXp1 = BlobSection.GetBucketIndexX((x1 - section.X) / BUCKET_FACTOR);
                        int indexY = BlobSection.GetBucketIndexY((y - section.Y) / BUCKET_FACTOR);
                        int indexYp1 = BlobSection.GetBucketIndexY((y1 - section.Y) / BUCKET_FACTOR);
                        int indexZ = BlobSection.GetBucketIndexZ((z - section.Z) / BUCKET_FACTOR);
                        int indexZp1 = BlobSection.GetBucketIndexZ((z1 - section.Z) / BUCKET_FACTOR);

                        int offsetXYZ = GetCornerIndexFromXYZ(x, y, z);
                        int c;

                        c = RetrieveCorner(section, maskedX, maskedY, maskedZ, indexX + indexY + indexZ) * NUM_CORNERINFOS_PER_CORNER_GROUP + offsetXYZ;
                        cubeCorners[0] = c;
                        cubeFlags = m_Value[c] < 0.0f ? 0x01 : 0;

                        c = RetrieveCorner(section, maskedX, maskedY, maskedZp1, indexX + indexY + indexZp1) * NUM_CORNERINFOS_PER_CORNER_GROUP + (offsetXYZ ^ Z_FLAG);
                        cubeCorners[1] = c;
                        cubeFlags |= m_Value[c] < 0.0f ? 0x02 : 0;

                        c = RetrieveCorner(section, maskedX, maskedYp1, maskedZ, indexX + indexYp1 + indexZ) * NUM_CORNERINFOS_PER_CORNER_GROUP + (offsetXYZ ^ Y_FLAG);
                        cubeCorners[2] = c;
                        cubeFlags |= m_Value[c] < 0.0f ? 0x04 : 0;

                        c = RetrieveCorner(section, maskedX, maskedYp1, maskedZp1, indexX + indexYp1 + indexZp1) * NUM_CORNERINFOS_PER_CORNER_GROUP + (offsetXYZ ^ (Y_FLAG | Z_FLAG));
                        cubeCorners[3] = c;
                        cubeFlags |= m_Value[c] < 0.0f ? 0x08 : 0;

                        c = RetrieveCorner(section, maskedXp1, maskedY, maskedZ, indexXp1 + indexY + indexZ) * NUM_CORNERINFOS_PER_CORNER_GROUP + (offsetXYZ ^ X_FLAG);
                        cubeCorners[4] = c;
                        cubeFlags |= m_Value[c] < 0.0f ? 0x10 : 0;

                        c = RetrieveCorner(section, maskedXp1, maskedY, maskedZp1, indexXp1 + indexY + indexZp1) * NUM_CORNERINFOS_PER_CORNER_GROUP + (offsetXYZ ^ (X_FLAG | Z_FLAG));
                        cubeCorners[5] = c;
                        cubeFlags |= m_Value[c] < 0.0f ? 0x20 : 0;

                        c = RetrieveCorner(section, maskedXp1, maskedYp1, maskedZ, indexXp1 + indexYp1 + indexZ) * NUM_CORNERINFOS_PER_CORNER_GROUP + (offsetXYZ ^ (X_FLAG | Y_FLAG));
                        cubeCorners[6] = c;
                        cubeFlags |= m_Value[c] < 0.0f ? 0x40 : 0;

                        c = RetrieveCorner(section, maskedXp1, maskedYp1, maskedZp1, indexXp1 + indexYp1 + indexZp1) * NUM_CORNERINFOS_PER_CORNER_GROUP + (offsetXYZ ^ (X_FLAG | Y_FLAG | Z_FLAG));
                        cubeCorners[7] = c;
                        cubeFlags |= m_Value[c] < 0.0f ? 0x80 : 0;
                    }

                    int adjacentVoxels = crawlTable[cubeFlags];
                    if ((adjacentVoxels & LEFT_FACE) != 0)
                    {
                        if (x > 0)
                        {
                            int maskY = y & SECTION_Y_MASK;
                            byte flag = DynamicShift(z & SECTION_Z_MASK);
                            if ((x & SECTION_X_MASK) == 0)
                            {
                                section.SectionXM |= (ulong)flag << (maskY * 8);            
                            }
                            else
                            {
                                int di = (((x - 1) & SECTION_X_MASK) << SECTION_Y_POWER_OF_2) | maskY;
                                byte parsedState = doneState[di];
                                if ((parsedState & flag) == 0)
                                {
                                    doneState[di] = (byte)(parsedState | flag);
                                    stack[sp++] = MakeXYZ(x - 1, y, z);
                                }
                            }
                        }
                    }
                    if ((adjacentVoxels & RIGHT_FACE) != 0)
                    {
                        int maskY = y & SECTION_Y_MASK;
                        byte flag = DynamicShift(z & SECTION_Z_MASK);
                        if ((x & SECTION_X_MASK) == SECTION_X_MASK)
                        {
                            section.SectionXP |= (ulong)flag << (maskY * 8);
                        }
                        else
                        {
                            int di = ((x1 & SECTION_X_MASK) << SECTION_Y_POWER_OF_2) | maskY;
                            byte parsedState = doneState[di];
                            if ((parsedState & flag) == 0)
                            {
                                doneState[di] = (byte)(parsedState | flag);
                                stack[sp++] = MakeXYZ(x1, y, z);
                            }
                        }
                    }
                    if ((adjacentVoxels & BOT_FACE) != 0)
                    {
                        if (y > 0)
                        {
                            if ((y & SECTION_Y_MASK) == 0)
                            {
                                int maskX = x & SECTION_X_MASK;
                                byte flag = DynamicShift(z & SECTION_Z_MASK);
                                section.SectionYM |= (ulong)flag << (maskX * 8);
                            }
                            else
                            {
                                int maskY = (y - 1) & SECTION_Y_MASK;
                                byte flag = DynamicShift(z & SECTION_Z_MASK);
                                int di = ((x & SECTION_X_MASK) << SECTION_Y_POWER_OF_2) | maskY;
                                byte parsedState = doneState[di];
                                if ((parsedState & flag) == 0)
                                {
                                    doneState[di] = (byte)(parsedState | flag);
                                    stack[sp++] = MakeXYZ(x, y - 1, z);
                                }
                            }
                        }
                    }
                    if ((adjacentVoxels & TOP_FACE) != 0)
                    {
                        if ((y & SECTION_Y_MASK) == SECTION_Y_MASK)
                        {
                            int maskX = x & SECTION_X_MASK;
                            byte flag = DynamicShift(z & SECTION_Z_MASK);
                            section.SectionYP |= (ulong)flag << (maskX * 8);
                        }
                        else
                        {
                            int maskY = y1 & SECTION_Y_MASK;
                            byte flag = DynamicShift(z & SECTION_Z_MASK);
                            int di = ((x & SECTION_X_MASK) << SECTION_Y_POWER_OF_2) | maskY;
                            byte parsedState = doneState[di];
                            if ((parsedState & flag) == 0)
                            {
                                doneState[di] = (byte)(parsedState | flag);
                                stack[sp++] = MakeXYZ(x, y1, z);
                            }
                        }
                    }
                    if ((adjacentVoxels & FAR_FACE) != 0)
                    {
                        if (z > 0)
                        {
                            if ((z & SECTION_Z_MASK) == 0)
                            {
                                int maskX = x & SECTION_X_MASK;
                                byte flag = DynamicShift(y & SECTION_Y_MASK);
                                section.SectionZM |= (ulong)flag << (maskX * 8);
                            }
                            else
                            {
                                int maskY = y & SECTION_Y_MASK;
                                byte flag = DynamicShift((z - 1) & SECTION_Z_MASK);
                                int di = ((x & SECTION_X_MASK) << SECTION_Y_POWER_OF_2) | maskY;
                                byte parsedState = doneState[di];
                                if ((parsedState & flag) == 0)
                                {
                                    doneState[di] = (byte)(parsedState | flag);
                                    stack[sp++] = MakeXYZ(x, y, z - 1);
                                }
                            }
                        }
                    }
                    if ((adjacentVoxels & NEAR_FACE) != 0)
                    {
                        if ((z & SECTION_Z_MASK) == SECTION_Z_MASK)
                        {
                            int maskX = x & SECTION_X_MASK;
                            byte flag = DynamicShift(y & SECTION_Y_MASK);
                            section.SectionZP |= (ulong)flag << (maskX * 8);
                        }
                        else
                        {
                            int maskY = y & SECTION_Y_MASK;
                            byte flag = DynamicShift(z1 & SECTION_Z_MASK);
                            int di = ((x & SECTION_X_MASK) << SECTION_Y_POWER_OF_2) | maskY;
                            byte parsedState = doneState[di];
                            if ((parsedState & flag) == 0)
                            {
                                doneState[di] = (byte)(parsedState | flag);
                                stack[sp++] = MakeXYZ(x, y, z1);
                            }
                        }
                    }

                    if (polygonizeCube && !output.IsFull)
                    {
                        float cw = m_fCubeWidth;
                        float px0 = cw * x + m_OuterBBMinsX;
                        float py0 = cw * y + m_OuterBBMinsY;
                        float pz0 = cw * z + m_OuterBBMinsZ;
                        float px1 = px0 + cw;
                        float py1 = py0 + cw;
                        float pz1 = pz0 + cw;

                        int table = cubeFlags * BlobulatorTables.DrawTableStride;
                        int edgeIndex = drawTable[table++];
                        while (edgeIndex != -1)
                        {
                            int corner1, corner2, axis, slot;
                            float cx, cy, cz;
                            switch (edgeIndex)
                            {
                                default:
                                case 0: corner1 = cubeCorners[0]; corner2 = cubeCorners[1]; axis = 2; slot = 2; cx = px0; cy = py0; cz = pz0; break;
                                case 1: corner1 = cubeCorners[0]; corner2 = cubeCorners[2]; axis = 1; slot = 1; cx = px0; cy = py0; cz = pz0; break;
                                case 2: corner1 = cubeCorners[1]; corner2 = cubeCorners[3]; axis = 1; slot = 1; cx = px0; cy = py0; cz = pz1; break;
                                case 3: corner1 = cubeCorners[2]; corner2 = cubeCorners[3]; axis = 2; slot = 2; cx = px0; cy = py1; cz = pz0; break;
                                case 4: corner1 = cubeCorners[0]; corner2 = cubeCorners[4]; axis = 0; slot = 0; cx = px0; cy = py0; cz = pz0; break;
                                case 5: corner1 = cubeCorners[1]; corner2 = cubeCorners[5]; axis = 0; slot = 0; cx = px0; cy = py0; cz = pz1; break;
                                case 6: corner1 = cubeCorners[2]; corner2 = cubeCorners[6]; axis = 0; slot = 0; cx = px0; cy = py1; cz = pz0; break;
                                case 7: corner1 = cubeCorners[3]; corner2 = cubeCorners[7]; axis = 0; slot = 0; cx = px0; cy = py1; cz = pz1; break;
                                case 8: corner1 = cubeCorners[4]; corner2 = cubeCorners[5]; axis = 2; slot = 2; cx = px1; cy = py0; cz = pz0; break;
                                case 9: corner1 = cubeCorners[4]; corner2 = cubeCorners[6]; axis = 1; slot = 1; cx = px1; cy = py0; cz = pz0; break;
                                case 10: corner1 = cubeCorners[5]; corner2 = cubeCorners[7]; axis = 1; slot = 1; cx = px1; cy = py0; cz = pz1; break;
                                case 11: corner1 = cubeCorners[6]; corner2 = cubeCorners[7]; axis = 2; slot = 2; cx = px1; cy = py1; cz = pz0; break;
                            }

                            int id = corner1 * 3 + slot;
                            if (m_EdgeTime[id] != m_nCurTime)
                            {
                                m_EdgeTime[id] = m_nCurTime;
                                m_EdgeId[id] = output.VertexCount;
                                output.AddIndex(output.VertexCount);
                                CalcVertex(cx, cy, cz, axis, corner1, corner2);
                            }
                            else
                            {
                                output.AddIndex(m_EdgeId[id]);
                            }
                            edgeIndex = drawTable[table++];
                        }
                    }

                    if (sp == 0)
                    {
                        break;
                    }
                    int xyz = stack[--sp];
                    x = XYZ_GetX(xyz);
                    y = XYZ_GetY(xyz);
                    z = XYZ_GetZ(xyz);
                }
            }
            return true;
        }

        public void EndTile()
        {
            ++m_nCurTime;
        }
    }
}
