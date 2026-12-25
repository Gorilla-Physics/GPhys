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

using GPhys.Abstracts;
using GPhys.Types.Gore;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Objects
{
    public partial class PhysicObject : MonoBehaviour
    {
        public AudioSource source;
        public AudioSource scrapeSource;
        public Rigidbody rb;
        public ImpactSoundManager.SurfaceType surfaceType = ImpactSoundManager.SurfaceType.Concrete;
        public bool loopDragSound = false;
        internal bool ImportedMapBody { get; set; }
        internal bool GibDebris { get; set; }
        private float nextSpark;

        public void Start()
        {
            if (!rb) TryGetComponent(out rb);
            if (!rb || GibDebris) return;
            if (!source && !TryGetComponent(out source))
            {
                source = gameObject.AddComponent<AudioSource>();
                source.spatialBlend = 1f;
                source.playOnAwake = false;
            }
            initialized = true;
            RegisterProp();
            if (!TryGetComponent<NavMeshObstacle>(out _)) gameObject.AddComponent<NavMeshObstacle>();
            if (!TryGetComponent<PortalObject>(out _)) gameObject.AddComponent<PortalObject>();
            scrapeSource = new GameObject("ScrapeSource").AddComponent<AudioSource>();
            scrapeSource.transform.SetParent(this.transform, false);
            scrapeSource.volume = source.volume;
            scrapeSource.loop = true;
            scrapeSource.playOnAwake = false;
            scrapeSource.spatialBlend = source.spatialBlend;
            scrapeSource.dopplerLevel = source.dopplerLevel;
            scrapeSource.rolloffMode = source.rolloffMode;
            scrapeSource.minDistance = source.minDistance;
            scrapeSource.maxDistance = source.maxDistance;
        }
        private void UpdateScrapeAudio(Collision collision)
        {
            float speed = collision.relativeVelocity.magnitude;

            if (speed < 0.15f)
            {
                if (loopDragSound)
                {
                    scrapeSource.Stop();
                    loopDragSound = false;
                }
                return;
            }

            ImpactSoundManager.SurfaceSoundData surfaceData = ImpactSoundManager.Instance?.GetSurfaceData(surfaceType);
            if (surfaceData == null)
                return;

            AudioClip[] clips = speed > 2f ? surfaceData.ScrapeRoughLoop : surfaceData.ScrapeSmoothLoop;
            if (clips == null || clips.Length == 0) return;
            AudioClip clip = clips[Random.Range(0, clips.Length)];

            if (scrapeSource.clip != clip)
            {
                scrapeSource.clip = clip;
                scrapeSource.Play();
            }

            float volume = Mathf.Clamp01(speed / 8f) * 0.35f;
            float pitch = Mathf.Clamp(0.9f + speed / 12f, 0.85f, 1.35f);

            scrapeSource.volume = volume;
            scrapeSource.pitch = pitch;
        }

        public void OnCollisionEnter(Collision collision)
        {
            if (!rb || !scrapeSource || collision.contactCount == 0) return;
            ImpactSoundManager.ImpactType impactType = rb.linearVelocity.magnitude > 2f ? ImpactSoundManager.ImpactType.ImpactHard : ImpactSoundManager.ImpactType.ImpactSoft;
            // poke a ray towards the middle to find out what its made of
            RaycastHit hit;
            Vector3 contactPoint = collision.GetContact(0).point;
            if (!rb.isKinematic && !PlayerPropCarry.IsLocallyHeld(rb) &&
                (GameBindings.IsPlayer(collision.collider.gameObject) || PlayerPhysicsHand.IsPlayerHand(collision.collider)))
            {
                Vector3 direction = -collision.GetContact(0).normal;
                var velocity = rb.GetPointVelocity(contactPoint);
                float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, direction));
                if (Vector3.Dot(velocity, direction) < speed * .5f) velocity = direction * speed;
                GorillaGibber.TryPropImpact(contactPoint, velocity, collision.impulse.magnitude);
            }
            Vector3 directionToCenter = (rb.worldCenterOfMass - contactPoint).normalized;
            if (Physics.Raycast(contactPoint + directionToCenter * 0.01f, -directionToCenter, out hit, 0.02f))
            {
                hit.PlayImpactSound(impactType);
                gameObject.PlayImpactSound(impactType);
            }

            if (surfaceType == ImpactSoundManager.SurfaceType.Metal) RicManager.MetalContact(collision, rb, ref nextSpark, false);

            // if or its root has GNPC, call its OnHitByObject(float mass, Vector3 basePos)
            if (collision.gameObject.GetComponent<GNPC>() != null)
            {
                collision.gameObject.GetComponent<GNPC>().OnHitByObject(rb.mass, contactPoint);
            }

            // skrrrrt
            if (!loopDragSound)
            {
                UpdateScrapeAudio(collision);
                loopDragSound = true;
            }
        }

        public void OnCollisionExit(Collision collision)
        {
            if (loopDragSound)
            {
                scrapeSource.Stop();
                loopDragSound = false;
            }
        }

        public void OnCollisionStay(Collision collision)
        {
            if (surfaceType == ImpactSoundManager.SurfaceType.Metal) RicManager.MetalContact(collision, rb, ref nextSpark, true);
            if (loopDragSound)
            {
                UpdateScrapeAudio(collision);
            }
        }
    }
}
