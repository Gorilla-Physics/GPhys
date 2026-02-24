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
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace GPhys.Types.Objects.Vehicles
{
    public class Plane : MonoBehaviour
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

        public AudioSource engineAudio;
        public AudioSource oneHitSFX;

        public Transform centerOfLift;

        public Transform seatTransform;
        public Transform leavePoint;

        public bool isEngineRunning = false;
        public bool isPlayerInPlane = false;

        public UnityEvent onEngineStart;
        public UnityEvent onEngineStop;
        public UnityEvent onPlayerEnter;
        public UnityEvent onPlayerLeave;

        private bool isPlayerControlling;
        private float thrustInput;
        private float pitchInput;
        private float rollInput;
        private float yawInput;
        private float currentSpeed;
        private Vector3 lastValidPosition;
        public Quaternion rotationLast;

        private void Start()
        {
            if (rb == null)
                rb = GetComponent<Rigidbody>();

            if (planeCollider == null)
                planeCollider = GetComponent<Collider>();

            if (rb != null)
                rb.drag = dragFactor;

            lastValidPosition = transform.position;
        }

        private void FixedUpdate()
        {
            HandleInput();

            if (isPlayerControlling && isEngineRunning)
            {
                HandlePlayerPosition();
                ApplyFlightPhysics();
                CheckExitInput();
            }
            else if (isPlayerControlling && !isEngineRunning)
            {
                HandlePlayerPosition();
                CheckEngineStartInput();
                CheckExitInput();
            }
            else
            {
                CheckEnterInput();
            }

            UpdateAudio();

            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 100f))
                lastValidPosition = transform.position;

            PreventExtremeAngles();
        }

        private void HandleInput()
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

        private void CheckEngineStartInput()
        {
            var inputPoller = ControllerInputPoller.instance;
            var keyboard = Keyboard.current;

            bool startPressed = false;

            if (inputPoller != null && inputPoller.leftControllerPrimaryButton)
                startPressed = true;

            if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
                startPressed = true;

            if (startPressed)
                StartEngine();
        }

        private void HandlePlayerPosition()
        {
            var mainCamera = Camera.main;

            if (mainCamera != null && GTPlayer.Instance != null)
            {
                Vector3 headOffset =
                    mainCamera.transform.position - GTPlayer.Instance.transform.position;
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
        }

        private void ApplyFlightPhysics()
        {
            currentSpeed = rb.velocity.magnitude;

            Vector3 thrust = transform.forward * thrustInput * thrustPower;
            rb.AddForce(thrust * Time.fixedDeltaTime);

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

            Vector3 drag = -rb.velocity * (rb.velocity.magnitude * dragFactor);
            rb.AddForce(drag);

            rb.angularVelocity *= 0.98f;
        }

        private void UpdateAudio()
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

        private void CheckEnterInput()
        {
            if (!GPhysGorTag.isInVehicle)
            {
                var inputPoller = ControllerInputPoller.instance;
                var keyboard = Keyboard.current;

                bool enterPressed = false;

                if (inputPoller != null && inputPoller.rightGrab)
                    enterPressed = true;

                if (keyboard != null && keyboard.enterKey.wasPressedThisFrame)
                    enterPressed = true;

                if (enterPressed)
                {
                    if (
                        GorillaTagger.Instance != null
                        && GorillaTagger.Instance.bodyCollider != null
                    )
                    {
                        if (
                            Vector3.Distance(
                                GorillaTagger.Instance.bodyCollider.transform.position,
                                transform.position
                            ) < 6f
                        )
                            OnPlayerEnter();
                    }
                }
            }
        }

        private void CheckExitInput()
        {
            var inputPoller = ControllerInputPoller.instance;
            var keyboard = Keyboard.current;

            bool exitPressed = false;

            if (inputPoller != null && inputPoller.rightControllerSecondaryButton)
                exitPressed = true;

            if (keyboard != null && keyboard.mKey.wasPressedThisFrame)
                exitPressed = true;

            if (exitPressed)
                OnPlayerExit();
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

        public void OnPlayerEnter()
        {
            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                Debug.Log("Non Modded lobbies are not allowed to use vehicles.");
                return;
            }

            GPhysGorTag.isInVehicle = true;
            isPlayerControlling = true;
            isPlayerInPlane = true;
            rotationLast = GTPlayer.Instance.turnParent.transform.rotation;

            onPlayerEnter?.Invoke();
        }

        public void OnPlayerExit()
        {
            GPhysGorTag.isInVehicle = false;
            isPlayerControlling = false;
            isPlayerInPlane = false;

            StopEngine();
            onPlayerLeave?.Invoke();

            GTPlayer.Instance.turnParent.transform.rotation = rotationLast;
            GorillaTagger.Instance.rigidbody.isKinematic = false;

            if (GTPlayer.Instance != null && seatTransform != null)
            {
                Vector3 exitPosition =
                    leavePoint != null ? leavePoint.position : CalculateExitPosition();
                GTPlayer.Instance.transform.position = exitPosition;
            }
        }

        private Vector3 CalculateExitPosition()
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

            Vector3 exitOffset = exitDirection.normalized * 3f;
            return seatTransform.position + exitOffset + Vector3.up * 1f;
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
