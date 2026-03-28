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
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using GPhys.Abstracts;

namespace GPhys.Types.Objects.Vehicles
{
    public class Plane : GVehicle
    {
        public Rigidbody rb;
        public Collider planeCollider;
        public float thrustPower = -5000f;
        public float liftPower = 3000f;
        public float turnPower = 1500f;
        public float pitchPower = 1000f;
        public float rollPower = 800f;
        public float minSpeedForLift = 10f;
        public float maxLiftSpeed = 50f;
        public float dragFactor = 0.02f;

        public AudioSource oneHitSFX;
        public Transform centerOfLift;

        public bool isEngineRunning = false;
        public bool isPlayerInPlane = false;

        public UnityEvent onEngineStart;
        public UnityEvent onEngineStop;

        private float thrustInput;
        private float pitchInput;
        private float rollInput;
        private float yawInput;
        private float currentSpeed;

        protected override void Start()
        {
            base.Start();

            if (rb == null)
                rb = GetComponent<Rigidbody>();

            if (planeCollider == null)
                planeCollider = GetComponent<Collider>();

            if (rb != null)
                rb.drag = dragFactor;
        }

        protected override void FixedUpdate()
        {
            HandlePlaneInput();
            base.FixedUpdate();
            PreventExtremeAngles();
        }

        private void HandlePlaneInput()
        {
            var inputPoller = ControllerInputPoller.instance;
            var keyboard = Keyboard.current;

            thrustInput = 0f;
            pitchInput = 0f;
            rollInput = 0f;
            yawInput = 0f;

            if (isPlayerControlling && isEngineRunning)
            {
                if (XRSettings.isDeviceActive)
                {
                    if (inputPoller != null)
                    {
                        pitchInput = -inputPoller.rightControllerPrimary2DAxis.y;
                        rollInput = inputPoller.rightControllerPrimary2DAxis.x;
                        yawInput = inputPoller.leftControllerPrimary2DAxis.x;

                        if (inputPoller.rightControllerPrimaryButton)
                            thrustInput = 1f;
                    }
                }

                if (keyboard != null)
                {
                    if (keyboard.wKey.isPressed)
                        pitchInput -= 1f;
                    if (keyboard.sKey.isPressed)
                        pitchInput += 1f;
                    if (keyboard.aKey.isPressed)
                        rollInput -= 1f;
                    if (keyboard.dKey.isPressed)
                        rollInput += 1f;
                    if (keyboard.qKey.isPressed)
                        yawInput -= 1f;
                    if (keyboard.eKey.isPressed)
                        yawInput += 1f;
                    if (keyboard.spaceKey.isPressed)
                        thrustInput = 1f;
                }

                thrustInput = Mathf.Clamp01(thrustInput);
                pitchInput = Mathf.Clamp(pitchInput, -1f, 1f);
                rollInput = Mathf.Clamp(rollInput, -1f, 1f);
                yawInput = Mathf.Clamp(yawInput, -1f, 1f);
            }
        }

        protected override Vector2 GetMovementInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            // For planes, we handle input differently, so return zero here
            return Vector2.zero;
        }

        protected override bool GetPrimaryActionInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            // Engine start input when not running
            if (!isEngineRunning)
            {
                if (inputPoller != null && inputPoller.leftControllerPrimaryButton)
                    return true;

                if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
                    return true;
            }

            return false;
        }

        protected override void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction)
        {
            if (primaryAction && !isEngineRunning)
            {
                StartEngine();
                return;
            }

            if (!isEngineRunning)
                return;

            currentSpeed = rb.velocity.magnitude;

            // Apply thrust
            Vector3 thrust = transform.forward * thrustInput * thrustPower;
            rb.AddForce(thrust * Time.fixedDeltaTime);

            // Apply lift
            if (currentSpeed > minSpeedForLift)
            {
                float liftMultiplier = Mathf.Clamp01(
                    (currentSpeed - minSpeedForLift) / (maxLiftSpeed - minSpeedForLift)
                );
                float angleOfAttackFactor = Mathf.Clamp(
                    Vector3.Dot(transform.forward, rb.velocity.normalized),
                    0.1f,
                    1f
                );

                Vector3 lift = transform.up * liftPower * liftMultiplier * angleOfAttackFactor;

                if (centerOfLift != null)
                    rb.AddForceAtPosition(lift * Time.fixedDeltaTime, centerOfLift.position);
                else
                    rb.AddForce(lift * Time.fixedDeltaTime);
            }

            // Apply control inputs
            float controlEffectiveness = Mathf.Clamp01(currentSpeed / minSpeedForLift);

            rb.AddTorque(
                transform.right
                    * pitchInput
                    * pitchPower
                    * controlEffectiveness
                    * Time.fixedDeltaTime
            );
            rb.AddTorque(
                transform.forward
                    * rollInput
                    * rollPower
                    * controlEffectiveness
                    * Time.fixedDeltaTime
            );
            rb.AddTorque(
                transform.up * yawInput * turnPower * controlEffectiveness * Time.fixedDeltaTime
            );

            // Apply drag
            Vector3 drag = -rb.velocity * (rb.velocity.magnitude * dragFactor);
            rb.AddForce(drag);

            rb.angularVelocity *= 0.98f;
        }

        protected override void UpdateVehicleAudio()
        {
            if (engineAudio != null && isEngineRunning)
            {
                float targetPitch = Mathf.Lerp(0.5f, 1.8f, thrustInput);
                engineAudio.pitch = Mathf.Lerp(
                    engineAudio.pitch,
                    targetPitch,
                    Time.fixedDeltaTime * 2f
                );

                if (!engineAudio.isPlaying)
                    engineAudio.Play();
            }
            else if (engineAudio != null && !isEngineRunning && engineAudio.isPlaying)
            {
                engineAudio.Stop();
            }
        }

        protected override void OnVehicleEntered()
        {
            isPlayerInPlane = true;
            onPlayerEnter?.Invoke();
        }

        protected override void OnVehicleExited()
        {
            isPlayerInPlane = false;
            StopEngine();
            onPlayerLeave?.Invoke();
        }

        public void StartEngine()
        {
            isEngineRunning = true;
            onEngineStart?.Invoke();

            if (oneHitSFX != null)
                oneHitSFX.Play();
        }

        public void StopEngine()
        {
            isEngineRunning = false;
            onEngineStop?.Invoke();

            if (engineAudio != null)
                engineAudio.Stop();
        }

        public void AdjustDrag(float newDrag)
        {
            dragFactor = newDrag;
            if (rb != null)
                rb.drag = dragFactor;
        }

        private void PreventExtremeAngles()
        {
            return;

            Vector3 euler = transform.eulerAngles;

            if (
                Mathf.Abs(Mathf.DeltaAngle(euler.z, 180f)) < 5f
                || Mathf.Abs(Mathf.DeltaAngle(euler.x, 180f)) < 5f
            )
            {
                Vector3 upDirection = Vector3.up;
                Vector3 currentUp = transform.up;

                if (Vector3.Dot(currentUp, upDirection) < 0.1f)
                {
                    Vector3 targetForward = Vector3
                        .ProjectOnPlane(transform.forward, Vector3.up)
                        .normalized;
                    if (targetForward == Vector3.zero)
                        targetForward = Vector3.forward;

                    Quaternion targetRotation = Quaternion.LookRotation(targetForward, Vector3.up);
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        targetRotation,
                        Time.fixedDeltaTime * 2f
                    );

                    rb.angularVelocity *= 0.5f;
                }
            }
        }
    }
}
