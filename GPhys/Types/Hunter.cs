using GPhys.Abstracts;
using GPhys.Types;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types
{
    public class Hunter : GNPC
    {
        public override string NpcClass => "Combine";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Hunt,
            Chase,
            RangeAttack,
            MeleeAttack,
            ChargeAttack,
            Investigating,
            Dodge,
            Planting,
            Unplanting,
            Flinch,
            Dead
        }

        private enum Activity
        {
            Idle,
            Walk,
            Run,
            Charge,
            Strafe,
            RangeAttack,
            MeleeAttack,
            Flinch,
            Dodge,
            Plant,
            Unplant
        }

        private State currentState = State.Patrol;
        private State previousState;
        private Activity currentActivity = Activity.Idle;

        private const float SOURCE_TO_UNITY = 0.01905f;

        private const float HUNTER_GROUND_SPEED = 500f * SOURCE_TO_UNITY;
        private const float HUNTER_CHARGE_SPEED = 800f * SOURCE_TO_UNITY;
        private const float HUNTER_ACCELERATION = 600f * SOURCE_TO_UNITY;
        private const float HUNTER_DECELERATION = 800f * SOURCE_TO_UNITY;
        private const float HUNTER_MAX_YAW_SPEED = 95f;

        private const float HUNTER_FLECHETTE_MAX_RANGE = 36576f * SOURCE_TO_UNITY;
        private const float HUNTER_FLECHETTE_MIN_RANGE = 314f * SOURCE_TO_UNITY;
        private const float HUNTER_CHARGE_MIN_RANGE = 157f * SOURCE_TO_UNITY;
        private const float HUNTER_CHARGE_MAX_RANGE = 785f * SOURCE_TO_UNITY;
        private const float HUNTER_MELEE_RANGE = 128f * SOURCE_TO_UNITY;

        private const float HUNTER_DETECT_RANGE = 1524f * SOURCE_TO_UNITY;
        private const float HUNTER_LOSE_RANGE = 2362f * SOURCE_TO_UNITY;

        private const float HUNTER_FLECHETTE_DAMAGE = 45f;
        private const float HUNTER_CHARGE_DAMAGE = 60f;
        private const float HUNTER_MELEE_DAMAGE = 25f;

        private int volleyCount = 0;
        private int volleyMax = 3;
        private float volleyDelay = 0.1f;
        private float nextVolleyTime = 0f;

        private bool isPlanted = false;
        private float plantTime = 0.5f;
        private float unplantTime = 0.3f;

        private bool enableSquadShootDelay = true;
        private bool enableUnplantedShooting = false;

        private float eyeLockDuration = 0f;
        private float eyeLockEndTime = 0f;

        private float dodgeCooldown = 5f;
        private float lastDodgeTime = -100f;

        private float flinchCooldown = 2f;
        private float lastFlinchTime = -100f;
        private bool heavyDamageDetected = false;

        public float walkSpeed = HUNTER_GROUND_SPEED * 0.5f;
        public float runSpeed = HUNTER_GROUND_SPEED;
        public float chargeSpeed = HUNTER_CHARGE_SPEED;
        public float turnSpeed = HUNTER_MAX_YAW_SPEED;
        public float acceleration = HUNTER_ACCELERATION;
        public float deceleration = HUNTER_DECELERATION;

        public float detectionRange = HUNTER_DETECT_RANGE;
        public float loseTargetRange = HUNTER_LOSE_RANGE;

        public float flechetteRange = HUNTER_FLECHETTE_MAX_RANGE;
        public float flechetteMinRange = HUNTER_FLECHETTE_MIN_RANGE;
        public float chargeRange = HUNTER_CHARGE_MAX_RANGE;
        public float chargeMinRange = HUNTER_CHARGE_MIN_RANGE;
        public float meleeRange = HUNTER_MELEE_RANGE;

        public float flechetteDamage = HUNTER_FLECHETTE_DAMAGE;
        public float chargeDamage = HUNTER_CHARGE_DAMAGE;
        public float meleeDamage = HUNTER_MELEE_DAMAGE;

        public float flechetteCooldown = 3.5f; 
        public float chargeCooldown = 8f;
        public float meleeCooldown = 1.5f;

        public float avoidanceRange = 314f * SOURCE_TO_UNITY;
        public float avoidanceForce = 524f * SOURCE_TO_UNITY;
        public LayerMask obstacleLayer;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public Transform flechetteOrigin;
        public Transform leftEye;
        public Transform rightEye;
        public ParticleSystem chargeEffect;
        public ParticleSystem muzzleFlash;
        public ParticleSystem bloodEffect;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] chargeSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] footstepSounds;
        public AudioClip flechetteFireSound;

        public string idleAnim = "vj_hunter_z_Hunter_Reference_skeleton_idle1";
        public string walkAnim = "vj_hunter_z_Hunter_Reference_skeleton_a_walkN";
        public string runAnim = "vj_hunter_z_Hunter_Reference_skeleton_a_canterN";
        public string chargeStartAnim = "vj_hunter_z_Hunter_Reference_skeleton_charge_start";
        public string chargeLoopAnim = "vj_hunter_z_Hunter_Reference_skeleton_charge_loop";
        public string chargeCrashAnim = "vj_hunter_z_Hunter_Reference_skeleton_charge_crash";
        public string rangeAttackAnim = "vj_hunter_z_Hunter_Reference_skeleton_rangeattack2";
        public string meleeAttackAnim = "vj_hunter_z_Hunter_Reference_skeleton_meleeattack1";
        public string flinchAnim = "vj_hunter_z_Hunter_Reference_skeleton_flinch_01";
        public string dodgeAnim = "vj_hunter_z_Hunter_Reference_skeleton_dodge_l";

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolDestination;
        private Vector3 investigatePosition;
        private bool canSeeTarget = false;

        private Vector3 goalDirection = Vector3.zero;
        private Vector3 currentVelocity = Vector3.zero;
        private float currentSpeed = 0f;
        private float goalSpeed = 0f;
        private float currentYaw = 0f;
        private float goalYaw = 0f;

        private bool isAttacking = false;
        private bool isCharging = false;
        private bool isMeleeing = false;
        private bool isDodging = false;
        private bool isFlinching = false;
        private bool shootingDisabled = false;

        private float lastFlechetteTime = -100f;
        private float lastChargeTime = -100f;
        private float lastMeleeTime = -100f;
        private float lastFootstepTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float investigateTimer = 0f;
        private float stuckTimer = 0f;

        private Vector3 lastPosition;
        private string currentAnimationState = "";
        private bool isMoving = false;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float flechetteRangeSqr;
        private float flechetteMinRangeSqr;
        private float chargeRangeSqr;
        private float chargeMinRangeSqr;
        private float meleeRangeSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.4f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.6f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        protected override void Start()
        {
            maxHealth = 210f;
            base.Start();

            InitializeComponents();
            InitializeCachedValues();
            InitializeMovement();
            StartPatrol();

            if (obstacleLayer == 0)
                obstacleLayer = groundLayer;

            if (Plugin.Instance.HunterCounterpart != null)
                this.RagdollCounterpart = Plugin.Instance.HunterCounterpart;

            individualTargetCheckTime = Time.time + Random.Range(0f, individualTargetCheckInterval);
        }

        private void InitializeComponents()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            if (flechetteOrigin == null)
                flechetteOrigin = FindBoneTransform("FlechetteOrigin") ?? transform;
            if (leftEye == null)
                leftEye = FindBoneTransform("LeftEye") ?? transform;
            if (rightEye == null)
                rightEye = FindBoneTransform("RightEye") ?? transform;

            if (rb != null)
            {
                rb.mass = 600f;
                rb.drag = 0.3f;
                rb.angularDrag = 2f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            }

            if (audioSource != null)
            {
                audioSource.spatialBlend = 1f;
                audioSource.minDistance = 6f;
                audioSource.maxDistance = 50f;
                audioSource.rolloffMode = AudioRolloffMode.Linear;
            }
        }

        private void InitializeCachedValues()
        {
            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            flechetteRangeSqr = flechetteRange * flechetteRange;
            flechetteMinRangeSqr = flechetteMinRange * flechetteMinRange;
            chargeRangeSqr = chargeRange * chargeRange;
            chargeMinRangeSqr = chargeMinRange * chargeMinRange;
            meleeRangeSqr = meleeRange * meleeRange;
        }

        private void InitializeMovement()
        {
            currentVelocity = Vector3.zero;
            currentSpeed = 0f;
            goalSpeed = 0f;
            currentYaw = transform.eulerAngles.y;
            goalYaw = currentYaw;
            lastPosition = transform.position;
            lastStateChangeTime = Time.time;
        }

        private void StartPatrol()
        {
            SetRandomPatrolDestination();
            ChangeState(State.Patrol);
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateEyes();
            UpdateAudio();
            CheckIfStuck();
        }

        public override void FixedUpdate()
        {
            if (isDead)
                return;

            base.FixedUpdate();
            UpdateSourceEngineMovement();
        }
        static readonly int LocomotionHash = Animator.StringToHash("Locomotion");
        private void UpdateAnimation()
        {
            if (animator == null) return;

            Vector3 localVel = transform.InverseTransformDirection(rb.linearVelocity);
            float speed = rb.linearVelocity.magnitude;

            animator.SetFloat("MoveX", localVel.x);
            animator.SetFloat("MoveZ", localVel.z);
            animator.SetFloat("Speed", speed / runSpeed);

            if (speed > 0.2f
                && currentAnimationState != "vj_hunter_z_Hunter_Reference_skeleton_charge_crash"
                && !string.IsNullOrEmpty(currentAnimationState)
                && animator.GetCurrentAnimatorStateInfo(0).fullPathHash != LocomotionHash)
            {
                animator.Play(LocomotionHash, 0, 0f);
            }
        }

        #region Target Detection

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval)
                return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
                sharedPotentialTargets.Add(GlobalGorillaTransform);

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
                if (npc == null || npc.IsDead || npc is Hunter)
                    continue;

                if (!npc.isNPCTypeThis("Combine"))
                    sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime)
                return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistanceSqr = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr > detectRangeSqr)
                    continue;

                if (CanSeeTarget(target) && distSqr < closestDistanceSqr)
                {
                    closestDistanceSqr = distSqr;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;

                    if (currentState == State.Idle || currentState == State.Patrol || currentState == State.Investigating)
                    {
                        ChangeState(State.Alert);
                        PlaySound(alertSounds);
                    }
                }
                else
                {
                    lastKnownTargetPosition = bestTarget.position;
                }
                canSeeTarget = true;
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    canSeeTarget = false;
                    investigatePosition = lastKnownTargetPosition;
                    currentTarget = null;
                    if (currentState != State.Investigating)
                        ChangeState(State.Investigating);
                }
                else
                {
                    canSeeTarget = CanSeeTarget(currentTarget);
                    if (canSeeTarget)
                        lastKnownTargetPosition = currentTarget.position;
                }
            }
            else
            {
                canSeeTarget = false;
            }
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null)
                return false;

            Vector3 dirToTarget = (target.position - transform.position).normalized;
            float distance = Vector3.Distance(transform.position, target.position);

            return !Physics.Raycast(transform.position + Vector3.up * 0.5f, dirToTarget, distance - 0.5f, obstacleLayer);
        }

        #endregion

        #region State Management

        private void UpdateState()
        {
            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            if (isDodging || isFlinching)
                return;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > 5f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (Vector3.Distance(transform.position, patrolDestination) < 3f)
                        SetRandomPatrolDestination();
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Investigating;
                    else if (timeSinceStateChange > 1.5f)
                        newState = State.Hunt;
                    break;

                case State.Hunt:
                case State.Chase:
                    if (currentTarget == null)
                    {
                        newState = State.Investigating;
                    }
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;

                        if (distSqr <= meleeRangeSqr && CanMeleeAttack())
                        {
                            newState = State.MeleeAttack;
                        }
                        else if (CanChargeAttack() && distSqr <= chargeRangeSqr && distSqr >= chargeMinRangeSqr)
                        {
                            bool canFlechette = CanFlechetteAttack() && distSqr <= flechetteRangeSqr && distSqr >= flechetteMinRangeSqr;
                            if (canFlechette)
                            {
                                if (Random.value < 0.5f)
                                    newState = State.ChargeAttack;
                                else
                                    newState = State.RangeAttack;
                            }
                            else
                            {
                                newState = State.ChargeAttack;
                            }
                        }
                        else if (CanFlechetteAttack() && distSqr <= flechetteRangeSqr && distSqr >= flechetteMinRangeSqr)
                        {
                            newState = State.RangeAttack;
                        }
                    }
                    break;

                case State.RangeAttack:
                case State.ChargeAttack:
                case State.MeleeAttack:
                    if (!isAttacking && !isCharging && !isMeleeing)
                        newState = currentTarget != null ? State.Chase : State.Investigating;
                    break;

                case State.Investigating:
                    investigateTimer -= Time.deltaTime;
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (investigateTimer <= 0f || Vector3.Distance(transform.position, investigatePosition) < 2f)
                        newState = State.Patrol;
                    break;

                case State.Planting:
                    if (timeSinceStateChange >= plantTime)
                    {
                        isPlanted = true;
                        newState = previousState;
                    }
                    break;

                case State.Unplanting:
                    if (timeSinceStateChange >= unplantTime)
                    {
                        isPlanted = false;
                        newState = previousState;
                    }
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("AttackSequence");
            StopNamedCoroutine("ChargeAttack");
            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("DodgeSequence");
            StopNamedCoroutine("FlinchSequence");

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            isAttacking = false;
            isCharging = false;
            isMeleeing = false;

            switch (currentState)
            {
                case State.Idle:
                    goalSpeed = 0f;
                    break;

                case State.Patrol:
                    SetRandomPatrolDestination();
                    break;

                case State.Alert:
                    goalSpeed = 0f;
                    break;

                case State.Hunt:
                case State.Chase:
                    break;

                case State.RangeAttack:
                    if (!isPlanted && !enableUnplantedShooting)
                        ChangeState(State.Planting);
                    else
                        StartNamedCoroutine("AttackSequence", PerformFlechetteAttack());
                    break;

                case State.MeleeAttack:
                    StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
                    break;

                case State.ChargeAttack:
                    StartNamedCoroutine("ChargeAttack", PerformChargeAttack());
                    break;

                case State.Investigating:
                    investigateTimer = 8f;
                    break;

                case State.Dodge:
                    StartNamedCoroutine("DodgeSequence", PerformDodge());
                    break;

                case State.Flinch:
                    StartNamedCoroutine("FlinchSequence", PerformFlinch());
                    break;
            }
        }

        #endregion

        #region Source Engine Movement

        private void UpdateSourceEngineMovement()
        {
            if (rb == null || isDead || isDodging || isFlinching)
                return;

            CalculateMovementGoals();
            UpdateSourceEngineYaw();
            UpdateSourceEngineSpeed();
            ApplySourceEngineVelocity();

            isMoving = currentSpeed > 0.5f;
        }

        private void CalculateMovementGoals()
        {
            Vector3 goalDir = Vector3.zero;
            float targetSpeed = 0f;

            switch (currentState)
            {
                case State.Idle:
                    targetSpeed = 0f;
                    break;

                case State.Patrol:
                    goalDir = (patrolDestination - transform.position).normalized;
                    targetSpeed = walkSpeed;
                    break;

                case State.Alert:
                    targetSpeed = 0f;
                    if (currentTarget != null)
                    {
                        Vector3 dirToTarget = (currentTarget.position - transform.position).normalized;
                        goalYaw = Mathf.Atan2(dirToTarget.x, dirToTarget.z) * Mathf.Rad2Deg;
                    }
                    break;

                case State.Hunt:
                case State.Chase:
                    goalDir = CalculateCombatMovementDirection();
                    targetSpeed = GetCombatSpeed();
                    break;

                case State.RangeAttack:
                    if (isPlanted)
                    {
                        targetSpeed = 0f;
                        if (currentTarget != null)
                        {
                            Vector3 dirToTarget = (currentTarget.position - transform.position).normalized;
                            goalYaw = Mathf.Atan2(dirToTarget.x, dirToTarget.z) * Mathf.Rad2Deg;
                        }
                    }
                    else
                    {
                        goalDir = CalculateStrafingDirection();
                        targetSpeed = walkSpeed * 0.5f;
                    }
                    break;

                case State.ChargeAttack:
                    if (isCharging && currentTarget != null)
                    {
                        goalDir = (currentTarget.position - transform.position).normalized;
                        targetSpeed = chargeSpeed;
                    }
                    else
                    {
                        targetSpeed = 0f;
                    }
                    break;

                case State.MeleeAttack:
                    targetSpeed = 0f;
                    break;

                case State.Investigating:
                    goalDir = (investigatePosition - transform.position).normalized;
                    targetSpeed = walkSpeed;
                    break;

                case State.Planting:
                case State.Unplanting:
                    targetSpeed = 0f;
                    break;
            }

            if (goalDir != Vector3.zero)
            {
                goalDir.y = 0;
                goalDirection = goalDir;
                goalYaw = Mathf.Atan2(goalDir.x, goalDir.z) * Mathf.Rad2Deg;
            }

            goalSpeed = targetSpeed;
        }

        private Vector3 CalculateCombatMovementDirection()
        {
            if (currentTarget == null)
                return Vector3.zero;

            Vector3 toTarget = currentTarget.position - transform.position;
            toTarget.y = 0;
            float distance = toTarget.magnitude;

            if (distance > flechetteRange * 0.7f)
            {
                return toTarget.normalized;
            }
            else if (distance < flechetteMinRange * 1.2f)
            {
                return -toTarget.normalized;
            }
            else
            {
                Vector3 strafe = Vector3.Cross(toTarget.normalized, Vector3.up);
                return strafe * (Random.value > 0.5f ? 1f : -1f);
            }
        }

        private Vector3 CalculateStrafingDirection()
        {
            if (currentTarget == null)
                return Vector3.zero;

            Vector3 toTarget = currentTarget.position - transform.position;
            toTarget.y = 0;

            Vector3 strafe = Vector3.Cross(toTarget.normalized, Vector3.up);
            return strafe * (Random.value > 0.5f ? 1f : -1f);
        }

        private float GetCombatSpeed()
        {
            if (currentTarget == null)
                return walkSpeed;

            float distance = Vector3.Distance(transform.position, currentTarget.position);

            if (distance > flechetteRange * 0.7f)
                return runSpeed;
            else if (distance < flechetteMinRange * 1.2f)
                return walkSpeed;
            else
                return runSpeed * 0.7f;
        }

        private void UpdateSourceEngineYaw()
        {
            float yawDiff = Mathf.DeltaAngle(currentYaw, goalYaw);
            float maxYawSpeed = GetMaxYawSpeed();

            float smoothTime = 0.18f;       
            float velocity = 0f;
            currentYaw = Mathf.SmoothDampAngle(currentYaw, goalYaw, ref velocity, smoothTime, maxYawSpeed, Time.fixedDeltaTime);

            transform.rotation = Quaternion.Euler(0, currentYaw, 0);
        }

        private float GetMaxYawSpeed()
        {
            switch (currentState)
            {
                case State.RangeAttack:
                    return isPlanted ? 0f : turnSpeed * 0.5f;
                case State.Alert:
                    return turnSpeed * 0.5f;
                case State.ChargeAttack:
                    return isCharging ? 5f : turnSpeed;
                default:
                    return turnSpeed;
            }
        }

        private void UpdateSourceEngineSpeed()
        {
            float smoothTime = 0.22f; 
            float velocity = 0f;
            currentSpeed = Mathf.SmoothDamp(currentSpeed, goalSpeed, ref velocity, smoothTime, float.MaxValue, Time.fixedDeltaTime);
            currentSpeed = Mathf.Max(0f, currentSpeed);
            currentVelocity = goalDirection * currentSpeed;
        }

        private void ApplySourceEngineVelocity()
        {
            Vector3 finalVelocity = new Vector3(currentVelocity.x, rb.velocity.y, currentVelocity.z);
            Vector3 avoidanceForceVec = CalculateAvoidanceForce();
            finalVelocity += avoidanceForceVec;

            rb.velocity = finalVelocity;
        }

        private Vector3 CalculateAvoidanceForce()
        {
            Vector3 avoidanceForceVec = Vector3.zero;

            Vector3[] directions = {
                transform.forward,
                transform.forward + transform.right * 0.5f,
                transform.forward - transform.right * 0.5f,
                transform.right,
                -transform.right
            };

            foreach (Vector3 direction in directions)
            {
                if (Physics.Raycast(transform.position + Vector3.up * 0.5f, direction, out RaycastHit hit, avoidanceRange, obstacleLayer))
                {
                    Vector3 avoidDirection = Vector3.Reflect(direction, hit.normal);
                    float strength = (avoidanceRange - hit.distance) / avoidanceRange;
                    avoidanceForceVec += avoidDirection * strength * avoidanceForce * Time.fixedDeltaTime;
                }
            }

            return avoidanceForceVec;
        }

        private void CheckIfStuck()
        {
            float distanceMoved = Vector3.Distance(transform.position, lastPosition);

            if (distanceMoved < 0.1f && goalSpeed > 1f)
            {
                stuckTimer += Time.deltaTime;
                if (stuckTimer > 2f)
                {
                    Vector3 randomDirection = Random.insideUnitSphere;
                    randomDirection.y = 0;
                    randomDirection.Normalize();

                    rb.velocity = randomDirection * runSpeed + Vector3.up * 2f;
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

        #region State Handlers

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Patrol:
                case State.Hunt:
                case State.Chase:
                case State.Investigating:
                    UpdateAnimation();
                    break;

                case State.Idle:
                    PlayAnim(idleAnim);
                    break;

                case State.Alert:
                    PlayAnim(idleAnim);
                    if (currentTarget != null) LookAt(currentTarget.position, turnSpeed);
                    break;

                case State.RangeAttack:
                    PlayAnim(rangeAttackAnim);
                    break;

                case State.MeleeAttack:
                    PlayAnim(meleeAttackAnim);
                    break;

                case State.ChargeAttack:
                    if (isCharging)
                        PlayAnim(chargeLoopAnim);
                    else
                        PlayAnim(chargeStartAnim);
                    LookAt(currentTarget.position, turnSpeed);
                    break;

                case State.Dodge:
                    PlayAnim(dodgeAnim);
                    break;

                case State.Flinch:
                    PlayAnim(flinchAnim);
                    break;
            }
        }

        #endregion

        #region Combat

        private bool CanFlechetteAttack()
        {
            if (shootingDisabled || !canSeeTarget)
                return false;

            if (Time.time - lastFlechetteTime < flechetteCooldown)
                return false;

            if (enableSquadShootDelay)
            {
                int attackersInRange = CountRangedAttackers();
                if (attackersInRange > 2)
                    return Random.value < 0.3f;
            }

            return true;
        }

        private bool CanChargeAttack()
        {
            return Time.time - lastChargeTime >= chargeCooldown && canSeeTarget && isGrounded;
        }

        private bool CanMeleeAttack()
        {
            return Time.time - lastMeleeTime >= meleeCooldown && canSeeTarget && isGrounded;
        }

        private int CountRangedAttackers()
        {
            int count = 0;
            Collider[] nearby = Physics.OverlapSphere(transform.position, detectionRange);

            foreach (var col in nearby)
            {
                if (col.TryGetComponent<Hunter>(out var hunter))
                {
                    if (hunter != this && (hunter.currentState == State.RangeAttack || hunter.isAttacking))
                        count++;
                }
            }

            return count;
        }

        private IEnumerator PerformFlechetteAttack()
        {
            isAttacking = true;
            lastFlechetteTime = Time.time;

            LockBothEyes(2f);
            PlaySound(attackSounds);

            yield return new WaitForSeconds(0.3f);

            BeginVolley(4, Time.time); 

            while (volleyCount < volleyMax && currentTarget != null)
            {
                if (Time.time >= nextVolleyTime)
                {
                    FireFlechette();
                    volleyCount++;
                    nextVolleyTime = Time.time + volleyDelay;
                }
                yield return null;
            }

            volleyCount = 0;
            yield return new WaitForSeconds(0.5f);

            isAttacking = false;

            if (isPlanted)
                ChangeState(State.Unplanting);
        }

        private void BeginVolley(int count, float startTime)
        {
            volleyMax = count;
            volleyCount = 0;
            nextVolleyTime = startTime;
        }

        private void FireFlechette()
        {
            if (currentTarget == null)
                return;

            Vector3 shootPos = flechetteOrigin.position;
            Vector3 targetPos = currentTarget.position + Random.insideUnitSphere * 0.5f;
            Vector3 shootDir = (targetPos - shootPos).normalized;

            PlayAnim(rangeAttackAnim);
            currentAnimationState = Random.Range(0, 300).ToString();

            bool seekTarget = ShouldSeekTarget(currentTarget);

            if (muzzleFlash != null)
                muzzleFlash.Play();

            ShootLibrary.Instance.FireShot(
                BulletType.ChainGun,
                shootPos,
                targetPos,
                transform,
                (hitTransform, damage, hitPoint) =>
                {
                    if (hitTransform.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(flechetteDamage, GTHealth.DamageType.Bullet);
                    }
                    else if (hitTransform.TryGetComponent(out GNPC npc))
                    {
                        npc.TakeDamage(flechetteDamage);
                    }
                },
                1f,
                new List<Transform> { transform }
            );

            if (flechetteFireSound != null)
                AudioSource.PlayClipAtPoint(flechetteFireSound, shootPos, 0.8f);
        }

        private bool ShouldSeekTarget(Transform target)
        {
            if (target == null)
                return false;

            float distSqr = (transform.position - target.position).sqrMagnitude;
            return distSqr > flechetteMinRangeSqr * 4f;
        }

        private IEnumerator PerformChargeAttack()
        {
            isAttacking = true;
            isCharging = false;
            lastChargeTime = Time.time;

            PlaySound(chargeSounds);
            PlayAnim(chargeStartAnim);

            yield return new WaitForSeconds(0.2f);

            isCharging = true;
            if (chargeEffect != null)
                chargeEffect.Play();

            float chargeTime = 3f;
            float chargeStartTime = Time.time;

            while (Time.time - chargeStartTime < chargeTime && currentTarget != null && !isDead)
            {
                LookAt(currentTarget.position, turnSpeed);

                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr < meleeRangeSqr)
                    break;
                yield return null;
            }

            if ((transform.position - currentTarget.position).sqrMagnitude < meleeRangeSqr)
            {
                DealChargeDamage(currentTarget);
            }

            isCharging = false;
            PlayAnim(chargeCrashAnim);

            if (chargeEffect != null)
                chargeEffect.Stop();

            yield return new WaitForSeconds(1.5f);
            isAttacking = false;
        }

        private IEnumerator PerformMeleeAttack()
        {
            isMeleeing = true;
            isAttacking = true;
            lastMeleeTime = Time.time;

            PlayAnim(meleeAttackAnim);
            PlaySound(attackSounds);

            yield return new WaitForSeconds(0.5f);

            if (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= meleeRange)
            {
                DealMeleeDamage(currentTarget);
            }

            yield return new WaitForSeconds(0.5f);

            isMeleeing = false;
            isAttacking = false;
        }

        private void DealMeleeDamage(Transform target)
        {
            if (target.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(meleeDamage, GTHealth.DamageType.Slash);

                Vector3 knockback = (target.position - transform.position).normalized;
                knockback.y = 0.3f;
                GTHealth.Instance.DoLaunch(knockback * 5f);
            }
            else if (target.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(meleeDamage);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (isCharging && currentTarget != null && collision.transform.root == currentTarget.root)
            {
                DealChargeDamage(collision.transform);
            }
        }

        private void DealChargeDamage(Transform target)
        {
            if (target.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(chargeDamage, GTHealth.DamageType.Vehicle);

                Vector3 knockback = (target.position - transform.position).normalized;
                knockback.y = 0.5f;
                GTHealth.Instance.DoLaunch(knockback * 15f);
            }
            else if (target.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(chargeDamage);
            }

            isCharging = false;
            StopNamedCoroutine("ChargeAttack");
            isAttacking = false;
        }

        private IEnumerator PerformDodge()
        {
            isDodging = true;
            lastDodgeTime = Time.time;

            Vector3 dodgeDirection = Random.value > 0.5f ? transform.right : -transform.right;
            rb.velocity = dodgeDirection * runSpeed * 1.5f;

            PlayAnim(dodgeAnim);

            yield return new WaitForSeconds(0.6f);

            isDodging = false;
            ChangeState(previousState);
        }

        private IEnumerator PerformFlinch()
        {
            isFlinching = true;
            lastFlinchTime = Time.time;

            PlayAnim(flinchAnim);
            goalSpeed = 0f;

            yield return new WaitForSeconds(0.4f);

            isFlinching = false;
            ChangeState(previousState);
        }

        #endregion

        #region Eye Tracking

        private void UpdateEyes()
        {
            if (Time.time < eyeLockEndTime)
                return;

            if (currentTarget != null && leftEye != null && rightEye != null)
            {
                Vector3 targetPos = currentTarget.position;
                leftEye.LookAt(targetPos);
                rightEye.LookAt(targetPos);
            }
        }

        private void LockBothEyes(float duration)
        {
            eyeLockEndTime = Time.time + duration;
        }

        #endregion

        #region Utility

        private void SetRandomPatrolDestination()
        {
            Vector2 randomOffset = Random.insideUnitCircle * 15f;
            patrolDestination = transform.position + new Vector3(randomOffset.x, 0, randomOffset.y);
        }

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName) && currentAnimationState != animName)
            {
                animator.CrossFade(animName, 0.2f);
                currentAnimationState = animName;
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            if (Time.time - lastSoundTime < 0.5f)
                return;

            var clip = clips[Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.PlayOneShot(clip);
                lastSoundTime = Time.time;
            }
        }

        private void UpdateAudio()
        {
            if (isMoving && Time.time - lastFootstepTime > 0.5f)
            {
                if (footstepSounds != null && footstepSounds.Length > 0)
                {
                    var clip = footstepSounds[Random.Range(0, footstepSounds.Length)];
                    AudioSource.PlayClipAtPoint(clip, transform.position, 0.3f);
                    lastFootstepTime = Time.time;
                }
            }

            if (currentState == State.Idle && Time.time - lastSoundTime > Random.Range(8f, 15f))
            {
                PlaySound(idleSounds);
            }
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

        #endregion

        #region GNPC Implementation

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

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(painSounds);

            if (bloodEffect != null)
            {
                bloodEffect.Play();
            }

            if (damage >= 30f)
            {
                heavyDamageDetected = true;
            }

            if (heavyDamageDetected && Time.time - lastFlinchTime >= flinchCooldown && Random.value < 0.4f)
            {
                ChangeState(State.Flinch);
                heavyDamageDetected = false;
            }

            if (Time.time - lastDodgeTime >= dodgeCooldown && Random.value < 0.25f)
            {
                ChangeState(State.Dodge);
            }

            if (currentState == State.Idle || currentState == State.Patrol)
            {
                ChangeState(State.Alert);
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlaySound(deathSounds);

            isAttacking = false;
            isCharging = false;
            isMeleeing = false;

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.isKinematic = true;
            }

            StopAllCoroutines();
            Destroy(gameObject, 5f);
        }

        #endregion

        #region Input Handlers

        public void InputDodge()
        {
            if (!isDodging && Time.time - lastDodgeTime >= dodgeCooldown)
                ChangeState(State.Dodge);
        }

        public void InputDisableShooting()
        {
            shootingDisabled = true;
        }

        public void InputEnableShooting()
        {
            shootingDisabled = false;
        }

        public void InputEnableSquadShootDelay()
        {
            enableSquadShootDelay = true;
        }

        public void InputDisableSquadShootDelay()
        {
            enableSquadShootDelay = false;
        }

        public void InputEnableUnplantedShooting()
        {
            enableUnplantedShooting = true;
        }

        public void InputDisableUnplantedShooting()
        {
            enableUnplantedShooting = false;
        }

        #endregion
    }
}