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

        public bool doShootLibProjectilesExplodeMe = false;

        public float MaxHealth = 20f;
        public float Health = 20f;

        public float explosionDelay = 3f;

        public bool hasExploded = false;
        public bool dontDestroy = false;

        public Action onExplode;
        public Action frameBeforeDestroy;

        public List<Collider> ignoreColliders = new List<Collider>();
        public static List<Collider> ignoreColliders_Global = new List<Collider>();

        public bool catchOnFire = false;

        public bool isOnFire => FlameManager.IsEntityBurning(gameObject);

        public ExplosionLibrary.ExplosionData explosionData = ExplosionLibrary.Instance.GetExplosionData("Default");

        private void Start()
        {
            Health = MaxHealth;
            if (!manualDetonation)
                Invoke(nameof(TryExplode), explosionDelay);
        }

        public void CatchOnFire()
        {
            FlameManager.IgniteEntity(gameObject, false, true);
        }

        public void TryExplode()
        {
            if (hasExploded) return;
            if (catchOnFire)
            {
                if (Health > 0f)
                {
                    if (!isOnFire && Health <= MaxHealth * 0.6f)
                        CatchOnFire();
                    Health -= Random.Range(4, 15);
                    return;
                }
            }
            Explode();
        }

        public void Explode()
        {
            if (hasExploded) return;
            hasExploded = true;

            frameBeforeDestroy?.Invoke();

            ExplosionLibrary.Instance.Explode(explosionData, transform);

            if (!dontDestroy)
            {
                Destroy(gameObject, 0.1f);
            }

            onExplode?.Invoke();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if(this.gameObject.name == "HelicopterBomb_P(Clone)" || this.gameObject.name == "HelicopterBomb_P (Clone)")
            {
                if(collision.collider.TryGetComponent(out AttackChopper ch))
                {
                    return;
                }
                else if (collision.collider.transform.root.TryGetComponent(out AttackChopper ap))
                {
                    return;
                }
            }
            if(this.gameObject.transform.root.TryGetComponent<Ragdoll>(out Ragdoll rag))
            {
                return;
            }
            if (destructOnTouch && !manualDetonation && !hasExploded)
            {
                if(!doShootLibProjectilesExplodeMe && collision.collider.TryGetComponent(out ShootLibraryProjectile _))
                {
                    return;
                }
                TryExplode();
            }

            // if we're going too fast, instant explosion, no try
            /*if (collision.relativeVelocity.magnitude * collision.rigidbody.mass > 15f)
            {
                Explode();
                return;
            }*/
            // that was a failed experiment, never doing THAT again.
        }
    }
}
