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

using GPhys.Types.Objects;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public static class BloodSystem
    {
        public static GameObject BloodPrefab;

        public static void SplashBlood(Vector3 position, float size = 0.3f)
        {
            GameObject temp = GameObject.Instantiate(BloodPrefab, position, Quaternion.identity);
            temp.transform.localScale = new Vector3(size, size, size);
            GameObject.Destroy(temp, 4f);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.BloodHuman, position, 2f, 4f, true);
        }
    }
}
