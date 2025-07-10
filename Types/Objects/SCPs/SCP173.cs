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
        private bool wasSeen = false;
        private float lastHorrorTime = -999f;
        private float horrorCooldown = 90f;

        private Rigidbody rb;

        private static readonly int[] horrorIndices = { 0, 1, 2, 18 };
        private static readonly System.Random rng = new System.Random();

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

            if (isSeen && !wasSeen && (Time.time - lastHorrorTime) >= horrorCooldown)
            {
                int idx = horrorIndices[rng.Next(horrorIndices.Length)];
                try
                {
                    HorrorSoundManager.PlayHorror(idx);
                    lastHorrorTime = Time.time;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"Failed to play horror sound: {ex.Message}");
                }
            }

            wasSeen = isSeen;

            if (!isSeen)
            {
                MoveTowardsTarget();

                if (Vector3.Distance(transform.position, target.position) <= killDistance)
                {
                    KillTarget();
                }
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
