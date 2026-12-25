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

        public static void SplashBlood(Vector3 position, float size = 1f, float[] rgb = null, float overrideAlpha = -999f)
        {
            GameObject temp = GameObject.Instantiate(BloodPrefab, position, Quaternion.identity);
            temp.transform.localScale = new Vector3(size, size, size);
            if (rgb != null && rgb.Length == 3)
            {
                Color color = new Color(rgb[0], rgb[1], rgb[2]);
                ParticleSystem mist = temp.transform.FindBone("Mist").GetComponent<ParticleSystem>();
                ParticleSystem core = temp.transform.FindBone("Core").GetComponent<ParticleSystem>();
                float mistAlpha = mist.startColor.a;
                if (overrideAlpha != -999f)
                {
                    mistAlpha = overrideAlpha;
                }
                float coreAlpha = core.startColor.a;
                if (overrideAlpha != -999f)
                {
                    coreAlpha = overrideAlpha;
                }
                // alpha stays how it was
                mist.startColor = new Color(color.r, color.g, color.b, mistAlpha);
                core.startColor = new Color(color.r, color.g, color.b, coreAlpha);
            }
            temp.transform.FindBone("Blood Splash").GetComponent<ParticleSystem>().Play();
            GameObject.Destroy(temp, 4f);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.BloodHuman, position, 2f, 4f, true);
        }
    }
}
