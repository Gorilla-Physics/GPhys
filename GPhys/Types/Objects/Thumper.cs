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
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Thumper : MonoBehaviour
    {
        public static List<Thumper> thumpers = new List<Thumper>();
        public Animator animator;
        public AudioSource audioSource;
        public AudioClip thump, dust;

        public void Start()
        {
            thumpers.Add(this);
            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();
            thump = PrecacheAsset<AudioClip>("thumper_hit");
            dust = PrecacheAsset<AudioClip>("thumper_dust");
        }

        public float lastThumpTime = 0f;
        public float thumpCooldown = 1f;
        public void Update()
        {
            // where did it land
            if (animator.GetFloat("Hit") > 0.5f && Time.time - lastThumpTime > thumpCooldown)
            {
                Thump();
                lastThumpTime = Time.time;
            }
        }

        public void Thump()
        {
            // THUNP
            audioSource.PlayOneShot(thump);
            if (dust) audioSource.PlayOneShot(dust);
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.ThumperDust(transform.position, 128f);
            GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(transform.position, 10f, 1f, .5f, 1000f * HL2FXLibrary.HU, false);
            // make all antlions in a radius of 8 units flee
            foreach (var antlion in Antlion.allAntlions)
            {
                if (antlion == null) continue;
                if (Vector3.Distance(antlion.transform.position, transform.position) < 12f)
                {
                    antlion.FleeFromThumper(transform.position);
                }
            }
        }

        public void OnDestroy()
        {
            thumpers.Remove(this);
        }
    }
}
