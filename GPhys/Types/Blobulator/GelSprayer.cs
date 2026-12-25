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

using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Blobulator
{
    public partial class GelSprayer : MonoBehaviour
    {
        public PaintPowerType GelType = PaintPowerType.Bounce;

        public float SprayRate = 20f;
        public float SprayRadiusScale = 1.0f;
        public float MuzzleSpeed = 3.0f;
        public float SprayCone = 0.25f;
        public float Gravity = 9.81f;
        public float AirLifetime = 6f;
        public float SplashSeconds = 0.1f;
        public int MaxAirborne = 64;
        public Vector3 SprayOffset = new Vector3(0f, 0.3f, 0f);
        public Vector3 SprayDirection = Vector3.down;

        class Blob
        {
            public Vector3 Position;
            public Vector3 Velocity;
            public float Radius;
            public float Age;
            public bool Stuck;
        }

        public int BlobCount => m_Blobs.Count;
        public int StuckCount { get; private set; }
        public int TotalLanded { get; private set; }
        public int TotalSplatted { get; private set; }
        public PaintBlobRenderer Renderer => m_Gel;
        public bool RemotePlayback { get; set; }

        readonly List<Blob> m_Blobs = new List<Blob>();
        readonly List<PaintBlobRenderer.Particle> m_Scratch = new List<PaintBlobRenderer.Particle>();
        PaintBlobRenderer m_Gel;
        float m_Accumulator;

        void Awake()
        {
            BlobulatorSystem.Sprayers.Add(this);
            m_Gel = BlobulatorSystem.CreatePaintBlob(GelType);
            m_Gel.transform.position = Vector3.zero;
            m_Gel.PaintDecals = true;
            m_Gel.SinkIntoSurfaces = false;
        }

        void Update()
        {
            if (RemotePlayback) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (m_Gel.PaintType != GelType) m_Gel.PaintType = GelType;

            float radiusMeters = m_Gel.PaintParticleRadius;
            Vector3 origin = transform.TransformPoint(SprayOffset);

            for (int i = m_Blobs.Count - 1; i >= 0; i--)
            {
                Blob blob = m_Blobs[i];
                blob.Age += dt;

                if (!blob.Stuck)
                {
                    blob.Velocity += Vector3.down * Gravity * dt;
                    float probe = radiusMeters * Mathf.Max(blob.Radius, 0.5f);
                    if (BlobPortalTransit.Move(ref blob.Position, ref blob.Velocity, dt, probe * .5f, transform, out RaycastHit hit))
                    {
                        if (m_Gel.SplatAt(hit.collider, hit.point, hit.normal, radiusMeters * Mathf.Max(blob.Radius, 0.5f))) TotalSplatted++;
                        TotalLanded++;
                        if (SplashSeconds <= 0f)
                        {
                            m_Blobs.RemoveAt(i);
                            continue;
                        }
                        blob.Position = hit.point + hit.normal * probe * 0.4f;
                        blob.Velocity = Vector3.zero;
                        blob.Stuck = true;
                        blob.Age = 0f;
                    }
                    if (!blob.Stuck && blob.Age > AirLifetime) m_Blobs.RemoveAt(i);
                }
                else if (blob.Age >= SplashSeconds)
                {
                    m_Blobs.RemoveAt(i);
                }
            }

            m_Accumulator += SprayRate * dt;
            int airborne = 0;
            foreach (Blob b in m_Blobs) if (!b.Stuck) airborne++;
            while (m_Accumulator >= 1f)
            {
                m_Accumulator -= 1f;
                if (airborne++ >= MaxAirborne) continue;
                Vector3 direction = (transform.TransformDirection(SprayDirection.normalized) +
                                     Random.insideUnitSphere * SprayCone).normalized;
                m_Blobs.Add(new Blob
                {
                    Position = origin,
                    Velocity = direction * MuzzleSpeed,
                    Radius = Random.Range(0.8f, 1.2f) * SprayRadiusScale,
                });
            }
            if (m_Accumulator > 1f) m_Accumulator = 1f;

            UpdateRendererParticles();
        }

        void UpdateRendererParticles()
        {
            m_Scratch.Clear();
            StuckCount = 0;
            for (int i = 0; i < m_Blobs.Count; i++)
            {
                Blob blob = m_Blobs[i];
                if (blob.Stuck) StuckCount++;
                float radius = blob.Stuck
                    ? blob.Radius * Mathf.Lerp(1f, 0.15f, Mathf.Clamp01(blob.Age / Mathf.Max(SplashSeconds, 1e-4f)))
                    : blob.Radius;
                m_Scratch.Add(new PaintBlobRenderer.Particle(blob.Position, radius));
            }
            m_Gel.SetParticles(m_Scratch);
        }

        void OnDestroy()
        {
            BlobulatorSystem.Sprayers.Remove(this);
            if (m_Gel != null) Destroy(m_Gel.gameObject);
        }
    }
}
