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

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    [RequireComponent(typeof(Rigidbody))]
    public class Rocket : MonoBehaviour
    {
        public float speed = 13f;
        public float turnSpeed = 0.125f; // Homing speed factor, similar to RPG_HOMING_SPEED
        public Vector3 targetPosition;
        private bool hasTarget = false;
        public AudioSource audioSource;
        public RocketLauncher launcher;
        public Rigidbody rb;

        public bool isAuger = false;
        private float augerEndTime = 0f;
        private float explosionDelay = 12f;
        private float gracePeriodEnd = 0f;
        private bool isSolid = true;

        public float health = 500f;

        public static List<Rocket> activeRockets = new List<Rocket>();

        private float augerStartTime = 0f;

        public void Start()
        {
            rb = GetComponent<Rigidbody>();
            Vector3 direction = (targetPosition - transform.position).normalized;
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = targetRotation;
            StartCoroutine(SetRotationForASec());
            rb.velocity = direction * speed;
            activeRockets.Add(this);
        }

        public IEnumerator SetRotationForASec()
        {
            float endTime = Time.time + 0.04f;
            while (Time.time < endTime)
            {
                Vector3 direction = (targetPosition - transform.position).normalized;
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = targetRotation;
                yield return null;
            }
        }

        public Vector3 GetSmoothedVelocity()
        {
            return rb.velocity;
        }

        private void FixedUpdate()
        {
            if (isAuger)
            {
                AugerThink();
                return;
            }

            SeekThink();
        }

        public void SetTarget(Vector3 target)
        {
            targetPosition = target;
            hasTarget = true;
        }

        public void TakeDamage(float damage)
        {
            if (Time.time < gracePeriodEnd)
            {
                return;
            }
            health -= damage;
            if (health <= 0f)
            {
                ShotDown();
            }
        }

        public void ShotDown()
        {
            Debug.Log("Rocket shot down!");
            EmitSound(transform.position, "shotdown");
            isAuger = true;
            augerEndTime = Time.time + 1.5f;
            augerStartTime = Time.time; 
        }

        private void AugerThink()
        {
            if (Time.time > augerEndTime)
            {
                Explode();
                this.GetComponent<ExplosiveObject>().TryExplode();
                return;
            }

            float yDeviance = Random.Range(-20f, 20f);
            float xDeviance = Random.Range(-1f, 8f);
            transform.Rotate(xDeviance, yDeviance, 0f);
            rb.velocity = transform.forward * (speed * 0.75f);
        }

        private void SeekThink()
        {
            Vector3 toTarget = (targetPosition - transform.position);
            float dist = toTarget.magnitude;
            Vector3 targetDir = toTarget.normalized;

            Vector3 currentDir = rb.velocity.normalized;
            Vector3 newDir = (turnSpeed * targetDir) + ((1f - turnSpeed) * currentDir);
            newDir.Normalize();

            rb.velocity = newDir * speed;

            if (rb.velocity != Vector3.zero)
            {
                transform.rotation = Quaternion.LookRotation(rb.velocity);
            }

            if (rb.velocity == Vector3.zero)
            {
                Explode();
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (isAuger && (Time.time - augerStartTime < 0.2f))
                return;

            Explode();
        }

        private void Explode()
        {
            Destroy(gameObject);
        }

        public void OnDestroy()
        {
            activeRockets.Remove(this);
        }
    }
}