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
using UnityEngine;
namespace GPhys.Types.Blobby
{
    /// <summary>
    /// A single simulated point mass that makes up part of a blob's soft body structure
    /// </summary>
    public class BlobParticle
    {
        public Vector3 Position;
        public Vector3 PrevPosition;
        public Vector3 Velocity;
        public float Radius;
        public float InverseMass;
        public bool Pinned;
        public readonly int Index;

        public BlobParticle(Vector3 position, float radius, float mass, int index)
        {
            Position = position;
            PrevPosition = position;
            Velocity = Vector3.zero;
            Radius = radius;
            InverseMass = mass > 0f ? 1f / mass : 0f;
            Index = index;
        }
    }
}