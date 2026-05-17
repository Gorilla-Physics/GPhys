using GorillaLocomotion;
using System;
using UnityEngine;
using UnityEngine.Events;

namespace GPhys.Types.Objects
{
    public class Seat : MonoBehaviour
    {
        public Transform seatTransform;
        public Transform leavePoint;
        public float enterDistance = 2.5f;
        public float exitOffset = 1.2f;
        public float exitHeight = 0.5f;

        public UnityEvent onPlayerEnter;
        public UnityEvent onPlayerLeave;

        private bool isPlayerSeated;
        private Quaternion rotationLast;

        private void FixedUpdate()
        {
            if (isPlayerSeated)
            {
                HandlePlayerPosition();
                CheckExitInput();
            }
            else
            {
                CheckEnterInput();
            }
        }

        private void HandlePlayerPosition()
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

        private void CheckEnterInput()
        {
            if (GPhysGorTag.isInVehicle) return;

            var inputPoller = ControllerInputPoller.instance;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            bool enterPressed = false;

            if (inputPoller != null && inputPoller.rightGrab) enterPressed = true;
            if (keyboard != null && keyboard.enterKey.wasPressedThisFrame) enterPressed = true;

            if (enterPressed && CanPlayerEnter())
                OnPlayerEnter();
        }

        private bool CanPlayerEnter()
        {
            if (GorillaTagger.Instance?.bodyCollider == null) return false;

            float distance = Vector3.Distance(
                GorillaTagger.Instance.bodyCollider.transform.position,
                transform.position);

            return distance < enterDistance;
        }

        private void CheckExitInput()
        {
            var inputPoller = ControllerInputPoller.instance;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            bool exitPressed = false;

            if (inputPoller != null && inputPoller.rightControllerSecondaryButton) exitPressed = true;
            if (keyboard != null && keyboard.mKey.wasPressedThisFrame) exitPressed = true;

            if (exitPressed) OnPlayerExit();
        }

        public void OnPlayerEnter()
        {
            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                Debug.Log("Non Modded lobbies are not allowed to use seats.");
                return;
            }

            GPhysGorTag.isInVehicle = true;
            isPlayerSeated = true;

            if (GTPlayer.Instance != null)
                rotationLast = GTPlayer.Instance.turnParent.transform.rotation;

            onPlayerEnter?.Invoke();
        }

        public void OnPlayerExit()
        {
            GPhysGorTag.isInVehicle = false;
            isPlayerSeated = false;

            onPlayerLeave?.Invoke();

            if (GTPlayer.Instance != null)
                GTPlayer.Instance.turnParent.transform.rotation = rotationLast;

            if (GorillaTagger.Instance?.rigidbody != null)
                GorillaTagger.Instance.rigidbody.isKinematic = false;

            if (GTPlayer.Instance != null && seatTransform != null)
            {
                Vector3 exitPosition = CalculateExitPosition();
                GTPlayer.Instance.transform.position = exitPosition;
            }
        }

        private Vector3 CalculateExitPosition()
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

            Vector3 exitOff = exitDirection.normalized * this.exitOffset;
            return seatTransform.position + exitOff + Vector3.up * exitHeight;
        }
    }
}
