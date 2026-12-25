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
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class ControlSphere : GNPC
    {
        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("sph_idle1"),
            GSounds.Get("sph_idle2"),
        };
        private static AudioClip[] _AlertSoundsClips;
        internal static AudioClip[] AlertSounds => _AlertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("sph_alert1"),
        };
        private static AudioClip[] _PainSoundsClips;
        internal static AudioClip[] PainSounds => _PainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("sph_pain1"),
        };
        internal static AudioClip MotorSound => GSounds.Get("sph_motor1");

        public override string NpcClass => "Xen-DangerousAll";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Attack,
            Dead
        }

        private State currentState = State.Idle;
        private State previousState;

        public float floatSpeed = 50f;
        public float alertSpeed = 80f;
        public float turnSpeed = 120f;
        public float detectRange = 25f;
        public float loseTargetRange = 30f;
        public float patrolRadius = 15f;

        public float attackRange = 30f;
        public float attackDamage = 10f;
        public float attackCooldown = 3f;
        public int electricalBoltCount = 8;
        public float boltRange = 15f;

        public float maxBankAngle = 45f;
        public float bankSpeed = 3f;
        public float bankSensitivity = 1f;

        public Transform player;
        public AudioSource audioSource;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;
        public Light sphereLight;
        public ParticleSystem electricalEffect;
        public LineRenderer[] electricalBolts;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip motorSound;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private Vector3 velocity;
        private Vector3 previousPosition;
        private float currentBankAngle = 0f;

        private float lastAttackTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float nextPatrolTime = 0f;

        private bool isAttacking = false;
        private bool lowHealthMode = false;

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
            maxHealth = 60f;
            isCombine = true;
            isDangerous = true;

            base.Start();

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            if (rb != null)
            {
                rb.useGravity = false;
                rb.freezeRotation = true;
                rb.mass = 50f;
                rb.drag = 2f;
            }

            if (electricalBolts == null || electricalBolts.Length < electricalBoltCount)
            {
                electricalBolts = new LineRenderer[electricalBoltCount];
                for (int i = 0; i < electricalBoltCount; i++)
                {
                    GameObject boltObj = new GameObject($"ElectricalBolt_{i}");
                    boltObj.transform.SetParent(transform);
                    LineRenderer lr = boltObj.AddComponent<LineRenderer>();
                    lr.material = Plugin.Instance.electricBoltMat;
                    lr.startWidth = 0.1f;
                    lr.endWidth = 0.05f;
                    lr.positionCount = 2;
                    lr.enabled = false;
                    electricalBolts[i] = lr;
                }
            }

            SetRandomPatrolTarget();
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            lastStateChangeTime = Time.time;
            previousPosition = transform.position;

            if (motorSound != null && audioSource != null)
            {
                audioSource.clip = motorSound;
                audioSource.loop = true;
                audioSource.Play();
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean, attempt nine hundred
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateBankingRotation();
            SetBallsackOpening();
            PlayRandomSounds();
        }

        private void UpdateBankingRotation()
        {
            Vector3 currentPosition = transform.position;
            Vector3 movementVector = currentPosition - previousPosition;

            float bankAngle = 0f;
            float pitchAngle = 0f;

            if (movementVector.magnitude > 0.01f)
            {
                Vector3 movementDirection = movementVector.normalized;
                Vector3 forwardDirection = transform.forward;
                Vector3 rightDirection = transform.right;
                Vector3 upDirection = transform.up;

                float horizontalDot = Vector3.Dot(movementDirection, rightDirection);
                bankAngle = horizontalDot * maxBankAngle * bankSensitivity;

                float verticalDot = Vector3.Dot(movementDirection, upDirection);
                pitchAngle = -verticalDot * maxBankAngle * 0.5f * bankSensitivity;

                if (Mathf.Abs(Vector3.Dot(movementDirection, forwardDirection)) > 0.1f)
                {
                    Vector3 horizontalMovement = new Vector3(movementVector.x, 0f, movementVector.z);
                    if (horizontalMovement.magnitude > 0.01f)
                    {
                        Vector3 horizontalDirection = horizontalMovement.normalized;
                        Vector3 forwardHorizontal = new Vector3(forwardDirection.x, 0f, forwardDirection.z).normalized;

                        Vector3 cross = Vector3.Cross(forwardHorizontal, horizontalDirection);
                        float turnRate = cross.y * horizontalMovement.magnitude * bankSensitivity;
                        bankAngle += turnRate * maxBankAngle * 0.5f;
                    }
                }
            }

            bankAngle = Mathf.Clamp(bankAngle, -maxBankAngle, maxBankAngle);
            pitchAngle = Mathf.Clamp(pitchAngle, -maxBankAngle * 0.5f, maxBankAngle * 0.5f);

            currentBankAngle = Mathf.Lerp(currentBankAngle, bankAngle, Time.deltaTime * bankSpeed);
            float currentPitchAngle = Mathf.Lerp(
                transform.rotation.eulerAngles.x > 180f ? transform.rotation.eulerAngles.x - 360f : transform.rotation.eulerAngles.x,
                pitchAngle,
                Time.deltaTime * bankSpeed
            );

            if (Mathf.Abs(currentBankAngle) > 0.1f || Mathf.Abs(currentPitchAngle) > 0.1f)
            {
                Quaternion bankRotation = Quaternion.AngleAxis(currentBankAngle, transform.forward);

                Quaternion pitchRotation = Quaternion.AngleAxis(currentPitchAngle, transform.right);

                transform.rotation = transform.rotation * bankRotation * pitchRotation;
            }

            previousPosition = currentPosition;
        }

        public bool lastBallsackSeen = false;

        public float ballsackOpenAmount = 0f;
        public float ballsackClosedAmount = 1f;
        public float ballsackOpenCloseSpeed = 7f;
        public float ballsackOpenTime = 0f;
        public float ballsackOpenDuration = 0.5f;
        public float ballsackCloseTime = 0f;
        public float ballsackCloseDuration = 0.5f;

        public void SetBallsackOpening()
        {
            if (animator == null)
                return;
            if (currentTarget == null)
                return;

            bool canSee = CanSeeTarget(currentTarget);

            if (canSee)
            {
                animator.Play("ballsackopen", 1, 0f);
                ballsackOpenTime += Time.deltaTime * ballsackOpenCloseSpeed;

                float t = Mathf.Clamp01(ballsackOpenTime / ballsackOpenDuration);
                float amount = Mathf.Lerp(ballsackClosedAmount, ballsackOpenAmount, t);

                animator.SetLayerWeight(1, amount);
                lastBallsackSeen = true;

                if (t >= 1f) ballsackOpenTime = ballsackOpenDuration;
            }
            else
            {
                animator.Play("ballsackclosed", 1, 0f);
                ballsackCloseTime += Time.deltaTime * ballsackOpenCloseSpeed;

                float t = Mathf.Clamp01(ballsackCloseTime / ballsackCloseDuration);
                float amount = Mathf.Lerp(ballsackOpenAmount, ballsackClosedAmount, t);

                animator.SetLayerWeight(1, amount);
                lastBallsackSeen = false;

                if (t >= 1f) ballsackCloseTime = ballsackCloseDuration;
            }
        }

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
                var npcs = GNPC.TargetableNPCs;
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead)
                    continue;
                if (npc is ControlSphere)
                    continue;

                if (npc is ClassicScientist sci && !sci.IsDead)
                    sharedPotentialTargets.Add(sci.transform);
                else if (npc is ClassicBarneyCalhoun barney && !barney.IsDead)
                    sharedPotentialTargets.Add(barney.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime)
                return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance > detectRange)
                    continue;

                if (CanSeeTarget(target) && distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;

                    if (currentState == State.Idle || currentState == State.Patrol)
                    {
                        ChangeState(State.Alert);
                        PlaySound(alertSounds);
                    }
                }
                else
                {
                    lastKnownTargetPosition = bestTarget.position;
                }
            }
            else if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance > loseTargetRange)
                {
                    currentTarget = null;
                    if (currentState != State.Idle && currentState != State.Patrol)
                        ChangeState(State.Patrol);
                }
            }

            player = currentTarget;
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null)
                return false;

            Vector3 dirToTarget = (target.position - transform.position).normalized;
            float distance = Vector3.Distance(transform.position, target.position);

            if (Physics.Raycast(transform.position, dirToTarget, distance, groundLayer))
                return false;

            return true;
        }

        private void UpdateState()
        {
            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > 5f && UnityEngine.Random.value < 0.3f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (Vector3.Distance(transform.position, patrolTarget) < 2f || timeSinceStateChange > 10f)
                        SetRandomPatrolTarget();
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Idle;
                    else if (timeSinceStateChange > 1f)
                        newState = State.Attack;
                    break;

                case State.Attack:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else if (!isAttacking && Time.time - lastAttackTime >= attackCooldown)
                    {
                        float distance = Vector3.Distance(transform.position, currentTarget.position);
                        if (distance <= attackRange)
                        {
                            StartNamedCoroutine("ElectricalAttack", PerformElectricalAttack());
                        }
                    }
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("ElectricalAttack");

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Patrol:
                    SetRandomPatrolTarget();
                    break;
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Idle:
                    HandleIdle();
                    break;

                case State.Patrol:
                    HandlePatrol();
                    break;

                case State.Alert:
                    HandleAlert();
                    break;

                case State.Attack:
                    HandleAttack();
                    break;
            }
        }

        private void HandleIdle()
        {
            PlayAnim("sphere_idle");
            velocity = Vector3.Lerp(velocity, Vector3.zero, Time.deltaTime * 3f);
            ApplyMovement();
        }

        private void HandlePatrol()
        {
            PlayAnim("sphere_fly");

            Vector3 direction = (patrolTarget - transform.position).normalized;
            velocity = Vector3.Lerp(velocity, direction * floatSpeed, Time.deltaTime * 2f);

            LookAt(patrolTarget, turnSpeed * 0.5f);
            ApplyMovement();
        }

        private void HandleAlert()
        {
            PlayAnim("sphere_alert");

            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
                velocity = Vector3.Lerp(velocity, Vector3.zero, Time.deltaTime * 4f);
            }

            ApplyMovement();
        }

        private void HandleAttack()
        {
            PlayAnim("sphere_attack");

            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);

                Vector3 targetPos = currentTarget.position + Vector3.up * 3f;
                Vector3 direction = (targetPos - transform.position).normalized;
                velocity = Vector3.Lerp(velocity, direction * alertSpeed * 0.5f, Time.deltaTime * 1.5f);
            }

            ApplyMovement();
        }

        private void ApplyMovement()
        {
            if (rb != null)
            {
                rb.velocity = velocity;
            }
        }

        protected internal override float PossessedAttackInterval => .1f;

        protected internal override void OnPossessed() => currentTarget = null;
        protected internal override void OnPossessionEnded()
        {
            currentTarget = null;
            velocity = Vector3.zero;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || isAttacking || Time.time < lastAttackTime + attackCooldown) return false;
            currentTarget = PossessionAimVictim(aim, attackRange);
            StartCoroutine(PerformElectricalAttack());
            return true;
        }

        private IEnumerator PerformElectricalAttack()
        {
            isAttacking = true;
            lastAttackTime = Time.time;

            PlayAnim("sphere_attack");
            if (attackSounds != null && attackSounds.Length > 0)
                PlaySound(new AudioClip[] { attackSounds[0] });

            yield return new WaitForSeconds(0.3f);

            if (currentTarget != null || isBeingMindControlled)
            {
                FireElectricalBolts();
                DealElectricalDamage();
            }

            yield return new WaitForSeconds(0.5f);

            isAttacking = false;
        }

        private void FireElectricalBolts()
        {
            if (electricalBolts == null || currentTarget == null && !isBeingMindControlled)
                return;

            Vector3 spherePos = transform.position;

            for (int i = 0; i < electricalBoltCount; i++)
            {
                Vector3 startPos = spherePos + Random.insideUnitSphere * 2f;
                Vector3 endPos;

                if (i < 2)
                {
                    endPos = (currentTarget ? currentTarget.position : PossessionAimPoint(PossessionAimDirection, attackRange)) + Random.insideUnitSphere * 1f;
                }
                else
                {
                    endPos = spherePos + Random.insideUnitSphere * boltRange;
                }

                RaycastHit hit;
                if (Physics.Raycast(startPos, (endPos - startPos).normalized, out hit, Vector3.Distance(startPos, endPos), groundLayer))
                {
                    endPos = hit.point;
                }

                StartNamedCoroutine($"ElectricalBolt_{i}", ShowElectricalBolt(i, startPos, endPos));
            }

            if (electricalEffect != null)
            {
                electricalEffect.Play();
            }

            PlaySound(attackSounds);
        }

        private IEnumerator ShowElectricalBolt(int boltIndex, Vector3 startPos, Vector3 endPos)
        {
            if (boltIndex >= electricalBolts.Length)
                yield break;

            LineRenderer bolt = electricalBolts[boltIndex];
            bolt.enabled = true;
            bolt.SetPosition(0, startPos);
            bolt.SetPosition(1, endPos);

            for (int i = 0; i < 3; i++)
            {
                bolt.enabled = true;
                yield return new WaitForSeconds(0.05f);
                bolt.enabled = false;
                yield return new WaitForSeconds(0.02f);
            }

            bolt.enabled = false;
        }

        private void DealElectricalDamage()
        {
            if (currentTarget == null)
                return;

            float distance = Vector3.Distance(transform.position, currentTarget.position);
            if (distance <= attackRange)
            {
                if (DamageWhilePossessed(currentTarget, attackDamage, GTHealth.DamageType.Shock)) return;
                if (currentTarget.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(attackDamage, GTHealth.DamageType.Shock, "Control Sphere");
                }
                else if (currentTarget.GetComponent<GNPC>() != null)
                {
                    var npc = currentTarget.GetComponent<GNPC>();
                    npc.TakeDamage(attackDamage, "Control Sphere");
                }
            }
        }

        private void SetRandomPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * patrolRadius;
            patrolTarget = transform.position + new Vector3(randomOffset.x, UnityEngine.Random.Range(-5f, 10f), randomOffset.y);
            nextPatrolTime = Time.time + UnityEngine.Random.Range(5f, 10f);
        }

        private void PlayAnim(string animName)
        {
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;
            var clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip)
                audioSource.PlayOneShot(clip);
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 4f && UnityEngine.Random.value < 0.1f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        public override string GetCurrentState() => currentState.ToString();

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(painSounds);
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim("sphere_death");
            PlaySound(deathSounds);

            if (rb != null)
            {
                rb.useGravity = true;
                rb.velocity = Vector3.zero;
            }

            if (audioSource != null && audioSource.isPlaying && audioSource.clip == motorSound)
            {
                audioSource.Stop();
            }

            if (electricalBolts != null)
            {
                foreach (var bolt in electricalBolts)
                {
                    if (bolt != null)
                        bolt.enabled = false;
                }
            }

            Destroy(gameObject, 3f);
        }
    }
}
