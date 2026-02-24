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

namespace GPhys.Types.Objects.Extensions
{
    /// <summary>
    /// Extension methods for Rigidbody to enable more realistic physics calculations and utilities.
    /// </summary>
    public static class RigidbodyExtensions
    {
        /// <summary>
        /// Rigidbody mass in kilograms (alias for Rigidbody.mass).
        /// Unity's mass is already in kg by default but you can scale or convert if needed.
        /// </summary>
        public static float GetMassKg(this Rigidbody rb)
        {
            return rb.mass;
        }

        public static void SetMassKg(this Rigidbody rb, float kg)
        {
            rb.mass = Mathf.Max(0.0001f, kg);
        }

        /// <summary>
        /// Converts kilograms to mass units (identity here, placeholder for custom scaling).
        /// </summary>
        public static float KgToMass(float kg)
        {
            return Mathf.Max(0.0001f, kg);
        }

        /// <summary>
        /// Converts mass to kilograms (identity here, placeholder for custom scaling).
        /// </summary>
        public static float MassToKg(float mass)
        {
            return Mathf.Max(0.0001f, mass);
        }

        /// <summary>
        /// Apply force in Newtons, optionally at a world position for torque.
        /// Includes air resistance (drag) for more realism.
        /// </summary>
        /// <param name="rb">Rigidbody instance</param>
        /// <param name="force">Force vector in Newtons</param>
        /// <param name="forceMode">Force mode</param>
        /// <param name="position">Optional position to apply force (world space)</param>
        /// <param name="airDensity">Air density in kg/m^3 (default 1.225 at sea level)</param>
        /// <param name="dragCoefficient">Drag coefficient (default 0.47 for sphere)</param>
        /// <param name="crossSectionalArea">Cross-sectional area in m^2 (default 1.0)</param>
        public static void ApplyForce_Ext(
            this Rigidbody rb,
            Vector3 force,
            ForceMode forceMode = ForceMode.Force,
            Vector3? position = null,
            float airDensity = 1.225f,
            float dragCoefficient = 0.47f,
            float crossSectionalArea = 1.0f)
        {
            // Calculate drag force: Fd = 0.5 * rho * v^2 * Cd * A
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

        /// <summary>
        /// Apply impulse force (Newton-seconds).
        /// Includes air resistance (drag) for more realism.
        /// </summary>
        public static void ApplyImpulse_Ext(
            this Rigidbody rb,
            Vector3 impulse,
            float airDensity = 1.225f,
            float dragCoefficient = 0.47f,
            float crossSectionalArea = 1.0f)
        {
            // Calculate drag impulse: Jd = Fd * dt (approximate with dt=1 for instant impulse)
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

        /// <summary>
        /// Apply torque in Newton-meters.
        /// </summary>
        public static void ApplyTorque_Ext(this Rigidbody rb, Vector3 torque, ForceMode forceMode = ForceMode.Force)
        {
            rb.AddTorque(torque, forceMode);
        }

        /// <summary>
        /// Calculate kinetic energy in Joules.
        /// KE = 0.5 * mass * velocity^2 + 0.5 * I * w^2 (translational + rotational)
        /// </summary>
        public static float KineticEnergy(this Rigidbody rb)
        {
            float translational = 0.5f * rb.mass * rb.velocity.sqrMagnitude;
            // Rotational KE: 0.5 * w^T * I * w
            Vector3 w = rb.angularVelocity;
            Vector3 I = rb.inertiaTensor;
            Quaternion q = rb.inertiaTensorRotation;
            // Rotate angular velocity into inertia tensor space
            Vector3 wLocal = Quaternion.Inverse(q) * w;
            float rotational = 0.5f * (I.x * wLocal.x * wLocal.x + I.y * wLocal.y * wLocal.y + I.z * wLocal.z * wLocal.z);
            return translational + rotational;
        }

        /// <summary>
        /// Calculate momentum vector (kg·m/s).
        /// </summary>
        public static Vector3 Momentum(this Rigidbody rb)
        {
            return rb.mass * rb.velocity;
        }

        /// <summary>
        /// Set velocity from kinetic energy (in Joules) and direction.
        /// </summary>
        public static void SetVelocityFromKineticEnergy(this Rigidbody rb, float kineticEnergy, Vector3 direction)
        {
            direction.Normalize();
            float velocityMagnitude = Mathf.Sqrt(2f * kineticEnergy / Mathf.Max(0.0001f, rb.mass));
            rb.velocity = direction * velocityMagnitude;
        }

        /// <summary>
        /// Convert force to acceleration (a = F / m).
        /// </summary>
        public static Vector3 ForceToAcceleration(this Rigidbody rb, Vector3 force)
        {
            return force / Mathf.Max(0.0001f, rb.mass);
        }

        /// <summary>
        /// Convert acceleration to force (F = m * a).
        /// </summary>
        public static Vector3 AccelerationToForce(this Rigidbody rb, Vector3 acceleration)
        {
            return acceleration * rb.mass;
        }

        /// <summary>
        /// Dampen velocity by factor [0,1].
        /// </summary>
        public static void DampenVelocity(this Rigidbody rb, float dampingFactor)
        {
            dampingFactor = Mathf.Clamp01(dampingFactor);
            rb.velocity *= dampingFactor;
        }

        /// <summary>
        /// Instantly stops all motion and rotation.
        /// </summary>
        public static void StopAllMotion(this Rigidbody rb)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        /// <summary>
        /// Calculate angular momentum L = I * ω (using inertia tensor and angular velocity).
        /// </summary>
        public static Vector3 AngularMomentum(this Rigidbody rb)
        {
            // L = R * (I_local * (R^-1 * w))
            Quaternion q = rb.inertiaTensorRotation;
            Vector3 wLocal = Quaternion.Inverse(q) * rb.angularVelocity;
            Vector3 I = rb.inertiaTensor;
            Vector3 Llocal = new Vector3(I.x * wLocal.x, I.y * wLocal.y, I.z * wLocal.z);
            return q * Llocal;
        }

        /// <summary>
        /// Calculate drag force (in Newtons) for current velocity and parameters.
        /// </summary>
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

        /// <summary>
        /// Apply friction force (Coulomb model: Ff = mu * N).
        /// </summary>
        /// <param name="rb">Rigidbody</param>
        /// <param name="normalForce">Normal force in Newtons (usually mass * gravity)</param>
        /// <param name="frictionCoefficient">Coefficient of friction (mu)</param>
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
