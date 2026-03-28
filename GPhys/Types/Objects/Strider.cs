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
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Strider : GNPC
    {
        public override string NpcClass => "Combine";

        private enum State
        {
            Idle,
            Patrol,
            Hunt,
            Attack,
            MeleeAttack,
            CannonAttack,
            BurstAttack,
            Crouching,
            Standing,
            Dead
        }

        private State currentState = State.Idle;
        private State previousState;

        // Movement and positioning
        public float walkSpeed = 8f;
        public float runSpeed = 15f;
        public float turnSpeed = 45f;
        public float hoverHeight = 450f;
        public float heightAdjustSpeed = 2f;
        public float crouchHeight = 140f;
        public float standHeight = 450f;
        public float movementForce = 2000f;
        public float stabilizationForce = 1500f;
        public float uprightForce = 3000f;

        // Combat parameters
        public float detectionRange = 120f;
        public float loseTargetRange = 200f;
        public float attackRange = 150f;
        public float cannonRange = 300f;
        public float meleeRange = 30f;

        // Weapon stats
        public float gunDamage = 12f;
        public float gunFireRate = 0.15f;
        public float cannonDamage = 150f;
        public float cannonCooldown = 6f;
        public float cannonChargeTime = 1.254444f;
        public float meleeDamage = 200f;
        public float meleeCooldown = 3f;

        // Burst fire
        public int burstBulletCount = 6;
        public float burstFireDelay = 0.1f;
        public float burstCooldown = 4f;
        public int burstRepsLeft = 0;

        // Components
        public Animator animator;
        public AudioSource audioSource;
        public AudioSource weaponAudioSource;
        public Rigidbody rb;
        public Collider bodyCollider;

        // Audio clips
        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] footstepSounds;
        public AudioClip[] gunSounds;
        public AudioClip cannonChargeSounds;
        public AudioClip cannonFireSounds;

        // Effects
        public ParticleSystem gunMuzzleFlash;
        public ParticleSystem cannonChargeEffect;
        public ParticleSystem footstepDust;
        public Light cannonChargeLight;

        // Weapon mounts
        public Transform gunMount;
        public Transform cannonMount;

        // Private variables - Detection system similar to ClassicStrider
        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private Vector3 groundPosition;
        private Vector3 desiredPosition;
        private Vector3 targetVelocity;

        // Target detection variables (similar to ClassicStrider)
        private Transform playerTransform;
        private GNPC[] cachedNPCs;
        private float npcCacheTime = 0f;
        private const float NPC_CACHE_REFRESH = 1f;
        private float nextUpdateTime = 0f;
        private float nextTargetDetectionTime = 0f;
        private Vector3 predictedTargetPosition;

        // Cached squared distances for performance
        private float detectionRangeSqr;
        private float loseTargetRangeSqr;
        private float attackRangeSqr;
        private float cannonRangeSqr;
        private float meleeRangeSqr;

        private float lastGunTime = -100f;
        private float lastCannonTime = -100f;
        private float lastMeleeTime = -100f;
        private float lastFootstepTime = -100f;
        private float lastSoundTime = -100f;
        private float lastBurstTime = -100f;
        private float stateChangeTime = 0f;

        private bool isAttacking = false;
        private bool isCrouched = false;
        private bool isHeightAdjusting = false;
        private bool isCharging = false;
        private bool isMoving = false;

        private float currentHeight;
        private float targetHeight;
        private float nextCrouchToggle = 0f;
        private float nextBurstConsider = 0f;
        private float nextCannonConsider = 0f;

        // Mind control variables
        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 12f;
        private bool mindControlAttacking = false;
        private bool mindControlCannonAttacking = false;
        private Transform fallbackTarget;
        private bool mindControlAttackDebounce = false;
        private bool mindControlCannonDebounce = false;

        // Animation names
        private const string ANIM_IDLE = "DefaultMovement";
        private const string ANIM_WALK = "DefaultMovement";
        private const string ANIM_RUN = "RunMovement";
        private const string ANIM_CROUCH = "Crouch";
        private const string ANIM_STAND = "Stand";
        private const string ANIM_ATTACK = "strider_attack";
        private const string ANIM_MELEE = "strider_melee";
        private const string ANIM_DEATH = "strider_death";

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 720f;
            isDangerous = true;
            isMachineryOrPowerful = true;

            base.Start();

            InitializeStrider();
        }

        private void InitializeStrider()
        {
            // Initialize components
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            if (weaponAudioSource == null)
            {
                GameObject weaponAudio = new GameObject("WeaponAudio");
                weaponAudio.transform.SetParent(transform);
                weaponAudioSource = weaponAudio.AddComponent<AudioSource>();
            }

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            // Setup rigidbody for physics-based movement
            rb.mass = 2000f;
            rb.drag = 2f;
            rb.angularDrag = 8f;
            rb.useGravity = true; // Enable gravity - let Rigidbody handle it
            rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ; // Keep upright

            // Cache squared distances for performance
            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            attackRangeSqr = attackRange * attackRange;
            cannonRangeSqr = cannonRange * cannonRange;
            meleeRangeSqr = meleeRange * meleeRange;

            // Find weapon mounts
            gunMount = FindBoneTransform("gunMount") ?? FindBoneTransform("muzzle") ?? transform;
            cannonMount = FindBoneTransform("cannonMount") ?? FindBoneTransform("cannon") ?? transform;
            gunMuzzleFlash = gunMount.GetComponentInChildren<ParticleSystem>();
            cannonChargeEffect = cannonMount.GetComponentInChildren<ParticleSystem>();

            // Initialize height
            currentHeight = standHeight;
            targetHeight = standHeight;
            groundPosition = transform.position;

            // Set random patrol target
            SetRandomPatrolTarget();
            stateChangeTime = Time.time;

            // Initialize player reference (similar to ClassicStrider)
            if (GorillaTagger.Instance != null)
            {
                playerTransform = GorillaTagger.Instance.transform;
            }

            // Mind control setup
            cameraDistance = 40f;
            cameraHeight = 8f;

            // Create fallback target for mind control
            fallbackTarget = new GameObject("StriderFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            // Setup effects
            SetupEffects();

            Debug.Log("Strider initialization complete - Physics-based movement enabled");
        }

        private void SetupEffects()
        {
            if (gunMuzzleFlash == null)
            {
                var effectObj = new GameObject("GunMuzzleFlash");
                effectObj.transform.SetParent(gunMount);
                gunMuzzleFlash = effectObj.AddComponent<ParticleSystem>();
            }

            if (cannonChargeEffect == null && cannonMount != null)
            {
                var effectObj = new GameObject("CannonChargeEffect");
                effectObj.transform.SetParent(cannonMount);
                cannonChargeEffect = effectObj.AddComponent<ParticleSystem>();
            }

            if (cannonChargeLight == null)
            {
                GameObject lightObj = new GameObject("CannonChargeLight");
                lightObj.transform.SetParent(cannonMount);
                cannonChargeLight = lightObj.AddComponent<Light>();
                cannonChargeLight.enabled = false;
                cannonChargeLight.color = Color.cyan;
                cannonChargeLight.intensity = 3f;
                cannonChargeLight.range = 50f;
            }
        }

        public override void HandleMindControlCameraInput()
        {
            if (!mindControl || mindControlCamera == null)
                return;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null)
                return;

            Vector2 mouseDelta = mouse.delta.ReadValue();

            cameraYaw += mouseDelta.x * mouseSensitivity * Time.deltaTime * 10f;
            cameraPitch -= mouseDelta.y * mouseSensitivity * Time.deltaTime * 10f;

            cameraPitch = Mathf.Clamp(cameraPitch, -75f, 85f);

            CalculateTargetCameraPosition();

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 3f, 25f, 80f);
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
            bool isCtrlHeld = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;

            if (mindControlMovementInput.magnitude > 0.1f)
            {
                if (isShiftHeld)
                {
                    currentState = State.Hunt;
                    mindControlSpeed = runSpeed;
                }
                else
                {
                    currentState = State.Patrol;
                    mindControlSpeed = walkSpeed;
                }
            }
            else
            {
                currentState = State.Idle;
            }

            // Crouch/stand control
            if (isCtrlHeld && Time.time > nextCrouchToggle)
            {
                ToggleHeight();
                nextCrouchToggle = Time.time + 1f;
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlAttacking = mouse.leftButton.isPressed;
                mindControlCannonAttacking = mouse.rightButton.isPressed;

                if (mindControlAttacking && !mindControlAttackDebounce)
                {
                    mindControlAttackDebounce = true;
                    currentState = State.Attack;
                    FireGun();
                }
                else if (!mindControlAttacking)
                {
                    mindControlAttackDebounce = false;
                }

                if (mindControlCannonAttacking && !mindControlCannonDebounce)
                {
                    mindControlCannonDebounce = true;
                    currentState = State.CannonAttack;
                    StartNamedCoroutine("CannonAttack", PerformCannonAttack());
                }
                else if (!mindControlCannonAttacking)
                {
                    mindControlCannonDebounce = false;
                }
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl || rb == null) return;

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

                // Apply physics-based movement
                Vector3 force = worldMovement * mindControlSpeed * movementForce;
                rb.AddForce(force, ForceMode.Force);

                // Rotation
                if (worldMovement.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(worldMovement, Vector3.up);
                    Vector3 torque = GetTorqueForRotation(targetRotation);
                    rb.AddTorque(torque, ForceMode.Force);
                }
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

            UpdateTargetDetection();
            UpdateTargetPrediction();
            UpdateState();
            HandleCurrentState();
        }

        protected override void Update()
        {
            if (isDead) return;

            base.Update();

            if (mindControl)
            {
                HandleMindControlMovement();

                // Set fallback target for mind control
                if (mindControlCamera != null)
                {
                    Vector3 forwardPosition = transform.position + transform.forward * 50f;
                    if (fallbackTarget != null)
                    {
                        fallbackTarget.position = forwardPosition;
                        currentTarget = fallbackTarget;
                    }
                }

                // Handle mind control attack targeting
                if (mindControlAttacking || mindControlCannonAttacking)
                {
                    var nearestGNPC = FindNearestGNPCForAttack();
                    if (nearestGNPC != null)
                    {
                        currentTarget = nearestGNPC;
                    }
                }

                UpdateAnimations();
                PlayFootstepSounds();
                return;
            }

            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateAnimations();
            PlayFootstepSounds();
            PlayRandomSounds();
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

            // Apply physics-based movement and stabilization
            if (rb != null)
            {
                ApplyPhysicsMovement();
                ApplyHeightControl();
                ApplyStabilization();
            }
        }

        // Physics-based movement system (inspired by ClassicStrider and GunShip)
        private void ApplyPhysicsMovement()
        {
            if (mindControl || currentState == State.Idle || targetVelocity.magnitude < 0.1f) return;

            Vector3 horizontalVelocity = new Vector3(rb.velocity.x, 0, rb.velocity.z);
            Vector3 targetHorizontalVelocity = new Vector3(targetVelocity.x, 0, targetVelocity.z);
            Vector3 velocityDiff = targetHorizontalVelocity - horizontalVelocity;

            if (velocityDiff.magnitude > 0.1f)
            {
                Vector3 force = velocityDiff * movementForce;
                rb.AddForce(force, ForceMode.Force);
            }
        }

        // Height control using physics (replaces manual gravity simulation)
        private void ApplyHeightControl()
        {
            // Get desired height above ground
            float desiredGroundDistance = targetHeight;

            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, Mathf.Infinity, groundLayer))
            {
                float currentGroundDistance = Vector3.Distance(transform.position, hit.point);
                float heightError = desiredGroundDistance - currentGroundDistance;

                // Apply upward/downward force to maintain desired height
                float heightForce = heightError * stabilizationForce;
                heightForce = Mathf.Clamp(heightForce, -stabilizationForce, stabilizationForce * 2f);

                rb.AddForce(Vector3.up * heightForce, ForceMode.Force);
            }
        }

        // Apply stabilization forces to keep the Strider upright
        private void ApplyStabilization()
        {
            // Keep upright
            Vector3 uprightTorque = Vector3.Cross(transform.up, Vector3.up) * uprightForce;
            rb.AddTorque(uprightTorque, ForceMode.Force);

            // Dampen angular velocity for stability
            Vector3 angularDamping = -rb.angularVelocity * rb.angularDrag;
            rb.AddTorque(angularDamping, ForceMode.Force);
        }

        // Improved target detection system similar to ClassicStrider
        private void UpdateTargetDetection()
        {
            if (mindControl) return;

            Transform bestTarget = null;
            float highestThreat = 0f;
            Vector3 selfPos = transform.position;

            // Check player first with high priority
            if (playerTransform != null)
            {
                float distanceSqr = (selfPos - playerTransform.position).sqrMagnitude;
                if (distanceSqr <= detectionRangeSqr)
                {
                    if (CanSeeTarget(playerTransform))
                    {
                        bestTarget = playerTransform;
                        highestThreat = 100f; // High threat for player
                    }
                }
            }

            // Refresh NPC cache periodically
            if (Time.time - npcCacheTime > NPC_CACHE_REFRESH)
            {
                cachedNPCs = Plugin.EmulateFindGNPC();
                npcCacheTime = Time.time;
            }

            // Check other NPCs
            if (cachedNPCs != null)
            {
                foreach (var npc in cachedNPCs)
                {
                    if (npc == this || npc == null || npc.IsDead)
                        continue;

                    float distanceSqr = (selfPos - npc.transform.position).sqrMagnitude;
                    float threat = 10f;

                    // Calculate threat level
                    if (npc.IsDangerous)
                        threat += 30f;
                    if (npc.IsCombine)
                        threat -= 500f; // Friendly to other Combine units

                    if (distanceSqr < detectionRangeSqr && threat > highestThreat)
                    {
                        if (CanSeeTarget(npc.transform))
                        {
                            bestTarget = npc.transform;
                            highestThreat = threat;
                        }
                    }
                }
            }

            // Update target state
            if (bestTarget != currentTarget)
            {
                currentTarget = bestTarget;
                if (currentTarget != null)
                {
                    lastKnownTargetPosition = currentTarget.position;

                    if (currentState == State.Idle || currentState == State.Patrol)
                    {
                        ChangeState(State.Hunt);
                        PlaySound(alertSounds);
                    }
                }
                nextUpdateTime = 0;
            }
            else if (currentTarget != null)
            {
                lastKnownTargetPosition = currentTarget.position;

                // Check if target is lost
                float distanceSqr = (selfPos - currentTarget.position).sqrMagnitude;
                if (distanceSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                    ChangeState(State.Patrol);
                }
            }
        }

        private void UpdateTargetPrediction()
        {
            if (currentTarget == null) return;

            // Simple prediction for moving targets
            Vector3 targetVelocity = Vector3.zero;
            if (currentTarget.GetComponent<Rigidbody>() != null)
            {
                targetVelocity = currentTarget.GetComponent<Rigidbody>().velocity;
            }

            float predictionTime = Vector3.Distance(transform.position, currentTarget.position) / runSpeed;
            predictionTime = Mathf.Clamp(predictionTime, 0.1f, 2f);

            predictedTargetPosition = currentTarget.position + targetVelocity * predictionTime;
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null) return false;

            Vector3 directionToTarget = target.position - transform.position;
            if (Physics.Raycast(transform.position, directionToTarget.normalized, out RaycastHit hit, directionToTarget.magnitude, groundLayer))
            {
                // Allow if we hit the target itself or its children
                return hit.transform == target || hit.transform.IsChildOf(target) || target.IsChildOf(hit.transform);
            }

            return true;
        }

        private void UpdateState()
        {
            if (isDead || mindControl) return;

            // Check for height adjustments based on target position
            if (currentTarget != null && Time.time > nextCrouchToggle)
            {
                UpdateCrouchLogic();
                nextCrouchToggle = Time.time + 2f;
            }

            State newState = currentState;
            float timeSinceStateChange = Time.time - stateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    else if (timeSinceStateChange > 5f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    else if (Vector3.Distance(transform.position, patrolTarget) < 30f)
                        SetRandomPatrolTarget();
                    break;

                case State.Hunt:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else
                    {
                        float distanceSqr = (transform.position - currentTarget.position).sqrMagnitude;

                        if (distanceSqr <= meleeRangeSqr && Time.time - lastMeleeTime >= meleeCooldown)
                            newState = State.MeleeAttack;
                        else if (distanceSqr <= cannonRangeSqr && Time.time - lastCannonTime >= cannonCooldown && ShouldUseCannonAttack())
                            newState = State.CannonAttack;
                        else if (distanceSqr <= attackRangeSqr && CanAttack())
                            newState = State.Attack;
                    }
                    break;

                case State.Attack:
                case State.MeleeAttack:
                case State.CannonAttack:
                case State.BurstAttack:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Hunt : State.Patrol;
                    break;

                case State.Crouching:
                case State.Standing:
                    if (!isHeightAdjusting)
                        newState = currentTarget != null ? State.Hunt : State.Idle;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void UpdateCrouchLogic()
        {
            if (currentTarget == null || isHeightAdjusting) return;

            Vector3 targetPos = currentTarget.position;
            bool targetBelowUs = targetPos.y < (transform.position.y - 100f);

            // Check if we can see target while standing
            bool canSeeStanding = CanSeeTargetAtHeight(standHeight);
            bool canSeeCrouching = CanSeeTargetAtHeight(crouchHeight);

            bool shouldCrouch = targetBelowUs && (!canSeeStanding || Random.value < 0.3f) && canSeeCrouching;

            if (!isCrouched && shouldCrouch)
            {
                SetHeight(crouchHeight);
            }
            else if (isCrouched && !shouldCrouch)
            {
                SetHeight(standHeight);
            }
        }

        private bool CanSeeTargetAtHeight(float height)
        {
            if (currentTarget == null) return false;

            Vector3 testPos = GetGroundPosition() + Vector3.up * height;
            Vector3 directionToTarget = currentTarget.position - testPos;

            return !Physics.Raycast(testPos, directionToTarget.normalized, directionToTarget.magnitude, groundLayer);
        }

        private Vector3 GetGroundPosition()
        {
            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, Mathf.Infinity, groundLayer))
            {
                return hit.point;
            }
            return transform.position;
        }

        private void SetHeight(float newHeight)
        {
            if (isHeightAdjusting) return;

            targetHeight = newHeight;
            isHeightAdjusting = true;
            isCrouched = newHeight <= crouchHeight;

            ChangeState(isCrouched ? State.Crouching : State.Standing);

            // Height adjustment is now physics-based, so we can end it quickly
            this.DelayedAction(1f, () => isHeightAdjusting = false);
        }

        private void ToggleHeight()
        {
            float newHeight = isCrouched ? standHeight : crouchHeight;
            SetHeight(newHeight);
        }

        public bool NOCANNONBAD = true;
        private bool ShouldUseCannonAttack()
        {
            if (NOCANNONBAD) return false;

            if (Time.time < nextCannonConsider) return false;

            nextCannonConsider = Time.time + 6f;
            return Random.value < 0.4f; // 40% chance
        }

        private bool CanAttack()
        {
            if (currentTarget == null) return false;

            // Consider burst attack
            if (Time.time >= nextBurstConsider && burstRepsLeft <= 0)
            {
                nextBurstConsider = Time.time + burstCooldown;
                if (Random.value < 0.3f) // 30% chance
                {
                    burstRepsLeft = 3;
                    return true;
                }
            }

            return Time.time - lastGunTime >= gunFireRate;
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState) return;

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("CannonAttack");
            StopNamedCoroutine("BurstAttack");

            previousState = currentState;
            currentState = newState;
            stateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Patrol:
                    SetRandomPatrolTarget();
                    break;

                case State.Hunt:
                    PlaySound(alertSounds);
                    break;

                case State.Attack:
                    if (burstRepsLeft > 0)
                    {
                        StartNamedCoroutine("BurstAttack", PerformBurstAttack());
                    }
                    else
                    {
                        FireGun();
                    }
                    break;

                case State.MeleeAttack:
                    StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
                    break;

                case State.CannonAttack:
                    StartNamedCoroutine("CannonAttack", PerformCannonAttack());
                    break;

                case State.Crouching:
                    PlayAnimation(ANIM_CROUCH);
                    break;

                case State.Standing:
                    PlayAnimation(ANIM_STAND);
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

                case State.Patrol:
                    HandlePatrol();
                    break;

                case State.Hunt:
                    HandleHunt();
                    break;

                case State.Attack:
                    HandleAttack();
                    break;
            }
        }

        private void HandleIdle()
        {
            if (mindControl) return;

            targetVelocity = Vector3.zero;
            isMoving = false;
            PlayAnimation(ANIM_IDLE);
        }

        private void HandlePatrol()
        {
            if (mindControl)
            {
                PlayAnimation(ANIM_WALK);
                return;
            }

            if (Vector3.Distance(transform.position, patrolTarget) < 30f)
            {
                SetRandomPatrolTarget();
            }

            MoveTowards(patrolTarget, walkSpeed);
            LookAt(patrolTarget, turnSpeed);
            PlayAnimation(ANIM_WALK);
        }

        private void HandleHunt()
        {
            if (mindControl)
            {
                PlayAnimation(ANIM_RUN);
                return;
            }

            if (currentTarget == null) return;

            Vector3 targetPos = predictedTargetPosition.sqrMagnitude > 0 ? predictedTargetPosition : currentTarget.position;
            MoveTowards(targetPos, runSpeed);
            LookAt(currentTarget.position, turnSpeed);
            PlayAnimation(ANIM_RUN);
            lastKnownTargetPosition = currentTarget.position;
        }

        private void HandleAttack()
        {
            if (currentTarget != null && !mindControl)
            {
                targetVelocity = Vector3.zero;
                isMoving = false;
                LookAt(currentTarget.position, turnSpeed * 2f);
            }
        }

        private void MoveTowards(Vector3 targetPosition, float speed)
        {
            if (mindControl) return;

            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0; // Keep horizontal movement only

            targetVelocity = direction * speed;
            isMoving = targetVelocity.magnitude > 0.1f;

            // Rotation using physics
            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
                Vector3 torque = GetTorqueForRotation(targetRotation);
                rb.AddTorque(torque, ForceMode.Force);
            }
        }

        private Vector3 GetTorqueForRotation(Quaternion targetRotation)
        {
            Quaternion deltaRotation = targetRotation * Quaternion.Inverse(transform.rotation);
            deltaRotation.ToAngleAxis(out float angle, out Vector3 axis);

            if (angle > 180f) angle -= 360f;

            Vector3 torque = axis * (angle * Mathf.Deg2Rad * turnSpeed * 100f);
            return torque;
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
                Vector2 randomOffset = Random.insideUnitCircle * 100f;
                patrolTarget = transform.position + new Vector3(randomOffset.x, 0, randomOffset.y);
            }
        }

        private void FireGun()
        {
            if (Time.time - lastGunTime < gunFireRate) return;
            lastGunTime = Time.time;

            Vector3 firePosition = gunMount.position;
            Vector3 targetPos = currentTarget != null ? currentTarget.position : transform.position + transform.forward * 100f;

            // Fire bullet using ShootLibrary
            var ignoreTransforms = new List<Transform> { transform };

            bool hit = ShootLibrary.Instance.FireShot(
                BulletType.StriderCannon,
                firePosition,
                targetPos,
                transform,
                (hitTransform, hitDamage, hitPoint) =>
                {
                    if (hitTransform.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(hitDamage, GTHealth.DamageType.Bullet);
                    }
                    else if (hitTransform.TryGetComponent(out GNPC npc))
                    {
                        npc.TakeDamage(hitDamage);
                    }
                },
                gunDamage,
                ignoreTransforms
            );

            // Effects
            if (gunMuzzleFlash != null)
                gunMuzzleFlash.Play();

            PlaySound(gunSounds);
        }

        private IEnumerator PerformBurstAttack()
        {
            isAttacking = true;
            burstRepsLeft--;

            // Charge up sound
            PlaySound(Plugin.Instance.Classic_StriderShootWarningLayerSounds);
            yield return new WaitForSeconds(0.75f);

            // Fire burst
            for (int i = 0; i < burstBulletCount; i++)
            {
                if (currentTarget != null || mindControl)
                {
                    FireGun();
                    yield return new WaitForSeconds(burstFireDelay);
                }
            }

            yield return new WaitForSeconds(0.33f);
            isAttacking = false;
        }

        private IEnumerator PerformCannonAttack()
        {
            isAttacking = true;
            isCharging = true;
            lastCannonTime = Time.time;

            Vector3 targetPos = currentTarget != null ? currentTarget.position : transform.position + transform.forward * 100f;

            // Start charging
            if (cannonChargeEffect != null)
                cannonChargeEffect.Play();

            if (cannonChargeLight != null)
                cannonChargeLight.enabled = true;

            PlaySound(cannonChargeSounds);

            yield return new WaitForSeconds(cannonChargeTime);

            isCharging = false;

            if (cannonChargeLight != null)
                cannonChargeLight.enabled = false;

            if (Physics.Raycast(cannonMount.position, (targetPos - cannonMount.position).normalized, out RaycastHit hit, cannonRange, groundLayer))
            {
                ExplosionLibrary.Instance.Explode("StriderCannon", hit.point);

                Collider[] nearby = Physics.OverlapSphere(hit.point, 15f);
                foreach (var collider in nearby)
                {
                    if (collider.transform.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(cannonDamage, GTHealth.DamageType.EnergyBeam);
                    }
                    else if (collider.GetComponent<GNPC>() != null)
                    {
                        collider.GetComponent<GNPC>().TakeDamage(cannonDamage);
                    }
                }
            }

            PlaySound(cannonFireSounds);

            yield return new WaitForSeconds(1f);
            isAttacking = false;
        }

        private IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;
            lastMeleeTime = Time.time;

            PlayAnimation(ANIM_MELEE);
            yield return new WaitForSeconds(0.8f);

            // Deal melee damage
            if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance <= meleeRange)
                {
                    if (currentTarget.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(meleeDamage, GTHealth.DamageType.Crush);
                        Vector3 knockback = (currentTarget.position - transform.position).normalized;
                        knockback.y = 0.5f;
                        GTHealth.Instance.DoLaunch(knockback * 20f);
                    }
                    else if (currentTarget.GetComponent<GNPC>() != null)
                    {
                        currentTarget.GetComponent<GNPC>().TakeDamage(meleeDamage);
                    }
                }
            }

            yield return new WaitForSeconds(1f);
            isAttacking = false;
        }

        private void UpdateAnimations()
        {
            if (animator == null) return;

            Vector3 localVelocity = transform.InverseTransformDirection(rb != null ? rb.velocity : Vector3.zero);

            float moveX = Mathf.Clamp(localVelocity.x / runSpeed, -1f, 1f);
            float moveZ = Mathf.Clamp(localVelocity.z / runSpeed, -1f, 1f);

            animator.SetFloat("MoveX", moveX);
            animator.SetFloat("MoveZ", moveZ);
            animator.SetBool("IsAttacking", isAttacking);
            animator.SetBool("IsCrouched", isCrouched);
            animator.SetBool("IsMoving", isMoving);
        }

        private void PlayAnimation(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                animator.CrossFade(animName, 0.2f);
            }
        }

        private void PlayFootstepSounds()
        {
            if (Time.time - lastFootstepTime > 0.8f && rb != null && rb.velocity.magnitude > 2f)
            {
                PlaySound(footstepSounds);

                if (footstepDust != null)
                    footstepDust.Play();

                lastFootstepTime = Time.time;
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 8f && Random.value < 0.15f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null) return;

            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        private void PlaySound(AudioClip clip)
        {
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        private Transform FindBoneTransform(string boneName)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name.ToLower().Contains(boneName.ToLower()))
                    return current;

                for (int i = 0; i < current.childCount; i++)
                {
                    stack.Push(current.GetChild(i));
                }
            }
            return null;
        }

        protected override void OnDestroy()
        {
            if (fallbackTarget != null)
            {
                Destroy(fallbackTarget.gameObject);
            }
            base.OnDestroy();
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            PlayAnimation(ANIM_DEATH);
            PlaySound(deathSounds);

            // Create explosion
            ExplosionLibrary.Instance.Explode("StriderDeath", transform.position);

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                // Keep gravity enabled for realistic falling
                rb.drag = 0.8f;
                rb.angularDrag = 0.5f;
                rb.AddTorque(Random.insideUnitSphere * 100f, ForceMode.Impulse);
            }

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("CannonAttack");
            StopNamedCoroutine("BurstAttack");

            Destroy(gameObject, 8f);
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(painSounds);

            if (damage > 50f && Random.value < 0.3f)
            {
                // Spark effect at damage point
                // var spark = GameObject.CreatePrimitive(PrimitiveType.Cube);
                // spark.transform.position = transform.position + Random.insideUnitSphere * 2f;
                // spark.transform.localScale = Vector3.one * 0.1f;
                // Destroy(spark, 0.1f);
            }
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
    }
}
