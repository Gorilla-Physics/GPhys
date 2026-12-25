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
    public class XenSpore : GNPC
    {
        private static AudioClip[] _AmbientSoundsClips;
        internal static AudioClip[] AmbientSounds => _AmbientSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("xenspore_ambient1"),
            GSounds.Get("xenspore_ambient2"),
        };
        private static AudioClip[] _DamageSoundsClips;
        internal static AudioClip[] DamageSounds => _DamageSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("xenspore_damaged"),
        };
        private static AudioClip[] _ReleaseSoundsClips;
        internal static AudioClip[] ReleaseSounds => _ReleaseSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("xenspore_release"),
        };

        public override string NpcClass => "Xen-DangerousPlayer";

        public enum SporeSize
        {
            Small,
            Medium,
            Large
        }

        private enum State
        {
            Idle,
            Damaged,
            Releasing,
            Dead
        }

        private State currentState = State.Idle;

        public SporeSize sporeSize = SporeSize.Medium;
        public float releaseRadius = 8f;
        public float sporeDamage = 15f;
        public float releaseDelay = 0.1f;
        public float sporeDuration = 11.9f;
        public float idleAnimationVariance = 0.3f;

        public AudioClip[] releaseSounds;
        public AudioClip[] damageSounds;
        public AudioClip[] ambientSounds;

        public ParticleSystem sporeReleaseEffect;
        public GameObject sporeCloudPrefab;

        public Animator animator;
        public AudioSource audioSource;
        public Collider bodyCollider;

        private bool hasReleased = false;
        private float lastSoundTime = -100f;
        private float nextIdleVariation = 0f;
        private float releaseRadius_sqr;

        private const string ANIM_IDLE = "sporeidle";
        private const string ANIM_RELEASE = "sporerelease";
        private const string ANIM_DAMAGED = "sporeflinch";

        public static List<Transform> sharedPotentialTargets = new List<Transform>(16);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;

        protected override void Start()
        {
            ConfigureSporeSize();
            isDangerous = false;
            base.Start();

            releaseRadius_sqr = releaseRadius * releaseRadius;

            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            bodyCollider = GetComponent<Collider>();
            if (bodyCollider == null)
            {
                var sphereCollider = gameObject.AddComponent<SphereCollider>();
                sphereCollider.radius = GetColliderRadius();
                bodyCollider = sphereCollider;
                bodyCollider.isTrigger = true;
            }

            this.gameObject.layer = 18;
            Plugin.Instance.IgnoreObject(bodyCollider);
            Plugin.Instance.IgnoreAllPlayerColliders(GorillaTagger.Instance.gameObject, bodyCollider);

            sporeCloudPrefab = Plugin.Instance.XenSporeCloudPrefab;

            sporeReleaseEffect = GetComponentInChildren<ParticleSystem>();

            ConfigureAudioSource();
            SetRandomIdleVariation();

            StartNamedCoroutine("AmbientSounds", AmbientSoundRoutine());
        }

        private void ConfigureSporeSize()
        {
            switch (sporeSize)
            {
                case SporeSize.Small:
                    maxHealth = 25f;
                    releaseRadius = 6f;
                    sporeDamage = 10f;
                    break;

                case SporeSize.Medium:
                    maxHealth = 50f;
                    releaseRadius = 8f;
                    sporeDamage = 15f;
                    break;

                case SporeSize.Large:
                    maxHealth = 80f;
                    releaseRadius = 12f;
                    sporeDamage = 25f;
                    break;
            }
        }

        private float GetColliderRadius()
        {
            return sporeSize switch
            {
                SporeSize.Small => 1.5f,
                SporeSize.Medium => 2.5f,
                SporeSize.Large => 4f,
                _ => 2.5f
            };
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void ConfigureAudioSource()
        {
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.maxDistance = releaseRadius * 2f;
            audioSource.volume = 0.5f;
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateIdleAnimation();
            CheckForNearbyTargets();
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

            lastGlobalTargetScanTime = Time.time;
        }

        private void CheckForNearbyTargets()
        {
            if (hasReleased || currentState == State.Releasing)
                return;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr <= releaseRadius_sqr * 0.5f)
                {
                    TriggerSporeRelease();
                    break;
                }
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
                animator.speed = UnityEngine.Random.Range(0.7f, 1.3f);
            }
            nextIdleVariation = Time.time + UnityEngine.Random.Range(5f, 12f);
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || hasReleased || currentState == State.Releasing) return false;
            TriggerSporeRelease();
            return true;
        }

        private void TriggerSporeRelease()
        {
            if (hasReleased || currentState == State.Dead)
                return;

            ChangeState(State.Releasing);
        }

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
                    PlayAnim(ANIM_IDLE);
                    break;

                case State.Damaged:
                    PlayAnim(ANIM_DAMAGED);
                    PlaySound(damageSounds);
                    StartNamedCoroutine("DamageRecover", DamageRecovery());
                    break;

                case State.Releasing:
                    StartNamedCoroutine("SporeRelease", SporeReleaseSequence());
                    break;

                case State.Dead:
                    StartNamedCoroutine("Death", DeathSequence());
                    break;
            }
        }

        private IEnumerator DamageRecovery()
        {
            yield return new WaitForSeconds(0.8f);

            if (currentState == State.Damaged)
            {
                ChangeState(State.Idle);
            }
        }

        private IEnumerator SporeReleaseSequence()
        {
            hasReleased = true;
            PlayAnim(ANIM_RELEASE);
            PlaySound(releaseSounds);

            yield return new WaitForSeconds(releaseDelay);

            ReleaseSporeCloud();

            yield return new WaitForSeconds(1f);

            ChangeState(State.Idle);

            Invoke(nameof(ResetSpore), sporeDuration + 15f);
        }

        public void ResetSpore()
        {
            hasReleased = false;
            isDead = false;
            currentHealth = maxHealth;
            ChangeState(State.Idle);
            if (bodyCollider != null)
                bodyCollider.enabled = true;
            if (audioSource != null)
                audioSource.enabled = true;
        }

        private void ReleaseSporeCloud()
        {
            if (sporeReleaseEffect != null)
            {
                sporeReleaseEffect.Play();
            }

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr <= releaseRadius_sqr)
                {
                    DealDamageToTarget(target);
                }
            }

            if (isBeingMindControlled)
            {
                foreach (var head in RetroPlayerTargets.RemoteHeads())
                {
                    if ((head.position - transform.position).sqrMagnitude > releaseRadius_sqr) continue;
                    RetroPlayerTargets.DamageRemote(head, sporeDamage, "Xen Spore", this);
                }
            }

            if (sporeCloudPrefab != null)
            {
                GameObject cloud = Instantiate(sporeCloudPrefab, sporeReleaseEffect.gameObject.transform.position, Quaternion.identity);
                Destroy(cloud, sporeDuration);
            }

            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Spore,
                transform.position, releaseRadius, 15f, true);
        }

        private void DealDamageToTarget(Transform target)
        {
            if (target.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(sporeDamage, "Xen Spore");
            }
            else if (target.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(sporeDamage * 0.5f, "Xen Spore");
            }
        }

        private IEnumerator DeathSequence()
        {
            PlaySound(damageSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (!hasReleased)
            {
                yield return new WaitForSeconds(0.2f);
                ReleaseSporeCloud();
            }

            yield return new WaitForSeconds(2f);

            if (audioSource != null)
                audioSource.enabled = false;
        }

        private IEnumerator AmbientSoundRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(15f, 30f));

                if (currentState == State.Idle && UnityEngine.Random.value < 0.15f)
                {
                    PlaySound(ambientSounds);
                }
            }
        }

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                animator.CrossFade(animName, 0.3f);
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
            if (currentState != State.Damaged && !hasReleased)
            {
                ChangeState(State.Damaged);

                if (UnityEngine.Random.value < 0.4f)
                {
                    TriggerSporeRelease();
                }
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            StopNamedCoroutine("AmbientSounds");
            StopNamedCoroutine("SporeRelease");
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.transform.root == GorillaTagger.Instance.transform.root)
            {
                if (!hasReleased && UnityEngine.Random.value < 0.3f)
                {
                    TriggerSporeRelease();
                }
            }
        }
    }
}
