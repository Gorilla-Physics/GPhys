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

using GPhys.Abstracts;
using GPhys.Types;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class ClassicStrider : GNPC
    {
        private static AudioClip[] _Classic_StrideralertSoundsClips;
        internal static AudioClip[] Classic_StrideralertSounds => _Classic_StrideralertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("vox_warning"),
            GSounds.Get("vox_shoot_warning"),
            GSounds.Get("vox_grunt"),
        };
        private static AudioClip[] _Classic_StriderwalkSoundsClips;
        internal static AudioClip[] Classic_StriderwalkSounds => _Classic_StriderwalkSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("combat_step_01"),
            GSounds.Get("combat_step_02"),
            GSounds.Get("combat_step_03"),
            GSounds.Get("combat_step_04"),
            GSounds.Get("combat_step_05"),
        };
        private static AudioClip[] _Classic_StridercannonSoundsClips;
        internal static AudioClip[] Classic_StridercannonSounds => _Classic_StridercannonSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("shoot_mech"),
            GSounds.Get("shoot_mech_2"),
        };
        private static AudioClip[] _Classic_StriderShootWarningLayerSoundsClips;
        internal static AudioClip[] Classic_StriderShootWarningLayerSounds => _Classic_StriderShootWarningLayerSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("shoot_warning_layer_01"),
            GSounds.Get("shoot_warning_layer_02"),
            GSounds.Get("shoot_warning_layer_03"),
        }; // Strider shoot warning layers // shoot_warning_layer_01 - shoot_warning_layer_03
        private static AudioClip[] _Classic_StriderdamageSoundsClips;
        internal static AudioClip[] Classic_StriderdamageSounds => _Classic_StriderdamageSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("striderx_pain2"),
            GSounds.Get("striderx_pain5"),
            GSounds.Get("striderx_pain7"),
            GSounds.Get("striderx_pain8"),
        };
        private static AudioClip[] _Classic_StriderdeathSoundsClips;
        internal static AudioClip[] Classic_StriderdeathSounds => _Classic_StriderdeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("striderx_die1"),
        };

        public override string NpcClass => "Combine";

        public float walkSpeed = 5f;
        public float runSpeed = 12f;
        public float turnSpeed = 6f;
        public float scaleMultiplier = 64.4f;
        public Vector3 headToBodyOffset = new Vector3(0f, 8f, 12f);
        public bool autoDetectScale = true;
        public Transform bodyTransform;
        public bool autoCreateBodyTransform = true;
        public float detectRange = 80f;
        public float loseTargetRange = 120f;
        public float attackRange = 60f;
        public float cannonDamage = 8f;
        public float cannonFireRate = 0.15f;
        public float cannonRange = 100f;
        public Animator animator;
        public AudioSource audioSource;
        public AudioSource weaponAudioSource;
        public AudioClip[] walkSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] cannonSounds;
        public AudioClip[] damageSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] ShootWarningLayerSounds; // shoot_warning_layer_01 - shoot_warning_layer_03
        public AudioClip[] BodyLoopSounds; // body_loop_a, body_loop_b
        public AudioClip[] PingSounds; // ping_dry, ping_wet
        public AudioClip[] TargetAcquiredSounds; // target_acquired, target_acquired_wet
        public AudioClip[] MovementGruntSounds; // dry_01 - dry_09, wet_01 - wet_09 (from movement_grunt)
        public AudioClip[] IdleVoxSounds; // vox_dry_01 - vox_dry_08, vox_wet_01 - vox_wet_08 (from idle)
        public AudioClip[] DamagedFlinchSounds; // flinch_01 - flinch_03, flinch_wet_01 - flinch_wet_03
        public ParticleSystem cannonMuzzleFlash;
        public Transform cannonMount;
        public Light cannonChargeLight;
        public Rigidbody rb;
        public CapsuleCollider bodyCollider;
        public bool enableLogging = true;
        private int groundLayerMask;
        private RaycastHit[] raycastHitCache = new RaycastHit[1];
        private Transform cachedTransform;
        private Transform cachedBodyTransform;
        private Transform playerTransform;
        private GNPC[] cachedNPCs;
        private float npcCacheTime = 0f;
        private const float NPC_CACHE_REFRESH = 1f;
        private float nextUpdateTime = 0f;
        private float nextTargetDetectionTime = 0f;

        private enum StriderState
        {
            Patrol,
            Hunt,
            Attack,
            Damaged,
            Dead,
            Search,
            Berserk,
        }

        private StriderState currentState = StriderState.Patrol;
        private StriderState previousState;
        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private float lastCannonTime;
        private float lastStepSoundTime;
        private float damageRecoveryTime;
        private float patrolWaitTime = 1f;
        private float patrolWaitTimer = 0f;
        private bool waitingAtPatrol = false;
        private Vector3 targetVelocity;
        private float currentMoveSpeed;

        private Dictionary<string, Coroutine> activeCoroutines =
            new Dictionary<string, Coroutine>();

        private float ScaledBodyHeight => 15f * scaleMultiplier;
        private float ScaledDetectRange => detectRange * scaleMultiplier;
        private float ScaledAttackRange => attackRange * scaleMultiplier;
        private float ScaledCannonRange => cannonRange * scaleMultiplier;
        private bool isShooting = false;
        public bool isMoving = false;
        public bool finishedWalkTransiton = false;
        private float searchTimer = 0f;
        private const float SEARCH_DURATION = 8f;

        private float aggressionLevel = 1f;
        private float lastDamageTime = 0f;
        private int consecutiveHits = 0;
        private float berserkTimer = 0f;
        private const float BERSERK_DURATION = 10f;
        private float lastTargetLostTime = 0f;
        private bool isEnraged = false;
        private float targetPersistenceTime = 0f;
        private Vector3 predictedTargetPosition;

        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 8f;
        private bool mindControlAttacking = false;
        private Transform fallbackTarget;
        private bool mindControlAttackDebounce = false;


        protected override void Start()
        {
            isCombine = true;
            maxHealth = 350f;
            base.Start();

            isMachineryOrPowerful = true;
            isDangerous = true;

            cachedTransform = transform;

            // where the mind control camera sits
            cameraDistance = 35f;
            cameraHeight = 8f;

            // something to look at when mind control has nothing to look at
            fallbackTarget = new GameObject("StriderFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            if (autoDetectScale)
            {
                DetectScale();
            }

            MusicPlayer.PlayMusic(8, true, 0, 238);

            cannonMuzzleFlash = findBone("GunPoint")
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();

            SetupBodyTransform();

            groundLayerMask = groundLayer;

            LogInfo($"Starting Strider initialization with scale multiplier: {scaleMultiplier}");
            InitializeStrider();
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
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 3f, 20f, 60f);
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

            if (mindControlMovementInput.magnitude > 0.1f)
            {
                if (isShiftHeld)
                {
                    currentState = StriderState.Hunt;
                    mindControlSpeed = runSpeed * scaleMultiplier;
                }
                else
                {
                    currentState = StriderState.Patrol;
                    mindControlSpeed = walkSpeed * scaleMultiplier;
                }
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlAttacking = mouse.leftButton.isPressed;

                if (mindControlAttacking && !mindControlAttackDebounce)
                {
                    mindControlAttackDebounce = true;
                    currentState = StriderState.Attack;

                    if (!isShooting)
                    {
                        lastCannonTime = Time.time;

                        if (ShootWarningLayerSounds != null && ShootWarningLayerSounds.Length > 0)
                        {
                            var warningClip = ShootWarningLayerSounds[UnityEngine.Random.Range(0, ShootWarningLayerSounds.Length)];
                            if (weaponAudioSource != null && warningClip != null)
                            {
                                isShooting = true;
                                weaponAudioSource.PlayOneShot(warningClip);
                                this.DelayedAction(warningClip.length, () =>
                                {
                                    FireCannon();
                                });
                            }
                        }
                    }
                }
                else if (!mindControlAttacking)
                {
                    mindControlAttackDebounce = false;
                }
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl) return;

            if (mindControlCamera != null && mindControlMovementInput.magnitude > 0.1f)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;

                cameraForward.y = 0;
                cameraForward.Normalize();
                cameraRight.y = 0;
                cameraRight.Normalize();

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x);

                Vector3 bodyPos = GetBodyPosition();
                Vector3 targetPos = bodyPos + worldMovement * mindControlSpeed * Time.deltaTime;

                // move the target around while someone's driving
                if (currentState == StriderState.Patrol || currentState == StriderState.Hunt)
                {
                    patrolTarget = targetPos;
                }

                // look at camera dir
            }

            if (mindControlCamera != null)
            {
                Vector3 lookTarget = transform.position + mindControlCamera.transform.forward * 100f;
                LookAt(lookTarget, turnSpeed);
            }
        }

        private Transform FindNearestGNPCForAttack()
        {
            Vector3 selfPos = GetBodyPosition();
            Transform nearest = null;
            float minDistSqr = float.MaxValue;
            float attackRangeSqr = ScaledAttackRange * ScaledAttackRange;

            for (int i = 0; i < GNPC.TargetableNPCs.Count; i++)
            {
                var npc = GNPC.TargetableNPCs[i];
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

        private void DetectScale()
        {
            Transform root = cachedTransform;
            Vector3 localScale = root.localScale;
            float maxScale = Mathf.Max(localScale.x, localScale.y, localScale.z);

            if (maxScale > 1f)
            {
                scaleMultiplier = maxScale;
                LogInfo($"Auto-detected scale multiplier: {scaleMultiplier}");
            }

            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds combinedBounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    combinedBounds.Encapsulate(renderers[i].bounds);
                }

                float boundSize = Mathf.Max(
                    combinedBounds.size.x,
                    combinedBounds.size.y,
                    combinedBounds.size.z
                );
                if (boundSize > 50f)
                {
                    float estimatedScale = boundSize / 20f;
                    scaleMultiplier = estimatedScale;
                    LogInfo(
                        $"Scale estimated from bounds: {scaleMultiplier} (bounds size: {boundSize})"
                    );
                }
            }
        }

        private void SetupBodyTransform()
        {
            if (bodyTransform == null)
            {
                bodyTransform = cachedTransform.Find("combine_strider_strider_ref_skeleton");
            }

            if (bodyTransform == null && autoCreateBodyTransform)
            {
                GameObject bodyGO = new GameObject("StriderBody");
                bodyTransform = bodyGO.transform;
                bodyTransform.SetParent(cachedTransform.parent);

                Vector3 scaledOffset = Vector3.Scale(
                    headToBodyOffset,
                    new Vector3(scaleMultiplier, scaleMultiplier, scaleMultiplier)
                );
                bodyTransform.position =
                    cachedTransform.position - cachedTransform.TransformDirection(scaledOffset);
                bodyTransform.rotation = cachedTransform.rotation;

                LogInfo("Created virtual body transform");
            }

            cachedBodyTransform = bodyTransform;

            if (cachedBodyTransform == null)
            {
                LogWarning("No body transform found, using head transform as fallback");
                cachedBodyTransform = cachedTransform;
            }
        }

        private Vector3 GetBodyPosition()
        {
            if (this.transform != null)
            {
                return this.transform.position;
            }

            Vector3 scaledOffset = Vector3.Scale(
                headToBodyOffset,
                new Vector3(scaleMultiplier, scaleMultiplier, scaleMultiplier)
            );
            return cachedTransform.position - cachedTransform.TransformDirection(scaledOffset);
        }

        private void InitializeStrider()
        {
            LogInfo("Initializing Strider components");

            rb = GetComponent<Rigidbody>();
            if (rb == null && cachedBodyTransform != null)
            {
                rb = cachedBodyTransform.GetComponent<Rigidbody>();
            }

            if (rb == null)
            {
                GameObject rbTarget =
                    cachedBodyTransform != null ? cachedBodyTransform.gameObject : gameObject;
                rb = rbTarget.AddComponent<Rigidbody>();
                LogInfo("Added Rigidbody component");
            }

            rb.mass = 1500f * scaleMultiplier;
            rb.drag = 1.5f;
            rb.angularDrag = 15f;
            rb.freezeRotation = true;

            bodyCollider = GetComponent<CapsuleCollider>();
            bodyCollider.radius = 0.02f;
            if (bodyCollider == null && cachedBodyTransform != null)
            {
                bodyCollider = cachedBodyTransform.GetComponent<CapsuleCollider>();
            }

            if (bodyCollider == null)
            {
                GameObject colliderTarget =
                    cachedBodyTransform != null ? cachedBodyTransform.gameObject : gameObject;
                bodyCollider = colliderTarget.AddComponent<CapsuleCollider>();
                bodyCollider.height = ScaledBodyHeight;
                bodyCollider.radius = ScaledBodyHeight * 0.3f;
                LogInfo("Added CapsuleCollider component");
            }

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.volume = 0.7f;
                audioSource.spatialBlend = 0.4f;
                LogInfo("Added AudioSource component");
            }

            if (weaponAudioSource == null)
            {
                GameObject weaponAudio = new GameObject("WeaponAudio");
                weaponAudio.transform.SetParent(cachedTransform);
                weaponAudioSource = weaponAudio.AddComponent<AudioSource>();
                LogInfo("Created weapon audio source");
            }

            InitializeCannonSystem();
            SetRandomPatrolDirection();

            if (GorillaTagger.Instance != null)
            {
                playerTransform = GorillaTagger.Instance.transform;
                LogInfo("Found player transform");
            }

            LogInfo("Strider initialization complete");
        }

        private void UpdateTargetDetection()
        {
            Transform bestTarget = null;
            float highestThreat = 0f;
            Vector3 bodyPos = GetBodyPosition();

            if (playerTransform != null)
            {
                float distance = Vector3.Distance(bodyPos, playerTransform.position);
                if (distance <= ScaledDetectRange * (isEnraged ? 1.5f : 1f))
                {
                    bestTarget = playerTransform;
                    highestThreat = 100f + (isEnraged ? 50f : 0f);

                    if (currentTarget == playerTransform)
                    {
                        Vector3 velocity =
                            (playerTransform.position - lastKnownTargetPosition) / Time.deltaTime;
                        predictedTargetPosition = playerTransform.position + velocity * 0.5f;
                    }
                }
            }

            if (
                Time.time - npcCacheTime
                > (isEnraged ? NPC_CACHE_REFRESH * 0.5f : NPC_CACHE_REFRESH)
            )
            {
                cachedNPCs = GNPC.FindTargets();
                npcCacheTime = Time.time;
            }

            if (cachedNPCs != null)
            {
                foreach (var npc in cachedNPCs)
                {
                    if (npc == this || npc == null || npc.IsDead)
                        continue;
                    float distance = Vector3.Distance(bodyPos, npc.transform.position);
                    float threat = 10f;

                    if (npc.IsDangerous)
                        threat += 30f;
                    if (npc.IsCombine)
                        threat -= 500;
                    threat *= aggressionLevel;

                    if (distance < ScaledDetectRange && threat > highestThreat)
                    {
                        bestTarget = npc.transform;
                        highestThreat = threat;
                    }
                }
            }

            if (bestTarget != currentTarget)
            {
                if (currentTarget != null)
                {
                    lastTargetLostTime = Time.time;
                    targetPersistenceTime = Random.Range(3f, 6f);
                }
                currentTarget = bestTarget;
                nextUpdateTime = 0;
            }
        }

        public bool hasStartedPlayingHalfHealthMusic = false;

        private void UpdateState()
        {
            previousState = currentState;
            Vector3 bodyPos = GetBodyPosition();
            float distanceToTarget =
                currentTarget != null
                    ? Vector3.Distance(bodyPos, currentTarget.position)
                    : float.MaxValue;

            float healthPercent = GetHealthPercentage();
            aggressionLevel = Mathf.Lerp(2f, 1f, healthPercent);

            if (!hasStartedPlayingHalfHealthMusic && healthPercent < 0.5f)
            {
                MusicPlayer.PlayMusic(8, true, 239, 249);
                hasStartedPlayingHalfHealthMusic = true;
            }

            if (healthPercent < 0.3f && currentState != StriderState.Berserk && !isEnraged)
            {
                isEnraged = true;
                berserkTimer = BERSERK_DURATION;
                LogInfo("Strider entering berserk mode!");
            }

            LogInfo(
                $"Evaluating state: current={currentState}, target={(currentTarget != null ? currentTarget.name : "null")}, distance={distanceToTarget}, aggression={aggressionLevel:F2}"
            );

            StriderState newState = currentState;

            switch (currentState)
            {
                case StriderState.Patrol:
                    if (currentTarget != null)
                    {
                        LogInfo("Patrol -> Hunt: Target detected");
                        newState = StriderState.Hunt;
                    }
                    break;

                case StriderState.Hunt:
                    if (currentTarget == null)
                    {
                        if (Time.time - lastTargetLostTime < targetPersistenceTime)
                        {
                            LogInfo("Hunt -> Search: Lost target but persisting");
                            newState = StriderState.Search;
                        }
                        else
                        {
                            LogInfo("Hunt -> Patrol: Target lost and persistence expired");
                            newState = StriderState.Patrol;
                        }
                    }
                    else if (distanceToTarget <= ScaledAttackRange * aggressionLevel)
                    {
                        LogInfo("Hunt -> Attack: Target in range");
                        newState = StriderState.Attack;
                    }
                    break;

                case StriderState.Attack:
                    if (isEnraged && currentTarget != null)
                    {
                        LogInfo("Attack -> Berserk: Enraged state triggered");
                        newState = StriderState.Berserk;
                    }
                    else if (currentTarget == null)
                    {
                        LogInfo("Attack -> Search: Lost target");
                        newState = StriderState.Search;
                    }
                    else if (distanceToTarget > ScaledAttackRange * 1.3f)
                    {
                        LogInfo("Attack -> Hunt: Target out of range");
                        newState = StriderState.Hunt;
                    }
                    break;

                case StriderState.Berserk:
                    berserkTimer -= Time.deltaTime;
                    if (berserkTimer <= 0f)
                    {
                        isEnraged = false;
                        LogInfo("Berserk mode ended");
                        if (currentTarget != null && distanceToTarget <= ScaledAttackRange)
                        {
                            newState = StriderState.Attack;
                        }
                        else if (currentTarget != null)
                        {
                            newState = StriderState.Hunt;
                        }
                        else
                        {
                            newState = StriderState.Patrol;
                        }
                    }
                    else if (currentTarget == null)
                    {
                        newState = StriderState.Search;
                    }
                    break;

                case StriderState.Search:
                    if (currentTarget != null)
                    {
                        if (distanceToTarget <= ScaledAttackRange)
                        {
                            newState = StriderState.Attack;
                        }
                        else
                        {
                            newState = StriderState.Hunt;
                        }
                    }
                    break;

                case StriderState.Damaged:
                    if (Time.time > damageRecoveryTime)
                    {
                        if (isEnraged && currentTarget != null)
                        {
                            LogInfo("Damaged -> Berserk: Recovered and enraged");
                            newState = StriderState.Berserk;
                        }
                        else if (currentTarget != null && distanceToTarget <= ScaledAttackRange)
                        {
                            LogInfo("Damaged -> Attack: Recovered and target in range");
                            newState = StriderState.Attack;
                        }
                        else if (currentTarget != null)
                        {
                            LogInfo("Damaged -> Hunt: Recovered with target");
                            newState = StriderState.Hunt;
                        }
                        else
                        {
                            LogInfo("Damaged -> Patrol: Recovered with no target");
                            newState = StriderState.Patrol;
                        }
                    }
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<StriderState>(newState, out StriderState parsedState))
            {
                ChangeState(parsedState);
            }
        }

                private void HandlePatrol()
        {
            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction;
            
            if (mindControl)
            {
                direction = (patrolTarget - bodyPos).normalized;
            }
            else
            {
                direction = (patrolTarget - bodyPos).normalized;
                
                if (
                    Physics.Raycast(
                        bodyPos,
                        direction,
                        out RaycastHit hit,
                        8f * scaleMultiplier,
                        groundLayerMask
                    )
                )
                {
                    if (
                        hit.distance < 3f * scaleMultiplier
                        && hit.point.y - bodyPos.y < 2f * scaleMultiplier
                    )
                    {
                        patrolTarget.y += 3f * scaleMultiplier;
                    }
                    else
                    {
                        SetRandomPatrolDirection();
                        return;
                    }
                }

                if (Vector3.Distance(bodyPos, patrolTarget) < (6f * scaleMultiplier))
                {
                    SetRandomPatrolDirection();
                }
            }

            direction.y = 0f;
            targetVelocity = direction * (currentMoveSpeed * 0.7f);
            rb.AddForce(direction * 5 * aggressionLevel, ForceMode.Acceleration);
            isMoving = true;

            if (direction != Vector3.zero)
                LookAtWithBody(patrolTarget, turnSpeed * aggressionLevel);
        }


        private void HandleHunt()
        {
            Vector3 bodyPos = GetBodyPosition();
            Vector3 targetPos;

            if (mindControl)
            {
                // go where the driver said
                targetPos = patrolTarget;
            }
            else
            {
                if (currentTarget == null)
                {
                    isMoving = false;
                    return;
                }

                targetPos = currentTarget.position;

                if (predictedTargetPosition != Vector3.zero)
                {
                    targetPos = Vector3.Lerp(currentTarget.position, predictedTargetPosition, 0.6f);
                }

                lastKnownTargetPosition = currentTarget.position;
            }

            Vector3 direction = (targetPos - bodyPos).normalized;
            direction.y = 0f;
            targetVelocity = direction * (currentMoveSpeed * (0.8f + aggressionLevel * 0.2f));

            rb.AddForce(direction * 4 * aggressionLevel, ForceMode.Acceleration);

            isMoving = true;

            LookAtWithBody(targetPos, turnSpeed * aggressionLevel);
        }

        private void HandleAttack()
        {
            if (currentTarget == null)
            {
                isMoving = false;
                isShooting = false;
                return;
            }

            targetVelocity = Vector3.zero;
            isMoving = false;

            Vector3 bodyPos = GetBodyPosition();
            Vector3 targetPos =
                predictedTargetPosition != Vector3.zero
                    ? predictedTargetPosition
                    : currentTarget.position;
            LookAtWithBody(targetPos, turnSpeed * 2f);

            if (!isShooting)
            {
                lastCannonTime = Time.time;

                if (ShootWarningLayerSounds != null && ShootWarningLayerSounds.Length > 0)
                {
                    var warningClip = ShootWarningLayerSounds[UnityEngine.Random.Range(0, ShootWarningLayerSounds.Length)];
                    if (weaponAudioSource != null && warningClip != null)
                    {
                        isShooting = true;
                        weaponAudioSource.PlayOneShot(warningClip);
                        this.DelayedAction(warningClip.length, () =>
                        {
                            FireCannon();
                        });
                    }
                }
            }
        }

        private void HandleBerserk()
        {
            if (currentTarget == null)
            {
                Vector3 bodyPo2s = GetBodyPosition();
                Vector3 direction2 = (lastKnownTargetPosition - bodyPo2s).normalized;
                direction2.y = 0f;
                targetVelocity = direction2 * (runSpeed * scaleMultiplier * 1.5f);
                rb.AddForce(direction2 * 8, ForceMode.Acceleration);
                isMoving = true;
                return;
            }

            Vector3 targetPos =
                predictedTargetPosition != Vector3.zero
                    ? predictedTargetPosition
                    : currentTarget.position;
            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction = (targetPos - bodyPos).normalized;
            direction.y = 0f;

            float distanceToTarget = Vector3.Distance(bodyPos, currentTarget.position);

            if (distanceToTarget > ScaledAttackRange * 0.7f)
            {
                targetVelocity = direction * (runSpeed * scaleMultiplier * 1.8f);
                rb.AddForce(direction * 10, ForceMode.Acceleration);
                isMoving = true;
            }
            else
            {
                targetVelocity = Vector3.zero;
                isMoving = false;
            }

            LookAtWithBody(targetPos, turnSpeed * 3f);

            if (CanSeeTarget() && !isShooting && ShootLibrary.Instance.CanFire(BulletType.StriderCannon, lastCannonTime))
            {
                lastCannonTime = Time.time;
                FireCannon();
            }
        }

        private void LookAtWithBody(Vector3 targetPosition, float turnSpeed = 5f)
        {
            if(mindControl)
            {
                return;
            }

            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction = (targetPosition - bodyPos).normalized;
            direction.y = 0f;

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);

                if (this.transform != null)
                {
                    this.transform.rotation = Quaternion.Slerp(
                        this.transform.rotation,
                        targetRotation,
                        turnSpeed * Time.deltaTime
                    );
                }
                else
                {
                    this.transform.rotation = Quaternion.Slerp(
                        this.transform.rotation,
                        targetRotation,
                        turnSpeed * Time.deltaTime
                    );
                }
            }
        }

        private void UpdateBodyPosition()
        {
            if (isShooting && currentState != StriderState.Berserk)
            {
                if (rb != null)
                {
                    rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                }
                if (cachedBodyTransform != null)
                {
                    cachedBodyTransform.position = cachedBodyTransform.position;
                }
                else
                {
                    Vector3 scaledOffset = Vector3.Scale(
                        headToBodyOffset,
                        new Vector3(scaleMultiplier, scaleMultiplier, scaleMultiplier)
                    );
                    cachedTransform.position = cachedTransform.position;
                }
                return;
            }

            Vector3 currentPos = GetBodyPosition();
            Vector3 targetBodyPos = currentPos + targetVelocity * Time.deltaTime;
            targetBodyPos.y = currentPos.y;

            if (cachedBodyTransform != null)
            {
                cachedBodyTransform.position = targetBodyPos;
            }
            else
            {
                Vector3 scaledOffset = Vector3.Scale(
                    headToBodyOffset,
                    new Vector3(scaleMultiplier, scaleMultiplier, scaleMultiplier)
                );
                cachedTransform.position =
                    targetBodyPos + cachedTransform.TransformDirection(scaledOffset);
            }

            if (rb != null)
            {
                Vector3 horizontalVel = new Vector3(
                    targetVelocity.x,
                    rb.velocity.y,
                    targetVelocity.z
                );
                rb.velocity = horizontalVel;
            }
        }

        private void HandleIdle()
        {
            targetVelocity = Vector3.zero;
            isMoving = false;
        }

        private void HandleDamaged()
        {
            if (currentTarget != null)
            {
                Vector3 bodyPos = GetBodyPosition();
                Vector3 retreatDir = (bodyPos - currentTarget.position).normalized;
                retreatDir.y = 0f;
                targetVelocity = retreatDir * (runSpeed * scaleMultiplier * 0.7f);
                rb.AddForce(retreatDir * 7, ForceMode.Acceleration);
                isMoving = true;
            }
            else
            {
                targetVelocity = Vector3.zero;
                isMoving = false;
            }
        }

        private bool CanSeeTarget()
        {
            if (currentTarget == null)
                return false;
            bool isPlayer = currentTarget == GorillaTagger.Instance.headCollider.transform.root;
            Transform target = isPlayer ? GorillaTagger.Instance.headCollider.transform : currentTarget;
            Vector3 origin = cannonMount != null ? cannonMount.position : GetBodyPosition();
            Vector3 direction = (target.position - origin).normalized;
            float distance = Vector3.Distance(origin, target.position);

            if (Physics.Raycast(origin, direction, out RaycastHit hit, distance, groundLayerMask))
            {
                if (hit.transform != target && hit.transform.root != target.root)
                    return false;
            }
            return true;
        }

        private void UpdateAnimations()
        {
            if (animator != null)
            {
                float speed = targetVelocity.magnitude;
                animator.SetFloat("Speed", speed);
                animator.SetBool(
                    "IsAttacking",
                    currentState == StriderState.Attack || currentState == StriderState.Berserk
                );
                animator.SetBool("IsDamaged", currentState == StriderState.Damaged);
                animator.SetBool("IsDead", isDead);

                bool isWalking = (
                    (
                        currentState == StriderState.Patrol
                        || currentState == StriderState.Hunt
                        || currentState == StriderState.Berserk
                    )
                    && isMoving
                    && !isDead
                );
                string desiredAnim = isWalking ? "Walk" : "Idle";

                if (!animator.GetCurrentAnimatorStateInfo(0).IsName(desiredAnim))
                {
                    if (finishedWalkTransiton)
                    {
                        animator.CrossFade(desiredAnim, 0.1f);
                        finishedWalkTransiton = false;
                    }
                }

                if (
                    animator.GetCurrentAnimatorStateInfo(0).IsName(desiredAnim)
                    && !finishedWalkTransiton
                )
                {
                    finishedWalkTransiton = true;
                }
            }
        }

        private void SetRandomPatrolDirection()
        {
            float patrolDistance = 40f * scaleMultiplier * aggressionLevel;
            Vector2 randomDir = UnityEngine.Random.insideUnitCircle.normalized;
            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction = new Vector3(randomDir.x, 0f, randomDir.y);
            patrolTarget = bodyPos + direction * patrolDistance;
            patrolTarget.y = bodyPos.y;

            this.rb.AddForce(direction * 5, ForceMode.Acceleration);

            LogInfo($"New patrol direction set: {direction}, target: {patrolTarget}");
            waitingAtPatrol = false;
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        protected override void Update()
        {
            base.Update();

            if (isDead)
                return;
            // it runs its own brain from here, so it has to be told.
            if (isBeingMindControlled)
                return;

            UpdateTargetDetection();
            UpdateBodyPosition();
            UpdateAnimations();

            Think();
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

        protected override void Think()
        {
            if (isDead)
                return;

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

            LogInfo($"Thinking in state: {currentState} (Aggression: {aggressionLevel:F2})");
            UpdateState();
            HandleCurrentState();
            UpdateTargetDetection();
        }
        private void ChangeState(StriderState newState)
        {
            if (currentState == newState)
                return;

            LogInfo($"State change: {currentState} -> {newState}");

            previousState = currentState;
            currentState = newState;

            switch (newState)
            {
                case StriderState.Patrol:
                    SetRandomPatrolDirection();
                    currentMoveSpeed = walkSpeed * scaleMultiplier;
                    break;

                case StriderState.Hunt:
                    currentMoveSpeed = runSpeed * scaleMultiplier * aggressionLevel;
                    PlaySound(alertSounds);
                    break;

                case StriderState.Attack:
                    currentMoveSpeed = 0f;
                    break;

                case StriderState.Berserk:
                    currentMoveSpeed = runSpeed * scaleMultiplier * 1.5f;
                    PlaySound(alertSounds);
                    break;

                case StriderState.Damaged:
                    damageRecoveryTime = Time.time + (1f / aggressionLevel);
                    currentMoveSpeed = 0f;
                    break;

                case StriderState.Search:
                    searchTimer = SEARCH_DURATION * aggressionLevel;
                    currentMoveSpeed = walkSpeed * scaleMultiplier * 0.8f;
                    break;
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case StriderState.Patrol:
                    HandlePatrol();
                    break;

                case StriderState.Hunt:
                    HandleHunt();
                    break;

                case StriderState.Attack:
                    HandleAttack();
                    break;

                case StriderState.Berserk:
                    HandleBerserk();
                    break;

                case StriderState.Damaged:
                    HandleDamaged();
                    break;

                case StriderState.Search:
                    HandleSearch();
                    break;
            }
        }

        private Transform findBone(string name)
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

        private void InitializeCannonSystem()
        {
            LogInfo("Initializing cannon system with ShootLibrary");

            cannonMount = findBone("GunPoint");
            if (cannonMount == null)
            {
                GameObject cannon = new GameObject("CannonMount");
                cannon.transform.SetParent(cachedTransform);
                cannon.transform.localPosition = Vector3.up * (8f * scaleMultiplier);
                cannonMount = cannon.transform;
                LogInfo("Created cannon mount");
            }

            if (cannonChargeLight == null)
            {
                GameObject lightObj = new GameObject("CannonLight");
                lightObj.transform.SetParent(cannonMount);
                cannonChargeLight = lightObj.AddComponent<Light>();
                cannonChargeLight.enabled = false;
                cannonChargeLight.color = Color.red;
                cannonChargeLight.intensity = 4f * scaleMultiplier;
                cannonChargeLight.range = 60f * scaleMultiplier;
                LogInfo("Created cannon charge light");
            }
        }

        protected internal override float PossessedAttackInterval => .1f;
        protected internal override bool PossessedMovementLocked => isShooting;

        protected internal override void OnPossessed()
        {
            targetVelocity = Vector3.zero;
            currentTarget = null;
            isMoving = false;
        }

        protected internal override void OnPossessionEnded()
        {
            currentTarget = null;
            SetRandomPatrolDirection();
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || isShooting) return false;
            isShooting = true;
            lastCannonTime = Time.time;
            var warning = ShootWarningLayerSounds is { Length: > 0 } ? ShootWarningLayerSounds[UnityEngine.Random.Range(0, ShootWarningLayerSounds.Length)] : null;
            if (weaponAudioSource != null && warning != null) weaponAudioSource.PlayOneShot(warning);
            this.DelayedAction(warning ? warning.length : .5f, () =>
            {
                // let go before it finished winding up.
                if (isBeingMindControlled || currentTarget != null) FireCannon();
                else isShooting = false;
            });
            return true;
        }

        private void FireCannon()
        {
            if (ShootLibrary.Instance == null || currentTarget == null && !isBeingMindControlled)
            {
                LogWarning("Cannot fire cannon - ShootLibrary instance or target is null");
                return;
            }

            isShooting = true;
            LogInfo("Firing cannon using ShootLibrary");

            StartNamedCoroutine("CannonFireDelay", CannonFireDelayCoroutine());
        }

        private IEnumerator CannonFireDelayCoroutine()
        {
            // shoot 30 rounds
            int rounds = currentState == StriderState.Berserk ? 45 : 30;
            int roundsFired = 0;

            while (roundsFired < rounds)
            {
                yield return new WaitForSeconds(0.09f);
                bool possessed = isBeingMindControlled;
                Transform fuck = possessed ? transform : mindControl ? mindControlCameraObject.transform : currentTarget;

                if(currentTarget == null && !mindControl && !possessed)
                {
                    LogWarning("Cannon fire aborted - target lost");
                    isShooting = false;
                    break;
                }

                if (cannonChargeLight != null)
                {
                    cannonChargeLight.enabled = true;
                    StartNamedCoroutine("ChargeLight", DisableChargeLight(currentState == StriderState.Berserk ? 0.05f : 0.15f));
                }

                if (cannonMuzzleFlash != null)
                    cannonMuzzleFlash.Play();

                Vector3 firePosition = cannonMount != null ? cannonMount.position : GetBodyPosition();
                Vector3 finalPos = fuck.position;
                // can we see them from here? if we cant, nudge the target over
                if (mindControl)
                {
                    Ray ray = new Ray();
                    if (cannonMount != null)
                    {
                        ray.origin = cannonMount.position;
                        ray.direction = mindControlCamera.transform.forward;
                    }
                    else
                    {
                        ray.origin = GetBodyPosition();
                        ray.direction = mindControlCamera.transform.forward;
                    }
                    if (Physics.Raycast(ray, out RaycastHit hit67, ScaledAttackRange * 1.5f, groundLayerMask))
                    {
                        if (hit67.transform != fuck && hit67.transform.root != fuck.root)
                        {
                            finalPos = hit67.point;
                            LogInfo($"Cannon shot line of sight blocked, adjusting target position to {finalPos}");
                        }
                    }
                }
                Vector3 targetPos = mindControl ? finalPos : fuck.position;

                if (possessed)
                    targetPos = PossessionAimPoint(PossessionAimDirection, ScaledAttackRange * 1.5f);
                else if (CanSeeTarget())
                {
                    targetPos = fuck.position;
                }

                var ignoreTransforms = new List<Transform> { transform };
                if (cachedBodyTransform != null) ignoreTransforms.Add(cachedBodyTransform);

                bool hit = ShootLibrary.Instance.FireShot(
                    BulletType.StriderCannon,
                    firePosition,
                    targetPos,
                    transform,
                    (hitTransform, hitDamage, hitPoint) =>
                    {
                        LogInfo($"Strider cannon hit {hitTransform.name} for {hitDamage} damage");

                        if (hitTransform.root == GorillaTagger.Instance.transform.root)
                        {
                            GTHealth.Instance.Damage(hitDamage, GTHealth.DamageType.Bullet);
                        }
                        else if (hitTransform.TryGetComponent(out GNPC npc))
                        {
                            npc.TakeDamage(hitDamage);
                        }
                    },
                    ShootLibrary.Instance.ShotDamageMultiplier(BulletType.StriderCannon, RetroPlayerTargets.IsPlayer(fuck) ? 5f : 15f),
                    ignoreTransforms
                );

                if (!hit)
                {
                    LogInfo("Cannon shot missed target");
                }

                PlaySound(cannonSounds);
                roundsFired++;
            }

            yield return new WaitForSeconds(1.4f);
            isShooting = false;
        }

        private IEnumerator DisableChargeLight(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (cannonChargeLight != null)
                cannonChargeLight.enabled = false;
        }

        private void HandleSearch()
        {
            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction = (lastKnownTargetPosition - bodyPos).normalized;
            direction.y = 0f;
            targetVelocity = direction * (walkSpeed * scaleMultiplier * 0.8f);
            isMoving = true;

            LookAtWithBody(lastKnownTargetPosition, turnSpeed * aggressionLevel);

            if (Vector3.Distance(bodyPos, lastKnownTargetPosition) < (7f * scaleMultiplier))
            {
                Vector2 searchDir = UnityEngine.Random.insideUnitCircle.normalized;
                lastKnownTargetPosition +=
                    new Vector3(searchDir.x, 0f, searchDir.y) * (15f * scaleMultiplier);
            }

            searchTimer -= Time.deltaTime;
            if (searchTimer <= 0f)
            {
                ChangeState(StriderState.Patrol);
            }
        }

        protected override void OnDie()
        {
            LogInfo("Strider dying");
            ChangeState(StriderState.Dead);
            PlaySound(deathSounds);

            MusicPlayer.StopMusic();

            if (rb != null)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
            }

            var transforms = GetComponentsInChildren<Transform>();
            foreach (var t in transforms)
            {
                if (t.gameObject != gameObject)
                    t.gameObject.AddComponent<Rigidbody>();
            }

            foreach (var coroutine in activeCoroutines.Values)
            {
                if (coroutine != null)
                    StopCoroutine(coroutine);
            }
            activeCoroutines.Clear();

            Destroy(gameObject, 8f);
        }

        protected override void HandleStateChange()
        { }

        public override string GetCurrentState()
        {
            return $"{currentState} (Aggression: {aggressionLevel:F1})";
        }

        protected override void OnTakeDamage(float damage)
        {
            LogInfo($"Strider took {damage} damage, health: {currentHealth}/{maxHealth}");

            lastDamageTime = Time.time;
            consecutiveHits++;

            aggressionLevel = Mathf.Min(aggressionLevel + 0.1f, 3f);

            float damageThreshold = 0.2f + (consecutiveHits * 0.1f);
            if (currentState != StriderState.Damaged && UnityEngine.Random.value < damageThreshold)
            {
                ChangeState(StriderState.Damaged);
            }

            PlaySound(damageSounds);

            if (Time.time - lastDamageTime > 5f)
            {
                consecutiveHits = 0;
            }
        }

        public override void TakeDamage(float damage)
        {
            base.TakeDamage(damage);
        }

        private void LogInfo(string message)
        {
            if (enableLogging)
                Log.Info($"[Strider {gameObject.name}] {message}");
        }

        private void LogWarning(string message)
        {
            if (enableLogging)
                Log.Warn($"[Strider {gameObject.name}] {message}");
        }

        private void LogError(string message)
        {
            if (enableLogging)
                Log.Error($"[Strider {gameObject.name}] {message}");
        }

        public void OnDestroy()
        {
            LogInfo("Strider destroyed");
            MusicPlayer.StopMusic();
            foreach (var coroutine in activeCoroutines.Values)
            {
                if (coroutine != null)
                    StopCoroutine(coroutine);
            }
            activeCoroutines.Clear();
        }
    }
}
