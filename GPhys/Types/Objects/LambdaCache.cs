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

using GPhys.Types.Achievements;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class LambdaCache : MonoBehaviour
    {
        public int id;

        public void Unlock()
        {
            if (PlayerPrefs.GetInt("lambda_cache_" + id, 0) == 1) return;
            PlayerPrefs.SetInt("lambda_cache_" + id, 1);
            AchievementsManager.Instance.AddProgress("ach_lambda_locator", 1);
        }

        public void Update()
        {
            if(Vector3.Distance(this.transform.position, GorillaLocomotion.GTPlayer.Instance.headCollider.transform.position) < 5) // if player is within 5 units of the cache, unlock it
            {
                Unlock();
            }
        }
    }
}
