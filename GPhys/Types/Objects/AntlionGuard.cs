using GorillaLocomotion;
using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class AntlionGuard : GNPC
    {
        public override string NpcClass => "Xen-AntlionSpecies";

        private enum State
        { Idle, Patrol, Hunt, Charge, Slam, Shockwave, Rampage, Stunned, Attack, Dead }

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

        public float chargeDamage = 80f;
        public float slamDamage = 120f;
        public float shockwaveDamage = 60f;
        public float clawDamage = 60f;
        public float shockwaveRange = 12f;
        public float chargeCooldown = 3f;
        public float slamCooldown = 4f;
        public float shockwaveCooldown = 8f;
        public float rampageDuration = 10f;
        public float rampageHealthThreshold = 0.3f;

        public float chargeForce = 2000f;
        public float knockbackForce = 15f;
        public float stunDuration = 3f;

        public AudioClip[] idleSounds;
        public AudioClip[] roarSounds;
        public AudioClip[] chargeSounds;
        public AudioClip[] slamSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] footstepSounds;
        public AudioClip[] deathSounds;

        public ParticleSystem chargeEffect;
        public ParticleSystem slamEffect;
        public ParticleSystem shockwaveEffect;
        public GameObject debrisPrefab;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Transform playerTransform;
        private Vector3 lastKnownTargetPosition;
        private Vector3 chargeDirection;
        private Vector3 patrolTarget;

        private bool isCharging = false;
        private bool isInRampage = false;
        private bool isStunned = false;
        private bool isAttacking = false;
        private bool canCharge = true;
        private bool canSlam = true;
        private bool canShockwave = true;

        private float lastChargeTime = -100f;
        private float lastSlamTime = -100f;
        private float lastShockwaveTime = -100f;
        private float lastFootstepTime = -100f;
        private float lastSoundTime = -100f;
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
            maxHealth = 1000f;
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
            UpdateState();
            HandleCurrentState();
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
                var npcs = Plugin.EmulateFindGNPC();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead) continue;
                if (npc is Scientist sci && !sci.IsDead)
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
            // find the state enum value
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

            if (distSqr <= forceAttackRangeSqr && !isStunned && currentState != State.Dead)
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
            else if (distSqr <= chargeRangeSqr && distSqr > attackRangeSqr && canCharge && !isStunned && currentState != State.Dead && currentState != State.Charge)
            {
                newState = State.Attack;
            }
            else if (distSqr <= chargeRangeSqr && distSqr > attackRangeSqr && canCharge && !isStunned && currentState != State.Dead)
            {
                float chargeChance = isInRampage ? 0.4f : 0.25f;
                if (Time.time - stateChangeTime > 1f && UnityEngine.Random.value < chargeChance)
                {
                    newState = State.Charge;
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

                case State.Stunned:
                    stunStartTime = Time.time;
                    break;
            }
        }

        protected override void HandleStateChange()
        {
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

        private void CheckChargeCollision()
        {
            Vector3 rayOrigin = transform.position + Vector3.up * 0.5f;
            float rayDistance = 2f;

            if (Physics.Raycast(rayOrigin, chargeDirection, out RaycastHit hit, rayDistance, groundLayer))
            {
                isCharging = false;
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
            yield return new WaitForSeconds(chargeCooldown);
            canCharge = true;

            // Ensure state returns to Hunt so charging can be considered again
            if (currentState == State.Charge)
                ChangeState(State.Hunt);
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

        private void DealDamageToTarget(float damage)
        {
            if (playerTransform == null) return;

            if (playerTransform.transform.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Slash);

                Vector3 knockback = (playerTransform.position - transform.position).normalized;
                knockback.y = 0.4f;
                GTHealth.Instance.DoLaunch(knockback * 10f);
            }
            else if (playerTransform.GetComponent<Scientist>() != null)
            {
                var sci = playerTransform.GetComponent<Scientist>();
                sci.TakeDamage(damage);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (isCharging && collision.collider.transform.root == GorillaTagger.Instance.transform.root)
            {
                DealDamageToTarget(chargeDamage);
                Vector3 knockbackDir = (collision.transform.position - transform.position).normalized;
                knockbackDir.y = 0.4f;
                GTHealth.Instance.DoLaunch(knockbackDir * knockbackForce);

                isCharging = false;
                ChangeState(State.Attack);
            }

            if (isCharging && collision.gameObject.layer == groundLayer)
            {
                Vector3 toContact = (collision.GetContact(0).point - transform.position).normalized;
                float dot = Vector3.Dot(toContact, Vector3.down);
                if (dot <= 0.5f)
                {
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