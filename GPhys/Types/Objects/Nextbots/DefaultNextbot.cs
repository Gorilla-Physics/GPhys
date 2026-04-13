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
using System.Text;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Objects.Nextbots
{
    public class DefaultNextbot : GNPC
    {
        public override string NpcClass => "Hostile";

        private enum State
        {
            Idle,
            Chasing,
            Attacking,
            Dead
        }

        public float chaseSpeed = 6f;
        public float detectionRange = 25f;
        public float loseTargetRange = 40f;
        public float attackRange = 2f;
        public float turnSpeed = 180f;

        public float correctionStrength = 2f;
        public float maxDeviationFromPath = 3f;
        public float pathRecalculateInterval = 1f;
        public float stuckThreshold = 0.5f;
        public float stuckTime = 2f;

        public AudioClip[] killSounds;
        public AudioSource audioSource;

        private NavMeshAgent navAgent;
        private Rigidbody rb;
        private Collider bodyCollider;
        private Animator animator;

        private State currentState = State.Idle;
        private State previousState;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 1f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.3f;

        private Vector3[] currentPath;
        private int currentPathIndex = 0;
        private float lastPathRecalculateTime = -100f;
        private Vector3 correctedMovementDirection;
        private Vector3 lastPosition;
        private float stuckTimer = 0f;

        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 4f;
        private bool mindControlAttacking = false;
        private Transform fallbackTarget;
        private bool mindControlAttackDebounce = false;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float attackRangeSqr;

        protected override void Start()
        {
            maxHealth = 100f;
            isDangerous = true;
            base.Start();

            InitializeComponents();
            InitializeNavMesh();
            InitializeMindControl();
            CacheDistances();

            currentState = State.Idle;
            lastPosition = transform.position;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            this.transform.GetChild(0).AddComponent<Billboard>();

            this.RagdollCounterpart = null;         
            this.destroyRagdoll = false;
        }

        private void InitializeComponents()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            if (rb != null)
            {
                rb.mass = 1f;
                rb.drag = 0.1f;
                rb.angularDrag = 5f;
                rb.freezeRotation = true;
            }
        }

        private void InitializeNavMesh()
        {
            navAgent = gameObject.AddComponent<NavMeshAgent>();
            navAgent.agentTypeID = 0;
            navAgent.height = 2f;
            navAgent.radius = 0.5f;
            navAgent.speed = chaseSpeed;
            navAgent.acceleration = 12f;
            navAgent.angularSpeed = turnSpeed;
            navAgent.stoppingDistance = attackRange * 0.8f;
            navAgent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            navAgent.autoBraking = false;
            navAgent.autoRepath = true;
        }

        private void InitializeMindControl()
        {
            cameraDistance = 8f;
            cameraHeight = 2f;

            fallbackTarget = new GameObject("NextbotFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);
        }

        private void CacheDistances()
        {
            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            attackRangeSqr = attackRange * attackRange;
        }

        protected override void Think()
        {
            if (isDead) return;

            if (mindControl)
            {
                HandleMindControlLogic();
                return;
            }

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
        }

        protected override void Update()
        {
            base.Update();
            if (isDead) return;

            if (mindControl)
            {
                if (mindControlCamera == null) CreateMindControlCamera();
                HandleMindControlInput();
                HandleMindControlMovement();
            }

            UpdateStuckDetection();
        }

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

        protected override void OnDestroy()
        {
            if (fallbackTarget != null)
            {
                Destroy(fallbackTarget.gameObject);
            }
            base.OnDestroy();
        }

        #region Mind Control

        public override void HandleMindControlCameraInput()
        {
            if (!mindControl || mindControlCamera == null) return;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;

            Vector2 mouseDelta = mouse.delta.ReadValue();

            cameraYaw += mouseDelta.x * mouseSensitivity * Time.deltaTime * 10f;
            cameraPitch -= mouseDelta.y * mouseSensitivity * Time.deltaTime * 10f;

            cameraPitch = Mathf.Clamp(cameraPitch, minPitch, maxPitch);

            CalculateTargetCameraPosition();

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 0.5f, 4f, 15f);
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

            mindControlMovementInput = movementInput.normalized;

            bool isShiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            mindControlSpeed = isShiftHeld ? chaseSpeed * 1.5f : chaseSpeed * 0.7f;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlAttacking = mouse.leftButton.isPressed;

                if (mindControlAttacking && !mindControlAttackDebounce)
                {
                    mindControlAttackDebounce = true;
                    currentState = State.Attacking;
                    StartNamedCoroutine("Attack", PerformAttack());
                }
                else if (!mindControlAttacking)
                {
                    mindControlAttackDebounce = false;
                }
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl || currentState == State.Attacking) return;

            if (mindControlMovementInput.magnitude > 0.1f && mindControlCamera != null)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;

                cameraForward.y = 0;
                cameraForward.Normalize();
                cameraRight.y = 0;
                cameraRight.Normalize();

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x);

                if (navAgent != null && navAgent.enabled)
                {
                    navAgent.enabled = false;
                }

                Vector3 movement = worldMovement * mindControlSpeed * Time.deltaTime;
                transform.position += movement;

                if (worldMovement.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(worldMovement, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }

                currentState = State.Chasing;
            }
            else
            {
                currentState = State.Idle;
            }

            if (mindControlCamera != null)
            {
                Vector3 forwardPosition = transform.position + transform.forward * 8f;
                if (fallbackTarget != null)
                {
                    fallbackTarget.position = forwardPosition;
                    currentTarget = fallbackTarget;
                }
            }

            if (mindControlAttacking)
            {
                var nearestGNPC = FindNearestGNPCForAttack();
                if (nearestGNPC != null)
                {
                    currentTarget = nearestGNPC;
                }
            }
        }

        private void HandleMindControlLogic()
        {
            if (mindControlCamera == null) CreateMindControlCamera();

            if (navAgent != null && !navAgent.enabled)
            {
                navAgent.enabled = true;
            }
        }

        private Transform FindNearestGNPCForAttack()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;

            for (int i = 0; i < Plugin.SpawnedGNPCs_GNPCType.Count; i++)
            {
                var npc = Plugin.SpawnedGNPCs_GNPCType[i];
                if (npc == null || npc.IsDead || npc == this) continue;

                float distSqr = (npc.transform.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < attackRangeSqr)
                {
                    minDistSqr = distSqr;
                    nearest = npc.transform;
                }
            }

            return nearest;
        }

        #endregion

        #region Target Detection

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
                var npcs = Plugin.EmulateFindGNPC();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead) continue;

                if (npc.NpcClass != "Hostile" && npc.NpcClass != "Combine")
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (mindControl) return;

            if (Time.time < individualTargetCheckTime) return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistanceSqr = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;

                if (distSqr < detectRangeSqr && distSqr < closestDistanceSqr)
                {
                    closestDistanceSqr = distSqr;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                currentTarget = bestTarget;
                lastKnownTargetPosition = bestTarget.position;
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                }
            }
        }

        #endregion

        #region State Management

        private void UpdateState()
        {
            if (mindControl) return;

            State newState = currentState;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                    {
                        newState = State.Chasing;
                    }
                    break;

                case State.Chasing:
                    if (currentTarget == null)
                    {
                        newState = State.Idle;
                    }
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                        if (distSqr <= attackRangeSqr)
                        {
                            newState = State.Attacking;
                        }
                    }
                    break;

                case State.Attacking:
                    if (currentTarget == null)
                    {
                        newState = State.Idle;
                    }
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private void ChangeState(State newState)
        {
            previousState = currentState;
            currentState = newState;

            StopNamedCoroutine("Attack");

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    if (navAgent != null && navAgent.enabled)
                    {
                        navAgent.ResetPath();
                    }
                    break;

                case State.Chasing:
                    break;

                case State.Attacking:
                    StartNamedCoroutine("Attack", PerformAttack());
                    break;

                case State.Dead:
                    if (navAgent != null)
                    {
                        navAgent.enabled = false;
                    }
                    break;
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Idle:
                    HandleIdle();
                    break;

                case State.Chasing:
                    HandleChasing();
                    break;

                case State.Attacking:
                    HandleAttacking();
                    break;
            }
        }

        #endregion

        #region State Handlers

        private void HandleIdle()
        {
            if (navAgent != null && navAgent.enabled)
            {
                navAgent.ResetPath();
            }
        }

        private void HandleChasing()
        {
            if (currentTarget == null || navAgent == null || !navAgent.enabled) return;

            if (Time.time - lastPathRecalculateTime > pathRecalculateInterval)
            {
                RecalculatePath();
                lastPathRecalculateTime = Time.time;
            }

            ApplyCorrectiveMovement();

            if (currentTarget != null)
            {
                Vector3 directionToTarget = (currentTarget.position - transform.position).normalized;
                directionToTarget.y = 0f;

                if (directionToTarget.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(directionToTarget);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }
            }
        }

        private void HandleAttacking()
        {
            if (navAgent != null && navAgent.enabled)
            {
                navAgent.ResetPath();
            }

            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed * 2f);
            }
        }

        #endregion

        #region Pathfinding and Movement

        private void RecalculatePath()
        {
            if (currentTarget == null || navAgent == null || !navAgent.enabled) return;

            Vector3 targetPosition = currentTarget.position;
            lastKnownTargetPosition = targetPosition;

            navAgent.SetDestination(targetPosition);
        }

        private void ApplyCorrectiveMovement()
        {
            if (navAgent == null || !navAgent.enabled || !navAgent.hasPath) return;

            Vector3 desiredDirection = Vector3.zero;

            if (navAgent.path.corners.Length > 1)
            {
                Vector3 nextCorner = navAgent.path.corners[1];
                desiredDirection = (nextCorner - transform.position).normalized;
            }
            else if (currentTarget != null)
            {
                desiredDirection = (currentTarget.position - transform.position).normalized;
            }

            Vector3 currentDirection = navAgent.desiredVelocity.normalized;

            if (desiredDirection.sqrMagnitude > 0.01f && currentDirection.sqrMagnitude > 0.01f)
            {
                float deviation = Vector3.Distance(transform.position, navAgent.path.corners[0]);

                if (deviation > maxDeviationFromPath)
                {
                    Vector3 correctionDirection = (navAgent.path.corners[0] - transform.position).normalized;
                    correctedMovementDirection = Vector3.Slerp(currentDirection, correctionDirection, correctionStrength * Time.deltaTime);
                }
                else
                {
                    Vector3 randomOffset = new Vector3(
                        UnityEngine.Random.Range(-0.3f, 0.3f),
                        0f,
                        UnityEngine.Random.Range(-0.3f, 0.3f)
                    );

                    correctedMovementDirection = Vector3.Slerp(
                        currentDirection,
                        (desiredDirection + randomOffset).normalized,
                        correctionStrength * 0.5f * Time.deltaTime
                    );
                }

                if (rb != null)
                {
                    Vector3 targetVelocity = correctedMovementDirection * navAgent.speed;
                    targetVelocity.y = rb.velocity.y;      
                    rb.velocity = Vector3.Lerp(rb.velocity, targetVelocity, Time.deltaTime * 3f);
                }
            }
        }

        private void UpdateStuckDetection()
        {
            if (currentState != State.Chasing || navAgent == null || !navAgent.enabled)
            {
                stuckTimer = 0f;
                lastPosition = transform.position;
                return;
            }

            float distanceMoved = Vector3.Distance(transform.position, lastPosition);

            if (distanceMoved < stuckThreshold && navAgent.velocity.sqrMagnitude < stuckThreshold)
            {
                stuckTimer += Time.deltaTime;

                if (stuckTimer >= stuckTime)
                {
                    RecalculatePath();

                    if (rb != null)
                    {
                        Vector3 randomDirection = UnityEngine.Random.insideUnitSphere;
                        randomDirection.y = 0f;
                        randomDirection.Normalize();
                        rb.AddForce(randomDirection * 5f, ForceMode.Impulse);
                    }

                    stuckTimer = 0f;
                }
            }
            else
            {
                stuckTimer = 0f;
            }

            lastPosition = transform.position;
        }

        #endregion

        #region Attack System

        private IEnumerator PerformAttack()
        {
            if (currentTarget == null)
            {
                currentState = State.Idle;
                yield break;
            }

            yield return new WaitForSeconds(0.1f);

            if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr <= attackRangeSqr)
                {
                    ExecuteKill();
                }
            }

            yield return new WaitForSeconds(0.5f);

            currentState = currentTarget != null ? State.Chasing : State.Idle;
        }

        private void ExecuteKill()
        {
            if (currentTarget == null) return;

            PlayKillSound();

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(GTHealth.Instance.maxHealth);
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(npc.maxHealth);
            }

            currentTarget = null;
        }

        private void PlayKillSound()
        {
            if (audioSource != null && killSounds != null && killSounds.Length > 0)
            {
                AudioClip clip = killSounds[UnityEngine.Random.Range(0, killSounds.Length)];
                if (clip != null)
                {
                    audioSource.PlayOneShot(clip);
                }
            }
        }

        #endregion

        #region GNPC Overrides

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (System.Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        protected override void OnTakeDamage(float damage)
        {
            PlayKillSound();       
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayKillSound();

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            if (navAgent != null)
            {
                navAgent.enabled = false;
            }

            if (bodyCollider != null)
            {
                bodyCollider.enabled = false;
            }

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            Destroy(gameObject, 1f);
        }

        #endregion
    }
}
