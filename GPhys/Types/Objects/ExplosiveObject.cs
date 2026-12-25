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
using GPhys.PhysNetwork;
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
        public GNPC ownerNpc;
        public bool manualDetonation = false;
        public bool destructOnTouch = false;

        public bool doShootLibProjectilesExplodeMe = false;

        public float MaxHealth = 20f;
        public float Health = 20f;

        public float explosionDelay = 3f;

        internal bool Authoritative = true;
        internal bool WaitForNetworkDetonation;
        internal Action<Vector3> PublishDetonation;

        internal bool OwnsDetonation
        {
            get
            {
                if (!Authoritative) return false;
                var owner = GetComponentInParent<NetworkedObject>();
                return !owner || owner.isMine;
            }
        }

        public bool hasExploded = false;
        public bool dontDestroy = false;

        public Action onExplode;
        public Action frameBeforeDestroy;

        public List<Collider> ignoreColliders = new List<Collider>();
        public static List<Collider> ignoreColliders_Global = new List<Collider>();

        public bool catchOnFire = false;

        public bool isOnFire => FlameManager.IsEntityBurning(gameObject);

        public ExplosionLibrary.ExplosionData explosionData = OwnExplosion();

        // everybody edits theirs, so nobody gets handed the shared one.
        private static ExplosionLibrary.ExplosionData OwnExplosion()
        {
            var shared = ExplosionLibrary.Instance.GetExplosionData("Default");
            return shared?.WithDamage(shared.DamageAmount);
        }

        private void Start()
        {
            Health = MaxHealth;
            if (!manualDetonation && !WaitForNetworkDetonation && (OwnsDetonation || !Authoritative))
                Invoke(nameof(FuseElapsed), explosionDelay);
        }

        private void FuseElapsed()
        {
            if (OwnsDetonation || !Authoritative) TryExplode();
        }

        public void CatchOnFire()
        {
            if (hasExploded || !Authoritative) return;
            if (OwnsDetonation) FlameManager.IgniteEntity(gameObject, false, true);
            else PhysNetworking.RequestExplosiveDamage(this, "ignite");
        }

        public void TryExplode()
        {
            if (hasExploded || WaitForNetworkDetonation) return;
            if (Authoritative && !OwnsDetonation)
            {
                PhysNetworking.RequestExplosiveDamage(this, "impact");
                return;
            }
            if (Authoritative && catchOnFire)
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
            if (hasExploded || WaitForNetworkDetonation) return;
            if (Authoritative && !OwnsDetonation)
            {
                PhysNetworking.RequestExplosiveDamage(this, "impact");
                return;
            }
            DetonateAt(transform.position);
        }

        internal void DetonateAt(Vector3 position)
        {
            if (hasExploded) return;
            hasExploded = true;
            bool owner = OwnsDetonation;
            if (owner)
            {
                if (PublishDetonation != null) PublishDetonation(position);
                else PhysNetworking.PublishObjectExplosion(this, position);
                frameBeforeDestroy?.Invoke();
            }
            ExplosionLibrary.Instance.Explode(explosionData, position, ownerNpc, owner);

            if (!dontDestroy)
            {
                Destroy(gameObject, 0.1f);
            }

            if (owner) onExplode?.Invoke();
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
            if (destructOnTouch && !manualDetonation && !hasExploded && !WaitForNetworkDetonation && (OwnsDetonation || !Authoritative))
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
