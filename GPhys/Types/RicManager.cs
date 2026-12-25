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
using GPhys.Abstracts;
using GPhys.Types.Objects;
using UnityEngine;

namespace GPhys.Types
{
    public class RicManager : Singleton<RicManager>
    {
        public List<Ric> rics = new List<Ric>();

        private GameObject ricochetPrefab;

        public class Ric
        {
            public Vector3 position;
            public Quaternion rotation;

            public Ric(Vector3 position, Quaternion rotation)
            {
                this.position = position;
                this.rotation = rotation;
            }
        }

        protected override void Awake()
        {
            base.Awake();
            ricochetPrefab = PrecacheAsset<GameObject>("RicMachine");
        }

        public void SpawnRicochet(Vector3 position, Quaternion rotation = default, bool useSound = true)
        {
            if (rotation == default) rotation = Quaternion.identity;
            if (HL2FXLibrary.Ready)
            {
                HL2FXLibrary.Instance.Ricochet(position, rotation * Vector3.forward);
            }
            else if (ricochetPrefab != null)
            {
                Vector3 posOffset = position + rotation * Vector3.forward * 0.1f; 
                Quaternion offset = Quaternion.Euler(270f, 0f, 0f);
                GameObject effect = UnityEngine.Object.Instantiate(ricochetPrefab, posOffset, rotation * offset);
                UnityEngine.Object.Destroy(effect, 5f);
            }
            if (useSound)
            {
                ComponentExtensions.PlayClipAtPoint(ImpactSoundManager.Instance.GetRandomTink(), position);
            }
            rics.Add(new Ric(position, rotation));
        }

        // PhysFrictionEffect: MASS10_SPEED2ENERGY(50), at most one effect per object every half second.
        private const float SparkEnergy = 10f * 50f * 50f;
        private const float SparkInterval = 0.5f;

        /// <summary>Source's metal sparks, for a metal body hitting or scraping along concrete or metal.</summary>
        internal static void MetalContact(Collision collision, Rigidbody body, ref float nextSpark, bool scraping)
        {
            if (!body || Time.time < nextSpark || collision.contactCount == 0 || !HL2FXLibrary.Ready) return;
            var contact = collision.GetContact(0);
            Vector3 motion = scraping ? Vector3.ProjectOnPlane(collision.relativeVelocity, contact.normal) : collision.relativeVelocity;
            float speed = motion.magnitude / HL2FXLibrary.HU;
            if (body.mass * speed * speed <= SparkEnergy) return;
            // also holds off the surface lookup, which isn't cheap enough to run every physics step.
            nextSpark = Time.time + SparkInterval;
            if (!SparksAgainst(collision.collider)) return;

            Vector3 direction = body.GetPointVelocity(contact.point);
            float into = Vector3.Dot(direction, contact.normal);
            if (into < 0f) direction -= contact.normal * into;
            direction = direction.sqrMagnitude > 0.01f ? direction.normalized : contact.normal;
            HL2FXLibrary.Instance.MetalSparks(contact.point, direction, contact.normal);
        }

        private static bool SparksAgainst(Collider other)
        {
            if (!other || PlayerPhysicsHand.IsPlayerHand(other) || BulletDecals.FindPlayer(other, out _) || other.GetComponentInParent<GNPC>())
                return false;
            var surface = BulletDecals.GetSurface(other);
            if (surface == ImpactSoundManager.SurfaceType.Metal) return true;
            // props are Concrete until told otherwise, so only the world gets to be concrete.
            if (other.GetComponentInParent<PhysicObject>()) return false;
            var otherBody = other.attachedRigidbody;
            if (otherBody && !otherBody.isKinematic) return false;
            // Body is what GetSurface says when the map has no material for it.
            return surface is ImpactSoundManager.SurfaceType.Concrete or ImpactSoundManager.SurfaceType.Body;
        }

        public void ItsAliveee()
        {
            Log.Info("RicManager is alive and ready to spawn ricochets!");
        }
    }
}
