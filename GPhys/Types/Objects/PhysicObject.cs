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
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Objects
{
    public class PhysicObject : MonoBehaviour
    {
        public AudioSource source;
        public AudioSource scrapeSource;
        public Rigidbody rb;
        public ImpactSoundManager.SurfaceType surfaceType = ImpactSoundManager.SurfaceType.Concrete;
        public bool loopDragSound = false;

        public void Start()
        {
            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                Plugin.Instance.IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, this.gameObject.GetComponent<Collider>());
                this.gameObject.layer = 18;
            }
            this.gameObject.AddComponent<NavMeshObstacle>();
            this.gameObject.AddComponent<PortalObject>();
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

            ImpactSoundManager.SurfaceSoundData surfaceData = ImpactSoundManager.Instance.GetSurfaceData(surfaceType);
            if (surfaceData == null)
                return;

            AudioClip[] clips = speed > 2f ? surfaceData.ScrapeRoughLoop : surfaceData.ScrapeSmoothLoop;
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
            ImpactSoundManager.ImpactType impactType = rb.linearVelocity.magnitude > 2f ? ImpactSoundManager.ImpactType.ImpactHard : ImpactSoundManager.ImpactType.ImpactSoft;
            // send a ray between the contact point and the object's center to determine the surface type
            RaycastHit hit;
            Vector3 contactPoint = collision.contacts[0].point;
            Vector3 directionToCenter = (rb.worldCenterOfMass - contactPoint).normalized;
            if (Physics.Raycast(contactPoint + directionToCenter * 0.01f, -directionToCenter, out hit, 0.02f))
            {
                hit.PlayImpactSound(impactType);
                gameObject.PlayImpactSound(impactType);
            }

            // if or its root has GNPC, call its OnHitByObject(float mass, Vector3 basePos)
            if (collision.gameObject.GetComponent<GNPC>() != null)
            {
                collision.gameObject.GetComponent<GNPC>().OnHitByObject(rb.mass, contactPoint);
            }

            // start scrape sound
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
            if (loopDragSound)
            {
                UpdateScrapeAudio(collision);
            }
        }
    }
}
