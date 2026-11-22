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

using System;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class StriderBuster : SomethingThatsAgainstStriders
    {
        public ParticleSystem ExplosionMiss;
        public ParticleSystem ExplosionKillStrider;
        public ParticleSystem AttatchedToStriderLoop;

        public AudioSource AudioSource;
        public AudioClip AttatchedToEntity;
        public AudioClip ExplodeAttached;

        private Strider attachedStrider;
        private bool isAttached = false;
        private bool hasExploded = false;
        public bool launchedByPlayer = false;

        public static List<StriderBuster> AllStriderBusters = new List<StriderBuster>();

        public void Start()
        {
            inUse = false;
            AudioSource = GetComponent<AudioSource>();
            AttatchedToEntity = PrecacheAsset<AudioClip>("strider_buster_stick1");
            ExplodeAttached = PrecacheAsset<AudioClip>("strider_buster_detonate");

            Transform missParticle = transform.FindBone("ExplosionMiss");
            if (missParticle != null)
            {
                ExplosionMiss = missParticle.GetComponent<ParticleSystem>();
            }
            Transform killParticle = transform.FindBone("ExplosionKillStrider");
            if (killParticle != null)
            {
                ExplosionKillStrider = killParticle.GetComponent<ParticleSystem>();
            }
            Transform attachLoopParticle = transform.FindBone("AttatchedLoop");
            if (attachLoopParticle != null)
            {
                AttatchedToStriderLoop = attachLoopParticle.GetComponent<ParticleSystem>();
            }

            AllStriderBusters.Add(this);
        }

        public void OnDestroy()
        {
            AllStriderBusters.Remove(this);
        }

        public void GrabbedByPlayer()
        {
            if (isAttached || hasExploded) return;
            inUse = true;
        }

        public void ReleasedByPlayer()
        {
            if (isAttached || hasExploded) return;
            inUse = false;
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (isAttached || hasExploded) return;
            if (!launchedByPlayer) return;

            var strider = collision.collider.GetComponentInParent<Strider>();
            if (strider != null)
            {
                AttachToStrider(strider);
            }
            else
            {
                if (ExplosionMiss)
                {
                    ExplosionMiss.Play();
                    ExplosionMiss.transform.SetParent(null, true);
                }
                GameObject.Destroy(gameObject, 0.001f);
            }
        }

        public void AttachToStrider(Strider strider)
        {
            if (isAttached || hasExploded || strider == null) return;

            attachedStrider = strider;
            isAttached = true;
            inUse = true;

            Transform target = ClosestBone(transform.position, strider.transform) ?? strider.transform;
            transform.SetParent(target, true);

            Physics.IgnoreCollision(this.GetComponentInChildren<Collider>(), strider.GetComponent<Collider>());

            this.GetComponent<Rigidbody>().Destroy();

            strider.attachedBuster = this;

            this.GetComponentInChildren<Collider>().gameObject.transform.localScale = Vector3.one * 2.5f; // make it easier to shit, shoot, not shit lmao holy spelling

            if (AudioSource && AttatchedToEntity)
                AudioSource.PlayOneShot(AttatchedToEntity);
            if (AttatchedToStriderLoop)
                AttatchedToStriderLoop.Play();
        }

        public Transform ClosestBone(Vector3 position, Transform root)
        {
            Transform closestBone = null;
            float closestDistance = float.MaxValue;
            Transform[] r = root.GetComponentsInChildren<Transform>();
            for(int i = 0; i < r.Length; i++)
            {
                Transform bone = r[i];
                float distance = Vector3.Distance(position, bone.position);
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestBone = bone;
                }
            }
            return closestBone;
        }

        public void OnDamaged(float damage, GTHealth.DamageType type)
        {
            if (!isAttached || hasExploded) return;

            ExplodeAndGibStrider();
        }

        private void ExplodeAndGibStrider()
        {
            if (hasExploded) return;
            hasExploded = true;
;
            if (ExplosionKillStrider)
            {
                ExplosionKillStrider.transform.SetParent(null, true);
                ExplosionKillStrider.Play();
            }

            if (ExplodeAttached)
                ComponentExtensions.PlayClipAtPoint(ExplodeAttached, transform.position, 1f);

            if (attachedStrider != null)
            {
                attachedStrider.Gib();
            }

            didDie = true;
            Destroy(gameObject, 0.1f);
        }

        public override void OnHitByHunter()
        {
            base.OnHitByHunter();

            if (!hasExploded)
            {
                if (ExplosionMiss)
                {
                    ExplosionMiss.Play();
                    ExplosionMiss.transform.SetParent(null, true);
                }
            }
        }
    }
}
