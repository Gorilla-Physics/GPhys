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
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Events;
using GPhys.Types;
using GPhys.Types.Objects.FlyingNPCs;
using UnityEngine.AI;
using System;
using System.Collections;
using GPhys.Types.Objects;
using GPhys.PhysNetwork;
using System.Linq;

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
                return "Driving";
            }

            public override void HandleForceChangeState(string newState)
            {
            }

            protected override void HandleStateChange()
            {

            }

            protected override void OnDie()
            {

            }

            protected override void Think()
            {
                if (!hasTarget)
                {
                    vehicle.GoToPoint(vehicle.transform.position + UnityEngine.Random.insideUnitSphere * 10f, int.MaxValue - 5f, 0.5f, () => hasTarget = false);
                }
            }
        }

        public Transform seatTransform;
        public Transform leavePoint;
        public AudioSource engineAudio;
        public bool useBuiltInAudio = true;

        public Action onPlayerEnter;
        public Action onPlayerLeave;

        public float enterDistance = 3.5f;
        public float exitOffset = 2f;
        public float exitHeight = 0.5f;

        public bool isPlayerControlling;
        private readonly VehicleRider rider = new();
        private readonly VehicleHandCollisions handCollisions = new();
        private bool vehicleCollidersReady, enterGripHeld, exitButtonHeld;
        protected Vector3 lastValidPosition;
        protected Quaternion rotationLast;

        public GNPC drivingGNPC;

        // map io pokes these. sandbox cars leave them alone.
        internal bool EntranceLocked, ExitLocked, EngineLocked, HandbrakeHeld;
        // source maps keep their own water. gives the surface height when the point is under it.
        internal Func<Vector3, float?> MapWater;
        internal virtual void ForceExit() => OnPlayerExit();

        public Vector3 movementInput;
        public bool primaryActionInput;
        public bool secondaryActionInput;
        private Vector3 _smoothedAvoidance = Vector3.zero;

        private Vector3 _periodicCenterOffset = Vector3.zero;
        private float _tightCorridorFactor = 0f;
        private Coroutine _centerScanCoroutine = null;
        private const float CenterScanInterval = 1.5f;      
        private const float CenterScanMaxRange = 7f;         
        private static readonly float[] CenterScanHeights = { 0.3f, 0.8f, 1.5f, 2.2f };
        private const float TightCorridorWidth = 5f;

        private static int obstacleMask = -1;
        private static int ObstacleMask => obstacleMask != -1 ? obstacleMask :
            obstacleMask = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        protected const float HullClearance = .2f;

        protected float FitWheelToModel(WheelCollider wheel, Transform wheelBone, float modelRadius)
        {
            if (wheel == null || wheelBone == null) return 0f;
            float radius = modelRadius * Mathf.Abs(transform.lossyScale.y);
            float colliderScale = Mathf.Max(1e-4f, Mathf.Abs(wheel.transform.lossyScale.y));
            wheel.radius = radius / colliderScale;
            float restDrop = wheel.suspensionDistance * colliderScale * (1f - wheel.suspensionSpring.targetPosition);
            Vector3 centreOffset = wheel.transform.TransformPoint(wheel.center) - wheel.transform.position;
            wheel.transform.position = wheelBone.position + transform.up * restDrop - centreOffset;
            return radius;
        }

        protected void KeepHullClear(WheelCollider[] wheels, float clearance)
        {
            Vector3 up = transform.up;
            float ground = float.MaxValue;
            foreach (var wheel in wheels)
            {
                if (wheel == null) continue;
                float scale = Mathf.Abs(wheel.transform.lossyScale.y);
                float restDrop = wheel.suspensionDistance * scale * (1f - wheel.suspensionSpring.targetPosition);
                Vector3 centre = wheel.transform.TransformPoint(wheel.center) - up * restDrop;
                ground = Mathf.Min(ground, Vector3.Dot(centre - transform.position, up) - wheel.radius * scale);
            }
            if (ground == float.MaxValue) return;
            float floor = ground + clearance;
            var body = GetComponent<Rigidbody>();
            foreach (var box in GetComponentsInChildren<BoxCollider>())
            {
                if (box.isTrigger || box.attachedRigidbody != body) continue;
                if (Vector3.Dot(box.transform.up, up) < .99f) continue;
                float scale = Mathf.Abs(box.transform.lossyScale.y);
                if (scale < 1e-5f) continue;
                Vector3 bottomWorld = box.transform.TransformPoint(box.center - Vector3.up * (box.size.y * .5f));
                float raise = (floor - Vector3.Dot(bottomWorld - transform.position, up)) / scale;
                if (raise <= 0f || raise > box.size.y * .8f) continue;
                box.size = new Vector3(box.size.x, box.size.y - raise, box.size.z);
                box.center += Vector3.up * (raise * .5f);
            }
        }

        protected void SeatWheelBone(WheelCollider wheel, Transform wheelBone)
        {
            if (wheel == null || wheelBone == null || !wheel.enabled || !wheel.gameObject.activeInHierarchy) return;
            wheel.GetWorldPose(out Vector3 centre, out _);
            Vector3 up = transform.up;
            wheelBone.position += up * Vector3.Dot(centre - wheelBone.position, up);
        }

        public DropShip.Container container;
        protected struct FeelerHit
        {
            public bool hit;
            public float normalizedDistance;
            public Vector3 surfaceNormal;
            public float angle;
        }

        protected virtual void OnEnable()
        {
            vehicleCollidersReady = false;
            RefreshHandCollisions();
        }

        protected virtual void OnTransformChildrenChanged() => RefreshHandCollisions();

        protected virtual void OnDisable()
        {
            if (isPlayerControlling) OnPlayerExit();
        }

        protected virtual void OnDestroy() => handCollisions.Clear();

        private void RefreshHandCollisions()
        {
            var body = GetComponentInParent<Rigidbody>();
            handCollisions.Refresh(body ? body.transform : transform);
        }

        protected virtual void Start()
        {
            RefreshHandCollisions();
            lastValidPosition = transform.position;
            container = this.AddComponent<DropShip.DefaultContainer>();
            GPhys.Types.Maps.Source.SourceVehicleClips.AddVehicle(GetComponentInParent<Rigidbody>());
        }

        protected virtual void FixedUpdate()
        {
            if (!vehicleCollidersReady)
            {
                RefreshHandCollisions();
                vehicleCollidersReady = true;
            }
            if (isPlayerControlling || drivingGNPC != null)
            {
                if (drivingGNPC == null)
                {
                    enterGripHeld = ControllerInputPoller.instance && ControllerInputPoller.instance.rightGrab;
                    CheckExitInput();
                    if (!isPlayerControlling) return;
                    HandlePlayerPosition();
                    if (!isPlayerControlling) return;
                }
                else
                {
                   // CheckAndRecoverFromStuck();
                }
                HandleVehicleInput();
            }
            else
            {
                CheckEnterInput();
            }

            PhysNetworking.PublishVehicleState(this);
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
            if (!rider.Active || !seatTransform || !ModdingLockedMeasures.isInModdedLobby) { OnPlayerExit(); return; }
            rider.Follow(VehicleSeatPose.Frame(seatTransform), SeatLookYaw);
        }

        private static float SeatLookYaw => HEVSuit.Instance?.isPCOrConsoleMode == true ? HEVSuit.FollowYawOffset : 0f;
        protected virtual Vector3 SeatEyePosition(GTPlayer player) => seatTransform.position;

        private IEnumerator CenterScanRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(CenterScanInterval);

                float totalLeft = 0f;
                float totalRight = 0f;
                int validSamples = 0;

                foreach (float h in CenterScanHeights)
                {
                    Vector3 scanOrigin = transform.position + Vector3.up * h;

                    float leftDist = CenterScanMaxRange;
                    float rightDist = CenterScanMaxRange;

                    if (Physics.Raycast(scanOrigin, -transform.right, out RaycastHit leftHit,
                                        CenterScanMaxRange, ObstacleMask))
                        leftDist = leftHit.distance;

                    if (Physics.Raycast(scanOrigin, transform.right, out RaycastHit rightHit,
                                        CenterScanMaxRange, ObstacleMask))
                        rightDist = rightHit.distance;

                    totalLeft += leftDist;
                    totalRight += rightDist;
                    validSamples++;

                    Vector3 diagLeft = (-transform.right + transform.forward).normalized;
                    Vector3 diagRight = (transform.right + transform.forward).normalized;

                    float diagLeftDist = CenterScanMaxRange;
                    float diagRightDist = CenterScanMaxRange;

                    if (Physics.Raycast(scanOrigin, -diagLeft, out RaycastHit dlHit,
                                        CenterScanMaxRange * 0.7f, ObstacleMask))
                        diagLeftDist = dlHit.distance;

                    if (Physics.Raycast(scanOrigin, diagRight, out RaycastHit drHit,
                                        CenterScanMaxRange * 0.7f, ObstacleMask))
                        diagRightDist = drHit.distance;

                    totalLeft += diagLeftDist * 0.5f;
                    totalRight += diagRightDist * 0.5f;
                    validSamples++;
                }

                if (validSamples > 0)
                {
                    float avgLeft = totalLeft / validSamples;
                    float avgRight = totalRight / validSamples;
                    float total = avgLeft + avgRight;

                    _tightCorridorFactor = Mathf.Clamp01(
                        1f - (total / (TightCorridorWidth * 2f)));

                    if (total > 0.1f)
                    {
                        float centerBias = (avgRight - avgLeft) * 0.5f;
                        float correctionStrength = Mathf.Clamp01(
                            Mathf.Abs(centerBias) / Mathf.Max(total * 0.5f, 0.1f));

                        _periodicCenterOffset = transform.right
                            * Mathf.Sign(centerBias)
                            * correctionStrength;
                    }
                    else
                    {
                        _periodicCenterOffset = Vector3.zero;
                    }
                }
            }
        }

        protected FeelerHit[] CastFeelers(float lookAhead, int count = 9, float halfSpread = 70f)
        {
            int effectiveCount = count + Mathf.RoundToInt(_tightCorridorFactor * 8f);
            float effectiveSpread = Mathf.Lerp(halfSpread, 50f, _tightCorridorFactor);

            Bounds bounds = GetVehicleBounds();
            Vector3 origin = transform.position +
                Vector3.up * Mathf.Max(bounds.extents.y * 0.4f, 0.3f);

            var results = new FeelerHit[effectiveCount];

            for (int i = 0; i < effectiveCount; i++)
            {
                float t = effectiveCount > 1 ? (float)i / (effectiveCount - 1) : 0.5f;
                float angle = Mathf.Lerp(-effectiveSpread, effectiveSpread, t);
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * transform.forward;

                if (Physics.Raycast(origin, dir, out RaycastHit hit, lookAhead, ObstacleMask))
                {
                    results[i] = new FeelerHit
                    {
                        hit = true,
                        normalizedDistance = hit.distance / lookAhead,
                        surfaceNormal = hit.normal,
                        angle = angle
                    };
                }
                else
                {
                    results[i] = new FeelerHit { hit = false, angle = angle };
                }
            }

            return results;
        }

        protected Vector3 ComputeAvoidanceSteering(float currentSpeed)
        {
            float lookAhead = Mathf.Clamp(currentSpeed * 1.5f + 3f, 3f, 14f);
            float sideRange = Mathf.Clamp(currentSpeed * 0.5f + 2f, 2f, 5f);

            float tightSideRange = Mathf.Lerp(sideRange, sideRange * 1.8f, _tightCorridorFactor);

            FeelerHit[] feelers = CastFeelers(lookAhead);       

            Vector3 rawForce = Vector3.zero;
            int forwardHitCount = 0;
            int forwardTotalCount = 0;

            foreach (var f in feelers)
            {
                bool isCentral = Mathf.Abs(f.angle) < 30f;
                if (isCentral) forwardTotalCount++;
                if (!f.hit) continue;
                if (isCentral) forwardHitCount++;

                float proximity = 1f - f.normalizedDistance;
                float weight = proximity * proximity;

                weight *= Mathf.Lerp(1f, 2.5f, _tightCorridorFactor);

                float centrality = 1f - Mathf.Abs(f.angle) / 70f;
                weight *= (0.5f + centrality);

                Vector3 deflect = f.angle >= 0f ? -transform.right : transform.right;
                Vector3 slide = Vector3.ProjectOnPlane(f.surfaceNormal, Vector3.up);
                if (slide.sqrMagnitude > 0.01f)
                    deflect = Vector3.Lerp(deflect, slide.normalized, 0.5f);

                rawForce += deflect * weight;
            }

            if (forwardTotalCount > 0 && forwardHitCount == forwardTotalCount)
                rawForce += -transform.forward * 2f;

            Vector3 sideOrigin = transform.position + Vector3.up * 0.4f;
            bool hitLeft = Physics.Raycast(sideOrigin, -transform.right, out RaycastHit lh, tightSideRange, ObstacleMask);
            bool hitRight = Physics.Raycast(sideOrigin, transform.right, out RaycastHit rh, tightSideRange, ObstacleMask);

            float leftDist = hitLeft ? lh.distance : tightSideRange;
            float rightDist = hitRight ? rh.distance : tightSideRange;

            if (hitLeft || hitRight)
            {
                float total = leftDist + rightDist;
                if (total > 0.01f)
                {
                    float imbalance = (rightDist - leftDist) / total;
                    float sideWeight = Mathf.Lerp(0.8f, 2.0f, _tightCorridorFactor)
                                       * Mathf.Abs(imbalance);

                    if (Mathf.Abs(imbalance) > 0.15f)        
                        rawForce += transform.right * (imbalance * sideWeight);
                }
            }

            if (_tightCorridorFactor > 0.25f)
            {
                float closeRange = 1.5f;
                bool veryNearLeft = hitLeft && leftDist < closeRange;
                bool veryNearRight = hitRight && rightDist < closeRange;

                if (veryNearLeft)
                    rawForce += transform.right * (1f - leftDist / closeRange) * 3f;
                if (veryNearRight)
                    rawForce += -transform.right * (1f - rightDist / closeRange) * 3f;
            }

            _smoothedAvoidance = Vector3.Lerp(_smoothedAvoidance, rawForce,
                                               Time.fixedDeltaTime * 6f);

            if (rawForce.sqrMagnitude < 0.001f)
                _smoothedAvoidance = Vector3.Lerp(_smoothedAvoidance, Vector3.zero,
                                                   Time.fixedDeltaTime * 10f);

            return _smoothedAvoidance;
        }

        protected virtual Vector3[] CenterPath(Vector3[] rawPath, float sampleRange = 5f)
        {
            if (rawPath == null || rawPath.Length < 2) return rawPath;

            var centered = new Vector3[rawPath.Length];
            centered[0] = rawPath[0];
            centered[rawPath.Length - 1] = rawPath[rawPath.Length - 1];

            for (int i = 1; i < rawPath.Length - 1; i++)
            {
                Vector3 dir = (rawPath[i + 1] - rawPath[i - 1]);
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
                dir.Normalize();

                Vector3 perp = Vector3.Cross(dir, Vector3.up).normalized;
                Vector3 pt = rawPath[i] + Vector3.up * 0.5f;

                float leftDist = sampleRange;
                float rightDist = sampleRange;

                if (Physics.Raycast(pt, -perp, out RaycastHit leftHit, sampleRange, ObstacleMask))
                    leftDist = leftHit.distance;
                if (Physics.Raycast(pt, perp, out RaycastHit rightHit, sampleRange, ObstacleMask))
                    rightDist = rightHit.distance;

                float centerOffset = (rightDist - leftDist) * 0.5f;
                centered[i] = rawPath[i] + perp * centerOffset;
            }

            return centered;
        }

        protected virtual Vector3[] SmoothPath(Vector3[] path, int passes = 3)
        {
            if (path == null || path.Length < 3) return path;

            var result = new Vector3[path.Length];
            Array.Copy(path, result, path.Length);

            for (int pass = 0; pass < passes; pass++)
            {
                for (int i = 1; i < result.Length - 1; i++)
                {
                    Vector3 smoothed = (result[i - 1] + result[i] + result[i + 1]) / 3f;
                    result[i] = new Vector3(smoothed.x, result[i].y, smoothed.z);
                }
            }

            return result;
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
                if (EngineLocked)
                {
                    movementInput = Vector3.zero;
                    primaryActionInput = false;
                }
                if (HandbrakeHeld) secondaryActionInput = true;
            }

            ApplyVehiclePhysics(movementInput, primaryActionInput, secondaryActionInput);
            UpdateVehicleAudio();
        }

        protected virtual void MoveInDirection(Vector3 direction) { movementInput = direction; }
        protected virtual void SetPrimaryAction(bool active) { primaryActionInput = active; }
        protected virtual void SetSecondaryAction(bool active) { secondaryActionInput = active; }
        protected virtual void ControlGNPC(GNPC npc) { drivingGNPC = npc; }
        protected virtual void ReleaseGNPC() { drivingGNPC = null; }

        protected virtual Vector3[] BestPath(Vector3 targetPoint, bool findNearbyNode = true)
        {
            NavMeshPath path = new NavMeshPath();
            Vector3 from = transform.position;
            Vector3[] result = Array.Empty<Vector3>();

            if (NavMesh.CalculatePath(from, targetPoint, NavMesh.AllAreas, path) && !findNearbyNode)
            {
                result = path.corners;
            }
            else if (NavMesh.SamplePosition(targetPoint, out var hit, 10f, NavMesh.AllAreas))
            {
                if (NavMesh.CalculatePath(from, hit.position, NavMesh.AllAreas, path))
                    result = path.corners;
            }
            else if (!findNearbyNode)
            {
                if (NavMesh.CalculatePath(from, targetPoint, NavMesh.AllAreas, path))
                    result = path.corners;
            }

            if (result.Length > 1)
            {
                result = CenterPath(result);
                result = SmoothPath(result);
            }

            return result;
        }

        public void GoToPoint(Vector3 point, bool findNearbyNode = true)
        {
            Vector3[] path = BestPath(point, findNearbyNode);
            MoveAlongPath(path, movementInput.y, 4);
        }

        public void GoToPoint(Vector3 point, float speed, float stoppingDistance = 4f, Action onComplete = null)
        {
            Vector3[] path = BestPath(point);
            MoveAlongPath(path, speed, stoppingDistance, onComplete);
        }

        public virtual void MoveAlongPath(Vector3[] path, float speed,
                                          float stoppingDistance = 4f, Action onComplete = null)
        {
            StartCoroutine(MoveAlongPath_I(path, speed, stoppingDistance, onComplete));
        }

        public virtual IEnumerator MoveAlongPath_I(
            Vector3[] path,
            float speed,
            float stoppingDistance = 4f,
            Action onComplete = null)
        {
            if (path == null || path.Length == 0)
                yield break;

            if (_centerScanCoroutine != null) StopCoroutine(_centerScanCoroutine);
            _centerScanCoroutine = StartCoroutine(CenterScanRoutine());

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

               // VisualDebug.Instance.DrawLine(this.GetInstanceID() + index + "_path", this.transform.position, target);

                Vector3 desiredDir = toTarget.normalized;

                float currentSpeed = rb != null
                    ? Vector3.ProjectOnPlane(rb.velocity, Vector3.up).magnitude
                    : 3f;

                Vector3 avoidance = ComputeAvoidanceSteering(currentSpeed);

                if (avoidance.sqrMagnitude > 0.001f)
                {
                    float maxAvoidBlend = Mathf.Lerp(0.35f, 0.55f, _tightCorridorFactor);
                    float avoidStrength = Mathf.Clamp01(avoidance.magnitude * 0.25f);
                    avoidStrength = Mathf.Min(avoidStrength, maxAvoidBlend);
                    desiredDir = Vector3.Slerp(desiredDir, avoidance.normalized, avoidStrength).normalized;
                }

                if (_periodicCenterOffset.sqrMagnitude > 0.001f)
                {
                    float centerBlend = Mathf.Lerp(0.1f, 0.45f, _tightCorridorFactor)
                                        * _periodicCenterOffset.magnitude;
                    centerBlend = Mathf.Clamp01(centerBlend);
                    desiredDir = Vector3.Slerp(desiredDir,
                                               (desiredDir + _periodicCenterOffset).normalized,
                                               centerBlend).normalized;
                }

                float steer = Mathf.Clamp(
                    Vector3.SignedAngle(transform.forward, desiredDir, Vector3.up) / 45f,
                    -1f, 1f);

                steer = Mathf.Clamp(steer * Mathf.Lerp(1f, 1.35f, _tightCorridorFactor), -1f, 1f);

                float dot = Vector3.Dot(transform.forward, desiredDir);

                float steerPenalty = 1f - (steer * steer * 0.6f);

                float throttle;
                if (dot < -0.75f)
                {
                    throttle = Mathf.Clamp(dot * steerPenalty, -0.4f, 0f);
                }
                else
                {
                    float minThrottle = Mathf.Lerp(0.15f, 0.35f, _tightCorridorFactor);
                    throttle = Mathf.Max(dot * steerPenalty, minThrottle);
                }

                Vector2 desiredInput = new Vector2(steer, throttle);
                currentInput = Vector2.Lerp(currentInput, desiredInput, Time.fixedDeltaTime * 7f);
                movementInput = currentInput;

                yield return new WaitForFixedUpdate();
            }

            movementInput = Vector2.zero;

            if (_centerScanCoroutine != null)
            {
                StopCoroutine(_centerScanCoroutine);
                _centerScanCoroutine = null;
            }

            onComplete?.Invoke();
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
            return Physics.Raycast(origin, direction, checkDistance,
                                   LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"));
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
                if (!IsObstacle(left, offset)) return left * offset;
                if (!IsObstacle(right, offset)) return right * offset;
                if (!IsObstacle(backward, offset)) return backward * offset;
            }
            else if (IsObstacle(left, offset)) { return right * offset; }
            else if (IsObstacle(right, offset)) { return left * offset; }

            return Vector3.zero;
        }

        protected virtual Vector2 GetMovementInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            Vector2 input = Vector2.zero;

            if (inputPoller != null)
                input = inputPoller.rightControllerPrimary2DAxis;

            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) input.y += 1f;
                if (keyboard.sKey.isPressed) input.y -= 1f;
                if (keyboard.aKey.isPressed) input.x -= 1f;
                if (keyboard.dKey.isPressed) input.x += 1f;
            }

            if (Gamepad.current != null)
                input += Gamepad.current.leftStick.ReadValue();

            return Vector2.ClampMagnitude(input, 1f);
        }

        protected virtual bool GetPrimaryActionInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            if (inputPoller != null && inputPoller.rightControllerPrimaryButton) return true;
            if (keyboard != null && keyboard.spaceKey.isPressed) return true;
            if (Gamepad.current != null && Gamepad.current.aButton.isPressed) return true;
            return false;
        }

        protected virtual bool GetSecondaryActionInput(ControllerInputPoller inputPoller, Keyboard keyboard)
        {
            if (inputPoller != null && inputPoller.leftControllerPrimaryButton) return true;
            if (keyboard != null && keyboard.eKey.wasPressedThisFrame) return true;
            if (Gamepad.current != null && Gamepad.current.bButton.wasPressedThisFrame) return true;
            return false;
        }

        protected virtual void CheckEnterInput()
        {
            var inputPoller = ControllerInputPoller.instance;
            bool grab = inputPoller && inputPoller.rightGrab;
            bool entered = grab && !enterGripHeld || Keyboard.current?.enterKey.wasPressedThisFrame == true;
            enterGripHeld = grab;
            if (entered && !EntranceLocked && !GPhysGorTag.isInVehicle && Plugin.Instance?.menuEnabled != true && CanPlayerEnter())
                OnPlayerEnter();
        }

        protected virtual bool CanPlayerEnter()
        {
            if (GorillaTagger.Instance?.bodyCollider == null) return false;

            float distance = Vector3.Distance(
                GorillaTagger.Instance.bodyCollider.transform.position,
                seatTransform ? seatTransform.position : transform.position);

            return distance < enterDistance;
        }

        protected virtual void CheckExitInput()
        {
            var inputPoller = ControllerInputPoller.instance;
            bool exit = inputPoller && inputPoller.rightControllerSecondaryButton;
            bool pressed = exit && !exitButtonHeld;
            exitButtonHeld = exit;
            if (ExitLocked) return;
            if (pressed || Keyboard.current?.mKey.wasPressedThisFrame == true) OnPlayerExit();
        }

        public virtual void OnPlayerEnter()
        {
            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                Log.Info("Non Modded lobbies are not allowed to use vehicles.");
                return;
            }

            var player = GTPlayer.Instance;
            if (GPhysGorTag.isInVehicle || !player || !player.headCollider || !player.bodyCollider || !player.turnParent ||
                !player.playerRigidBody || !seatTransform || !GorillaTagger.Instance || !GorillaTagger.Instance.offlineVRRig) return;
            if (!PhysNetworking.CanDriveVehicle(this)) return;
            if (player.isClimbing && player.CurrentClimber) player.EndClimbing(player.CurrentClimber, false);
            rotationLast = player.turnParent.transform.rotation;
            if (!rider.Mount(player, VehicleSeatPose.Frame(seatTransform), SeatEyePosition(player), SeatLookYaw)) return;

            GPhysGorTag.isInVehicle = true;
            GPhysGorTag.Vehicle = this;
            isPlayerControlling = true;

            var inputPoller = ControllerInputPoller.instance;
            exitButtonHeld = inputPoller && inputPoller.rightControllerSecondaryButton;

            OnVehicleEntered();
            onPlayerEnter?.Invoke();

            if (useBuiltInAudio)
            {
                if (engineAudio != null) engineAudio.Play();
            }
        }
        public void OnCollisionEnter(Collision collision)
        {
            if (collision == null || !SimulatesVehicle) return;

            var rb = gameObject.GetComponent<Rigidbody>();

            var npc = collision.gameObject.GetComponent<GNPC>();
            if (npc != null && rb != null && rb.velocity.magnitude > 3f)
                npc.TakeDamage(npc.GetType() != typeof(Hunter) ? 100f : 100000f, LocalNickname());

            if (rb != null && rb.velocity.magnitude > 3f)
                EZBHaptic.GPhysHaptics.PlayVehicleHaptic("vehicle", "collision");
        }

        public virtual void OnPlayerExit()
        {
            if (!isPlayerControlling) return;
            var tagger = GorillaTagger.Instance;
            var exitPosition = seatTransform && GTPlayer.Instance && tagger && tagger.offlineVRRig ?
                CalculateExitPosition() : (Vector3?)null;
            if (GPhysGorTag.Vehicle == this)
            {
                GPhysGorTag.isInVehicle = false;
                GPhysGorTag.Vehicle = null;
            }
            isPlayerControlling = false;
            rider.Dismount(exitPosition);

            OnVehicleExited();
            onPlayerLeave?.Invoke();

            if (useBuiltInAudio)
            {
                if (engineAudio != null) engineAudio.Stop();
            }

        }

        protected virtual Vector3 CalculateExitPosition()
        {
            if (seatTransform == null)
                return transform.position + Vector3.up * exitHeight;

            if (leavePoint != null)
                return leavePoint.position;

            Camera mainCamera = GTPlayer.Instance ? GTPlayer.Instance.mainCamera : Camera.main;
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

        protected virtual void UpdateLastValidPosition()
        {
            if (!Physics.Raycast(transform.position, Vector3.down, 100f, ObstacleMask))
                return;

            Bounds b = GetVehicleBounds();
            bool embedded = Physics.CheckBox(
                transform.position,
                b.extents * 0.85f,
                transform.rotation,
                ObstacleMask,
                QueryTriggerInteraction.Ignore);

            if (!embedded)
                lastValidPosition = transform.position;
        }

        public float StuckMoveThreshold = 0.5f;
        public float StuckRecoveryTime = 2f;
        public float _stuckTimer = 0f;

        protected virtual void CheckAndRecoverFromStuck()
        {
            bool hasControl = isPlayerControlling || drivingGNPC != null;
            if (!hasControl) return;

            bool hasInput = movementInput.sqrMagnitude > 0.09f;
            if (!hasInput)
            {
                _stuckTimer = 0f;
                return;
            }

            var rb = GetComponent<Rigidbody>();
            float speed = rb != null
                ? Vector3.ProjectOnPlane(rb.velocity, Vector3.up).magnitude
                : 0f;

            if (speed < StuckMoveThreshold)
                _stuckTimer += Time.fixedDeltaTime;
            else
                _stuckTimer = 0f;

            if (_stuckTimer < StuckRecoveryTime) return;
            _stuckTimer = 0f;

            if (rb != null)
            {
                Vector3 push = (transform.forward * movementInput.y
                              + transform.right * movementInput.x).normalized;
                push += Vector3.up * 0.4f;
                push.Normalize();

                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.AddForce(push * rb.mass * 10f, ForceMode.Impulse);
            }

            Bounds b = GetVehicleBounds();
            bool embedded = Physics.CheckBox(
                transform.position,
                b.extents * 0.85f,
                transform.rotation,
                ObstacleMask,
                QueryTriggerInteraction.Ignore);

            if (embedded)
            {
                transform.position = lastValidPosition;
                if (rb != null)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
        }
        internal bool SimulatesVehicle =>
            !TryGetComponent<NetworkedObject>(out var networked) || networked.isMine;

        internal void FinishRemoteVehicleClaim()
        {
            if (!EntranceLocked && CanPlayerEnter() && !GPhysGorTag.isInVehicle) OnPlayerEnter();
        }

        private Quaternion lastWeaponAim;
        private float nextWeaponAim;
        internal float NextNetworkVehicleState;

        public void SendCarAction(string action, params string[] extraData)
        {
            if (!SimulatesVehicle) return;
            if (action is "rotateweapon" or "rotateweaponapache")
            {
                if (extraData.Length == 0 || !PhysNetworking.TryReadWorldRotation(extraData[0], out var rotation) ||
                    Time.unscaledTime < nextWeaponAim || Quaternion.Angle(lastWeaponAim, rotation) < .2f) return;
                if (!PhysNetworking.PublishLegacyVehicleAim(this, action, extraData[0])) return;
                lastWeaponAim = rotation;
                nextWeaponAim = Time.unscaledTime + .08f;
                return;
            }
            PhysNetworking.PublishVehicleShot(this, action, extraData);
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
