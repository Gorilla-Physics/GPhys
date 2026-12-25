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
    public class Osprey : GNPC
    {
        public override string NpcClass => "United States";
        public override bool CanBleed => false;

        private enum State
        {
            Idle,
            Patrol,
            Deploy,
            Dropping,
            Retreat,
            Dead
        }

        private State currentState = State.Patrol;

        public float cruiseSpeed = 20f;
        public float maxSpeed = 30f;
        public float acceleration = 5f;
        public float turnSpeed = 60f;
        public float uprightForce = 15f;
        public float hoverHeight = 50f;

        public float detectionRange = 100f;
        public float deployRange = 80f;
        public float retreatRange = 150f;
        public int maxTroops = 4;

        public Rigidbody rb;
        public Animator animator;
        public AudioSource rotorAudioSource;
        public AudioSource effectsAudioSource;
        public ParticleSystem[] smokeEffects;
        public ParticleSystem explosionEffect;
        public Transform[] troopSpawnPoints;

        public AudioClip[] rotorSounds;
        public AudioClip[] explosionSounds;
        public AudioClip[] deploymentSounds;

        private Transform currentTarget;
        private Vector3 deployPosition;
        private Vector3 patrolTarget;
        private bool isDeploying = false;
        private bool hasDamageEffects = false;
        private int deployedTroops = 0;
        private float lastStateChangeTime = 0f;
        private float lastTargetScanTime = 0f;
        private float deployStartTime = 0f;

        private Vector3 desiredPosition;
        private Vector3 desiredVelocity;
        private float goalSpeed;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 2f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 1f;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 400f;
            isDangerous = true;
            isMachineryOrPowerful = true;

            base.Start();

            InitializeComponents();
            SetRandomPatrolTarget();
            goalSpeed = cruiseSpeed;
            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            transform.position += Vector3.up * hoverHeight;

            StartNamedCoroutine("RotorSounds", PlayRotorSounds());
        }

        private void InitializeComponents()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            animator = GetComponentInChildren<Animator>();

            rotorAudioSource = GetComponent<AudioSource>();
            if (rotorAudioSource == null)
                rotorAudioSource = gameObject.AddComponent<AudioSource>();
            if (effectsAudioSource == null)
            {
                var effectsAudio = new GameObject("EffectsAudio");
                effectsAudio.transform.SetParent(transform);
                effectsAudioSource = effectsAudio.AddComponent<AudioSource>();
            }

            smokeEffects = new ParticleSystem[1];
            smokeEffects[0] = this.FindBone("smoke").gameObject.GetComponent<ParticleSystem>();
            explosionEffect = this.FindBone("explosion").gameObject.GetComponent<ParticleSystem>();

            SetupRigidbody();
            ConfigureAudio();

            Transform t1 = this.FindBone("t1");
            Transform t2 = this.FindBone("t2");
            if (t1 != null && t2 != null)
            {
                troopSpawnPoints = new Transform[2];
                troopSpawnPoints[0] = t1;
                troopSpawnPoints[1] = t2;
            }
            else
            {
                if (troopSpawnPoints == null || troopSpawnPoints.Length == 0)
                {
                    troopSpawnPoints = new Transform[maxTroops];
                    for (int i = 0; i < maxTroops; i++)
                    {
                        var spawnPoint = new GameObject($"TroopSpawn_{i}").transform;
                        spawnPoint.SetParent(transform);
                        spawnPoint.localPosition = new Vector3(UnityEngine.Random.Range(-2f, 2f), -3f, UnityEngine.Random.Range(-2f, 2f));
                        troopSpawnPoints[i] = spawnPoint;
                    }
                }
            }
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

        private void ConfigureAudio()
        {
            rotorAudioSource.spatialBlend = 1f;
            rotorAudioSource.rolloffMode = AudioRolloffMode.Linear;
            rotorAudioSource.maxDistance = 200f;
            rotorAudioSource.loop = true;

            effectsAudioSource.spatialBlend = 1f;
            effectsAudioSource.rolloffMode = AudioRolloffMode.Linear;
            effectsAudioSource.maxDistance = 100f;
        }

        protected override void Think()
        {
            if (isDead) return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateDamageEffects();
        }

        private void Update()
        {
            if (isDead) return;

            base.Update();
            if (!isBeingMindControlled) UpdateFlightPhysics();
            UpdateRotorEffects();
        }

        private void FixedUpdate()
        {
            if (isDead || rb == null) return;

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
                if (npc == null || npc.IsDead || npc.IsCombine) continue;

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

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != null && currentTarget != bestTarget)
            {
                currentTarget = bestTarget;
                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    ChangeState(State.Deploy);
                }
            }
            else if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance > retreatRange)
                {
                    currentTarget = null;
                    if (currentState != State.Retreat)
                        ChangeState(State.Retreat);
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
                    if (currentTarget != null)
                        newState = State.Deploy;
                    else if (timeSinceStateChange > 5f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Deploy;
                    else if (Vector3.Distance(transform.position, patrolTarget) < 20f)
                        SetRandomPatrolTarget();
                    break;

                case State.Deploy:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else if (Vector3.Distance(transform.position, deployPosition) < 15f && !isDeploying)
                        newState = State.Dropping;
                    break;

                case State.Dropping:
                    if (deployedTroops >= maxTroops || timeSinceStateChange > 20f)
                        newState = State.Retreat;
                    break;

                case State.Retreat:
                    if (timeSinceStateChange > 10f)
                        newState = State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("DeployTroops");

            currentState = newState;
            lastStateChangeTime = Time.time;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Patrol:
                    goalSpeed = cruiseSpeed;
                    break;

                case State.Deploy:
                    if (currentTarget != null)
                    {
                        Vector3 offset = UnityEngine.Random.insideUnitCircle * 30f;
                        deployPosition = currentTarget.position + new Vector3(offset.x, hoverHeight, offset.y);
                        goalSpeed = maxSpeed;
                    }
                    break;

                case State.Dropping:
                    goalSpeed = 0f;
                    isDeploying = true;
                    deployStartTime = Time.time;
                    StartNamedCoroutine("DeployTroops", DeployTroopsSequence());
                    if (animator != null)
                    {
                        animator.Play("OpenBay", 1, 0f);
                        animator.SetLayerWeight(1, 1f);
                    }
                    PlaySound(deploymentSounds);
                    break;

                case State.Retreat:
                    goalSpeed = maxSpeed;
                    isDeploying = false;
                    if (animator != null)
                    {
                        animator.Play("CloseBay", 1, 0f);
                        animator.SetLayerWeight(1, 0f);
                    }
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

                case State.Deploy:
                    HandleDeploy();
                    break;

                case State.Dropping:
                    HandleDropping();
                    break;

                case State.Retreat:
                    HandleRetreat();
                    break;
            }
        }

        private void HandleIdle()
        {
            desiredVelocity = Vector3.zero;
            MaintainHoverHeight();
        }

        private void HandlePatrol()
        {
            Vector3 direction = (patrolTarget - transform.position).normalized;
            desiredVelocity = direction * goalSpeed;
            LookAt(patrolTarget, turnSpeed * 0.5f);
        }

        private void HandleDeploy()
        {
            if (currentTarget != null)
            {
                Vector3 direction = (deployPosition - transform.position).normalized;
                desiredVelocity = direction * goalSpeed;
                LookAt(deployPosition, turnSpeed);
            }
        }

        private void HandleDropping()
        {
            desiredVelocity = Vector3.zero;
            MaintainHoverHeight();
        }

        private void HandleRetreat()
        {
            Vector3 retreatDirection;
            if (currentTarget != null)
            {
                retreatDirection = (transform.position - currentTarget.position).normalized;
            }
            else
            {
                retreatDirection = transform.forward;
            }

            Vector3 retreatTarget = transform.position + retreatDirection * 100f;
            retreatTarget.y = transform.position.y;

            Vector3 direction = (retreatTarget - transform.position).normalized;
            desiredVelocity = direction * goalSpeed;
        }

        private void MaintainHoverHeight()
        {
            RaycastHit hit;
            if (Physics.Raycast(transform.position, Vector3.down, out hit, 200f, groundLayer))
            {
                float targetY = hit.point.y + hoverHeight;
                float currentY = transform.position.y;

                if (Mathf.Abs(currentY - targetY) > 5f)
                {
                    desiredVelocity.y = (targetY - currentY) * 2f;
                }
            }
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

            Vector3 direction = desiredVelocity.sqrMagnitude > 0.01f
                ? desiredVelocity.normalized
                : transform.forward;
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
            float bankAngle = 25f;
            float bankAmount = Mathf.Lerp(0f, turnAmount * bankAngle, Time.deltaTime * 2f);

            float currentYaw = transform.eulerAngles.y;
            float desiredYaw = Quaternion.LookRotation(direction, Vector3.up).eulerAngles.y;
            float turnSpeed = this.turnSpeed;

            currentYaw = Mathf.MoveTowardsAngle(
                currentYaw,
                desiredYaw,
                turnSpeed * Time.deltaTime
            );

            transform.rotation = Quaternion.Euler(
                transform.eulerAngles.x,
                currentYaw,
                -bankAmount
            );
        }

        private void UpdateRotorEffects()
        {
            if (rotorAudioSource != null && rotorSounds != null && rotorSounds.Length > 0)
            {
                float speedRatio = rb.velocity.magnitude / maxSpeed;
                rotorAudioSource.pitch = Mathf.Lerp(0.8f, 1.2f, speedRatio);
            }
        }

        private void ApplyFlightForces()
        {
            Vector3 currentVelocity = rb.velocity;
            Vector3 velocityDifference = desiredVelocity - currentVelocity;
            Vector3 thrustForce = velocityDifference * acceleration;

            rb.AddForce(thrustForce, ForceMode.Force);
        }

        private void MaintainUpright()
        {
            Vector3 currentUp = transform.up;
            Vector3 desiredUp = Vector3.up;
            Vector3 uprightTorque = Vector3.Cross(currentUp, desiredUp) * uprightForce;
            rb.AddTorque(uprightTorque, ForceMode.Force);

            Vector3 dampingTorque = -rb.angularVelocity * 3f;
            rb.AddTorque(dampingTorque, ForceMode.Force);
        }

        private const float PossessedDeployCooldown = 20f;
        private float nextPossessedDeploy;

        protected internal override void OnPossessed() => desiredVelocity = Vector3.zero;

        protected internal override void OnPossessionEnded()
        {
            desiredVelocity = Vector3.zero;
            goalSpeed = cruiseSpeed;
            SetRandomPatrolTarget();
        }

        // ApplyFlightForces does the pushing, this only says which way.
        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (isDead) return true;
            desiredVelocity = isDeploying ? Vector3.zero : input * (sprint ? maxSpeed : cruiseSpeed);
            float yaw = Mathf.MoveTowardsAngle(transform.eulerAngles.y, Quaternion.LookRotation(forward, Vector3.up).eulerAngles.y, turnSpeed * Time.fixedDeltaTime);
            float bank = -Vector3.Dot(rb.linearVelocity, transform.right) / maxSpeed * 25f;
            rb.MoveRotation(Quaternion.Slerp(rb.rotation, Quaternion.Euler(0f, yaw, bank), .2f));
            UpdateDamageEffects();
            return true;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || isDeploying || Time.time < nextPossessedDeploy || troopSpawnPoints == null || troopSpawnPoints.Length == 0) return false;
            nextPossessedDeploy = Time.time + PossessedDeployCooldown;
            isDeploying = true;
            if (effectsAudioSource && deploymentSounds is { Length: > 0 })
                effectsAudioSource.PlayOneShot(deploymentSounds[UnityEngine.Random.Range(0, deploymentSounds.Length)]);
            StartCoroutine(DeployTroopsSequence());
            return true;
        }

        private IEnumerator DeployTroopsSequence()
        {
            deployedTroops = 0;

            yield return new WaitForSeconds(2f);

            for (int i = 0; i < maxTroops && i < troopSpawnPoints.Length; i++)
            {
                if (troopSpawnPoints[i] != null)
                {
                    Vector3 spawnPos = troopSpawnPoints[i].position;

                    RaycastHit hit;
                    if (Physics.Raycast(spawnPos, Vector3.down, out hit, 200f, groundLayer))
                    {
                        spawnPos = hit.point + Vector3.up * 0.5f;
                    }

                    var grunt = Plugin.Instance.SpawnHumanGrunt(troopSpawnPoints[i].position, troopSpawnPoints[i].rotation);
                    if (grunt is HGrunt replacement)
                        replacement.BeginRepel(hit.collider != null ? hit.point : spawnPos - Vector3.up * 10f);
                    else if (grunt is HumanGrunt classic)
                    {
                        classic.transform.position = spawnPos;
                        classic.isRepellingFromRope = true;
                    }
                    if (grunt == null) continue;

                    deployedTroops++;
                    yield return new WaitForSeconds(1f);
                }
            }

            yield return new WaitForSeconds(3f);
            isDeploying = false;
        }

        private void UpdateDamageEffects()
        {
            float healthPercentage = GetHealthPercentage();

            if (healthPercentage < 0.5f && !hasDamageEffects)
            {
                hasDamageEffects = true;

                if (smokeEffects != null)
                {
                    foreach (var smoke in smokeEffects)
                    {
                        if (smoke != null)
                            smoke.Play();
                    }
                }
            }
        }

        private void SetRandomPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 150f;
            patrolTarget = transform.position + new Vector3(randomOffset.x, UnityEngine.Random.Range(-10f, 20f), randomOffset.y);
        }

        private IEnumerator PlayRotorSounds()
        {
            while (!isDead)
            {
                if (rotorAudioSource != null && rotorSounds != null && rotorSounds.Length > 0)
                {
                    if (!rotorAudioSource.isPlaying)
                    {
                        rotorAudioSource.clip = rotorSounds[0];
                        rotorAudioSource.Play();
                    }
                }
                yield return new WaitForSeconds(1f);
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || effectsAudioSource == null) return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                effectsAudioSource.PlayOneShot(clip);
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        protected override void OnTakeDamage(float damage)
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            StopNamedCoroutine("RotorSounds");
            StopNamedCoroutine("DeployTroops");

            if (rotorAudioSource != null)
                rotorAudioSource.Stop();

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
                rb.drag = 0.5f;
                rb.angularDrag = 0.2f;
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * 200f, ForceMode.Impulse);
            }

            PlaySound(explosionSounds);

            if (explosionEffect != null)
            {
                explosionEffect.Play();
            }

            StartNamedCoroutine("DeathSequence", DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            float deathTime = 0f;

            while (deathTime < 8f)
            {
                if (UnityEngine.Random.value < 0.1f)
                {
                    PlaySound(explosionSounds);
                }

                deathTime += Time.deltaTime;
                yield return null;
            }

            PlaySound(explosionSounds);

            Collider[] nearby = Physics.OverlapSphere(transform.position, 20f);
            foreach (var collider in nearby)
            {
                if (collider.GetComponent<GNPC>() != null)
                {
                    collider.GetComponent<GNPC>().TakeDamage(150f);
                }
                else if (collider.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(100f);
                }
            }

            Destroy(gameObject, 0.1f);
        }

        protected override void OnDestroy()
        {
            if (rotorAudioSource != null && rotorAudioSource.isPlaying)
                rotorAudioSource.Stop();

            base.OnDestroy();
        }
    }
}
