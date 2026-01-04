using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Strider : GNPC
    {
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
        public ParticleSystem cannonMuzzleFlash;
        public LineRenderer cannonBeam;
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

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 2000f;
            base.Start();

            isMachineryOrPowerful = true;
            isDangerous = true;

            cachedTransform = transform;

            if (autoDetectScale)
            {
                DetectScale();
            }

            MusicPlayer.PlayMusic(8, true, 41, 238);

            cannonMuzzleFlash = findBone("GunPoint")
                .GetChild(0)
                .gameObject.GetComponent<ParticleSystem>();

            SetupBodyTransform();

            groundLayerMask = groundLayer;

            LogInfo($"Starting Strider initialization with scale multiplier: {scaleMultiplier}");
            InitializeStrider();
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
                cachedNPCs = Plugin.EmulateFindGNPC();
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
            // find the state enum value
            if (Enum.TryParse<StriderState>(newState, out StriderState parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void HandlePatrol()
        {
            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction = (patrolTarget - bodyPos).normalized;
            direction.y = 0f;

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

            targetVelocity = direction * (currentMoveSpeed * 0.7f);
            rb.AddForce(direction * 5 * aggressionLevel, ForceMode.Acceleration);
            isMoving = true;

            if (direction != Vector3.zero)
                LookAtWithBody(patrolTarget, turnSpeed * aggressionLevel);

            if (Vector3.Distance(bodyPos, patrolTarget) < (6f * scaleMultiplier))
            {
                SetRandomPatrolDirection();
            }
        }

        private void HandleHunt()
        {
            if (currentTarget == null)
            {
                isMoving = false;
                return;
            }

            Vector3 bodyPos = GetBodyPosition();
            Vector3 targetPos = currentTarget.position;

            if (predictedTargetPosition != Vector3.zero)
            {
                targetPos = Vector3.Lerp(currentTarget.position, predictedTargetPosition, 0.6f);
            }

            Vector3 direction = (targetPos - bodyPos).normalized;
            direction.y = 0f;
            targetVelocity = direction * (currentMoveSpeed * (0.8f + aggressionLevel * 0.2f));

            rb.AddForce(direction * 4 * aggressionLevel, ForceMode.Acceleration);

            isMoving = true;

            LookAtWithBody(targetPos, turnSpeed * aggressionLevel);
            lastKnownTargetPosition = currentTarget.position;
        }

        private void HandleAttack()
        {
            if (currentTarget == null)
            {
                isMoving = false;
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

            if (
                CanSeeTarget()
                && !isShooting
                && Time.time - lastCannonTime >= (cannonFireRate / aggressionLevel)
            )
            {
                lastCannonTime = Time.time;
                StartNamedCoroutine("CannonAttack", FireCannon());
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

            if (CanSeeTarget() && !isShooting && Time.time - lastCannonTime >= 0.08f)
            {
                lastCannonTime = Time.time;
                StartNamedCoroutine("CannonAttack", FireCannon());
            }
        }

        private void LookAtWithBody(Vector3 targetPosition, float turnSpeed = 5f)
        {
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
            Vector3 origin = cannonMount != null ? cannonMount.position : GetBodyPosition();
            Vector3 direction = (currentTarget.position - origin).normalized;
            float distance = Vector3.Distance(origin, currentTarget.position);

            if (Physics.Raycast(origin, direction, out RaycastHit hit, distance, groundLayerMask))
            {
                if (hit.transform != currentTarget && hit.transform.root != currentTarget.root)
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

            UpdateTargetDetection();
            UpdateBodyPosition();
            UpdateAnimations();

            Think();
        }

        protected override void Think()
        {
            if (isDead)
                return;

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
            LogInfo("Initializing cannon system");

            cannonMount = findBone("GunPoint");
            if (cannonMount == null)
            {
                GameObject cannon = new GameObject("CannonMount");
                cannon.transform.SetParent(cachedTransform);
                cannon.transform.localPosition = Vector3.up * (8f * scaleMultiplier);
                cannonMount = cannon.transform;
                LogInfo("Created cannon mount");
            }

            if (cannonBeam == null)
            {
                GameObject beamObj = new GameObject("CannonBeam");
                beamObj.transform.SetParent(cannonMount);
                cannonBeam = beamObj.AddComponent<LineRenderer>();
                SetupBeamRenderer();
                LogInfo("Created cannon beam");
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

        private void SetupBeamRenderer()
        {
            cannonBeam.enabled = false;
            cannonBeam.positionCount = 2;
            cannonBeam.startWidth = 0.4f * scaleMultiplier;
            cannonBeam.endWidth = 0.15f * scaleMultiplier;
            cannonBeam.material = new Material(Shader.Find("Sprites/Default"));

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(new Color(255, 50, 50), 1f),
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 1f),
                }
            );
            cannonBeam.colorGradient = gradient;
        }

        private IEnumerator FireCannon()
        {
            isShooting = true;
            lastCannonTime = Time.time;
            LogInfo("Firing cannon");

            float chargeTime = currentState == StriderState.Berserk ? 0.05f : 0.15f;

            if (cannonChargeLight != null)
            {
                cannonChargeLight.enabled = true;
                yield return new WaitForSeconds(chargeTime);
            }

            if (currentTarget == null)
            {
                LogWarning("Lost target during cannon charge");
                if (cannonChargeLight != null)
                    cannonChargeLight.enabled = false;
                isShooting = false;
                yield break;
            }

            Vector3 targetPos =
                predictedTargetPosition != Vector3.zero
                    ? predictedTargetPosition
                    : currentTarget.position;
            Vector3 direction = (targetPos - cannonMount.position).normalized;

            if (cannonMuzzleFlash != null)
                cannonMuzzleFlash.Play();

            if (cannonBeam != null)
            {
                targetPos = currentTarget.position + new Vector3(
                        Random.Range(-0.1f, 0.1f),
                        Random.Range(-0.1f, 0.1f),
                        Random.Range(-0.1f, 0.1f)
                );

                StartNamedCoroutine("BeamEffect", ShowBeamEffect(cannonMount.position, targetPos));
            }

            PlaySound(cannonSounds);

            float damage = cannonDamage * aggressionLevel;
            if (currentState == StriderState.Berserk)
                damage *= 1.5f;

            LogInfo($"Cannon fire dealing {damage} damage");
            DealDamageToTarget(currentTarget, damage);

            if (cannonChargeLight != null)
                cannonChargeLight.enabled = false;

            yield return new WaitForSeconds(0.01f);
            isShooting = false;
        }

        private IEnumerator ShowBeamEffect(Vector3 start, Vector3 end)
        {
            cannonBeam.enabled = true;
            cannonBeam.SetPosition(0, start);
            cannonBeam.SetPosition(1, end);

            float duration = currentState == StriderState.Berserk ? 0.15f : 0.1f;
            yield return new WaitForSeconds(duration);

            cannonBeam.enabled = false;
        }

        private void DealDamageToTarget(Transform target, float damage)
        {
            if (target == null)
                return;

            if (
                playerTransform != null && target.root == playerTransform.root
                || target.gameObject.name == "GorillaPlayer"
            )
            {
                GTHealth.Instance.Damage(damage);
            }
            else if (target.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(damage);
            }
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
                Debug.Log($"[Strider {gameObject.name}] {message}");
        }

        private void LogWarning(string message)
        {
            if (enableLogging)
                Debug.LogWarning($"[Strider {gameObject.name}] {message}");
        }

        private void LogError(string message)
        {
            if (enableLogging)
                Debug.LogError($"[Strider {gameObject.name}] {message}");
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