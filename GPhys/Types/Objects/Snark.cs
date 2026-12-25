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
    public class Snark : GNPC
    {
        // hunting you noises
        private static AudioClip[] _HuntSoundsClips;
        internal static AudioClip[] HuntSounds => _HuntSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("snark_hunt1"),
            GSounds.Get("snark_hunt2"),
            GSounds.Get("snark_hunt3"),
            GSounds.Get("snark_hunt4"),
        };
        // boing and chomp noises
        private static AudioClip[] _BounceSoundsClips;
        internal static AudioClip[] BounceSounds => _BounceSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("snark_bite01"),
            GSounds.Get("snark_bite02"),
            GSounds.Get("snark_bite03"),
            GSounds.Get("snark_bite04"),
            GSounds.Get("snark_bite05"),
        };
        // deploy
        internal static AudioClip DeploySound => GSounds.Get("snark_deploy1");
        // death
        internal static AudioClip DeathSound => GSounds.Get("snark_die1");
        // kaboom
        internal static AudioClip ExplosionSound => GSounds.Get("snark_blast1");

        public override string NpcClass => "Xen";

        private enum State
        {
            Idle,
            Hunting,
            Exploding,
            Dead,
        }

        private State currentState = State.Idle;

        public float bounceForce = 7f;
        public float maxSpeed = 8f;
        public float huntSpeed = 7f;
        public float waterSpeedMultiplier = 0.9f;
        public float turnRate = 999f;
        public float randomMovementForce = 7f;

        public float biteDamage = 10f;
        public float explosionDamage = 5f;
        public float explosionRadius = 5f;
        public float attackCooldown = 0.5f;
        public float detonateDelay = 15f;

        public bool didFinishLoading = false;

        public float huntRange = 15f;
        public float loseTargetRange = 25f;

        public Rigidbody rb;
        public Collider bodyCollider;
        public AudioSource audioSource;
        public ParticleSystem explosionEffect;

        public AudioClip[] huntSounds;
        public AudioClip[] bounceSounds;
        public AudioClip deploySound;
        public AudioClip deathSound;
        public AudioClip explosionSound;

        private Transform currentTarget;
        private Transform owner;
        private Vector3 targetDirection;
        private Vector3 previousPosition;

        private float dieTime;
        private float nextHuntTime = 0f;
        private float nextHitTime = 0f;
        private float nextAttackTime = 0f;
        private float nextBounceSoundTime = 0f;
        private float lastSoundTime = 0f;

        private bool isInWater = false;
        private bool hasOwner = false;
        private bool isExploding = false;

        public string idleAnimation = "snark_Idle";
        public string runAnimation = "snark_Run";
        public string jumpAnimation = "snark_Jump";
        public string glideAnimation = "snark_Jump";
        public string landAnimation = "snark_Land";

        private Animator animator;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 3.0f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        protected override void Start()
        {
            didFinishLoading = false;
            maxHealth = 2f;
            isDangerous = true;
            isCombine = false;
            base.Start();

            InitializeComponents();
            dieTime = Time.time + detonateDelay;
            nextHuntTime = Time.time + 2f;
            previousPosition = transform.position;

            explosionEffect = this.transform.Find("Snark GutSplash")?.GetComponent<ParticleSystem>();

            individualTargetCheckTime =
                Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (owner != null)
            {
                hasOwner = true;
            }
            else
            {
                owner = new GameObject("Snark_Owner_Temp").transform;
                hasOwner = true;
            }

            StartNamedCoroutine("HuntRoutine", HuntRoutine());
        }

        private void InitializeComponents()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            bodyCollider = GetComponent<Collider>();
            animator = GetComponentInChildren<Animator>();

            if (rb != null)
            {
                rb.mass = 2f;
                rb.drag = 1f;
                rb.angularDrag = 3f;
                rb.useGravity = true;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            if (audioSource != null)
            {
                audioSource.spatialBlend = 1f;
                audioSource.minDistance = 2f;
                audioSource.maxDistance = 20f;
                audioSource.rolloffMode = AudioRolloffMode.Linear;
            }
            didFinishLoading = true;
        }

        public void SetOwner(Transform newOwner)
        {
            if (newOwner == null)
            {
                hasOwner = false;
                owner = null;
                return;
            }
            owner = newOwner;
            hasOwner = owner != null;
        }

        protected override void Think()
        {
            if (isDead || isExploding || !didFinishLoading)
                return;

            CheckDetonationTime();
            UpdateWaterState();
            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            HandleMovement();
            CheckIfStuck();
            UpdateAnimation();
        }

        private void CheckDetonationTime()
        {
            if (!didFinishLoading)
                return;

            float timeLeft = dieTime - Time.time;

            if (timeLeft <= 0f)
            {
                Explode();
                return;
            }

            if (timeLeft <= 0.5f && timeLeft >= 0.3f && Time.time - lastSoundTime > 0.1f)
            {
                PlaySound(new AudioClip[] { deathSound });
                lastSoundTime = Time.time;
            }
        }

        private void UpdateWaterState()
        {
            Collider[] waterColliders = Physics.OverlapSphere(transform.position, 0.5f);
            bool foundWater = false;

            foreach (var collider in waterColliders)
            {
                var waterVolume = collider.GetComponent<GPhysWaterVolume>();
                if (waterVolume != null && waterVolume.IsPointInsideXZ(transform.position))
                {
                    float surfaceY = waterVolume.GetSurfaceY();
                    foundWater = transform.position.y < surfaceY;
                    break;
                }
            }

            isInWater = foundWater;

            if (isInWater && rb != null)
            {
                rb.velocity *= waterSpeedMultiplier;
                rb.velocity += Vector3.up * 8f * Time.deltaTime;
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                currentState = parsedState;
                HandleStateChange();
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
                if (npc == null || npc.IsDead || npc is Snark)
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

            if (currentTarget != null)
            {
                float distanceToTarget = Vector3.Distance(
                    transform.position,
                    currentTarget.position
                );
                if (distanceToTarget > loseTargetRange || !CanSeeTarget(currentTarget))
                {
                    currentTarget = null;
                }
            }

            if (currentTarget == null)
            {
                Transform bestTarget = null;
                float closestDistance = float.MaxValue;

                for (int i = 0; i < sharedPotentialTargets.Count; i++)
                {
                    var target = sharedPotentialTargets[i];
                    if (target == null)
                        continue;

                    if (hasOwner && owner != null && target == owner)
                        continue;

                    float distance = Vector3.Distance(transform.position, target.position);
                    if (distance <= huntRange && distance < closestDistance && CanSeeTarget(target))
                    {
                        closestDistance = distance;
                        bestTarget = target;
                    }
                }

                if (bestTarget != null)
                {
                    currentTarget = bestTarget;
                    currentState = State.Hunting;
                    PlaySound(huntSounds);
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

        private void HandleMovement()
        {
            if (rb == null)
                return;

            switch (currentState)
            {
                case State.Idle:
                    HandleIdleMovement();
                    break;

                case State.Hunting:
                    HandleHuntingMovement();
                    break;
            }

            if (!isGrounded && rb.angularVelocity.magnitude < 0.1f)
            {
                Vector3 randomSpin = new Vector3(
                    UnityEngine.Random.Range(-100f, 100f),
                    0f,
                    UnityEngine.Random.Range(-100f, 100f)
                );
                rb.angularVelocity = randomSpin;
            }
            else if (isGrounded)
            {
                rb.angularVelocity = Vector3.zero;
            }

            if (rb.velocity.magnitude > maxSpeed)
            {
                rb.velocity = rb.velocity.normalized * maxSpeed;
            }

            if (rb.velocity.magnitude > 0.1f)
            {
                Vector3 lookDirection = rb.velocity.normalized;
                lookDirection.y = 0;
                if (lookDirection.magnitude > 0.1f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(lookDirection);
                    transform.rotation = Quaternion.Slerp(
                        transform.rotation,
                        targetRotation,
                        turnRate * Time.deltaTime
                    );
                }
            }
        }

        private void HandleIdleMovement()
        {
            if (UnityEngine.Random.value < 0.02f)
            {
                Vector3 randomDirection = new Vector3(
                    UnityEngine.Random.Range(-1f, 1f),
                    0f,
                    UnityEngine.Random.Range(-1f, 1f)
                ).normalized;

                rb.AddForce(randomDirection * randomMovementForce, ForceMode.Impulse);
            }
        }

        private void HandleHuntingMovement()
        {
            if (currentTarget == null)
                return;

            Vector3 directionToTarget = (currentTarget.position - transform.position).normalized;
            targetDirection = directionToTarget;

            float currentSpeed = rb.velocity.magnitude;
            float speedAdjustment = 50f / (currentSpeed + 10f);
            if (speedAdjustment > 1.2f)
                speedAdjustment = 1.2f;

            Vector3 huntForce = rb.velocity * speedAdjustment + targetDirection * bounceForce;
            rb.velocity = huntForce;
        }

        private void CheckIfStuck()
        {
            float distanceMoved = Vector3.Distance(transform.position, previousPosition);

            if (distanceMoved < 0.1f && rb.velocity.magnitude < 1f)
            {
                Vector3 randomForce = new Vector3(
                    UnityEngine.Random.Range(-randomMovementForce, randomMovementForce),
                    UnityEngine.Random.Range(0f, randomMovementForce * 0.5f),
                    UnityEngine.Random.Range(-randomMovementForce, randomMovementForce)
                );
                rb.AddForce(randomForce, ForceMode.Impulse);
            }

            previousPosition = transform.position;
        }

        private IEnumerator HuntRoutine()
        {
            while (!isDead && !isExploding)
            {
                yield return new WaitForSeconds(0.1f);

                if (Time.time >= nextHuntTime)
                {
                    nextHuntTime = Time.time + 2f;

                    if (currentTarget == null)
                    {
                        currentState = State.Idle;
                    }
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsNetworkReplica) return;
            if (isDead || isExploding)
                return;

            GameObject other = collision.gameObject;

            if (hasOwner && owner != null && other.transform.root == owner.root)
                return;

            if (hasOwner)
            {
                hasOwner = false;
                owner = null;
            }

            Vector3 angles = transform.eulerAngles;
            angles.x = 0;
            angles.z = 0;
            transform.eulerAngles = angles;

            if (Time.time < nextHitTime)
                return;

            var targetNPC = other.GetComponent<GNPC>();
            bool isPlayer = other.transform.root == GorillaTagger.Instance.transform.root;

            if ((targetNPC != null || isPlayer) && Time.time >= nextAttackTime)
            {
                PerformBiteAttack(other.transform);
            }

            nextHitTime = Time.time + 0.1f;
            nextHuntTime = Time.time;

            if (Time.time >= nextBounceSoundTime)
            {
                float pitch = CalculatePitch();

                if (!isGrounded)
                {
                    PlaySound(huntSounds, pitch);
                }
                else
                {
                    PlaySound(bounceSounds, pitch);
                }

                nextBounceSoundTime = Time.time + 0.5f;
            }
        }

        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => huntSpeed;
        protected internal override float PossessedAttackInterval => .55f;
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || isExploding) return false;
            var victim = PossessionAimVictim(aim, .9f);
            if (!victim) return false;
            PerformBiteAttack(victim);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            ForceKill();
            return true;
        }

        private void PerformBiteAttack(Transform target)
        {
            if (target.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(biteDamage, "Snark");

                Vector3 knockback = (target.position - transform.position).normalized;
                knockback.y = 0.3f;
            }
            else
            {
                RetroPlayerTargets.DamageTarget(target, biteDamage, GTHealth.DamageType.Normal, "Snark", this);
            }

            PlaySound(new AudioClip[] { deploySound }, CalculatePitch());
            nextAttackTime = Time.time + attackCooldown;

            explosionDamage += 10f;
        }

        private float CalculatePitch()
        {
            float timeLeft = dieTime - Time.time;
            float pitch = 155f - 60f * (timeLeft / detonateDelay);
            return Mathf.Clamp(pitch, 80f, 155f) / 100f;
        }

        private void Explode()
        {
            if (isExploding) return;
            isExploding = true;

            currentState = State.Exploding;
            StopNamedCoroutine("HuntRoutine");

            PlaySound(new AudioClip[] { explosionSound });

            if (explosionEffect != null)
            {
                explosionEffect.Play();
                explosionEffect.transform.SetParent(null, true);
            }

            Log.Info("Snark exploded at " + transform.position);

            if (isBeingMindControlled)
            {
                foreach (var head in RetroPlayerTargets.RemoteHeads())
                {
                    float distance = Vector3.Distance(head.position, transform.position);
                    if (distance >= explosionRadius) continue;
                    RetroPlayerTargets.DamageRemote(head, explosionDamage * (1f - distance / explosionRadius), "Snark", this);
                }
            }

            Collider[] hitColliders = Physics.OverlapSphere(transform.position, explosionRadius);
            foreach (var hitCollider in hitColliders)
            {
                float distance = Vector3.Distance(transform.position, hitCollider.transform.position);
                float damageMultiplier = 1f - (distance / explosionRadius);

                if (hitCollider.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(explosionDamage * damageMultiplier, "Snark");

                    Vector3 explosionForce = (hitCollider.transform.position - transform.position).normalized;
                    explosionForce.y = 1f;
                }
                else if (hitCollider.GetComponent<GNPC>() != null)
                {
                    var npc = hitCollider.GetComponent<GNPC>();
                    if (npc != this)
                        npc.TakeDamage(explosionDamage * damageMultiplier, "Snark");
                }
            }

            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.Gib,
                transform.position,
                3f,
                15,
                true
            );

            StartCoroutine(DelayedDie());
        }

        private IEnumerator DelayedDie()
        {
            yield return new WaitForSeconds(0.2f);
            Die();
        }

        private void PlaySound(AudioClip[] clips, float pitch = 1f)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.pitch = pitch;
                audioSource.PlayOneShot(clip);
            }
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (isDead || isExploding) return;
            currentHealth -= amount;
            if (currentHealth <= 0f) Explode();
        }

        protected override void OnTakeDamage(float damage)
        { }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            StopNamedCoroutine("HuntRoutine");

            var renderers = GetComponentsInChildren<Renderer>();
            foreach (var renderer in renderers)
                renderer.enabled = false;

            Destroy(gameObject, 0.5f);
        }

        protected override void HandleStateChange()
        { }

        public override string GetCurrentState() => currentState.ToString();

        private void UpdateAnimation()
        {
            if (animator == null) return;

            switch (currentState)
            {
                case State.Idle:
                    animator.Play(idleAnimation);
                    break;

                case State.Hunting:
                    if (!isGrounded)
                    {
                        if (rb.velocity.y > 1f)
                            animator.Play(jumpAnimation);
                        else if (rb.velocity.y < -1f)
                            animator.Play(glideAnimation);
                        else
                            animator.Play(runAnimation);
                    }
                    else
                    {
                        if (rb.velocity.magnitude > 1f)
                            animator.Play(runAnimation);
                        else
                            animator.Play(idleAnimation);
                    }
                    break;

                case State.Exploding:
                case State.Dead:
                    break;
            }

            if (isGrounded && rb != null && Mathf.Abs(rb.velocity.y) < 0.1f)
                animator.Play(landAnimation);
        }

        public float TimeUntilDetonation => Mathf.Max(0f, dieTime - Time.time);
        public bool HasTarget => currentTarget != null;
        public Transform CurrentTarget => currentTarget;
    }
}
