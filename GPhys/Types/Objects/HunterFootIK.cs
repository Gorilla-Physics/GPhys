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

using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace GPhys.Types.Objects
{
    public class HunterFootIK : LegIK
    {
        public Hunter baseHunter;
        public AudioSource footstepSource;
        public RigBuilder rigBuilder;

        public Transform footTarget => target;

        public void Setup(Hunter hunter, string curve, float sole, LegIK[] legs)
        {
            baseHunter = hunter;
            rigBuilder = transform.root.GetComponentInChildren<RigBuilder>();
            Bind(hunter, curve, legs);

            Tune(LegTuning.Hunter(sole));

            footstepSource = target.GetComponent<AudioSource>();
            if (footstepSource)
            {
                SphereCollider sphere = footstepSource.GetComponent<SphereCollider>();
                if (sphere)
                {
                    sphere.includeLayers = ~0;
                    sphere.radius = 0.18f;
                }
                Rigidbody body = footstepSource.GetComponent<Rigidbody>();
                if (body)
                    body.includeLayers = ~0;
            }
        }

        public void PlayFootstep()
        {
            this.EmitSound_L($"ministrider_footstep{Random.Range(1, 6)}", 1f);
        }
    }
}
