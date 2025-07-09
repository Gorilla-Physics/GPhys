using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects.SCPs
{
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(Rigidbody))]
    public class SCP173 : MonoBehaviour
    {
        public float moveSpeed = 11f;
        public float killDistance = 1.5f;
        public Transform target;

        private bool isSeen = false;
        private Rigidbody rb;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;
        }

        void Update()
        {
            if (target == null) return;

            isSeen = CanBeSeenBy(target);

            if (!isSeen)
            {
                MoveTowardsTarget();
            }

            if (!isSeen && Vector3.Distance(transform.position, target.position) <= killDistance)
            {
                KillTarget();
            }
        }

        bool CanBeSeenBy(Transform observer)
        {
            Vector3 dirToSCP = (transform.position - observer.position).normalized;
            float dot = Vector3.Dot(observer.forward, dirToSCP);
            if (dot < 0.5f)
                return false;

            // Rays are buggy, don't use them.
            /*Ray ray = new Ray(observer.position + Vector3.up * 0.5f, dirToSCP);
            if (Physics.Raycast(ray, out RaycastHit hit, 100f, visionMask))
            {
                if (hit.transform == transform)
                    return true;
            }*/

            return true;
        }

        void MoveTowardsTarget()
        {
            if (target == null) return;

            Vector3 direction = (target.position - transform.position).normalized;
            direction.y = 0;

            float moveStep = moveSpeed * Time.deltaTime;
            Vector3 move = direction * moveStep;
            transform.position += move;

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, 8f * Time.deltaTime);
            }
        }

        void KillTarget()
        {
            DeathMGR.KillPlayer();
        }
    }
}
