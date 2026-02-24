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

namespace GPhys.Types
{
    public class HandPhysicsInteractor : Singleton<HandPhysicsInteractor>
    {
        public SphereCollider LeftHandCollider;
        public CapsuleCollider[] LeftFingerColliders;

        public SphereCollider RightHandCollider;
        public CapsuleCollider[] RightFingerColliders;

        public static void IgnoreColliders(Collider[] colliders)
        {
            if (colliders == null || colliders.Length == 0) return;

            var left = Instance.LeftHandCollider;
            var right = Instance.RightHandCollider;

            for (int i = 0; i < colliders.Length; i++)
            {
                var collider = colliders[i];
                if (collider != null)
                {
                    Physics.IgnoreCollision(left, collider);
                    Physics.IgnoreCollision(right, collider);
                }
            }
        }

        public static void IgnoreCollider(Collider collider)
        {
            if (collider == null) return;
            Physics.IgnoreCollision(Instance.LeftHandCollider, collider);
            Physics.IgnoreCollision(Instance.RightHandCollider, collider);
        }
    }
}
