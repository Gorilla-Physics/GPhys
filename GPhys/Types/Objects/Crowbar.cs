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

using BoingKit;
using GorillaLocomotion;
using GPhys.Abstracts;
using UnityEngine;
using static GPhys.Types.ImpactSoundManager;
using Collision = UnityEngine.Collision;

namespace GPhys.Types.Objects
{
    public class Crowbar : MonoBehaviour
    {
        public float damage = 50f;
        public float swingCooldown = 0.3f;
        public float hitRange = 1.5f;
        public float minSwingVelocity = 3f;
        public LayerMask hitLayers = -1;

        public AudioSource audioSource;
        public AudioClip[] swingSounds;
        public AudioClip[] hitSounds;
        public AudioClip[] hitMetalSounds;

        public ParticleSystem sparkEffect;
        public GameObject impactPrefab;

        private GPhysHoldable devHoldable;
        private Rigidbody rb;
        private bool canSwing = true;
        private float lastSwingTime = 0f;
        private Vector3 lastPosition;
        private Vector3 velocity;
        private bool hasSwung = false;

        private const float VELOCITY_CHECK_THRESHOLD = 0.4f;
        private const float IMPACT_OFFSET = 0.01f;

        public bool wasInHandBefore = false;

        public VelocityTracker VelocityTracker { get; private set; }

        private void Start()
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            devHoldable = GetComponent<GPhysHoldable>();
            rb = GetComponent<Rigidbody>();
            VelocityTracker = gameObject.AddComponent<VelocityTracker>();
            lastPosition = transform.position;

            this.GetComponentsInChildren<Collider>().ForEach(collider =>
            {
                Plugin.Instance.IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, collider);
                collider.gameObject.layer = 18;
                collider.gameObject.AddComponent<CrowbarCollective>().crowbar = this;
            });
            this.gameObject.AddComponent<CrowbarCollective>().crowbar = this;
        }

        private void Update()
        {
            bool inHand = devHoldable.InHand;

            if(inHand && !wasInHandBefore)
            {
                Achievements.AchievementsManager.Instance.UnlockAchievement("ach_resonance_breaker");
                wasInHandBefore = true;
            }

            if (inHand)
            {
                rb.isKinematic = true;
                velocity = VelocityTracker.LinearVelocity;

                if (velocity.magnitude > minSwingVelocity && canSwing && !hasSwung)
                {
                    PerformSwing();
                    hasSwung = true;
                }
                else if (velocity.magnitude < VELOCITY_CHECK_THRESHOLD)
                {
                    hasSwung = false;
                }

                if (!canSwing && Time.time - lastSwingTime >= swingCooldown)
                {
                    canSwing = true;
                }
            }
            else
            {
                rb.isKinematic = false;
                hasSwung = false;
            }
        }

        private void PerformSwing()
        {
            canSwing = false;
            lastSwingTime = Time.time;
            PlayRandomSound(swingSounds);
        }

        public void ProcessHit(RaycastHit hit)
        {
            GameObject hitObject = hit.collider.gameObject;
            Vector3 contactPoint = hit.point;
            Vector3 contactNormal = hit.normal;

            ImpactType impactType = rb.velocity.magnitude > 2f ? ImpactType.ImpactHard : ImpactType.ImpactSoft;

            RaycastHit hit2;
            Vector3 directionToCenter = (rb.worldCenterOfMass - contactPoint).normalized;
            if (Physics.Raycast(contactPoint + directionToCenter * 0.01f, -directionToCenter, out hit2, 0.02f))
            {
                hit2.PlayImpactSound(impactType);
            }

            // Damage NPCs or enemies
            if (hitObject.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(damage);
                PlayRandomSound(hitSounds);
                CreateImpactEffect(contactPoint, contactNormal);
                BloodSystem.SplashBlood(contactPoint);
                return;
            }

            if (hitObject.TryGetComponent<Headcrab>(out var headcrab))
            {
                headcrab.TakeDamage(damage);
                PlayRandomSound(hitSounds);
                CreateImpactEffect(contactPoint, contactNormal);
                return;
            }

            if (hitObject.TryGetComponent<Houndeye>(out var houndeye))
            {
                houndeye.TakeDamage(damage);
                PlayRandomSound(hitSounds);
                CreateImpactEffect(contactPoint, contactNormal);
                return;
            }

            if (hitObject.TryGetComponent<ClassicBarnacle>(out var barnacle))
            {
                barnacle.TakeDamage(damage);
                PlayRandomSound(hitSounds);
                CreateImpactEffect(contactPoint, contactNormal);
                return;
            }

            if (hitObject.TryGetComponent<ExplosiveObject>(out var explosive))
            {
                explosive.Explode();
                PlayRandomSound(hitMetalSounds);
                CreateSparkEffect(contactPoint, contactNormal);
                return;
            }

            // Generic surface hit
            if (IsMetalSurface(hit.collider))
            {
                PlayRandomSound(hitMetalSounds);
                CreateSparkEffect(contactPoint, contactNormal);
            }
            else
            {
                PlayRandomSound(hitSounds);
                CreateImpactEffect(contactPoint, contactNormal);
            }
        }

        private void ProcessHit(Collision collision)
        {
            GameObject hitObject = collision.gameObject;
            ContactPoint contact = collision.contacts[0];
            Vector3 contactPoint = contact.point;
            Vector3 contactNormal = contact.normal;

            ImpactType impactType = rb.velocity.magnitude > 2f ? ImpactType.ImpactHard : ImpactType.ImpactSoft;

            RaycastHit hit;
            Vector3 directionToCenter = (rb.worldCenterOfMass - contactPoint).normalized;
            if (Physics.Raycast(contactPoint + directionToCenter * 0.01f, -directionToCenter, out hit, 0.02f))
            {
                hit.PlayImpactSound(impactType);
            }

            // Damage NPCs or enemies
            if (hitObject.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(damage);
                PlayRandomSound(hitSounds);
                CreateImpactEffect(contactPoint, contactNormal);
                BloodSystem.SplashBlood(contactPoint);
                return;
            }

            if (hitObject.TryGetComponent<Headcrab>(out var headcrab))
            {
                headcrab.TakeDamage(damage);
                PlayRandomSound(hitSounds);
                CreateImpactEffect(contactPoint, contactNormal);
                return;
            }

            if (hitObject.TryGetComponent<Houndeye>(out var houndeye))
            {
                houndeye.TakeDamage(damage);
                PlayRandomSound(hitSounds);
                CreateImpactEffect(contactPoint, contactNormal);
                return;
            }

            if (hitObject.TryGetComponent<ClassicBarnacle>(out var barnacle))
            {
                barnacle.TakeDamage(damage);
                PlayRandomSound(hitSounds);
                CreateImpactEffect(contactPoint, contactNormal);
                return;
            }

            if (hitObject.TryGetComponent<ExplosiveObject>(out var explosive))
            {
                explosive.Explode();
                PlayRandomSound(hitMetalSounds);
                CreateSparkEffect(contactPoint, contactNormal);
                return;
            }

            // Generic surface hit
            if (IsMetalSurface(collision.collider))
            {
                PlayRandomSound(hitMetalSounds);
                CreateSparkEffect(contactPoint, contactNormal);
            }
            else
            {
                PlayRandomSound(hitSounds);
                CreateImpactEffect(contactPoint, contactNormal);
            }
        }

        private bool IsMetalSurface(Collider collider)
        {
            var surface = collider.GetComponent<GorillaSurfaceOverride>();
            return surface != null && surface.overrideIndex == 18;
        }

        private void CreateImpactEffect(Vector3 point, Vector3 normal)
        {
            if (impactPrefab != null)
            {
                Vector3 position = point + normal * IMPACT_OFFSET;
                Quaternion rotation = Quaternion.LookRotation(normal);
                GameObject impact = Instantiate(impactPrefab, position, rotation);
                Destroy(impact, 2f);
            }
        }

        private void CreateSparkEffect(Vector3 point, Vector3 normal)
        {
            if (sparkEffect != null)
            {
                sparkEffect.transform.position = point;
                sparkEffect.transform.rotation = Quaternion.LookRotation(normal);
                sparkEffect.Play();
            }
        }

        private void PlayRandomSound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip);
            }
        }

        public void OnCollisionEnter(Collision collision)
        {
            if (!hasSwung) return;

            ProcessHit(collision);
        }

        public bool CanSwing() => canSwing;

        public float GetSwingCooldown() => swingCooldown;
    }

    public class CrowbarCollective : MonoBehaviour
    {
        public Crowbar crowbar;
        public float lastPlayTime = 0f;

        public void Update()
        {
            if (Time.time - lastPlayTime < 0.3)
                return;

            // do a cube cast in the size and offset of this gameobject's box collider
            if (crowbar.CanSwing())
            {
                lastPlayTime = Time.time;
                BoxCollider boxCollider = GetComponent<BoxCollider>();
                if (boxCollider != null)
                {
                    Vector3 halfExtents = boxCollider.size * 0.5f;
                    Vector3 center = boxCollider.transform.TransformPoint(boxCollider.center);
                    Quaternion orientation = boxCollider.transform.rotation;
                    RaycastHit[] hits = Physics.BoxCastAll(center, halfExtents, crowbar.VelocityTracker.LinearVelocity.normalized, orientation, crowbar.VelocityTracker.LinearVelocity.magnitude * Time.deltaTime, crowbar.hitLayers);
                    foreach (var hit in hits)
                    {
                        if (hit.collider.gameObject != this.gameObject)
                        {
                            crowbar.ProcessHit(hit);
                        }
                    }
                }
            }
        }

        public void OnCollisionEnter(Collision collision)
        {
            crowbar.OnCollisionEnter(collision);
        }
    }
}
