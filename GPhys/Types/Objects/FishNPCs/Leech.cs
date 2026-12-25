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
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.FishNPCs
{
    public class Leech : GNPC
    {
        private static AudioClip[] _AlertSoundsClips;
        internal static AudioClip[] AlertSounds => _AlertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("leech_alert"),
        };
        private static AudioClip[] _AttackSoundsClips;
        internal static AudioClip[] AttackSounds => _AttackSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("leech_bite1"),
            GSounds.Get("leech_bite2"),
        };

        public override string NpcClass => "Hostile";

        private enum State
        {
            Idle,
            Swimming,
            Alert,
            Chasing,
            Attacking,
            Dead,
        }

        private State currentState = State.Swimming;
        private State previousState;

        public float swimSpeed = 5f;
        public float accelerateSpeed = 8f;
        public float decelerateSpeed = 2f;
        public float turnRate = 9999f;
        public float maxSpeed = 32f;
        public float minSpeed = 1f;

        public float detectRange = 10f;
        public float loseTargetRange = 15f;
        public float attackRange = 2f;
        public float attackDamage = 2f;
        public float attackCooldown = 1.5f;

        public float surfaceBuffer = 1f;
        public float bottomBuffer = 1f;
        public float waterBoundaryForce = 8f;
        public float obstacleAvoidanceRange = 3f;
        public float obstacleAvoidanceForce = 5f;

        public float flockRange = 8f;
        public float separationForce = 3f;
        public float cohesionForce = 1f;
        public float alignmentForce = 2f;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public GPhysWaterVolume waterVolume;

        public AudioClip[] attackSounds;
        public AudioClip[] alertSounds;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 targetVelocity;
        private Vector3 steeringForce;
        private float currentSpeed;
        private Vector3 wanderTarget;
        private float wanderAngle;

        private float lastAttackTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float stateTimer = 0f;
        private float heightTarget;
        private float heightChangeTime;
        private float sideCheckTime;

        private bool pathBlocked = false;
        private float obstacle = 1f;
        private float turningDirection = 0f;
        private Vector3 lastPosition;
        private float stuckTimer = 0f;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float attackRangeSqr;
        private float flockRangeSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.3f;

        private static readonly List<Leech> allLeeches = new List<Leech>();

        protected override void Start()
        {
            maxHealth = 2f;
            base.Start();

            detectRangeSqr = detectRange * detectRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            attackRangeSqr = attackRange * attackRange;
            flockRangeSqr = flockRange * flockRange;

            InitializeComponents();
            FindWaterVolume();
            InitializeMovement();

            allLeeches.Add(this);
            individualTargetCheckTime = Time.time + Random.Range(0f, individualTargetCheckInterval);
        }

        private void InitializeComponents()
        {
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
                rb.drag = 1f;
                rb.angularDrag = 2f;
                rb.mass = 5f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            if (audioSource != null)
            {
                audioSource.spatialBlend = 1f;
                audioSource.minDistance = 2f;
                audioSource.maxDistance = 15f;
                audioSource.rolloffMode = AudioRolloffMode.Linear;
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void FindWaterVolume()
        {
            if (waterVolume == null)
            {
                var waterVolumes = GameObject.FindObjectsOfType<GPhysWaterVolume>();
                float closestDistSqr = float.MaxValue;
                Vector3 currentPos = transform.position;

                for (int i = 0; i < waterVolumes.Length; i++)
                {
                    var volume = waterVolumes[i];
                    if (volume.IsPointInsideXZ(currentPos))
                    {
                        waterVolume = volume;
                        break;
                    }

                    float distSqr = (currentPos - volume.transform.position).sqrMagnitude;
                    if (distSqr < closestDistSqr)
                    {
                        closestDistSqr = distSqr;
                        waterVolume = volume;
                    }
                }
            }
        }

        private void InitializeMovement()
        {
            currentSpeed = swimSpeed;
            targetVelocity = transform.forward * currentSpeed;
            wanderTarget = transform.position + transform.forward * 5f;
            wanderAngle = 0f;
            lastPosition = transform.position;

            if (waterVolume != null)
            {
                float surfaceY = waterVolume.GetSurfaceY();
                float bottomY = waterVolume.transform.position.y;
                heightTarget = Random.Range(bottomY + bottomBuffer + 2f, surfaceY - surfaceBuffer - 2f);
            }
            else
            {
                heightTarget = transform.position.y;
            }

            heightChangeTime = Time.time + Random.Range(3f, 8f);
            sideCheckTime = Time.time;
            lastStateChangeTime = Time.time;
        }

        protected override void OnDestroy()
        {
            allLeeches.Remove(this);
            base.OnDestroy();
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateMovement();
            CheckIfStuck();
        }

        #region Target Detection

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
                var npcs = GNPC.FindTargets();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead || npc is Leech)
                    continue;

                sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime)
                return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistanceSqr = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr > detectRangeSqr)
                    continue;

                if (CanSeeTarget(target) && distSqr < closestDistanceSqr)
                {
                    closestDistanceSqr = distSqr;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;

                    if (currentState == State.Idle || currentState == State.Swimming)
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
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                    if (currentState != State.Swimming)
                        ChangeState(State.Swimming);
                }
            }
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null)
                return false;

            Vector3 dirToTarget = (target.position - transform.position).normalized;
            float distance = Vector3.Distance(transform.position, target.position);

            return !Physics.Raycast(transform.position, dirToTarget, distance, groundLayer);
        }

        #endregion Target Detection

        #region State Management

        private void UpdateState()
        {
            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > 2f)
                        newState = State.Swimming;
                    break;

                case State.Swimming:
                    if (currentTarget != null)
                        newState = State.Alert;
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Swimming;
                    else if (timeSinceStateChange > 1f)
                        newState = State.Chasing;
                    break;

                case State.Chasing:
                    if (currentTarget == null)
                        newState = State.Swimming;
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                        if (distSqr <= attackRangeSqr && Time.time - lastAttackTime >= attackCooldown)
                            newState = State.Attacking;
                    }
                    break;

                case State.Attacking:
                    if (currentTarget == null)
                        newState = State.Swimming;
                    else if (timeSinceStateChange > 1f)
                        newState = State.Chasing;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("AttackSequence");

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;
            stateTimer = 0f;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    currentSpeed = 0f;
                    break;

                case State.Swimming:
                    currentSpeed = swimSpeed;
                    break;

                case State.Alert:
                    currentSpeed = swimSpeed * 0.5f;
                    break;

                case State.Chasing:
                    currentSpeed = swimSpeed * 1.5f;
                    break;

                case State.Attacking:
                    currentSpeed = swimSpeed * 2f;
                    StartNamedCoroutine("AttackSequence", PerformAttack());
                    break;
            }
        }

        #endregion State Management

        #region Movement System

        public override void FixedUpdate() { if (!isBeingMindControlled) UpdateMovement(); }

        public void LateUpdate()
        {
            if (isBeingMindControlled) ConstrainToWater();
            else UpdateMovement();
        }

        private void UpdateMovement()
        {
            if (rb == null || isDead)
                return;

            CalculateSteeringForces();
            ApplyMovement();
            ConstrainToWater();
            UpdateRotation();
            UpdateHeight();
        }

        private void CalculateSteeringForces()
        {
            steeringForce = Vector3.zero;

            switch (currentState)
            {
                case State.Idle:
                    steeringForce += Seek(transform.position) * 0.1f;
                    break;

                case State.Swimming:
                    steeringForce += Wander() * 1.0f;
                    break;

                case State.Alert:
                    if (currentTarget != null)
                        steeringForce += Seek(currentTarget.position) * 0.5f;
                    break;

                case State.Chasing:
                case State.Attacking:
                    if (currentTarget != null)
                        steeringForce += Seek(currentTarget.position) * 1.5f;
                    break;
            }

            steeringForce += AvoidObstacles() * 2.0f;
            steeringForce += StayInWater() * 3.0f;
            steeringForce += FlockingBehavior() * 1.0f;

            if (steeringForce.magnitude > maxSpeed)
                steeringForce = steeringForce.normalized * maxSpeed;
        }

        private Vector3 Seek(Vector3 target)
        {
            Vector3 desired = (target - transform.position).normalized * currentSpeed;
            return desired - rb.velocity;
        }

        private Vector3 Wander()
        {
            wanderAngle += Random.Range(-0.5f, 0.5f);

            Vector3 circleCenter = transform.position + transform.forward * 3f;
            Vector3 displacement = new Vector3(Mathf.Cos(wanderAngle), Random.Range(-0.2f, 0.2f), Mathf.Sin(wanderAngle)) * 2f;
            wanderTarget = circleCenter + displacement;

            return Seek(wanderTarget);
        }

        private Vector3 FlockingBehavior()
        {
            Vector3 flockForce = Vector3.zero;
            Vector3 separation = Vector3.zero;
            Vector3 cohesion = Vector3.zero;
            Vector3 alignment = Vector3.zero;
            int neighborCount = 0;

            foreach (var leech in allLeeches)
            {
                if (leech == this || leech == null || leech.isDead)
                    continue;

                float distSqr = (transform.position - leech.transform.position).sqrMagnitude;
                if (distSqr <= flockRangeSqr)
                {
                    neighborCount++;

                    // separation
                    Vector3 diff = transform.position - leech.transform.position;
                    if (diff.magnitude > 0)
                        separation += diff.normalized / diff.magnitude;

                    // cohesion
                    cohesion += leech.transform.position;

                    // alignment
                    if (leech.rb != null)
                        alignment += leech.rb.velocity;
                }
            }

            if (neighborCount > 0)
            {
                flockForce += separation.normalized * separationForce;

                cohesion /= neighborCount;
                Vector3 cohesionSteer = (cohesion - transform.position).normalized * cohesionForce;
                flockForce += cohesionSteer;

                alignment /= neighborCount;
                Vector3 alignmentSteer = (alignment - rb.velocity).normalized * alignmentForce;
                flockForce += alignmentSteer;
            }

            return flockForce;
        }

        private Vector3 AvoidObstacles()
        {
            Vector3 avoidanceForce = Vector3.zero;

            Vector3[] directions = {
                transform.forward,
                transform.forward + transform.right * 0.5f,
                transform.forward - transform.right * 0.5f,
                transform.forward + transform.up * 0.3f,
                transform.forward - transform.up * 0.3f
            };

            foreach (Vector3 direction in directions)
            {
                if (Physics.Raycast(transform.position, direction, out RaycastHit hit, obstacleAvoidanceRange, groundLayer))
                {
                    Vector3 avoidDirection = Vector3.Reflect(direction, hit.normal);
                    float strength = (obstacleAvoidanceRange - hit.distance) / obstacleAvoidanceRange;
                    avoidanceForce += avoidDirection * strength * obstacleAvoidanceForce;
                    pathBlocked = true;
                    obstacle = hit.distance / obstacleAvoidanceRange;
                }
            }

            if (avoidanceForce.magnitude < 0.1f)
            {
                pathBlocked = false;
                obstacle = 1f;
                turningDirection = 0f;
            }

            return avoidanceForce;
        }

        private Vector3 StayInWater()
        {
            if (waterVolume == null)
                return Vector3.zero;

            Vector3 force = Vector3.zero;
            Vector3 position = transform.position;

            float surfaceY = waterVolume.GetSurfaceY();
            float bottomY = waterVolume.transform.position.y;

            if (position.y > surfaceY - surfaceBuffer)
            {
                float strength = (position.y - (surfaceY - surfaceBuffer)) / surfaceBuffer;
                force += Vector3.down * strength * waterBoundaryForce;
            }

            if (position.y < bottomY + bottomBuffer)
            {
                float strength = ((bottomY + bottomBuffer) - position.y) / bottomBuffer;
                force += Vector3.up * strength * waterBoundaryForce;
            }

            if (!waterVolume.IsPointInsideXZ(position))
            {
                Vector3 toCenter = waterVolume.transform.position - position;
                toCenter.y = 0;
                force += toCenter.normalized * waterBoundaryForce;
            }

            return force;
        }

        private void ApplyMovement()
        {
            if (pathBlocked)
            {
                currentSpeed = Mathf.Lerp(currentSpeed, -swimSpeed * 0.3f, decelerateSpeed * Time.deltaTime * obstacle);
            }
            else
            {
                float targetSpeed = GetTargetSpeed();
                currentSpeed = Mathf.Lerp(currentSpeed, targetSpeed, accelerateSpeed * Time.deltaTime);
            }

            rb.velocity = Vector3.Lerp(rb.velocity, rb.velocity + steeringForce, accelerateSpeed * Time.deltaTime);

            if (rb.velocity.magnitude > maxSpeed)
                rb.velocity = rb.velocity.normalized * maxSpeed;
            else if (rb.velocity.magnitude < minSpeed && currentState != State.Idle)
                rb.velocity = rb.velocity.normalized * minSpeed;
        }

        private float GetTargetSpeed()
        {
            switch (currentState)
            {
                case State.Idle: return 0f;
                case State.Swimming: return swimSpeed;
                case State.Alert: return swimSpeed * 0.7f;
                case State.Chasing: return swimSpeed * 1.3f;
                case State.Attacking: return swimSpeed * 1.8f;
                default: return swimSpeed;
            }
        }

        private void UpdateHeight()
        {
            if (Time.time >= heightChangeTime)
            {
                if (waterVolume != null)
                {
                    float surfaceY = waterVolume.GetSurfaceY();
                    float bottomY = waterVolume.transform.position.y;
                    heightTarget = Random.Range(bottomY + bottomBuffer + 1f, surfaceY - surfaceBuffer - 1f);
                }
                heightChangeTime = Time.time + Random.Range(2f, 6f);
            }

            Vector3 heightForce = Vector3.zero;
            float heightDiff = heightTarget - transform.position.y;

            if (Mathf.Abs(heightDiff) > 0.5f)
            {
                heightForce = Vector3.up * Mathf.Sign(heightDiff) * 2f;
                steeringForce += heightForce;
            }
        }

        private void ConstrainToWater()
        {
            if (waterVolume == null || isDead)
                return;

            Vector3 position = transform.position;
            bool needsConstraint = false;

            float surfaceY = waterVolume.GetSurfaceY();
            float bottomY = waterVolume.transform.position.y;

            if (position.y > surfaceY - surfaceBuffer)
            {
                position.y = surfaceY - surfaceBuffer;
                needsConstraint = true;
            }
            else if (position.y < bottomY + bottomBuffer)
            {
                position.y = bottomY + bottomBuffer;
                needsConstraint = true;
            }

            if (!waterVolume.IsPointInsideXZ(position))
            {
                Vector3 centerXZ = new Vector3(waterVolume.transform.position.x, position.y, waterVolume.transform.position.z);
                Vector3 direction = (centerXZ - position).normalized;
                position += direction * 1f;
                needsConstraint = true;
            }

            if (needsConstraint)
            {
                transform.position = position;

                Vector3 velocity = rb.velocity;
                if (position.y <= bottomY + bottomBuffer && velocity.y < 0)
                    velocity.y = 0;
                if (position.y >= surfaceY - surfaceBuffer && velocity.y > 0)
                    velocity.y = 0;

                rb.velocity = velocity;
            }
        }

        private void UpdateRotation()
        {
            if (rb.velocity.magnitude < 0.1f)
                return;

            Vector3 targetDirection = rb.velocity.normalized;
            Quaternion targetRotation = Quaternion.LookRotation(targetDirection, Vector3.up);

            float rotationSpeed = pathBlocked ? turnRate * 0.3f : turnRate;
            transform.rotation = targetRotation;
        }

        private void CheckIfStuck()
        {
            float distanceMoved = Vector3.Distance(transform.position, lastPosition);

            if (distanceMoved < 0.05f && rb.velocity.magnitude < 0.5f && currentState != State.Idle)
            {
                stuckTimer += Time.deltaTime;
                if (stuckTimer > 1.5f)
                {
                    Vector3 randomDirection = Random.insideUnitSphere;
                    randomDirection.y = Mathf.Clamp(randomDirection.y, -0.2f, 0.2f);
                    rb.velocity = randomDirection.normalized * swimSpeed * 0.5f;
                    stuckTimer = 0f;
                }
            }
            else
            {
                stuckTimer = 0f;
            }

            lastPosition = transform.position;
        }

        #endregion Movement System

        #region State Handlers

        private void HandleCurrentState()
        {
            stateTimer += Time.deltaTime;

            switch (currentState)
            {
                case State.Idle:
                    PlayAnim("idle");
                    break;

                case State.Swimming:
                    PlayAnim("swim");
                    break;

                case State.Alert:
                    PlayAnim("idle");
                    if (currentTarget != null)
                        LookAt(currentTarget.position, turnRate);
                    break;

                case State.Chasing:
                    PlayAnim("swim");
                    break;

                case State.Attacking:
                    PlayAnim("attack");
                    break;
            }
        }

        #endregion State Handlers

        #region Combat

        protected internal override float PossessedAttackInterval => 1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            var target = PossessionAimVictim(aim, attackRange * 1.2f);
            if (!target) return false;
            PlaySound(attackSounds);
            RetroPlayerTargets.DamageTarget(target, attackDamage, GTHealth.DamageType.Normal, "Leech", this);
            return true;
        }

        private IEnumerator PerformAttack()
        {
            lastAttackTime = Time.time;
            PlaySound(attackSounds);

            yield return new WaitForSeconds(0.3f);

            if (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= attackRange * 1.2f)
            {
                DealDamageToTarget(attackDamage);
            }

            yield return new WaitForSeconds(0.7f);
        }

        private void DealDamageToTarget(float damage)
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Bullet, "Leech");

                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                knockback += Random.insideUnitSphere * 0.2f;
                GTHealth.Instance.DoLaunch(knockback * 3f);
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(damage, "Leech");
            }
        }

        #endregion Combat

        #region Audio and Animation

        public string lastAnim = ""; // so it doesnt spam crossfade

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                if (lastAnim == animName)
                    return;

                lastAnim = animName;
                animator.CrossFade(animName, 0.2f);
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            if (Time.time - lastSoundTime < 0.5f)
                return;

            var clip = clips[Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.PlayOneShot(clip);
                lastSoundTime = Time.time;
            }
        }

        #endregion Audio and Animation

        #region GNPC Implementation

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnTakeDamage(float damage)
        {
            // flinch away from whatever hurt it
            if (rb != null)
            {
                Vector3 nudgeDirection = Random.insideUnitSphere;
                nudgeDirection.y = Mathf.Clamp(nudgeDirection.y, -0.3f, 0.3f);
                rb.velocity += nudgeDirection.normalized * 3f;
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim("death");

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 2f;
                rb.mass = 2f;
            }

            StopNamedCoroutine("AttackSequence");

            StartNamedCoroutine("DeathFloat", DeathFloatSequence());
        }

        private IEnumerator DeathFloatSequence()
        {
            float floatTime = 5f;
            Vector3 surfaceDirection = Vector3.up;

            if (waterVolume != null)
            {
                float surfaceY = waterVolume.GetSurfaceY();
                surfaceDirection = (Vector3.up * (surfaceY - 0.2f) - transform.position).normalized;
            }

            while (floatTime > 0f && rb != null)
            {
                rb.velocity = Vector3.Lerp(rb.velocity, surfaceDirection * 0.5f, Time.deltaTime * 0.3f);

                Quaternion targetRotation = Quaternion.LookRotation(Vector3.forward, Vector3.down);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 0.2f);

                floatTime -= Time.deltaTime;
                yield return null;
            }

            Destroy(gameObject, 8f);
        }

        #endregion GNPC Implementation
    }
}
