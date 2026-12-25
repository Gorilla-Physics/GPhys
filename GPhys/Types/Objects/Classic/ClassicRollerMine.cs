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
    public class ClassicRollerMine : GNPC
    {
        public override string NpcClass => "Combine";

        private enum State
        {
            Idle,
            Patrol,
            Buried,
            Hunt,
            Chase,
            Attack,
            Shock,
            Flee,
            PowerDown,
            Dead,
        }

        private State currentState = State.Idle;
        private State previousState;

        public float detectionRange = 15f;
        public float loseTargetRange = 25f;
        public float attackRange = 2f;
        public float vehicleDetectionRange = 20f;
        public float shockDamage = 10f;
        public float explosionDamage = 25f;
        public float shockCooldown = 1.25f;
        public float stunDuration = 1f;

        public float rollSpeed = 23f;
        public float maxRollSpeed = 43f;
        public float turnTorque = 20f;
        public float hopForce = 5f;
        public float rollingTorque = 30f;

        public AudioClip[] idleSounds;
        public AudioClip[] tauntSounds;
        public AudioClip[] shockSounds;
        public AudioClip[] warnSounds;
        public AudioClip[] hurtSounds;
        public AudioClip[] explosionSounds;
        public AudioClip rollSound;
        public AudioClip rollWithSpikesSound;
        public AudioClip pingSound;
        public AudioClip heldSound;

        public Animator animator;
        public AudioSource audioSource;
        public AudioSource rollAudioSource;
        public AudioSource pingAudioSource;
        public Rigidbody rb;
        public SphereCollider bodyCollider;
        public ParticleSystem shockEffect;
        public Light shockLight;
        public GameObject explosionPrefab;

        public GameObject closedModel;
        public GameObject openModel;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolDirection;
        private Vector3 desiredMoveDirection;

        private float lastShockTime = -100f;
        private float nextHopTime = 0f;
        private float chargeStartTime = 0f;
        private float activeTime = 0f;
        private float lastSoundTime = 0f;
        private float patrolDirectionChangeTime = 0f;
        private float powerDownTime = 0f;
        private float powerDownDetonateTime = 0f;

        private bool isOpen = false;
        private bool isHeld = false;
        private bool isBuried = false;
        private bool isHackedByPlayer = false;
        private bool isPoweringDown = false;
        private bool isStunned = false;
        private bool isAttacking = false;

        private Rigidbody vehicleStuckTo;
        private Joint vehicleConstraint;
        private float preventUnstickUntil = 0f;

        private bool rollingSoundPlaying = false;
        private bool pingSoundPlaying = false;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.3f;

        public float defaultColliderScale = 0.23f;
        public float openColliderScale = 0.28f;

        private bool isGrounded = false;

        public bool hasFinishSetup = false;

        protected override void Start()
        {
            maxHealth = 50f;
            isDangerous = true;
            isCombine = true;
            base.Start();

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<SphereCollider>();

            if (bodyCollider == null)
                bodyCollider = gameObject.AddComponent<SphereCollider>();

            closedModel = transform.GetChild(0).gameObject;
            openModel = transform.GetChild(1).gameObject;

            SetupAudioSources();

            if (rb != null)
            {
                rb.mass = 3f;
                rb.drag = 0.5f;
                rb.angularDrag = 1f;
                rb.useGravity = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            patrolDirection = transform.forward;
            desiredMoveDirection = Vector3.zero;
            patrolDirectionChangeTime = Time.time + UnityEngine.Random.Range(3f, 8f);
            individualTargetCheckTime =
                Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            Close();

            if (isBuried)
            {
                BuryInGround();
            }

            hasFinishSetup = true;
        }

        public override void HandleForceChangeState(string newState)
        {
            // this exact line lives in like 25 npcs. i know. shh
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void SetupAudioSources()
        {
            if (rollAudioSource == null)
            {
                GameObject rollAudioObj = new GameObject("RollAudioSource");
                rollAudioObj.transform.SetParent(transform);
                rollAudioSource = rollAudioObj.AddComponent<AudioSource>();
                rollAudioSource.spatialBlend = 1f;
                rollAudioSource.loop = true;
            }

            if (pingAudioSource == null)
            {
                GameObject pingAudioObj = new GameObject("PingAudioSource");
                pingAudioObj.transform.SetParent(transform);
                pingAudioSource = pingAudioObj.AddComponent<AudioSource>();
                pingAudioSource.spatialBlend = 1f;
                pingAudioSource.loop = true;
            }
        }

        protected override void Think()
        {
            if (isDead)
                return;
            if (!hasFinishSetup)
                return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateSounds();
            UpdateVehicleSticking();
        }

        protected override void Update()
        {
            if (IsNetworkReplica) return;
            base.Update();
            CheckGrounded();
        }

        private void FixedUpdate()
        {
            if (IsNetworkReplica) return;
            if (isDead || !hasFinishSetup || rb == null)
                return;

            ApplyMovementPhysics();
        }

        private void ApplyMovementPhysics()
        {
            if (desiredMoveDirection.magnitude > 0.1f)
            {
                rb.AddForce(desiredMoveDirection * rollSpeed, ForceMode.Force);

                Vector3 rollAxis = Vector3.Cross(Vector3.up, desiredMoveDirection).normalized;
                float torqueMagnitude = desiredMoveDirection.magnitude * rollingTorque;

                rb.AddTorque(rollAxis * torqueMagnitude, ForceMode.Force);

                if (rb.velocity.magnitude > maxRollSpeed)
                {
                    rb.velocity = rb.velocity.normalized * maxRollSpeed;
                }
            }
            else
            {
                rb.velocity *= 0.95f;
                rb.angularVelocity *= 0.9f;
            }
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
            if (Time.time < individualTargetCheckTime)
                return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            if (isBuried && !HasCondition_NewEnemy())
                return;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distance = Vector3.Distance(transform.position, target.position);

                float maxRange = IsInVehicle(target) ? vehicleDetectionRange : detectionRange;

                if (distance > maxRange)
                    continue;

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != currentTarget)
            {
                currentTarget = bestTarget;
                if (bestTarget != null)
                {
                    lastKnownTargetPosition = bestTarget.position;
                    if (currentState == State.Idle || currentState == State.Patrol)
                    {
                        ChangeState(State.Hunt);
                    }
                }
            }
        }

        private bool HasCondition_NewEnemy()
        {
            return currentTarget != null
                && Vector3.Distance(transform.position, currentTarget.position) < detectionRange;
        }

        private bool IsInVehicle(Transform target)
        {
            var vehicle = target.GetComponentInParent<Rigidbody>();
            return vehicle != null && vehicle.mass > 500f;
        }
        public override bool DeflectProjectiles() => true;
        private void UpdateState()
        {
            if (isDead)
                return;

            State newState = currentState;
            float timeSinceStateChange = Time.time - chargeStartTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    else if (UnityEngine.Random.value < 0.3f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    else if (Time.time > patrolDirectionChangeTime)
                        ChangePatrolDirection();
                    break;

                case State.Buried:
                    if (HasCondition_NewEnemy())
                        newState = State.Hunt;
                    break;

                case State.Hunt:
                case State.Chase:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else
                    {
                        float distance = Vector3.Distance(
                            transform.position,
                            currentTarget.position
                        );
                        if (distance <= attackRange && Time.time - lastShockTime >= shockCooldown)
                            newState = State.Attack;
                        else if (distance > loseTargetRange)
                            newState = State.Patrol;
                    }
                    break;

                case State.Attack:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Chase : State.Patrol;
                    break;

                case State.Shock:
                    if (Time.time - lastShockTime > shockCooldown)
                        newState = State.Chase;
                    break;

                case State.PowerDown:
                    if (Time.time > powerDownDetonateTime)
                        Explode();
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            StopNamedCoroutine("Attack");
            StopNamedCoroutine("Shock");
            StopNamedCoroutine("PowerDown");

            previousState = currentState;
            currentState = newState;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Attack:
                    StartNamedCoroutine("Attack", PerformAttack());
                    break;

                case State.Shock:
                    StartNamedCoroutine("Shock", PerformShock());
                    break;

                case State.PowerDown:
                    StartNamedCoroutine("PowerDown", PerformPowerDown());
                    break;

                case State.Patrol:
                    ChangePatrolDirection();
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

                case State.Buried:
                    HandleBuried();
                    break;

                case State.Hunt:
                case State.Chase:
                    HandleChase();
                    break;

                case State.PowerDown:
                    HandlePowerDown();
                    break;
            }
        }

        private void HandleIdle()
        {
            desiredMoveDirection = Vector3.zero;
            Close();
            PlayRandomIdleSounds();
        }

        private void HandlePatrol()
        {
            if (rb == null)
                return;

            desiredMoveDirection = patrolDirection.normalized;
            Close();
        }

        private void HandleBuried()
        {
            desiredMoveDirection = Vector3.zero;
            if (rb != null)
                rb.velocity = Vector3.zero;

            if (HasCondition_NewEnemy())
            {
                StartNamedCoroutine("Unburrow", UnburrowSequence());
            }
        }

        private void HandleChase()
        {
            if (currentTarget == null || rb == null)
                return;

            Vector3 direction = (currentTarget.position - transform.position).normalized;
            direction.y = 0;

            float distance = Vector3.Distance(transform.position, currentTarget.position);

            if (distance <= attackRange * 2f)
            {
                Open();

                if (UnityEngine.Random.value < 0.02f)
                    PlaySound(tauntSounds);
            }
            else
            {
                Close();
            }

            desiredMoveDirection = direction * 1.5f;

            lastKnownTargetPosition = currentTarget.position;
        }

        private void HandlePowerDown()
        {
            desiredMoveDirection = Vector3.zero;
            if (rb != null)
                rb.velocity = Vector3.zero;

            if (Time.time > powerDownTime)
            {
                powerDownTime = Time.time + UnityEngine.Random.Range(0.3f, 0.9f);

                if (isOpen)
                    Close();
                else
                    Open();

                PlaySound(hurtSounds);
                Hop();
            }
        }

        private void ChangePatrolDirection()
        {
            patrolDirection =
                Quaternion.Euler(0, UnityEngine.Random.Range(-120f, 120f), 0) * transform.forward;
            patrolDirectionChangeTime = Time.time + UnityEngine.Random.Range(3f, 8f);
        }

        private IEnumerator PerformAttack()
        {
            isAttacking = true;

            Open();

            if (currentTarget != null)
            {
                Vector3 direction = (currentTarget.position - transform.position).normalized;
                if (rb != null)
                {
                    rb.AddForce(direction * rollSpeed * 4f, ForceMode.Impulse);
                }
            }

            yield return new WaitForSeconds(0.5f);

            if (
                currentTarget != null
                && Vector3.Distance(transform.position, currentTarget.position) <= attackRange
            )
            {
                ChangeState(State.Shock);
            }

            isAttacking = false;
        }

        private IEnumerator PerformShock()
        {
            lastShockTime = Time.time;

            PlaySound(shockSounds);

            if (shockEffect != null)
                shockEffect.Play();

            if (shockLight != null)
            {
                shockLight.enabled = true;
                yield return new WaitForSeconds(0.2f);
                shockLight.enabled = false;
            }

            if (currentTarget != null)
            {
                DealShockDamage();
            }

            Hop();

            yield return new WaitForSeconds(shockCooldown);
        }

        private IEnumerator UnburrowSequence()
        {
            Vector3 targetPos = transform.position + Vector3.up * 2f;
            float moveTime = 1f;
            float elapsed = 0f;
            Vector3 startPos = transform.position;

            while (elapsed < moveTime)
            {
                elapsed += Time.deltaTime;
                transform.position = Vector3.Lerp(startPos, targetPos, elapsed / moveTime);
                yield return null;
            }

            isBuried = false;
            ChangeState(State.Hunt);

            if (rb != null)
            {
                rb.isKinematic = false;
                Hop();
            }
        }

        private IEnumerator PerformPowerDown()
        {
            isPoweringDown = true;
            powerDownTime = Time.time;
            powerDownDetonateTime = Time.time + UnityEngine.Random.Range(2f, 5f);

            while (Time.time < powerDownDetonateTime)
            {
                yield return new WaitForSeconds(0.1f);
            }

            Explode();
        }

        private void DealShockDamage()
        {
            if (currentTarget == null)
                return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(shockDamage, "Rollermine");

                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                knockback.y = 0.5f;
                GTHealth.Instance.DoLaunch(knockback * 10f);
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(shockDamage, "Rollermine");
            }
        }

        private void Open()
        {
            if (isOpen || isHackedByPlayer)
                return;

            isOpen = true;

            if (openModel != null && closedModel != null)
            {
                openModel.SetActive(true);
                closedModel.SetActive(false);
            }

            if (bodyCollider != null)
            {
                bodyCollider.radius = openColliderScale;
            }

            Hop();
        }

        private void Close()
        {
            if (!isOpen)
                return;

            isOpen = false;

            if (openModel != null && closedModel != null)
            {
                openModel.SetActive(false);
                closedModel.SetActive(true);
            }

            if (bodyCollider != null)
            {
                bodyCollider.radius = defaultColliderScale;
            }
        }

        private void Hop()
        {
            if (Time.time < nextHopTime || rb == null || !isGrounded)
                return;

            rb.AddForce(Vector3.up * hopForce, ForceMode.Impulse);

            Vector3 randomAngular = new Vector3(
                UnityEngine.Random.Range(-30f, 30f),
                UnityEngine.Random.Range(-30f, 30f),
                UnityEngine.Random.Range(-30f, 30f)
            );
            rb.angularVelocity += randomAngular;

            nextHopTime = Time.time + 2f;
        }

        private void BuryInGround()
        {
            isBuried = true;
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            transform.position -= Vector3.up * 1f;
        }

        private void UpdateSounds()
        {
            UpdateRollingSound();
            UpdatePingSound();
        }

        private void UpdateRollingSound()
        {
            if (rollAudioSource == null)
                return;

            bool shouldPlayRolling = rb != null && rb.velocity.magnitude > 1f;

            if (shouldPlayRolling && !rollingSoundPlaying)
            {
                rollAudioSource.clip = isOpen ? rollWithSpikesSound : rollSound;
                rollAudioSource.Play();
                rollingSoundPlaying = true;
            }
            else if (!shouldPlayRolling && rollingSoundPlaying)
            {
                rollAudioSource.Stop();
                rollingSoundPlaying = false;
            }

            if (rollingSoundPlaying && rb != null)
            {
                float speedFactor = Mathf.Clamp01(rb.velocity.magnitude / maxRollSpeed);
                rollAudioSource.pitch = Mathf.Lerp(0.8f, 1.5f, speedFactor);
                rollAudioSource.volume = Mathf.Lerp(0.3f, 1f, speedFactor);
            }
        }

        private void UpdatePingSound()
        {
            if (pingAudioSource == null)
                return;

            bool shouldPing = isOpen && currentTarget != null && !isHeld;

            if (shouldPing && !pingSoundPlaying)
            {
                pingAudioSource.clip = pingSound;
                pingAudioSource.Play();
                pingSoundPlaying = true;
            }
            else if (!shouldPing && pingSoundPlaying)
            {
                pingAudioSource.Stop();
                pingSoundPlaying = false;
            }

            if (pingSoundPlaying && currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                float pingRate = Mathf.Clamp01(1f - (distance / attackRange));
                pingAudioSource.pitch = Mathf.Lerp(0.5f, 2f, pingRate);
            }
        }

        private void UpdateVehicleSticking()
        {
            if (vehicleStuckTo != null)
            {
                if (Time.time > preventUnstickUntil && UnityEngine.Random.value < 0.01f)
                {
                    UnstickFromVehicle();
                }
            }
        }

        private void StickToVehicle(Rigidbody vehicle)
        {
            if (vehicle == null || isHeld)
                return;

            vehicleStuckTo = vehicle;
            preventUnstickUntil = Time.time + 3f;

            if (vehicleConstraint == null && rb != null)
            {
                vehicleConstraint = gameObject.AddComponent<FixedJoint>();
                vehicleConstraint.connectedBody = vehicle;
            }

            Open();

            Vector3 force = (vehicle.transform.position - transform.position).normalized * 600f;
            vehicle.AddForceAtPosition(force, transform.position);
        }

        private void UnstickFromVehicle()
        {
            if (vehicleConstraint != null)
            {
                Destroy(vehicleConstraint);
                vehicleConstraint = null;
            }

            vehicleStuckTo = null;
            Close();
        }

        public void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        public void PlaySound(AudioClip clip)
        {
            if (clip == null || audioSource == null)
                return;
            audioSource.PlayOneShot(clip);
        }

        private void PlayRandomIdleSounds()
        {
            if (Time.time - lastSoundTime > 5f && UnityEngine.Random.value < 0.1f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        private void Explode()
        {
            if (explosionPrefab != null)
            {
                Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            }

            PlaySound(explosionSounds);

            Collider[] nearbyColliders = Physics.OverlapSphere(transform.position, 5f);
            foreach (var collider in nearbyColliders)
            {
                if (collider.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(explosionDamage, "Rollermine");
                    Vector3 knockback = (
                        collider.transform.position - transform.position
                    ).normalized;
                    knockback.y = 1f;
                    GTHealth.Instance.DoLaunch(knockback * 20f);
                }
                else if (collider.GetComponent<GNPC>() != null)
                {
                    var npc = collider.GetComponent<GNPC>();
                    npc.TakeDamage(explosionDamage, "Rollermine");
                }
            }

            Destroy(gameObject);
        }

        public void HackByPlayer()
        {
            isHackedByPlayer = true;
            isDangerous = false;

            if (GetComponent<Renderer>() != null)
            {
                GetComponent<Renderer>().material.color = Color.green;
            }
        }

        public void PowerDown()
        {
            ChangeState(State.PowerDown);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsNetworkReplica) return;
            var vehicleRb = collision.rigidbody;
            if (vehicleRb != null && vehicleRb.mass > 500f && vehicleStuckTo == null)
            {
                StickToVehicle(vehicleRb);
            }

            if (isOpen && currentTarget != null && collision.transform == currentTarget)
            {
                if (Time.time - lastShockTime >= shockCooldown)
                {
                    ChangeState(State.Shock);
                }
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(hurtSounds);

            Hop();

            if (GetHealthPercentage() < 0.3f && UnityEngine.Random.value < 0.5f)
            {
                PowerDown();
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
                rb.isKinematic = true;

            UnstickFromVehicle();
            Explode();
        }

        private void CheckGrounded()
        {
            if (bodyCollider == null)
                return;

            float checkDistance = bodyCollider.radius + 0.3f;
            isGrounded = Physics.Raycast(
                transform.position,
                Vector3.down,
                checkDistance,
                groundLayer
            );
        }
    }
}
