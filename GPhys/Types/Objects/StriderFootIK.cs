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
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class StriderFootIK : LegIK
    {
        public Strider baseStrider;
        public AudioSource footstepSource;
        public AudioSource stretchSource;
        public RigBuilder rigBuilder;
        public string whooshCurve;

        public Transform footTarget => target;

        private bool whooshing;
        private int whooshHash;

        public void Setup(Strider strider, string curve, string whoosh, LegIK[] legs)
        {
            baseStrider = strider;
            rigBuilder = transform.root.GetComponentInChildren<RigBuilder>();
            Bind(strider, curve, legs);
            whooshCurve = whoosh;
            whooshHash = Animator.StringToHash(whoosh);

            Tune(LegTuning.Strider);

            footstepSource = target.GetComponent<AudioSource>();
            if (footstepSource)
            {
                NearFarSourceManager nearFar = footstepSource.gameObject.GetComponent<NearFarSourceManager>() ?? footstepSource.gameObject.AddComponent<NearFarSourceManager>();
                nearFar.farDistance = 40f;
                nearFar.farVolumeDistance = 190f;

                SphereCollider sphere = footstepSource.GetComponent<SphereCollider>();
                if (sphere)
                {
                    sphere.includeLayers = ~0;
                    sphere.radius = 0.36f;
                }
                Rigidbody body = footstepSource.GetComponent<Rigidbody>();
                if (body)
                    body.includeLayers = ~0;
            }

            if (target.childCount > 0)
            {
                stretchSource = target.GetChild(0).GetComponent<AudioSource>();
                if (stretchSource)
                {
                    NearFarSourceManager nearFar = stretchSource.gameObject.GetComponent<NearFarSourceManager>() ?? stretchSource.gameObject.AddComponent<NearFarSourceManager>();
                    nearFar.farDistance = 40f;
                    nearFar.farVolumeDistance = 40f;
                }
            }
        }

        protected override void Update()
        {
            base.Update();

            if (baseStrider == null || baseStrider.animator == null || baseStrider.LegIKSuspended)
                return;

            float whoosh = baseStrider.animator.GetFloat(whooshHash);
            if (whoosh > 0.5f && !whooshing)
            {
                whooshing = true;
                PlayStretch();
            }
            else if (whoosh < 0.5f)
            {
                whooshing = false;
            }
        }

        public void PlayFootstep()
        {
            if (!footstepSource || baseStrider.striderFootstepSound == null || baseStrider.striderFootstepSound.Length == 0)
                return;
            footstepSource.pitch = Random.Range(0.95f, 1.05f);
            footstepSource.PlayOneShot(baseStrider.striderFootstepSound[Random.Range(0, baseStrider.striderFootstepSound.Length)]);
            if (stretchSource)
                stretchSource.Stop();
        }

        public void PlayStretch()
        {
            if (!stretchSource)
                return;
            AudioClip clip = PrecacheAsset<AudioClip>($"strider_legstretch{Random.Range(1, 4)}");
            if (!clip)
                return;
            stretchSource.clip = clip;
            stretchSource.Play();
        }
    }
}
