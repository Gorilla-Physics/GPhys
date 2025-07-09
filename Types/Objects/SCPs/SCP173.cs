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

        public AudioSource audioSource;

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
            return Vector3.Dot(observer.forward, (transform.position - observer.position).normalized) >= 0.5f;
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
