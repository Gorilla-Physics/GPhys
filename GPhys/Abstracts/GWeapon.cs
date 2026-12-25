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

using GPhys.Types.Objects.RaceX.StandFamily;
using GPhys.Types.Objects;
using GPhys.Types;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Abstracts
{
    public abstract class GWeapon : MonoBehaviour
    {
        public Transform shootPoint;
        public ParticleSystem shootEffect;
        public float maxRange = 100f;
        public float damage = 25f;
        public float fireCooldown = 0.1f;
        public int maxAmmo = 30;
        public float reloadTime = 1.2f;

        public AudioSource audioSource;
        public AudioClip[] shootSounds;
        public AudioClip[] reloadSounds;
        public AudioClip[] emptyClickSounds;

        public GameObject bulletHolePrefab;
        public float bulletHoleLifetime = 10f;
        public GameObject bulletHoleBloodPrefab;

        public LineRenderer[] debugLines;
        public bool enableDebugLines = false;

        protected int currentAmmo;
        protected bool canShoot = true;
        protected bool isReloading = false;
        protected float lastShotTime = 0f;
        protected bool hasPlayedTriggerSound = false;

        public GPhysHoldable devHoldable;

        protected LineRenderer[] debugRenderes;

        public abstract int GetCurrentAmmo();
        public abstract int GetMaxAmmo();
        public abstract bool IsReloading();
        public abstract void Shoot(bool leftHand);
        public abstract void StartReload();
        public abstract void DoRecoil(Transform hand);

        internal float LastShotTime => lastShotTime;

        internal virtual bool AddMapAmmo(int rounds)
        {
            if (rounds <= 0 || currentAmmo >= maxAmmo) return false;
            currentAmmo = Mathf.Min(currentAmmo + rounds, maxAmmo);
            return true;
        }

        internal virtual void PlayNetworkShotEffects()
        {
            shootEffect?.Play();
            if (audioSource != null && shootSounds != null && shootSounds.Length > 0)
                audioSource.PlayOneShot(shootSounds[UnityEngine.Random.Range(0, shootSounds.Length)]);
        }

        public virtual void ProcessHit(RaycastHit hit)
        {
            GameObject hitObject = hit.collider.gameObject;
            if (hitObject.TryGetComponent<Rigidbody>(out var rb))
            {
                if (hitObject.transform.root.TryGetComponent<Ragdoll>(out var rag))
                {
                    Vector3 forceDirection = hit.point - shootPoint.position;
                    rb.AddForceAtPosition(forceDirection.normalized * damage * 0.4f, hit.point, ForceMode.Impulse);
                }
            }

            hit.PlayImpactSound(ImpactSoundManager.ImpactType.ImpactBullet);

            if (hitObject.GetComponentInParent<BaseZombie>() is BaseZombie zombie)
            {
                zombie.OnBleedEffect(hit.point);
                zombie.TakeDamage(damage, GTHealth.DamageType.Bullet, hit.point, hit.normal);
                CreateBulletHole(hit, true);
                return;
            }

            if (hitObject.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(damage);
                Log.Info($"Hit NPC {npc.name} for {damage} damage");
                CreateBulletHole(hit, true);
                BloodSystem.SplashBlood(hit.point);
                return;
            }

            if (hitObject.TryGetComponent<ExplosiveObject>(out var explosive))
            {
                explosive.TryExplode();
                Log.Info("Hit Explosive Object");
                return;
            }

            Collider[] nearby = Physics.OverlapSphere(hit.point, 8f);
            for (int i = 0; i < nearby.Length; i++)
            {
                if (!nearby[i].TryGetComponent<GNPC>(out var npc2)) continue;
                if (npc2.GetType() == typeof(ClassicGeneworm)) continue;

                Log.Info($"Performing mesh hit test on NPC {npc2.name}");

                SkinnedMeshRenderer[] meshes = npc2.GetComponentsInChildren<SkinnedMeshRenderer>();

                if (npc2 is BaseZombie nearbyZombie)
                {
                    var shot = new Ray(shootPoint.position, shootPoint.forward);
                    if (!ZombieHitTest.ClosestHit(meshes, shot, hit.distance, out var point)) continue;
                    nearbyZombie.OnBleedEffect(point);
                    nearbyZombie.TakeDamage(damage, GTHealth.DamageType.Bullet, point, -shot.direction);
                    return;
                }

                for (int m = 0; m < meshes.Length; m++)
                {
                    Bounds worldBounds = meshes[m].bounds;
                    if (enableDebugLines)
                    {
                        if (debugRenderes == null || debugRenderes.Length == 0)
                        {
                            GameObject lineObj = new GameObject("DebugLineRenderer");
                            var lineRenderer = lineObj.AddComponent<LineRenderer>();
                            lineRenderer.loop = true;
                            lineRenderer.widthMultiplier = 0.02f;
                            lineRenderer.material = new Material(Shader.Find("GUI/Text Shader"));
                            debugRenderes = new LineRenderer[] { lineRenderer };
                        }

                        if (debugRenderes != null && debugRenderes.Length > 0)
                        {
                            var lineRenderer = debugRenderes[0];

                            Vector3 min = worldBounds.min;
                            Vector3 max = worldBounds.max;

                            Vector3[] corners = new Vector3[8]
                            {
                                    new Vector3(min.x, min.y, min.z),
                                    new Vector3(max.x, min.y, min.z),
                                    new Vector3(max.x, max.y, min.z),
                                    new Vector3(min.x, max.y, min.z),
                                    new Vector3(min.x, min.y, max.z),
                                    new Vector3(max.x, min.y, max.z),
                                    new Vector3(max.x, max.y, max.z),
                                    new Vector3(min.x, max.y, max.z)
                            };

                            Vector3[] linePositions = new Vector3[]
                            {
                                    corners[0], corners[1],
                                    corners[1], corners[2],
                                    corners[2], corners[3],
                                    corners[3], corners[0],

                                    corners[4], corners[5],
                                    corners[5], corners[6],
                                    corners[6], corners[7],
                                    corners[7], corners[4],

                                    corners[0], corners[4],
                                    corners[1], corners[5],
                                    corners[2], corners[6],
                                    corners[3], corners[7]
                            };

                            lineRenderer.positionCount = linePositions.Length;
                            lineRenderer.SetPositions(linePositions);
                            lineRenderer.startColor = Color.red;
                            lineRenderer.endColor = Color.red;
                            lineRenderer.enabled = true;

                            Invoke(nameof(DisableDebugLine), 2f);
                        }
                    }
                    bool hitConfirmed = false;
                    Ray ray = new Ray(shootPoint.position, shootPoint.forward);

                    if (worldBounds.IntersectRay(ray, out float distanceToBounds))
                    {
                        if (distanceToBounds <= hit.distance)
                        {
                            hitConfirmed = true;
                            Log.Info($"Confirmed hit on NPC {npc2.name} via raycast-world bounds intersection");
                            npc2.TakeDamage(damage);
                            BloodSystem.SplashBlood(ray.GetPoint(distanceToBounds));
                            CreateBulletHole(hit, true);
                        }
                    }

                    if (!hitConfirmed)
                    {
                        Log.Info($"Hit on NPC {npc2.name} ignored, raycast outside world bounds");
                    }
                }
            }

            if (hitObject.TryGetComponent<ClassicGeneworm.GenewormEye>(out ClassicGeneworm.GenewormEye eye))
            {
                eye.TakeDamage(damage);
                Log.Info($"Hit Geneworm Eye for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }
            if (hitObject.TryGetComponent<ClassicGeneworm.GenewormOrb>(out ClassicGeneworm.GenewormOrb orbit))
            {
                orbit.TakeDamage(damage);
                Log.Info($"Hit Geneworm Orbit for {damage} damage");
                CreateBulletHole(hit, true);
                return;
            }
            if (hitObject.TryGetComponent<ClassicGeneworm>(out ClassicGeneworm geneworm))
            {
                return;
            }
            CreateBulletHole(hit);
        }

        protected void DisableDebugLine()
        {
            if (debugRenderes != null)
            {
                foreach (var lineRenderer in debugRenderes)
                {
                    lineRenderer.enabled = false;
                }
            }
        }

        protected void CreateBulletHole(RaycastHit hit, bool isBlood = false) =>
            DecalSystem.CreateImpact(hit.collider, hit.point, hit.normal,
                isBlood ? bulletHoleBloodPrefab : bulletHolePrefab, isBlood, bulletHoleLifetime);
    }
}
