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
        public Rigidbody rb;

        private bool authoritative = true, waitForNetworkDetonation;
        private Vector3 launchVelocity, sentAim;
        private float nextAim;
        internal System.Action<Vector3> PublishAim;

        public bool isAuger = false;
        private float augerEndTime = 0f;
        private float explosionDelay = 12f;
        private float gracePeriodEnd = 0f;
        private bool isSolid = true;

        public float health = 500f;

        static readonly Color RocketTrailColor = new Color(0.65f, 0.65f, 0.65f);
        HL2FXLibrary.RocketTrail hl2Trail;

        public static List<Rocket> activeRockets = new List<Rocket>();

        private float augerStartTime = 0f;

        internal void Initialize(Vector3 velocity, bool authoritative, bool wait)
        {
            this.authoritative = authoritative;
            waitForNetworkDetonation = wait;
            launchVelocity = velocity;
            SetTarget(transform.position + velocity.normalized * 1000f);
        }

        bool npcMissile, ignited, laserOn, entityHit, striderHit;
        float igniteAt, lastLaserUpdate, unit;
        Vector3 laserStart, launchDirection;

        internal void LaunchNpcMissile(Vector3 direction, float hu)
        {
            npcMissile = true;
            unit = hu;
            speed = 1500 * hu;
            launchDirection = direction;
            igniteAt = Time.time + .3f;
            gracePeriodEnd = Time.time + .5f;
            Initialize((direction * 300 + Vector3.up * 128) * hu, true, false);
            rb.detectCollisions = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        internal void StopNpcGuidance() => laserOn = false;

        internal void GuideNpcMissile(Vector3 origin, Vector3 dot, bool entity, bool strider)
        {
            laserStart = origin;
            entityHit = entity;
            striderHit = strider;
            lastLaserUpdate = Time.time;
            laserOn = true;
            SetTarget(dot);
        }

        Vector3 NpcSeekPoint()
        {
            Vector3 beam = targetPosition - laserStart;
            Vector3 offset = rb.position - laserStart;
            if (entityHit || (offset.sqrMagnitude >= beam.sqrMagnitude &&
                Vector3.Distance(rb.position, targetPosition) > 512 * unit)) return targetPosition;
            Vector3 axis = beam.normalized;
            return laserStart + axis * (Vector3.Dot(offset, axis) + 256 * unit);
        }

        void AdvanceNpcMissile()
        {
            if (!ignited)
            {
                if (Time.time < igniteAt)
                {
                    rb.velocity += Vector3.down * (600 * unit * Time.fixedDeltaTime);
                    return;
                }
                ignited = true;
                rb.detectCollisions = true;
                rb.velocity = launchDirection * speed;
            }
            if (!laserOn || Time.time - lastLaserUpdate > .3f) return;
            Vector3 delta = NpcSeekPoint() - rb.position;
            float rate = striderHit && delta.magnitude <= 240 * unit ? .125f * 1.75f : .125f;
            float weight = 1 - Mathf.Pow(1 - rate, Time.fixedDeltaTime / .015f);
            Vector3 velocity = Vector3.Lerp(rb.velocity.normalized, delta.normalized, weight);
            if (velocity.sqrMagnitude < .000001f) velocity = delta.sqrMagnitude > 0 ? delta : rb.velocity;
            rb.velocity = velocity.normalized * speed;
            rb.rotation = Quaternion.LookRotation(rb.velocity);
        }

        public void Start()
        {
            rb = GetComponent<Rigidbody>();
            Vector3 direction = npcMissile ? launchDirection : (targetPosition - transform.position).normalized;
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = targetRotation;
            if (!npcMissile) StartCoroutine(SetRotationForASec());
            rb.velocity = launchVelocity.sqrMagnitude > 0f ? launchVelocity : direction * speed;
            activeRockets.Add(this);

            if (HL2FXLibrary.Ready)
            {
                var oldTrail = transform.Find("Missile Rocket/Fire Small");
                if (oldTrail) oldTrail.gameObject.SetActive(false);
                hl2Trail = HL2FXLibrary.Instance.CreateRocketTrail(transform);
                hl2Trail.opacity = 0.2f;
                hl2Trail.spawnRate = 100f;
                hl2Trail.particleLifetime = 0.5f;
                hl2Trail.startColor = RocketTrailColor;
                hl2Trail.endColor = Color.black;
                hl2Trail.startSize = 8f;
                hl2Trail.endSize = 32f;
                hl2Trail.spawnRadius = 4f;
                hl2Trail.minSpeed = 2f;
                hl2Trail.maxSpeed = 16f;
                hl2Trail.SetLifetime(999f);
            }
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

            if (npcMissile) AdvanceNpcMissile();
            else SeekThink();
        }

        public void SetTarget(Vector3 target)
        {
            targetPosition = target;
            hasTarget = true;
            if (PublishAim != null && Time.unscaledTime >= nextAim && (sentAim - target).sqrMagnitude > .04f)
            {
                nextAim = Time.unscaledTime + .1f;
                sentAim = target;
                PublishAim(target);
            }
        }

        public void TakeDamage(float damage)
        {
            if (!authoritative || Time.time < gracePeriodEnd)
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
            Log.Info("Rocket shot down!");
            EmitSound(transform.position, "shotdown");
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.RocketShotDown(transform.position);
            if (hl2Trail != null) hl2Trail.bDamaged = true;
            isAuger = true;
            augerEndTime = Time.time + 1.5f;
            augerStartTime = Time.time; 
        }

        private void AugerThink()
        {
            if (Time.time > augerEndTime)
            {
                Explode();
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
            if (waitForNetworkDetonation) return;
            if (hl2Trail != null) { hl2Trail.SetLifetime(0.1f); hl2Trail = null; }
            if (TryGetComponent<ExplosiveObject>(out var explosive)) explosive.Explode();
            else Destroy(gameObject);
        }

        public void OnDestroy()
        {
            if (hl2Trail != null) { hl2Trail.Remove(); hl2Trail = null; }
            activeRockets.Remove(this);
        }
    }
}