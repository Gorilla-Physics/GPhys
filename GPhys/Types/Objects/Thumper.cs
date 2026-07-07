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
        public AudioClip thump;

        public void Start()
        {
            thumpers.Add(this);
            animator = GetComponentInChildren<Animator>();
            audioSource = GetComponent<AudioSource>();
            thump = PrecacheAsset<AudioClip>("thumper_hit");
        }

        public float lastThumpTime = 0f;
        public float thumpCooldown = 1f;
        public void Update()
        {
            // get float hit
            if (animator.GetFloat("Hit") > 0.5f && Time.time - lastThumpTime > thumpCooldown)
            {
                Thump();
                lastThumpTime = Time.time;
            }
        }

        public void Thump()
        {
            // play thunp
            audioSource.PlayOneShot(thump);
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
