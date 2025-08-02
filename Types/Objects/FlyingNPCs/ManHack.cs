using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GPhys.Types.Abstracts;
using GorillaLocomotion;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class ManHack : GNPC
    {
        public enum State { Idle, Patrol, Hunt, Attack, Dead }
        private State currentState = State.Patrol;
        private State previousState;

        public Transform target;
        public float detectRange = 24f;
        public float loseTargetRange = 40f;
        public float patrolSpeed = 9f;
        public float chaseSpeed = 18f;
        public float attackRange = 3.2f;
        public float attackDamage = 40f;
        public float attackCooldown = 0.85f;
        public float turnSpeed = 12f;
        public float patrolRadius = 16f;
        public float patrolChangeInterval = 5f;

        public AudioSource audioSource;
        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] deathSounds;
        public ParticleSystem attackEffect;
        public Rigidbody rb;
        public Collider bodyCollider;
        public bool isRemoteControlled = false;
        public Camera remoteControlCamera;

        private Animator animator;
        private static readonly string ANIM_IDLE = "Fly";
        private static readonly string ANIM_FLY = "Fly";
        private static readonly string ANIM_HOVER = "Fly";
        private static readonly string ANIM_ATTACK = "Fly";
        private static readonly string ANIM_DEAD = "Stop";

        private Vector3 patrolTarget;
        private float lastStateChangeTime;
        private float lastAttackTime;
        private float lastSoundTime;
        private const float soundInterval = 2.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;

        private static readonly List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 2.0f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 5.0f;


        protected override void Start()
        {
            isCombine = true;
            maxHealth = 60f;
            base.Start();
            rb = GetComponent<Rigidbody>();
            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();
            bodyCollider = GetComponent<Collider>();
            lastStateChangeTime = Time.time;
            SetRandomPatrolTarget();
            remoteControlCamera = GetComponentInChildren<Camera>(true);
            remoteControlCamera.enabled = isRemoteControlled;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            rb.freezeRotation = true; // Prevent physics rotation interference
        }

        protected override void Update()
        {
            base.Update();
            if (isDead) return;
            AddBanking();
            if (isRemoteControlled)
            {
                animator.Play(ANIM_FLY);
                return;
            }
            if (target != null)
            {
                float dist = Vector3.Distance(transform.position, target.position);
                if (dist > loseTargetRange)
                {
                    Debug.Log($"Target lost due to distance {dist}");
                    target = null;
                }
            }
            UpdateGlobalTargetCache();
            if (Time.time >= individualTargetCheckTime)
            {
                target = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }
            if (currentState == State.Attack)
            {
                if (Time.time - lastAttackTime > attackCooldown)
                {
                    StartNamedCoroutine("Attack", PerformAttack());
                }
            }
            float distanceToTarget = GetDistanceToTarget();
            UpdateState(distanceToTarget);
            HandleState(distanceToTarget);
            PlayRandomSounds();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;
            sharedPotentialTargets.Clear();
            if (GTPlayer.Instance != null && GTPlayer.Instance.transform != null)
                sharedPotentialTargets.Add(GTPlayer.Instance.transform);
            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                cachedNPCs.AddRange(GameObject.FindObjectsOfType<GNPC>());
                lastNPCCacheTime = Time.time;
            }
            foreach (var npc in cachedNPCs)
            {
                if (npc != null && !npc.IsDead && !npc.IsCombine) sharedPotentialTargets.Add(npc.transform);
            }
            lastGlobalTargetScanTime = Time.time;
        }

        private Transform FindNearestTarget()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;
            foreach (var t in sharedPotentialTargets)
            {
                if (t == null) continue;
                float distSqr = (t.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < detectRange * detectRange)
                {
                    minDistSqr = distSqr;
                    nearest = t;
                }
            }
            return nearest;
        }

        private float GetDistanceToTarget() => target != null ? Vector3.Distance(transform.position, target.position) : float.MaxValue;

        private void UpdateState(float distanceToTarget)
        {
            State newState = currentState;

            switch (currentState)
            {
                case State.Idle:
                    if (target != null && CanSeeTarget() && distanceToTarget <= detectRange)
                        newState = State.Hunt;
                    else if (Time.time - lastStateChangeTime > patrolChangeInterval)
                        newState = State.Patrol;
                    break;
                case State.Patrol:
                    if (target != null && CanSeeTarget() && distanceToTarget <= detectRange)
                        newState = State.Hunt;
                    else if (Time.time - lastStateChangeTime > patrolChangeInterval)
                        SetRandomPatrolTarget();
                    break;
                case State.Hunt:
                    if (target == null)
                        newState = State.Patrol;
                    else if (distanceToTarget <= attackRange && Time.time - lastAttackTime > attackCooldown)
                        newState = State.Attack;
                    break;
                case State.Attack:
                    if (target == null || distanceToTarget > loseTargetRange)
                        newState = State.Patrol;
                    else if (distanceToTarget > attackRange)
                        newState = State.Hunt;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void AddBanking()
        {
            Vector3 velocity = rb.velocity;
            float bank = Mathf.Clamp(-velocity.x * 0.5f, -20f, 20f);
            transform.localRotation *= Quaternion.Euler(0, 0, bank * Time.deltaTime);
        }

        private void ChangeState(State newState)
        {
            Debug.Log($"Changing state {currentState} to {newState}");
            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            if (currentState == State.Attack)
                StartNamedCoroutine("Attack", PerformAttack());
        }

        private void HandleState(float distanceToTarget)
        {
            switch (currentState)
            {
                case State.Idle:
                    animator.Play(ANIM_IDLE); HoverInPlace(); break;
                case State.Patrol:
                    animator.Play(ANIM_FLY); Patrol(); break;
                case State.Hunt:
                    animator.Play(ANIM_FLY); HuntTarget(); break;
                case State.Attack:
                    animator.Play(ANIM_HOVER); HoverNearTarget(); break;
                case State.Dead:
                    animator.Play(ANIM_DEAD); HoverInPlace(); break;
            }
        }

        private void SetRandomPatrolTarget()
        {
            Vector2 rand = UnityEngine.Random.insideUnitCircle.normalized * patrolRadius;
            patrolTarget = transform.position + new Vector3(rand.x, UnityEngine.Random.Range(1f, 4f), rand.y);
        }

        private void Patrol()
        {
            Vector3 dir = patrolTarget - transform.position;
            if (dir.magnitude < 1.5f) { SetRandomPatrolTarget(); return; }
            MoveTowards(dir.normalized, patrolSpeed);
        }

        private void HuntTarget()
        {
            if (target == null) return;
            Vector3 targetPos = target.position + new Vector3(0, 0f, 0);
            MoveTowards((targetPos - transform.position).normalized, chaseSpeed);
            LookAt(target.position, turnSpeed);
        }

        private void HoverNearTarget()
        {
            if (target == null)
            {
                Debug.Log("HoverNearTarget called but target is null");
                return;
            }
            Vector3 targetPos = target.position + new Vector3(0, 0f, 0);
            MoveTowards((targetPos - transform.position).normalized, patrolSpeed * 0.7f);
            LookAt(target.position, turnSpeed);
        }


        private new void LookAt(Vector3 targetPos, float rotationSpeed)
        {
            Vector3 direction = (targetPos - transform.position).normalized;
            if (direction.sqrMagnitude < 0.001f) return;
            Quaternion lookRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, lookRotation, rotationSpeed * Time.deltaTime * 100f);
        }

        private void HoverInPlace() { if (rb != null) rb.velocity = Vector3.zero; }

        private void MoveTowards(Vector3 direction, float speed)
        {
            if (rb == null) return;
            Vector3 targetVelocity = direction * speed;
            rb.velocity = Vector3.Lerp(rb.velocity, targetVelocity, Time.deltaTime * 5f);
        }

        private bool CanSeeTarget()
        {
            if (target == null) return false;
            Vector3 dirToTarget = (target.position - transform.position).normalized;
            float angle = Vector3.Angle(transform.forward, dirToTarget);
            return Vector3.Distance(transform.position, target.position) <= detectRange && angle < 150f;
        }

        private IEnumerator PerformAttack()
        {
            lastAttackTime = Time.time;
            yield return new WaitForSeconds(0.02f);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (currentState == State.Attack && target != null)
            {
                if (collision.transform == target)
                {
                    var npc = target.GetComponent<GNPC>();
                    if (attackEffect != null) attackEffect.Play();
                    PlaySound(attackSounds);
                    animator.Play(ANIM_ATTACK);
                    if (npc != null && !npc.IsCombine)
                        npc.TakeDamage(attackDamage);
                    else if (target.root == GorillaTagger.Instance.transform.root)
                        GTHealth.Instance.Damage(attackDamage);
                }
            }
        }

        private float lastCollisionDamageTime = 0f;

        private void OnCollisionStay(Collision collision)
        {
            if (currentState == State.Attack && target != null)
            {
                if (collision.transform == target)
                {
                    if (Time.time - lastCollisionDamageTime >= 0.02f)
                    {
                        lastCollisionDamageTime = Time.time;
                        if (attackEffect != null) attackEffect.Play();
                        PlaySound(attackSounds);
                        animator.Play(ANIM_ATTACK);
                        var npc = target.GetComponent<GNPC>();
                        if (npc != null && !npc.IsCombine)
                            npc.TakeDamage(attackDamage);
                        else if (target.root == GorillaTagger.Instance.transform.root)
                            GTHealth.Instance.Damage(attackDamage);
                    }
                }
            }
        }

        private void PlaySound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
                audioSource.PlayOneShot(sounds[UnityEngine.Random.Range(0, sounds.Length)]);
        }

        private void PlayRandomSounds()
        {
            if (Time.time >= lastSoundTime + soundInterval)
            {
                lastSoundTime = Time.time;
                if (UnityEngine.Random.value < 0.15f)
                {
                    PlaySound(idleSounds);
                }
            }
        }

        protected override void Think() { }
        protected override void OnDie()
        {
            currentState = State.Dead;
            PlaySound(deathSounds);
            if (bodyCollider != null) bodyCollider.enabled = false;
            if (rb != null) { rb.isKinematic = true; rb.velocity = Vector3.zero; }
            Destroy(gameObject, 2.5f);
        }

        public override string GetCurrentState() => currentState.ToString();
    }
}