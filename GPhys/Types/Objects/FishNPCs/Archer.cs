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
using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Objects.FishNPCs;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.FishNPCs
{
    public class Archer : GNPC
    {
        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("arch_idle1"),
            GSounds.Get("arch_idle2"),
            GSounds.Get("arch_idle3"),
        };
        private static AudioClip[] _AlertSoundsClips;
        internal static AudioClip[] AlertSounds => _AlertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("arch_alert1"),
            GSounds.Get("arch_alert2"),
        };
        private static AudioClip[] _AttackSoundsClips;
        internal static AudioClip[] AttackSounds => _AttackSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("arch_attack1"),
            GSounds.Get("arch_attack2"),
        };
        private static AudioClip[] _BiteSoundsClips;
        internal static AudioClip[] BiteSounds => _BiteSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("arch_bite1"),
            GSounds.Get("arch_bite2"),
        };
        private static AudioClip[] _PainSoundsClips;
        internal static AudioClip[] PainSounds => _PainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("arch_pain1"),
            GSounds.Get("arch_pain2"),
            GSounds.Get("arch_pain3"),
            GSounds.Get("arch_pain4"),
        };
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("arch_die1"),
            GSounds.Get("arch_die2"),
            GSounds.Get("arch_die3"),
        };
        internal static AudioClip SpitSound => GSounds.Get("arch_attack2");

        public override string NpcClass => "Xen-DangerousAll";

        private enum State
        {
            Idle,
            SwimAround,
            Alert,
            CircleEnemy,
            RangeAttack,
            MeleeAttack,
            SwimAgitated,
            Dead,
        }

        private State currentState = State.SwimAround;
        private State previousState;

        public float cruisingSpeed = 6f;
        public float maxSpeed = 18f;
        public float minSpeed = 2f;
        public float acceleration = 4f;
        public float turnSpeed = 180f;
        public float bankingAngle = 12f;
        public float verticalTurnSpeed = 1.2f;

        public float detectRange = 20f;
        public float loseTargetRange = 30f;
        public float meleeRange = 2.5f;
        public float spitRange = 25f;
        public float idealDistance = 12f;
        public float maxDistance = 18f;

        public float biteDamage = 15f;
        public float spitDamage = 20f;
        public float attackSpeed = 12f;

        public float surfaceBuffer = 2f;
        public float bottomBuffer = 2f;
        public float waterBoundaryForce = 8f;

        public float avoidanceRange = 4f;
        public float avoidanceForce = 6f;
        public LayerMask obstacleLayer;

        public Material eyeBaseMaterial;
        public Material eyeBlinkMaterial;
        public Material eyeAngryMaterial;
        private float blinkTime = 0f;
        private bool isBlinking = false;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public Renderer eyeRenderer;
        public GPhysWaterVolume waterVolume;
        public Transform spitOrigin;
        public ParticleSystem spitParticle;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] biteSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip spitSound;

        private Vector3 targetVelocity;
        private Vector3 steeringForce;
        private float currentSpeed;
        private Vector3 wanderTarget;
        private float wanderAngle;
        private Vector3 lastPosition;
        private float stuckTimer;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private bool onAttack = false;
        private bool enemyTouched = false;
        private float enemyTouchedTime = -100f;
        private float lastAlertTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float lastSpitTime = -100f;
        private float circleDirection = 1f;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float meleeRangeSqr;
        private float spitRangeSqr;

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
            maxHealth = 50f;
            base.Start();

            detectRangeSqr = detectRange * detectRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            meleeRangeSqr = meleeRange * meleeRange;
            spitRangeSqr = spitRange * spitRange;

            InitializeComponents();
            FindWaterVolume();
            InitializeMovement();
            StartCoroutines();

            if (obstacleLayer == 0)
                obstacleLayer = groundLayer;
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

            if (spitOrigin == null)
                spitOrigin = FindBoneTransform("mouth") ?? transform;

            if (rb != null)
            {
                rb.useGravity = false;
                rb.drag = 0.6f;
                rb.angularDrag = 4f;
                rb.mass = 30f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            if (audioSource != null)
            {
                audioSource.spatialBlend = 1f;
                audioSource.minDistance = 4f;
                audioSource.maxDistance = 40f;
                audioSource.rolloffMode = AudioRolloffMode.Linear;
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void FindWaterVolume()
        {
            if (waterVolume == null)
            {
                var waterVolumes = FindObjectsOfType<GPhysWaterVolume>();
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
            currentSpeed = cruisingSpeed;
            targetVelocity = transform.forward * currentSpeed;
            wanderTarget = transform.position + transform.forward * 8f;
            wanderAngle = 0f;
            lastPosition = transform.position;
            circleDirection = Random.value > 0.5f ? 1f : -1f;

            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + Random.Range(0f, individualTargetCheckInterval);
        }

        private void StartCoroutines()
        {
            StartNamedCoroutine("BlinkingRoutine", BlinkingRoutine());
            StartNamedCoroutine("SoundRoutine", RandomSoundRoutine());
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
            UpdateVisuals();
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
                if (npc == null || npc.IsDead || npc is Archer)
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

                    if (currentState == State.Idle || currentState == State.SwimAround)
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
                    if (currentState != State.SwimAround)
                        ChangeState(State.SwimAround);
                }
            }
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null)
                return false;

            Vector3 dirToTarget = (target.position - transform.position).normalized;
            float distance = Vector3.Distance(transform.position, target.position);

            return !Physics.Raycast(transform.position, dirToTarget, distance, obstacleLayer);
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
                    else if (timeSinceStateChange > 3f)
                        newState = State.SwimAround;
                    break;

                case State.SwimAround:
                    if (currentTarget != null)
                        newState = State.Alert;
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.SwimAround;
                    else if (timeSinceStateChange > 1f)
                        newState = State.CircleEnemy;
                    break;

                case State.CircleEnemy:
                    if (currentTarget == null)
                        newState = State.SwimAround;
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;

                        if (enemyTouched && Time.time - enemyTouchedTime < 0.2f)
                            newState = State.MeleeAttack;
                        else if (distSqr <= spitRangeSqr && Time.time - lastSpitTime >= 2.5f && Random.value < 0.4f)
                            newState = State.RangeAttack;
                    }
                    break;

                case State.RangeAttack:
                case State.MeleeAttack:
                    if (currentTarget == null)
                        newState = State.SwimAround;
                    else if (timeSinceStateChange > 2.5f)
                        newState = State.CircleEnemy;
                    break;

                case State.SwimAgitated:
                    if (timeSinceStateChange > 2f)
                        newState = currentTarget != null ? State.CircleEnemy : State.SwimAround;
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

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            onAttack = false;

            switch (currentState)
            {
                case State.Idle:
                    currentSpeed = 0f;
                    break;

                case State.SwimAround:
                    currentSpeed = cruisingSpeed;
                    break;

                case State.Alert:
                    currentSpeed = cruisingSpeed * 0.7f;
                    break;

                case State.CircleEnemy:
                    currentSpeed = cruisingSpeed * 1.1f;
                    break;

                case State.RangeAttack:
                    currentSpeed = cruisingSpeed * 0.5f;
                    StartNamedCoroutine("AttackSequence", PerformSpitAttack());
                    break;

                case State.MeleeAttack:
                    currentSpeed = attackSpeed;
                    StartNamedCoroutine("AttackSequence", PerformMeleeAttack());
                    break;

                case State.SwimAgitated:
                    currentSpeed = maxSpeed;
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
        }

        private void CalculateSteeringForces()
        {
            steeringForce = Vector3.zero;

            switch (currentState)
            {
                case State.Idle:
                    steeringForce += Seek(transform.position) * 0.1f;
                    break;

                case State.SwimAround:
                    steeringForce += Wander() * 1.0f;
                    break;

                case State.Alert:
                    if (currentTarget != null)
                        steeringForce += Seek(currentTarget.position) * 0.5f;
                    break;

                case State.CircleEnemy:
                    if (currentTarget != null)
                        steeringForce += CircleTarget(currentTarget.position) * 1.0f;
                    break;

                case State.RangeAttack:
                    if (currentTarget != null)
                        steeringForce += Seek(currentTarget.position) * 0.3f;
                    break;

                case State.MeleeAttack:
                    if (currentTarget != null)
                        steeringForce += Seek(currentTarget.position) * 1.5f;
                    break;

                case State.SwimAgitated:
                    steeringForce += Flee(lastKnownTargetPosition) * 1.0f;
                    steeringForce += Wander() * 0.5f;
                    break;
            }

            steeringForce += AvoidObstacles() * 2.0f;
            steeringForce += StayInWater() * 3.0f;

            if (steeringForce.magnitude > maxSpeed)
                steeringForce = steeringForce.normalized * maxSpeed;
        }

        private Vector3 Seek(Vector3 target)
        {
            Vector3 desired = (target - transform.position).normalized * currentSpeed;
            return desired - rb.velocity;
        }

        private Vector3 Flee(Vector3 target)
        {
            Vector3 desired = (transform.position - target).normalized * currentSpeed;
            return desired - rb.velocity;
        }

        private Vector3 Wander()
        {
            wanderAngle += Random.Range(-0.4f, 0.4f);

            Vector3 circleCenter = transform.position + transform.forward * 4f;
            Vector3 displacement = new Vector3(Mathf.Cos(wanderAngle), Random.Range(-0.4f, 0.4f), Mathf.Sin(wanderAngle)) * 2.5f;
            wanderTarget = circleCenter + displacement;

            return Seek(wanderTarget);
        }

        private Vector3 CircleTarget(Vector3 target)
        {
            Vector3 toTarget = target - transform.position;
            float distance = toTarget.magnitude;

            Vector3 desired = Vector3.zero;

            if (distance > idealDistance)
            {
                desired = toTarget.normalized * currentSpeed;
            }
            else if (distance < idealDistance * 0.6f)
            {
                desired = -toTarget.normalized * currentSpeed;
            }
            else
            {
                Vector3 perpendicular = Vector3.Cross(toTarget.normalized, Vector3.up) * circleDirection;
                desired = perpendicular.normalized * currentSpeed;

                if (Random.value < 0.01f)
                    circleDirection *= -1f;
            }

            return desired - rb.velocity;
        }

        private Vector3 AvoidObstacles()
        {
            Vector3 avoidanceForceVector = Vector3.zero;

            Vector3[] directions = {
                transform.forward,
                transform.forward + transform.right * 0.5f,
                transform.forward - transform.right * 0.5f,
                transform.forward + transform.up * 0.3f,
                transform.forward - transform.up * 0.3f
            };

            foreach (Vector3 direction in directions)
            {
                if (Physics.Raycast(transform.position, direction, out RaycastHit hit, avoidanceRange, obstacleLayer))
                {
                    if (currentTarget == null || hit.collider.transform != currentTarget)
                    {
                        Vector3 avoidDirection = Vector3.Reflect(direction, hit.normal);
                        float strength = (avoidanceRange - hit.distance) / avoidanceRange;
                        avoidanceForceVector += avoidDirection * strength * avoidanceForce;
                    }
                }
            }

            return avoidanceForceVector;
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
                float strength = (bottomY + bottomBuffer - position.y) / bottomBuffer;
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
            rb.velocity = Vector3.Lerp(rb.velocity, rb.velocity + steeringForce, acceleration * Time.deltaTime);

            if (rb.velocity.magnitude > maxSpeed)
                rb.velocity = rb.velocity.normalized * maxSpeed;
            else if (rb.velocity.magnitude < minSpeed && currentState != State.Idle)
                rb.velocity = rb.velocity.normalized * minSpeed;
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
                position += direction * 1.5f;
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

            float bankAmount = Vector3.Dot(rb.velocity.normalized, transform.right) * bankingAngle;
            targetRotation *= Quaternion.Euler(0, 0, -bankAmount);

            float rotationSpeed = currentState == State.Alert ? turnSpeed * 0.5f : turnSpeed;
            transform.rotation = targetRotation; // slerping is too buggy now 3:
        }

        private void CheckIfStuck()
        {
            float distanceMoved = Vector3.Distance(transform.position, lastPosition);

            if (distanceMoved < 0.1f && rb.velocity.magnitude < 1f && currentState != State.Idle)
            {
                stuckTimer += Time.deltaTime;
                if (stuckTimer > 1.5f)
                {
                    Vector3 randomDirection = Random.insideUnitSphere;
                    randomDirection.y = Mathf.Clamp(randomDirection.y, -0.3f, 0.3f);
                    rb.velocity = randomDirection.normalized * currentSpeed;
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
            switch (currentState)
            {
                case State.Idle:
                    PlayAnim("idle");
                    break;

                case State.SwimAround:
                    PlayAnim("swim");
                    break;

                case State.Alert:
                    PlayAnim("idle");
                    if (currentTarget != null)
                        LookAt(currentTarget.position, turnSpeed);
                    break;

                case State.CircleEnemy:
                    PlayAnim("swim");
                    HandleCircleEnemyBehavior();
                    break;

                case State.SwimAgitated:
                    PlayAnim("swim_fast");
                    break;
            }
        }

        private void HandleCircleEnemyBehavior()
        {
            if (currentTarget == null)
                return;

            if (Time.time - lastAlertTime > Random.Range(4f, 8f))
            {
                PlaySound(alertSounds);
                lastAlertTime = Time.time;
            }
        }

        #endregion State Handlers

        #region Combat

        private IEnumerator PerformMeleeAttack()
        {
            PlayAnim("bite");
            PlaySound(attackSounds);
            onAttack = true;

            if (rb != null)
                rb.velocity = rb.velocity * 0.3f;

            yield return new WaitForSeconds(0.3f);

            if (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= meleeRange * 1.5f)
            {
                DealDamageToTarget(biteDamage, false);
                PlaySound(biteSounds);
            }

            yield return new WaitForSeconds(1f);
            onAttack = false;
        }

        protected internal override float PossessedAttackInterval => 1.3f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || onAttack) return false;
            PlayAnim("spit");
            PlaySound(attackSounds);
            var mouth = FindBoneTransform("mouth");
            var spray = mouth ? mouth.GetComponentInChildren<ParticleSystem>() : null;
            if (spray)
            {
                spray.transform.rotation = Quaternion.LookRotation(aim);
                spray.Play();
                PlaySound(new[] { spitSound });
            }
            var target = PossessionAimVictim(aim, spitRange);
            if (target) RetroPlayerTargets.DamageTarget(target, spitDamage, GTHealth.DamageType.Acid, "Archer", this);
            return true;
        }

        private IEnumerator PerformSpitAttack()
        {
            onAttack = true;
            lastSpitTime = Time.time;

            if (rb != null)
                rb.velocity = rb.velocity * 0.2f;

            PlayAnim("spit");
            PlaySound(attackSounds);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            yield return new WaitForSeconds(0.3f);

            var spitBone = FindBoneTransform("mouth");
            var spitParticleSystem = spitBone != null ? spitBone.GetComponentInChildren<ParticleSystem>() : null;
            if (spitParticleSystem != null && currentTarget != null)
            {
                spitParticleSystem.transform.LookAt(currentTarget);
                var mainModule = spitParticleSystem.main;
                mainModule.gravityModifier = Vector3.Distance(transform.position, currentTarget.position) / 50f;
                spitParticleSystem.Play();
                PlaySound(new AudioClip[] { spitSound });

                Bounds spitBounds = spitParticleSystem.shape.enabled
                    ? new Bounds(spitOrigin.position, Vector3.one * spitRange)
                    : spitParticleSystem.GetComponent<Renderer>()?.bounds
                        ?? new Bounds(spitOrigin.position, Vector3.one * spitRange);

                Vector3 toTarget = currentTarget.position - spitOrigin.position;
                float distance = toTarget.magnitude;

                if (distance <= spitRange && spitBounds.Contains(currentTarget.position))
                {
                    if (currentTarget.TryGetComponent(out GNPC npc))
                    {
                        npc.TakeDamage(spitDamage, "Archer");
                    }
                    else if (currentTarget.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(spitDamage, GTHealth.DamageType.Acid, "Archer");
                    }
                }
            }

            yield return new WaitForSeconds(1f);

            onAttack = false;
        }

        private void FireSpitProjectile() => StartCoroutine(PerformSpitAttack());

        private void DealDamageToTarget(float damage, bool applyKnockback)
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Slash, "Archer");

                if (applyKnockback)
                {
                    Vector3 knockback = (currentTarget.position - transform.position).normalized;
                    knockback += Random.insideUnitSphere * 0.2f;
                    knockback.y = Mathf.Abs(knockback.y);
                    GTHealth.Instance.DoLaunch(knockback * 6f);
                }
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(damage);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsNetworkReplica) return;
            if (other.transform == currentTarget)
            {
                enemyTouched = true;
                enemyTouchedTime = Time.time;
            }
        }

        #endregion Combat

        #region Visual and Audio

        private void UpdateVisuals()
        {
            UpdateAnimatorSpeed();
        }

        private void UpdateAnimatorSpeed()
        {
            if (animator == null) return;

            float normalizedSpeed = rb.velocity.magnitude / cruisingSpeed;
            animator.speed = Mathf.Clamp(normalizedSpeed, 0.4f, 2f);
        }

        private IEnumerator BlinkingRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(Random.Range(3f, 4.5f));

                isBlinking = true;
                yield return new WaitForSeconds(0.2f);
                isBlinking = false;
                yield return new WaitForSeconds(0.3f);
                isBlinking = true;
                yield return new WaitForSeconds(0.4f);
                isBlinking = false;
                yield return new WaitForSeconds(0.5f);
            }
        }

        private IEnumerator RandomSoundRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(Random.Range(6f, 12f));

                if (currentState == State.SwimAround || currentState == State.Idle)
                {
                    PlaySound(idleSounds);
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

        private Transform FindBoneTransform(string boneName)
        {
            Transform[] bones = GetComponentsInChildren<Transform>();
            foreach (Transform bone in bones)
            {
                if (bone.name.ToLower().Contains(boneName.ToLower()))
                    return bone;
            }
            return null;
        }

        #endregion Visual and Audio

        #region GNPC Implementation

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(painSounds);

            if (currentState != State.SwimAgitated && Random.value < 0.3f)
                ChangeState(State.SwimAgitated);
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim("death");
            PlaySound(deathSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 2f;
                rb.mass = 15f;
            }

            StopNamedCoroutine("BlinkingRoutine");
            StopNamedCoroutine("SoundRoutine");
            StopNamedCoroutine("AttackSequence");

            StartNamedCoroutine("DeathFloat", DeathFloatSequence());
        }

        private IEnumerator DeathFloatSequence()
        {
            float floatTime = 6f;
            Vector3 surfaceDirection = Vector3.up;

            if (waterVolume != null)
            {
                float surfaceY = waterVolume.GetSurfaceY();
                surfaceDirection = (Vector3.up * (surfaceY - 0.5f) - transform.position).normalized;
            }

            while (floatTime > 0f && rb != null)
            {
                rb.velocity = Vector3.Lerp(rb.velocity, surfaceDirection * 1f, Time.deltaTime * 0.4f);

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
