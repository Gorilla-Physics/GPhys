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

using GorillaLocomotion;
using GPhys.Abstracts;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects.Vehicles
{
    public class Jalopy : GVehicle
    {
        public WheelCollider frontLeftWheel;
        public WheelCollider frontRightWheel;
        public WheelCollider rearLeftWheel;
        public WheelCollider rearRightWheel;

        public Transform frontLeftWheelTransform;
        public Transform frontRightWheelTransform;
        public Transform rearLeftWheelTransform;
        public Transform rearRightWheelTransform;

        public float motorTorque = 2500f;
        public float maxSteerAngle = 35f;

        public Transform steeringWheel;

        private float steerInput;
        private float motorInput;
        private float currentSpeed;

        private bool isBoosting;
        private float boostTimer;
        private float boostCooldownTimer;

        public float boostMultiplier = 12.0f;
        public float boostDuration = 15f;
        public float boostCooldown = 3.0f;

        public ParticleSystem[] boostParticles;

        public Transform findBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name == name)
                    return current;

                for (int i = 0; i < current.childCount; i++)
                {
                    stack.Push(current.GetChild(i));
                }
            }
            return null;
        }

        protected override void FixedUpdate()
        {
            base.FixedUpdate();

            if (isPlayerControlling && Mathf.Abs(currentSpeed) > 10f)
            {
                EZBHaptic.GPhysHaptics.PlayVehicleHaptic("jalopy", "engine");
            }

            UpdateWheelVisuals();
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {
            HandleBoostInput(primaryAction);

            float torque = motorTorque;

            if (isBoosting)
            {
                torque *= boostMultiplier;
                boostTimer -= Time.fixedDeltaTime;

                if (boostTimer <= 0f)
                    isBoosting = false;
            }

            if (boostCooldownTimer > 0f)
                boostCooldownTimer -= Time.fixedDeltaTime;

            steerInput = Mathf.Clamp(movementInput.x, -1f, 1f);
            motorInput = Mathf.Clamp(movementInput.y, -1f, 1f);

            ApplyWheelPhysics(torque);
        }

        protected override void UpdateVehicleAudio()
        {
            if (engineAudio != null)
            {
                currentSpeed = (frontLeftWheel.rpm + frontRightWheel.rpm + rearLeftWheel.rpm + rearRightWheel.rpm) * 0.25f;
                engineAudio.pitch = Mathf.Lerp(0.7f, 1.7f, Mathf.Abs(currentSpeed) / 120f);

                if (!engineAudio.isPlaying)
                    engineAudio.Play();
            }
        }

        protected override bool GetPrimaryActionInput(ControllerInputPoller inputPoller, UnityEngine.InputSystem.Keyboard keyboard)
        {
            if (inputPoller != null && inputPoller.rightControllerPrimaryButton)
                return true;

            if (keyboard != null && keyboard.leftShiftKey.isPressed)
                return true;

            return false;
        }

        private void ApplyWheelPhysics(float torque)
        {
            frontLeftWheel.steerAngle = steerInput * maxSteerAngle;
            frontRightWheel.steerAngle = steerInput * maxSteerAngle;

            rearLeftWheel.motorTorque = motorInput * torque;
            rearRightWheel.motorTorque = motorInput * torque;

            float brakeForce = isPlayerControlling && Mathf.Abs(motorInput) < 0.1f ? 1000f : 0f;

            frontLeftWheel.brakeTorque = brakeForce;
            frontRightWheel.brakeTorque = brakeForce;
            rearLeftWheel.brakeTorque = 0f;
            rearRightWheel.brakeTorque = 0f;
        }

        public void SetupWheelCollider(WheelCollider wheel)
        {
            if (wheel == null) return;
        }

        private WheelFrictionCurve SetupFriction(WheelFrictionCurve friction, float extremum, float extremumSlip, float asymptote, float asymptoteSlip)
        {
            friction.extremumValue = extremum;
            friction.extremumSlip = extremumSlip;
            friction.asymptoteValue = asymptote;
            friction.asymptoteSlip = asymptoteSlip;
            friction.stiffness = 1.2f;

            return friction;
        }

        private void UpdateWheelVisuals()
        {
            UpdateWheelVisual(frontLeftWheel, frontLeftWheelTransform);
            UpdateWheelVisual(frontRightWheel, frontRightWheelTransform);
            UpdateWheelVisual(rearLeftWheel, rearLeftWheelTransform);
            UpdateWheelVisual(rearRightWheel, rearRightWheelTransform);
        }

        private void UpdateWheelVisual(WheelCollider collider, Transform wheelTransform)
        {
            if (collider == null || wheelTransform == null)
                return;

            Vector3 pos;
            Quaternion rot;
            collider.GetWorldPose(out pos, out rot);

            wheelTransform.position = pos;

            wheelTransform.rotation = rot * Quaternion.Euler(0, 0, 90);

            if (collider == frontLeftWheel || collider == frontRightWheel)
            {
                var parent = wheelTransform.parent;
                if (parent != null)
                {
                    Vector3 localEuler = parent.localEulerAngles;
                    localEuler.y = steerInput * maxSteerAngle;
                    parent.localEulerAngles = localEuler;
                }
            }
        }

        public void OnCollisionEnter(Collision collision)
        {
            if (collision == null) return;
            if (collision.gameObject.GetComponent<GNPC>() != null)
            {
                if (this.gameObject.GetComponent<Rigidbody>() != null)
                {
                    if (this.gameObject.GetComponent<Rigidbody>().velocity.magnitude > 3f)
                    {
                        var npc = collision.gameObject.GetComponent<GNPC>();
                        npc.TakeDamage(100f);
                    }
                }
            }

            if (this.gameObject.GetComponent<Rigidbody>().velocity.magnitude > 3f)
            {
                EZBHaptic.GPhysHaptics.PlayVehicleHaptic("vehicle", "collision");
            }
        }

        private void HandleBoostInput(bool primaryAction)
        {
            if (primaryAction && !isBoosting && boostCooldownTimer <= 0f)
            {
                isBoosting = true;
                boostTimer = boostDuration;
                this.gameObject.GetComponent<Rigidbody>().mass /= 2f;
                boostCooldownTimer = boostCooldown + boostDuration;
                if (boostParticles != null)
                {
                    foreach (var particle in boostParticles)
                    {
                        if (particle != null)
                            particle.Play();
                    }
                }
            }

            if (isBoosting && boostTimer <= 0f)
            {
                this.gameObject.GetComponent<Rigidbody>().mass *= 2f;
                isBoosting = false;
                if (boostParticles != null)
                {
                    foreach (var particle in boostParticles)
                    {
                        if (particle != null)
                            particle.Stop();
                    }
                }
            }
        }
    }
}
