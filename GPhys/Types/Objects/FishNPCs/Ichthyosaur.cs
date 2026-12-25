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
    public class Ichthyosaur : GNPC
    {
        // saw you noises
        private static AudioClip[] _AlertSoundsClips;
        internal static AudioClip[] AlertSounds => _AlertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("ichy_alert1"),
            GSounds.Get("ichy_alert2"),
            GSounds.Get("ichy_alert3"),
        };
        // attack noises
        private static AudioClip[] _AttackSoundsClips;
        internal static AudioClip[] AttackSounds => _AttackSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("ichy_attack1"),
            GSounds.Get("ichy_attack2"),
        };
        // chomp
        private static AudioClip[] _BiteSoundsClips;
        internal static AudioClip[] BiteSounds => _BiteSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("ichy_bite1"),
            GSounds.Get("ichy_bite2"),
        };
        // bored fish
        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("ichy_idle1"),
            GSounds.Get("ichy_idle2"),
            GSounds.Get("ichy_idle3"),
            GSounds.Get("ichy_idle4"),
        };
        // ow
        private static AudioClip[] _PainSoundsClips;
        internal static AudioClip[] PainSounds => _PainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("ichy_pain1"),
            GSounds.Get("ichy_pain2"),
            GSounds.Get("ichy_pain3"),
            GSounds.Get("ichy_pain5"),
        };
        // dead fish
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("ichy_die1"),
            GSounds.Get("ichy_die2"),
            GSounds.Get("ichy_die3"),
            GSounds.Get("ichy_die4"),
        };

        public override string NpcClass => "Hostile";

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

        public float cruisingSpeed = 8f;
        public float maxSpeed = 20f;
        public float minSpeed = 3f;
        public float acceleration = 5f;
        public float turnSpeed = 999f;
        public float bankingAngle = 15f;
        public float verticalTurnSpeed = 1.5f;

        public float detectRange = 25f;
        public float loseTargetRange = 35f;
        public float meleeRange = 3f;
        public float rangeAttackDistance = 12f;
        public float idealDistance = 15f;
        public float maxDistance = 20f;

        public float shakeDamage = 35f;
        public float attackSpeed = 15f;

        public float surfaceBuffer = 2f;
        public float bottomBuffer = 2f;
        public float waterBoundaryForce = 10f;

        public float avoidanceRange = 5f;
        public float avoidanceForce = 8f;
        public LayerMask obstacleLayer;

        public Material eyeBaseMaterial;
        public Material eyeMadMaterial;
        public Material eyeClosedMaterial;
        private float blinkTime = 0f;
        private bool isBlinking = false;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public Renderer eyeRenderer;
        public GPhysWaterVolume waterVolume;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] biteSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;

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
        private float circleDirection = 1f;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float meleeRangeSqr;
        private float rangeAttackDistanceSqr;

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
            maxHealth = 200f;
            base.Start();

            detectRangeSqr = detectRange * detectRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            meleeRangeSqr = meleeRange * meleeRange;
            rangeAttackDistanceSqr = rangeAttackDistance * rangeAttackDistance;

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

            if (rb != null)
            {
                rb.useGravity = false;
                rb.drag = 0.5f;
                rb.angularDrag = 3f;
                rb.mass = 50f;
            }

            if (audioSource != null)
            {
                audioSource.spatialBlend = 1f;
                audioSource.minDistance = 5f;
                audioSource.maxDistance = 50f;
                audioSource.rolloffMode = AudioRolloffMode.Linear;
            }

            transform.localScale = Vector3.one * 0.4f;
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
            currentSpeed = cruisingSpeed;
            targetVelocity = transform.forward * currentSpeed;
            wanderTarget = transform.position + transform.forward * 10f;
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
                if (npc == null || npc.IsDead || npc is Ichthyosaur)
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

                if (SourceMapCanTarget?.Invoke(target) != false && CanSeeTarget(target) && distSqr < closestDistanceSqr)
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
                if (distSqr > loseTargetRangeSqr || SourceMapCanTarget?.Invoke(currentTarget) == false)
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
                        else if (onAttack || (distSqr <= rangeAttackDistanceSqr && Random.value < 0.3f))
                            newState = State.RangeAttack;
                    }
                    break;

                case State.RangeAttack:
                case State.MeleeAttack:
                    if (currentTarget == null)
                        newState = State.SwimAround;
                    else if (timeSinceStateChange > 2f)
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
                    currentSpeed = cruisingSpeed * 1.2f;
                    break;

                case State.RangeAttack:
                    currentSpeed = attackSpeed;
                    StartNamedCoroutine("AttackSequence", PerformRangeAttack());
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
                        steeringForce += Seek(currentTarget.position) * 1.5f;
                    break;

                case State.MeleeAttack:
                    if (currentTarget != null)
                        steeringForce += Seek(currentTarget.position) * 2.0f;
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
            wanderAngle += Random.Range(-0.3f, 0.3f);

            Vector3 circleCenter = transform.position + transform.forward * 5f;
            Vector3 displacement = new Vector3(Mathf.Cos(wanderAngle), Random.Range(-0.3f, 0.3f), Mathf.Sin(wanderAngle)) * 3f;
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
            else if (distance < idealDistance * 0.7f)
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
                position += direction * 2f;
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
                if (stuckTimer > 2f)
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
                        LookAt(currentTarget.position, turnSpeed * 2f);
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

            if (Time.time - lastAlertTime > Random.Range(3f, 7f))
            {
                PlaySound(alertSounds);
                lastAlertTime = Time.time;
            }

            float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);
            Vector3 dirToTarget = (currentTarget.position - transform.position).normalized;
            float facingTarget = Vector3.Dot(transform.forward, dirToTarget);

            if (facingTarget > 0.7f && distanceToTarget < idealDistance)
            {
                idealDistance = Mathf.Min(idealDistance + Time.deltaTime * 2f, maxDistance);
            }
            else if (distanceToTarget > idealDistance * 1.5f)
            {
                idealDistance = Mathf.Max(idealDistance - Time.deltaTime * 2f, meleeRange * 2f);
            }
        }

        #endregion State Handlers

        #region Combat

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || onAttack) return false;
            var target = PossessionAimVictim(aim, meleeRange * 1.5f);
            if (!target) return false;
            PlayAnim("attack");
            PlaySound(biteSounds);
            RetroPlayerTargets.DamageTarget(target, shakeDamage, GTHealth.DamageType.Slash, "Ichthyosaur", this);
            return true;
        }

        private IEnumerator PerformMeleeAttack()
        {
            PlayAnim("attack");
            PlaySound(attackSounds);
            onAttack = true;

            yield return new WaitForSeconds(0.3f);

            if (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= meleeRange * 1.5f)
            {
                DealDamageToTarget(shakeDamage, true);
                PlaySound(biteSounds);
            }

            yield return new WaitForSeconds(1.2f);
            onAttack = false;
        }

        private IEnumerator PerformRangeAttack()
        {
            PlayAnim("attack");
            PlaySound(attackSounds);
            onAttack = true;

            float attackTime = 1.5f;
            float elapsed = 0f;
            Vector3 initialDirection = currentTarget != null ? (currentTarget.position - transform.position).normalized : transform.forward;

            while (elapsed < attackTime && currentTarget != null)
            {
                float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);

                if (distanceToTarget <= meleeRange * 1.2f)
                {
                    DealDamageToTarget(shakeDamage, true);
                    PlaySound(biteSounds);
                    break;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            yield return new WaitForSeconds(0.5f);
            onAttack = false;
        }

        private void DealDamageToTarget(float damage, bool applyKnockback)
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Vehicle, "Ichthyosaur");

                if (applyKnockback)
                {
                    Vector3 knockback = (currentTarget.position - transform.position).normalized;
                    knockback += Random.insideUnitSphere * 0.3f;
                    knockback.y = Mathf.Abs(knockback.y);
                    GTHealth.Instance.DoLaunch(knockback * 8f);
                }
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(damage, "Ichthyosaur");
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsNetworkReplica) return;
            if (other.transform == currentTarget)
            {
                enemyTouched = true;
                enemyTouchedTime = Time.time;
                onAttack = true;
            }
        }

        #endregion Combat

        #region Visual and Audio

        private void UpdateVisuals()
        {
            UpdateEyeMaterial();
            UpdateAnimatorSpeed();
        }

        private void UpdateEyeMaterial()
        {
            if (eyeRenderer == null) return;

            if (isBlinking)
            {
                eyeRenderer.material = eyeClosedMaterial;
            }
            else if (onAttack || currentState == State.MeleeAttack || currentState == State.RangeAttack)
            {
                eyeRenderer.material = eyeMadMaterial;
            }
            else
            {
                eyeRenderer.material = eyeBaseMaterial;
            }
        }

        private void UpdateAnimatorSpeed()
        {
            if (animator == null) return;

            float normalizedSpeed = rb.velocity.magnitude / cruisingSpeed;
            animator.speed = Mathf.Clamp(normalizedSpeed, 0.3f, 2.5f);
        }

        private IEnumerator BlinkingRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(Random.Range(2f, 6f));

                isBlinking = true;
                yield return new WaitForSeconds(0.15f);
                isBlinking = false;
            }
        }

        private IEnumerator RandomSoundRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(Random.Range(8f, 15f));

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

            var clip = clips[Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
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
            onAttack = true;

            if (currentState != State.SwimAgitated && Random.value < 0.4f)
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
                rb.drag = 3f;
                rb.mass = 20f;
            }

            StopNamedCoroutine("BlinkingRoutine");
            StopNamedCoroutine("SoundRoutine");
            StopNamedCoroutine("AttackSequence");

            StartNamedCoroutine("DeathFloat", DeathFloatSequence());
        }

        private IEnumerator DeathFloatSequence()
        {
            float floatTime = 8f;
            Vector3 surfaceDirection = Vector3.up;

            if (waterVolume != null)
            {
                float surfaceY = waterVolume.GetSurfaceY();
                surfaceDirection = (Vector3.up * (surfaceY - 0.5f) - transform.position).normalized;
            }

            while (floatTime > 0f && rb != null)
            {
                rb.velocity = Vector3.Lerp(rb.velocity, surfaceDirection * 1f, Time.deltaTime * 0.5f);

                Quaternion targetRotation = Quaternion.LookRotation(Vector3.forward, Vector3.down);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 0.3f);

                floatTime -= Time.deltaTime;
                yield return null;
            }

            Destroy(gameObject, 12f);
        }

        #endregion GNPC Implementation
    }
}
