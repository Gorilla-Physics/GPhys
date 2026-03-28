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

using GorillaLocomotion;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text;
using UnityEngine;
using Quaternion = UnityEngine.Quaternion;
using Vector3 = UnityEngine.Vector3;

namespace GPhys.Types
{
    public class GTWaterSplashManager : Singleton<GTWaterSplashManager>
    {
        public void SpawnSplash(Vector3 splashPosition, Quaternion splashRotation, float splashScale, float boundingRadius, bool bigSplash, bool enteringWater)
        {
            boundingRadius = Mathf.Clamp(boundingRadius, 0.0001f, 0.5f);
            ObjectPools.instance.Instantiate(GTPlayer.Instance.waterParams.rippleEffect, splashPosition, splashRotation, GTPlayer.Instance.waterParams.rippleEffectScale * boundingRadius * 2f);
            splashScale = Mathf.Clamp(splashScale, 1E-05f, 1f);
            ObjectPools.instance.Instantiate(GTPlayer.Instance.waterParams.splashEffect, splashPosition, splashRotation, splashScale).GetComponent<WaterSplashEffect>().PlayEffect(bigSplash, enteringWater, splashScale);
        }
        public void SpawnSplash(Vector3 splashPosition) => SpawnSplash(splashPosition, Quaternion.identity, 1f, 0.1f, false, true);
        public void SpawnSplash(Vector3 splashPosition, Quaternion splashRotation) => SpawnSplash(splashPosition, splashRotation, 1f, 0.1f, false, true);
        public void SpawnSplash(Vector3 splashPosition, Quaternion splashRotation, float splashScale) => SpawnSplash(splashPosition, splashRotation, splashScale, 0.1f, false, true);
        public void SpawnSplash(Vector3 splashPosition, Quaternion splashRotation, float splashScale, float boundingRadius) => SpawnSplash(splashPosition, splashRotation, splashScale, boundingRadius, false, true);
        public void SpawnSplash(Vector3 splashPosition, Quaternion splashRotation, float splashScale, float boundingRadius, bool bigSplash) => SpawnSplash(splashPosition, splashRotation, splashScale, boundingRadius, bigSplash, true);
    }
}
