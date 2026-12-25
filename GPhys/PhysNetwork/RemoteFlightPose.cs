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

namespace GPhys.PhysNetwork
{
    internal sealed class RemoteFlightPose : MonoBehaviour
    {
        private const float SnapDistance = 25f;
        private const float Smoothing = 14f;

        private Rigidbody body;
        private Vector3 targetPosition;
        private Quaternion targetRotation;
        private bool hasTarget;

        private void Awake() => body = GetComponent<Rigidbody>();

        internal void Receive(Vector3 position, Quaternion rotation)
        {
            targetPosition = position;
            targetRotation = rotation;
            if (!hasTarget)
            {
                hasTarget = true;
                transform.SetPositionAndRotation(position, rotation);
            }
            enabled = true;
        }

        private void Update()
        {
            if (TryGetComponent<NetworkedObject>(out var owner) && owner.isMine)
            {
                enabled = false;
                return;
            }

            if (body)
            {
                if (!body.isKinematic)
                {
                    body.linearVelocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                    body.isKinematic = true;
                }
                body.interpolation = RigidbodyInterpolation.None;
            }

            if (!hasTarget) return;
            if ((transform.position - targetPosition).sqrMagnitude > SnapDistance * SnapDistance)
            {
                transform.SetPositionAndRotation(targetPosition, targetRotation);
                return;
            }
            float t = 1f - Mathf.Exp(-Smoothing * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, targetPosition, t),
                Quaternion.Slerp(transform.rotation, targetRotation, t));
        }
    }
}
