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
using UnityEngine;

namespace GPhys.Types
{
    public static class GravityModif
    {
        public static float firstGravity = 0f;
        private static bool gravityChanged = false;

        public static void SetGravity(float gravity)
        {
            if (!gravityChanged)
            {
                firstGravity = Physics.gravity.y;
                gravityChanged = true;
            }
            Physics.gravity = new UnityEngine.Vector3(0, -gravity, 0);
        }

        public static float GetFG()
        {
            if (!gravityChanged)
            {
                firstGravity = Physics.gravity.y;
                gravityChanged = true;
            }
            return firstGravity;
        }

        public static void ResetGravity()
        {
            Physics.gravity = new UnityEngine.Vector3(0, firstGravity, 0);
        }
    }
}
