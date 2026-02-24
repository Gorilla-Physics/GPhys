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

namespace GPhys.Types.Objects
{
    [RequireComponent(typeof(Rigidbody))]
    public class Rocket : MonoBehaviour
    {
        public float speed = 13f;
        public float turnSpeed = 360f;
        public Vector3 targetPosition;
        private bool hasTarget = false;
        public AudioSource audioSource;
        public RocketLauncher launcher;

        public Rigidbody rb;

        public void Start()
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            this.transform.rotation = targetRotation;
        }

        private void FixedUpdate()
        {
            if (!hasTarget) return;

            Vector3 direction = (targetPosition - transform.position).normalized;
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            Quaternion rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.fixedDeltaTime);
            rb.MoveRotation(rotation);

            Vector3 movement = transform.forward * speed * Time.fixedDeltaTime;
            rb.MovePosition(rb.position + movement);
        }

        public void SetTarget(Vector3 target)
        {
            targetPosition = target;
            hasTarget = true;
        }
    }
}
