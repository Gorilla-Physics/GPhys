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
    public class Jalopy : MonoBehaviour
    {
        public WheelCollider frontLeftWheel;
        public WheelCollider frontRightWheel;
        public WheelCollider rearLeftWheel;
        public WheelCollider rearRightWheel;

        public Transform frontLeftWheelTransform;
        public Transform frontRightWheelTransform;
        public Transform rearLeftWheelTransform;
        public Transform rearRightWheelTransform;

        public Transform seatTransform;
        public AudioSource engineAudio;

        public float motorTorque = 2500f;
        public float maxSteerAngle = 35f;

        public Transform steeringWheel;

        private bool isPlayerControlling;
        private float steerInput;
        private float motorInput;
        private float currentSpeed;

        private Vector3 lastValidPosition;

        private bool isBoosting;
        private float boostTimer;
        private float boostCooldownTimer;

        public float boostMultiplier = 12.0f;
        public float boostDuration = 15f;
        public float boostCooldown = 3.0f;

        public ParticleSystem[] boostParticles;

        public Quaternion rotationLast;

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

        private void FixedUpdate()
        {
            float forward = 0f;
            float turn = 0f;

            var inputPoller = ControllerInputPoller.instance;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;

            if (isPlayerControlling && Mathf.Abs(currentSpeed) > 10f)
            {
                EZBHaptic.GPhysHaptics.PlayVehicleHaptic("jalopy", "engine");
            }

            if (isPlayerControlling)
            {
                var mainCamera = Camera.main;

                if (mainCamera != null && GTPlayer.Instance != null)
                {
                    Vector3 headOffset = mainCamera.transform.position - GTPlayer.Instance.transform.position;
                    Vector3 seatHeadPosition = seatTransform.position - headOffset;

                    GTPlayer.Instance.transform.position = seatHeadPosition;
                    GTPlayer.Instance.lastHeadPosition = seatHeadPosition;
                }
                else if (GTPlayer.Instance != null)
                {
                    GTPlayer.Instance.transform.position = seatTransform.position;
                    GTPlayer.Instance.lastHeadPosition = seatTransform.position;
                }

                if (GTPlayer.Instance != null)
                {
                    GTPlayer.Instance.turnParent.transform.rotation = seatTransform.rotation;
                    GTHealth.Instance.DoLaunch(Vector3.zero);
                }

                HandleBoostInput(keyboard, inputPoller);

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

                if (inputPoller != null)
                {
                    forward = inputPoller.rightControllerPrimary2DAxis.y;
                    turn = inputPoller.rightControllerPrimary2DAxis.x;
                }

                if (keyboard != null)
                {
                    if (keyboard.wKey.isPressed) forward += 1f;
                    if (keyboard.sKey.isPressed) forward -= 1f;
                    if (keyboard.aKey.isPressed) turn -= 1f;
                    if (keyboard.dKey.isPressed) turn += 1f;
                }

                steerInput = Mathf.Clamp(turn, -1f, 1f);
                motorInput = Mathf.Clamp(forward, -1f, 1f);

                ApplyWheelPhysics(torque);

                if (engineAudio != null)
                {
                    currentSpeed = (frontLeftWheel.rpm + frontRightWheel.rpm + rearLeftWheel.rpm + rearRightWheel.rpm) * 0.25f;
                    engineAudio.pitch = Mathf.Lerp(0.7f, 1.7f, Mathf.Abs(currentSpeed) / 120f);

                    if (!engineAudio.isPlaying)
                        engineAudio.Play();
                }

                if ((inputPoller != null && inputPoller.rightControllerSecondaryButton) || (keyboard != null && keyboard.mKey.wasPressedThisFrame))
                    OnPlayerExit();
            }
            else
            {
                if (!GPhysGorTag.isInVehicle)
                {
                    if ((inputPoller != null && inputPoller.rightGrab) || (keyboard != null && keyboard.enterKey.wasPressedThisFrame))
                    {
                        if (GorillaTagger.Instance != null && GorillaTagger.Instance.bodyCollider != null)
                        {
                            if (Vector3.Distance(GorillaTagger.Instance.bodyCollider.transform.position, transform.position) < 6f)
                                OnPlayerEnter();
                        }
                    }
                }
            }

            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 50f))
                lastValidPosition = transform.position;

            PreventFlipping();
            UpdateWheelVisuals();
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

        private void ApplyWheelPhysics()
        {
            ApplyWheelPhysics(motorTorque);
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

        public void OnPlayerEnter()
        {
            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                Debug.Log("Non Modded lobbies are not allowed to use vehicles.");
                return;
            }

            GPhysGorTag.isInVehicle = true;
            isPlayerControlling = true;
            rotationLast = GTPlayer.Instance.turnParent.transform.rotation;

            if (engineAudio != null)
                engineAudio.Play();
        }

        public void OnPlayerExit()
        {
            GPhysGorTag.isInVehicle = false;
            isPlayerControlling = false;

            if (engineAudio != null)
                engineAudio.Stop();

            GTPlayer.Instance.turnParent.transform.rotation = rotationLast;

            GorillaTagger.Instance.rigidbody.isKinematic = false;

            if (GTPlayer.Instance != null && seatTransform != null)
            {
                Camera mainCamera = Camera.main;

                Vector3 exitDirection = -seatTransform.right;

                if (mainCamera != null)
                {
                    Vector3 camRight = mainCamera.transform.right;

                    Vector3 toLeft = -seatTransform.right;
                    Vector3 toRight = seatTransform.right;

                    float leftDot = Vector3.Dot(camRight, toLeft);
                    float rightDot = Vector3.Dot(camRight, toRight);

                    exitDirection = leftDot > rightDot ? toLeft : toRight;
                }

                Vector3 exitOffset = exitDirection.normalized * 2f;

                Vector3 exitPosition = seatTransform.position + exitOffset + Vector3.up * 0.5f;

                GTPlayer.Instance.transform.position = exitPosition;
            }
        }

        private void PreventFlipping()
        {
            Vector3 euler = transform.eulerAngles;

            if (Mathf.Abs(Mathf.DeltaAngle(euler.z, 180f)) < 10f)
            {
                euler.z = 0f;
                transform.eulerAngles = euler;

                var rb = GetComponent<Rigidbody>();
                if (rb != null)
                    rb.angularVelocity = Vector3.zero;
            }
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
            if (collision.gameObject.GetComponent<GNPC>() != null) // npc type
            {
                if (this.gameObject.GetComponent<Rigidbody>() != null)
                {
                    // if the velocity is high enough, kill npc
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

        private void HandleBoostInput(UnityEngine.InputSystem.Keyboard keyboard, ControllerInputPoller inputPoller)
        {
            bool boostPressed = false;

            if (inputPoller != null && inputPoller.rightControllerPrimaryButton)
                boostPressed = true;

            if (keyboard != null && keyboard.leftShiftKey.wasPressedThisFrame)
                boostPressed = true;

            if (boostPressed && !isBoosting && boostCooldownTimer <= 0f)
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
