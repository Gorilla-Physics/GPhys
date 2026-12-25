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
using GPhys.Types.Maps.Source;
using UnityEngine;

namespace GPhys.Types.Objects
{
    // episodic/weapon_striderbuster.cpp
    public class StriderBuster : SomethingThatsAgainstStriders
    {
        private const float BreakSpeed = 500f * .019f, DiveSpeed = 5000f / 30f * .019f, DiveForce = 200f / 30f / .01f * .019f;
        // hunter_flechette_explode_delay, and how close to the floor a knocked off one gets before it pops.
        private const float FlechetteFuse = 2.5f, PopHeight = 240f * .019f;

        public ParticleSystem ExplosionMiss;
        public ParticleSystem ExplosionKillStrider;
        public ParticleSystem AttatchedToStriderLoop;

        public AudioSource AudioSource;
        public AudioClip AttatchedToEntity;
        public AudioClip ExplodeAttached;

        // magnusson's training ones. they stick, they pop, nobody dies.
        public bool dud;

        private Strider attachedStrider;
        private bool isAttached = false;
        private bool hasExploded = false;
        private bool launched, diving, knockedOff;
        private float popTime = float.MaxValue, bodyMass = 4f;
        private Vector3 speed;
        private Rigidbody body;
        private Transform shell;
        private Vector3 shellSize;
        private SourceParticleEffect trail, smoke, pulse;
        private Action letGo;

        internal bool Held { get; private set; }
        internal bool Stowed { get; private set; }
        internal bool Loose => !Stowed && !isAttached && !hasExploded;
        internal int Flechettes { get; private set; }
        // game_weapon_manager only throws away the ones you dropped.
        internal bool Litter { get; private set; }
        internal bool Managed = true;
        // OnAttachToStrider, OnDetonate, OnShatter, OnShotDown. the map wants to know.
        internal Action<string> Output;
        internal Action Gone;

        // CWeaponStriderBuster::Launch
        public bool launchedByPlayer
        {
            get => launched;
            set
            {
                if (value)
                {
                    Litter = false;
                    if (Loose)
                    {
                        trail?.Stop();
                        trail = SourceEffects.Attach(diving ? "striderbuster_shotdown_trail" : "striderbuster_trail", transform);
                    }
                }
                launched = value;
            }
        }

        public static List<StriderBuster> AllStriderBusters = new List<StriderBuster>();

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            if (body) bodyMass = body.mass;
            AllStriderBusters.Add(this);
        }

        public void Start()
        {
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
            if (!hasExploded) smoke = SourceEffects.Attach("striderbuster_smoke", transform);
        }

        public void OnDestroy()
        {
            AllStriderBusters.Remove(this);
            smoke?.Stop();
            trail?.Stop();
            pulse?.Stop();
        }

        public void GrabbedByPlayer() => GrabbedByPlayer(null);

        // whoever's holding it leaves a number, in case the jalopy wants it.
        internal void GrabbedByPlayer(Action release)
        {
            if (!Loose) return;
            letGo = release;
            inUse = Held = true;
            Litter = false;
        }

        public void ReleasedByPlayer()
        {
            letGo = null;
            Held = false;
            if (isAttached || hasExploded) return;
            inUse = false;
            Litter = Managed && !Stowed;
        }

        private void DropFromHand()
        {
            var release = letGo;
            letGo = null;
            release?.Invoke();
            Held = false;
        }

        // CVehicleCargoTrigger::AddCargo. out of your hands and into the basket.
        internal void Stow()
        {
            DropFromHand();
            inUse = Litter = false;
            Stowed = true;
        }

        internal void Unstow() => Stowed = false;

        private void FixedUpdate()
        {
            if (hasExploded) return;
            if (Time.time >= popTime && !knockedOff)
            {
                // the flechettes went off. they always win.
                PlayDetonation(.4f);
                Shatter("striderbuster_break_flechette");
                return;
            }
            if (!body || body.isKinematic) return;
            speed = body.linearVelocity;
            if (diving && !Held) body.AddForce(Vector3.down * DiveForce, ForceMode.Acceleration);
            if (knockedOff && Physics.Raycast(transform.position, Vector3.down, out var floor, PopHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !floor.collider.GetComponentInParent<Strider>())
            {
                PlayDetonation(.4f);
                Shatter("striderbuster_break_flechette");
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!Loose || Held) return;
            var strider = collision.collider.GetComponentInParent<Strider>();
            if (strider != null && launched && !diving)
            {
                AttachToStrider(strider);
                return;
            }
            // launched duds go off on anything. the rest need a proper bonk.
            if (strider != null || !(dud && launched) && speed.magnitude <= BreakSpeed) return;
            Output?.Invoke("OnShatter");
            Shatter("striderbuster_break");
        }

        private void Shatter(string effect)
        {
            if (hasExploded) return;
            hasExploded = didDie = true;
            DropFromHand();
            Litter = false;
            if (diving) Output?.Invoke("OnShotDown");
            trail?.Stop();
            if (effect != null && SourceEffects.Play(effect, transform.position, transform.rotation) == null && ExplosionMiss)
            {
                ExplosionMiss.Play();
                ExplosionMiss.transform.SetParent(null, true);
            }
            Destroy(gameObject, 0.001f);
            Gone?.Invoke();
        }

        private void PlayDetonation(float volume)
        {
            if (ExplodeAttached) ComponentExtensions.PlayClipAtPoint(ExplodeAttached, transform.position, volume);
        }

        public void AttachToStrider(Strider strider)
        {
            if (!Loose || strider == null) return;

            attachedStrider = strider;
            isAttached = true;
            inUse = true;
            Litter = false;

            Transform target = ClosestBone(transform.position, strider.transform) ?? strider.transform;
            transform.SetParent(target, true);

            Physics.IgnoreCollision(this.GetComponentInChildren<Collider>(), strider.GetComponent<Collider>());

            body.Destroy();
            body = null;

            strider.attachedBuster = this;

            shell = this.GetComponentInChildren<Collider>().gameObject.transform;
            shellSize = shell.localScale;
            shell.localScale = Vector3.one * 2.5f; // make it easier to shit, shoot, not shit lmao holy spelling

            if (AudioSource && AttatchedToEntity)
                AudioSource.PlayOneShot(AttatchedToEntity);
            trail?.Stop();
            SourceEffects.Play("striderbuster_attach", transform.position, transform.rotation);
            pulse = SourceEffects.Attach("striderbuster_attached_pulse", transform);
            if (pulse == null && AttatchedToStriderLoop)
                AttatchedToStriderLoop.Play();
            Output?.Invoke("OnAttachToStrider");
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

        // CWeaponStriderBuster::Detonate
        private void ExplodeAndGibStrider()
        {
            if (hasExploded) return;
            Output?.Invoke("OnDetonate");
            if (dud) SourceEffects.Play("striderbuster_explode_dummy_core", transform.position, transform.rotation);
            else if (SourceEffects.Play("striderbuster_explode_core", transform.position, transform.rotation) == null && ExplosionKillStrider)
            {
                ExplosionKillStrider.transform.SetParent(null, true);
                ExplosionKillStrider.Play();
            }
            PlayDetonation(dud ? .4f : 1f);

            if (attachedStrider != null && !dud)
            {
                attachedStrider.Gib();
            }
            Shatter(null);
        }

        // OnFlechetteAttach and the hunter half of OnTakeDamage.
        public override void OnHitByHunter()
        {
            if (hasExploded || Stowed || !isAttached && body && body.isKinematic) return;
            Flechettes++;
            if (isAttached)
            {
                FallOff();
                return;
            }
            if (launched && !Held && body) body.linearVelocity += Vector3.down * DiveSpeed;
            if (diving) return;
            diving = didDie = true;
            popTime = Time.time + FlechetteFuse;
            trail?.Stop();
            trail = SourceEffects.Attach("striderbuster_flechette_attached", transform);
        }

        // striderbuster_die_detach. the hunter saves its friend and you get to go fetch another one.
        private void FallOff()
        {
            isAttached = false;
            knockedOff = diving = didDie = true;
            inUse = false;
            pulse?.Stop();
            if (AttatchedToStriderLoop) AttatchedToStriderLoop.Stop();
            if (attachedStrider && attachedStrider.attachedBuster == this) attachedStrider.attachedBuster = null;
            attachedStrider = null;
            transform.SetParent(null, true);
            if (shell) shell.localScale = shellSize;
            body = gameObject.AddComponent<Rigidbody>();
            if (body) body.mass = bodyMass;
            trail = SourceEffects.Attach("striderbuster_shotdown_trail", transform);
        }
    }
}
