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
using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class ClassicCityScanner : GNPC
    {
        private static AudioClip[] _AlertSoundsClips;
        internal static AudioClip[] AlertSounds => _AlertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("scanner_siren1"),
            GSounds.Get("scanner_siren2"),
            GSounds.Get("scanner_alert1"),
            GSounds.Get("cbot_servoscared"),
        };
        private static AudioClip[] _FlashSoundsClips;
        internal static AudioClip[] FlashSounds => _FlashSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("scanner_photo1"),
        };
        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("scanner_blip1"),
            GSounds.Get("combat_scan1"),
            GSounds.Get("combat_scan2"),
            GSounds.Get("combat_scan3"),
            GSounds.Get("combat_scan4"),
            GSounds.Get("scanner_talk1"),
            GSounds.Get("scanner_talk2"),
        };
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("cbot_discharge1"),
            GSounds.Get("cbot_energyexplosion1"),
        };

        public override bool CanBleed => false;
        public override string NpcClass => "Combine";

        public enum State
        { Idle, Patrol, Alert, Chasing, FlashAttack, Dead }

        private State currentState = State.Idle;
        private State previousState;

        public Transform player;
        public float detectRange = 18f;
        public float loseTargetRange = 28f;
        public float patrolSpeed = 3.5f;
        public float chaseSpeed = 7f;
        public float turnSpeed = 7f;
        public float flashAttackRange = 3.5f;
        public float flashCooldown = 4f;
        public float flashDamage = 15f;
        public float patrolRadius = 12f;
        public float patrolChangeInterval = 6f;

        public AudioSource audioSource;
        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] flashSounds;
        public AudioClip[] deathSounds;
        public ParticleSystem flashEffect;
        public Light flashLight;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Vector3 patrolTarget;
        private float lastStateChangeTime;
        private float lastFlashTime;
        private float lastSoundTime;
        private const float soundInterval = 3f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private readonly Dictionary<Transform, float> ignoredTargets = new Dictionary<Transform, float>(32);
        private bool obstacleFront, obstacleLeft, obstacleRight, obstacleUp, obstacleDown;
        private bool obstacleBack, obstacleUpLeft, obstacleUpRight, obstacleDownLeft, obstacleDownRight;
        private bool obstacleForwardLeft, obstacleForwardRight, obstacleBackLeft, obstacleBackRight;
        private bool obstacleUpForward, obstacleUpBack, obstacleDownForward, obstacleDownBack;
        private bool obstacleUpForwardLeft, obstacleUpForwardRight, obstacleUpBackLeft, obstacleUpBackRight;
        private bool obstacleDownForwardLeft, obstacleDownForwardRight, obstacleDownBackLeft, obstacleDownBackRight;
        private bool isEscapingAfterFlash = false;
        private float escapeStartTime;
        private float escapeDuration = 2.5f;
        private Vector3 escapeDirection;

        // mind control stuff
        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 3.5f;
        private bool mindControlFlashAttacking = false;
        private Transform fallbackTarget;
        private bool mindControlFlashDebounce = false;

        private enum PatrolDirection
        {
            Up,
            Down,
            Left,
            Right,
            Forward,
            Backward,
            UpForward,
            UpBackward,
            DownForward,
            DownBackward,
            LeftUp,
            RightUp,
            LeftDown,
            RightDown
        }

        private PatrolDirection lastPatrolDirection = PatrolDirection.Up;

        private Vector3 swingStartDir;
        private Vector3 swingEndDir;
        private float swingStartTime;
        private float swingDuration = 1.2f;
        private bool isSwingingTurn;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 30f;
            base.Start();

            rb = GetComponent<Rigidbody>();
            audioSource = GetComponent<AudioSource>();
            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            if (rb != null)
            {
                rb.freezeRotation = true;
            }

            lastStateChangeTime = Time.time;
            SetRandomPatrolTarget();

            flashEffect = transform.GetChild(1).GetComponent<ParticleSystem>();

            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (flashLight != null)
                flashLight.enabled = false;

            // where the mind control camera sits
            cameraDistance = 8f;
            cameraHeight = 1f;

            // something to look at when theres nothing to look at
            fallbackTarget = new GameObject("CityScannerFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);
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

            cameraPitch = Mathf.Clamp(cameraPitch, minPitch, maxPitch);

            CalculateTargetCameraPosition();

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 0.5f, 4f, 12f);
            }
        }

        private void HandleMindControlInput()
        {
            if (!mindControl) return;
            if (isDoingFlashAttack) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;

            Vector3 movementInput = Vector3.zero;

            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;
            if (keyboard.spaceKey.isPressed) movementInput.y += 1f;
            if (keyboard.leftCtrlKey.isPressed) movementInput.y -= 1f;

            mindControlMovementInput = movementInput.normalized;

            bool isShiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

            if (mindControlMovementInput.magnitude > 0.1f)
            {
                if (isShiftHeld)
                {
                    currentState = State.Chasing;
                    mindControlSpeed = chaseSpeed;
                }
                else
                {
                    currentState = State.Patrol;
                    mindControlSpeed = patrolSpeed;
                }
            }
            else if (!isDoingFlashAttack)
            {
                currentState = State.Idle;
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlFlashAttacking = mouse.leftButton.isPressed;

                if (mindControlFlashAttacking && !mindControlFlashDebounce)
                {
                    mindControlFlashDebounce = true;
                    currentState = State.FlashAttack;
                    StartNamedCoroutine("FlashAttack", PerformFlashAttack());
                }
                else if (!mindControlFlashAttacking)
                {
                    mindControlFlashDebounce = false;
                }
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl) return;
            if (isDoingFlashAttack) return;

            if (mindControlMovementInput.magnitude > 0.1f && mindControlCamera != null)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;
                Vector3 cameraUp = mindControlCamera.transform.up;

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x +
                                       cameraUp * mindControlMovementInput.y);

                Vector3 direction = worldMovement.normalized;

                if (obstacleFront && Vector3.Dot(direction, transform.forward) > 0)
                {
                    if (!obstacleLeft && !obstacleUpLeft)
                    {
                        direction = (-transform.right * 0.7f + -transform.forward * 0.5f).normalized;
                    }
                    else if (!obstacleRight && !obstacleUpRight)
                    {
                        direction = (transform.right * 0.7f + -transform.forward * 0.5f).normalized;
                    }
                    else
                    {
                        direction = -transform.forward;
                    }
                }

                SmoothMoveTowards(direction, mindControlSpeed);

                if (worldMovement.sqrMagnitude > 0.01f)
                {
                    Vector3 horizontalMovement = new Vector3(worldMovement.x, 0, worldMovement.z);
                    if (horizontalMovement.sqrMagnitude > 0.01f)
                    {
                        ManualLookAt(transform.position + horizontalMovement.normalized * 2f, turnSpeed);
                    }
                }
            }
        }

        private Transform FindNearestGNPCForAttack()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;
            float flashAttackRangeSqr = flashAttackRange * flashAttackRange;

            for (int i = 0; i < GNPC.TargetableNPCs.Count; i++)
            {
                var npc = GNPC.TargetableNPCs[i];
                if (npc == null || npc.IsDead || npc == this) continue;

                float distSqr = (npc.transform.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < flashAttackRangeSqr)
                {
                    minDistSqr = distSqr;
                    nearest = npc.transform;
                }
            }

            return nearest;
        }

        protected override void OnDestroy()
        {
            if (fallbackTarget != null)
            {
                Destroy(fallbackTarget.gameObject);
            }
            base.OnDestroy();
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
        }

        protected override void Update()
        {
            base.Update();
            if (isDead) return;

            if (HoldsNetworkedFlight(rb)) return;

            if (rb != null && !rb.freezeRotation)
                rb.freezeRotation = true;

            ScanForObstacles();

            if (mindControl)
            {
                HandleMindControlMovement();

                // something to look at when theres nothing to look at
                if (mindControlCamera != null)
                {
                    Vector3 forwardPosition = transform.position + transform.forward * 8f;
                    if (fallbackTarget != null)
                    {
                        fallbackTarget.position = forwardPosition;
                        player = fallbackTarget;
                    }
                }

                // driver wants to zap something
                if (mindControlFlashAttacking)
                {
                    var nearestGNPC = FindNearestGNPCForAttack();
                    if (nearestGNPC != null)
                    {
                        player = nearestGNPC;
                    }
                }

                // what state are we in while someone's driving
                HandleState(0f);
                PlayRandomSounds();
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

            if (Time.time >= individualTargetCheckTime)
            {
                player = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            float distanceToPlayer = GetDistanceToPlayer();

            UpdateState(distanceToPlayer);
            HandleState(distanceToPlayer);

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
        }

        private void ScanForObstacles()
        {
            float rayLength = 3.5f;
            Vector3 origin = transform.position;
            Vector3 forward = transform.forward;
            Vector3 left = -transform.right;
            Vector3 right = transform.right;
            Vector3 up = Vector3.up;
            Vector3 down = Vector3.down;
            Vector3 back = -transform.forward;

            obstacleFront = Physics.Raycast(origin, forward, rayLength, groundLayer);
            obstacleLeft = Physics.Raycast(origin, left, rayLength * 0.75f, groundLayer);
            obstacleRight = Physics.Raycast(origin, right, rayLength * 0.75f, groundLayer);
            obstacleUp = Physics.Raycast(origin, up, rayLength * 0.75f, groundLayer);
            obstacleDown = Physics.Raycast(origin, down, rayLength * 0.75f, groundLayer);
            obstacleBack = Physics.Raycast(origin, back, rayLength * 0.75f, groundLayer);

            obstacleUpLeft = Physics.Raycast(origin, (up + left).normalized, rayLength * 0.6f, groundLayer);
            obstacleUpRight = Physics.Raycast(origin, (up + right).normalized, rayLength * 0.6f, groundLayer);
            obstacleDownLeft = Physics.Raycast(origin, (down + left).normalized, rayLength * 0.6f, groundLayer);
            obstacleDownRight = Physics.Raycast(origin, (down + right).normalized, rayLength * 0.6f, groundLayer);

            obstacleForwardLeft = Physics.Raycast(origin, (forward + left).normalized, rayLength * 0.8f, groundLayer);
            obstacleForwardRight = Physics.Raycast(origin, (forward + right).normalized, rayLength * 0.8f, groundLayer);
            obstacleBackLeft = Physics.Raycast(origin, (back + left).normalized, rayLength * 0.8f, groundLayer);
            obstacleBackRight = Physics.Raycast(origin, (back + right).normalized, rayLength * 0.8f, groundLayer);

            obstacleUpForward = Physics.Raycast(origin, (up + forward).normalized, rayLength * 0.7f, groundLayer);
            obstacleUpBack = Physics.Raycast(origin, (up + back).normalized, rayLength * 0.7f, groundLayer);
            obstacleDownForward = Physics.Raycast(origin, (down + forward).normalized, rayLength * 0.7f, groundLayer);
            obstacleDownBack = Physics.Raycast(origin, (down + back).normalized, rayLength * 0.7f, groundLayer);

            obstacleUpForwardLeft = Physics.Raycast(origin, (up + forward + left).normalized, rayLength * 0.5f, groundLayer);
            obstacleUpForwardRight = Physics.Raycast(origin, (up + forward + right).normalized, rayLength * 0.5f, groundLayer);
            obstacleUpBackLeft = Physics.Raycast(origin, (up + back + left).normalized, rayLength * 0.5f, groundLayer);
            obstacleUpBackRight = Physics.Raycast(origin, (up + back + right).normalized, rayLength * 0.5f, groundLayer);

            obstacleDownForwardLeft = Physics.Raycast(origin, (down + forward + left).normalized, rayLength * 0.5f, groundLayer);
            obstacleDownForwardRight = Physics.Raycast(origin, (down + forward + right).normalized, rayLength * 0.5f, groundLayer);
            obstacleDownBackLeft = Physics.Raycast(origin, (down + back + left).normalized, rayLength * 0.5f, groundLayer);
            obstacleDownBackRight = Physics.Raycast(origin, (down + back + right).normalized, rayLength * 0.5f, groundLayer);
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GTPlayer.Instance != null && GlobalGorillaTransform != null)
                sharedPotentialTargets.Add(GlobalGorillaTransform);

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = GNPC.FindTargets();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead) continue;
                if (npc is ClassicScientist sci && !sci.IsDead)
                    sharedPotentialTargets.Add(sci.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private Transform FindNearestTarget()
        {
            if (mindControl && fallbackTarget != null)
            {
                return fallbackTarget;
            }

            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;
            float now = Time.time;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                if (ignoredTargets.TryGetValue(target, out float ignoreUntil) && now < ignoreUntil)
                    continue;

                float distSqr = (target.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < detectRange * detectRange)
                {
                    minDistSqr = distSqr;
                    nearest = target;
                }
            }
            return nearest;
        }

        private float GetDistanceToPlayer()
        {
            return player != null ? Vector3.Distance(transform.position, player.position) : float.MaxValue;
        }

        private void UpdateState(float distanceToPlayer)
        {
            if (mindControl) return; // no state changes while someone's driving

            previousState = currentState;
            State newState = currentState;

            switch (currentState)
            {
                case State.Idle:
                    if (player != null && CanSeePlayer() && distanceToPlayer <= detectRange)
                        newState = State.Alert;
                    else if (Time.time - lastStateChangeTime > patrolChangeInterval)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (player != null && CanSeePlayer() && distanceToPlayer <= detectRange)
                        newState = State.Alert;
                    else if (Time.time - lastStateChangeTime > patrolChangeInterval)
                        SetRandomPatrolTarget();
                    break;

                case State.Alert:
                    if (player == null || distanceToPlayer > loseTargetRange)
                        newState = State.Patrol;
                    else if (distanceToPlayer <= flashAttackRange && Time.time - lastFlashTime > flashCooldown * 1.5f && UnityEngine.Random.value < 0.3f)
                        newState = State.FlashAttack;
                    else if (distanceToPlayer <= detectRange * 0.7f)
                        newState = State.Chasing;
                    break;

                case State.Chasing:
                    if (player == null || distanceToPlayer > loseTargetRange)
                        newState = State.Patrol;
                    else if (distanceToPlayer <= flashAttackRange && Time.time - lastFlashTime > flashCooldown * 1.5f && UnityEngine.Random.value < 0.3f)
                        newState = State.FlashAttack;
                    break;

                case State.FlashAttack:
                    if (player == null || distanceToPlayer > loseTargetRange)
                        newState = State.Patrol;
                    else
                        newState = State.Alert;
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
            lastStateChangeTime = Time.time;

            if (isDoingFlashAttack)
            {
                return;
            }

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Patrol:
                    if (!mindControl)
                        SetRandomPatrolTarget();
                    break;

                case State.FlashAttack:
                    StartNamedCoroutine("FlashAttack", PerformFlashAttack());
                    break;
            }
        }

        private void HandleState(float distanceToPlayer)
        {
            switch (currentState)
            {
                case State.Idle:
                    SetAnimation("Idle");
                    if (mindControl)
                    {
                    }
                    else
                    {
                        HoverInPlace();
                    }
                    break;

                case State.Patrol:
                    SetAnimation("Patrol");
                    if (mindControl)
                    {
                    }
                    else if (isEscapingAfterFlash)
                        EscapeFromTarget();
                    else
                        Patrol();
                    break;

                case State.Alert:
                    SetAnimation("Alert");
                    if (mindControl)
                    {
                    }
                    else
                    {
                        HoverNearPlayer();
                    }
                    break;

                case State.Chasing:
                    SetAnimation("Chase");
                    if (mindControl)
                    {
                        // HandleMindControlMovement does the flying. four times. i counted
                    }
                    else
                    {
                        ChasePlayer();
                    }
                    break;

                case State.FlashAttack:
                    SetAnimation("FlashAttack");
                    if (!mindControl)
                    {
                        HoverNearPlayer();
                    }
                    break;

                case State.Dead:
                    SetAnimation("Dead");
                    break;
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void EscapeFromTarget()
        {
            if (player == null)
            {
                isEscapingAfterFlash = false;
                return;
            }

            if (Time.time - escapeStartTime < escapeDuration)
            {
                Vector3 awayDir = (transform.position - player.position).normalized;
                Vector3 bestDir = FindBestEscapeDirection(awayDir);

                SmoothMoveTowards(bestDir, patrolSpeed * 1.2f);
                ManualLookAt(transform.position + bestDir * 2f, turnSpeed);

                if (IsDirectionBlocked(bestDir))
                {
                    bestDir = FindBestEscapeDirection(Vector3.up);
                    SmoothMoveTowards(bestDir, patrolSpeed);
                }
            }
            else
            {
                isEscapingAfterFlash = false;
                SetRandomPatrolTarget();
                lastStateChangeTime = Time.time;
            }
        }

        private Vector3 FindBestEscapeDirection(Vector3 desiredDir)
        {
            Vector3[] testDirs = new Vector3[]
            {
        desiredDir,
        Vector3.up,
        Vector3.down,
        transform.right,
        -transform.right,
        transform.forward,
        -transform.forward
            };

            foreach (var dir in testDirs)
            {
                if (!IsDirectionBlocked(dir))
                    return dir.normalized;
            }
            return Vector3.up;
        }

        private bool IsDirectionBlocked(Vector3 dir)
        {
            float rayLen = 2.5f;
            return Physics.Raycast(transform.position, dir.normalized, rayLen, groundLayer);
        }

        private void SetRandomPatrolTarget()
        {
            PatrolDirection[] directions = (PatrolDirection[])Enum.GetValues(typeof(PatrolDirection));
            PatrolDirection dir;
            do
            {
                dir = directions[UnityEngine.Random.Range(0, directions.Length)];
            } while (dir == lastPatrolDirection);

            lastPatrolDirection = dir;

            swingStartDir = patrolDirectionVector.normalized;
            swingEndDir = GetDirectionVector(dir).normalized;
            swingStartTime = Time.time;
            isSwingingTurn = true;
        }

        private void Patrol()
        {
            Vector3 moveDir;

            if (isSwingingTurn)
            {
                float t = Mathf.Clamp01((Time.time - swingStartTime) / swingDuration);
                patrolDirectionVector = Vector3.Slerp(swingStartDir, swingEndDir, t);

                if (t >= 1f)
                    isSwingingTurn = false;
            }

            moveDir = patrolDirectionVector;

            if (IsDirectionBlocked(moveDir))
            {
                moveDir = FindBestEscapeDirection(moveDir);
                SetRandomPatrolTarget();
                lastStateChangeTime = Time.time;
            }

            SmoothMoveTowards(moveDir, patrolSpeed);

            if (Time.time - lastStateChangeTime > patrolChangeInterval)
            {
                SetRandomPatrolTarget();
                lastStateChangeTime = Time.time;
            }

            ManualLookAt(transform.position + moveDir * 2f, turnSpeed * 0.5f);
        }

        private void HoverInPlace()
        {
            rb.velocity = Vector3.Lerp(rb.velocity, Vector3.zero, Time.deltaTime * 5f);
        }

        private Vector3 hoverOffset;
        private float hoverUpdateTimer;

        private void HoverNearPlayer()
        {
            if (player == null) return;
            MoveNearPlayer(false);
        }

        private Vector3 chaseOffset;
        private float chaseUpdateTimer;

        private void ChasePlayer()
        {
            if (player == null) return;
            MoveNearPlayer(true);
        }

        private void SmoothMoveTowards(Vector3 direction, float speed)
        {
            if (obstacleFront)
            {
                if (!obstacleLeft && !obstacleUpLeft)
                {
                    direction = -transform.right * 0.7f + -transform.forward * 0.5f;
                }
                else if (!obstacleRight && !obstacleUpRight)
                {
                    direction = transform.right * 0.7f + -transform.forward * 0.5f;
                }
                else
                {
                    direction = -transform.forward * 1.0f;
                }
            }
            if (obstacleUp)
            {
                direction += Vector3.down * 0.5f;
            }
            if (obstacleDown)
            {
                direction += Vector3.up * 0.5f;
            }
            if (obstacleBack)
            {
                direction += transform.forward * 0.5f;
            }

            Vector3 desiredVelocity = direction.normalized * speed;
            desiredVelocity = new Vector3(desiredVelocity.x, Mathf.Clamp(desiredVelocity.y, -2f, 2f), desiredVelocity.z);
            rb.velocity = Vector3.Lerp(rb.velocity, desiredVelocity, Time.deltaTime * 4f);
        }

        private bool CanSeePlayer()
        {
            if (player == null) return false;
            float distance = Vector3.Distance(transform.position, player.position);
            Vector3 directionToPlayer = (player.position - transform.position).normalized;
            float angle = Vector3.Angle(transform.forward, directionToPlayer);
            if (Physics.Raycast(transform.position, directionToPlayer, distance, groundLayer))
                return false;
            return distance <= detectRange && angle < 120f;
        }

        public bool isDoingFlashAttack = false;

        protected internal override float PossessedAttackInterval => .1f;
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || isDoingFlashAttack) return false;
            StartNamedCoroutine("FlashAttack", PerformFlashAttack());
            return true;
        }

        private IEnumerator PerformFlashAttack()
        {
            lastFlashTime = Time.time;
            isDoingFlashAttack = true;
            Camera cam = this.gameObject.GetComponentInChildren<Camera>();
            yield return new WaitForSeconds(2f);
            cam.enabled = true;

            // make a empty render texture to avoid screen being overwritten
            cam.targetTexture = new RenderTexture(256, 256, 16);

            bool isGP = mindControl || isBeingMindControlled || !player ? false : player.transform.root == GorillaTagger.Instance.transform.root;
            bool canSeeName = isGP && Vector3.Dot(transform.forward, -GorillaTagger.Instance.bodyCollider.transform.forward) > 0.5f;

            string visibleName = canSeeName
                ? TextVisibilityUtil.GetVisibleText(cam, GorillaTagger.Instance.offlineVRRig.playerText1)
                : string.Empty;

            Task photoTask = Plugin.TakePhotoAsync(
                cam,
                BepInEx.Paths.BepInExRootPath + "/Photos/CityScannerPhoto_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png",
                true,
                visibleName
            );

            yield return new WaitUntil(() => photoTask.IsCompleted);
            cam.enabled = false;
            StartCoroutine(FlashAllCameras(0.8f));
            GPhys.PhysNetwork.NpcParticleRelay.Play(this, flashEffect);
            PlaySound(flashSounds);

            isDoingFlashAttack = false;

            if (player != null && !mindControl && !isBeingMindControlled)
            {
                isEscapingAfterFlash = true;
                escapeStartTime = Time.time;
                escapeDirection = (transform.position - player.position).normalized;
                currentState = State.Patrol;
                lastStateChangeTime = Time.time;
            }
            else
            {
                currentState = State.Patrol;
            }

            yield return new WaitForSeconds(0.8f);
        }

        private IEnumerator FlashAllCameras(float duration)
        {
            var cameras = Camera.allCameras;
            var overlays = new GameObject[cameras.Length];

            for (int i = 0; i < cameras.Length; i++)
            {
                var cam = cameras[i];

                var overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
                overlay.name = "FlashOverlay";
                overlay.transform.SetParent(cam.transform);
                overlay.transform.localPosition = new Vector3(0, 0, 0.5f);
                overlay.transform.localRotation = Quaternion.identity;
                overlay.transform.localScale = new Vector3(3f, 3f, 1f);

                Destroy(overlay.GetComponent<Collider>());

                var mat = new Material(Shader.Find("GUI/Text Shader"));
                mat.color = new Color(1f, 1f, 1f, 1f);
                overlay.GetComponent<MeshRenderer>().material = mat;

                overlays[i] = overlay;

                StartCoroutine(FadeOutOverlay(mat, duration));
            }

            yield return new WaitForSeconds(duration);

            for (int i = 0; i < overlays.Length; i++)
            {
                if (overlays[i] != null)
                    Destroy(overlays[i]);
            }
        }

        private IEnumerator FadeOutOverlay(Material mat, float duration)
        {
            float startTime = Time.time;
            while (Time.time - startTime < duration)
            {
                float t = (Time.time - startTime) / duration;
                float alpha = Mathf.Lerp(1f, 0f, t);
                mat.color = new Color(1f, 1f, 1f, alpha);
                yield return null;
            }
        }

        private void SetAnimation(string animName)
        {
            if (animator != null)
            {
                animator.CrossFade("Patrol", 0.2f);
            }
        }

        private void PlaySound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip);
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > soundInterval && UnityEngine.Random.Range(0f, 1f) < 0.15f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            SetAnimation("Dead");
            PlaySound(deathSounds);

            Destroy(this.gameObject, 5f);

            /*if (bodyCollider != null) bodyCollider.enabled = true;
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.velocity = Vector3.zero;
                rb.freezeRotation = false;
                rb.AddForce(rb.velocity * 1.2f, ForceMode.Impulse);
            }*/
            // this.transform.Find("Falling").GetComponent<ParticleSystem>().Play();
        }

        public void OnCollisionEnter()
        {
            if (currentState != State.Dead)
                return;

            // this.transform.Find("HittingGround").SetParent(null);
            // this.transform.Find("HittingGround").GetComponent<ParticleSystem>().Play();

            Destroy(this.gameObject, 0.00001f);
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        private void MoveNearPlayer(bool isChasing)
        {
            if (player == null) return;

            bool isGP = player.transform.root == GorillaTagger.Instance.transform.root;
            Vector3 baseOffset = !isGP ? player.forward : GorillaTagger.Instance.bodyCollider.transform.forward * 1.2f;
            Vector3 targetPos = player.position + baseOffset;
            float lerpSpeed = isChasing ? 3.0f : 1.5f;
            float lookSpeed = isChasing ? turnSpeed * 0.8f : turnSpeed * 0.5f;

            Vector3 newPos = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * lerpSpeed);
            transform.position = newPos;

            ManualLookAt(player.position, lookSpeed);
        }

        private Vector3 patrolDirectionVector = Vector3.forward;

        private Vector3 GetDirectionVector(PatrolDirection dir)
        {
            switch (dir)
            {
                case PatrolDirection.Up: return Vector3.up;
                case PatrolDirection.Down: return Vector3.down;
                case PatrolDirection.Left: return -transform.right;
                case PatrolDirection.Right: return transform.right;
                case PatrolDirection.Forward: return transform.forward;
                case PatrolDirection.Backward: return -transform.forward;
                case PatrolDirection.UpForward: return (Vector3.up + transform.forward).normalized;
                case PatrolDirection.UpBackward: return (Vector3.up - transform.forward).normalized;
                case PatrolDirection.DownForward: return (Vector3.down + transform.forward).normalized;
                case PatrolDirection.DownBackward: return (Vector3.down - transform.forward).normalized;
                case PatrolDirection.LeftUp: return (-transform.right + Vector3.up).normalized;
                case PatrolDirection.RightUp: return (transform.right + Vector3.up).normalized;
                case PatrolDirection.LeftDown: return (-transform.right + Vector3.down).normalized;
                case PatrolDirection.RightDown: return (transform.right + Vector3.down).normalized;
                default: return Vector3.forward;
            }
        }

        public void OnCollisionEnter(Collision collision)
        {
            if (isDead)
                return;

            // stuck? wiggle free
            if (collision == null) return;
            if (collision.gameObject.layer == groundLayer)
            {
                if (currentState == State.Patrol || currentState == State.Chasing)
                {
                    Vector3 escapeDirection = (transform.position - collision.transform.position).normalized;
                    SmoothMoveTowards(escapeDirection, patrolSpeed * 1.5f);
                    ManualLookAt(transform.position + escapeDirection * 2f, turnSpeed);
                    SetRandomPatrolTarget();
                    lastStateChangeTime = Time.time;
                }
            }
        }

        private void ManualLookAt(Vector3 targetPosition, float turnSpeed = 5f)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            if (direction.sqrMagnitude < 0.001f) return;

            Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * turnSpeed);
        }
    }
}
