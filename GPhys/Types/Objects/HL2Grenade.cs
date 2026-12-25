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

using GPhys.Types.Studio;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public sealed class HL2Grenade : MonoBehaviour
    {
        public static readonly string[] ExplosionClipNames =
        {
            "hl2_grenade_explode1", "hl2_grenade_explode2", "hl2_grenade_explode3"
        };

        static AudioClip tickClip;
        static bool tickLookedUp;
        static AudioClip[] explosionClips;
        StudioRig model;
        Animator animator;
        AudioSource tickSource;
        AudioClip explosionClip;
        float nextTick;
        bool setupDone;

        public bool armed = true;

        public StudioRig Model => model;
        public AudioClip ExplosionClip => explosionClip;
        public static AudioClip[] ExplosionClips
        {
            get
            {
                if (explosionClips == null || explosionClips.Length == 0)
                {
                    var clips = new List<AudioClip>();
                    foreach (var name in ExplosionClipNames)
                    {
                        var clip = GSounds.Get(name);
                        if (clip) clips.Add(clip);
                    }
                    if (clips.Count > 0) explosionClips = clips.ToArray();
                    return explosionClips ?? new AudioClip[0];
                }
                return explosionClips;
            }
        }

        public static HL2Grenade Apply(GameObject grenade)
        {
            if (!grenade) return null;
            var component = grenade.GetComponent<HL2Grenade>();
            if (!component) component = grenade.AddComponent<HL2Grenade>();
            component.Setup();
            return component;
        }

        void Awake()
        {
            Setup();
        }

        void Setup()
        {
            if (setupDone) return;
            setupDone = true;
            animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null) animator.Play("idle", 0, 0f);
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer != null) renderer.gameObject.layer = gameObject.layer;
            }
            var capsule = GetComponent<CapsuleCollider>();
            if (capsule)
            {
                capsule.radius = .04f;
                capsule.height = .17f;
                capsule.center = new Vector3(0f, .002f, 0f);
            }
            var source = GetComponentInChildren<AudioSource>();
            if (!source) source = gameObject.AddComponent<AudioSource>();
            source.loop = false;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            if (source.maxDistance < 12f) source.maxDistance = 18f;
            explosionClip = PickExplosionClip();
            if (explosionClip) source.clip = explosionClip;
            var tick = new GameObject("HL2GrenadeTick");
            tick.transform.SetParent(transform, false);
            tickSource = tick.AddComponent<AudioSource>();
            tickSource.playOnAwake = false;
            tickSource.loop = false;
            tickSource.spatialBlend = 1f;
            tickSource.minDistance = 1f;
            tickSource.maxDistance = 10f;
            nextTick = Time.time + .8f;
        }

        public void PlayThrow()
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.speed = 1f;
                animator.Play("pullpin", 0, 0f);
            }
        }

        public void PlayPullPin()
        {
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.speed = 1f;
                animator.Play("nopin", 0, 0f);
            }
        }

        static AudioClip PickExplosionClip()
        {
            var clips = ExplosionClips;
            return clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : null;
        }

        static AudioClip TickClip()
        {
            if (tickLookedUp) return tickClip;
            tickLookedUp = true;
            tickClip = GSounds.Get("hl2_grenade_tick");
            return tickClip;
        }

        void Update()
        {
            if (!armed || !tickSource || Time.time < nextTick) return;
            nextTick = Time.time + .8f;
            var clip = TickClip();
            if (clip) tickSource.PlayOneShot(clip, .45f);
        }
    }
}
