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
    public class ClassicGargantua : GNPC
    {
        public override string NpcClass => "Xen-DangerousAll";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Chasing,
            MeleeAttack,
            FlameAttack,
            StompAttack,
            Dead,
        }

        private State currentState = State.Idle;

        public float detectRange = 25f;
        public float loseTargetRange = 35f;
        public float seeTime = 5f;

        public float walkSpeed = 3f;
        public float turnSpeed = 60f;

        public float meleeAttackRange = 4f;
        public float meleeAttackDamage = 30f;
        public float flameAttackRange = 25f;
        public float flameAttackDamage = 40f;
        public float stompAttackRange = 3f;
        public float stompAttackDamage = 50f;
        public float attackCooldown = 2f;

        public float flameDuration = 4.5f;
        public float flameWidth = 9f;
        public int flameBeamCount = 4;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;

        public Light eyeGlow;
        public ParticleSystem leftFlameEffect;
        public ParticleSystem rightFlameEffect;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] footstepSounds;
        public AudioClip[] flameSounds;
        public AudioClip[] stompSounds;
        public AudioClip[] deathSounds;
        public AudioSource flameSource;

        private Transform currentTarget;
        private Vector3 patrolDestination;
        private float lastAttackTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float nextSeeTime = 0f;
        private bool canAttack = true;
        private bool isFlameActive = false;
        private float flameStartTime = 0f;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.8f;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float meleeAttackRangeSqr;
        private float flameAttackRangeSqr;
        private float stompAttackRangeSqr;

        public Collider flameCollider;

        protected override void Start()
        {
            maxHealth = 800f;
            isDangerous = true;
            isMachineryOrPowerful = true;
            base.Start();

            Initialize();
        }

        private void Initialize()
        {
            detectRangeSqr = detectRange * detectRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            meleeAttackRangeSqr = meleeAttackRange * meleeAttackRange;
            flameAttackRangeSqr = flameAttackRange * flameAttackRange;
            stompAttackRangeSqr = stompAttackRange * stompAttackRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();

            rb.mass = 200f;
            rb.drag = 2f;
            rb.angularDrag = 10f;
            rb.freezeRotation = true;

            flameSource = gameObject.transform.GetChild(0).AddComponent<AudioSource>();
            flameSource.clip = flameSounds[0];
            flameSource.loop = true;
            flameSource.spatialBlend = 1f;
            flameSource.rolloffMode = AudioRolloffMode.Linear;
            flameSource.maxDistance = 50f;
            flameSource.volume = 2f;

            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.maxDistance = 50f;
            audioSource.volume = 1f;

            flameCollider = findBone("FireCollider").GetComponent<Collider>();
            Plugin.Instance.IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, flameCollider);
            flameCollider.gameObject.layer = 18;

            leftFlameEffect = findBone("FireRealistic_P").GetComponentInChildren<ParticleSystem>();
            rightFlameEffect = findBone("FireRealistic_P_2")
                .GetComponentInChildren<ParticleSystem>();

            SetRandomPatrolDestination();
            nextSeeTime = Time.time + seeTime;
            individualTargetCheckTime =
                Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            StartNamedCoroutine("IdleSounds", IdleSoundRoutine());
            StartNamedCoroutine("EyeGlow", EyeGlowRoutine());
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateFlameAttack();
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        protected override void Update()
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
                var npcs = Plugin.EmulateFindGNPC();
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

        private Transform findBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name == name)
                    return current;

                for (int i = 0; i < current.childCount; i++)
                {
                    stack.Push(current.GetChild(i));
                }
            }
            return null;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime)
                return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null || AGrunt.IsAlienGrunt(target.GetComponent<GNPC>()))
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
                nextSeeTime = Time.time + seeTime;

                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    ChangeState(State.Alert);
                }
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr || Time.time > nextSeeTime)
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
                    if (timeSinceStateChange > 5f)
                    {
                        newState = State.Patrol;
                    }
                    break;

                case State.Patrol:
                    if (Vector3.Distance(transform.position, patrolDestination) < 3f)
                    {
                        SetRandomPatrolDestination();
                    }
                    if (timeSinceStateChange > 10f && UnityEngine.Random.value < 0.3f)
                    {
                        newState = State.Idle;
                    }
                    break;

                case State.Alert:
                    if (currentTarget != null && timeSinceStateChange > 2f)
                    {
                        newState = State.Chasing;
                    }
                    else if (currentTarget == null)
                    {
                        newState = State.Patrol;
                    }
                    break;

                case State.Chasing:
                    if (currentTarget == null)
                    {
                        newState = State.Patrol;
                    }
                    else if (canAttack && Time.time - lastAttackTime >= attackCooldown)
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;

                        if (distSqr <= meleeAttackRangeSqr)
                        {
                            newState = State.MeleeAttack;
                        }
                        else if (distSqr <= flameAttackRangeSqr && UnityEngine.Random.value < 0.6f)
                        {
                            newState = State.FlameAttack;
                        }
                        else if (distSqr <= stompAttackRangeSqr && UnityEngine.Random.value < 0.4f)
                        {
                            newState = State.StompAttack;
                        }
                    }
                    break;

                case State.MeleeAttack:
                case State.FlameAttack:
                case State.StompAttack:
                    if (timeSinceStateChange > 3f)
                    {
                        newState = currentTarget != null ? State.Chasing : State.Patrol;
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
                case State.Idle:
                    PlayAnimation("garg_idle");
                    break;

                case State.Alert:
                    PlaySound(alertSounds);
                    break;

                case State.MeleeAttack:
                    StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
                    break;

                case State.FlameAttack:
                    StartNamedCoroutine("FlameAttack", PerformFlameAttack());
                    break;

                case State.StompAttack:
                    StartNamedCoroutine("StompAttack", PerformStompAttack());
                    break;

                case State.Patrol:
                    PlayAnimation("garg_walk");
                    if (Vector3.Distance(transform.position, patrolDestination) < 3f)
                    {
                        SetRandomPatrolDestination();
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

                case State.Alert:
                    HandleAlert();
                    break;

                case State.Chasing:
                    HandleChasing();
                    break;
            }
        }

        private void HandleIdle()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
        }

        private void HandlePatrol()
        {
            Vector3 direction = (patrolDestination - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 movement = direction * walkSpeed;
                movement.y = rb.velocity.y;
                rb.velocity = movement;
            }

            if (direction != Vector3.zero)
            {
                LookAt(patrolDestination, turnSpeed * 0.5f);
            }
        }

        private void HandleAlert()
        {
            PlayAnimation("garg_idle");
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
            }
        }

        private void HandleChasing()
        {
            if (currentTarget == null)
                return;

            PlayAnimation("garg_walk");

            Vector3 direction = (currentTarget.position - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 movement = direction * walkSpeed;
                movement.y = rb.velocity.y;
                rb.velocity = movement;
            }

            LookAt(currentTarget.position, turnSpeed);
        }

        private IEnumerator PerformMeleeAttack()
        {
            canAttack = false;
            lastAttackTime = Time.time;

            PlayAnimation("garg_otherattack");
            PlaySound(attackSounds);

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            yield return new WaitForSeconds(0.8f);

            if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr <= meleeAttackRangeSqr)
                {
                    DealDamageToTarget(currentTarget, meleeAttackDamage);
                    ApplyKnockback(currentTarget, transform.forward * 15f);
                }
            }

            yield return new WaitForSeconds(1.2f);
            canAttack = true;
        }

        private IEnumerator PerformFlameAttack()
        {
            canAttack = false;
            lastAttackTime = Time.time;
            isFlameActive = true;
            flameStartTime = Time.time;

            PlayAnimation("garg_attack_flame");
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (leftFlameEffect != null)
                leftFlameEffect.Play();
            if (rightFlameEffect != null)
                rightFlameEffect.Play();

            yield return new WaitForSeconds(flameDuration);

            if (leftFlameEffect != null)
                leftFlameEffect.Stop();
            if (rightFlameEffect != null)
                rightFlameEffect.Stop();

            isFlameActive = false;
            canAttack = true;
        }

        private IEnumerator PerformStompAttack()
        {
            canAttack = false;
            lastAttackTime = Time.time;

            PlayAnimation("garg_otherattack");
            PlaySound(stompSounds);

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            yield return new WaitForSeconds(1.2f);

            PerformStompDamage();
            CreateGroundShake();

            yield return new WaitForSeconds(1.0f);
            canAttack = true;
        }

        private void UpdateFlameAttack()
        {
            if (flameSource == null)
                return;
            if (!isFlameActive)
            {
                if (flameSource.isPlaying)
                    flameSource.Stop();
                return;
            }

            if (!flameSource.isPlaying)
                flameSource.Play();

            DealFlameDamage();
        }

        // now deals damage with a collider, instead of using a funky raycast system
        private void DealFlameDamage()
        {
            // get all npcs and the player and check if they are in bounds of fireCollider
            Collider[] colliders = Physics.OverlapBox(
                flameCollider.bounds.center,
                flameCollider.bounds.extents,
                flameCollider.transform.rotation
            );
            for (int i = 0; i < colliders.Length; i++)
            {
                var collider = colliders[i];
                if (collider.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(flameAttackDamage, GTHealth.DamageType.Burn);
                    FlameManager.IgniteEntity(GTPlayer.Instance.gameObject, true);
                }
                else if (collider.GetComponent<GNPC>() != null)
                {
                    var npc = collider.GetComponent<GNPC>();
                    if (npc != this && !AGrunt.IsAlienGrunt(npc))
                    {
                        npc.TakeDamage(flameAttackDamage);
                        FlameManager.IgniteEntity(npc.gameObject, false);
                    }
                }
            }
        }

        private void PerformStompDamage()
        {
            Collider[] colliders = Physics.OverlapSphere(transform.position, stompAttackRange);

            foreach (var collider in colliders)
            {
                if (collider.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(stompAttackDamage, "Gargantua");
                    Vector3 knockback = (
                        collider.transform.position - transform.position
                    ).normalized;
                    knockback.y = 0.5f;
                    GTHealth.Instance.DoLaunch(knockback * 20f);
                }
                else if (collider.GetComponent<GNPC>() != null)
                {
                    var npc = collider.GetComponent<GNPC>();
                    if (npc != this && !AGrunt.IsAlienGrunt(npc))
                    {
                        npc.TakeDamage(stompAttackDamage, "Gargantua");
                        if (npc.GetComponent<Rigidbody>() != null)
                        {
                            Vector3 knockback = (
                                npc.transform.position - transform.position
                            ).normalized;
                            npc.GetComponent<Rigidbody>()
                                .AddForce(knockback * 15f, ForceMode.Impulse);
                        }
                    }
                }
            }
        }

        private void CreateGroundShake()
        {
            if (
                Vector3.Distance(transform.position, GorillaTagger.Instance.transform.position)
                < 30f
            ) { }
        }

        private void DealDamageToTarget(Transform target, float damage)
        {
            if (target.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, "Gargantua");
            }
            else if (target.GetComponent<GNPC>() != null)
            {
                var npc = target.GetComponent<GNPC>();
                npc.TakeDamage(damage, "Gargantua");
            }
        }

        private void ApplyKnockback(Transform target, Vector3 force)
        {
            if (target.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.DoLaunch(force);
            }
            else if (target.GetComponent<Rigidbody>() != null)
            {
                target.GetComponent<Rigidbody>().AddForce(force, ForceMode.Impulse);
            }
        }

        private void SetRandomPatrolDestination()
        {
            Vector3 randomOffset = UnityEngine.Random.insideUnitSphere * 25f;
            randomOffset.y = 0f;
            patrolDestination = transform.position + randomOffset;
        }

        public string lastPlayedAnim = "";

        private void PlayAnimation(string animName)
        {
            if (lastPlayedAnim == animName)
                return;

            if (animator != null)
            {
                animator.CrossFade(animName, 0.2f);
                lastPlayedAnim = animName;
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            if (
                Vector3.Distance(
                    transform.position,
                    GorillaTagger.Instance.bodyCollider.transform.position
                ) > 30f
            )
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }

        private IEnumerator IdleSoundRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(10f, 20f));

                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    PlaySound(idleSounds);
                }
            }
        }

        private IEnumerator EyeGlowRoutine()
        {
            while (!isDead)
            {
                if (eyeGlow != null)
                {
                    if (currentTarget != null)
                    {
                        eyeGlow.intensity = Mathf.Lerp(eyeGlow.intensity, 2f, Time.deltaTime * 2f);
                        eyeGlow.enabled = true;
                    }
                    else
                    {
                        eyeGlow.intensity = Mathf.Lerp(eyeGlow.intensity, 0f, Time.deltaTime);
                        if (eyeGlow.intensity < 0.1f)
                            eyeGlow.enabled = false;
                    }
                }
                yield return null;
            }
        }

        public override void TakeDamage(float damage)
        {
            float reducedDamage = damage * 0.1f;

            if (Time.time - lastSoundTime > 3f)
            {
                PlaySound(painSounds);
                lastSoundTime = Time.time;
            }

            base.TakeDamage(reducedDamage);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (currentState == State.Idle || currentState == State.Patrol)
            {
                if (currentTarget == null)
                {
                    UpdateTargetDetection();
                }
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlaySound(deathSounds);

            isFlameActive = false;

            if (leftFlameEffect != null)
                leftFlameEffect.Stop();
            if (rightFlameEffect != null)
                rightFlameEffect.Stop();

            if (eyeGlow != null)
                eyeGlow.enabled = false;

            if (rb != null)
            {
                rb.isKinematic = true;
            }

            if (bodyCollider != null)
            {
                bodyCollider.enabled = false;
            }

            StopNamedCoroutine("IdleSounds");
            StopNamedCoroutine("EyeGlow");

            PlayAnimation("garg_death");

            StartNamedCoroutine("DeathSequence", DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            yield return new WaitForSeconds(3f);

            CreateGroundShake();

            yield return new WaitForSeconds(2f);

            Destroy(gameObject);
        }

        protected override void HandleStateChange()
        { }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}
