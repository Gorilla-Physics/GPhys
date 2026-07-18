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
namespace GPhys.Types.Blobby
{
    /// <summary>
    /// A spring-damper constraint that links two blob particles together to hold the blob's shape
    /// </summary>
    public struct BlobSpring
    {
        public int ParticleA;
        public int ParticleB;
        public float RestLength;
        public float Stiffness;
        public float Damping;

        public BlobSpring(int particleA, int particleB, float restLength, float stiffness, float damping)
        {
            ParticleA = particleA;
            ParticleB = particleB;
            RestLength = restLength;
            Stiffness = stiffness;
            Damping = damping;
        }
    }
}