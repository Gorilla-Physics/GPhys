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
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using GPhys.Types.Objects;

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
                    public bool radiusIsStartSize = false;

                    public ParticleSystem m_particleSystem;

                    public FanParticle(float x, float y, float z, ParticleSystem particleSystem, bool radiusIsStartSize = false)
                    {
                        this.x = x;
                        this.y = y;
                        this.z = z;
                        this.m_particleSystem = particleSystem;
                        this.radiusIsStartSize = radiusIsStartSize;
                        defaultRadius = !radiusIsStartSize ? particleSystem.shape.radius : particleSystem.main.startSize.constant;
                        radius = defaultRadius;
                        defaultRadiusThickness = particleSystem.shape.radiusThickness;
                        radiusThickness = defaultRadiusThickness;
                    }
                }
                public List<FanParticle> particles = new List<FanParticle>();
            }

            public enum ParticleFanType_t : UInt32
            {
                // normal fan
                PARTICLE_FAN_TYPE_FAN = 0,
                // helicopter wind
                PARTICLE_FAN_TYPE_ROTOR_WASH = 1,
                // goes everywhere
                PARTICLE_FAN_TYPE_RADIAL = 2,
            }

            public enum SurfaceType
            {
                Default,
                Water,
                // more surfaces go here if we ever feel like it
                // idk, cheese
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

            // splashy ones
            public FanParticles waterParticles;
            private SurfaceType currentSurfaceType = SurfaceType.Default;
            private GPhysWaterVolume hitWaterVolume;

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

            private SurfaceType DetermineSurfaceType(RaycastHit hit)
            {
                // did we find water
                var waterVolume = hit.collider.GetComponent<GPhysWaterVolume>();
                if (waterVolume != null)
                {
                    hitWaterVolume = waterVolume;
                    return SurfaceType.Water;
                }

                // or are we already in it? (raycasts love hitting things under the surface)
                var waterColliders = Physics.OverlapSphere(hit.point, 0.1f);
                foreach (var collider in waterColliders)
                {
                    waterVolume = collider.GetComponent<GPhysWaterVolume>();
                    if (waterVolume != null && waterVolume.IsPointInsideXZ(hit.point))
                    {
                        float surfaceY = waterVolume.GetSurfaceY();
                        if (hit.point.y <= surfaceY)
                        {
                            hitWaterVolume = waterVolume;
                            return SurfaceType.Water;
                        }
                    }
                }

                hitWaterVolume = null;
                return SurfaceType.Default;
            }

            private void UpdateParticleEffects(SurfaceType surfaceType)
            {
                // swap particles depending on whats underneath
                bool useWaterParticles = surfaceType == SurfaceType.Water && waterParticles != null;

                if (fanParticles != null)
                {
                    foreach (var p in fanParticles.particles)
                    {
                        var emission = p.m_particleSystem.emission;
                        //emission.enabled = !useWaterParticles && m_bEmit;
                        // it should play instead
                        if (!useWaterParticles && m_bEmit)
                            p.m_particleSystem.Play();
                        else
                            p.m_particleSystem.Stop();
                    }
                }

                if (waterParticles != null)
                {
                    foreach (var p in waterParticles.particles)
                    {
                        var emission = p.m_particleSystem.emission;
                        //emission.enabled = useWaterParticles && m_bEmit;
                        // it should play instead
                        if (useWaterParticles && m_bEmit)
                            p.m_particleSystem.Play();
                        else
                            p.m_particleSystem.Stop();
                    }
                }

                currentSurfaceType = surfaceType;
            }

            private void UpdateRotorWash()
            {
                RaycastHit hit;
                SurfaceType surfaceType = SurfaceType.Default;

                if (Physics.Raycast(m_basePosition, m_baseDirection, out hit, m_raycastDistance))
                {
                    surfaceType = DetermineSurfaceType(hit);

                    // put the particles somewhere sensible
                    if (surfaceType == SurfaceType.Water && hitWaterVolume != null)
                    {
                        // sit on top of the water like a duck
                        float waterSurfaceY = hitWaterVolume.GetSurfaceY();
                        Vector3 waterSurfacePosition = new Vector3(hit.point.x, waterSurfaceY, hit.point.z);
                        transform.position = waterSurfacePosition;
                        SetAltitude(Vector3.Distance(m_basePosition, waterSurfacePosition));
                    }
                    else
                    {
                        transform.position = hit.point;
                        SetAltitude(Vector3.Distance(m_basePosition, hit.point));
                    }
                }
                else
                {
                    transform.position = m_basePosition + m_baseDirection * m_raycastDistance;
                    SetAltitude(m_raycastDistance);
                    surfaceType = SurfaceType.Default;
                    hitWaterVolume = null;
                }

                Log.Info($"Hit Surface Type: {surfaceType}, Altitude: {m_flAltitude}");

                // tell the particles whats going on
                if (currentSurfaceType != surfaceType)
                {
                    UpdateParticleEffects(surfaceType);
                }

                float clamped = Mathf.Clamp(m_flAltitude, m_flMinAltitude, m_flMaxAltitude);
                float t = Mathf.InverseLerp(m_flMinAltitude, m_flMaxAltitude, clamped);

                // whichever system is awake right now
                var activeParticles = (currentSurfaceType == SurfaceType.Water && waterParticles != null)
                    ? waterParticles.particles
                    : fanParticles?.particles;

                if (activeParticles != null)
                {
                    foreach (var p in activeParticles)
                    {
                        var shape = p.m_particleSystem.shape;

                        p.radius = p.defaultRadius * Mathf.Lerp(0.5f, 2.0f, t);
                        if (!p.radiusIsStartSize)
                        {
                            shape.radius = p.radius;
                        }
                        var main = p.m_particleSystem.main;

                        if (p.radiusIsStartSize)
                        {
                            float newStartSize = p.defaultRadius * Mathf.Lerp(0.5f, 2.0f, t);
                            main.startSize = new ParticleSystem.MinMaxCurve(newStartSize);
                        }
                        else
                        {
                            // radiusThicknessCalculationHelper does this now
                            // example; 11.77×0.01274426508≈0.15
                            p.radiusThickness = p.radius * p.radiusThicknessCalculationHelper;
                            shape.radiusThickness = p.radiusThickness;
                        }

                        Color startColor = main.startColor.color;

                        float newAlpha = Mathf.Lerp(0.01568628f, 0.0f, t);

                        // water needs more alpha or you cant see a thing
                        if (currentSurfaceType == SurfaceType.Water)
                        {
                            newAlpha = Mathf.Lerp(0.01568628f, 0.0f, t); // spray you can actually see
                        }

                        startColor.a = newAlpha;
                        main.startColor = startColor;

                        Collider[] hits = Physics.OverlapSphere(transform.position, 2f * p.radius);
                        for (int i = 0; i < hits.Length; i++)
                        {
                            Collider hita = hits[i];
                            Rigidbody rb = hita.attachedRigidbody;
                            if (rb == null)
                                continue;

                            if (rb.mass > 5f)
                                continue;

                            if (rb.transform.root.GetComponent<GPhys.Abstracts.GNPC>() != null || rb.transform.root.GetComponent<ShootLibraryProjectile>() != null)
                                continue;

                            if (rb.transform.root == GTPlayer.Instance.transform.root)
                                continue;

                            Vector3 toObject = hita.transform.position - transform.position;
                            float distance = toObject.magnitude;
                            if (distance < 0.01f)
                                continue; 

                            Vector3 direction = toObject.normalized;

                            float forceFalloff = Mathf.Clamp01(1f - (distance / (2f * p.radius)));
                            float forceMagnitude = Mathf.Lerp(1f, 10f, forceFalloff) * 2f;

                            if (currentSurfaceType == SurfaceType.Water)
                            {
                                forceMagnitude *= 0.3f;
                            }

                            rb.AddForce(direction * forceMagnitude, ForceMode.Force);
                        }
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

                // dry particles
                if (fanParticles != null)
                {
                    foreach (var p in fanParticles.particles)
                    {
                        // colour goes first
                        var main = p.m_particleSystem.main;
                        Color startColor = main.startColor.color;
                        float newAlpha = 0f; // fully transparent just so it doesnt POOF! 

                        if (forceStopStart)
                        {
                            var emission = p.m_particleSystem.emission;
                            emission.enabled = state && currentSurfaceType != SurfaceType.Water;
                        }
                        else
                        {
                            if (state && currentSurfaceType != SurfaceType.Water)
                                p.m_particleSystem.Play();
                            else
                                p.m_particleSystem.Stop();
                        }
                    }
                }

                // wet particles
                if (waterParticles != null)
                {
                    foreach (var p in waterParticles.particles)
                    {
                        if (forceStopStart)
                        {
                            var emission = p.m_particleSystem.emission;
                            emission.enabled = state && currentSurfaceType == SurfaceType.Water;
                        }
                        else
                        {
                            if (state && currentSurfaceType == SurfaceType.Water)
                                p.m_particleSystem.Play();
                            else
                                p.m_particleSystem.Stop();
                        }
                    }
                }
            }

            public void Spawn(ParticleFanType_t type, Vector3 basePosition, Vector3 baseDirection, List<ParticleSystem> particleSystems, bool startEmit = true)
            {
                Spawn(type, basePosition, baseDirection, particleSystems, null, startEmit);
            }

            public void Spawn(ParticleFanType_t type, Vector3 basePosition, Vector3 baseDirection, List<ParticleSystem> particleSystems, List<ParticleSystem> waterParticleSystems = null, bool startEmit = true)
            {
                fanType = type;
                m_basePosition = basePosition;
                m_baseDirection = baseDirection;

                // set up the dry ones
                fanParticles = this.AddComponent<FanParticles>();
                fanParticles.particles = new List<FanParticles.FanParticle>();
                foreach (var particle in particleSystems)
                {
                    fanParticles.particles.Add(new FanParticles.FanParticle(0, 0, 0, particle));
                }

                if (waterParticleSystems != null && waterParticleSystems.Count > 0)
                {
                    waterParticles = this.AddComponent<FanParticles>();
                    waterParticles.particles = new List<FanParticles.FanParticle>();
                    foreach (var particle in waterParticleSystems)
                    {
                        FanParticles.FanParticle Fanparticle = new FanParticles.FanParticle(0, 0, 0, particle, true);
                        waterParticles.particles.Add(Fanparticle);
                    }
                }

                SetEmit(startEmit);
            }

            // peeking allowed
            public SurfaceType GetCurrentSurfaceType() => currentSurfaceType;
            public GPhysWaterVolume GetHitWaterVolume() => hitWaterVolume;
        }
    }
}
