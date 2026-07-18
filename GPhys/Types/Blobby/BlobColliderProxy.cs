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
using GPhys.Types.Blobby;
using System.Collections.Generic;
using UnityEngine;
namespace GPhys.Types.Blobby
{
    /// <summary>
    /// A single low quality sphere collider standing in for a cluster of blob particles so the blob can collide with the world without needing a mesh collider
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class BlobColliderProxy : MonoBehaviour
    {
        public Blob Owner;
        public SphereCollider Collider;
        public Rigidbody Body;
        public List<int> MemberParticleIndices = new List<int>();

        void OnCollisionEnter(Collision collision)
        {
            Owner?.NotifyCollisionEnter(this, collision);
        }

        void OnCollisionExit(Collision collision)
        {
            Owner?.NotifyCollisionExit(this, collision);
        }

        void OnTriggerEnter(Collider other)
        {
            Owner?.NotifyTrigger(this, other);
        }
    }
}