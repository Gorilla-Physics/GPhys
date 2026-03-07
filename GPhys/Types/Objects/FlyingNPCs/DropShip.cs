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

using GPhys.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class DropShip : GNPC
    {
        public override string NpcClass => "Combine";

        private enum State
        {
            Idle,
            Patrol,
            Hunt,
            Approaching,
            Deploying,
            SpawningUnits,
            Retreating,
            PickingUpContainer,
            DroppingContainer,
            Dead
        }

        private State currentState = State.Patrol;

        private const float DROPSHIP_MAX_SPEED = 40f;
        private const float DROPSHIP_ACCEL_RATE = 25f;
        private const float DROPSHIP_GRAVITY = 0f;
        private const float DROPSHIP_FORCE = 35f;
        private const float DROPSHIP_TURN_SPEED = 45f;
        private const float DROPSHIP_UPRIGHT_FORCE = 18f;
        private const float DROPSHIP_STABILIZATION_FORCE = 12f;

        public float cruiseSpeed = 30f;
        public float maxSpeed = DROPSHIP_MAX_SPEED;
        public float acceleration = DROPSHIP_ACCEL_RATE;
        public float turnSpeed = 45f;
        public float uprightForce = DROPSHIP_UPRIGHT_FORCE;
        public float stabilizationForce = DROPSHIP_STABILIZATION_FORCE;
        public float hoverHeight = 35f;

        public float maxBankAngle = 15f;
        public float maxPitchAngle = 12f;
        public float bankSensitivity = 1.2f;
        public float stabilizationSpeed = 2f;
        public float rotationDamping = 4f;

        public float detectionRange = 100f;
        public float deploymentRange = 80f;
        public float retreatRange = 150f;
        public int maxUnitsToSpawn = 7;
        public float unitSpawnInterval = 2f;
        public float deploymentTime = 15f;

        public Rigidbody rb;
        public Animator animator;
        public AudioSource engineAudioSource;
        public AudioSource alarmAudioSource;
        public ParticleSystem[] engineEffects;
        public ParticleSystem deploymentEffect;
        public Transform containerAttachment;
        public GameObject containerPrefab;

        public AudioClip[] engineSounds;
        public AudioClip[] alarmSounds;
        public AudioClip[] deploymentSounds;

        private Vector3 m_vecDesiredFaceDir = Vector3.forward;
        private Vector3 m_vecTargetPosition;
        private float m_flGoalSpeed = 0f;
        private Vector3 m_vecRandomOffset = Vector3.zero;
        private float m_flRandomOffsetTime = -100f;

        private Vector3 previousPosition;
        private float currentBankAngle = 0f;
        private float currentPitchAngle = 0f;

        private Transform currentTarget;
        private Vector3 deploymentPosition;
        private Vector3 patrolTarget;
        private GameObject activeContainer;
        private int unitsSpawned = 0;
        private float lastUnitSpawnTime = 0f;
        private float deploymentStartTime = 0f;
        private bool isDeploying = false;

        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 25f;
        private bool mindControlDeploying = false;
        private bool mindControlDeployDebounce = false;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.6f;

        private float moveXAnimPID_Integral = 0f;
        private float moveXAnimPID_LastError = 0f;
        private float moveZAnimPID_Integral = 0f;
        private float moveZAnimPID_LastError = 0f;

        private const float animPID_Kp = 2.0f;
        private const float animPID_Ki = 0.5f;
        private const float animPID_Kd = 0.2f;

        public bool startWithContainer = true;
        private DropShipContainer activeDropShipContainer;
        private float lastShootTime = 0f;
        private float shootInterval = 0.08f;

        private const float DROP_HOVER_HEIGHT = 4.3176f;
        private const float ENEMY_NEAR_DIST = 40f;
        private const float PLAYER_NEAR_DIST = 40f;
        private const float CLEAN_SPOT_RADIUS = 8f;
        private const float FLATNESS_THRESHOLD = 0.95f;

        private DropShipContainer cachedNearestContainer = null;

        // Cache the calculated spots to avoid recalculating every frame
        private Vector3 cachedPickupSpot = Vector3.zero;
        private Vector3 cachedDropSpot = Vector3.zero;
        private bool hasCalculatedPickupSpot = false;
        private bool hasCalculatedDropSpot = false;

        private Vector3 m_vecOptimalPickupPosition = Vector3.zero;
        private Quaternion m_quatOptimalPickupRotation = Quaternion.identity;
        private bool m_bRecalculatePickupTransform = true;
        private float m_flPickupPrecisionThreshold = 0.5f;
        private float m_flRotationPrecisionThreshold = 5f;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 700f;
            isDangerous = true;
            isMachineryOrPowerful = true;

            containerPrefab = Plugin.Instance.DropshipContainerPrefab;

            base.Start();

            InitializeComponents();
            SetupAudio();
            SetRandomPatrolTarget();

            previousPosition = transform.position;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            cameraDistance = 40f;
            cameraHeight = 8f;
        }

        private void InitializeComponents()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            animator = GetComponentInChildren<Animator>();

            engineAudioSource = GetComponent<AudioSource>();
            if (engineAudioSource == null)
                engineAudioSource = gameObject.AddComponent<AudioSource>();

            var audioSources = GetComponents<AudioSource>();
            if (audioSources.Length > 1)
                alarmAudioSource = audioSources[1];
            else
            {
                var alarmAudio = new GameObject("AlarmAudio");
                alarmAudio.transform.SetParent(transform, false);
                alarmAudioSource = alarmAudio.AddComponent<AudioSource>();
            }

            SetupRigidbody();

            if (containerAttachment == null)
                containerAttachment = FindBone("D_ship.cargo_attachment") ?? transform;

            if (startWithContainer)
            {
                GrabContainer();
            }
        }

        public void GrabContainer(DropShipContainer container = null)
        {
            if (containerPrefab != null && activeDropShipContainer == null)
            {
                GameObject containerObj = null;
                if (container == null)
                {
                    containerObj = Instantiate(containerPrefab, containerAttachment.position, containerAttachment.rotation);
                }
                else
                {
                    containerObj = container.gameObject;
                }
                Destroy(containerObj.GetComponent<Rigidbody>());
                containerObj.transform.SetParent(containerAttachment, true);
                containerObj.transform.localPosition = Vector3.zero;
                containerObj.transform.localRotation = Quaternion.identity;

                if (containerObj.GetComponent<DropShipContainer>() == null)
                    activeDropShipContainer = containerObj.AddComponent<DropShipContainer>();
                else
                    activeDropShipContainer = containerObj.GetComponent<DropShipContainer>();
                activeDropShipContainer.spawnPoint = activeDropShipContainer.transform.FindBone("DS_Container.Base");
                activeDropShipContainer.shooterAttachment = activeDropShipContainer.transform.FindBone("GunRot");
                activeDropShipContainer.animator = containerObj.GetComponentInChildren<Animator>();
                activeDropShipContainer.FindBone("Colliders").gameObject.SetActive(false);
                activeDropShipContainer.Close();

                activeContainer = containerObj;
            }
        }

        private void SetupRigidbody()
        {
            rb.useGravity = false;
            rb.mass = 150f;
            rb.drag = 0.2f;
            rb.angularDrag = 3f;
            rb.linearDamping = 0.6f;
            rb.angularDamping = 0.2f;
            rb.freezeRotation = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        private void SetupAudio()
        {
            engineAudioSource.spatialBlend = 1f;
            engineAudioSource.rolloffMode = AudioRolloffMode.Linear;
            engineAudioSource.maxDistance = 200f;
            engineAudioSource.loop = true;

            alarmAudioSource.spatialBlend = 1f;
            alarmAudioSource.rolloffMode = AudioRolloffMode.Linear;
            alarmAudioSource.maxDistance = 150f;

            if (engineSounds != null && engineSounds.Length > 0)
            {
                engineAudioSource.clip = engineSounds[0];
                engineAudioSource.Play();
            }
        }

        private void HandleMindControlInput()
        {
            if (!mindControl) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;

            Vector3 movementInput = Vector3.zero;

            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;
            if (keyboard.eKey.isPressed) movementInput.y += 1f;
            if (keyboard.qKey.isPressed) movementInput.y -= 1f;

            mindControlMovementInput = movementInput.normalized;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlDeploying = mouse.leftButton.wasPressedThisFrame;

                if (mindControlDeploying && !mindControlDeployDebounce)
                {
                    mindControlDeployDebounce = true;
                    if (currentState != State.Deploying && currentState != State.SpawningUnits)
                    {
                        StartDeployment();
                    }
                }
                else if (!mindControlDeploying)
                {
                    mindControlDeployDebounce = false;
                }
            }

            if (mindControlMovementInput.magnitude > 0.1f && mindControlCamera != null)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;
                Vector3 cameraUp = Vector3.up;

                cameraForward.y = 0;
                cameraForward.Normalize();

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x +
                                       cameraUp * mindControlMovementInput.y) * mindControlSpeed;

                m_vecTargetPosition = transform.position + worldMovement;
                m_vecDesiredFaceDir = cameraForward;
            }
            else
            {
                m_vecTargetPosition = transform.position;
            }
        }

        public bool hasContainerAnim = false;
        public override void FixedUpdate()
        {
            if (isDead) return;

            base.FixedUpdate();

            if (mindControl && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
            }
        }

        protected override void Think()
        {
            if (isDead) return;

            if (mindControl)
            {
                if (mindControlCamera == null)
                {
                    CreateMindControlCamera();
                }
                HandleMindControlCameraInput();
                HandleMindControlInput();
                return;
            }
            else
            {
                if (mindControlCamera != null)
                {
                    DestroyMindControlCamera();
                }
            }

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
        }

        private void Update()
        {
            if (isDead) return;

            base.Update();

            if (mindControl)
            {
                HandleMindControlMovement();
            }
            else
            {
                HandleFlightMovement();
            }

            UpdateFlightPhysics();
            UpdateStabilization();
            UpdateAudio();

            AnimationUpdate();

            HandleContainerShooting();
          /*  string debugText = $"State: {currentState}\nTarget: {(currentTarget != null ? currentTarget.name : "None")}\nHas Container: {activeDropShipContainer != null}";

            VisualDebug.Instance.DrawText(GetInstanceID().ToString(), debugText, this.transform.position, Color.white, 1f);*/
        }

        private Vector3 FindOptimalDropOrPickupSpot(bool forPickup)
        {
            List<Transform> targets = new List<Transform>();
            if (!forPickup)
            {
                targets.AddRange(sharedPotentialTargets.Where(t => t != null && t != GlobalGorillaTransform));
                if (GlobalGorillaTransform != null)
                    targets.Add(GlobalGorillaTransform);
            }
            else
            {
                var containers = FindObjectsOfType<DropShipContainer>();
                targets.AddRange(containers.Select(c => c.transform));
            }

            PathFinder.PathNode bestNode = null;
            float bestScore = float.MaxValue;

            foreach (var node in PathFinder.Nodes)
            {
                if (node.Type != PathFinder.PathNode.NodeType.Ground)
                    continue;

                float minDist = targets.Count > 0 ? targets.Min(t => Vector3.Distance(node.Position, t.position)) : float.MaxValue;
                bool isNearTarget = minDist < (forPickup ? PLAYER_NEAR_DIST : ENEMY_NEAR_DIST);

                if (Physics.Raycast(node.Position + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 5f, groundLayer))
                {
                    float flatness = Vector3.Dot(hit.normal, Vector3.up);
                    if (flatness < FLATNESS_THRESHOLD)
                        continue;
                }
                else
                {
                    continue;
                }

                float score = isNearTarget ? minDist : 1000f + UnityEngine.Random.value * 100f;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestNode = node;
                }
            }

            if (bestNode == null)
                bestNode = PathFinder.GetRandomGroundNode();

            return bestNode != null ? bestNode.Position + Vector3.up * DROP_HOVER_HEIGHT : transform.position;
        }

        private void HandleContainerShooting()
        {
            if (activeDropShipContainer == null || activeDropShipContainer.shooterAttachment == null)
                return;

            Transform target = FindTargetWithinDistance(50f);
            if (target != null)
            {
                activeDropShipContainer.shooterAttachment.position = target.position;

                if (Time.time - lastShootTime > shootInterval)
                {
                    ShootLibrary.Instance.FireAtTarget(
                        BulletType.GunshipMachine,
                        activeDropShipContainer.FindBone("ShootEnd"),
                        target
                    );
                    activeDropShipContainer.FindBone("vfx_Muzzle_LaserBlue").GetComponent<ParticleSystem>().Play();
                    activeDropShipContainer.FindBone("vfx_Muzzle_LaserBlue").GetComponent<AudioSource>().PlayOneShot(activeDropShipContainer.FindBone("vfx_Muzzle_LaserBlue").GetComponent<AudioSource>().clip);
                    lastShootTime = Time.time;
                }
            }
        }
        private void TryPickupContainer()
        {
            if (activeDropShipContainer != null) return;
            if (cachedNearestContainer == null) return; 

            float dist = Vector3.Distance(transform.position, cachedNearestContainer.transform.position);
            if (dist < 11f)
            {
                GrabContainer(cachedNearestContainer);
                cachedNearestContainer = null;
            }
        }

        private void TryDropContainer()
        {
            if (activeDropShipContainer == null) return;

            float distToDrop = Vector3.Distance(transform.position, m_vecTargetPosition);
            if (distToDrop < 6f)
            {
                var containerTransform = activeDropShipContainer.transform;
                var containerRigidbody = activeDropShipContainer.AddComponent<Rigidbody>();
                var collidersBone = activeDropShipContainer.transform.FindBone("Colliders");
                DropShipContainer cont = activeDropShipContainer;

                containerTransform.SetParent(null, true);

                if (containerRigidbody != null)
                {
                    containerRigidbody.isKinematic = false;
                    containerRigidbody.mass = 12f;
                    containerRigidbody.angularDamping = 1.5f;
                    containerRigidbody.velocity = Vector3.zero;
                }

                if (collidersBone != null && collidersBone.gameObject != null)
                    collidersBone.gameObject.SetActive(true);

                activeDropShipContainer = null;
                activeContainer = null;

                StartCoroutine(SpawnNPCs(cont));
            }
        }

        private IEnumerator SpawnNPCs(DropShipContainer cont)
        {
            cont.Open();
            Debug.Log("Spawning NPCs at container location...");
            int interval = 2;
            int iterations = Random.Range(3, 6);
            for (int i = 0; i < iterations; i++)
            {
                cont.SpawnUnit();
                yield return new WaitForSeconds(2f);
            }
        }

        private Transform FindTargetWithinDistance(float maxDistance)
        {
            Transform bestTarget = null;
            float closest = float.MaxValue;
            foreach (var t in sharedPotentialTargets)
            {
                if (t == null) continue;
                float dist = Vector3.Distance(transform.position, t.position);
                if (dist < maxDistance && dist < closest)
                {
                    closest = dist;
                    bestTarget = t;
                }
            }
            return bestTarget;
        }
        private float animSmoothTime = 0.15f; // much lower is usually right for animation blending

        private float currentMoveX;
        private float currentMoveZ;
        private float moveXVelocity;
        private float moveZVelocity;

        private float smoothedVelX;
        private float smoothedVelZ;
        private float smoothedVelXVelocity;
        private float smoothedVelZVelocity;

        public void AnimationUpdate()
        {
            const string moveXParam = "MoveX";
            const string moveZParam = "MoveZ";

            if (animator == null) { Debug.LogWarning("Animator not assigned!"); return; }
            if (rb == null) { Debug.LogWarning("Rigidbody not assigned!"); return; }

            Vector3 localVelocity = transform.InverseTransformDirection(rb.velocity);

            // Normalize by the horizontal magnitude so values stay in [-1, 1] range
            // while preserving the directional ratio between X and Z.
            // This gives full animation range of motion regardless of actual speed.
            float horizontalSpeed = new Vector2(localVelocity.x, localVelocity.z).magnitude;
            Vector3 normalizedVelocity = horizontalSpeed > 0.001f
                ? new Vector3(localVelocity.x / horizontalSpeed, 0f, localVelocity.z / horizontalSpeed)
                : Vector3.zero;

            smoothedVelX = Mathf.SmoothDamp(smoothedVelX, normalizedVelocity.x, ref smoothedVelXVelocity, animSmoothTime);
            smoothedVelZ = Mathf.SmoothDamp(smoothedVelZ, normalizedVelocity.z, ref smoothedVelZVelocity, animSmoothTime);

            currentMoveX = Mathf.SmoothDamp(currentMoveX, smoothedVelX, ref moveXVelocity, animSmoothTime);
            currentMoveZ = Mathf.SmoothDamp(currentMoveZ, smoothedVelZ, ref moveZVelocity, animSmoothTime);

            animator.SetFloat(moveXParam, currentMoveX);
            animator.SetFloat(moveZParam, currentMoveZ);

            if (activeContainer != null)
            {
                animator.SetFloat("hasContainer", 1f);
                hasContainerAnim = true;
            }
            else
            {
                animator.SetFloat("hasContainer", 0f);
                hasContainerAnim = false;
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl) return;

            Vector3 accel;
            ComputeVelocity(m_vecTargetPosition, out accel);
            ComputeAngularVelocity(accel, m_vecDesiredFaceDir);
            Flight();
        }

        private void HandleFlightMovement()
        {
            Vector3 targetPos = m_vecTargetPosition;
            float maxSpeed = DROPSHIP_MAX_SPEED;
            float accelRate = DROPSHIP_ACCEL_RATE * 0.8f;

            switch (currentState)
            {
                case State.PickingUpContainer:
                    // Use cached pickup spot
                    targetPos = cachedPickupSpot;
                    m_vecTargetPosition = targetPos;
                    MoveAboveThenDescend(targetPos, true);
                    break;

                case State.DroppingContainer:
                    // Use cached drop spot
                    targetPos = cachedDropSpot;
                    m_vecTargetPosition = targetPos;
                    MoveAboveThenDescend(targetPos, false);
                    break;

                case State.Deploying:
                case State.SpawningUnits:
                    targetPos = patrolTarget;
                    m_vecTargetPosition = targetPos;
                    break;

                case State.Approaching:
                    if (currentTarget != null)
                        targetPos = GetOptimalDeploymentPosition();
                    m_vecTargetPosition = targetPos;
                    break;

                default:
                    targetPos = patrolTarget;
                    m_vecTargetPosition = targetPos;
                    break;
            }

            Vector3 vecTargetPosition = ComputeActualTargetPosition(maxSpeed, 1.2f, true);
            Vector3 desiredFaceDir = (currentState != State.Patrol || currentState != State.Idle) && currentTarget != null ?
                ComputeActualTargetPosition(currentTarget.position, maxSpeed, 1.2f, true) : vecTargetPosition;

            Vector3 accel;
            UpdateFacingDirection(desiredFaceDir, currentTarget != null);
            ComputeVelocity(vecTargetPosition, out accel);
            ComputeAngularVelocity(accel, m_vecDesiredFaceDir);
            Flight();
        }
        private void MoveAboveThenDescend(Vector3 target, bool forPickup)
        {
            Vector3 aboveTarget = new Vector3(target.x, transform.position.y, target.z);
            float horizontalDist = Vector3.Distance(aboveTarget, transform.position);

            if (horizontalDist > 6f)
            {
                m_vecTargetPosition = aboveTarget;
            }
            else
            {
                m_vecTargetPosition = target;
                float verticalDist = Mathf.Abs(transform.position.y - target.y);
                if (verticalDist < 1.5f)
                {
                    if (forPickup)
                        TryPickupContainer();
                    else
                        TryDropContainer();
                }
            }
        }

        private Vector3 ComputeActualTargetPosition(float flSpeed, float dt, bool bApplyNoise)
        {
            if (bApplyNoise && Time.time >= m_flRandomOffsetTime)
            {
                m_vecRandomOffset = new Vector3(
                    UnityEngine.Random.Range(-5f, 5f),
                    UnityEngine.Random.Range(-3f, 3f),
                    UnityEngine.Random.Range(-5f, 5f)
                );
                m_flRandomOffsetTime = Time.time + 1.0f;
            }

            Vector3 dest = m_vecTargetPosition - transform.position;
            float flDistToDesired = dest.magnitude;
            if (flDistToDesired > flSpeed * dt)
            {
                float scale = (flSpeed * dt) / flDistToDesired;
                dest *= scale;
            }
            dest += transform.position;

            if (bApplyNoise)
                dest += m_vecRandomOffset;

            return dest;
        }

        public Vector3 ComputeActualTargetPosition(Vector3 targetBase, float flSpeed, float dt, bool bApplyNoise)
        {
            if (bApplyNoise && Time.time >= m_flRandomOffsetTime)
            {
                m_vecRandomOffset = new Vector3(
                    UnityEngine.Random.Range(-5f, 5f),
                    UnityEngine.Random.Range(-3f, 3f),
                    UnityEngine.Random.Range(-5f, 5f)
                );
                m_flRandomOffsetTime = Time.time + 1.0f;
            }

            Vector3 dest = targetBase - transform.position;
            float flDistToDesired = dest.magnitude;
            if (flDistToDesired > flSpeed * dt)
            {
                float scale = (flSpeed * dt) / flDistToDesired;
                dest *= scale;
            }
            dest += transform.position;

            if (bApplyNoise)
                dest += m_vecRandomOffset;

            return dest;
        }

        private void UpdateFacingDirection(Vector3 vecActualDesiredPosition, bool forceDesiredDir = false)
        {
            Vector3 targetDir = m_vecTargetPosition - transform.position;
            Vector3 desiredDir = vecActualDesiredPosition - transform.position;

            targetDir.Normalize();
            desiredDir.Normalize();

            if (forceDesiredDir)
            {
                m_vecDesiredFaceDir = desiredDir;
                return;
            }

            if (currentTarget != null)
            {
                m_vecDesiredFaceDir = targetDir;
            }
            else
            {
                m_vecDesiredFaceDir = desiredDir;
            }
        }

        private void ComputeVelocity(Vector3 vecTargetPosition, out Vector3 pVecAccel)
        {
            Vector3 deltaPos = vecTargetPosition - transform.position;
            float dt = 1.5f;
            pVecAccel = new Vector3();
            pVecAccel.x = (deltaPos.x - rb.velocity.x * dt) / (dt * dt);
            pVecAccel.y = (deltaPos.y - rb.velocity.y * dt) / (dt * dt);
            pVecAccel.z = (deltaPos.z - rb.velocity.z * dt) / (dt * dt) + DROPSHIP_GRAVITY;

            pVecAccel.x = Mathf.Clamp(pVecAccel.x, -6f, 6f);
            pVecAccel.y = Mathf.Clamp(pVecAccel.y, -6f, 6f);
            pVecAccel.z = Mathf.Clamp(pVecAccel.z, -8f, 12f);

            Vector3 force = pVecAccel * rb.mass * 1.0f;
            rb.AddForce(force, ForceMode.Force);
        }

        private void ComputeAngularVelocity(Vector3 vecGoalUp, Vector3 vecFacingDirection)
        {
            if (isDead) return;

            if (m_vecDesiredFaceDir.magnitude > 0.1f)
            {
                Vector3 targetDirection = m_vecDesiredFaceDir;
                targetDirection.y = 0;

                if (targetDirection.magnitude > 0.1f)
                {
                    float currentYaw = transform.eulerAngles.y;
                    float targetYaw = Quaternion.LookRotation(targetDirection).eulerAngles.y;

                    float angleDifference = Mathf.DeltaAngle(currentYaw, targetYaw);
                    float rotationSpeed = Mathf.Clamp(angleDifference * 0.5f, -DROPSHIP_TURN_SPEED, DROPSHIP_TURN_SPEED);

                    Vector3 currentAngularVelocity = rb.angularVelocity;
                    currentAngularVelocity.y = rotationSpeed * Mathf.Deg2Rad;
                    rb.angularVelocity = currentAngularVelocity;
                }
            }
        }

        private void Flight()
        {
            if (rb == null) return;

            if (m_flGoalSpeed < DROPSHIP_MAX_SPEED)
                m_flGoalSpeed += DROPSHIP_ACCEL_RATE * Time.fixedDeltaTime * 0.6f;

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            Vector3 angVel = rb.angularVelocity * Mathf.Rad2Deg;
            float flSide = Vector3.Dot(m_vecDesiredFaceDir, right);

            float yawForce = flSide * 25f;
            angVel.y = Mathf.Lerp(angVel.y, yawForce, Time.fixedDeltaTime * 2.5f);
            angVel.y *= 0.95f;

            float altitudeCorrection = 0f;
            float desiredY = m_vecTargetPosition.y;
            float altitudeError = desiredY - transform.position.y;
            altitudeCorrection = Mathf.Clamp(altitudeError * 1.5f, -DROPSHIP_FORCE, DROPSHIP_FORCE);

            float requiredUpwardForce = DROPSHIP_GRAVITY * rb.mass;
            float totalUpwardForce = (DROPSHIP_FORCE * 0.5f) + altitudeCorrection + requiredUpwardForce * 0.9f;

            Vector3 vecImpulse = up * totalUpwardForce;
            rb.AddForce(vecImpulse, ForceMode.Force);

            rb.angularVelocity = angVel * Mathf.Deg2Rad;
        }

        private void UpdateFlightPhysics()
        {
            if (rb == null) return;
        }

        private void UpdateStabilization()
        {
            Vector3 currentPosition = transform.position;
            Vector3 movementVector = currentPosition - previousPosition;

            float targetBankAngle = 0f;
            float targetPitchAngle = 0f;

            if (movementVector.magnitude > 0.01f)
            {
                Vector3 movementDirection = movementVector.normalized;
                Vector3 rightDirection = transform.right;
                Vector3 forwardDirection = transform.forward;

                float sidewaysMovement = Vector3.Dot(movementDirection, rightDirection);
                targetBankAngle = sidewaysMovement * maxBankAngle * bankSensitivity;

                float forwardMovement = Vector3.Dot(movementDirection, forwardDirection);
                if (forwardMovement > 0.1f)
                {
                    targetPitchAngle = maxPitchAngle * forwardMovement;
                }
                else if (forwardMovement < -0.1f)
                {
                    targetPitchAngle = -maxPitchAngle * 0.5f * Mathf.Abs(forwardMovement);
                }
            }

            targetBankAngle = Mathf.Clamp(targetBankAngle, -maxBankAngle, maxBankAngle);
            targetPitchAngle = Mathf.Clamp(targetPitchAngle, -maxPitchAngle * 0.5f, maxPitchAngle);

            currentBankAngle = Mathf.Lerp(currentBankAngle, targetBankAngle, Time.deltaTime * stabilizationSpeed);
            currentPitchAngle = Mathf.Lerp(currentPitchAngle, targetPitchAngle, Time.deltaTime * stabilizationSpeed);

            Vector3 targetEulerAngles = new Vector3(currentPitchAngle, transform.eulerAngles.y, currentBankAngle);
            Quaternion targetRotation = Quaternion.Euler(targetEulerAngles);

            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * stabilizationSpeed);

            Vector3 dampedAngularVelocity = rb.angularVelocity / (1f + rotationDamping * Time.deltaTime);
            rb.angularVelocity = dampedAngularVelocity;

            previousPosition = currentPosition;
        }

        private void UpdateAudio()
        {
            if (engineAudioSource != null)
            {
                float velocityFactor = Mathf.Clamp01(rb.velocity.magnitude / maxSpeed);
                engineAudioSource.pitch = Mathf.Lerp(0.8f, 1.2f, velocityFactor);
                engineAudioSource.volume = Mathf.Lerp(0.7f, 1f, velocityFactor);
            }

            if (alarmAudioSource != null && (currentState == State.Deploying || currentState == State.SpawningUnits))
            {
                if (!alarmAudioSource.isPlaying && alarmSounds != null && alarmSounds.Length > 0)
                {
                    alarmAudioSource.clip = alarmSounds[UnityEngine.Random.Range(0, alarmSounds.Length)];
                    alarmAudioSource.Play();
                }
            }
            else if (alarmAudioSource != null && alarmAudioSource.isPlaying)
            {
                alarmAudioSource.Stop();
            }
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
            {
                sharedPotentialTargets.Add(GlobalGorillaTransform);
            }

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = Plugin.SpawnedGNPCs_GNPCType;
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead || npc.IsCombine) continue;

                if (npc is Scientist sci && !sci.IsDead)
                    sharedPotentialTargets.Add(sci.transform);
                else if (npc is BarneyCalhoun barney && !barney.IsDead)
                    sharedPotentialTargets.Add(barney.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime) return;
            if((currentState != State.Patrol || currentState != State.Idle) && didJustDeploy)
            {
                currentTarget = null;
                return;
            }
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance < detectionRange && distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != currentTarget)
            {
                currentTarget = bestTarget;
            }
        }

        public bool pickUpContainerAfterDeploy = false;
        public bool didJustDeploy = false;

        private void UpdateState()
        {
            State newState = currentState;

            switch (currentState)
            {
                case State.Patrol:
                    if (activeDropShipContainer == null && ((didJustDeploy && pickUpContainerAfterDeploy) || !didJustDeploy))
                        newState = State.PickingUpContainer;
                    else if (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= deploymentRange && activeDropShipContainer != null)
                        newState = State.Approaching;
                    else if (Vector3.Distance(transform.position, patrolTarget) < 20f)
                        SetRandomPatrolTarget();
                    break;

                case State.PickingUpContainer:
                    if (activeDropShipContainer != null)
                        newState = State.Patrol;
                    break;

                case State.Approaching:
                    if (activeDropShipContainer != null && currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= 80f)
                    {
                        newState = State.DroppingContainer;
                    }
                    else if (currentTarget == null || Vector3.Distance(transform.position, currentTarget.position) > retreatRange)
                    {
                        newState = State.Patrol;
                    }
                    break;

                case State.DroppingContainer:
                    if (activeDropShipContainer == null)
                        newState = State.Deploying;
                    break;

                case State.Deploying:
                    if (Time.time - deploymentStartTime > 5f && !isDeploying)
                    {
                        StartUnitSpawning();
                        didJustDeploy = true;
                        newState = State.Patrol;
                        this.DelayedAction(10f, () => didJustDeploy = false);
                    }
                    break;

                case State.SpawningUnits:
                    if (unitsSpawned >= maxUnitsToSpawn || (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) > retreatRange))
                    {
                        FinishDeployment();
                        newState = State.Retreating;
                    }
                    break;

                case State.Retreating:
                    if (Vector3.Distance(transform.position, patrolTarget) < 30f)
                    {
                        newState = State.Patrol;
                        SetRandomPatrolTarget();
                    }
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            currentState = newState;

            switch (newState)
            {
                case State.Patrol:
                    SetRandomPatrolTarget();
                    hasCalculatedPickupSpot = false;
                    hasCalculatedDropSpot = false;
                    cachedNearestContainer = null; 
                    break;

                case State.PickingUpContainer:
                    if (!hasCalculatedPickupSpot)
                    {
                        cachedNearestContainer = FindNearestLooseContainer();
                        cachedPickupSpot = cachedNearestContainer != null
                            ? cachedNearestContainer.transform.position + Vector3.up * DROP_HOVER_HEIGHT
                            : FindOptimalDropOrPickupSpot(true);
                        hasCalculatedPickupSpot = true;
                    }
                    break;
                case State.DroppingContainer:
                    if (!hasCalculatedDropSpot)
                    {
                        cachedDropSpot = FindOptimalDropOrPickupSpot(false);
                        hasCalculatedDropSpot = true;
                    }
                    break;
                case State.Retreating:
                    SetRetreatTarget();
                    break;
            }
        }


        private DropShipContainer FindNearestLooseContainer()
        {
            var containers = FindObjectsOfType<DropShipContainer>();
            DropShipContainer nearest = null;
            float bestDist = float.MaxValue;
            foreach (var c in containers)
            {
                float dist = Vector3.Distance(transform.position, c.transform.position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    nearest = c;
                }
            }
            return nearest;
        }
        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.SpawningUnits:
                    HandleUnitSpawning();
                    break;
            }
        }

        private void StartDeployment()
        {
            deploymentPosition = GetOptimalDeploymentPosition();
            deploymentStartTime = Time.time;
            isDeploying = true;

            if (deploymentSounds != null && deploymentSounds.Length > 0)
            {
                engineAudioSource.PlayOneShot(deploymentSounds[UnityEngine.Random.Range(0, deploymentSounds.Length)]);
            }
        }

        private void StartUnitSpawning()
        {
            unitsSpawned = 0;
            lastUnitSpawnTime = Time.time;
        }

        private void HandleUnitSpawning()
        {
            if (Time.time - lastUnitSpawnTime >= unitSpawnInterval && unitsSpawned < maxUnitsToSpawn)
            {
                SpawnUnit();
                unitsSpawned++;
                lastUnitSpawnTime = Time.time;
            }
        }

        private void SpawnUnit()
        {
            if (activeContainer == null) return;

        }

        private void FinishDeployment()
        {
            isDeploying = false;

            if (activeContainer != null)
            {
                Destroy(activeContainer);
                activeContainer = null;
            }
        }

        private Vector3 GetOptimalDeploymentPosition()
        {
            if (currentTarget == null)
                return transform.position + Vector3.up * hoverHeight;

            Vector3 raycastedPos = currentTarget.position - Vector3.up * 100f;
            if (Physics.Raycast(currentTarget.position + Vector3.up * 50f, Vector3.down, out RaycastHit hitInfo, 200f, groundLayer))
            {
                raycastedPos = hitInfo.point;
            }

            var groundNode = PathFinder.GetClosestNode(raycastedPos, PathFinder.PathNode.NodeType.Ground);
            if (groundNode != null)
            {
                return groundNode.Position + Vector3.up * hoverHeight;
            }

            return currentTarget.position + Vector3.up * hoverHeight;
        }

        private void SetRandomPatrolTarget()
        {
            var airNode = PathFinder.GetRandomAirNode(transform.position.y);
            if (airNode != null)
            {
                patrolTarget = airNode.Position;
            }
            else
            {
                Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 100f;
                float randomHeight = UnityEngine.Random.Range(30f, 60f);
                patrolTarget = transform.position + new Vector3(randomOffset.x, randomHeight - transform.position.y, randomOffset.y);
            }
        }

        private void SetRetreatTarget()
        {
            Vector2 randomDirection = UnityEngine.Random.insideUnitCircle * 200f;
            patrolTarget = transform.position + new Vector3(randomDirection.x, 50f, randomDirection.y);
        }

        private Transform FindBone(string name)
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

        protected override void HandleStateChange()
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            if (engineAudioSource != null)
                engineAudioSource.Stop();
            if (alarmAudioSource != null)
                alarmAudioSource.Stop();

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 0.8f;
                rb.angularDrag = 0.5f;
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * 50f, ForceMode.Impulse);
            }

            if (activeContainer != null)
            {
                Destroy(activeContainer);
            }

            StartNamedCoroutine("DeathSequence", DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            float deathTime = 0f;

            while (deathTime < 8f)
            {
                if (UnityEngine.Random.value < 0.15f)
                {
                    Vector3 explosionPos = transform.position + UnityEngine.Random.insideUnitSphere * 8f;
                    ExplosionLibrary.Instance.Explode("VisualGunship", explosionPos);
                }

                deathTime += Time.deltaTime;
                yield return null;
            }

            Vector3 finalExplosionPos = transform.position;
            ExplosionLibrary.Instance.Explode("VisualGunship", finalExplosionPos);

            Destroy(gameObject, 0.1f);
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        public override void TakeDamage(float damage)
        {
            base.TakeDamage(damage);

            if (UnityEngine.Random.value < 0.2f && currentState != State.Retreating)
            {
                ChangeState(State.Retreating);
            }
        }

        public class DropShipContainer : MonoBehaviour
        {
            public Transform spawnPoint;
            public Transform shooterAttachment;
            public Animator animator;

            public void Open()
            {
                animator.SetBool("isOpen", true);
            }
            public void Close()
            {
                animator.SetBool("isOpen", false);
            }

            public void Update()
            {

            }

            public void SpawnUnit()
            {
                if (spawnPoint == null) return;
                Debug.Log("Spawning unit at " + spawnPoint.position);
                Plugin.Instance.SpawnHeadcrab(spawnPoint.position, spawnPoint.rotation);
            }
        }
    }
}
