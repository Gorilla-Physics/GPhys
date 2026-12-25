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

namespace GPhys.Types.Objects
{
    public class ClassicApache : GNPC
    {
        public override string NpcClass => "United States";
        public override bool CanBleed => false;

        private enum State
        {
            Idle,
            Patrol,
            Hunt,
            Attack,
            Evade,
            Dead
        }

        private State currentState = State.Patrol;
        private State previousState;

        public float cruiseSpeed = 15f;
        public float maxSpeed = 25f;
        public float acceleration = 8f;
        public float turnSpeed = 70f;
        public float bankAngle = 30f;
        public float uprightForce = 20f;
        public float stabilizationForce = 15f;

        public float detectionRange = 80f;
        public float loseTargetRange = 120f;
        public float attackRange = 60f;
        public float rocketRange = 80f;
        public float chainGunRange = 50f;

        public float chainGunDamage = 10f;
        public float chainGunFireRate = 0.08f;
        public float rocketDamage = 150f;
        public float rocketCooldown = 3f;
        public int rocketBurstCount = 2;
        public float rocketBurstDelay = 0.5f;

        public Transform[] rocketMounts;
        public Transform chainGunMount;
        public ParticleSystem muzzleFlashEffect;
        public ParticleSystem[] engineEffects;
        public ParticleSystem[] smokeEffects;
        public LineRenderer chainGunTracer;
        public Light searchLight;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        public AudioSource rotorAudioSource;
        public AudioSource weaponAudioSource;
        public AudioClip[] rotorSounds;
        public AudioClip[] chainGunSounds;
        public AudioClip[] rocketSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] deathSounds;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private Vector3 desiredPosition;
        private Vector3 desiredVelocity;
        private Vector3 previousPosition;

        private float lastChainGunTime;
        private float lastRocketTime;
        private float lastSoundTime;
        private float lastStateChangeTime;
        private float lastTargetDetectionTime;

        private bool isAttacking = false;
        private bool canSeeTarget = false;
        private bool rocketSideToggle = false;
        private int currentRocketBurst = 0;
        private int smokeLevel = 0;

        public static GameObject RocketPrefab;

        private float bankAmount = 0f;
        private float forceAmount = 40f;
        private float goalSpeed = 0f;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;



        public Transform playerTargetVisualEffectAnimationRiggingMultiArmConstraintAH64_MGunSourceObjectWithAimAxisAtMinusYAndUpAxisAtYWithWorldUpTypeAtSceneUp;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 250f;
            isDangerous = true;
            isMachineryOrPowerful = true;

            base.Start();

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            if (rotorAudioSource == null)
                rotorAudioSource = gameObject.AddComponent<AudioSource>();
            if (weaponAudioSource == null)
            {
                var weaponAudio = new GameObject("WeaponAudio");
                weaponAudio.transform.SetParent(transform);
                weaponAudioSource = weaponAudio.AddComponent<AudioSource>();
            }

            SetupRigidbody();
            SetupWeaponMounts();
            SetupEffects();

            SetRandomPatrolTarget();
            goalSpeed = cruiseSpeed;
            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            previousPosition = transform.position;

            StartNamedCoroutine("RotorSounds", PlayRotorSounds());

            playerTargetVisualEffectAnimationRiggingMultiArmConstraintAH64_MGunSourceObjectWithAimAxisAtMinusYAndUpAxisAtYWithWorldUpTypeAtSceneUp = this.FindBone("PlayerTarget", this.transform);

            if (searchLight != null)
                searchLight.enabled = true;
        }

        private void SetupRigidbody()
        {
            rb.useGravity = false;
            rb.mass = 1f;
            rb.drag = 1f;
            rb.angularDrag = 5f;
            rb.freezeRotation = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        private void SetupWeaponMounts()
        {
            if (rocketMounts == null || rocketMounts.Length == 0)
            {
                rocketMounts = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    var mount = this.FindBone($"RocketMount_{i}", this.transform) ?? new GameObject($"RocketMount_{i}").transform;
                    mount.SetParent(transform);
                    rocketMounts[i] = mount;
                }
            }

            if (chainGunMount == null)
            {
                chainGunMount = this.FindBone("ChainGunMount", this.transform) ?? new GameObject("ChainGunMount").transform;
                chainGunMount.SetParent(transform);
            }
        }

        private void SetupEffects()
        {
            if (chainGunTracer == null)
            {
                var tracerObj = new GameObject("ChainGunTracer");
                tracerObj.transform.SetParent(chainGunMount);
                chainGunTracer = tracerObj.AddComponent<LineRenderer>();
                chainGunTracer.enabled = false;
                chainGunTracer.positionCount = 2;
                chainGunTracer.startWidth = 0.001f;
                chainGunTracer.endWidth = 0.002f;
                chainGunTracer.material = new Material(Shader.Find("GUI/Text Shader"));
                chainGunTracer.startColor = Color.yellow;
            }
        }

        protected override void Think()
        {
            if (isDead) return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateSmokeEffects();

            if (currentTarget != null && playerTargetVisualEffectAnimationRiggingMultiArmConstraintAH64_MGunSourceObjectWithAimAxisAtMinusYAndUpAxisAtYWithWorldUpTypeAtSceneUp != null)
                playerTargetVisualEffectAnimationRiggingMultiArmConstraintAH64_MGunSourceObjectWithAimAxisAtMinusYAndUpAxisAtYWithWorldUpTypeAtSceneUp.position = currentTarget.position;
        }

        private void Update()
        {
            if (isDead) return;

            base.Update();
            UpdateFlightPhysics();
            UpdateWeaponTracking();
        }

        private void FixedUpdate()
        {
            if (isDead || rb == null) return;

            ApplyYawTorque();
            ApplyFlightForces();
            MaintainUpright();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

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
                if (npc == null || npc.IsDead) continue;
                if (npc is ClassicApache) continue;

                if (npc is ClassicScientist sci && !sci.IsDead)
                    sharedPotentialTargets.Add(sci.transform);
                else if (npc is ClassicBarneyCalhoun barney && !barney.IsDead)
                    sharedPotentialTargets.Add(barney.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime) return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance > detectionRange) continue;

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
                        ChangeState(State.Hunt);
                        PlaySound(alertSounds);
                    }
                }
                else
                {
                    lastKnownTargetPosition = bestTarget.position;
                    canSeeTarget = true;
                }
            }
            else if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance > loseTargetRange)
                {
                    currentTarget = null;
                    canSeeTarget = false;
                    if (currentState != State.Patrol)
                        ChangeState(State.Patrol);
                }
                else
                {
                    canSeeTarget = false;
                }
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null) return false;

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
                        newState = State.Hunt;
                    else if (timeSinceStateChange > 3f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    else if (Vector3.Distance(transform.position, patrolTarget) < 10f)
                        SetRandomPatrolTarget();
                    break;

                case State.Hunt:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else if (Vector3.Distance(transform.position, currentTarget.position) <= attackRange)
                        newState = State.Attack;
                    break;

                case State.Attack:
                    if (currentTarget == null)
                        newState = State.Hunt;
                    else if (Vector3.Distance(transform.position, currentTarget.position) > attackRange + 20f)
                        newState = State.Hunt;
                    break;

                case State.Evade:
                    if (timeSinceStateChange > 3f)
                        newState = currentTarget != null ? State.Attack : State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("RocketBurst");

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
                    goalSpeed = cruiseSpeed;
                    break;

                case State.Hunt:
                    goalSpeed = maxSpeed * 0.8f;
                    break;

                case State.Attack:
                    goalSpeed = maxSpeed * 0.6f;
                    break;

                case State.Evade:
                    goalSpeed = maxSpeed;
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

                case State.Hunt:
                    HandleHunt();
                    break;

                case State.Attack:
                    HandleAttack();
                    break;

                case State.Evade:
                    HandleEvade();
                    break;
            }
        }

        private void HandleIdle()
        {
            desiredVelocity = Vector3.zero;
            desiredPosition = transform.position;
        }

        private void HandlePatrol()
        {
            Vector3 direction = (patrolTarget - transform.position).normalized;
            desiredVelocity = direction * goalSpeed;
            desiredPosition = patrolTarget;

            LookAt(patrolTarget, turnSpeed * 0.5f);
        }

        private void HandleHunt()
        {
            if (currentTarget == null) return;

            Vector3 targetPos = canSeeTarget ? currentTarget.position : lastKnownTargetPosition;
            Vector3 direction = (targetPos - transform.position).normalized;

            desiredVelocity = direction * goalSpeed;
            desiredPosition = targetPos + Vector3.up * 20f;

            LookAt(targetPos, turnSpeed);
        }

        public Vector3 currentTargetPos;
        public float currentTurnSpeed;
        public float currentTurnTime;
        private float desiredYaw;
        private bool hasYawTarget;

        public void LookAt(Vector3 targetPos, float turnSpeed)
        {
            Vector3 flatDir = targetPos - transform.position;
            flatDir.y = 0f;

            if (flatDir.sqrMagnitude < 0.001f)
                return;

            desiredYaw = Quaternion.LookRotation(flatDir, Vector3.up).eulerAngles.y;
            currentTurnSpeed = turnSpeed;
            currentTurnTime = Time.time;
            hasYawTarget = true;
        }

        private void HandleAttack()
        {
            if (currentTarget == null) return;

            Vector3 targetPos = currentTarget.position;
            float distanceToTarget = Vector3.Distance(transform.position, targetPos);

            Vector3 toTarget = targetPos - transform.position;
            Vector3 circleDirection = Vector3.Cross(toTarget.normalized, Vector3.up).normalized;
            float circleRadius = attackRange * 0.7f;

            Vector3 circlePos = targetPos + circleDirection * circleRadius + Vector3.up * 25f;
            Vector3 direction = (circlePos - transform.position).normalized;

            desiredVelocity = direction * goalSpeed;
            desiredPosition = circlePos;

            LookAt(targetPos, turnSpeed);

            if (canSeeTarget)
            {
                if (distanceToTarget <= chainGunRange && Time.time - lastChainGunTime >= chainGunFireRate)
                {
                    FireChainGun();
                }

                if (distanceToTarget <= rocketRange && Time.time - lastRocketTime >= rocketCooldown && currentRocketBurst <= 0)
                {
                    StartNamedCoroutine("RocketBurst", FireRocketBurst());
                }
            }
        }

        private void HandleEvade()
        {
            Vector3 evasionDirection = Vector3.zero;

            if (currentTarget != null)
            {
                Vector3 awayFromTarget = (transform.position - currentTarget.position).normalized;
                evasionDirection = awayFromTarget + Vector3.Cross(awayFromTarget, Vector3.up) * UnityEngine.Random.Range(-1f, 1f);
            }
            else
            {
                evasionDirection = UnityEngine.Random.insideUnitSphere;
            }

            evasionDirection.y = Mathf.Abs(evasionDirection.y) * 0.5f;
            Vector3 evasionTarget = transform.position + evasionDirection * 30f;

            desiredVelocity = evasionDirection.normalized * goalSpeed;
            desiredPosition = evasionTarget;
        }

        private void UpdateFlightPhysics()
        {
            Vector3 currentVelocity = rb.velocity;
            Vector3 targetVelocity = desiredVelocity;

            float speed = currentVelocity.magnitude;
            if (speed < goalSpeed)
            {
                speed = Mathf.Min(speed + acceleration * Time.deltaTime, goalSpeed);
            }
            else
            {
                speed = Mathf.Max(speed - (goalSpeed / 10f) * Time.deltaTime, goalSpeed);
            }

            Vector3 direction = (desiredPosition - transform.position).normalized;
            targetVelocity = direction * speed;

            Vector3 velocityDifference = targetVelocity - currentVelocity;
            Vector3 thrustForce = velocityDifference * acceleration;
            rb.AddForce(thrustForce, ForceMode.Force);

            Vector3 currentUp = transform.up;
            Vector3 desiredUp = Vector3.up;
            Vector3 uprightTorque = Vector3.Cross(currentUp, desiredUp) * uprightForce;
            rb.AddTorque(uprightTorque, ForceMode.Force);

            Vector3 right = transform.right;
            float turnAmount = Vector3.Dot(direction, right);
            bankAmount = Mathf.Lerp(bankAmount, turnAmount * bankAngle, Time.deltaTime * 2f);

            float currentYaw = transform.eulerAngles.y;

            if (hasYawTarget && Time.time - currentTurnTime < 1f)
            {
                currentYaw = Mathf.MoveTowardsAngle(
                    currentYaw,
                    desiredYaw,
                    currentTurnSpeed * Time.deltaTime
                );
            }
            else
            {
                hasYawTarget = false;
            }

            transform.rotation = Quaternion.Euler(
                transform.eulerAngles.x,
                currentYaw,
                -bankAmount
            );
        }

        private void ApplyYawTorque()
        {
            float currentYaw = rb.rotation.eulerAngles.y;
            float yawError = Mathf.DeltaAngle(currentYaw, desiredYaw);

            float torque =
                (yawError * currentTurnSpeed * 0.02f)     // P
                - (rb.angularVelocity.y * 2.5f);           // D

            rb.AddTorque(Vector3.up * torque, ForceMode.Force);
        }

        private void ApplyFlightForces()
        {
            Vector3 currentVelocity = rb.velocity;
            Vector3 velocityDifference = desiredVelocity - currentVelocity;

            Vector3 thrustForce = velocityDifference * acceleration;
            rb.AddForce(thrustForce, ForceMode.Force);

            Vector3 currentUp = transform.up;
            Vector3 desiredUp = Vector3.up;
            Vector3 uprightTorque = Vector3.Cross(currentUp, desiredUp) * uprightForce;
            rb.AddTorque(uprightTorque, ForceMode.Force);

            Vector3 dampingTorque = -rb.angularVelocity * stabilizationForce;
            rb.AddTorque(dampingTorque, ForceMode.Force);
        }

        private void UpdateWeaponTracking()
        {
        }

        private void FireChainGun()
        {
            lastChainGunTime = Time.time;

            Vector3 gunPosition = chainGunMount.position;
            Vector3 targetDirection = (currentTarget.position - gunPosition).normalized;

            targetDirection += UnityEngine.Random.insideUnitSphere * 0.05f;
            targetDirection.Normalize();

            RaycastHit hit;
            Vector3 endPosition = gunPosition + targetDirection * chainGunRange;

            if (Physics.Raycast(gunPosition, targetDirection, out hit, int.MaxValue))
            {
                endPosition = hit.point;

                /*if (hit.transform == currentTarget)
                {
                    DealDamageToTarget(chainGunDamage);
                }*/
            }
            else
            {
                /*float distanceToTarget = Vector3.Distance(gunPosition, currentTarget.position);
                if (distanceToTarget <= chainGunRange)
                {
                    DealDamageToTarget(chainGunDamage);
                }*/
            }

            if (muzzleFlashEffect != null)
                muzzleFlashEffect.Play();

            //StartNamedCoroutine("ChainGunTracer", ShowTracer(gunPosition, endPosition));


            ShootLibrary.Instance.FireShot(BulletType.ChainGun, gunPosition, endPosition, chainGunMount, null, ShootLibrary.Instance.ShotDamageMultiplier(BulletType.ChainGun, chainGunDamage), new List<Transform>() { this.transform });
            PlaySound(chainGunSounds);
        }

        private IEnumerator FireRocketBurst()
        {
            currentRocketBurst = rocketBurstCount;
            lastRocketTime = Time.time;

            while (currentRocketBurst > 0 && currentTarget != null && currentState == State.Attack)
            {
                FireRocket();
                currentRocketBurst--;

                if (currentRocketBurst > 0)
                    yield return new WaitForSeconds(rocketBurstDelay);
            }

            currentRocketBurst = 0;
        }

        private void FireRocket()
        {
            if (rocketMounts == null || rocketMounts.Length == 0 || currentTarget == null) return;

            Transform rocketMount = rocketMounts[rocketSideToggle ? 1 : 0];
            rocketSideToggle = !rocketSideToggle;

            Vector3 rocketPosition = rocketMount.position;
            Vector3 targetDirection = (currentTarget.position - rocketPosition).normalized;

            GameObject rocket = Instantiate(
                RocketPrefab,
                rocketPosition,
                Quaternion.LookRotation(targetDirection)
            );

            Rocket rocketScript2 = rocket.AddComponent<Rocket>();
            rocketScript2.rb = rocket.GetComponent<Rigidbody>();

            rocketScript2.SetTarget(currentTarget != null ? currentTarget.position : this.transform.position + this.transform.forward * 1000f);

            var rocketScript = rocket.AddComponent<ExplosiveObject>();
            rocketScript.gameObject.GetComponent<Collider>().isTrigger = true;
            Collider[] colliders = GetComponentsInChildren<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                rocketScript.ignoreColliders.Add(colliders[i]);
                Physics.IgnoreCollision(rocket.GetComponent<Collider>(), colliders[i]);
            }
            rocketScript.destructOnTouch = true;
            rocketScript.manualDetonation = false;
            rocketScript.explosionData.DamagePlayer = true;
            rocketScript.explosionData.IsLethal = false;
            rocketScript.explosionData.DamageAmount = rocketDamage;
            rocketScript.effect = rocket.transform.GetChild(0).GetComponent<ParticleSystem>();
            rocketScript.source = rocket.gameObject.GetComponent<AudioSource>();
            rocketScript.explosionDelay = 12f;
            rocketScript.frameBeforeDestroy = () =>
            {
                rocketScript.transform.Find("Missile Rocket").Find("Fire Small").SetParent(null);
            };
            StartNamedCoroutine("EnableRocketCollisionNextFrame", EnableRocketCollisionNextFrame(rocket.GetComponent<Collider>()));

            PlaySound(rocketSounds);
        }

        private IEnumerator EnableRocketCollisionNextFrame(Collider col)
        {
            yield return new WaitForFixedUpdate(); // let physics have its go first
            col.isTrigger = false;
        }

        private IEnumerator ShowTracer(Vector3 start, Vector3 end)
        {
            if (chainGunTracer == null) yield break;

            chainGunTracer.enabled = true;
            chainGunTracer.SetPosition(0, start);
            chainGunTracer.SetPosition(1, end);

            yield return new WaitForSeconds(0.1f);

            chainGunTracer.enabled = false;
        }

        private void DealDamageToTarget(float damage)
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage);
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(damage);
            }
        }

        private void UpdateSmokeEffects()
        {
            if (smokeEffects == null) return;

            float healthPercentage = GetHealthPercentage();
            int newSmokeLevel = 0;

            if (healthPercentage < 0.25f)
                newSmokeLevel = 2;
            else if (healthPercentage < 0.5f)
                newSmokeLevel = 1;

            if (newSmokeLevel != smokeLevel)
            {
                smokeLevel = newSmokeLevel;

                for (int i = 0; i < smokeEffects.Length; i++)
                {
                    if (smokeEffects[i] != null)
                    {
                        if (i < smokeLevel)
                        {
                            if (!smokeEffects[i].isPlaying)
                                smokeEffects[i].Play();
                        }
                        else
                        {
                            if (smokeEffects[i].isPlaying)
                                smokeEffects[i].Stop();
                        }
                    }
                }
            }
        }

        private void SetRandomPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 100f;
            float randomHeight = UnityEngine.Random.Range(20f, 60f);
            patrolTarget = transform.position + new Vector3(randomOffset.x, randomHeight - transform.position.y, randomOffset.y);
        }

        private IEnumerator PlayRotorSounds()
        {
            while (!isDead)
            {
                if (rotorAudioSource != null && rotorSounds != null && rotorSounds.Length > 0)
                {
                    rotorAudioSource.clip = rotorSounds[0];
                    if (!rotorAudioSource.isPlaying)
                    {
                        rotorAudioSource.loop = true;
                        rotorAudioSource.Play();
                    }
                }
                yield return new WaitForSeconds(1f);
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || weaponAudioSource == null) return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                weaponAudioSource.PlayOneShot(clip);
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void TakeDamage(float damage)
        {
            if (UnityEngine.Random.value < 0.3f && currentState != State.Evade)
            {
                ChangeState(State.Evade);
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (UnityEngine.Random.value < 0.2f)
            {
                PlaySound(alertSounds);
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            StopNamedCoroutine("RotorSounds");
            StopNamedCoroutine("RocketBurst");
            StopNamedCoroutine("ChainGunTracer");

            if (rotorAudioSource != null)
                rotorAudioSource.Stop();

            if (searchLight != null)
                searchLight.enabled = false;

            if (smokeEffects != null)
            {
                foreach (var smoke in smokeEffects)
                {
                    if (smoke != null)
                        smoke.Stop();
                }
            }

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 0.8f;
                rb.angularDrag = 0.5f;
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * 100f, ForceMode.Impulse);
            }

            PlaySound(deathSounds);

            StartNamedCoroutine("DeathSequence", DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            float deathTime = 0f;

            while (deathTime < 10f)
            {
                if (UnityEngine.Random.value < 0.1f)
                {
                    Vector3 explosionPos = transform.position + UnityEngine.Random.insideUnitSphere * 5f;
                }

                deathTime += Time.deltaTime;
                yield return null;
            }

            Vector3 finalExplosionPos = transform.position;
            Collider[] nearby = Physics.OverlapSphere(finalExplosionPos, 15f);
            foreach (var collider in nearby)
            {
                if (collider.GetComponent<GNPC>() != null)
                {
                    collider.GetComponent<GNPC>().TakeDamage(200f);
                }
            }

            Destroy(gameObject, 0.1f);
        }

        private void MaintainUpright()
        {
            if (isDead || rb == null) return;

            Vector3 currentUp = transform.up;
            Vector3 desiredUp = Vector3.up;

            Vector3 uprightTorque = Vector3.Cross(currentUp, desiredUp) * uprightForce;

            rb.AddTorque(uprightTorque, ForceMode.Force);
        }
    }
}
