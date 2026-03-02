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
    public class FunShit : Singleton<FunShit>
    {
        public void Left4Dead()
        {
            Action<Vector3> spawn = (p) => Plugin.Instance.SpawnZombie(p, Quaternion.identity);

            // spawn random zombies around the map
            List<Vector3> points = new List<Vector3>();
            int numZombies = 200;
            for (int i = 0; i < numZombies; i++)
            {
                Vector3 randomPoint = PathFinder.GetRandomGroundNode().Position;
                points.Add(randomPoint);
            }

            for (int i = 0; i < points.Count; i++)
            {
                spawn(points[i]);
            }
        }
    }
}
