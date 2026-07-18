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
using System.Collections.Generic;
using UnityEngine;
namespace GPhys.Types.Blobby
{
    /// <summary>
    /// Configuration blueprint describing particle layout, springs, collider clustering and optional skin mesh for a blob
    /// </summary>
    [System.Serializable]
    public class BlobDefinition
    {
        public List<Vector3> ParticleLayout = new List<Vector3>();
        public float ParticleRadius = 0.15f;
        public float ParticleMass = 1f;
        public float StructuralStiffness = 180f;
        public float StructuralDamping = 4f;
        public float MaxStructuralLinkDistance = 0.5f;
        public float ColliderClusterRadius = 0.35f;
        public bool GenerateColliderClusters = true;
        public float SkinCutoffRadius = 0.45f;
        public Mesh SkinMesh;

        public static BlobDefinition CreateFilledSphere(float radius, float spacing, Mesh skinMesh = null)
        {
            var definition = new BlobDefinition
            {
                ParticleRadius = spacing * 0.6f,
                MaxStructuralLinkDistance = spacing * 1.8f,
                ColliderClusterRadius = spacing * 1.5f,
                SkinCutoffRadius = spacing * 1.4f,
                SkinMesh = skinMesh
            };

            for (float x = -radius; x <= radius; x += spacing)
            {
                for (float y = -radius; y <= radius; y += spacing)
                {
                    for (float z = -radius; z <= radius; z += spacing)
                    {
                        var point = new Vector3(x, y, z);
                        if (point.sqrMagnitude <= radius * radius)
                            definition.ParticleLayout.Add(point);
                    }
                }
            }

            return definition;
        }
    }
}