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

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class ClassicAntlionGuard : GNPC
    {
        private static AudioClip[] _AntlionGuardchargeSoundsClips;
        internal static AudioClip[] AntlionGuardchargeSounds => _AntlionGuardchargeSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("alg_shove1"),
        };
        private static AudioClip[] _AntlionGuarddeathSoundsClips;
        internal static AudioClip[] AntlionGuarddeathSounds => _AntlionGuarddeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("alg_antlion_guard_die1"),
            GSounds.Get("alg_antlion_guard_die2"),
        };
        private static AudioClip[] _AntlionGuardfootstepSoundsClips;
        internal static AudioClip[] AntlionGuardfootstepSounds => _AntlionGuardfootstepSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("alg_foot_heavy1"),
            GSounds.Get("alg_foot_heavy2"),
            GSounds.Get("alg_foot_light1"),
            GSounds.Get("alg_foot_light2"),
        };
        private static AudioClip[] _AntlionGuardidleSoundsClips;
        internal static AudioClip[] AntlionGuardidleSounds => _AntlionGuardidleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("alg_growl_idle"),
        };
        private static AudioClip[] _AntlionGuardroarSoundsClips;
        internal static AudioClip[] AntlionGuardroarSounds => _AntlionGuardroarSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("alg_angry1"),
            GSounds.Get("alg_angry2"),
            GSounds.Get("alg_angry3"),
        };
        private static AudioClip[] _AntlionGuardslamSoundsClips;
        internal static AudioClip[] AntlionGuardslamSounds => _AntlionGuardslamSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("alg_shove1"),
        };

        public override string NpcClass => "Xen-AntlionSpecies";

        private enum State
        { Idle, Patrol, Hunt, Charge, Slam, Shockwave, Rampage, Stunned, Attack, Dead, PhysicsAttack, Summon, Roar }

        private State currentState = State.Idle;
        private State previousState;

        public float walkSpeed = 7.62f;
        public float runSpeed = 9f;
        public float chargeSpeed = 15f;
        public float turnSpeed = 99f;

        public float detectionRange = 20f;
        public float loseTargetRange = 35f;
        public float chargeRange = 25f;
        public float slamRange = 4f;
        public float attackRange = 3f;
        public float forceAttackRange = 2f;
        public float physicsObjectRange = 30f;

        public float chargeDamage = 20f;
        public float slamDamage = 10f;
        public float shockwaveDamage = 60f;
        public float clawDamage = 10f;
        public float shockwaveRange = 12f;
        public float chargeCooldown = 3f;
        public float slamCooldown = 4f;
        public float shockwaveCooldown = 8f;
        public float rampageDuration = 10f;
        public float rampageHealthThreshold = 0.3f;

        public float physicsObjectMinMass = 5f;
        public float physicsObjectMaxMass = 750f;
        public float physicsThrowForce = 1500f;

        public int maxSummonedAntlions = 3;
        public float summonCooldown = 15f;

        public float chargeForce = 2000f;
        public float knockbackForce = 15f;
        public float stunDuration = 3f;
        public float roarCooldown = 20f;

        public AudioClip[] idleSounds;
        public AudioClip[] roarSounds;
        public AudioClip[] chargeSounds;
        public AudioClip[] slamSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] footstepSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] angerSounds;
        public AudioClip[] physicsSounds;

        public ParticleSystem chargeEffect;
        public ParticleSystem slamEffect;
        public ParticleSystem shockwaveEffect;
        public ParticleSystem dustEffect;
        public GameObject debrisPrefab;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Transform playerTransform;
        private Vector3 lastKnownTargetPosition;
        private Vector3 chargeDirection;
        private Vector3 patrolTarget;

        private Transform physicsTarget;
        private Vector3 physicsTargetStartPos;
        private List<Transform> failedPhysicsTargets = new List<Transform>();

        private List<GameObject> summonedAntlions = new List<GameObject>();
        private float lastSummonTime = -100f;

        private bool isCharging = false;
        private bool isInRampage = false;
        private bool isStunned = false;
        private bool isAttacking = false;
        private bool canCharge = true;
        private bool canSlam = true;
        private bool canShockwave = true;
        private bool canSummon = true;

        private int chargeMisses = 0;
        private int maxChargeMisses = 3;

        private float lastChargeTime = -100f;
        private float lastSlamTime = -100f;
        private float lastShockwaveTime = -100f;
        private float lastFootstepTime = -100f;
        private float lastSoundTime = -100f;
        private float lastRoarTime = -100f;
        private float chargeStartTime = 0f;
        private float rampageStartTime = 0f;
        private float stunStartTime = 0f;
        private float stateChangeTime = 0f;
        private float attackStateStartTime = 0f;
        private float lastAttackTime = -100f;

        private const string ANIM_IDLE = "antlionguard_idle";
        private const string ANIM_WALK = "antlionguard_walk";
        private const string ANIM_RUN = "antlionguard_run";
        private const string ANIM_CHARGE = "antlionguard_charge";
        private const string ANIM_SLAM = "antlionguard_shove";
        private const string ANIM_SHOCKWAVE = "antlionguard_stomp";
        private const string ANIM_ATTACK = "antlionguard_shove";
        private const string ANIM_DEATH = "antlionguard_death";
        private const string ANIM_STUNNED = "antlionguard_physics_flinch";
        private const string ANIM_PHYSICS_THROW = "antlionguard_shove_physobject";
        private const string ANIM_ROAR = "antlionguard_roar";
        private const string ANIM_SUMMON = "antlionguard_bark";

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float chargeRangeSqr;
        private float slamRangeSqr;
        private float shockwaveRangeSqr;
        private float attackRangeSqr;
        private float forceAttackRangeSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        protected override void Start()
        {
            maxHealth = 500f;
            base.Start();

            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            chargeRangeSqr = chargeRange * chargeRange;
            slamRangeSqr = slamRange * slamRange;
            shockwaveRangeSqr = shockwaveRange * shockwaveRange;
            attackRangeSqr = attackRange * attackRange;
            forceAttackRangeSqr = forceAttackRange * forceAttackRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            if (rb != null)
            {
                rb.mass = 500f;
                rb.drag = 2f;
            }

            SetRandomPatrolTarget();
            stateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            InvokeRepeating(nameof(CleanupSummonedAntlions), 5f, 5f);
        }

        protected override void Think()
        {
            if (isDead) return;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                playerTransform = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            UpdateTargetDetection();
            UpdateRampageState();
            UpdateStunnedState();
            UpdatePhysicsTarget();
            UpdateState();
            HandleCurrentState();
        }

        private void UpdatePhysicsTarget()
        {
            if (playerTransform == null || currentState == State.PhysicsAttack) return;

            if (Time.time - lastAttackTime < 3f) return;     

            physicsTarget = FindPhysicsObjectToThrow();
        }

        private Transform FindPhysicsObjectToThrow()
        {
            if (playerTransform == null) return null;

            Collider[] nearbyObjects = Physics.OverlapSphere(transform.position, physicsObjectRange);
            Transform bestTarget = null;
            float bestScore = float.MaxValue;

            foreach (var collider in nearbyObjects)
            {
                if (collider.transform == transform) continue;

                Rigidbody objectRb = collider.GetComponent<Rigidbody>();
                if (objectRb == null) continue;

                if (objectRb.mass < physicsObjectMinMass || objectRb.mass > physicsObjectMaxMass) continue;
                if (objectRb.isKinematic) continue;

                if (failedPhysicsTargets.Contains(collider.transform)) continue;

                Vector3 dirToPlayer = (playerTransform.position - transform.position).normalized;
                Vector3 dirToObject = (collider.transform.position - transform.position).normalized;
                float dot = Vector3.Dot(dirToPlayer, dirToObject);

                float distanceToObject = Vector3.Distance(transform.position, collider.transform.position);
                float score = distanceToObject * (2f - dot);       

                if (score < bestScore && dot > 0.3f)         
                {
                    bestScore = score;
                    bestTarget = collider.transform;
                }
            }

            return bestTarget;
        }

        private void UpdateState()
        {
            if (playerTransform == null)
            {
                if (currentState != State.Patrol && currentState != State.Idle && currentState != State.Dead && currentState != State.Stunned)
                {
                    ChangeState(State.Patrol);
                }
                return;
            }

            float distSqr = (transform.position - playerTransform.position).sqrMagnitude;
            float distance = Mathf.Sqrt(distSqr);
            State newState = currentState;

            if (physicsTarget != null && currentState != State.PhysicsAttack &&
                Time.time - lastAttackTime > 5f && UnityEngine.Random.value < 0.3f)
            {
                newState = State.PhysicsAttack;
            }
            else if (canSummon && summonedAntlions.Count < maxSummonedAntlions &&
                     Time.time - lastSummonTime > summonCooldown &&
                     distSqr > chargeRangeSqr && UnityEngine.Random.value < 0.4f)
            {
                newState = State.Summon;
            }
            else if (Time.time - lastRoarTime > roarCooldown &&
                     chargeMisses >= 2 && distSqr > chargeRangeSqr && UnityEngine.Random.value < 0.5f)
            {
                newState = State.Roar;
            }
            else if (distSqr <= forceAttackRangeSqr && !isStunned && currentState != State.Dead)
            {
                if (Time.time - lastAttackTime > 5f)
                {
                    lastAttackTime = Time.time;
                    newState = State.Attack;
                }
                else if (currentState != State.Attack)
                {
                    newState = State.Attack;
                }
            }
            else if (distSqr <= chargeRangeSqr && distSqr > attackRangeSqr && canCharge && !isStunned && currentState != State.Dead)
            {
                float chargeChance = isInRampage ? 0.5f : 0.3f;
                if (chargeMisses < maxChargeMisses && Time.time - stateChangeTime > 1f && UnityEngine.Random.value < chargeChance)
                {
                    newState = State.Charge;
                }
                else
                {
                    newState = State.Attack;
                }
            }
            else
            {
                switch (currentState)
                {
                    case State.Idle:
                    case State.Patrol:
                        if (distSqr <= detectRangeSqr)
                            newState = State.Hunt;
                        break;

                    case State.Hunt:
                        if (distSqr > loseTargetRangeSqr)
                            newState = State.Patrol;
                        break;

                    case State.Charge:
                        if (Time.time - chargeStartTime > 5f)
                            newState = State.Hunt;
                        break;

                    case State.Attack:
                        if (Time.time - attackStateStartTime > 4f || (distSqr > attackRangeSqr * 3f && distance > 6f))
                        {
                            newState = State.Hunt;
                        }
                        break;

                    case State.PhysicsAttack:
                        if (Time.time - stateChangeTime > 3f)
                            newState = State.Hunt;
                        break;

                    case State.Summon:
                        if (Time.time - stateChangeTime > 2f)
                            newState = State.Hunt;
                        break;

                    case State.Roar:
                        if (Time.time - stateChangeTime > 2f)
                            newState = State.Hunt;
                        break;

                    case State.Slam:
                        if (Time.time - stateChangeTime > 2f)
                        {
                            if (distSqr <= shockwaveRangeSqr && canShockwave)
                                newState = State.Shockwave;
                            else
                                newState = State.Hunt;
                        }
                        break;

                    case State.Shockwave:
                        if (Time.time - stateChangeTime > 1.5f)
                            newState = State.Hunt;
                        break;

                    case State.Stunned:
                        if (Time.time - stunStartTime > stunDuration)
                        {
                            isStunned = false;
                            newState = State.Hunt;
                        }
                        break;
                }
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("ChargeAttack");
            StopNamedCoroutine("SlamAttack");
            StopNamedCoroutine("ShockwaveAttack");
            StopNamedCoroutine("AttackSequence");
            StopNamedCoroutine("PhysicsAttack");
            StopNamedCoroutine("SummonAntlions");
            StopNamedCoroutine("RoarAttack");

            previousState = currentState;
            currentState = newState;
            stateChangeTime = Time.time;

            if (newState == State.Attack)
            {
                attackStateStartTime = Time.time;
                lastAttackTime = Time.time;
            }

            switch (newState)
            {
                case State.Charge:
                    StartNamedCoroutine("ChargeAttack", ChargeAttack());
                    break;

                case State.Slam:
                    StartNamedCoroutine("SlamAttack", SlamAttack());
                    break;

                case State.Shockwave:
                    StartNamedCoroutine("ShockwaveAttack", ShockwaveAttack());
                    break;

                case State.Attack:
                    StartNamedCoroutine("AttackSequence", AttackSequence());
                    break;

                case State.PhysicsAttack:
                    StartNamedCoroutine("PhysicsAttack", PhysicsAttackSequence());
                    break;

                case State.Summon:
                    StartNamedCoroutine("SummonAntlions", SummonAntlionsSequence());
                    break;

                case State.Roar:
                    StartNamedCoroutine("RoarAttack", RoarSequence());
                    break;

                case State.Stunned:
                    stunStartTime = Time.time;
                    break;
            }
        }

        private IEnumerator PhysicsAttackSequence()
        {
            if (physicsTarget == null)
            {
                ChangeState(State.Hunt);
                yield break;
            }

            Vector3 dirToObject = (physicsTarget.position - transform.position).normalized;
            LookAt(physicsTarget.position, turnSpeed);

            PlayAnim(ANIM_PHYSICS_THROW);
            PlaySound(angerSounds);

            yield return new WaitForSeconds(0.5f);

            ThrowPhysicsObject(physicsTarget);

            yield return new WaitForSeconds(0.5f);

            physicsTarget = null;
            ChangeState(State.Hunt);
        }

        private void ThrowPhysicsObject(Transform target)
        {
            if (target == null) return;

            Rigidbody targetRb = target.GetComponent<Rigidbody>();
            if (targetRb == null) return;

            Vector3 throwDirection;
            if (playerTransform != null)
            {
                Vector3 dirToPlayer = (playerTransform.position - target.position);
                float distance = dirToPlayer.magnitude;
                dirToPlayer.Normalize();

                throwDirection = dirToPlayer + Vector3.up * Mathf.Clamp(distance * 0.1f, 0.2f, 1f);
                throwDirection.Normalize();
            }
            else
            {
                throwDirection = (target.position - transform.position).normalized + Vector3.up * 0.5f;
            }

            float forceMultiplier = physicsThrowForce / Mathf.Max(targetRb.mass, 1f);
            targetRb.AddForce(throwDirection * forceMultiplier, ForceMode.Impulse);

            Vector3 torque = UnityEngine.Random.insideUnitSphere * forceMultiplier * 0.1f;
            targetRb.AddTorque(torque, ForceMode.Impulse);

            PlaySound(physicsSounds);

            if (dustEffect != null)
            {
                Instantiate(dustEffect, target.position, Quaternion.identity);
            }

            failedPhysicsTargets.Add(target);
            if (failedPhysicsTargets.Count > 5)
            {
                failedPhysicsTargets.RemoveAt(0);
            }
        }

        private IEnumerator SummonAntlionsSequence()
        {
            PlayAnim(ANIM_SUMMON);
            PlaySound(roarSounds);

            yield return new WaitForSeconds(0.5f);

            SummonAntlions();

            lastSummonTime = Time.time;
            yield return new WaitForSeconds(1.5f);

            ChangeState(State.Hunt);
        }

        private void SummonAntlions()
        {
            int toSummon = Mathf.Min(maxSummonedAntlions - summonedAntlions.Count,
                                   UnityEngine.Random.Range(1, 3));

            for (int i = 0; i < toSummon; i++)
            {
                Vector3 spawnOffset = UnityEngine.Random.insideUnitCircle * 8f;
                Vector3 spawnPos = transform.position + new Vector3(spawnOffset.x, 0, spawnOffset.y);

                if (Physics.Raycast(spawnPos + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 10f))
                {
                    spawnPos = hit.point;
                }

                GameObject antlion = Plugin.Instance.SpawnAntlion(spawnPos, Quaternion.identity).gameObject;
                summonedAntlions.Add(antlion);

                GNPC antlionNPC = antlion.GetComponent<GNPC>();
                if (antlionNPC != null && playerTransform != null)
                {
                    antlionNPC.transform.LookAt(playerTransform.position);
                }
            }
        }

        private void CleanupSummonedAntlions()
        {
            summonedAntlions.RemoveAll(antlion => antlion == null);
        }

        private IEnumerator RoarSequence()
        {
            PlayAnim(ANIM_ROAR);
            PlaySound(roarSounds);

            if (shockwaveEffect != null)
            {
                shockwaveEffect.Play();
            }

            chargeMisses = 0;
            lastRoarTime = Time.time;

            yield return new WaitForSeconds(2f);

            ChangeState(State.Hunt);
        }

        private void HandleCurrentState()
        {
            if (currentState != State.Attack && isAttacking)
            {
                isAttacking = false;
                StopNamedCoroutine("AttackSequence");
            }

            switch (currentState)
            {
                case State.Idle:
                    PlayAnim(ANIM_IDLE);
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    PlayRandomSounds();
                    break;

                case State.Patrol:
                    PlayAnim(ANIM_WALK);
                    Patrol();
                    break;

                case State.Hunt:
                    PlayAnim(isInRampage ? ANIM_RUN : ANIM_RUN);
                    HuntTarget();
                    break;

                case State.Charge:
                    PlayAnim(ANIM_CHARGE);
                    ChargeAtTarget();
                    break;

                case State.Attack:
                    if (playerTransform != null)
                    {
                        float distSqr = (transform.position - playerTransform.position).sqrMagnitude;
                        if (distSqr > attackRangeSqr)
                        {
                            if (rb != null)
                            {
                                Vector3 direction = (playerTransform.position - transform.position).normalized;
                                Vector3 targetVelocity = direction * runSpeed;
                                targetVelocity.y = rb.velocity.y;
                                rb.velocity = targetVelocity;
                                LookAt(playerTransform.position, turnSpeed);
                            }
                        }

                        if (!isAttacking)
                            StartNamedCoroutine("AttackSequence", AttackSequence());
                    }
                    break;

                case State.PhysicsAttack:
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    if (physicsTarget != null)
                        LookAt(physicsTarget.position, turnSpeed);
                    break;

                case State.Summon:
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    if (playerTransform != null)
                        LookAt(playerTransform.position, turnSpeed);
                    break;

                case State.Roar:
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    if (playerTransform != null)
                        LookAt(playerTransform.position, turnSpeed);
                    break;

                case State.Slam:
                    PlayAnim(ANIM_SLAM);
                    if (playerTransform != null)
                        LookAt(playerTransform.position, turnSpeed);
                    break;

                case State.Shockwave:
                    PlayAnim(ANIM_SHOCKWAVE);
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;

                case State.Stunned:
                    PlayAnim(ANIM_STUNNED);
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;
            }
        }

        private void CheckChargeCollision()
        {
            Vector3 rayOrigin = transform.position + Vector3.up * 0.5f;
            float rayDistance = 2f;

            if (Physics.Raycast(rayOrigin, chargeDirection, out RaycastHit hit, rayDistance, groundLayer))
            {
                isCharging = false;
                chargeMisses++;
                ChangeState(State.Stunned);
                return;
            }

            if (playerTransform != null)
            {
                float distToPlayer = Vector3.Distance(transform.position, playerTransform.position);
                if (distToPlayer <= 2f)
                {
                    DealDamageToTarget(chargeDamage);
                    Vector3 knockbackDir = (playerTransform.position - transform.position).normalized;
                    knockbackDir.y = 0.4f;
                    GTHealth.Instance.DoLaunch(knockbackDir * knockbackForce);

                    chargeMisses = 0;
                    isCharging = false;
                    ChangeState(State.Attack);
                }
            }
        }

        private IEnumerator ChargeAttack()
        {
            if (!canCharge || playerTransform == null) yield break;

            canCharge = false;
            isCharging = true;
            lastChargeTime = Time.time;
            chargeStartTime = Time.time;

            chargeDirection = (playerTransform.position - transform.position).normalized;
            chargeDirection.y = 0;

            PlaySound(chargeSounds);

            if (chargeEffect != null)
                chargeEffect.Play();

            yield return new WaitForSeconds(0.3f);

            if (rb != null)
            {
                rb.AddForce(chargeDirection * chargeForce, ForceMode.Impulse);
            }

            float chargeTime = 0f;
            while (chargeTime < 5f && isCharging && currentState == State.Charge)
            {
                chargeTime += Time.deltaTime;
                yield return null;
            }

            isCharging = false;

            float cooldownMultiplier = 1f + (chargeMisses * 0.5f);
            yield return new WaitForSeconds(chargeCooldown * cooldownMultiplier);
            canCharge = true;

            if (currentState == State.Charge)
                ChangeState(State.Hunt);
        }

        private IEnumerator AttackSequence()
        {
            if (isAttacking) yield break;

            isAttacking = true;
            while (playerTransform != null &&
                   (transform.position - playerTransform.position).sqrMagnitude <= attackRangeSqr * 1.5f &&
                   currentState == State.Attack)
            {
                PlayAnim(ANIM_ATTACK);
                PlaySound(attackSounds);

                yield return new WaitForSeconds(0.25f);

                if (playerTransform != null && (transform.position - playerTransform.position).sqrMagnitude <= attackRangeSqr)
                {
                    DealDamageToTarget(clawDamage);
                }

                yield return new WaitForSeconds(0.6f);
            }
            isAttacking = false;

            if (currentState == State.Attack)
            {
                ChangeState(State.Hunt);
            }
        }

        private void Patrol()
        {
            float distanceToPatrol = Vector3.Distance(transform.position, patrolTarget);

            if (distanceToPatrol < 3f)
            {
                SetRandomPatrolTarget();
            }

            Vector3 direction = (patrolTarget - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 targetVelocity = direction * walkSpeed;
                targetVelocity.y = rb.velocity.y;
                rb.velocity = targetVelocity;
            }

            LookAt(patrolTarget, turnSpeed);
            PlayMovementSounds();
        }

        private void HuntTarget()
        {
            if (playerTransform == null) return;

            Vector3 direction = (playerTransform.position - transform.position).normalized;
            direction.y = 0;

            float speed = isInRampage ? runSpeed * 1.2f : runSpeed;

            if (rb != null)
            {
                Vector3 targetVelocity = direction * speed;
                targetVelocity.y = rb.velocity.y;
                rb.velocity = targetVelocity;
            }

            LookAt(playerTransform.position, turnSpeed);
            PlayMovementSounds();
        }

        private void ChargeAtTarget()
        {
            if (!isCharging) return;

            if (rb != null)
            {
                Vector3 targetVelocity = chargeDirection * chargeSpeed;
                targetVelocity.y = rb.velocity.y;
                rb.velocity = targetVelocity;
            }

            CheckChargeCollision();
        }

        private const float PossessedChargeTime = 2f;
        private Coroutine possessedMove;

        protected internal override float PossessedAttackInterval => .1f;
        protected internal override bool PossessedMoveExternally => possessedMove != null && isCharging;

        protected internal override void OnPossessed()
        {
            StopPossessedMove();
            playerTransform = null;
        }

        protected internal override void OnPossessionEnded()
        {
            StopPossessedMove();
            playerTransform = null;
            ChangeState(State.Idle);
        }

        private void StopPossessedMove()
        {
            if (possessedMove != null) StopCoroutine(possessedMove);
            possessedMove = null;
            isCharging = isAttacking = false;
        }

        // shove, and stomp the floor on reload.
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (possessedMove != null || isStunned || reload && Time.time < lastShockwaveTime + shockwaveCooldown) return false;
            possessedMove = StartCoroutine(reload ? PossessedStomp() : PossessedShove());
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (possessedMove == null && !isStunned && rb && Time.time >= lastChargeTime + chargeCooldown)
                possessedMove = StartCoroutine(PossessedCharge(Vector3.ProjectOnPlane(aim, Vector3.up).normalized));
            return true;
        }

        private IEnumerator PossessedShove()
        {
            PlayAnim(ANIM_ATTACK);
            PlaySound(attackSounds);
            yield return new WaitForSeconds(0.25f);
            playerTransform = PossessionAimVictim(PossessionAimDirection, attackRange + 1f);
            DealDamageToTarget(clawDamage);
            yield return new WaitForSeconds(0.6f);
            possessedMove = null;
        }

        private IEnumerator PossessedCharge(Vector3 direction)
        {
            lastChargeTime = Time.time;
            isCharging = true;
            PlayAnim(ANIM_CHARGE);
            PlaySound(chargeSounds);
            if (chargeEffect != null) chargeEffect.Play();
            float until = Time.time + PossessedChargeTime;
            while (Time.time < until)
            {
                rb.linearVelocity = new Vector3(direction.x * chargeSpeed, rb.linearVelocity.y, direction.z * chargeSpeed);
                rb.MoveRotation(Quaternion.LookRotation(direction, Vector3.up));
                playerTransform = PossessionAimVictim(direction, attackRange);
                if (playerTransform)
                {
                    DealDamageToTarget(chargeDamage);
                    break;
                }
                yield return new WaitForFixedUpdate();
            }
            isCharging = false;
            possessedMove = null;
        }

        private IEnumerator PossessedStomp()
        {
            lastShockwaveTime = Time.time;
            PlayAnim(ANIM_SHOCKWAVE);
            yield return new WaitForSeconds(0.5f);
            PlaySound(slamSounds);
            if (shockwaveEffect != null) shockwaveEffect.Play();
            var struck = new HashSet<Transform>();
            foreach (var hit in Physics.OverlapSphere(transform.position, shockwaveRange))
            {
                var npc = hit.GetComponentInParent<GNPC>();
                var victim = npc ? npc.transform : AGrunt.HitTarget(hit);
                if (!victim || victim == transform || victim == GlobalGorillaTransform || !struck.Add(victim)) continue;
                float falloff = Mathf.Clamp01(1f - Vector3.Distance(transform.position, victim.position) / shockwaveRange);
                DamageWhilePossessed(victim, shockwaveDamage * falloff, GTHealth.DamageType.Crush);
            }
            yield return new WaitForSeconds(0.6f);
            possessedMove = null;
        }

        private IEnumerator SlamAttack()
        {
            if (!canSlam || playerTransform == null) yield break;

            canSlam = false;
            lastSlamTime = Time.time;

            PlaySound(slamSounds);

            yield return new WaitForSeconds(0.3f);

            float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);
            if (distanceToPlayer <= slamRange)
            {
                DealDamageToTarget(slamDamage);

                Vector3 knockbackDir = (playerTransform.position - transform.position).normalized;
                knockbackDir.y = 0.3f;
                GTHealth.Instance.DoLaunch(knockbackDir * knockbackForce);
            }

            if (slamEffect != null)
                slamEffect.Play();

            CreateDebris();

            yield return new WaitForSeconds(slamCooldown);
            canSlam = true;
        }

        private IEnumerator ShockwaveAttack()
        {
            if (!canShockwave || playerTransform == null) yield break;

            canShockwave = false;
            lastShockwaveTime = Time.time;

            yield return new WaitForSeconds(0.5f);

            PlaySound(slamSounds);

            if (shockwaveEffect != null)
                shockwaveEffect.Play();

            Collider[] targets = Physics.OverlapSphere(transform.position, shockwaveRange);
            foreach (var target in targets)
            {
                if (target.transform.root == GorillaTagger.Instance.transform.root)
                {
                    float distance = Vector3.Distance(transform.position, target.transform.position);
                    float damageMultiplier = 1f - (distance / shockwaveRange);
                    float damage = shockwaveDamage * damageMultiplier;

                    GTHealth.Instance.Damage(damage, GTHealth.DamageType.Crush);

                    Vector3 knockbackDir = (target.transform.position - transform.position).normalized;
                    knockbackDir.y = 0.5f;
                    GTHealth.Instance.DoLaunch(knockbackDir * (knockbackForce * 1.5f));
                }
            }

            yield return new WaitForSeconds(shockwaveCooldown);
            canShockwave = true;
        }

        private void CreateDebris()
        {
            if (debrisPrefab == null) return;

            for (int i = 0; i < 5; i++)
            {
                Vector3 debrisPos = transform.position + UnityEngine.Random.insideUnitSphere * 3f;
                debrisPos.y = transform.position.y;

                GameObject debris = Instantiate(debrisPrefab, debrisPos, UnityEngine.Random.rotation);
                Destroy(debris, 10f);
            }
        }

        private void SetRandomPatrolTarget()
        {
            float patrolRadius = 15f;
            Vector2 randCircle = UnityEngine.Random.insideUnitCircle * patrolRadius;
            patrolTarget = new Vector3(transform.position.x + randCircle.x, transform.position.y, transform.position.z + randCircle.y);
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
                var npcs = GNPC.FindTargets();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead) continue;
                if (npc is ClassicScientist sci && !sci.IsDead)
                {
                    sharedPotentialTargets.Add(sci.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private Transform FindNearestTarget()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distSqr = (target.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < detectRangeSqr)
                {
                    minDistSqr = distSqr;
                    nearest = target;
                }
            }
            return nearest;
        }

        private void UpdateTargetDetection()
        {
            if (playerTransform == null)
            {
                if (currentState != State.Patrol && currentState != State.Idle && currentState != State.Dead && currentState != State.Stunned)
                {
                    ChangeState(State.Patrol);
                }
                return;
            }

            float distSqr = (transform.position - playerTransform.position).sqrMagnitude;

            if (distSqr <= detectRangeSqr)
            {
                lastKnownTargetPosition = playerTransform.position;

                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    ChangeState(State.Hunt);
                    PlaySound(roarSounds);
                }
            }
            else if (distSqr > loseTargetRangeSqr && (currentState == State.Hunt || currentState == State.Charge))
            {
                ChangeState(State.Patrol);
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void UpdateRampageState()
        {
            if (currentHealth <= maxHealth * rampageHealthThreshold && !isInRampage && !isDead)
            {
                isInRampage = true;
                rampageStartTime = Time.time;
                PlaySound(roarSounds);

                runSpeed *= 1.5f;
                chargeSpeed *= 1.3f;
                chargeCooldown *= 0.5f;
                slamCooldown *= 0.5f;
            }

            if (isInRampage && Time.time - rampageStartTime > rampageDuration)
            {
                isInRampage = false;
                runSpeed /= 1.5f;
                chargeSpeed /= 1.3f;
                chargeCooldown /= 0.5f;
                slamCooldown /= 0.5f;
            }
        }

        private void UpdateStunnedState()
        {
            if (isStunned && Time.time - stunStartTime > stunDuration)
            {
                isStunned = false;
                ChangeState(State.Hunt);
            }
        }

        protected override void HandleStateChange()
        {
        }

        private void DealDamageToTarget(float damage)
        {
            if (playerTransform == null) return;
            if (DamageWhilePossessed(playerTransform, damage, GTHealth.DamageType.Slash)) return;

            if (playerTransform.transform.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Slash);

                Vector3 knockback = (playerTransform.position - transform.position).normalized;
                knockback.y = 0.4f;
                GTHealth.Instance.DoLaunch(knockback * 10f);
            }
            else if (playerTransform.GetComponent<ClassicScientist>() != null)
            {
                var sci = playerTransform.GetComponent<ClassicScientist>();
                sci.TakeDamage(damage);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsNetworkReplica) return;
            if (isCharging && collision.collider.transform.root == GorillaTagger.Instance.transform.root)
            {
                DealDamageToTarget(chargeDamage);
                Vector3 knockbackDir = (collision.transform.position - transform.position).normalized;
                knockbackDir.y = 0.4f;
                GTHealth.Instance.DoLaunch(knockbackDir * knockbackForce);

                chargeMisses = 0;   
                isCharging = false;
                ChangeState(State.Attack);
            }

            if (isCharging && collision.gameObject.layer == groundLayer)
            {
                Vector3 toContact = (collision.GetContact(0).point - transform.position).normalized;
                float dot = Vector3.Dot(toContact, Vector3.down);
                if (dot <= 0.5f)
                {
                    chargeMisses++;
                    isCharging = false;
                    ChangeState(State.Stunned);
                }
            }
        }

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
                animator.CrossFade(animName, 0.2f);
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null) return;
            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null) audioSource.PlayOneShot(clip);
        }

        private void PlayMovementSounds()
        {
            if (Time.time - lastFootstepTime > 0.6f && rb != null && rb.velocity.magnitude > 1f)
            {
                PlaySound(footstepSounds);
                lastFootstepTime = Time.time;
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 4f && UnityEngine.Random.value < 0.15f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim(ANIM_DEATH);
            PlaySound(deathSounds);

            if (bodyCollider != null) bodyCollider.enabled = false;
            if (rb != null) rb.isKinematic = true;

            foreach (var antlion in summonedAntlions)
            {
                if (antlion != null)
                {
                    Destroy(antlion, UnityEngine.Random.Range(1f, 3f));
                }
            }
            summonedAntlions.Clear();

            Destroy(gameObject, 8f);
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(roarSounds);

            if (!isInRampage && damage > 50f && UnityEngine.Random.value < 0.3f)
            {
                UpdateRampageState();
            }
        }

        public override void TakeDamage(float damage)
        {
            if (damage < 10f)
                damage *= 0.5f;

            base.TakeDamage(damage);
        }
    }
}
