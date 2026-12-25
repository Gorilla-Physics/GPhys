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

namespace GPhys.Types.Objects
{
    public class Manta : GNPC
    {
        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("mantis_fly"),
        };

        public override string NpcClass => passive ? "Friendly" : "Hostile";

        private enum State
        {
            Idle,
            Patrol,
            Circling,
            Hunt,
            Attack,
            Evade,
            Following,
            Dead,
        }

        private State currentState = State.Patrol;

        public bool passive = false;
        public Transform circleTarget;

        public float cruiseSpeed = 11f;
        public float maxSpeed = 20f;
        public float turnSpeed = 5f;
        public float bankAngle = 30f;
        public float stabilizationForce = 5f;
        public float buoyancyForce = 10f;

        public float detectionRange = 20f;
        public float loseTargetRange = 30f;
        public float attackRange = 3f;
        public float attackDamage = 25f;
        public float attackCooldown = 2f;

        public float circleRadius = 15f;
        public float circleHeight = 8f;
        public float verticalOscillation = 3f;
        public float circleSpeed = 1f;

        public AudioClip[] idleSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] deathSounds;
        public AudioSource audioSource;

        public ParticleSystem trailEffect;
        public Light bioluminescentLight;

        private Rigidbody rb;
        private Animator animator;

        private Transform currentTarget;
        private Vector3 patrolDestination;
        private Vector3 currentVelocity;
        private Vector3 targetVelocity;

        private float lastAttackTime = -100f;
        private float lastSoundTime = -100f;
        private float circleAngle = 0f;
        private float wingPhase = 0f;
        private float lastStateChangeTime = 0f;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.3f;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float attackRangeSqr;

        protected override void Start()
        {
            maxHealth = 80f;
            isDangerous = !passive;
            base.Start();

            Initialize();
        }

        private void Initialize()
        {
            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            attackRangeSqr = attackRange * attackRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();

            rb.useGravity = false;
            rb.drag = 1f;
            rb.angularDrag = 5f;
            rb.mass = 50f;

            if (passive && circleTarget != null)
            {
                ChangeState(State.Circling);
            }
            else
            {
                ChangeState(State.Patrol);
                SetRandomPatrolDestination();
            }

            individualTargetCheckTime =
                Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (bioluminescentLight != null)
            {
                bioluminescentLight.enabled = true;
                bioluminescentLight.intensity = UnityEngine.Random.Range(0.5f, 1.5f);
                StartNamedCoroutine("LightPulse", LightPulseRoutine());
            }

            if (trailEffect != null)
            {
                trailEffect.Play();
            }

            StartNamedCoroutine("IdleSounds", IdleSoundRoutine());
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateWingAnimation();
            UpdatePhysics();
        }

        private void Update()
        {
            if (isDead)
                return;
            base.Update();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval)
                return;

            sharedPotentialTargets.Clear();

            if (GTPlayer.Instance != null && GlobalGorillaTransform != null)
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
                if (npc == null || npc.IsDead)
                    continue;
                if (npc is ClassicScientist || npc is ClassicBarneyCalhoun)
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (passive)
                return;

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

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr < detectRangeSqr && distSqr < closestDistance)
                {
                    closestDistance = distSqr;
                    bestTarget = target;
                }
            }

            if (bestTarget != null && currentTarget != bestTarget)
            {
                currentTarget = bestTarget;
                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    ChangeState(State.Hunt);
                }
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                    ChangeState(State.Patrol);
                }
            }
        }

        private void UpdateState()
        {
            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (timeSinceStateChange > 3f)
                    {
                        if (passive && circleTarget != null)
                            newState = State.Circling;
                        else
                            newState = State.Patrol;
                    }
                    break;

                case State.Patrol:
                    if (Vector3.Distance(transform.position, patrolDestination) < 5f)
                    {
                        SetRandomPatrolDestination();
                    }
                    break;

                case State.Circling:
                    if (!passive || circleTarget == null)
                    {
                        newState = State.Patrol;
                    }
                    break;

                case State.Hunt:
                    if (currentTarget == null)
                    {
                        newState = State.Patrol;
                    }
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                        if (
                            distSqr <= attackRangeSqr
                            && Time.time - lastAttackTime >= attackCooldown
                        )
                        {
                            newState = State.Attack;
                        }
                    }
                    break;

                case State.Attack:
                    if (timeSinceStateChange > 1f)
                    {
                        newState = currentTarget != null ? State.Hunt : State.Patrol;
                    }
                    break;

                case State.Evade:
                    if (timeSinceStateChange > 2f)
                    {
                        newState = currentTarget != null ? State.Hunt : State.Patrol;
                    }
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private void ChangeState(State newState)
        {
            currentState = newState;
            lastStateChangeTime = Time.time;

            switch (newState)
            {
                case State.Attack:
                    StartNamedCoroutine("AttackSequence", AttackSequence());
                    break;

                case State.Patrol:
                    if (Vector3.Distance(transform.position, patrolDestination) < 5f)
                    {
                        SetRandomPatrolDestination();
                    }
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

                case State.Circling:
                    HandleCircling();
                    break;

                case State.Hunt:
                    HandleHunt();
                    break;

                case State.Evade:
                    HandleEvade();
                    break;
            }
        }

        private void HandleIdle()
        {
            targetVelocity = Vector3.zero;
            float bobbing = Mathf.Sin(Time.time * 0.5f) * 0.5f;
            targetVelocity.y = bobbing;
        }

        private void HandlePatrol()
        {
            Vector3 direction = (patrolDestination - transform.position).normalized;
            targetVelocity = direction * cruiseSpeed;
        }

        private void HandleCircling()
        {
            if (circleTarget == null)
                return;

            circleAngle += circleSpeed * Time.deltaTime;
            if (circleAngle > 360f)
                circleAngle -= 360f;

            Vector3 offset = new Vector3(
                Mathf.Cos(circleAngle) * circleRadius,
                Mathf.Sin(Time.time * 0.3f) * verticalOscillation + circleHeight,
                Mathf.Sin(circleAngle) * circleRadius
            );

            Vector3 targetPos = circleTarget.position + offset;
            Vector3 direction = (targetPos - transform.position).normalized;
            targetVelocity = direction * cruiseSpeed;
        }

        private void HandleHunt()
        {
            if (currentTarget == null)
                return;

            Vector3 direction = (currentTarget.position - transform.position).normalized;
            targetVelocity = direction * maxSpeed;
        }

        private void HandleEvade()
        {
            if (currentTarget != null)
            {
                Vector3 awayDirection = (transform.position - currentTarget.position).normalized;
                targetVelocity = awayDirection * maxSpeed;
            }
            else
            {
                targetVelocity = transform.forward * cruiseSpeed;
            }
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!rb) return false;
            targetVelocity = input * (sprint ? maxSpeed : cruiseSpeed);
            UpdatePhysics();
            UpdateFlightVisuals();
            return true;
        }

        private void UpdatePhysics()
        {
            if (rb == null)
                return;

            currentVelocity = Vector3.Lerp(currentVelocity, targetVelocity, Time.deltaTime * 2f);

            rb.velocity = currentVelocity;

            Vector3 stabilization = -rb.angularVelocity * stabilizationForce;
            rb.AddTorque(stabilization, ForceMode.Force);

            Vector3 buoyancy = Vector3.up * buoyancyForce * Mathf.Sin(Time.time * 0.8f);
            rb.AddForce(buoyancy, ForceMode.Force);
        }

        public override void FixedUpdate()
        {
            if (isBeingMindControlled) return;
            UpdateFlightVisuals();
        }

        private void UpdateFlightVisuals()
        {
            Vector3 forward = currentVelocity.normalized;
            if (forward.sqrMagnitude < .001f || !rb) return;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 up = Vector3.Cross(forward, right);

            float bankAmount = Vector3.Dot(rb.angularVelocity, Vector3.up) * bankAngle;
            up = Quaternion.AngleAxis(bankAmount, forward) * up;

            Quaternion targetRotation = Quaternion.LookRotation(forward, up);
            float smoothFactor = 1f - Mathf.Exp(-turnSpeed * Time.deltaTime);
            this.gameObject.transform.GetChild(0).rotation = Quaternion.Slerp(
                this.gameObject.transform.GetChild(0).rotation,
                targetRotation,
                smoothFactor
            );
        }

        [Unused]
        private void UpdateWingAnimation()
        {
            // unused
        }

        private void SetRandomPatrolDestination()
        {
            Vector3 randomOffset = UnityEngine.Random.insideUnitSphere * 20f;
            randomOffset.y = Mathf.Abs(randomOffset.y) + 5f;
            patrolDestination = transform.position + randomOffset;
        }

        protected internal override float PossessedAttackInterval => 1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || passive) return false;
            var target = PossessionAimVictim(aim, attackRange);
            if (!target) return false;
            PlaySound(attackSounds);
            RetroPlayerTargets.DamageTarget(target, attackDamage, GTHealth.DamageType.Normal, "Manta", this);
            return true;
        }

        private IEnumerator AttackSequence()
        {
            lastAttackTime = Time.time;

            PlaySound(attackSounds);

            yield return new WaitForSeconds(0.3f);

            if (
                currentTarget != null
                && Vector3.Distance(transform.position, currentTarget.position) <= attackRange
            )
            {
                DealDamageToTarget();
            }

            yield return new WaitForSeconds(0.7f);
        }

        private void DealDamageToTarget()
        {
            if (currentTarget == null)
                return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(attackDamage, "Manta");
                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                knockback.y = 0.3f;
                GTHealth.Instance.DoLaunch(knockback * 8f);
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(attackDamage, "Manta");
            }
        }

        private IEnumerator LightPulseRoutine()
        {
            while (!isDead && bioluminescentLight != null)
            {
                float baseIntensity = 1f;
                float pulseAmount = 0.3f;
                float pulseSpeed = 2f;

                bioluminescentLight.intensity =
                    baseIntensity + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;

                yield return new WaitForSeconds(0.1f);
            }
        }

        private IEnumerator IdleSoundRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(8f, 15f));

                if (
                    currentState == State.Idle
                    || currentState == State.Patrol
                    || currentState == State.Circling
                )
                {
                    PlaySound(idleSounds);
                }
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            if (Vector3.Distance(transform.position, GorillaTagger.Instance.bodyCollider.transform.position) > 20f)
                return;
            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }

        public override void TakeDamage(float damage)
        {
            if (currentState != State.Evade && UnityEngine.Random.value < 0.4f)
            {
                ChangeState(State.Evade);
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (bioluminescentLight != null)
            {
                StartNamedCoroutine("DamageFlash", DamageFlashRoutine());
            }
        }

        private IEnumerator DamageFlashRoutine()
        {
            if (bioluminescentLight != null)
            {
                Color originalColor = bioluminescentLight.color;
                bioluminescentLight.color = Color.red;

                yield return new WaitForSeconds(0.2f);

                bioluminescentLight.color = originalColor;
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlaySound(deathSounds);

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 0.5f;
            }

            if (bioluminescentLight != null)
            {
                bioluminescentLight.enabled = false;
            }

            if (trailEffect != null)
            {
                trailEffect.Stop();
            }

            StopNamedCoroutine("LightPulse");
            StopNamedCoroutine("IdleSounds");

            Destroy(gameObject, 8f);
        }

        protected override void HandleStateChange()
        { }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}
