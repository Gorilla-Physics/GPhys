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

using UnityEngine;

namespace GPhys.Types
{
    public class HandPhysicsInteractor : Singleton<HandPhysicsInteractor>
    {
        public SphereCollider LeftHandCollider;
        public CapsuleCollider[] LeftFingerColliders;

        public SphereCollider RightHandCollider;
        public CapsuleCollider[] RightFingerColliders;

        private void OnEnable() => RegisterHands(true);
        private void Start() => RegisterHands(true);
        private void OnDisable() => RegisterHands(false);

        private void RegisterHands(bool enabled)
        {
            Apply(LeftHandCollider);
            Apply(RightHandCollider);
            if (LeftFingerColliders != null)
                foreach (var finger in LeftFingerColliders) Apply(finger);
            if (RightFingerColliders != null)
                foreach (var finger in RightFingerColliders) Apply(finger);

            void Apply(Collider hand)
            {
                if (enabled) VehicleHandCollisions.AddHand(hand);
                else VehicleHandCollisions.RemoveHand(hand);
            }
        }

        public static void IgnoreColliders(Collider[] colliders)
        {
            if (colliders == null || colliders.Length == 0) return;

            for (int i = 0; i < colliders.Length; i++)
                IgnoreCollider(colliders[i]);
        }

        public static void IgnoreCollider(Collider collider)
        {
            if (!PlayerPropCarry.IsActiveCollider(collider)) return;
            var interactor = Instance;
            if (!interactor) return;
            Ignore(interactor.LeftHandCollider);
            Ignore(interactor.RightHandCollider);
            if (interactor.LeftFingerColliders != null)
                foreach (var finger in interactor.LeftFingerColliders) Ignore(finger);
            if (interactor.RightFingerColliders != null)
                foreach (var finger in interactor.RightFingerColliders) Ignore(finger);

            void Ignore(Collider hand)
            {
                if (hand != collider && PlayerPropCarry.IsActiveCollider(hand)) Physics.IgnoreCollision(hand, collider);
            }
        }
    }
}
