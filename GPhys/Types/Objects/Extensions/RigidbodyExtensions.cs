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

namespace GPhys.Types.Objects.Extensions
{
    public static class RigidbodyExtensions
    {
        public static float GetMassKg(this Rigidbody rb)
        {
            return rb.mass;
        }

        public static void SetMassKg(this Rigidbody rb, float kg)
        {
            rb.mass = Mathf.Max(0.0001f, kg);
        }

        // turns kilograms into kilograms. claude ahh function. even my worst code does SOMETHING
        public static float KgToMass(float kg)
        {
            return Mathf.Max(0.0001f, kg);
        }

        public static float MassToKg(float mass)
        {
            return Mathf.Max(0.0001f, mass);
        }

        public static void ApplyForce_Ext(
            this Rigidbody rb,
            Vector3 force,
            ForceMode forceMode = ForceMode.Force,
            Vector3? position = null,
            float airDensity = 1.225f,
            float dragCoefficient = 0.47f,
            float crossSectionalArea = 1.0f)
        {
            Vector3 velocity = rb.velocity;
            float speed = velocity.magnitude;
            if (speed > 0.0001f)
            {
                Vector3 dragDir = -velocity.normalized;
                float dragMag = 0.5f * airDensity * speed * speed * dragCoefficient * crossSectionalArea;
                Vector3 dragForce = dragDir * dragMag;
                force += dragForce;
            }

            if (position.HasValue)
                rb.AddForceAtPosition(force, position.Value, forceMode);
            else
                rb.AddForce(force, forceMode);
        }

        public static void ApplyImpulse_Ext(
            this Rigidbody rb,
            Vector3 impulse,
            float airDensity = 1.225f,
            float dragCoefficient = 0.47f,
            float crossSectionalArea = 1.0f)
        {
            Vector3 velocity = rb.velocity;
            float speed = velocity.magnitude;
            if (speed > 0.0001f)
            {
                Vector3 dragDir = -velocity.normalized;
                float dragMag = 0.5f * airDensity * speed * speed * dragCoefficient * crossSectionalArea;
                Vector3 dragImpulse = dragDir * dragMag;
                impulse += dragImpulse;
            }
            rb.AddForce(impulse, ForceMode.Impulse);
        }

        public static void ApplyTorque_Ext(this Rigidbody rb, Vector3 torque, ForceMode forceMode = ForceMode.Force)
        {
            rb.AddTorque(torque, forceMode);
        }

        public static float KineticEnergy(this Rigidbody rb)
        {
            float translational = 0.5f * rb.mass * rb.velocity.sqrMagnitude;
            Vector3 w = rb.angularVelocity;
            Vector3 I = rb.inertiaTensor;
            Quaternion q = rb.inertiaTensorRotation;
            Vector3 wLocal = Quaternion.Inverse(q) * w;
            float rotational = 0.5f * (I.x * wLocal.x * wLocal.x + I.y * wLocal.y * wLocal.y + I.z * wLocal.z * wLocal.z);
            return translational + rotational;
        }

        public static Vector3 Momentum(this Rigidbody rb)
        {
            return rb.mass * rb.velocity;
        }

        public static void SetVelocityFromKineticEnergy(this Rigidbody rb, float kineticEnergy, Vector3 direction)
        {
            direction.Normalize();
            float velocityMagnitude = Mathf.Sqrt(2f * kineticEnergy / Mathf.Max(0.0001f, rb.mass));
            rb.velocity = direction * velocityMagnitude;
        }

        public static Vector3 ForceToAcceleration(this Rigidbody rb, Vector3 force)
        {
            return force / Mathf.Max(0.0001f, rb.mass);
        }

        public static Vector3 AccelerationToForce(this Rigidbody rb, Vector3 acceleration)
        {
            return acceleration * rb.mass;
        }

        public static void DampenVelocity(this Rigidbody rb, float dampingFactor)
        {
            dampingFactor = Mathf.Clamp01(dampingFactor);
            rb.velocity *= dampingFactor;
        }

        public static void StopAllMotion(this Rigidbody rb)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        public static Vector3 AngularMomentum(this Rigidbody rb)
        {
            Quaternion q = rb.inertiaTensorRotation;
            Vector3 wLocal = Quaternion.Inverse(q) * rb.angularVelocity;
            Vector3 I = rb.inertiaTensor;
            Vector3 Llocal = new Vector3(I.x * wLocal.x, I.y * wLocal.y, I.z * wLocal.z);
            return q * Llocal;
        }

        public static Vector3 CalculateDragForce(
            this Rigidbody rb,
            float airDensity = 1.225f,
            float dragCoefficient = 0.47f,
            float crossSectionalArea = 1.0f)
        {
            Vector3 velocity = rb.velocity;
            float speed = velocity.magnitude;
            if (speed < 0.0001f)
                return Vector3.zero;
            Vector3 dragDir = -velocity.normalized;
            float dragMag = 0.5f * airDensity * speed * speed * dragCoefficient * crossSectionalArea;
            return dragDir * dragMag;
        }

        public static void ApplyFriction(
            this Rigidbody rb,
            float normalForce,
            float frictionCoefficient = 0.5f)
        {
            Vector3 velocity = rb.velocity;
            if (velocity.sqrMagnitude < 0.0001f)
                return;
            Vector3 frictionDir = -velocity.normalized;
            float frictionMag = frictionCoefficient * normalForce;
            Vector3 frictionForce = frictionDir * frictionMag;
            rb.AddForce(frictionForce, ForceMode.Force);
        }
    }
}
