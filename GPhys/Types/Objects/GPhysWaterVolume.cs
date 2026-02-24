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

using GorillaLocomotion.Swimming;
using System;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class GPhysWaterVolume : MonoBehaviour
    {
        public WaterVolume water;

        public float GetSurfaceY()
        {
            var collider = water.gameObject.GetComponent<Collider>();
            if (collider == null)
                throw new InvalidOperationException("steve fix this you fucking idiot.");

            return collider.bounds.max.y;
        }

        public bool IsPointInsideXZ(Vector3 worldPosition)
        {
            var collider = water != null ? water.gameObject.GetComponent<Collider>() : null;
            if (collider == null)
                throw new InvalidOperationException("Water or its Collider is not assigned.");

            return collider.bounds.Contains(new Vector3(worldPosition.x, water.transform.position.y, worldPosition.z));
        }
    }
}
