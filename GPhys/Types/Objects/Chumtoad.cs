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
    public class Chumtoad : GNPC
    {
        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("toad_deploy1"),
            GSounds.Get("toad_hunt1"),
            GSounds.Get("toad_hunt2wav"),
        };
        private static AudioClip[] _AlertSoundsClips;
        internal static AudioClip[] AlertSounds => _AlertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("toad_idle1"),
        };
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("toad_die1"),
        };

        public override string NpcClass => "Friendly";

        private enum State
        {
            Idle,
            Patrol,
            Swimming,
            Blinking,
            Hopping,
            Dead,
        }

        private State currentState = State.Idle;

        public float walkSpeed = 2f;
        public float swimSpeed = 2f;
        public float turnSpeed = 180f;
        public float patrolChangeInterval = 4f;
        public float blinkInterval = 3f;
        public float detectionRange = 6f;
        public float fleeRange = 3f;

        public float hopForce = 8f;
        public float hopCooldown = 0f;
        public float hopDistance = 3f;
        public float groundAcceleration = 8f;
        public float groundDeceleration = 12f;
        private bool canHop = true;
        private Vector3 hopTarget;
        private float lastHopTime = 0f;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] deathSounds;
        public AudioSource audioSource;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;
        public SkinnedMeshRenderer meshRenderer;

        private Vector3 patrolTarget;
        private float lastPatrolChangeTime = 0f;
        private float lastBlinkTime = 0f;
        private float lastSoundTime = 0f;
        private bool isInWater = false;
        private bool isBlinking = false;
        private Vector3 patrolDirection;
        private Vector3 lastHopPosition;
        private Vector3 targetVelocity;

        private GPhysWaterVolume currentWaterVolume;
        private float waterSurfaceY = 0f;

        private static readonly List<Transform> nearbyThreats = new List<Transform>(16);
        private static float lastThreatScanTime = -100f;
        private static readonly float threatScanInterval = 1f;

        protected override void Start()
        {
            maxHealth = 15f;
            isDangerous = false;
            isCombine = false;

            base.Start();

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();
            meshRenderer = GetComponentInChildren<SkinnedMeshRenderer>();

            if (rb != null)
            {
                rb.mass = 3f;
                rb.drag = 2f;
                rb.angularDrag = 8f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            SetRandomPatrolTarget();
            patrolDirection = transform.forward;
            lastBlinkTime = Time.time + UnityEngine.Random.Range(1f, 3f);
            lastHopPosition = transform.position;

            StartNamedCoroutine("BlinkRoutine", BlinkRoutine());
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateWaterDetection();
            UpdateThreatDetection();
            UpdateState();
            HandleCurrentState();
            PlayRandomSounds();
        }

        private void UpdateWaterDetection()
        {
            Collider[] waterColliders = Physics.OverlapSphere(transform.position, 0.5f);
            bool foundWater = false;

            foreach (var collider in waterColliders)
            {
                var waterVolume = collider.GetComponent<GPhysWaterVolume>();
                if (waterVolume != null && waterVolume.IsPointInsideXZ(transform.position))
                {
                    currentWaterVolume = waterVolume;
                    waterSurfaceY = waterVolume.GetSurfaceY();
                    foundWater = true;
                    break;
                }
            }

            bool wasInWater = isInWater;
            isInWater = foundWater && transform.position.y < waterSurfaceY;

            if (wasInWater != isInWater)
            {
                if (isInWater && currentState != State.Swimming)
                {
                    currentState = State.Swimming;
                    HandleStateChange();
                }
                else if (!isInWater && currentState == State.Swimming)
                {
                    currentState = State.Idle;
                    HandleStateChange();
                }
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                currentState = parsedState;
                HandleStateChange();
            }
        }

        private void UpdateThreatDetection()
        {
            if (Time.time - lastThreatScanTime < threatScanInterval)
                return;

            lastThreatScanTime = Time.time;
            nearbyThreats.Clear();

            Collider[] nearbyColliders = Physics.OverlapSphere(transform.position, detectionRange);
            foreach (var collider in nearbyColliders)
            {
                var npc = collider.GetComponent<GNPC>();
                if (npc != null && npc != this && npc.CanBeTargeted && npc.IsDangerous && !npc.IsDead)
                {
                    nearbyThreats.Add(npc.transform);
                }
            }

            if (GlobalGorillaTransform != null)
            {
                float distanceToPlayer = Vector3.Distance(
                    transform.position,
                    GlobalGorillaTransform.position
                );
                if (distanceToPlayer <= fleeRange)
                {
                    nearbyThreats.Add(GlobalGorillaTransform);
                }
            }
        }

        private void UpdateState()
        {
            State newState = currentState;
            float timeSincePatrolChange = Time.time - lastPatrolChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (isInWater)
                    {
                        newState = State.Swimming;
                    }
                    else if (nearbyThreats.Count > 0)
                    {
                        PlaySound(alertSounds);
                        newState = State.Patrol;
                    }
                    else if (
                        timeSincePatrolChange > patrolChangeInterval
                        && UnityEngine.Random.value < 0.4f
                    )
                    {
                        newState = State.Patrol;
                    }
                    break;

                case State.Patrol:
                    if (isInWater)
                    {
                        newState = State.Swimming;
                    }
                    else if (nearbyThreats.Count > 0)
                    {
                        SetFleeTarget();
                    }
                    else if (
                        timeSincePatrolChange > patrolChangeInterval
                        && UnityEngine.Random.value < 0.3f
                    )
                    {
                        newState = State.Idle;
                    }
                    break;

                case State.Hopping:
                    if (isGrounded && Time.time - lastHopTime > 0.3f)
                    {
                        newState = State.Patrol;
                    }
                    break;

                case State.Swimming:
                    if (!isInWater)
                    {
                        newState = State.Idle;
                    }
                    else if (
                        timeSincePatrolChange > patrolChangeInterval
                        && UnityEngine.Random.value < 0.5f
                    )
                    {
                        SetRandomPatrolTarget();
                    }
                    break;
            }

            if (newState != currentState)
            {
                currentState = newState;
                HandleStateChange();
            }
        }

        protected override void HandleStateChange()
        {
            lastPatrolChangeTime = Time.time;

            switch (currentState)
            {
                case State.Idle:
                    PlayAnim("chumtoad_idle");
                    targetVelocity = Vector3.zero;
                    break;

                case State.Patrol:
                    PlayAnim("chumtoad_walk");
                    SetRandomHopTarget();
                    break;

                case State.Hopping:
                    PlayAnim("chumtoad_walk");
                    break;

                case State.Swimming:
                    PlayAnim("chumtoad_swim");
                    break;

                case State.Dead:
                    PlayAnim("chumtoad_death");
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

                case State.Hopping:
                    HandleHopping();
                    break;

                case State.Swimming:
                    HandleSwimming();
                    break;
            }

            if (!isInWater && rb != null && (currentState == State.Idle || currentState == State.Patrol))
            {
                ApplyGroundMovement();
            }
        }

        private void HandleIdle()
        {
            targetVelocity = Vector3.zero;
        }

        private void HandlePatrol()
        {
            if (canHop && isGrounded && Time.time - lastHopTime > hopCooldown)
            {
                if (IsAtHopFrame(0.06f))
                {
                    PerformHop();
                }
            }
            else if (!canHop)
            {
                Vector3 directionToTarget = (hopTarget - transform.position);
                directionToTarget.y = 0;

                if (directionToTarget.magnitude > 0.5f)
                {
                    targetVelocity = directionToTarget.normalized * walkSpeed * 0.6f;

                    if (directionToTarget.magnitude > 0.1f)
                    {
                        LookAt(hopTarget, turnSpeed);
                    }
                }
                else
                {
                    targetVelocity = Vector3.zero;
                    SetRandomHopTarget();
                }
            }
        }

        private void HandleHopping()
        {
            Vector3 flatDirection = (hopTarget - transform.position);
            flatDirection.y = 0;
            if (flatDirection.sqrMagnitude > 0.01f)
            {
                LookAt(hopTarget, turnSpeed * 2f);
            }
        }

        private bool IsAtHopFrame(float targetTimeSeconds)
        {
            if (animator == null) return false;

            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            float clipLength = stateInfo.length;
            float currentTimeSeconds = stateInfo.normalizedTime % 1f * clipLength;

            float frameWindow = 0.05f;
            bool isClosest = Mathf.Abs(currentTimeSeconds - targetTimeSeconds) < frameWindow;

            Log.Info($"Current Time: {currentTimeSeconds}, Target Time: {targetTimeSeconds}, IsClosest: {isClosest}");

            return isClosest;
        }

        private void ApplyGroundMovement()
        {
            if (rb == null) return;

            Vector3 currentVelocity = new Vector3(rb.velocity.x, 0, rb.velocity.z);
            Vector3 velocityDifference = targetVelocity - currentVelocity;

            float acceleration = targetVelocity.magnitude > 0.1f ? groundAcceleration : groundDeceleration;
            Vector3 force = velocityDifference * acceleration;

            rb.AddForce(new Vector3(force.x, 0, force.z), ForceMode.Acceleration);
        }

        protected internal override bool PossessedMoveExternally => !canHop;
        protected internal override bool TryPossessedJump(Vector3 direction) => UsePossessedAbility(direction, false);
        protected internal override float PossessedAttackInterval => .8f;

        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => walkSpeed * .6f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !canHop || !isGrounded) return false;
            hopTarget = transform.position + Vector3.ProjectOnPlane(aim, Vector3.up).normalized * hopDistance;
            PerformHop();
            return true;
        }

        private void PerformHop()
        {
            if (!canHop || !isGrounded)
                return;

            Vector3 hopDirection = (hopTarget - transform.position);
            hopDirection.y = 0;
            hopDirection = hopDirection.normalized;

            if (rb != null)
            {
                Vector3 hopForceVector = hopDirection * hopForce;
                rb.AddForce(hopForceVector, ForceMode.VelocityChange);
            }

            if (hopDirection.magnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(hopDirection);
            }

            canHop = false;
            lastHopTime = Time.time;
            lastHopPosition = transform.position;
            currentState = State.Hopping;

            StartCoroutine(HopCooldownCoroutine());
        }

        private void SetRandomHopTarget()
        {
            Vector3 basePosition = transform.position;
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * hopDistance;

            Vector3 forwardBias = transform.forward * hopDistance * 0.7f;
            Vector3 randomComponent = new Vector3(randomOffset.x, 0, randomOffset.y) * 0.3f;

            hopTarget = basePosition + forwardBias + randomComponent;

            Vector3 currentToCandidate = hopTarget - transform.position;
            if (currentToCandidate.magnitude > hopDistance * 1.2f)
            {
                currentToCandidate = currentToCandidate.normalized * hopDistance;
                hopTarget = transform.position + currentToCandidate;
            }
        }

        private void SetFleeTarget()
        {
            if (nearbyThreats.Count == 0) return;

            Vector3 fleeDirection = Vector3.zero;

            foreach (var threat in nearbyThreats)
            {
                if (threat != null)
                {
                    Vector3 directionFromThreat = transform.position - threat.position;
                    directionFromThreat.y = 0;
                    fleeDirection += directionFromThreat.normalized;
                }
            }

            if (fleeDirection.magnitude > 0.1f)
            {
                fleeDirection = fleeDirection.normalized;
                hopTarget = transform.position + fleeDirection * hopDistance;
            }
        }

        private IEnumerator HopCooldownCoroutine()
        {
            yield return new WaitForSeconds(hopCooldown);
            canHop = true;

            if (currentState == State.Patrol)
            {
                SetRandomHopTarget();
            }
        }

        private void HandleSwimming()
        {
            if (!isInWater || currentWaterVolume == null)
                return;

            Vector3 targetPos = patrolTarget;

            if (transform.position.y < waterSurfaceY - 2f)
            {
                targetPos = new Vector3(
                    transform.position.x,
                    waterSurfaceY - 0.5f,
                    transform.position.z
                );
            }
            else if (Vector3.Distance(transform.position, patrolTarget) < 1f)
            {
                SetRandomPatrolTarget();
            }

            Vector3 direction = (targetPos - transform.position).normalized;

            if (rb != null)
            {
                Vector3 swimVelocity = direction * swimSpeed;
                Vector3 currentVel = rb.velocity;
                Vector3 velocityChange = swimVelocity - currentVel;
                rb.AddForce(velocityChange * 5f, ForceMode.Acceleration);
            }

            if (direction != Vector3.zero)
            {
                LookAt(targetPos, turnSpeed);
            }
        }

        private void SetRandomPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 5f;
            patrolTarget = transform.position + new Vector3(randomOffset.x, 0, randomOffset.y);
        }

        private IEnumerator BlinkRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(2f, 4f));

                if (meshRenderer != null && !isDead)
                {
                    isBlinking = true;

                    if (meshRenderer.material.HasProperty("_BlinkState"))
                    {
                        meshRenderer.material.SetFloat("_BlinkState", 0.5f);
                        yield return new WaitForSeconds(0.1f);

                        meshRenderer.material.SetFloat("_BlinkState", 1f);
                        yield return new WaitForSeconds(0.15f);

                        meshRenderer.material.SetFloat("_BlinkState", 0.5f);
                        yield return new WaitForSeconds(0.1f);

                        meshRenderer.material.SetFloat("_BlinkState", 0f);
                    }

                    isBlinking = false;
                }
            }
        }

        public string currentAnim = "";

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                if (currentAnim == animName)
                    return;
                currentAnim = animName;
                animator.CrossFade(animName, 0.2f);
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 5f && UnityEngine.Random.value < 0.1f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        public override void TakeDamage(float damage)
        {
            if (isDead)
                return;

            PlaySound(alertSounds);
            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.BloodAlien,
                transform.position,
                damage * 0.3f,
                10,
                true
            );
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim("chumtoad_death");
            PlaySound(deathSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            StopNamedCoroutine("BlinkRoutine");

            if (isInWater)
            {
                Destroy(gameObject, 0.5f);
            }
            else
            {
                Destroy(gameObject, 3f);
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public bool IsInWater => isInWater;
        public bool IsSwimming => currentState == State.Swimming;
    }
}
