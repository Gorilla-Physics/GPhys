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

namespace GPhys.Types.Util
{
    public static class VectorUtil
    {
        public static float[] ToArray(this UnityEngine.Vector3 vector)
        {
            return new float[] { vector.x, vector.y, vector.z };
        }

        public static UnityEngine.Vector3 FromArray(float[] array)
        {
            if (array.Length != 3)
                throw new ArgumentException(
                    "Array must have exactly 3 elements to convert to Vector3."
                );
            return new UnityEngine.Vector3(array[0], array[1], array[2]);
        }

        public static UnityEngine.Vector3 FromString(string str)
        {
            return new UnityEngine.Vector3(
                float.Parse(str.Split(',')[0]),
                float.Parse(str.Split(',')[1]),
                float.Parse(str.Split(',')[2])
            );
        }
    }
}
