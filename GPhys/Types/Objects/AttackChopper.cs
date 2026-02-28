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
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace GPhys.Types.Objects
{
    public class AttackChopper : GNPC
    {
        public override string NpcClass => "Combine";

        private enum State
        {
            Idle,
            Patrol,
            Hunt,
            Attack,
            Evade,
            Charging,
            Firing,
            Dead,
            MindControlled
        }

        private State currentState = State.Patrol;

        private const float CHOPPER_MAX_SPEED = 50f;
        private const float CHOPPER_MAX_FIRING_SPEED = 30f;
        private const float CHOPPER_ACCEL_RATE = 30f;
        private const float HELICOPTER_GRAVITY = 20f;
        private const float HELICOPTER_DT = 0.1f;
        private const float HELICOPTER_FORCE_BLEND = 0.8f;

        public float cruiseSpeed = 25f;
        public float maxSpeed = CHOPPER_MAX_SPEED;
        public float maxSpeedFiring = CHOPPER_MAX_FIRING_SPEED;
        public float acceleration = CHOPPER_ACCEL_RATE;
        public float turnSpeed = 60f;
        public float uprightForce = 20f;
        public float stabilizationForce = 15f;
        public float hoverHeight = 30f;


        public float maxBankAngle = 29f;
        public float maxPitchAngle = 24.18004f;
        public float bankSensitivity = 1.8f;
        public float stabilizationSpeed = 2f;
        public float rotationDamping = 3f;

        public float detectionRange = 80f;
        public float loseTargetRange = 120f;
        public float attackRange = 120f;
        public float gunRange = 320f;
        public float bombRange = 80f;

        private float m_flForce = 40f;
        private Vector3 m_vecDesiredFaceDir = Vector3.forward;
        private Vector3 m_vecTargetPosition;
        private float m_flGoalSpeed = 0f;
        private float m_flInitialSpeed = 0f;
        private float m_flRandomOffsetTime = -100f;
        private Vector3 m_vecRandomOffset = Vector3.zero;
        private Vector3 m_vecAngAcceleration = Vector3.zero;
        private float m_flGoalRollDmg = 0f;

        private Vector3 previousPosition;
        private float currentBankAngle = 0f;
        private float currentPitchAngle = 0f;

        public float gunDamage = 8f;
        public float gunFireRate = 0.02f;
        public float bombDamage = 100f;
        public float bombCooldown = 3f;
        public float chargeTime = 2f;

        public Rigidbody rb;
        public Animator animator;
        public AudioSource rotorAudioSource;
        public AudioSource weaponAudioSource;
        public ParticleSystem muzzleFlashEffect;
        public ParticleSystem[] smokeEffects;

        public AudioClip chargeUp;
        public AudioClip gunSound;
        public AudioClip[] bombSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] deathSounds;

        public Transform[] gunMounts;
        public Transform[] bombMounts;
        public Transform searchLightMount;

        public MultiAimConstraint Left;
        public MultiAimConstraint Right;
        private float aimBlendSpeed = 5f;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private Vector3 desiredPosition;
        private Vector3 desiredVelocity;

        private float lastGunTime;
        private float lastBombTime;
        private float lastStateChangeTime;
        private float chargeStartTime;

        private bool isAttacking = false;
        private bool canSeeTarget = false;
        private int smokeLevel = 0;

        private bool mindControlShooting = false;
        private bool mindControlBombing = false;

        private Vector3 mindControlMovementInput = Vector3.zero;

        private float mindControlSpeed = 40f;
        private Vector3 mindControlTargetPosition = Vector3.zero;


        public bool chargeUpDebounce = false;



        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;

        public static GameObject BombPrefab;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 400f;
            isDangerous = true;
            isMachineryOrPowerful = true;

            base.Start();

            InitializeComponents();
            SetupWeaponMounts();
            SetupEffects();

            SetRandomPatrolTarget();
            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            previousPosition = transform.position;

            Left = FindBone("Left")?.GetComponent<MultiAimConstraint>();
            Right = FindBone("Right")?.GetComponent<MultiAimConstraint>();
        }

        private void InitializeComponents()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            animator = GetComponentInChildren<Animator>();

            rotorAudioSource = GetComponent<AudioSource>();
            if (rotorAudioSource == null)
                rotorAudioSource = gameObject.AddComponent<AudioSource>();
            if (weaponAudioSource == null)
            {
                var weaponAudio = new GameObject("WeaponAudio");
                weaponAudio.transform.SetParent(transform, false);
                weaponAudio.transform.localPosition = Vector3.zero;
                weaponAudioSource = weaponAudio.AddComponent<AudioSource>();
                weaponAudioSource.spatialBlend = rotorAudioSource.spatialBlend;
                weaponAudioSource.minDistance = rotorAudioSource.minDistance;
                weaponAudioSource.maxDistance = rotorAudioSource.maxDistance;
                weaponAudioSource.rolloffMode = rotorAudioSource.rolloffMode;
                weaponAudioSource.volume = rotorAudioSource.volume;
            }

            SetupRigidbody();
        }

        private void UpdateTailAimConstraints()
        {
            if (Left == null || Right == null)
                return;

            Vector3 localVel = transform.InverseTransformDirection(rb.velocity);

            float rightWeight = Mathf.Clamp01(localVel.x);
            float leftWeight = Mathf.Clamp01(-localVel.x);

            float total = rightWeight + leftWeight;
            if (total > 1f)
            {
                rightWeight /= total;
                leftWeight /= total;
            }

            Right.weight = Mathf.Lerp(Right.weight, rightWeight, Time.deltaTime * aimBlendSpeed);
            Left.weight = Mathf.Lerp(Left.weight, leftWeight, Time.deltaTime * aimBlendSpeed);
        }

        private void SetupRigidbody()
        {
            rb.useGravity = false;
            rb.mass = 3f;
            rb.drag = 0.3f;
            rb.angularDrag = 2f;
            rb.freezeRotation = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        private void SetupWeaponMounts()
        {
            gunMounts = new Transform[] { FindBone("Shot") };
            if (gunMounts == null || gunMounts.Length == 0)
            {
                gunMounts = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    var mount = this.FindBone($"GunMount_{i}") ?? new GameObject($"GunMount_{i}").transform;
                    mount.SetParent(transform);
                    gunMounts[i] = mount;
                }
            }

            bombMounts = new Transform[] { FindBone("Chopper.Deploy_Mech_Forward") };
            if (bombMounts == null || bombMounts.Length == 0)
            {
                bombMounts = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    var mount = this.FindBone($"BombMount_{i}") ?? new GameObject($"BombMount_{i}").transform;
                    mount.SetParent(transform);
                    bombMounts[i] = mount;
                }
            }
        }

        private void SetupEffects()
        {
            muzzleFlashEffect = FindBone("vfx_MuzzleFlash_01").GetComponent<ParticleSystem>();
            smokeEffects = new ParticleSystem[] { FindBone("SmokeEffect (L0)").GetComponent<ParticleSystem>(), FindBone("SmokeEffect (L1)").GetComponent<ParticleSystem>(), FindBone("SmokeEffect (L2)").GetComponent<ParticleSystem>() };
            if (muzzleFlashEffect == null)
            {
                var effectObj = new GameObject("MuzzleFlash");
                effectObj.transform.SetParent(gunMounts[0]);
                muzzleFlashEffect = effectObj.AddComponent<ParticleSystem>();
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
                mindControlShooting = mouse.rightButton.isPressed;
                mindControlBombing = mouse.leftButton.wasPressedThisFrame;
            }

            if (mindControlCamera != null && mindControlMovementInput.magnitude > 0.1f)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;
                Vector3 cameraUp = Vector3.up;

                cameraForward.y = 0;
                cameraForward.Normalize();

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x +
                                       cameraUp * mindControlMovementInput.y) * mindControlSpeed;

                mindControlTargetPosition = transform.position + worldMovement;

                m_vecDesiredFaceDir = cameraForward;
            }
            else
            {
                mindControlTargetPosition = transform.position;
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl || currentState != State.MindControlled) return;

            if (mindControlMovementInput.magnitude > 0.1f)
            {
                Vector3 direction = (mindControlTargetPosition - transform.position).normalized;
                Vector3 force = direction * mindControlSpeed * rb.mass;
                rb.AddForce(force, ForceMode.Force);
            }

            // Make chopper face AWAY from camera (180 degrees opposite)
            if (mindControlCamera != null)
            {
                float targetYaw = cameraYaw + 180f; // Add 180 degrees to face away from camera
                float currentYaw = transform.eulerAngles.y;
                float angleDifference = Mathf.DeltaAngle(currentYaw, targetYaw);

                float rotationSpeed = Mathf.Clamp(angleDifference * 2f, -turnSpeed, turnSpeed);
                Vector3 currentAngularVelocity = rb.angularVelocity;
                currentAngularVelocity.y = rotationSpeed * Mathf.Deg2Rad;
                rb.angularVelocity = currentAngularVelocity;
            }

            if (mindControlShooting && !chargeUpDebounce)
            {
                chargeUpDebounce = true;
                StartNamedCoroutine("AttackCoroutine", AttackSequence());
            }
            else if (!mindControlShooting)
            {
                chargeUpDebounce = false;
            }

            if (mindControlBombing && Time.time - lastBombTime >= bombCooldown)
            {
                FireBomb();
            }
        }

        protected override void Think()
        {
            if (isDead) return;

            if (mindControl && currentState != State.MindControlled)
            {
                ChangeState(State.MindControlled);
                mindControl = true;
                CreateMindControlCamera();
            }
            else if (!mindControl && currentState == State.MindControlled)
            {
                ChangeState(State.Patrol);
                mindControl = false;
                DestroyMindControlCamera();
            }

            if (mindControl && currentState == State.MindControlled)
            {
                HandleMindControlCameraInput();
                HandleMindControlInput();
                UpdateSmokeEffects();
                return;
            }

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateSmokeEffects();
        }

        private void Update()
        {
            if (isDead) return;

            base.Update();

            if (mindControl && currentState == State.MindControlled)
            {
                HandleMindControlMovement();
            }
            else
            {
                Hunt();
            }

            UpdateTailAimConstraints();
            UpdateStabilization();
        }

        private void FixedUpdate()
        {
            if (isDead || rb == null) return;

            // Update camera position with smoothing in FixedUpdate
            if (mindControl && currentState == State.MindControlled && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
            }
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

        private float GetMaxSpeed()
        {
            return maxSpeed;
        }

        private float GetMaxSpeedFiring()
        {
            return maxSpeedFiring;
        }

        private Vector3 ComputeActualTargetPosition(float flSpeed, float flTime, float flPerpDist, bool bApplyNoise)
        {
            if (bApplyNoise && Time.time >= m_flRandomOffsetTime)
            {
                m_vecRandomOffset = new Vector3(
                    UnityEngine.Random.Range(-8f, 8f),
                    UnityEngine.Random.Range(-5f, 5f),
                    UnityEngine.Random.Range(-8f, 8f)
                );
                m_flRandomOffsetTime = Time.time + 1.0f;
            }

            Vector3 dest = GetDesiredPosition() - transform.position;
            float flDistToDesired = dest.magnitude;
            if (flDistToDesired > flSpeed * flTime)
            {
                float scale = (flSpeed * flTime) / flDistToDesired;
                dest *= scale;
            }
            dest += transform.position;

            if (bApplyNoise)
                dest += m_vecRandomOffset;

            return dest;
        }

        private void UpdateFacingDirection(Vector3 vecActualDesiredPosition)
        {
            Vector3 targetDir = m_vecTargetPosition - transform.position;
            Vector3 desiredDir = vecActualDesiredPosition - transform.position;

            targetDir.Normalize();
            desiredDir.Normalize();

            if (currentTarget != null)
            {
                m_vecDesiredFaceDir = targetDir;
            }
            else
            {
                m_vecDesiredFaceDir = desiredDir;
            }
        }

        private void Flight()
        {
            if (rb == null) return;

            if (m_flGoalSpeed < GetMaxSpeed())
                m_flGoalSpeed += acceleration * Time.fixedDeltaTime * 0.6f;

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            Vector3 angVel = rb.angularVelocity * Mathf.Rad2Deg;
            float flSide = Vector3.Dot(m_vecDesiredFaceDir, right);

            float yawForce = flSide * 35f;
            angVel.y = Mathf.Lerp(angVel.y, yawForce, Time.fixedDeltaTime * 3f);
            angVel.y *= 0.94f;

            Vector3 vecImpulse = up * (m_flForce * 0.4f);
            vecImpulse.y -= HELICOPTER_GRAVITY * 0.8f;
            rb.AddForce(vecImpulse, ForceMode.Force);

            rb.angularVelocity = angVel * Mathf.Deg2Rad;
        }

        private void ComputeVelocity(Vector3 vecTargetPosition, float flAdditionalHeight, float flMinDistFromSegment, float flMaxDistFromSegment, out Vector3 pVecAccel)
        {
            Vector3 deltaPos = vecTargetPosition - transform.position;

            float dt = 1.5f;
            pVecAccel = new Vector3();
            pVecAccel.x = (deltaPos.x - rb.velocity.x * dt) / (dt * dt);
            pVecAccel.y = (deltaPos.y - rb.velocity.y * dt) / (dt * dt);
            pVecAccel.z = (deltaPos.z - rb.velocity.z * dt) / (dt * dt) + HELICOPTER_GRAVITY;

            pVecAccel.x = Mathf.Clamp(pVecAccel.x, -8f, 8f);
            pVecAccel.y = Mathf.Clamp(pVecAccel.y, -8f, 8f);
            pVecAccel.z = Mathf.Clamp(pVecAccel.z, -12f, 18f);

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

                    float rotationSpeed = Mathf.Clamp(angleDifference * 0.5f, -turnSpeed, turnSpeed);

                    Vector3 currentAngularVelocity = rb.angularVelocity;
                    currentAngularVelocity.y = rotationSpeed * Mathf.Deg2Rad;
                    rb.angularVelocity = currentAngularVelocity;
                }
            }
        }

        private void ApplySidewaysDrag(Vector3 right)
        {
            Vector3 vecNewVelocity = rb.velocity;
            vecNewVelocity.x *= 1.0f - Mathf.Abs(right.x) * 0.008f;
            vecNewVelocity.y *= 1.0f - Mathf.Abs(right.y) * 0.008f;
            vecNewVelocity.z *= 1.0f - Mathf.Abs(right.z) * 0.008f;
            rb.velocity = vecNewVelocity;
        }

        private void ApplyGeneralDrag()
        {
            rb.velocity *= 0.997f;
        }

        private Vector3 GetDesiredPosition()
        {
            switch (currentState)
            {
                case State.Patrol:
                    return patrolTarget;
                case State.Hunt:
                case State.Charging:
                case State.Firing:
                    if (currentTarget != null)
                        return currentTarget.position + Vector3.up * hoverHeight;
                    break;
                case State.Evade:
                    Vector3 evasionDirection = Vector3.zero;
                    if (currentTarget != null)
                    {
                        Vector3 awayFromTarget = (transform.position - currentTarget.position).normalized;
                        evasionDirection = awayFromTarget + Vector3.Cross(awayFromTarget, Vector3.up) * UnityEngine.Random.Range(-1f, 1f);
                    }
                    else
                    {
                        evasionDirection = UnityEngine.Random.insideUnitSphere;
                    }
                    evasionDirection.y = Mathf.Abs(evasionDirection.y) * 0.5f;
                    return transform.position + evasionDirection * 30f;
                case State.MindControlled:
                    return mindControlTargetPosition;
            }
            return transform.position + Vector3.up * hoverHeight;
        }

        private void Hunt()
        {
            if (isDead) return;

            if (currentTarget != null)
            {
                m_vecTargetPosition = currentTarget.position;
            }

            float maxSpeed = GetMaxSpeed();
            float accelRate = acceleration * 0.7f;

            Vector3 vecTargetPosition = Vector3.zero;
            float flCurrentSpeed = rb.velocity.magnitude;
            float flDist = Mathf.Min(flCurrentSpeed + accelRate * Time.deltaTime, maxSpeed);
            float dt = 1.2f;
            vecTargetPosition = ComputeActualTargetPosition(flDist, dt, 0f, true);

            Vector3 accel;
            UpdateFacingDirection(vecTargetPosition);
            ComputeVelocity(vecTargetPosition, 0f, 0f, 0f, out accel);
            ComputeAngularVelocity(accel, m_vecDesiredFaceDir);
            Flight();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
                sharedPotentialTargets.Add(GlobalGorillaTransform);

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
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance > detectionRange) continue;

                if (CanSeeTarget(target) && distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;

                    if (currentState == State.Idle || currentState == State.Patrol)
                    {
                        ChangeState(State.Hunt);
                        PlaySound(alertSounds);
                    }
                }

                lastKnownTargetPosition = bestTarget.position;
                canSeeTarget = true;
            }
            else if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance > loseTargetRange)
                {
                    currentTarget = null;
                    canSeeTarget = false;
                    ChangeState(State.Patrol);
                }
                else
                {
                    canSeeTarget = false;
                }
            }
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null) return false;

            return true;
        }

        private void UpdateState()
        {
            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    else if (timeSinceStateChange > 3f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    else if (Vector3.Distance(transform.position, patrolTarget) < 10f)
                        SetRandomPatrolTarget();
                    break;

                case State.Hunt:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else if (Vector3.Distance(transform.position, currentTarget.position) <= attackRange)
                        newState = State.Charging;
                    break;

                case State.Charging:
                    if (currentTarget == null)
                        newState = State.Hunt;
                    else if (timeSinceStateChange > chargeTime)
                        newState = State.Firing;
                    break;

                case State.Firing:
                    if (currentTarget == null)
                        newState = State.Hunt;
                    else if (Vector3.Distance(transform.position, currentTarget.position) > attackRange + 20f)
                        newState = State.Hunt;
                    else if (!isAttacking)
                        newState = State.Hunt;
                    break;

                case State.Evade:
                    if (timeSinceStateChange > 3f)
                        newState = currentTarget != null ? State.Hunt : State.Patrol;
                    break;

                case State.MindControlled:
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("AttackSequence");

            currentState = newState;
            lastStateChangeTime = Time.time;

            switch (newState)
            {
                case State.Patrol:
                    SetRandomPatrolTarget();
                    break;

                case State.Charging:
                    chargeStartTime = Time.time;
                    break;

                case State.Firing:
                    StartNamedCoroutine("AttackSequence", AttackSequence());
                    break;

                case State.Evade:
                    break;

                case State.MindControlled:
                    mindControlTargetPosition = transform.position;
                    break;
            }
        }

        protected override void HandleStateChange()
        {
        }

        private void HandleCurrentState()
        {
        }

        private IEnumerator AttackSequence()
        {
            isAttacking = true;

            if (chargeUp != null && weaponAudioSource != null)
            {
                weaponAudioSource.PlayOneShot(chargeUp);
            }

            yield return new WaitForSeconds(1.59f);

            if (gunSound != null && weaponAudioSource != null)
            {
                weaponAudioSource.PlayOneShot(gunSound);
            }

            float fireDuration = 1.94f;
            float fireEndTime = Time.time + fireDuration;

            while (Time.time < fireEndTime && ((currentState == State.Firing && currentTarget != null) || mindControl))
            {
                float distanceToTarget = !mindControl ? Vector3.Distance(transform.position, currentTarget.position) : 0f;

                if ((canSeeTarget || mindControl))
                {
                    FireGun();
                }

                if (distanceToTarget <= bombRange && Time.time - lastBombTime >= bombCooldown)
                {
                    FireBomb();
                }

                yield return new WaitForSeconds(gunFireRate);
            }

            isAttacking = false;
        }

        private void FireGun()
        {
            lastGunTime = Time.time;

            Vector3 targetPos = currentTarget != null ? currentTarget.position : transform.position + transform.forward * 50f;

            if (gunMounts.Length > 0 && gunMounts[0] != null)
            {
                Vector3 gunPosition = gunMounts[0].position;
                Vector3 toTarget = (targetPos - gunPosition).normalized;

                int bulletsPerShot = 5;
                float coneAngle = 18f;

                for (int i = 0; i < bulletsPerShot; i++)
                {
                    float angle = UnityEngine.Random.Range(-coneAngle * 0.5f, coneAngle * 0.5f);
                    Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);
                    Vector3 coneDir = rot * toTarget;

                    float vAngle = UnityEngine.Random.Range(-coneAngle * 0.25f, coneAngle * 0.25f);
                    rot = Quaternion.AngleAxis(vAngle, Vector3.right);
                    coneDir = rot * coneDir;

                    coneDir.Normalize();
                    Vector3 endPosition = gunPosition + coneDir * gunRange;

                    ShootLibrary.Instance.FireShot(
                        BulletType.HunterChopper,
                        gunPosition,
                        endPosition,
                        gunMounts[0],
                        null,
                        1,
                        new List<Transform>() { this.transform }
                    );
                }

                if (muzzleFlashEffect != null)
                    muzzleFlashEffect.Play();
            }
        }

        public bool isAllowedToFireBomb = false;

        private void FireBomb()
        {
            if (!isAllowedToFireBomb) return;

            lastBombTime = Time.time;

            if (bombMounts.Length > 0 && bombMounts[0] != null && BombPrefab != null)
            {
                Vector3 bombPosition = bombMounts[0].position;
                Vector3 targetDirection = (currentTarget.position - bombPosition).normalized;

                GameObject bomb = Instantiate(BombPrefab, bombPosition, Quaternion.LookRotation(targetDirection));

                var bombRb = bomb.GetComponent<Rigidbody>();
                if (bombRb != null)
                {
                    bombRb.velocity = targetDirection * 25f + rb.velocity;
                }

                var explosive = bomb.AddComponent<ExplosiveObject>();
                explosive.explosionData.DamageAmount = bombDamage;
                explosive.destructOnTouch = true;
                explosive.explosionDelay = 5f;

                PlaySound(bombSounds);
            }
        }

        private void UpdateSmokeEffects()
        {
            if (smokeEffects == null) return;

            float healthPercentage = GetHealthPercentage();
            int newSmokeLevel = 0;

            if (healthPercentage < 0.25f)
                newSmokeLevel = 2;
            else if (healthPercentage < 0.5f)
                newSmokeLevel = 1;

            if (newSmokeLevel != smokeLevel)
            {
                smokeLevel = newSmokeLevel;

                for (int i = 0; i < smokeEffects.Length; i++)
                {
                    if (smokeEffects[i] != null)
                    {
                        if (i < smokeLevel)
                        {
                            if (!smokeEffects[i].isPlaying)
                                smokeEffects[i].Play();
                        }
                        else
                        {
                            if (smokeEffects[i].isPlaying)
                                smokeEffects[i].Stop();
                        }
                    }
                }
            }
        }

        private void SetRandomPatrolTarget()
        {
            var airNode = GPhys.Types.PathFinder.GetRandomAirNode(transform.position.y);
            if (airNode != null)
            {
                patrolTarget = airNode.Position;
            }
            else
            {
                Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 80f;
                float randomHeight = UnityEngine.Random.Range(20f, 40f);
                patrolTarget = transform.position + new Vector3(randomOffset.x, randomHeight - transform.position.y, randomOffset.y);
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || weaponAudioSource == null) return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                weaponAudioSource.PlayOneShot(clip);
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
            if (UnityEngine.Random.value < 0.3f && currentState != State.Evade && currentState != State.MindControlled)
            {
                ChangeState(State.Evade);
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (UnityEngine.Random.value < 0.2f)
            {
                PlaySound(alertSounds);
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            StopNamedCoroutine("RotorSounds");
            StopNamedCoroutine("AttackSequence");

            if (rotorAudioSource != null)
                rotorAudioSource.Stop();

            if (smokeEffects != null)
            {
                foreach (var smoke in smokeEffects)
                {
                    if (smoke != null)
                        smoke.Stop();
                }
            }

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 0.8f;
                rb.angularDrag = 0.5f;
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * 100f, ForceMode.Impulse);
            }

            PlaySound(deathSounds);

            StartNamedCoroutine("DeathSequence", DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            float deathTime = 0f;

            while (deathTime < 10f)
            {
                if (UnityEngine.Random.value < 0.1f)
                {
                    Vector3 explosionPos = transform.position + UnityEngine.Random.insideUnitSphere * 5f;
                }

                deathTime += Time.deltaTime;
                yield return null;
            }

            Vector3 finalExplosionPos = transform.position;
            Collider[] nearby = Physics.OverlapSphere(finalExplosionPos, 15f);
            foreach (var collider in nearby)
            {
                if (collider.GetComponent<GNPC>() != null)
                {
                    collider.GetComponent<GNPC>().TakeDamage(200f);
                }
                else if (collider.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(100f);
                }
            }

            Destroy(gameObject, 0.1f);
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
    }
}
