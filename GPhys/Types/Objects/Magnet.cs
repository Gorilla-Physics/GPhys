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

namespace GPhys.Types.Objects
{
    public class Magnet : MonoBehaviour
    {
        public Transform magnetPoint;
        public float maxDistance = 350f;
        public float orbitForce = 19500f;
        public float sphereCastRadius = 0.5f;

        public AudioSource sfxSource;
        public AudioSource loopsfxSource;

        private List<Rigidbody> affectedBodies = new List<Rigidbody>();
        private bool isActive = false;

        private void Update()
        {
            float triggerValue = 0f;
            var devHoldable = GetComponent<GPhysHoldable>();
            bool inLeftHand = devHoldable != null && devHoldable.InLeftHand;
            triggerValue = ControllerInputPoller.TriggerFloat(inLeftHand ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand);

            isActive = true;

            if (isActive)
            {
                ApplyOrbitForces();
                if (loopsfxSource != null && !loopsfxSource.isPlaying)
                    loopsfxSource.Play();
            }
            else
            {
                if (loopsfxSource != null && loopsfxSource.isPlaying)
                    loopsfxSource.Stop();
            }
        }

        private void ApplyOrbitForces()
        {
            Collider[] colliders = Physics.OverlapSphere(magnetPoint.position, maxDistance);
            foreach (var col in colliders)
            {
                if (!col.attachedRigidbody || col.attachedRigidbody.isKinematic)
                    continue;

                Rigidbody rb = col.attachedRigidbody;

                Vector3 toBody = rb.position - magnetPoint.position;
                float distance = toBody.magnitude;
                if (distance < 0.01f) continue;

                Vector3 up = Vector3.up;
                if (Vector3.Dot(toBody.normalized, up) > 0.99f)
                    up = Vector3.right;
                Vector3 tangent = Vector3.Cross(toBody, up).normalized;

                float forceMagnitude = orbitForce / Mathf.Max(distance, 0.1f);
                Vector3 orbitForceVec = tangent * forceMagnitude;

                Vector3 toCenter = (magnetPoint.position - rb.position).normalized;
                float centForce = orbitForce * 0.5f / Mathf.Max(distance, 0.1f);
                orbitForceVec += toCenter * centForce;

                rb.AddForce(orbitForceVec, ForceMode.Force);
            }

            if (sfxSource != null && !sfxSource.isPlaying)
                sfxSource.Play();
        }
    }
}
