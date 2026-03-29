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
using UnityEngine.AI;
using System;
using System.Collections;

namespace GPhys.Abstracts
{
    public abstract class GVehicle : MonoBehaviour
    {
        public class VehicleDriver : GNPC
        {
            public override string NpcClass => "Friendly";
            public GVehicle vehicle;
            public bool hasTarget = false;

            public override string GetCurrentState()
            {
                // throw new NotImplementedException();
                return "Driving";
            }

            public override void HandleForceChangeState(string newState)
            {
                // throw new NotImplementedException();
            }

            protected override void HandleStateChange()
            {

            }

            protected override void OnDie()
            {

            }

            protected override void Think()
            {
                // just drive to close points and whenever we get close to a point, pick a new one. if we have a target, drive to it
                if (!hasTarget)
                {
                    vehicle.GoToPoint(vehicle.transform.position + UnityEngine.Random.insideUnitSphere * 10f, int.MaxValue - 5f, 0.5f, () => hasTarget = false);
                }
            }
        }

        public Transform seatTransform;
        public Transform leavePoint;
        public AudioSource engineAudio;

        public UnityEvent onPlayerEnter;
        public UnityEvent onPlayerLeave;

        public float enterDistance = 3.5f;
        public float exitOffset = 2f;
        public float exitHeight = 0.5f;

        public bool isPlayerControlling;
        protected Vector3 lastValidPosition;
        protected Quaternion rotationLast;

        public GNPC drivingGNPC;

        // for npc
        public Vector3 movementInput;
        public bool primaryActionInput;
        public bool secondaryActionInput;

        public DropShip.Container container;

        protected virtual void Start()
        {
            lastValidPosition = transform.position;
            container = this.AddComponent<DropShip.DefaultContainer>();
        }

        protected virtual void FixedUpdate()
        {
            if (isPlayerControlling || drivingGNPC != null)
            {
                if (drivingGNPC == null)
                {
                    HandlePlayerPosition();
                    CheckExitInput();
                }
                HandleVehicleInput();
            }
            else
            {
                CheckEnterInput();
            }

            UpdateLastValidPosition();
        }

        public void MakeThisAuto()
        {
            if (drivingGNPC == null)
            {
                var driver = this.gameObject.AddComponent<VehicleDriver>();
                driver.vehicle = this;
                ControlGNPC(driver);
            }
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
            if (seatTransform == null) return;

            if (drivingGNPC == null)
            {
                var inputPoller = ControllerInputPoller.instance;
                var keyboard = Keyboard.current;

                movementInput = GetMovementInput(inputPoller, keyboard);
                primaryActionInput = GetPrimaryActionInput(inputPoller, keyboard);
                secondaryActionInput = GetSecondaryActionInput(inputPoller, keyboard);
            }

            ApplyVehiclePhysics(movementInput, primaryActionInput, secondaryActionInput);

            UpdateVehicleAudio();
        }

        // best for npcs
        protected virtual void MoveInDirection(Vector3 direction)
        {
            movementInput = direction;
        }
        protected virtual void SetPrimaryAction(bool active)
        {
            primaryActionInput = active;
        }
        protected virtual void SetSecondaryAction(bool active)
        {
            secondaryActionInput = active;
        }
        protected virtual void ControlGNPC(GNPC npc)
        {
            drivingGNPC = npc;
        }
        protected virtual void ReleaseGNPC()
        {
            drivingGNPC = null;
        }

        protected virtual Vector3[] BestPath(Vector3 targetPoint, bool findNearbyNode = true)
        {
            NavMeshPath path = new NavMeshPath();
            Vector3 from = transform.position;
            Vector3[] result = Array.Empty<Vector3>();

            if (NavMesh.CalculatePath(from, targetPoint, NavMesh.AllAreas, path) && !findNearbyNode)
                return path.corners;

            if (NavMesh.SamplePosition(targetPoint, out var hit, 10f, NavMesh.AllAreas))
            {
                if (NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path))
                    result = path.corners;
            }
            else if (!findNearbyNode)
            {
                if (NavMesh.CalculatePath(from, targetPoint, NavMesh.AllAreas, path))
                    result = path.corners;
            }

            return result;
        }
        public void GoToPoint(Vector3 point, bool findNearbyNode = true)
        {
            Vector3[] path = BestPath(point, findNearbyNode);
            MoveAlongPath(path, movementInput.y, 0.5f);
        }

        public void GoToPoint(Vector3 point, float speed, float stoppingDistance = 0.5f, Action onComplete = null)
        {
            Vector3[] path = BestPath(point);
            MoveAlongPath(path, speed, stoppingDistance, onComplete);
        }

        public virtual void MoveAlongPath(Vector3[] path, float speed, float stoppingDistance = 0.5f, Action onComplete = null)
        {
            StartCoroutine(MoveAlongPath_I(path, speed, stoppingDistance, onComplete));
        }

        protected Bounds GetVehicleBounds()
        {
            Bounds? totalBounds = null;
            var renderers = GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var smr in renderers)
            {
                if (totalBounds == null)
                    totalBounds = smr.bounds;
                else
                    totalBounds.Value.Encapsulate(smr.bounds);
            }
            return totalBounds ?? new Bounds(transform.position, Vector3.one);
        }

        protected bool IsObstacle(Vector3 direction, float distance)
        {
            Bounds bounds = GetVehicleBounds();
            Vector3 origin = transform.position + Vector3.up * bounds.extents.y * 0.5f;
            float checkDistance = distance + bounds.extents.magnitude * 0.5f;
            return Physics.Raycast(origin, direction, checkDistance, LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"));
        }
        protected Vector3 GetAvoidanceOffset(Vector3 desiredDirection)
        {
            Bounds bounds = GetVehicleBounds();
            float offset = bounds.extents.x + 0.5f; 

            Vector3 left = -transform.right;
            Vector3 right = transform.right;
            Vector3 forward = transform.forward;
            Vector3 backward = -transform.forward;

            if (IsObstacle(forward, offset))
            {
                if (!IsObstacle(left, offset))
                    return left * offset;
                if (!IsObstacle(right, offset))
                    return right * offset;
                if (!IsObstacle(backward, offset))
                    return backward * offset;
            }
            else if (IsObstacle(left, offset))
            {
                return right * offset;
            }
            else if (IsObstacle(right, offset))
            {
                return left * offset;
            }
            return Vector3.zero;
        }

        public virtual IEnumerator MoveAlongPath_I(Vector3[] path, float speed, float stoppingDistance = 0.5f, Action onComplete = null)
        {
            if (path == null || path.Length == 0)
                yield break;

            var rb = GetComponent<Rigidbody>();
            int index = 0;
            Vector2 currentInput = Vector2.zero;

            while (index < path.Length)
            {
                Vector3 target = path[index];
                Vector3 toTarget = target - transform.position;
                toTarget.y = 0f;

                float distance = toTarget.magnitude;

                if (distance < stoppingDistance)
                {
                    index++;
                    continue;
                }

                Vector3 desiredDir = toTarget.normalized;
                Vector3 avoidance = GetAvoidanceOffset(desiredDir);
                if (avoidance != Vector3.zero)
                    desiredDir += avoidance.normalized;
                float steer = Mathf.Clamp(Vector3.SignedAngle(transform.forward, desiredDir, Vector3.up) / 45f, -1f, 1f);
                float forward = Mathf.Clamp01(Vector3.Dot(transform.forward, desiredDir));

                Vector2 desiredInput = new Vector2(steer, forward);
                currentInput = Vector2.Lerp(currentInput, desiredInput, Time.fixedDeltaTime * 3f); 

                movementInput = currentInput;

                yield return new WaitForFixedUpdate();
            }

            movementInput = Vector2.zero;
            onComplete?.Invoke();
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

            if(Gamepad.current != null)
            {
                input += Gamepad.current.leftStick.ReadValue();
            }

            return Vector2.ClampMagnitude(input, 1f);
        }

        protected virtual bool GetPrimaryActionInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            if (inputPoller != null && inputPoller.rightControllerPrimaryButton)
                return true;

            if (keyboard != null && keyboard.spaceKey.isPressed)
                return true;

            if (Gamepad.current != null && Gamepad.current.aButton.isPressed)
                return true;

            return false;
        }

        protected virtual bool GetSecondaryActionInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            if (inputPoller != null && inputPoller.leftControllerPrimaryButton)
                return true;

            if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
                return true;

            if (Gamepad.current != null && Gamepad.current.bButton.wasPressedThisFrame)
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
