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
using UnityEngine.InputSystem;
using UnityEngine.Events;
using GPhys.Types;
using GPhys.Types.Objects.FlyingNPCs;

namespace GPhys.Abstracts
{
    public abstract class GVehicle : MonoBehaviour
    {
        public Transform seatTransform;
        public Transform leavePoint;
        public AudioSource engineAudio;

        public UnityEvent onPlayerEnter;
        public UnityEvent onPlayerLeave;

        public float enterDistance = 3.5f;
        public float exitOffset = 2f;
        public float exitHeight = 0.5f;

        protected bool isPlayerControlling;
        protected Vector3 lastValidPosition;
        protected Quaternion rotationLast;

        public DropShip.Container container;

        protected virtual void Start()
        {
            lastValidPosition = transform.position;
            container = this.AddComponent<DropShip.DefaultContainer>();
        }

        protected virtual void FixedUpdate()
        {
            if (isPlayerControlling)
            {
                HandlePlayerPosition();
                HandleVehicleInput();
                CheckExitInput();
            }
            else
            {
                CheckEnterInput();
            }

            UpdateLastValidPosition();
        }

        protected virtual void HandlePlayerPosition()
        {
            if (seatTransform == null) return;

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
                if (HEVSuit.Instance.isPCOrConsoleMode)
                {
                    GTPlayer.Instance.turnParent.transform.rotation =
seatTransform.rotation * Quaternion.Euler(0f, HEVSuit.FollowYawOffset, 0f);

                }
                else
                {
                    GTPlayer.Instance.turnParent.transform.rotation = seatTransform.rotation;
                }
                GTHealth.Instance.DoLaunch(Vector3.zero);
            }
        }

        protected virtual void HandleVehicleInput()
        {
            var inputPoller = ControllerInputPoller.instance;
            var keyboard = Keyboard.current;

            // Get input values
            Vector2 movementInput = GetMovementInput(inputPoller, keyboard);
            bool primaryAction = GetPrimaryActionInput(inputPoller, keyboard);
            bool secondaryAction = GetSecondaryActionInput(inputPoller, keyboard);

            // Let derived classes handle the specific physics
            ApplyVehiclePhysics(movementInput, primaryAction, secondaryAction);

            // Handle audio
            UpdateVehicleAudio();
        }

        protected virtual Vector2 GetMovementInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            Vector2 input = Vector2.zero;

            if (inputPoller != null)
            {
                input = inputPoller.rightControllerPrimary2DAxis;
            }

            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) input.y += 1f;
                if (keyboard.sKey.isPressed) input.y -= 1f;
                if (keyboard.aKey.isPressed) input.x -= 1f;
                if (keyboard.dKey.isPressed) input.x += 1f;
            }

            return Vector2.ClampMagnitude(input, 1f);
        }

        protected virtual bool GetPrimaryActionInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            if (inputPoller != null && inputPoller.rightControllerPrimaryButton)
                return true;

            if (keyboard != null && keyboard.spaceKey.isPressed)
                return true;

            return false;
        }

        protected virtual bool GetSecondaryActionInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            if (inputPoller != null && inputPoller.leftControllerPrimaryButton)
                return true;

            if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
                return true;

            return false;
        }

        protected virtual void CheckEnterInput()
        {
            if (GPhysGorTag.isInVehicle) return;

            var inputPoller = ControllerInputPoller.instance;
            var keyboard = Keyboard.current;

            bool enterPressed = false;

            if (inputPoller != null && inputPoller.rightGrab)
                enterPressed = true;

            if (keyboard != null && keyboard.enterKey.wasPressedThisFrame)
                enterPressed = true;

            if (enterPressed && CanPlayerEnter())
            {
                OnPlayerEnter();
            }
        }

        protected virtual bool CanPlayerEnter()
        {
            if (GorillaTagger.Instance?.bodyCollider == null) return false;

            float distance = Vector3.Distance(
                GorillaTagger.Instance.bodyCollider.transform.position,
                transform.position
            );

            return distance < enterDistance;
        }

        protected virtual void CheckExitInput()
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

        public virtual void OnPlayerEnter()
        {
            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                Debug.Log("Non Modded lobbies are not allowed to use vehicles.");
                return;
            }

            GPhysGorTag.isInVehicle = true;
            isPlayerControlling = true;

            if (GTPlayer.Instance != null)
            {
                rotationLast = GTPlayer.Instance.turnParent.transform.rotation;
            }

            OnVehicleEntered();
            onPlayerEnter?.Invoke();

            if (engineAudio != null)
                engineAudio.Play();
        }

        public virtual void OnPlayerExit()
        {
            GPhysGorTag.isInVehicle = false;
            isPlayerControlling = false;

            OnVehicleExited();
            onPlayerLeave?.Invoke();

            if (engineAudio != null)
                engineAudio.Stop();

            if (GTPlayer.Instance != null)
            {
                GTPlayer.Instance.turnParent.transform.rotation = rotationLast;
            }

            if (GorillaTagger.Instance?.rigidbody != null)
            {
                GorillaTagger.Instance.rigidbody.isKinematic = false;
            }

            if (GTPlayer.Instance != null && seatTransform != null)
            {
                Vector3 exitPosition = CalculateExitPosition();
                GTPlayer.Instance.transform.position = exitPosition;
            }
        }

        protected virtual Vector3 CalculateExitPosition()
        {
            if (seatTransform == null)
                return transform.position + Vector3.up * exitHeight;

            if (leavePoint != null)
                return leavePoint.position;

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

            Vector3 exitOffset = exitDirection.normalized * this.exitOffset;
            return seatTransform.position + exitOffset + Vector3.up * exitHeight;
        }

        protected virtual void UpdateLastValidPosition()
        {
            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 100f))
            {
                lastValidPosition = transform.position;
            }
        }

        protected abstract void ApplyVehiclePhysics(Vector2 movementInput, bool primaryAction, bool secondaryAction);

        protected virtual void OnVehicleEntered() { }
        protected virtual void OnVehicleExited() { }
        protected virtual void UpdateVehicleAudio() { }

        protected virtual void PreventFlipping(float threshold = 10f)
        {
            Vector3 euler = transform.eulerAngles;

            if (Mathf.Abs(Mathf.DeltaAngle(euler.z, 180f)) < threshold)
            {
                euler.z = 0f;
                transform.eulerAngles = euler;

                var rb = GetComponent<Rigidbody>();
                if (rb != null)
                    rb.angularVelocity = Vector3.zero;
            }
        }
    }
}
