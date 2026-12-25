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
    public class Hornet : GNPC
    {
        public override string NpcClass => "Xen-DangerousAll";

        public enum State
        { Idle, Seeking, Homing, Attack, Dead }

        private State currentState = State.Seeking;
        private State previousState;

        public Transform target;
        public float detectRange = 20f;
        public float loseTargetRange = 30f;
        public float seekSpeed = 12f;
        public float homingSpeed = 18f;
        public float turnSpeed = 15f;
        public float attackDamage = 5f;
        public float lifetime = 8f;
        public float homingAccuracy = 2f;
        public float attackRange = 1.5f;

        public AudioSource audioSource;
        public AudioClip[] buzzSounds;
        public AudioClip[] attackSounds;
        public ParticleSystem trailEffect;
        public ParticleSystem attackEffect;
        public Light glowLight;
        public Rigidbody rb;
        public Collider bodyCollider;
        public AlienGrunt owner;

        private Vector3 initialDirection;
        private Vector3 lastKnownTargetPosition;
        private float spawnTime;
        private float lastSoundTime;
        private const float soundInterval = 1.5f;
        private bool hasAttacked = false;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 3.0f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.3f;

        protected override void Start()
        {
            maxHealth = 1f;
            isDangerous = true;
            base.Start();

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            bodyCollider = GetComponent<Collider>();
            if (bodyCollider == null)
                bodyCollider = gameObject.AddComponent<SphereCollider>();

            rb.mass = 0.1f;
            rb.drag = 1f;
            rb.angularDrag = 5f;
            rb.useGravity = false;
            rb.freezeRotation = true;

            if (audioSource != null)
            {
                audioSource.spatialBlend = 1f;
                audioSource.rolloffMode = AudioRolloffMode.Linear;
                audioSource.maxDistance = 20f;
                audioSource.volume = 0.7f;
            }

            if (glowLight != null)
            {
                glowLight.enabled = true;
                glowLight.color = Color.yellow;
                glowLight.intensity = 0.5f;
                glowLight.range = 3f;
            }

            initialDirection = transform.forward;
            spawnTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (rb != null)
            {
                rb.velocity = initialDirection * seekSpeed;
            }

            StartNamedCoroutine("LifetimeCheck", LifetimeCoroutine());
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean, bzz
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        protected override void Think()
        {
            if (isDead) return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            PlayBuzzSounds();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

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

            foreach (var npc in cachedNPCs)
            {
                if (npc == null || npc.IsDead) continue;
                if (npc is Hornet) continue;
                if (npc is AlienGrunt) continue;

                if (npc is ClassicScientist || npc is ClassicBarneyCalhoun || npc is Headcrab || npc is ClassicBullSquid || npc is Houndeye)
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime) return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = FindNearestTarget();

            if (bestTarget != null && target != bestTarget)
            {
                target = bestTarget;
                lastKnownTargetPosition = bestTarget.position;
                if (currentState == State.Seeking)
                {
                    ChangeState(State.Homing);
                }
            }
            else if (target != null)
            {
                float distance = Vector3.Distance(transform.position, target.position);
                if (distance > loseTargetRange)
                {
                    target = null;
                    ChangeState(State.Seeking);
                }
                else
                {
                    lastKnownTargetPosition = target.position;
                }
            }
        }

        private Transform FindNearestTarget()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;

            foreach (var potentialTarget in sharedPotentialTargets)
            {
                if (potentialTarget == null) continue;

                float distSqr = (potentialTarget.position - selfPos).sqrMagnitude;
                if (distSqr < detectRange * detectRange && distSqr < minDistSqr)
                {
                    Vector3 toTarget = (potentialTarget.position - selfPos).normalized;
                    Vector3 currentDirection = rb != null ? rb.velocity.normalized : transform.forward;

                    float angle = Vector3.Angle(currentDirection, toTarget);
                    if (angle < 120f)
                    {
                        minDistSqr = distSqr;
                        nearest = potentialTarget;
                    }
                }
            }

            return nearest;
        }

        private void UpdateState()
        {
            State newState = currentState;

            switch (currentState)
            {
                case State.Seeking:
                    if (target != null)
                        newState = State.Homing;
                    break;

                case State.Homing:
                    if (target == null)
                        newState = State.Seeking;
                    else if (Vector3.Distance(transform.position, target.position) <= attackRange)
                        newState = State.Attack;
                    break;

                case State.Attack:
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private void ChangeState(State newState)
        {
            previousState = currentState;
            currentState = newState;

            switch (newState)
            {
                case State.Attack:
                    StartNamedCoroutine("Attack", PerformAttack());
                    break;
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Seeking:
                    HandleSeeking();
                    break;

                case State.Homing:
                    HandleHoming();
                    break;

                case State.Attack:
                    HandleAttack();
                    break;
            }
        }

        private void HandleSeeking()
        {
            if (rb == null) return;

            Vector3 currentVelocity = rb.velocity;
            float currentSpeed = Mathf.Max(currentVelocity.magnitude * 0.98f, seekSpeed * 0.3f);

            rb.velocity = initialDirection * currentSpeed;
            transform.rotation = Quaternion.LookRotation(rb.velocity.normalized);
        }

        private void HandleHoming()
        {
            if (rb == null || target == null) return;

            Vector3 targetPos = target.position + Vector3.up * 0.5f;
            Vector3 direction = (targetPos - transform.position).normalized;

            Vector3 randomOffset = UnityEngine.Random.insideUnitSphere * (1f - homingAccuracy);
            direction = (direction + randomOffset * 0.1f).normalized;
            Steer(direction * homingSpeed);
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!rb) return false;
            Steer(input * homingSpeed * (sprint ? 1.4f : 1f));
            return true;
        }

        private void Steer(Vector3 desiredVelocity)
        {
            Vector3 currentVelocity = rb.velocity;
            Vector3 newVelocity = Vector3.Lerp(currentVelocity, desiredVelocity, turnSpeed * Time.deltaTime);

            rb.velocity = newVelocity;
            if (newVelocity.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(newVelocity.normalized);
        }

        private void HandleAttack()
        {
            if (rb != null)
                rb.velocity = Vector3.zero;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || hasAttacked) return false;
            var victim = PossessionAimVictim(aim, attackRange * 2f);
            if (!victim) return false;
            target = victim;
            StartCoroutine(PerformAttack());
            return true;
        }

        private IEnumerator PerformAttack()
        {
            if (hasAttacked) yield break;
            hasAttacked = true;

            if (rb != null)
                rb.velocity = Vector3.zero;

            if (attackEffect != null)
                attackEffect.Play();

            PlaySound(attackSounds);

            if (target != null)
            {
                float distance = Vector3.Distance(transform.position, target.position);
                if (distance <= attackRange * 2f)
                {
                    if (target.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(attackDamage, "Alien Grunt");

                        Vector3 knockback = (target.position - transform.position).normalized;
                        knockback.y = 0.3f;
                        GTHealth.Instance.DoLaunch(knockback * 5f);
                    }
                    else if (target.GetComponent<GNPC>() != null)
                    {
                        var npc = target.GetComponent<GNPC>();
                        npc.TakeDamage(attackDamage, "Alien Grunt");

                        var targetRb = npc.GetComponent<Rigidbody>();
                        if (targetRb != null)
                        {
                            Vector3 knockback = (target.position - transform.position).normalized;
                            targetRb.AddForce(knockback * 3f, ForceMode.Impulse);
                        }
                    }
                    else RetroPlayerTargets.DamageRemote(target, attackDamage, "Alien Grunt", this);
                }
            }

            yield return new WaitForSeconds(0.1f);

            Die();
        }

        private IEnumerator LifetimeCoroutine()
        {
            yield return new WaitForSeconds(lifetime);
            if (!isDead && !hasAttacked)
            {
                Die();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsNetworkReplica) return;
            if (isDead || hasAttacked) return;

            if (other.transform == target || other.transform.root == target?.root)
            {
                ChangeState(State.Attack);
                return;
            }

            if (other.transform.root == GorillaTagger.Instance.transform.root)
            {
                target = other.transform;
                ChangeState(State.Attack);
                return;
            }

            var npc = other.GetComponent<GNPC>();
            if (npc != null && !npc.IsDead && npc != owner)
            {
                if (npc is ClassicScientist || npc is ClassicBarneyCalhoun || npc is Headcrab ||
                    npc is ClassicBullSquid || npc is Houndeye)
                {
                    target = other.transform;
                    ChangeState(State.Attack);
                    return;
                }
            }

            if (!other.isTrigger)
            {
                Die();
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null) return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        private void PlayBuzzSounds()
        {
            if (Time.time - lastSoundTime > soundInterval && !isDead)
            {
                if (UnityEngine.Random.value < 0.3f)
                {
                    PlaySound(buzzSounds);
                    lastSoundTime = Time.time;
                }
            }
        }

        protected override void HandleStateChange()
        { }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (trailEffect != null)
                trailEffect.Stop();

            if (glowLight != null)
                glowLight.enabled = false;

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            Destroy(gameObject, 1f);
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}
