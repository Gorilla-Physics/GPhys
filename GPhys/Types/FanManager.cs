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
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public class FanManager : Singleton<FanManager>
    {
        public class ParticleFan : MonoBehaviour
        {
            public class FanParticles : MonoBehaviour
            {
                public class FanParticle
                {
                    public float x = 0;
                    public float y = 0;
                    public float z = 0;
                    public float defaultRadius = 0;
                    public float radius = 0;
                    public float defaultRadiusThickness = 0;
                    public float radiusThickness = 0;
                    public float radiusThicknessCalculationHelper = 0.01274426508f;

                    public ParticleSystem m_particleSystem;

                    public FanParticle(float x, float y, float z, ParticleSystem particleSystem)
                    {
                        this.x = x;
                        this.y = y;
                        this.z = z;
                        this.m_particleSystem = particleSystem;
                        defaultRadius = particleSystem.shape.radius;
                        radius = defaultRadius;
                        defaultRadiusThickness = particleSystem.shape.radiusThickness;
                        radiusThickness = defaultRadiusThickness;
                    }
                }
                public List<FanParticle> particles = new List<FanParticle>();
            }

            public enum ParticleFanType_t : UInt32
            {
                // FriendlyName = "Fan"
                PARTICLE_FAN_TYPE_FAN = 0,
                // FriendlyName = "Rotor Wash"
                PARTICLE_FAN_TYPE_ROTOR_WASH = 1,
                // FriendlyName = "Radial"
                PARTICLE_FAN_TYPE_RADIAL = 2,
            }
            public ParticleFanType_t fanType;
            private float m_flAltitude;
            private bool m_bEmit;
            private float m_flMinAltitude = 0f;
            private float m_flMaxAltitude = 25f;
            private Vector3 m_basePosition = Vector3.zero;
            private Vector3 m_baseDirection = Vector3.down;
            private float m_raycastDistance = int.MaxValue;
            public FanParticles fanParticles;

            private void Update()
            {
                if (!m_bEmit)
                    return;

                switch (fanType)
                {
                    case ParticleFanType_t.PARTICLE_FAN_TYPE_ROTOR_WASH:
                        UpdateRotorWash();
                        break;
                }
            }
            private void UpdateRotorWash()
            {
                // raycast from base position in base direction and set position to hit point, and altitude to distance from base position to hit point
                RaycastHit hit;
                if (Physics.Raycast(m_basePosition, m_baseDirection, out hit, m_raycastDistance))
                {
                    transform.position = hit.point;
                    //m_flAltitude = Vector3.Distance(m_basePosition, hit.point);
                    SetAltitude(Vector3.Distance(m_basePosition, hit.point));
                }
                else
                {
                    transform.position = m_basePosition + m_baseDirection * m_raycastDistance;
                    //m_flAltitude = m_raycastDistance;
                    SetAltitude(m_raycastDistance);
                }

                float clamped = Mathf.Clamp(m_flAltitude, m_flMinAltitude, m_flMaxAltitude);
                float t = Mathf.InverseLerp(m_flMinAltitude, m_flMaxAltitude, clamped);

                foreach (var p in fanParticles.particles)
                {
                    var shape = p.m_particleSystem.shape;

                    p.radius = p.defaultRadius * Mathf.Lerp(0.5f, 2.0f, t);
                    shape.radius = p.radius;

                    //p.radiusThickness = p.defaultRadiusThickness * Mathf.Lerp(0.5f, 1.5f, t);
                    //shape.radiusThickness = p.radiusThickness;

                    // use radiusThicknessCalculationHelper instead
                    // example; 11.77×0.01274426508≈0.15
                    p.radiusThickness = p.radius * p.radiusThicknessCalculationHelper;
                    shape.radiusThickness = p.radiusThickness;

                    var main = p.m_particleSystem.main;
                    Color startColor = main.startColor.color;

                    float defaultAlpha = startColor.a;

                    float newAlpha = Mathf.Lerp(0.01568628f, 0.0f, t);
                    startColor.a = newAlpha;
                    main.startColor = startColor;

                    Collider[] hits = Physics.OverlapSphere(transform.position, 2f * p.radius);
                    for (int i = 0; i < hits.Length; i++)
                    {
                        Collider hita = hits[i];
                        Rigidbody rb = hita.attachedRigidbody;
                        if (rb == null)
                            continue;

                        if (rb.mass < 0.01f || rb.mass > 5f)
                            continue;

                        if (rb.transform.root.GetComponent<GPhys.Abstracts.GNPC>() != null)
                            continue;

                        if (rb.transform.root == GTPlayer.Instance.transform.root)
                            continue;

                        Vector3 direction = (hita.transform.position - transform.position).normalized;
                        float distance = Vector3.Distance(transform.position, hita.transform.position);
                        float forceMagnitude = Mathf.Lerp(1f, 10f, 1f - (distance / (2f * p.radius)));
                        rb.AddForce(direction * forceMagnitude, ForceMode.Force);
                    }
                }
            }

            public void SetBasePosition(Vector3 position)
            {
                m_basePosition = position;
            }

            public void SetAltitude(float flAltitude)
            {
                m_flAltitude = flAltitude;
            }

            public void SetEmit(bool state, bool forceStopStart = false)
            {
                m_bEmit = state;
                foreach (var p in fanParticles.particles)
                {
                    if (forceStopStart)
                    {
                        var emission = p.m_particleSystem.emission;
                        emission.enabled = state;
                    }
                    else
                    {
                        // play / stop particle
                        if (state)
                            p.m_particleSystem.Play();
                        else
                            p.m_particleSystem.Stop();
                    }
                }
            }

            public void Spawn(ParticleFanType_t type, Vector3 basePosition, Vector3 baseDirection, List<ParticleSystem> particleSystems, bool startEmit = true)
            {
                fanType = type;
                m_basePosition = basePosition;
                m_baseDirection = baseDirection;

                fanParticles = this.AddComponent<FanParticles>();
                fanParticles.particles = new List<FanParticles.FanParticle>();
                foreach (var particle in particleSystems)
                {
                    fanParticles.particles.Add(new FanParticles.FanParticle(0, 0, 0, particle));
                }

                SetEmit(startEmit);
            }
        }
    }
}
