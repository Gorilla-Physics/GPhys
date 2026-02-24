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

using System;
using System.Collections.Generic;
using System.Text;

namespace GPhys.Types.Objects.Extensions
{
    public static class FloatExtensions
    {
        public static long ToLong(this float value)
        {
            return Convert.ToInt64(value);
        }

        public static bool IsApproximately(this float a, float b, float tolerance = 0.0001f)
        {
            return Math.Abs(a - b) <= tolerance;
        }

        public static bool IsBetween(this float value, float min, float max)
        {
            return value >= min && value <= max;
        }

        public static float Clamp(this float value, float min, float max)
        {
            if (value < min) return min;
            if (value > max) return max;
            return value;
        }

        public static float RoundToDecimals(this float value, int decimalPlaces)
        {
            float multiplier = (float)Math.Pow(10, decimalPlaces);
            return (float)Math.Round(value * multiplier) / multiplier;
        }

        public static bool ToBool(this float value)
        {
            return !value.IsApproximately(0.0f);
        }
    }
}
