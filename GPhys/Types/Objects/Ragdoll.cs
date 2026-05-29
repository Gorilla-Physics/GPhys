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

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Objects
{
    public class Ragdoll : MonoBehaviour
    {
        public bool isStrider;
        public void Start()
        {
            // get all bones with rigidbodies and add the RagdollBone component to them
            Rigidbody[] rbs = GetComponentsInChildren<Rigidbody>();
            for(int i = 0; i < rbs.Length; i++)
            {
                RagdollBone bone = rbs[i].gameObject.AddComponent<RagdollBone>();
                bone.rb = rbs[i];
                bone.isStrider = isStrider;
            }
        }

        public void Update()
        {
            // this makes the skinned mesh renderer happy
            transform.position = new Vector3(transform.position.x, transform.position.y + 0.0001f, transform.position.z);
            // dont know why, but im assuming this small movement forces the skinned mesh renderer to update properly
        }

        public class RagdollBone : MonoBehaviour
        {
            public Rigidbody rb;
            public bool isStrider;

            public void OnCollisionEnter(Collision collision)
            {
                // if the collision is apart of the ragdoll root, ignore the FUCK out of it, or if its not LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"); then we ignore
                if (rb == null) return;
                if(collision.collider == null) return;
                if (rb.gameObject == null) return;
                if(collision.collider.transform.root == rb.transform.root) return;

                ImpactSoundManager.ImpactType impactType = rb.linearVelocity.magnitude > 2f ? ImpactSoundManager.ImpactType.ImpactHard : ImpactSoundManager.ImpactType.ImpactSoft;
                // send a ray between the contact point and the object's center to determine the surface type
                RaycastHit hit;
                Vector3 contactPoint = collision.contacts[0].point;
                Vector3 directionToCenter = (rb.worldCenterOfMass - contactPoint).normalized;
                if (Physics.Raycast(contactPoint + directionToCenter * 0.01f, -directionToCenter, out hit, 0.02f))
                {
                    hit.PlayImpactSound(impactType, 0.4f);
                }
                if (!isStrider)
                {
                    ComponentExtensions.PlayBodySound(this.transform.position, impactType, 0.8f);
                }
                else
                {
                    ComponentExtensions.PlayStriderBodySound(this.transform.position, impactType, 0.8f);
                }
            }
        }
    }
}
