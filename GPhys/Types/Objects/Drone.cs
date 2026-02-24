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
    public class Drone : MonoBehaviour
    {
        public float moveSpeed = 5f;
        public float smoothTime = 0.3f;
        public float rotationSmoothTime = 0.2f;
        public Vector3 target;
        private Vector3 velocity = Vector3.zero;
        private Rigidbody rb;

        public Camera droneCamera;

        private Quaternion targetRotation;
        private float rotationVelocity;

        private void Update()
        {
            MoveTowardsTarget();
            RotateTowardsTarget();
        }

        private void MoveTowardsTarget()
        {
            Vector3 smoothedPosition = Vector3.SmoothDamp(
                rb.position,
                target,
                ref velocity,
                smoothTime,
                moveSpeed,
                Time.deltaTime
            );
            rb.MovePosition(smoothedPosition);
        }

        private void RotateTowardsTarget()
        {
            if (rb.rotation != targetRotation)
            {
                float angle = Quaternion.Angle(rb.rotation, targetRotation);
                if (angle > 0.01f)
                {
                    float t = 1f - Mathf.Exp(-Time.deltaTime / rotationSmoothTime);
                    Quaternion smoothedRotation = Quaternion.Slerp(rb.rotation, targetRotation, t);
                    rb.MoveRotation(smoothedRotation);
                }
            }
        }

        public void SetTarget(Vector3 newTarget)
        {
            target = newTarget;
        }

        public void Move(Vector3 direction)
        {
            target += direction * moveSpeed * Time.deltaTime;
        }

        public void Rotate(Quaternion rotation)
        {
            targetRotation = rb.rotation * rotation;
        }
    }
}
