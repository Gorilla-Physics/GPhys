// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using GPhys.Types.Audial;
using System;
using UnityEngine;
using static GPhys.Types.ImpactSoundManager;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class CombineBall : MonoBehaviour
    {
        public string explosionType = "combineball";
        public float radius = 1.0f;
        public float mass = 0.5f;
        public float lifetime = 4.0f;
        public int maxBounces = 8;
        public float minBounceInterval = 0.25f;
        public float speed = 8f;

        public Rigidbody rb;
        private int bounceCount = 0;
        private float lastBounceTime = -1f;
        private float spawnTime;
        private bool exploded = false;

        private float lastSwooshTime = -10f;
        private const float swooshCooldown = 2.0f;

        public AudioClip[] slip;
        public AudioClip[] hit;
        public AudioClip[] kill;

        public Material murderMaterial;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.useGravity = false;
            rb.mass = mass;
            rb.linearDamping = 0.1f;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            gameObject.AddComponent<Billboard>();
        }

        void OnEnable()
        {
            spawnTime = Time.time;
            bounceCount = 0;
            lastBounceTime = -1f;
            exploded = false;
            lastSwooshTime = -10f;
        }

        void Start()
        {
            if (rb.velocity.magnitude < 0.1f)
                rb.velocity = transform.forward * speed;
        }

        void Update()
        {
            // Lifetime check
            if (!exploded && Time.time - spawnTime > lifetime)
            {
                Explode();
            }

            // Swoosh sound logic (like ShootLibraryProjectile, but with a timer)
            if (Time.time - lastSwooshTime > swooshCooldown)
            {
                var player = GTPlayer.Instance;
                if (player != null && player.headCollider != null)
                {
                    Vector3 playerPos = player.headCollider.transform.position;
                    if (playerPos.isCloseTo(transform.position, 2.6f))
                    {
                        float closenessToLeft = Vector3.Dot((transform.position - playerPos).normalized, -player.headCollider.transform.right);
                        float closenessToRight = Vector3.Dot((transform.position - playerPos).normalized, player.headCollider.transform.right);
                        float pan = Mathf.Clamp(closenessToRight - closenessToLeft, -1f, 1f);

                        if (Mathf.Abs(pan) >= 0.3f)
                        {
                            AudioClip clip = slip[Random.Range(0, slip.Length)];
                            if (clip != null)
                            {
                                AudioSource temp = new GameObject("TempAudio").AddComponent<AudioSource>();
                                temp.gameObject.transform.position = transform.position;
                                temp.clip = clip;
                                temp.spatialBlend = 1f;
                                temp.maxDistance = 0.7f;
                                temp.panStereo = pan;
                                temp.gameObject.AddComponent<AudioEffectPanControl>().PanAmount = pan;
                                temp.volume = Mathf.Clamp01(1f - Vector3.Distance(playerPos, transform.position) / 2.6f);
                                temp.Play();
                                Destroy(temp.gameObject, clip.length + 0.2f);
                                lastSwooshTime = Time.time;
                                Debug.Log($"Played whoosh sound for CombineBall at {transform.position}");
                            }
                        }
                    }
                }
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            if (exploded) return;

            if (collision.collider.transform.root == GTPlayer.Instance.transform)
            {
                // Hit the player, so we explode and play the kill sound
                var killSound = hit[Random.Range(0, hit.Length)];
                if (killSound != null)
                {
                    ComponentExtensions.PlayClipAtPoint(killSound, collision.contacts[0].point);
                }
                GTHealth.Instance.Damage(9999, GTHealth.DamageType.EnergyBeam);
                return;
            }

            if (collision.collider.transform.root.gameObject.GetComponent<GNPC>() != null)
            {
                GNPC npc = collision.collider.transform.root.gameObject.GetComponent<GNPC>();
                if (npc != null && !npc.IsDead)
                {
                    if(npc.maxHealth > 250)
                    {
                        // don't kill, just explode
                        Explode();
                        return;
                    }

                    // Play kill sound
                    var killSound = kill[Random.Range(0, kill.Length)];
                    if (killSound != null)
                    {
                        ComponentExtensions.PlayClipAtPoint(killSound, collision.contacts[0].point);
                    }

                    Vector3 ballVelocity = rb.velocity;

                    npc.CustomRagdollManag += (ragdollObj) =>
                    {
                        GameObject ragdoll = (GameObject)ragdollObj;

                        Rigidbody[] rbs = ragdoll.GetComponentsInChildren<Rigidbody>();
                        for (int i = 0; i < rbs.Length; i++)
                        {
                            Rigidbody bone = rbs[i];
                            bone.useGravity = false;
                            bone.velocity = ballVelocity * 0.5f + Vector3.up * 5f;
                        }

                        FizzleManager.Instance.FizzleObject(ragdoll, 1.5f);
                    };

                    npc.TakeDamage(9999f);
                }
                return;
            }

            if (Time.time - lastBounceTime < minBounceInterval)
                return;

            lastBounceTime = Time.time;
            bounceCount++;

            // Play impact sound (but not on explosion)
            var col = collision.collider;
            if (col != null)
            {
                var surfaceType = ImpactSoundManager.Instance.GTagSurfaceTypeToGPhysSurfaceType(
                    col.GetSurfaceOverrideIndex()
                );
                var sound = ImpactSoundManager.Instance.GetRandomSound(surfaceType, ImpactType.ImpactBullet);
                if (sound != null)
                {
                    ComponentExtensions.PlayClipAtPoint(sound, collision.contacts[0].point);
                }
            }

            // play random sound
            hit.PlayClipsAtPoint(collision.contacts[0].point, 25f);

            if (bounceCount >= maxBounces)
            {
                Invoke(nameof(Explode), 0.5f);
            }
            else
            {
                Vector3 reflected = Vector3.Reflect(rb.velocity.normalized, collision.contacts[0].normal);
                rb.velocity = reflected * speed;
            }
        }

        public void Explode()
        {
            if (exploded) return;
            exploded = true;

            var lib = GPhys.Types.ExplosionLibrary.Instance;
            if (lib != null)
            {
                lib.Explode(explosionType, transform.position);
            }

            Destroy(gameObject, 0.1f);
        }

        public void Launch(Vector3 direction, float launchSpeed)
        {
            rb.velocity = direction.normalized * launchSpeed;
            speed = launchSpeed;
            spawnTime = Time.time;
        }
    }
}
