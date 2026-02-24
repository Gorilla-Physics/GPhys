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

using GPhys.Abstracts;
using GPhys.Types.Achievements;
using GPhys.Types.Objects.FlyingNPCs;
using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class ExplosiveObject : MonoBehaviour
    {
        public AudioSource source;
        public ParticleSystem effect;
        public bool manualDetonation = false;
        public bool destructOnTouch = false;
        public float explosionForce = 19000f;
        public float explosionRadius = 12f;
        public float explosionDelay = 3f;

        public bool hasExploded = false;
        public bool dontDestroy = false;

        public Action onExplode;
        public Action frameBeforeDestroy;

        public List<Collider> ignoreColliders = new List<Collider>();
        public static List<Collider> ignoreColliders_Global = new List<Collider>();

        public bool damagePlayer = false;
        public bool isLethal = true; // if true, will gib most GNPCs on explosion
        public float damageAmount = 30f; // amount of damage to deal to player or npc if damagePlayer is true

        private void Start()
        {
            if (!manualDetonation)
                Invoke(nameof(TryExplode), explosionDelay);
        }

        public void TryExplode()
        {
            if (hasExploded) return;
            Explode();
        }

        public void Explode()
        {
            if (hasExploded) return;
            hasExploded = true;

            frameBeforeDestroy?.Invoke();

            var chain = new List<ExplosiveObject>();
            Vector3 pos = transform.position;

            Collider[] hits = Physics.OverlapSphere(pos, explosionRadius * 0.6f);
            foreach (var hit in hits)
            {
                Rigidbody otherRb = hit.attachedRigidbody;
                if (otherRb != null && !ignoreColliders.Contains(hit) && !ignoreColliders_Global.Contains(hit))
                {
                    if (!ModdingLockedMeasures.isInModdedLobby)
                    {
                        if (otherRb.transform.root == GorillaTagger.Instance.transform.root)
                        {
                            continue;
                        }
                    }
                    if (otherRb.transform.root.GetComponent<GNPC>() == null && otherRb.GetComponent<GNPC>() == null) // don't push NPCs
                    {
                        otherRb.AddExplosionForce(explosionForce, pos, explosionRadius);
                    }
                }

                if (isLethal)
                {
                    if (hit.TryGetComponent(out GNPC npc))
                    {
                        if (npc.maxHealth > 120 || npc.IsCombine || npc.isMachineryOrPowerful)
                        {
                            if (npc.GetType() == typeof(Apache))
                            {
                                // let the apache live for now
                                continue;
                            }
                            npc.TakeDamage(120);
                        }
                        else
                        {
                            if(npc.GetType() == typeof(Scientist))
                            {
                                AchievementsManager.Instance.AddProgress("ach_troublemaker", 1);
                            }
                            BloodSystem.SplashBlood(npc.transform.position, 1f);
                            GibSystem.SpawnGibExplosion("GorillaGib", npc.transform.position, Random.Range(3, 4), 15, 10);
                            GameObject.Destroy(npc.gameObject, 0.001f);
                        }
                    }
                }
                else
                {
                    if (hit.TryGetComponent(out GNPC npc))
                    {
                        npc.TakeDamage(damageAmount);
                    }
                    if (hit.transform.root == GorillaTagger.Instance.transform.root)
                    {
                        if (damagePlayer)
                        {
                            GTHealth.Instance.Damage(damageAmount, GTHealth.DamageType.Slash);
                        }
                    }
                }

                if (hit.TryGetComponent(out ExplosiveObject eo) && !eo.hasExploded)
                    chain.Add(eo);
            }

            if (Vector3.Distance(GTPlayer.Instance.transform.position, pos) < explosionRadius)
            {
                VibrationManager.ExplosionVibration(this.transform.position, explosionForce);
                GlobalEffects.AudioEffects.Instance.PlayEffect(GlobalEffects.AudioEffects.EffectType.EarRing);
            }

            foreach (var eo in chain)
                eo.TryExplode();

            if (Vector3.Distance(GTPlayer.Instance.transform.position, pos) < explosionRadius)
            {
                if (ModdingLockedMeasures.isInModdedLobby)
                {
                    GorillaTagger.Instance.rigidbody.AddExplosionForce(explosionForce * 15, pos, explosionRadius);
                }
                EZBHaptic.GPhysHaptics.PlayEnvironmentalHaptic("explosion_shockwave");
            }

            if (source == null || Plugin.Instance.boomSFX == null)
            {
                Debug.LogError("ExplosiveObject: AudioSource or boomSFX is not assigned.");
            }
            else
            {
                source.clip = Plugin.Instance.boomSFX;
                source.Play();
            }

            if (effect == null)
            {
                Debug.LogError("ExplosiveObject: Particle effect is not assigned.");
            }
            else
            {
                effect.transform.SetParent(null, worldPositionStays: true);
                effect.Play();
            }

            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Explosion, pos, 13f, 900f, true);
            VRGUI.Instance.ShowCaptionsText("Explosion", Color.white, Plugin.Instance.boomSFX.length + 0.02f);

            if (!dontDestroy)
            {
                Destroy(gameObject, 0.1f);
            }

            onExplode?.Invoke();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (destructOnTouch && !manualDetonation && !hasExploded)
            {
                TryExplode();
            }
        }
    }
}
