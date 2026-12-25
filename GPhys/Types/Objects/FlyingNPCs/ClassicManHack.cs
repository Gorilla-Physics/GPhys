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
using UnityEngine;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class ClassicManHack : GNPC
    {
        public override string NpcClass => "Combine";

        public enum State
        { Idle, Patrol, Hunt, Attack, Burst, Stunned, Dead }

        private State currentState = State.Patrol;
        private State previousState;

        public Transform target;
        public float detectRange = 24f;
        public float loseTargetRange = 40f;
        public float patrolSpeed = 9f;
        public float chaseSpeed = 18f;
        public float burstSpeed = 25f;
        public float attackRange = 3.2f;
        public float attackDamage = 20f;
        public float attackCooldown = 0.85f;
        public float turnSpeed = 12f;
        public float patrolRadius = 16f;
        public float patrolChangeInterval = 5f;

        public float chargeMinDistance = 6f;
        public float burstDuration = 1f;
        public float nextBurstCooldown = 2f;
        public float engineStallTime = 0.5f;
        public float bladeSpinSpeed = 20f;
        public float maxEnginePower = 1f;
        public float enginePowerScale = 1f;
        public float waterSuspendTime = 1f;

        public AudioSource audioSource;
        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] engineSounds;
        public AudioClip[] grindSounds;
        public AudioClip[] sliceSounds;
        public ParticleSystem attackEffect;
        public ParticleSystem sparkEffect;
        public Light eyeGlow;
        public Rigidbody rb;
        public Collider bodyCollider;
        public bool isRemoteControlled = false;
        public Camera remoteControlCamera;

        private Vector3 forceVelocity = Vector3.zero;
        private Vector3 targetBanking = Vector3.zero;
        private Vector3 currentBanking = Vector3.zero;
        private Vector3 burstDirection = Vector3.zero;
        private float nextBurstTime = 0f;
        private float burstEndTime = 0f;
        private float engineStallEndTime = 0f;
        private float lastAttackTime = 0f;
        private float lastCollisionTime = 0f;
        private bool isShowingHostile = false;
        private bool bladesActive = true;
        private bool isHeldByPlayer = false;
        private bool inWater = false;
        private float waterSuspendEndTime = 0f;

        private Animator animator;
        private static readonly string ANIM_IDLE = "Fly";
        private static readonly string ANIM_FLY = "Fly";
        private static readonly string ANIM_HOVER = "Fly";
        private static readonly string ANIM_ATTACK = "Fly";
        private static readonly string ANIM_DEAD = "Stop";

        private Vector3 patrolTarget;
        private float lastStateChangeTime;
        private float lastSoundTime;
        private const float soundInterval = 2.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private static readonly List<ClassicManHack> allManhacks = new List<ClassicManHack>();
        private List<ClassicManHack> nearbySquad = new List<ClassicManHack>();
        private float lastSquadUpdate = 0f;
        private const float squadUpdateInterval = 1f;
        private const float squadRange = 12f;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 25f;
            base.Start();

            rb = GetComponent<Rigidbody>();
            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();
            bodyCollider = GetComponent<Collider>();

            lastStateChangeTime = Time.time;
            SetRandomPatrolTarget();

            remoteControlCamera = GetComponentInChildren<Camera>(true);
            if (remoteControlCamera != null)
                remoteControlCamera.enabled = isRemoteControlled;

            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (rb != null)
            {
                rb.freezeRotation = false;
                rb.mass = 7f;
                rb.drag = 1.5f;
                rb.useGravity = false;
            }

            allManhacks.RemoveAll(m => m == null);
            allManhacks.Add(this);

            SetupEyeGlow();
            StartEngine();
        }

        protected override void Update()
        {
            if (IsNetworkReplica) return;
            base.Update();
            if (isDead) return;

            UpdatePhysics();

            if (isRemoteControlled)
            {
                animator?.Play(ANIM_FLY);
                return;
            }

            UpdateWaterStatus();
            UpdateSquadBehavior();
            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                target = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            float distanceToTarget = GetDistanceToTarget();

            if (target != null && distanceToTarget > loseTargetRange)
            {
                target = null;
            }

            // close enough to cut something?
            if (distanceToTarget <= attackRange && Time.time >= lastAttackTime + attackCooldown)
            {
                // can damage
                ChangeState(State.Attack);
            }

            UpdateState(distanceToTarget);
            HandleState(distanceToTarget);
            UpdateEyeGlow();
            PlayRandomSounds();
        }

        private void UpdatePhysics()
        {
            if (rb == null) return;

            AddBanking();

            if (Time.time < engineStallEndTime)
            {
                enginePowerScale = Mathf.Lerp(enginePowerScale, 0.3f, Time.deltaTime * 2f);
            }
            else
            {
                enginePowerScale = Mathf.Lerp(enginePowerScale, maxEnginePower, Time.deltaTime * 2f);
            }

            if (Time.time < waterSuspendEndTime)
            {
                enginePowerScale *= 0.1f;
            }

            if (forceVelocity.magnitude > 0.1f)
            {
                rb.velocity += forceVelocity;
                forceVelocity = Vector3.Lerp(forceVelocity, Vector3.zero, Time.deltaTime * 5f);
            }

            MaintainGroundHeight();
        }

        private void AddBanking()
        {
            if (rb == null) return;

            Vector3 velocity = rb.velocity;
            float bankX = Mathf.Clamp(-velocity.x * 0.5f, -20f, 20f);
            float bankZ = Mathf.Clamp(-velocity.z * 0.5f, -20f, 20f);

            Vector3 eulerAngles = transform.eulerAngles;
            eulerAngles.x = Mathf.LerpAngle(eulerAngles.x, bankX, Time.deltaTime * 2f);
            eulerAngles.z = Mathf.LerpAngle(eulerAngles.z, bankZ, Time.deltaTime * 2f);
            transform.eulerAngles = eulerAngles;
        }

        private void MaintainGroundHeight()
        {
            const float minGroundHeight = 1.5f;

            RaycastHit hit;
            if (Physics.Raycast(transform.position, Vector3.down, out hit, minGroundHeight, groundLayer))
            {
                float distToGround = hit.distance;
                if (distToGround < minGroundHeight && rb.velocity.y <= 0)
                {
                    float upwardForce = (minGroundHeight - distToGround) * 50f;
                    rb.AddForce(Vector3.up * upwardForce, ForceMode.Force);
                }
            }
        }

        private void UpdateWaterStatus()
        {
            bool wasInWater = inWater;
            inWater = transform.position.y < 0;

            if (inWater != wasInWater)
            {
                if (inWater)
                {
                    waterSuspendEndTime = Time.time + waterSuspendTime;
                    CreateSplash();
                }
                else
                {
                    CreateSplash();
                }
            }
        }

        private void CreateSplash()
        {
            if (attackEffect != null)
            {
                attackEffect.transform.position = transform.position;
                attackEffect.Play();
            }
        }

        private void UpdateSquadBehavior()
        {
            if (Time.time - lastSquadUpdate < squadUpdateInterval) return;
            lastSquadUpdate = Time.time;

            allManhacks.RemoveAll(m => m == null || m.isDead);
            nearbySquad.Clear();

            foreach (var manhack in allManhacks)
            {
                if (manhack != this && manhack != null && !manhack.isDead)
                {
                    float distance = Vector3.Distance(transform.position, manhack.transform.position);
                    if (distance <= squadRange)
                    {
                        nearbySquad.Add(manhack);
                    }
                }
            }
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
                cachedNPCs.AddRange(GNPC.FindTargets());
                lastNPCCacheTime = Time.time;
            }

            foreach (var npc in cachedNPCs)
            {
                if (npc != null && !npc.IsDead && !npc.IsCombine)
                    sharedPotentialTargets.Add(npc.transform);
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

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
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
                    else if (distanceToTarget <= chargeMinDistance && Time.time >= nextBurstTime && CanBurstAttack())
                        newState = State.Burst;
                    else if (distanceToTarget <= attackRange)
                        newState = State.Attack;
                    break;

                case State.Attack:
                    if (target == null || distanceToTarget > loseTargetRange)
                        newState = State.Patrol;
                    else if (distanceToTarget > attackRange)
                        newState = State.Hunt;
                    break;

                case State.Burst:
                    if (Time.time >= burstEndTime)
                        newState = target != null ? State.Hunt : State.Patrol;
                    break;

                case State.Stunned:
                    if (Time.time >= engineStallEndTime)
                        newState = target != null ? State.Hunt : State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private bool CanBurstAttack()
        {
            if (target == null) return false;

            Vector3 dirToTarget = (target.position - transform.position).normalized;
            Vector3 currentDir = rb.velocity.normalized;
            float dot = Vector3.Dot(currentDir, dirToTarget);

            return dot > 0.75f && Time.time >= nextBurstTime;
        }

        private void ChangeState(State newState)
        {
            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Burst:
                    StartBurstAttack();
                    break;

                case State.Attack:
                    StartNamedCoroutine("Attack", PerformAttack());
                    break;

                case State.Stunned:
                    StunManhack();
                    break;
            }
        }

        private void StartBurstAttack()
        {
            if (target == null) return;

            burstDirection = (target.position - transform.position).normalized;
            burstEndTime = Time.time + burstDuration;
            nextBurstTime = Time.time + burstDuration + nextBurstCooldown;

            ShowHostile(true);
            PlaySound(alertSounds);
        }

        private void StunManhack()
        {
            engineStallEndTime = Time.time + engineStallTime;
            ShowHostile(false);
            PlaySound(grindSounds);
        }

        private void ShowHostile(bool hostile)
        {
            isShowingHostile = hostile;
        }

        private void HandleState(float distanceToTarget)
        {
            switch (currentState)
            {
                case State.Idle:
                    animator?.Play(ANIM_IDLE);
                    HoverInPlace();
                    break;

                case State.Patrol:
                    animator?.Play(ANIM_FLY);
                    Patrol();
                    break;

                case State.Hunt:
                    animator?.Play(ANIM_FLY);
                    HuntTarget();
                    break;

                case State.Attack:
                    animator?.Play(ANIM_HOVER);
                    HoverNearTarget();
                    break;

                case State.Burst:
                    animator?.Play(ANIM_ATTACK);
                    ExecuteBurst();
                    break;

                case State.Stunned:
                    animator?.Play(ANIM_HOVER);
                    HoverInPlace();
                    break;

                case State.Dead:
                    animator?.Play(ANIM_DEAD);
                    break;
            }
        }

        private void ExecuteBurst()
        {
            if (rb == null) return;

            Vector3 targetVelocity = burstDirection * burstSpeed;
            rb.velocity = Vector3.Lerp(rb.velocity, targetVelocity, Time.deltaTime * 8f);

            if (burstDirection.magnitude > 0.1f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(burstDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * turnSpeed);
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
            if (dir.magnitude < 1.5f)
            {
                SetRandomPatrolTarget();
                return;
            }
            MoveTowards(dir.normalized, patrolSpeed);
        }

        private void HuntTarget()
        {
            if (target == null) return;
            Vector3 targetPos = target.position;
            MoveTowards((targetPos - transform.position).normalized, chaseSpeed);
            LookAt(target.position, turnSpeed);
        }

        private void HoverNearTarget()
        {
            if (target == null) return;
            Vector3 targetPos = target.position;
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

        private void HoverInPlace()
        {
            if (rb != null)
            {
                rb.velocity = Vector3.Lerp(rb.velocity, Vector3.zero, Time.deltaTime * 2f);
            }
        }

        private void MoveTowards(Vector3 direction, float speed)
        {
            if (rb == null) return;

            Vector3 targetVelocity = direction * speed * enginePowerScale;
            rb.velocity = Vector3.Lerp(rb.velocity, targetVelocity, Time.deltaTime * 5f);
        }

        private bool CanSeeTarget()
        {
            if (target == null) return false;

            Vector3 dirToTarget = (target.position - transform.position).normalized;
            float angle = Vector3.Angle(transform.forward, dirToTarget);
            float distance = Vector3.Distance(transform.position, target.position);

            return distance <= detectRange && angle < 150f;
        }

        private IEnumerator PerformAttack()
        {
            lastAttackTime = Time.time;
            PlaySound(attackSounds);

            if (target.transform.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(attackDamage, "ManHack");
            }
            else
            {
                var npc = target.GetComponent<GNPC>();
                if (npc != null && !npc.IsCombine)
                {
                    npc.TakeDamage(attackDamage, "ManHack");
                }
            }

            yield return new WaitForSeconds(0.02f);
        }

        public override void TakeDamage(float damage)
        {
            base.TakeDamage(damage);

            if (!isDead)
            {
                ChangeState(State.Stunned);

                if (rb != null)
                {
                    Vector3 knockback = UnityEngine.Random.insideUnitSphere * damage * 0.5f;
                    forceVelocity += knockback;
                }

                if (sparkEffect != null)
                {
                    sparkEffect.transform.position = transform.position;
                    sparkEffect.Play();
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsNetworkReplica) return;
            if (Time.time - lastCollisionTime < 0.1f) return;
            lastCollisionTime = Time.time;

            var hitEntity = collision.gameObject;

            if (currentState == State.Attack || currentState == State.Burst)
            {
                if (hitEntity == target?.gameObject)
                {
                    PerformSlice(hitEntity, collision);
                }
            }
            else
            {
                PerformBump(collision);
            }
        }

        private void PerformSlice(GameObject hitEntity, Collision collision)
        {
            var npc = hitEntity.GetComponent<GNPC>();

            if (attackEffect != null) attackEffect.Play();
            PlaySound(sliceSounds);

            if (npc != null && !npc.IsCombine)
            {
                npc.TakeDamage(attackDamage, "ManHack");
            }
            else if (target != null && target.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(attackDamage, "ManHack");
            }

            Vector3 bounceDir = (transform.position - hitEntity.transform.position).normalized;
            forceVelocity += bounceDir * 10f;

            burstEndTime = Time.time - 0.1f;
            nextBurstTime = Time.time + nextBurstCooldown;
        }

        private void PerformBump(Collision collision)
        {
            if (sparkEffect != null)
            {
                sparkEffect.transform.position = collision.contacts[0].point;
                sparkEffect.Play();
            }

            PlaySound(grindSounds);

            Vector3 reflectDir = Vector3.Reflect(rb.velocity.normalized, collision.contacts[0].normal);
            forceVelocity += reflectDir * rb.velocity.magnitude * 0.5f;
        }

        private void SetupEyeGlow()
        {
            if (eyeGlow != null)
            {
                eyeGlow.color = Color.red;
                eyeGlow.intensity = 2f;
                eyeGlow.range = 5f;
            }
        }

        private void UpdateEyeGlow()
        {
            if (eyeGlow == null) return;

            switch (currentState)
            {
                case State.Stunned:
                    eyeGlow.color = Color.yellow;
                    eyeGlow.intensity = Mathf.PingPong(Time.time * 10f, 2f);
                    break;

                case State.Burst:
                case State.Attack:
                    eyeGlow.color = Color.red;
                    eyeGlow.intensity = 3f;
                    break;

                default:
                    eyeGlow.color = Color.red;
                    eyeGlow.intensity = 1f;
                    break;
            }
        }

        private void StartEngine()
        {
            bladesActive = true;
            PlaySound(engineSounds);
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

        protected override void Think()
        { }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlaySound(deathSounds);

            if (bodyCollider != null) bodyCollider.enabled = false;
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            allManhacks.Remove(this);

            if (attackEffect != null)
            {
                attackEffect.transform.position = transform.position;
                attackEffect.Play();
            }

            Destroy(gameObject, 2.5f);
        }

        protected override void OnDestroy()
        {
            allManhacks.Remove(this);
            base.OnDestroy();
        }

        public override string GetCurrentState() => currentState.ToString();
    }
}
