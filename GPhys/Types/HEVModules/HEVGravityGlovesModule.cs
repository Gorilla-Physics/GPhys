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

using GorillaLocomotion;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.HEVModules
{
    public class HEVGravityGlovesModule : HEVExtension
    {
        public float maxRange = 10f;
        public float attractionSensitivity = 0.5f;

        private Transform leftTarget;
        private Transform rightTarget;

        public override void OnExtensionEquiped()
        {
            Log.Info("[HEVGravityGloves] Gravity Gloves equipped!");
        }

        public override void OnHEVSuitUpdate()
        {
            if (!hevSuit.hevEquiped) return;

            ProcessHand(hevSuit.leftHEVHand, ref leftTarget);
            ProcessHand(hevSuit.rightHEVHand, ref rightTarget);
        }

        private void ProcessHand(HEVSuit.HEVHand hand, ref Transform currentTarget)
        {
            Vector3 handPos = hand.handTransform.position;
            Vector3 handForward = hand.handTransform.forward;

            RaycastHit hit;
            bool foundTarget = Physics.Raycast(handPos, handForward, out hit, maxRange);

            bool gripPressed = hand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Grab) > 0.5f;

            if (gripPressed && foundTarget && IsValidTarget(hit.transform))
            {
                if (currentTarget != hit.transform)
                {
                    currentTarget = hit.transform;
                }
            }
            else if (!gripPressed && currentTarget != null)
            {
                CheckForThrowGesture(hand, currentTarget);
            }
        }

        private bool IsValidTarget(Transform target)
        {
            return target.GetComponent<Rigidbody>() != null &&
                   !target.GetComponent<Rigidbody>().isKinematic;
        }

        private void CheckForThrowGesture(HEVSuit.HEVHand hand, Transform target)
        {
            Vector3 handVelocity = hand.Velocity;
            Vector3 headForward = GTPlayer.Instance.headCollider.transform.forward;
            Vector3 headUp = GTPlayer.Instance.headCollider.transform.up;

            Vector3 throwDirection = (headForward - headUp).normalized;
            float throwForce = Vector3.Dot(handVelocity, throwDirection);

            if (throwForce < -attractionSensitivity)
            {
                ThrowObject(target, hand.handTransform.position);
            }
        }

        private void ThrowObject(Transform target, Vector3 handPosition)
        {
            Rigidbody rb = target.GetComponent<Rigidbody>();
            if (rb != null)
            {
                Vector3 calculatedVelocity = CalculateParabola(target.position, handPosition);
                rb.velocity = calculatedVelocity;

                Log.Info($"[HEVGravityGloves] Threw object {target.name} with velocity {calculatedVelocity}");
            }
        }

        // https://github.com/Frank01001/Unity---HL-A-Gravity-Gloves-Basic-Implementation/blob/master/Game%20Assets/Scripts/ComplementarCalculations.cs
        public static Vector3 CalculateParabola(Vector3 start, Vector3 vertex)
        {
            //Gittata
            float half_range = Mathf.Sqrt((start.x - vertex.x) * (start.x - vertex.x) + (start.z - vertex.z) * (start.z - vertex.z));
            //Parabola's parameters
            float a, c;
            //Angle of parabolic movement
            float angle;
            //Buffers
            float velocity_module;
            Vector3 velocity_vers;
            Quaternion rotation_buffer;

            //Calculation of parabola's parameters
            c = vertex.y - start.y;
            a = -c / (half_range * half_range);
            //Calculation of motion angle through derivative
            angle = Mathf.Atan(2 * a * half_range);

            //Module of velocity vector trough parabolic movement formulas
            velocity_module = Mathf.Sqrt(2.0f * half_range * 9.81f / Mathf.Abs(Mathf.Sin(2.0f * angle)));

            //Velocity Versor (unit vector)
            velocity_vers = vertex - start;
            velocity_vers.y = 0.0f;
            velocity_vers.Normalize();
            rotation_buffer = Quaternion.AngleAxis(angle * 180.0f / 3.1415f, Vector3.Cross(velocity_vers, Vector3.up));

            velocity_vers = rotation_buffer * velocity_vers;

            // and thats the answer
            return velocity_vers * velocity_module + Vector3.up * 9.80665f;
        }
    }
}
