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

using Bhaptics.Tact;
using GPhys.Abstracts;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types
{
    public class LaserController : MonoBehaviour
    {
        internal bool AffectsMap = true;
        private BulletConfig config;
        private Transform shooterTransform;
        private System.Action<Transform, float, Vector3> onHit;
        private float damageMultiplier = 1f;
        private List<Transform> ignoredTransforms;
        private LineRenderer lineRenderer;
        private ParticleSystem particleSystem;
        private bool isActive = false;
        public Vector3 origin;
        public Vector3 target;
        private float lastImpactEffectTime = 0f;
        private float impactEffectInterval = 0.1f;
        private float impactEffectDuration = 15f;
        private Coroutine laserRoutine;
        public AudioSource audioSource;
        public AudioClip burnWorldLoop;
        public AudioClip burnFleshLoop;

        public void Initialize(BulletConfig config, Vector3 origin, Vector3 target, Transform shooterTransform,
            System.Action<Transform, float, Vector3> onHit, float damageMultiplier, List<Transform> ignoreTransforms)
        {
            this.config = config;
            this.origin = origin;
            this.target = target;
            this.shooterTransform = shooterTransform;
            this.onHit = onHit;
            this.damageMultiplier = damageMultiplier;
            this.ignoredTransforms = ignoreTransforms ?? new List<Transform>();
            this.impactEffectInterval = config.impactEffectInterval > 0 ? config.impactEffectInterval : 0.1f;
            this.impactEffectDuration = config.impactEffectDuration > 0 ? config.impactEffectDuration : 15f;

            lineRenderer = GetComponent<LineRenderer>();
            if (lineRenderer == null && config.laserPrefab == null)
            {
                lineRenderer = gameObject.AddComponent<LineRenderer>();
                lineRenderer.startWidth = config.laserWidth;
                lineRenderer.endWidth = config.laserWidth;
                lineRenderer.material = new Material(Shader.Find("GUI/Text Shader"));
                lineRenderer.startColor = config.laserColour;
                lineRenderer.endColor = config.laserColour;
            }
            else if (lineRenderer != null)
            {
                lineRenderer.startColor = config.laserColour;
                lineRenderer.endColor = config.laserColour;
                lineRenderer.startWidth = config.laserWidth;
                lineRenderer.endWidth = config.laserWidth;
            }

            burnFleshLoop = PrecacheAsset<AudioClip>("laser_flesh");
            burnWorldLoop = PrecacheAsset<AudioClip>("laser_burn");

            audioSource = new GameObject("LaserAudio").AddComponent<AudioSource>();
            audioSource.transform.SetParent(transform, true);
            audioSource.loop = true;
            audioSource.spatialBlend = 1f;
            audioSource.clip = burnWorldLoop;
            audioSource.maxDistance = 25f;
            audioSource.Play();
            particleSystem = GetComponent<ParticleSystem>();

            Activate();
        }

        public void Activate()
        {
            if (isActive) return;
            isActive = true;
            laserRoutine = StartCoroutine(LaserUpdateRoutine());
        }

        public void Deactivate()
        {
            if (!isActive) return;
            isActive = false;
            if (laserRoutine != null)
                StopCoroutine(laserRoutine);
            if (lineRenderer != null)
                lineRenderer.enabled = false;
            if (particleSystem != null)
                particleSystem.Stop();
            if (audioSource != null)
                audioSource.Stop();
            Destroy(gameObject, 0.1f);
        }

        public void SetTarget(Vector3 newTarget)
        {
            target = newTarget;
        }

        public void SetOrigin(Vector3 newOrigin)
        {
            origin = newOrigin;
        }

        public void SetColor(Color color)
        {
            if (lineRenderer != null)
            {
                lineRenderer.startColor = color;
                lineRenderer.endColor = color;
            }
        }

        public void Update() => UpdateRenderer();
        public void LateUpdate() => UpdateRenderer();
        public void FixedUpdate() => UpdateRenderer();

        public void UpdateRenderer()
        {
            if (isActive)
            {
                if (lineRenderer != null)
                {
                    lineRenderer.enabled = true;
                    lineRenderer.SetPosition(0, origin);
                    lineRenderer.SetPosition(1, hitPoint);
                }
                if (particleSystem != null && !particleSystem.isPlaying)
                {
                    particleSystem.Play();
                }
                transform.localPosition = Vector3.zero;
            }
        }

        Vector3 hitPoint = Vector3.zero;

        private IEnumerator LaserUpdateRoutine()
        {
            while (isActive)
            {
                Vector3 direction = (target - origin).normalized;
                float maxDistance = config.laserMaxDistance > 0 ? config.laserMaxDistance : 100f;
                RaycastHit hit;
                Vector3 endPoint = origin + direction * maxDistance;
                Transform hitTransform = null;
                hitPoint = endPoint;
                Vector3 hitNormal = -direction;

                if (Physics.Raycast(origin, direction, out hit, maxDistance))
                {
                    hitTransform = hit.transform;
                    hitPoint = hit.point;
                    hitNormal = hit.normal;
                    bool didHit = false;

                    if (AffectsMap && hitTransform != null && !ignoredTransforms.Contains(hitTransform) &&
                        hitTransform != shooterTransform && (!shooterTransform || hitTransform.root != shooterTransform.root || ShootLibrary.IsRemotePlayer(hitTransform)))
                    {
                        float damage = config.damage * damageMultiplier;
                        onHit?.Invoke(hitTransform, damage, hitPoint);

                        if (ShootLibrary.IsLocalPlayer(hitTransform))
                        {
                            GTHealth.Instance.Damage(damage, GTHealth.DamageType.Bullet, ShootLibrary.GetShooterName(shooterTransform));
                            BloodSystem.SplashBlood(hitPoint);
                            didHit = true;
                        }
                        else if (hit.collider.GetComponentInParent<GNPC>() is { } npc)
                        {
                            npc.TakeDamage(damage, ShootLibrary.GetShooterName(shooterTransform));
                            didHit = true;
                        }
                        else didHit = Objects.RetroPlayerTargets.DamageHit(hit.collider, damage, GTHealth.DamageType.Bullet,
                            ShootLibrary.GetShooterName(shooterTransform), shooterTransform ? shooterTransform.GetComponentInParent<GNPC>() : null);
                        audioSource.transform.position = hitPoint;
                        if (didHit)
                        {
                            if (audioSource != null && audioSource.clip != burnFleshLoop)
                            {
                                audioSource.clip = burnFleshLoop;
                                audioSource.Play();
                            }
                        }
                        else
                        {
                            if (audioSource != null && audioSource.clip != burnWorldLoop)
                            {
                                audioSource.clip = burnWorldLoop;
                                audioSource.Play();
                            }
                        }

                            if (config.impactEffectPrefab != null && !didHit)
                        {
                            ShootLibrary.Instance.CreateBulletHole(hitPoint, hitNormal, config, didHit);
                            lastImpactEffectTime = Time.time;
                        }
                    }
                }

                yield return new WaitForSeconds(impactEffectInterval);
                yield return null;
            }
        }
    }
}
