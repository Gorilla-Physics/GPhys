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
    public static class BlobulatorDefines
    {
        public const int X_SIZE = 100;
        public const int Y_SIZE = 100;
        public const int Z_SIZE = 100;
        public const int X_SIZE_P1 = X_SIZE + 1;
        public const int Y_SIZE_P1 = Y_SIZE + 1;
        public const int Z_SIZE_P1 = Z_SIZE + 1;

        public const int MAX_NUMBER_OF_PARTICLES = 256;
        public const int MAX_NUMBER_OF_EXCLUSION_MATRICES = 4;

        public const int BUCKET_FACTOR = 2;

        public const int X_FLAG = 1 << 2;
        public const int Y_FLAG = 1 << 1;
        public const int Z_FLAG = 1 << 0;

        public const int SECTION_X_POWER_OF_2 = 3;
        public const int SECTION_Y_POWER_OF_2 = 3;
        public const int SECTION_Z_POWER_OF_2 = 3;
        public const int SECTION_X_SIZE = 1 << SECTION_X_POWER_OF_2;
        public const int SECTION_Y_SIZE = 1 << SECTION_Y_POWER_OF_2;
        public const int SECTION_Z_SIZE = 1 << SECTION_Z_POWER_OF_2;
        public const int SECTION_X_MASK = SECTION_X_SIZE - 1;
        public const int SECTION_Y_MASK = SECTION_Y_SIZE - 1;
        public const int SECTION_Z_MASK = SECTION_Z_SIZE - 1;
        public const int NUMBER_OF_SECTIONS_IN_X = (X_SIZE + SECTION_X_SIZE - 1) / SECTION_X_SIZE;
        public const int NUMBER_OF_SECTIONS_IN_Y = (Y_SIZE + SECTION_Y_SIZE - 1) / SECTION_Y_SIZE;
        public const int NUMBER_OF_SECTIONS_IN_Z = (Z_SIZE + SECTION_Z_SIZE - 1) / SECTION_Z_SIZE;
        public const int TOTAL_NUMBER_OF_SECTIONS = NUMBER_OF_SECTIONS_IN_X * NUMBER_OF_SECTIONS_IN_Y * NUMBER_OF_SECTIONS_IN_Z;

        public const int LEFT_FACE = 0x01;
        public const int RIGHT_FACE = 0x02;
        public const int BOT_FACE = 0x04;
        public const int TOP_FACE = 0x08;
        public const int FAR_FACE = 0x10;
        public const int NEAR_FACE = 0x20;

        public const float g_ExclusionXMin = -64.0f * 2.0f;
        public const float g_ExclusionXMax = 0.0f;
        public const float g_ExclusionYMin = -32.0f * 2.5f;
        public const float g_ExclusionYMax = 32.0f * 2.5f;
        public const float g_ExclusionZMin = -56.0f * 2.0f;
        public const float g_ExclusionZMax = 56.0f * 2.0f;

        public const int NUMBER_OF_PARTICLES_FOR_SINGLE_PASS = 16;

        public static int MakeXYZ(int x, int y, int z) => x | (y << 8) | (z << 16);
        public static int XYZ_GetX(int xyz) => xyz & 0xff;
        public static int XYZ_GetY(int xyz) => (xyz >> 8) & 0xff;
        public static int XYZ_GetZ(int xyz) => (xyz >> 16) & 0xff;

        public static int GetCornerIndexFromXYZ(int x, int y, int z)
        {
            int offset = (x & 1) * X_FLAG;
            offset |= (y & 1) * Y_FLAG;
            offset |= (z & 1) * Z_FLAG;
            return offset;
        }

        public static int FastAbs(int x)
        {
            int y = x >> 31;
            return (x ^ y) - y;
        }

        public static byte DynamicShift(int index) => (byte)(1 << index);

        public static int GetSectionArrayIndex(int globalX, int globalY, int globalZ)
        {
            int sectionX = globalX >> SECTION_X_POWER_OF_2;
            int sectionY = globalY >> SECTION_Y_POWER_OF_2;
            int sectionZ = globalZ >> SECTION_Z_POWER_OF_2;
            return (((sectionX * NUMBER_OF_SECTIONS_IN_Y) + sectionY) * NUMBER_OF_SECTIONS_IN_Z) + sectionZ;
        }

        const float FLT_EPSILON = 1.192092896e-07f;

        public static int Round(float a) => (int)Math.Round(a, MidpointRounding.ToEven);

        public static int RoundDown(float x)
        {
            x += -0.5f + FLT_EPSILON;
            return (int)Math.Round(x, MidpointRounding.ToEven);
        }

        public static int RoundUp(float x)
        {
            x += 0.5f + FLT_EPSILON;
            return (int)Math.Round(x, MidpointRounding.ToEven);
        }
    }

    public static class SourceUnits
    {
        public const float MetersPerUnit = 0.019f;
        public const float UnitsPerMeter = 1.0f / MetersPerUnit;

        public static float ToSource(float meters) => meters * UnitsPerMeter;
        public static float ToMeters(float units) => units * MetersPerUnit;
        public static Vector3 ToSource(Vector3 meters) => meters * UnitsPerMeter;
        public static Vector3 ToMeters(Vector3 units) => units * MetersPerUnit;
    }
}
