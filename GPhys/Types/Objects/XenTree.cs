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

using GPhys.PhysNetwork;
using GorillaLocomotion;
using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class XenTree : GNPC
    {
        public override string NpcClass => "Xen-DangerousAll";

        private enum State
        {
            Idle,
            Attacking,
            Dead,
        }

        private State currentState = State.Idle;

        public float triggerRange = 3f;
        public float attackDamage = 25f;
        public float attackKnockback = 5f;
        public float attackCooldown = 2f;
        public float idleAnimationVariance = 0.4f;

        public AudioClip[] attackHitSounds;
        public AudioClip[] attackMissSounds;
        public AudioClip[] ambientSounds;

        public Animator animator;
        public AudioSource audioSource;
        public Collider triggerCollider;
        public ParticleSystem attackEffect;

        private float lastAttackTime = -100f;
        private float lastSoundTime = -100f;
        private float nextIdleVariation = 0f;
        private bool isAttacking = false;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(16);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.0f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(32);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 3.0f;

        private float triggerRangeSqr;

        private const string ANIM_IDLE = "hackerIdle";
        private const string ANIM_ATTACK = "hackerAttack";
        private const string ANIM_DEATH = "hackerDie";

        protected override void Start()
        {
            maxHealth = 200f;
            isDangerous = true;
            base.Start();

            triggerRangeSqr = triggerRange * triggerRange;

            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            triggerCollider = GetComponent<Collider>();
            if (triggerCollider == null)
            {
                var sphereCollider = gameObject.AddComponent<SphereCollider>();
                sphereCollider.isTrigger = true;
                sphereCollider.radius = triggerRange;
                triggerCollider = sphereCollider;
                this.gameObject.layer = 18;
                Plugin.Instance.IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, new Collider[] { triggerCollider });
            }

            ConfigureAudioSource();
            SetRandomIdleVariation();

            StartNamedCoroutine("AmbientSounds", AmbientSoundRoutine());
        }

        private void ConfigureAudioSource()
        {
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.maxDistance = triggerRange * 3f;
            audioSource.volume = 0.8f;
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateIdleAnimation();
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
                var npcs = GNPC.FindTargets();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead || npc == null)
                    continue;

                if (npc is Gonarch)
                    continue;

                if (!(npc is XenTree))
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (isAttacking || Time.time - lastAttackTime < attackCooldown)
                return;

            bool foundTarget = false;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr <= triggerRangeSqr)
                {
                    foundTarget = true;
                    break;
                }
            }

            if (foundTarget && currentState == State.Idle)
            {
                ChangeState(State.Attacking);
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean. its a tree
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void UpdateState()
        { }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            currentState = newState;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    SetRandomIdleVariation();
                    break;

                case State.Attacking:
                    StartNamedCoroutine("Attack", PerformAttack());
                    break;

                case State.Dead:
                    StartNamedCoroutine("Death", DeathSequence());
                    break;
            }
        }

        [Unused]
        private void HandleCurrentState()
        {
            return; // unused for now
            switch (currentState)
            {
                case State.Idle:
                    PlayAnim(ANIM_IDLE);
                    break;

                case State.Attacking:
                    PlayAnim(ANIM_ATTACK);
                    break;

                case State.Dead:
                    PlayAnim(ANIM_DEATH);
                    break;
            }
        }

        private void UpdateIdleAnimation()
        {
            if (currentState == State.Idle && Time.time >= nextIdleVariation)
            {
                SetRandomIdleVariation();
            }
        }

        private void SetRandomIdleVariation()
        {
            if (animator != null)
            {
                animator.speed = UnityEngine.Random.Range(0.7f, 1.4f);
            }
            nextIdleVariation = Time.time + UnityEngine.Random.Range(3f, 8f);
        }

        protected internal override float PossessedAttackInterval => 1.65f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || isAttacking) return false;
            StartCoroutine(PerformAttack());
            return true;
        }

        private IEnumerator PerformAttack()
        {
            isAttacking = true;
            lastAttackTime = Time.time;

            PlaySound(attackMissSounds);
            PlayAnim(ANIM_ATTACK);

            yield return new WaitForSeconds(0.4f);

            ExecuteAttackDamage();

            yield return new WaitForSeconds(1.2f);

            isAttacking = false;
            ChangeState(State.Idle);
            PlayAnim(ANIM_IDLE);
        }

        private void ExecuteAttackDamage()
        {
            bool hitSomething = false;
            Vector3 forward = transform.forward;

            List<Transform> targetsInRange = new List<Transform>();

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr <= triggerRangeSqr)
                {
                    targetsInRange.Add(target);
                }
            }

            foreach (var target in targetsInRange)
            {
                if (target == null)
                    continue;

                DealDamageToTarget(target);
                ApplyKnockback(target, forward);
                hitSomething = true;
            }

            if (isBeingMindControlled)
            {
                foreach (var head in RetroPlayerTargets.RemoteHeads())
                {
                    if ((head.position - transform.position).sqrMagnitude > triggerRangeSqr) continue;
                    RetroPlayerTargets.DamageRemote(head, attackDamage, "Xen Tree", this);
                    hitSomething = true;
                }
            }

            if (hitSomething)
            {
                PlaySound(attackHitSounds);
            }

            if (attackEffect != null)
            {
                attackEffect.Play();
            }
        }

        private void DealDamageToTarget(Transform target)
        {
            if (target.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(attackDamage, "Xen Tree");
            }
            else if (target.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(attackDamage, "Xen Tree");
            }
        }

        private void ApplyKnockback(Transform target, Vector3 direction)
        {
            if (target.root == GorillaTagger.Instance.transform.root)
            {
                Vector3 knockback = direction * attackKnockback;
                knockback.y = attackKnockback * 0.3f;
                GTHealth.Instance.DoLaunch(knockback);
            }
            else if (target.TryGetComponent<Rigidbody>(out var rb))
            {
                Vector3 knockback = direction * attackKnockback;
                knockback.y = attackKnockback * 0.2f;
                rb.AddForce(knockback, ForceMode.Impulse);
            }
        }

        private IEnumerator DeathSequence()
        {
            PlayAnim(ANIM_DEATH);
            PlaySound(attackMissSounds);

            yield return new WaitForSeconds(3f);

            Destroy(gameObject);
        }

        private IEnumerator AmbientSoundRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(8f, 15f));

                if (currentState == State.Idle && UnityEngine.Random.value < 0.3f)
                {
                    PlaySound(ambientSounds);
                }
            }
        }

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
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

        public override void TakeDamage(float damage)
        {
            const string reaction = "xentree-reaction";
            if (!PhysNetworking.RouteDamageToPossession(this, damage, GTHealth.DamageType.Normal, lastAttacker, reaction))
                ApplyDamageAmount(damage, reaction);
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (context != "xentree-reaction") { base.ApplyDamageAmount(amount, context); return; }
            if (currentState == State.Idle && Time.time - lastAttackTime >= attackCooldown)
                ChangeState(State.Attacking);
        }

        protected override void OnTakeDamage(float damage)
        { }

        protected override void OnDie()
        {
            currentState = State.Dead;
            StopNamedCoroutine("AmbientSounds");

            if (triggerCollider != null)
                triggerCollider.enabled = false;
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsNetworkReplica) return;
            if (currentState == State.Idle && Time.time - lastAttackTime >= attackCooldown)
            {
                if (other.transform.root == GorillaTagger.Instance.transform.root)
                {
                    ChangeState(State.Attacking);
                }
                else if (
                    other.GetComponent<GNPC>() != null
                    && !(other.GetComponent<GNPC>() is Gonarch)
                    && !(other.GetComponent<GNPC>() is XenTree)
                )
                {
                    ChangeState(State.Attacking);
                }
            }
        }
    }
}
