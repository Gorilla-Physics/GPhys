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

namespace GPhys.Types.Objects
{
    public class RadioactiveZone : MonoBehaviour // pisses off HEV
    {
        public static List<RadioactiveZone> activeZones = new List<RadioactiveZone>();
        public Bounds zoneBounds;

        public void Start()
        {
            // prioritise Renderer bounds, but if that doesnt exist then do colliders, and if THAT doesnt exist than just do the size
            if (TryGetComponent<Renderer>(out var renderer))
            {
                zoneBounds = renderer.bounds;
            }
            else if (TryGetComponent<Collider>(out var collider))
            {
                zoneBounds = collider.bounds;
            }
            else
            {
                zoneBounds = new Bounds(transform.position, Vector3.one);
            }
            activeZones.Add(this);
        }

        public void OnDestroy() => activeZones.Remove(this);

        public float DistanceToNearestPoint(Vector3 point) => Vector3.Distance(point, zoneBounds.ClosestPoint(point));
    }
}
