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
    public class SnarkNest : GNPC
    {
        // sitting there / breaking open
        private static AudioClip[] _SNidleSoundsClips;
        internal static AudioClip[] SNidleSounds => _SNidleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("sn_hunt1"),
            GSounds.Get("sn_hunt2"),
            GSounds.Get("sn_hunt3"),
            GSounds.Get("sn_hunt4"),
        };
        // dying / hunting
        private static AudioClip[] _SNdeathSoundClips;
        internal static AudioClip[] SNdeathSound => _SNdeathSoundClips ??= new AudioClip[]
        {
            GSounds.Get("sn_break01"),
            GSounds.Get("sn_break02"),
        };

        public override string NpcClass => "FriendlyButHostile";

        private enum State
        {
            Idle,
            Dead
        }

        private State currentState = State.Idle;

        public int minSnarkSpawn = 4;
        public int maxSnarkSpawn = 8;
        public float spawnForceMin = 5f;
        public float spawnForceMax = 7f;
        public float spawnForceHorizontal = 100f;
        public float explosionDamage = 15f;
        public float explosionRadius = 50f;
        public bool alignToGround = true;
        public float groundAlignDistance = 10f;

        public AudioClip[] idleSounds;
        public AudioClip[] deathSound;

        public static ParticleSystem explosionEffect;

        private AudioSource audioSource;
        private Rigidbody rb;
        private Collider bodyCollider;
        private float lastIdleSoundTime = 0f;
        private readonly float idleSoundInterval = 8f;

        protected override void Start()
        {
            maxHealth = 20f;
            isDangerous = false;
            base.Start();

            InitializeComponents();
            SetRandomIdleSoundTime();

            if (alignToGround)
                AlignToGround();
        }

        private void InitializeComponents()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            bodyCollider = GetComponent<Collider>();

            if (audioSource != null)
            {
                audioSource.spatialBlend = 1f;
                audioSource.minDistance = 2f;
                audioSource.maxDistance = 20f;
                audioSource.rolloffMode = AudioRolloffMode.Linear;
                audioSource.pitch = 0.5f;
            }

            if (rb != null)
            {
                rb.mass = 10f;
                rb.drag = 5f;
                rb.angularDrag = 5f;
                rb.useGravity = true;
                rb.freezeRotation = true;
            }
        }

        private void AlignToGround()
        {
            Vector3 raycastOrigin = transform.position + Vector3.up * 0.5f;

            if (Physics.Raycast(raycastOrigin, Vector3.down, out RaycastHit hit, groundAlignDistance, groundLayer))
            {
                Vector3 groundNormal = hit.normal;
                Quaternion targetRotation = Quaternion.FromToRotation(Vector3.up, groundNormal);
                transform.rotation = targetRotation;

                transform.position = hit.point;
            }
        }

        protected override void Think()
        {
            if (isDead)
                return;

            PlayRandomIdleSounds();
        }

        private void PlayRandomIdleSounds()
        {
            if (Time.time - lastIdleSoundTime > idleSoundInterval && UnityEngine.Random.value < 0.15f)
            {
                PlaySound(idleSounds);
                SetRandomIdleSoundTime();
            }
        }

        private void SetRandomIdleSoundTime()
        {
            lastIdleSoundTime = Time.time;
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnTakeDamage(float damage)
        {
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                currentState = parsedState;
                HandleStateChange();
            }
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            ForceKill();
            return true;
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            PlaySound(deathSound);

            CreateExplosionEffects();
            DealExplosionDamage();

            StartNamedCoroutine("SpawnSnarks", SpawnSnarksCoroutine());

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }
        }

        private void CreateExplosionEffects()
        {
            Vector3 explosionPos = transform.position;

            if (explosionEffect != null)
            {
                ParticleSystem explosion = Instantiate(explosionEffect, explosionPos, Quaternion.identity);
                explosion.Play();
                Destroy(explosion.gameObject, 5f);
            }

            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.Gib,
                explosionPos,
                3f,
                20,
                true
            );
        }

        private void DealExplosionDamage()
        {
            Vector3 explosionPos = transform.position;

            if (GlobalGorillaTransform != null)
            {
                float distanceToPlayer = Vector3.Distance(explosionPos, GlobalGorillaTransform.position);
                if (distanceToPlayer <= explosionRadius)
                {
                    float damageMultiplier = 1f - (distanceToPlayer / explosionRadius);
                    float finalDamage = explosionDamage * damageMultiplier;
                    GTHealth.Instance.Damage(finalDamage, "Snark Nest");
                }
            }

            if (isBeingMindControlled)
            {
                foreach (var head in RetroPlayerTargets.RemoteHeads())
                {
                    float distance = Vector3.Distance(head.position, explosionPos);
                    if (distance >= explosionRadius) continue;
                    RetroPlayerTargets.DamageRemote(head, explosionDamage * (1f - distance / explosionRadius), "Snark Nest", this);
                }
            }

            Collider[] hitColliders = Physics.OverlapSphere(explosionPos, explosionRadius);
            foreach (var hitCollider in hitColliders)
            {
                var npc = hitCollider.GetComponent<GNPC>();
                if (npc != null && npc != this && !npc.IsDead)
                {
                    float distance = Vector3.Distance(explosionPos, hitCollider.transform.position);
                    float damageMultiplier = 1f - (distance / explosionRadius);
                    float finalDamage = explosionDamage * damageMultiplier;
                    npc.TakeDamage(finalDamage, "Snark Nest");
                }
            }
        }

        private IEnumerator SpawnSnarksCoroutine()
        {
            yield return new WaitForSeconds(0.1f);

            int snarkCount = UnityEngine.Random.Range(minSnarkSpawn, maxSnarkSpawn + 1);
            Vector3 spawnPos = transform.position;

            for (int i = 0; i < snarkCount; i++)
            {
                SpawnSnark(spawnPos);
                yield return new WaitForSeconds(0.05f);
            }

            yield return new WaitForSeconds(1f);
            Destroy(gameObject);
        }

        private void SpawnSnark(Vector3 spawnPosition)
        {
            if (Plugin.Instance == null)
                return;

            Snark snarkObj = (Snark)Plugin.Instance.SpawnSnark(spawnPosition, transform.rotation, this.transform);
            if (snarkObj != null)
            {
                Rigidbody snarkRb = snarkObj.GetComponent<Rigidbody>();
                if (snarkRb != null)
                {
                    Vector3 upwardForce = Vector3.up * UnityEngine.Random.Range(spawnForceMin, spawnForceMax);
                    Vector3 horizontalForce = new Vector3(
                        UnityEngine.Random.Range(-spawnForceHorizontal, spawnForceHorizontal),
                        0f,
                        UnityEngine.Random.Range(-spawnForceHorizontal, spawnForceHorizontal)
                    );

                    Vector3 totalForce = upwardForce + horizontalForce;
                    snarkRb.AddForce(totalForce, ForceMode.Impulse);
                }
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        public override void TakeDamage(float damage)
        {
            base.TakeDamage(damage);
        }
    }
}
