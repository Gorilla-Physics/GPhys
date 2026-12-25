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

using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    public static class GPBDecal
    {
        public static Material BloodMaterial;
        public static float MaxDecalSize = .5f;
        public static int MaxDecals = 300;
        public static LayerMask AffectedLayers = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        public static void SpawnBloodDecal(Vector3 position, Vector3 normal)
        {
            if (BloodMaterial == null || normal.sqrMagnitude < .0001f) return;
            float reach = Mathf.Max(.05f, MaxDecalSize * .5f);
            normal.Normalize();
            if (Physics.Raycast(position + normal * reach, -normal, out var hit, reach * 2f, AffectedLayers,
                QueryTriggerInteraction.Ignore))
                DecalSystem.Project(hit, BloodMaterial, DecalSystem.BloodGroup, MaxDecalSize, lifetime: 0f);
        }

        public static void AutoBloodSplatter(Vector3 origin, float radius, int decalCount = 5)
        {
            if (BloodMaterial == null || radius <= 0f || decalCount <= 0) return;
            var marked = new HashSet<Collider>();
            foreach (var collider in Physics.OverlapSphere(origin, radius, AffectedLayers, QueryTriggerInteraction.Ignore))
            {
                Vector3 direction = collider.bounds.center - origin;
                if (direction.sqrMagnitude < .0001f || !Physics.Raycast(origin, direction, out var hit, radius,
                    AffectedLayers, QueryTriggerInteraction.Ignore) || !marked.Add(hit.collider))
                    continue;
                DecalSystem.Project(hit, BloodMaterial, DecalSystem.BloodGroup, MaxDecalSize, lifetime: 0f);
                if (marked.Count >= decalCount) break;
            }
        }
    }
}
