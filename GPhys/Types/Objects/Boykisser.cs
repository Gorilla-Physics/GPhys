using GorillaLocomotion;
using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    [Unused]
    public class Boykisser : GNPC
    {
        public override string NpcClass => "Gay";

        private enum State
        {
            Idle,
            Patrol,
            Hunt,
            Chase,
            Attack,
            Teleport,
            Dead,
        }

        private State currentState = State.Idle;
        private State previousState;

        [Header("Movement")]
        public float walkSpeed = 4f;

        public float runSpeed = 12f;
        public float chaseSpeed = 18f;
        public float turnSpeed = 15f;

        [Header("Detection")]
        public float detectionRange = 25f;

        public float loseTargetRange = 35f;
        public float attackRange = 2f;
        public float teleportRange = 50f;

        [Header("Combat")]
        public float attackDamage = 100f;

        public float attackCooldown = 0.5f;
        public float teleportCooldown = 5f;

        [Header("Audio")]
        public AudioClip[] idleSounds;

        public AudioClip[] huntSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] teleportSounds;
        public AudioClip[] footstepSounds;

        [Header("Components")]
        public Animator animator;

        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public ParticleSystem teleportEffect;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;

        private bool canAttack = true;
        private bool canTeleport = true;
        private bool isAttacking = false;
        private bool isTeleporting = false;

        private float lastAttackTime = -100f;
        private float lastTeleportTime = -100f;
        private float lastFootstepTime = -100f;
        private float lastSoundTime = -100f;
        private float stateChangeTime = 0f;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float attackRangeSqr;
        private float teleportRangeSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.0f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.2f;

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        protected override void Start()
        {
            maxHealth = 150f;
            isDangerous = true;
            base.Start();

            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            attackRangeSqr = attackRange * attackRange;
            teleportRangeSqr = teleportRange * teleportRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            if (rb != null)
            {
                rb.mass = 80f;
                rb.drag = 1f;
                rb.freezeRotation = true;
            }

            SetRandomPatrolTarget();
            stateChangeTime = Time.time;
            individualTargetCheckTime =
                Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                currentTarget = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval)
                return;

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
                if (npc == null || npc.IsDead)
                    continue;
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
                if (target == null)
                    continue;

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
            if (currentTarget == null)
            {
                if (
                    currentState != State.Patrol
                    && currentState != State.Idle
                    && currentState != State.Dead
                )
                {
                    ChangeState(State.Patrol);
                }
                return;
            }

            float distSqr = (transform.position - currentTarget.position).sqrMagnitude;

            if (distSqr <= detectRangeSqr)
            {
                lastKnownTargetPosition = currentTarget.position;

                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    ChangeState(State.Hunt);
                    PlaySound(huntSounds);
                }
            }
            else if (
                distSqr > loseTargetRangeSqr
                && (currentState == State.Hunt || currentState == State.Chase)
            )
            {
                if (canTeleport && distSqr <= teleportRangeSqr)
                {
                    ChangeState(State.Teleport);
                }
                else
                {
                    ChangeState(State.Patrol);
                }
            }
        }

        private void UpdateState()
        {
            if (currentTarget == null)
            {
                if (
                    currentState != State.Patrol
                    && currentState != State.Idle
                    && currentState != State.Dead
                )
                {
                    ChangeState(State.Patrol);
                }
                return;
            }

            float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
            State newState = currentState;

            switch (currentState)
            {
                case State.Idle:
                case State.Patrol:
                    if (distSqr <= detectRangeSqr)
                        newState = State.Hunt;
                    break;

                case State.Hunt:
                    if (distSqr > loseTargetRangeSqr)
                    {
                        if (canTeleport && distSqr <= teleportRangeSqr)
                            newState = State.Teleport;
                        else
                            newState = State.Patrol;
                    }
                    else if (distSqr <= attackRangeSqr * 4f)
                        newState = State.Chase;
                    else if (
                        canTeleport
                        && distSqr > teleportRangeSqr * 0.3f
                        && UnityEngine.Random.value < 0.15f
                    )
                        newState = State.Teleport;
                    break;

                case State.Chase:
                    if (distSqr > loseTargetRangeSqr)
                        newState = State.Hunt;
                    else if (distSqr <= attackRangeSqr && canAttack)
                        newState = State.Attack;
                    break;

                case State.Attack:
                    if (Time.time - stateChangeTime > 1f)
                    {
                        if (distSqr <= attackRangeSqr)
                            newState = State.Chase;
                        else
                            newState = State.Hunt;
                    }
                    break;

                case State.Teleport:
                    if (Time.time - stateChangeTime > 2f)
                        newState = State.Hunt;
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("AttackSequence");
            StopNamedCoroutine("TeleportSequence");

            previousState = currentState;
            currentState = newState;
            stateChangeTime = Time.time;

            switch (newState)
            {
                case State.Attack:
                    StartNamedCoroutine("AttackSequence", AttackSequence());
                    break;

                case State.Teleport:
                    StartNamedCoroutine("TeleportSequence", TeleportSequence());
                    break;
            }
        }

        protected override void HandleStateChange()
        { }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Idle:
                    PlayAnim("Idle");
                    if (rb != null)
                        rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    PlayRandomSounds();
                    break;

                case State.Patrol:
                    PlayAnim("Walk");
                    Patrol();
                    break;

                case State.Hunt:
                    PlayAnim("Run");
                    HuntTarget();
                    break;

                case State.Chase:
                    PlayAnim("Run");
                    ChaseTarget();
                    break;

                case State.Attack:
                    PlayAnim("Attack");
                    if (currentTarget != null)
                        LookAt(currentTarget.position, turnSpeed);
                    break;

                case State.Teleport:
                    PlayAnim("Idle");
                    if (rb != null)
                        rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;
            }
        }

        private void Patrol()
        {
            float distanceToPatrol = Vector3.Distance(transform.position, patrolTarget);

            if (distanceToPatrol < 2f)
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
            if (currentTarget == null)
                return;

            Vector3 direction = (currentTarget.position - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 targetVelocity = direction * runSpeed;
                targetVelocity.y = rb.velocity.y;
                rb.velocity = targetVelocity;
            }

            LookAt(currentTarget.position, turnSpeed);
            PlayMovementSounds();
        }

        private void ChaseTarget()
        {
            if (currentTarget == null)
                return;

            Vector3 direction = (currentTarget.position - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 targetVelocity = direction * chaseSpeed;
                targetVelocity.y = rb.velocity.y;
                rb.velocity = targetVelocity;
            }

            LookAt(currentTarget.position, turnSpeed * 2f);
            PlayMovementSounds();
        }

        private IEnumerator AttackSequence()
        {
            if (!canAttack || currentTarget == null)
                yield break;

            isAttacking = true;
            canAttack = false;
            lastAttackTime = Time.time;

            PlaySound(attackSounds);

            yield return new WaitForSeconds(0.2f);

            if (
                currentTarget != null
                && (transform.position - currentTarget.position).sqrMagnitude <= attackRangeSqr
            )
            {
                DealDamageToTarget();
            }

            yield return new WaitForSeconds(attackCooldown);

            canAttack = true;
            isAttacking = false;

            if (currentState == State.Attack)
            {
                ChangeState(State.Chase);
            }
        }

        private IEnumerator TeleportSequence()
        {
            if (!canTeleport || currentTarget == null)
                yield break;

            isTeleporting = true;
            canTeleport = false;
            lastTeleportTime = Time.time;

            PlaySound(teleportSounds);

            if (teleportEffect != null)
                teleportEffect.Play();

            yield return new WaitForSeconds(0.5f);

            Vector3 teleportPos = currentTarget.position - currentTarget.forward * 3f;

            RaycastHit hit;
            if (
                Physics.Raycast(
                    teleportPos + Vector3.up * 5f,
                    Vector3.down,
                    out hit,
                    10f,
                    groundLayer
                )
            )
            {
                teleportPos = hit.point;
            }

            transform.position = teleportPos;

            if (teleportEffect != null)
                teleportEffect.Play();

            yield return new WaitForSeconds(teleportCooldown);

            canTeleport = true;
            isTeleporting = false;

            if (currentState == State.Teleport)
            {
                ChangeState(State.Chase);
            }
        }

        private void DealDamageToTarget()
        {
            if (currentTarget == null)
                return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(attackDamage);

                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                knockback.y = 0.3f;
                GTHealth.Instance.DoLaunch(knockback * 15f);
            }
            else if (currentTarget.GetComponent<Scientist>() != null)
            {
                var sci = currentTarget.GetComponent<Scientist>();
                sci.TakeDamage(attackDamage);
            }
        }

        private void SetRandomPatrolTarget()
        {
            float patrolRadius = 10f;
            Vector2 randCircle = UnityEngine.Random.insideUnitCircle * patrolRadius;
            patrolTarget = new Vector3(
                transform.position.x + randCircle.x,
                transform.position.y,
                transform.position.z + randCircle.y
            );
        }

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
                animator.Play(animName);
        }

        private void PlaySound(AudioClip[] clips)
        {
        }

        private void PlayMovementSounds()
        {
            if (Time.time - lastFootstepTime > 0.4f && rb != null && rb.velocity.magnitude > 1f)
            {
                PlaySound(footstepSounds);
                lastFootstepTime = Time.time;
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 3f && UnityEngine.Random.value < 0.2f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (
                isAttacking
                && collision.collider.transform.root == GorillaTagger.Instance.transform.root
            )
            {
                DealDamageToTarget();
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim("Death");

            if (bodyCollider != null)
                bodyCollider.enabled = false;
            if (rb != null)
                rb.isKinematic = true;

            Destroy(gameObject, 5f);
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(huntSounds);

            if (currentTarget != null && UnityEngine.Random.value < 0.4f && canTeleport)
            {
                ChangeState(State.Teleport);
            }
        }
    }
}