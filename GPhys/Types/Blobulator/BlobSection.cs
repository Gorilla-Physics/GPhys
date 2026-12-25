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
using static GPhys.Types.Blobulator.BlobulatorDefines;

namespace GPhys.Types.Blobulator
{
    public sealed class BlobSection
    {
        public const int SEED_LIST_SIZE = 64;
        public const int BUCKETS_PER_SECTION_X = (SECTION_X_SIZE / BUCKET_FACTOR) + 1;
        public const int BUCKETS_PER_SECTION_Y = (SECTION_Y_SIZE / BUCKET_FACTOR) + 1;
        public const int BUCKETS_PER_SECTION_Z = (SECTION_Z_SIZE / BUCKET_FACTOR) + 1;
        public const int NUMBER_OF_BUCKETS_IN_SECTION = BUCKETS_PER_SECTION_X * BUCKETS_PER_SECTION_Y * BUCKETS_PER_SECTION_Z;
        public const int MAX_NUMBER_OF_PARTICLES_IN_SECTION = 256;
        public const sbyte EMPTY_CORNER = -1;

        public ulong SectionXM, SectionXP, SectionYM, SectionYP, SectionZM, SectionZP;

        public readonly byte[] InternalDoneState = new byte[SECTION_X_SIZE * SECTION_Y_SIZE];

        public readonly int[] SeedList = new int[SEED_LIST_SIZE];
        public int SeedCount;

        public int X, Y, Z;
        public bool Init;
        public int SectionIndex;
        public bool OnAStack;

        public readonly sbyte[] CornerIndices = new sbyte[NUMBER_OF_BUCKETS_IN_SECTION];

        public int NumberOfParticles;
        public readonly byte[] ParticleIndices = new byte[MAX_NUMBER_OF_PARTICLES_IN_SECTION];

        public BlobSection()
        {
            ClearCrawlingState();
            ClearDoneState();
        }

        public void PushSeed(int xyz)
        {
            if (SeedCount < SEED_LIST_SIZE)
            {
                SeedList[SeedCount++] = xyz;
            }
        }

        public void ResetXYZ(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
            Init = false;                     
            NumberOfParticles = 0;
            SeedCount = 0;
        }

        public void ClearDoneState()
        {
            System.Array.Clear(InternalDoneState, 0, InternalDoneState.Length);
        }

        public void ClearCrawlingState()
        {
            SectionXM = SectionXP = SectionYM = SectionYP = SectionZM = SectionZP = 0;
        }

        public void Initialize()
        {
            Init = true;
            ClearDoneState();
            ClearCrawlingState();
            for (int i = 0; i < CornerIndices.Length; ++i)
            {
                CornerIndices[i] = EMPTY_CORNER;
            }
        }

        public static int GetBucketIndexX(int x) => x * (BUCKETS_PER_SECTION_Y * BUCKETS_PER_SECTION_Z);
        public static int GetBucketIndexY(int y) => y * BUCKETS_PER_SECTION_Z;
        public static int GetBucketIndexZ(int z) => z;
    }

    public sealed class BlobSectionPool
    {
        public int MaxPooledSections = 4000;
        public int FreePerFrame = 15;

        readonly Stack<BlobSection> m_Pool = new Stack<BlobSection>();
        int m_nLastFrame = -1;
        int m_nLowWaterMark;

        public int PooledCount => m_Pool.Count;

        public BlobSection Acquire()
        {
            BlobSection section = m_Pool.Count > 0 ? m_Pool.Pop() : new BlobSection();
            if (m_Pool.Count < m_nLowWaterMark)
            {
                m_nLowWaterMark = m_Pool.Count;
            }
            return section;
        }

        public void Release(BlobSection section)
        {
            if (m_Pool.Count < MaxPooledSections)
            {
                m_Pool.Push(section);
            }
        }

        public void FrameUpdate(int frame)
        {
            if (frame == m_nLastFrame)
            {
                return;
            }
            m_nLastFrame = frame;
            int toFree = System.Math.Min(FreePerFrame, m_nLowWaterMark);
            for (int i = 0; (i < toFree) && (m_Pool.Count > 0); ++i)
            {
                m_Pool.Pop();
            }
            m_nLowWaterMark = m_Pool.Count;
        }
    }
}
