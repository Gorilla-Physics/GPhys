using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using GPhys.Types.Abstracts;
using GorillaLocomotion;

namespace GPhys.Types.Objects
{
    public class BullSquid : GNPC
    {
        public const string AnimIdle = "bullsquid_reference_skeleton_idle";
        public const string AnimWalk = "bullsquid_reference_skeleton_walk";
        public const string AnimRun = "bullsquid_reference_skeleton_run";
        public const string AnimBite = "bullsquid_reference_skeleton_bite";
        public const string AnimSpit = "bullsquid_reference_skeleton_a_flinch1";
        public const string AnimIdleLook = "bullsquid_reference_skeleton_idle";
        public const string AnimIdleGrowl = "bullsquid_reference_skeleton_idle";
        public const string AnimIdleScratch = "bullsquid_reference_skeleton_idle";

        public float moveSpeed = 3f;
        public float chaseSpeed = 5f;
        public float turnSpeed = 8f;
        public float detectionRange = 8f;

        public float meleeRange = 1.5f;
        public float spitRange = 6f;
        public float meleeDamage = 25f;
        public float spitDamage = 15f;
        public float meleeCooldown = 1.2f;
        public float spitCooldown = 2f;
        public GameObject acidSpitPrefab;
        public Transform spitOrigin;

        public float patrolWaitTime = 2f;
        public float aggressionChance = 0.7f;
        public float idleAnimationInterval = 5f;

        public AudioClip[] growlSounds;
        public AudioClip[] movementSounds;
        public AudioClip[] roarSounds;
        public AudioClip spitSound;
        public AudioClip biteSound;

        private float lastHurtTime = -100f;
        private float nextSpitTime = 0f;

        private enum AIState { Idle, Patrol, Chase, MeleeAttack, RangedAttack, Searching }
        private AIState currentState = AIState.Patrol;

        public Transform currentTarget;
        public Rigidbody rb;
        private Animator animator;
        private AudioSource audioSource;

        private int currentPatrolIndex = 0;
        private float lastMeleeTime;
        private float lastSpitTime;
        private float lastIdleAnimation;
        private bool isAttacking = false;
        private bool isAggressive = true;
        private float searchTimer = 0f;
        private Vector3 lastKnownTargetPosition;

        private float yVelocity = 0f;
        private Vector3 _randomPatrolTarget = Vector3.zero;
        private float _lastScentCheckTime = -10f;
        private ScentManager.Scent _lastCheckedScent = null;

        protected override void Start()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            animator = transform.GetChild(0).GetComponent<Animator>();
            audioSource = GetComponent<AudioSource>();

            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            base.Start();

            StartNamedCoroutine("IdleAnimationRoutine", IdleAnimationRoutine());
        }
        private bool IgnoreScent()
        {
            if (Time.time - lastHurtTime <= 20f)
                return true;

            if (currentTarget != null && currentTarget.TryGetComponent<HeadcrabAI>(out _))
                return false;

            return false;
        }
        Transform findBone(string name)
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

        protected override void Think()
        {
            if (isDead) return;

            UpdateTargetDetection();

            switch (currentState)
            {
                case AIState.Idle:
                    HandleIdle();
                    break;
                case AIState.Patrol:
                    HandlePatrol();
                    break;
                case AIState.Chase:
                    HandleChase();
                    break;
                case AIState.MeleeAttack:
                    HandleMeleeAttack();
                    break;
                case AIState.RangedAttack:
                    HandleRangedAttack();
                    break;
                case AIState.Searching:
                    HandleSearching();
                    break;
            }
        }

        protected override void OnDie()
        {
            currentState = AIState.Idle;
            StopNamedCoroutine("IdleAnimationRoutine");

            if (rb != null)
                rb.velocity = Vector3.zero;
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void TakeDamage(float damage)
        {
            isAggressive = true;
            PlaySound(roarSounds);

            if (currentTarget == null || !currentTarget.TryGetComponent<HeadcrabAI>(out _))
            {
                lastHurtTime = Time.time;
            }

            base.TakeDamage(damage);
        }

        void UpdateTargetDetection()
        {
            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            Collider[] targets = Physics.OverlapSphere(transform.position, detectionRange);

            int bestScore = int.MinValue;
            bool foundNonZeroScore = false;
            foreach (Collider target in targets)
            {
                if (target.transform == transform) continue;

                int score = getTargetScore(target);
                float distance = Vector3.Distance(transform.position, target.transform.position);

                if (score > 0 && (score > bestScore || score == bestScore && distance < closestDistance))
                {
                    if (score == 500 && !isAggressive && UnityEngine.Random.value > aggressionChance)
                        continue;

                    bestScore = score;
                    closestDistance = distance;
                    bestTarget = target.transform;
                    foundNonZeroScore = true;
                }
            }

            if (!foundNonZeroScore && (bestTarget == null || bestScore <= 0))
            {
                ScentManager.Scent strongestScent = null;
                float maxScentScore = float.MinValue;
                foreach (var scent in ScentManager.cachedScents)
                {
                    if (scent == null) continue;
                    float scentScore = GetScentScore(scent);
                    if (scentScore > maxScentScore)
                    {
                        maxScentScore = scentScore;
                        strongestScent = scent;
                    }
                }
                if (strongestScent != null && maxScentScore > 0)
                {
                    lastKnownTargetPosition = strongestScent.transform.position;
                    if (currentState != AIState.Chase && currentState != AIState.RangedAttack && currentState != AIState.MeleeAttack)
                    {
                        currentState = AIState.Searching;
                        searchTimer = 5f;
                    }
                }
            }

            if (bestTarget != null)
            {
                currentTarget = bestTarget;
                lastKnownTargetPosition = bestTarget.position;

                if (currentState == AIState.Patrol || currentState == AIState.Idle || currentState == AIState.Searching)
                {
                    currentState = AIState.Chase;
                    PlaySound(roarSounds);
                }
            }
            else if (currentTarget != null)
            {
                currentTarget = null;
                if (currentState == AIState.Chase)
                {
                    currentState = AIState.Searching;
                    searchTimer = 5f;
                }
            }
        }

        void HandleIdle()
        {
            rb.velocity = new Vector3(0, rb.velocity.y, 0);
            animator?.Play(AnimIdle);
        }

        int getTargetScore(Collider target)
        {
            switch (target)
            {
                case Collider c when c == GorillaTagger.Instance.headCollider || c == GorillaTagger.Instance.bodyCollider:
                    return 500;
                case Collider c when c.gameObject.TryGetComponent<HeadcrabAI>(out _):
                    return 100;
                case Collider c when c.gameObject.TryGetComponent<Houndeye>(out _):
                    return 250;
                case Collider c when c.gameObject.TryGetComponent<BullSquid>(out _):
                    return 450;
                default:
                    return target != null ? getPositionScore(target.transform.position) : 0;
            }
        }

        int getPositionScore(Vector3 position)
        {
            if(IgnoreScent())
            {
                return 0;
            }

            if (_lastCheckedScent != null && (Time.time - _lastScentCheckTime < 0.1f))
            {
                return GetScentScore(_lastCheckedScent);
            }

            ScentManager.Scent scent = null;
            ScentManager.GetScentFromPosition(position, 10f, out scent);

            if (scent == null)
            {
                if (Time.frameCount % 60 == 0)
                    Debug.LogWarning("BullSquid: Scent is null.");
                return 0;
            }

            _lastScentCheckTime = Time.time;
            _lastCheckedScent = scent;

            return GetScentScore(scent);
        }

        private int GetScentScore(ScentManager.Scent scent)
        {
            float strength = scent.Strength;
            ScentManager.Scents scentType = scent.ScentKind;

            switch (scentType)
            {
                case ScentManager.Scents.Meat:
                    return (int)(900 * strength);
                case ScentManager.Scents.Garbage:
                    return (int)(50 * strength);
                case ScentManager.Scents.HumanBlood:
                    return (int)(200 * strength);
                case ScentManager.Scents.AlienBlood:
                    return (int)(300 * strength);
                case ScentManager.Scents.Sweat:
                    return (int)(150 * strength);
                case ScentManager.Scents.DeadBody:
                    return (int)(400 * strength);
                case ScentManager.Scents.Fear:
                    return (int)(350 * strength);
                case ScentManager.Scents.SmellFood:
                    return (int)(80 * strength);
                case ScentManager.Scents.SmellCover:
                    return (int)(60 * strength);
                case ScentManager.Scents.SmellEnemy:
                    return (int)(500 * strength);
                case ScentManager.Scents.SmellDanger:
                    return (int)(450 * strength);
                case ScentManager.Scents.SmellSnark:
                    return (int)(300 * strength);
                case ScentManager.Scents.SmellCombine:
                    return (int)(400 * strength);
                case ScentManager.Scents.Baby:
                    return (int)(200 * strength);
                case ScentManager.Scents.Toxic:
                    return (int)(20 * strength);
                case ScentManager.Scents.Acid:
                    return (int)(30 * strength);
                case ScentManager.Scents.BloodHuman:
                    return (int)(250 * strength);
                case ScentManager.Scents.BloodAlien:
                    return (int)(350 * strength);
                case ScentManager.Scents.Thumper:
                    return (int)(100 * strength);
                case ScentManager.Scents.DogPheromone:
                    return (int)(150 * strength);
                case ScentManager.Scents.Rollermine:
                    return (int)(80 * strength);
                case ScentManager.Scents.Antlion:
                    return (int)(90 * strength);
                case ScentManager.Scents.Zombie:
                    return (int)(400 * strength);
                case ScentManager.Scents.Headcrab:
                    return (int)(300 * strength);
                case ScentManager.Scents.Barnacle:
                    return (int)(200 * strength);
                case ScentManager.Scents.Xen:
                    return (int)(100 * strength);
                case ScentManager.Scents.Gunfire:
                    return (int)(150 * strength);
                case ScentManager.Scents.Explosion:
                    return (int)(120 * strength);
                case ScentManager.Scents.Gib:
                    return (int)(600 * strength);
                default:
                    return 0;
            }
        }

        void HandlePatrol()
        {
            float distance = Vector3.Distance(transform.position, _randomPatrolTarget);

            if (_randomPatrolTarget == Vector3.zero || distance < 1f)
            {
                if (UnityEngine.Random.value < 0.3f)
                {
                    currentState = AIState.Idle;
                    ScheduleTask(() =>
                    {
                        if (currentTarget == null)
                            currentState = AIState.Patrol;
                    }, UnityEngine.Random.Range(2f, 5f));
                    return;
                }

                float wanderRadius = 6f;
                Vector3 forwardBias = transform.forward * UnityEngine.Random.Range(2f, 4f);
                Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * wanderRadius;
                _randomPatrolTarget = transform.position + forwardBias + new Vector3(randomOffset.x, 0, randomOffset.y);
            }

            MoveTowards(_randomPatrolTarget, moveSpeed);
            LookAt(_randomPatrolTarget);
            animator?.Play(AnimWalk);

            if (UnityEngine.Random.value < 0.03f)
                PlaySound(movementSounds);
        }


        void HandleChase()
        {
            if (currentTarget == null)
            {
                currentState = AIState.Searching;
                return;
            }

            float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);

            if (distanceToTarget <= meleeRange && Time.time - lastMeleeTime >= meleeCooldown)
            {
                currentState = AIState.MeleeAttack;
            }
            else if (
                distanceToTarget > meleeRange &&
                distanceToTarget <= spitRange &&
                Time.time >= nextSpitTime
            )
            {
                currentState = AIState.RangedAttack;
            }
            else
            {
                MoveTowards(currentTarget.position, chaseSpeed);
                LookAt(currentTarget.position);
                animator?.Play(AnimRun);

                if (UnityEngine.Random.value < 0.1f)
                    PlaySound(growlSounds);
            }
        }
        void HandleMeleeAttack()
        {
            if (currentTarget == null)
            {
                currentState = AIState.Chase;
                return;
            }

            LookAt(currentTarget.position);

            if (!isAttacking)
            {
                StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
            }

            float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);
            if (distanceToTarget > meleeRange)
            {
                currentState = AIState.Chase;
            }
        }

        void HandleRangedAttack()
        {
            if (currentTarget == null)
            {
                currentState = AIState.Chase;
                return;
            }

            Debug.Log("handle ranged attack");

            LookAt(currentTarget.position);

            if (!isAttacking)
            {
                StartNamedCoroutine("RangedAttack", PerformRangedAttack());
            }

            float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);
            if (distanceToTarget <= meleeRange)
            {
                currentState = AIState.MeleeAttack;
            }
            else if (distanceToTarget > spitRange)
            {
                currentState = AIState.Chase;
            }
        }

        void HandleSearching()
        {
            searchTimer -= Time.deltaTime;

            if (searchTimer <= 0f)
            {
                currentState = AIState.Patrol;
                isAggressive = UnityEngine.Random.value < 0.5f;
                return;
            }

            MoveTowards(lastKnownTargetPosition, moveSpeed);
            animator?.Play(AnimWalk);

            if (Vector3.Distance(transform.position, lastKnownTargetPosition) < 2f)
            {
                Vector3 randomDirection = UnityEngine.Random.insideUnitSphere;
                randomDirection.y = 0;
                LookAt(transform.position + randomDirection);
            }
        }

        void MoveTowards(Vector3 targetPosition, float speed)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            rb.velocity = new Vector3(direction.x * speed, rb.velocity.y, direction.z * speed);

            if (UnityEngine.Random.value < 0.05f)
                PlaySound(movementSounds);
        }

        void LookAt(Vector3 targetPosition)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            if (direction != Vector3.zero)
            {
                transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.LookRotation(direction), Time.deltaTime * 30f);
            }
        }

        void WaitAtPatrolPointTask()
        {
            currentState = AIState.Idle;
            ScheduleTask(() => {
                if (currentTarget == null)
                {
                    currentState = AIState.Patrol;
                }
            }, UnityEngine.Random.Range(2f, 4f));
        }

        IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;
            lastMeleeTime = Time.time;

            animator?.Play(AnimBite);

            yield return new WaitForSeconds(0.3f);

            PlaySound(new AudioClip[] { biteSound });

            if (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= meleeRange)
            {
                Debug.Log($"{gameObject.name} bites {currentTarget.name} for {meleeDamage} damage!");
                if (currentTarget.TryGetComponent(out HeadcrabAI headcrab))
                {
                    headcrab.TakeDamage(meleeDamage);
                }
                else if (currentTarget.TryGetComponent(out Houndeye houndeye))
                {
                    houndeye.TakeDamage(meleeDamage);
                }
                else if (currentTarget.TryGetComponent(out BullSquid bullSquid))
                {
                    bullSquid.TakeDamage(meleeDamage);
                }
                else if(currentTarget.TryGetComponent(out GNPC npc))
                {
                    npc.TakeDamage(meleeDamage);
                }
                else if (currentTarget.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(meleeDamage);
                }
            }

            if (currentTarget != null && currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                Vector3 knockbackDirection = (currentTarget.position - transform.position).normalized;
                knockbackDirection.y = 0.5f;
                GTPlayer.Instance.DoLaunch(knockbackDirection * 10f);
            }

            yield return new WaitForSeconds(0.4f);
            isAttacking = false;
            currentState = AIState.Chase;
        }

        IEnumerator PerformRangedAttack()
        {
            isAttacking = true;
            lastSpitTime = Time.time;

            animator?.Play(AnimSpit);

            yield return new WaitForSeconds(0.2f);

            Debug.Log($"{gameObject.name} spits acid at {currentTarget?.name} for {spitDamage} damage!");

            try
            {
                if (spitOrigin != null && findBone("Spit1") != null && currentTarget != null)
                {
                    var spitParticle = findBone("Spit1").GetComponent<ParticleSystem>();
                    if (spitParticle != null)
                    {
                        spitParticle.Play();
                        PlaySound(new AudioClip[] { spitSound });

                        Bounds spitBounds = spitParticle.shape.enabled
                            ? new Bounds(spitOrigin.position, Vector3.one * spitRange)
                            : spitParticle.GetComponent<Renderer>()?.bounds ?? new Bounds(spitOrigin.position, Vector3.one * spitRange);

                        Vector3 toTarget = (currentTarget.position - spitOrigin.position);
                        float distance = toTarget.magnitude;
                        float angle = Vector3.Angle(-spitOrigin.right, toTarget);

                        Debug.Log($"BullSquid: Spit angle: {angle}, distance: {distance}, contains: {spitBounds.Contains(currentTarget.position)}");

                        if (distance <= spitRange && spitBounds.Contains(currentTarget.position))
                        {
                            Debug.Log($"{gameObject.name} acid spit hits {currentTarget.name} for {spitDamage} damage!");

                            if (currentTarget.TryGetComponent(out HeadcrabAI headcrab))
                            {
                                headcrab.TakeDamage(spitDamage);
                            }
                            else if (currentTarget.TryGetComponent(out Houndeye houndeye))
                            {
                                houndeye.TakeDamage(spitDamage);
                            }
                            else if (currentTarget.TryGetComponent(out BullSquid bullSquid))
                            {
                                bullSquid.TakeDamage(spitDamage);
                            }
                            else if (currentTarget.root == GorillaTagger.Instance.transform.root)
                            {
                                GTHealth.Instance.Damage(spitDamage);
                            }
                        }
                    }
                    else
                    {
                        Debug.LogWarning("BullSquid: No ParticleSystem found on spit origin's first child.");
                    }
                }
                else
                {
                    Debug.LogWarning("BullSquid: Spit origin or target not set, or no child for particle system.");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"BullSquid: Error performing ranged attack: {e.Message}");
            }

            bool isMoving = rb != null && rb.velocity.sqrMagnitude > 0.1f;
            nextSpitTime = Time.time + (isMoving ? 5f : 0.5f);

            yield return new WaitForSeconds(0.5f);
            isAttacking = false;
            currentState = AIState.Chase;
        }

        IEnumerator IdleAnimationRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(idleAnimationInterval + UnityEngine.Random.Range(-1f, 2f));

                if (currentState == AIState.Idle && !isAttacking && !isDead)
                {
                    string[] idleAnims = { AnimIdleLook, AnimIdleGrowl, AnimIdleScratch };
                    animator?.Play(idleAnims[UnityEngine.Random.Range(0, idleAnims.Length)]);
                    PlaySound(growlSounds);
                }
            }
        }

        void PlaySound(AudioClip[] clips)
        {
            if (clips != null && clips.Length > 0 && audioSource != null)
            {
                AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
                if (clip != null)
                    audioSource.PlayOneShot(clip);
            }
        }
    }
}
