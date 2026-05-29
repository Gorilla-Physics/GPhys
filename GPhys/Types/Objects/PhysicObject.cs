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
        public Rigidbody rb;

        public void Start()
        {
            if (!ModdingLockedMeasures.isInModdedLobby)
            {
                Plugin.Instance.IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, this.gameObject.GetComponent<Collider>());
                this.gameObject.layer = 18;
            }
            this.gameObject.AddComponent<NavMeshObstacle>();
            this.gameObject.AddComponent<PortalObject>();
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
            }

            // if or its root has GNPC, call its OnHitByObject(float mass, Vector3 basePos)
            if (collision.gameObject.GetComponent<GNPC>() != null)
            {
                collision.gameObject.GetComponent<GNPC>().OnHitByObject(rb.mass, contactPoint);
            }
        }
    }
}
