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

using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using System;
using UnityEngine;

namespace GPhys.Types.Objects
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public class CombineBall : MonoBehaviour
    {
        private static AudioClip[] _cbslipClips;
        internal static AudioClip[] cbslip => _cbslipClips ??= new AudioClip[]
        {
            GSounds.Get("energy_sing_flyby1"),
            GSounds.Get("energy_sing_flyby2"),
        };
        private static AudioClip[] _cbhitClips;
        internal static AudioClip[] cbhit => _cbhitClips ??= new AudioClip[]
        {
            GSounds.Get("energy_bounce1"),
            GSounds.Get("energy_bounce2"),
        };
        private static AudioClip[] _cbkillClips;
        internal static AudioClip[] cbkill => _cbkillClips ??= new AudioClip[]
        {
            GSounds.Get("energy_disintegrate4"),
            GSounds.Get("energy_disintegrate5"),
        };

        private const float HU = HL2FXLibrary.HU;
        internal const float LaunchSpeed = 1000f * HU;
        private const float NpcBallDamage = 15f; // sk_npc_dmg_combineball

        public string explosionType = "combineball";
        public float radius = 1.0f;
        public float mass = 150f;
        public float lifetime = 4.0f;
        public int maxBounces = 0; // 0 bounces until the lifetime runs out
        public float minBounceInterval = 0.25f;
        public float speed = 8f;

        public Rigidbody rb;
        private int bounceCount = 0;
        private float lastBounceTime = -1f;
        private float explodeTime;
        private bool exploded = false;
        private bool dying;
        private bool struckEntity;
        private float nextDamageTime;
        private float nextWhizTime;
        private Vector3 lastVelocity;

        public AudioClip[] slip;
        public AudioClip[] hit;
        public AudioClip[] kill;

        public Material murderMaterial;

        public string Owner;
        internal bool SourceNpcOwner { get; private set; }
        internal int SourceBallState { get; set; } = 2;
        internal bool Cosmetic { get; private set; }
        private GNPC ownerNpc;
        private string ownerClass;
        private bool mortar;

        internal void SetNpcOwner(GNPC npc)
        {
            SourceNpcOwner = true;
            ownerNpc = npc;
            ownerClass = npc.NpcClass;
            Owner = npc.name;
        }

        // the mortar synth lobs these, so they drop and still go off like a shell.
        internal void MakeMortar(GNPC npc)
        {
            SetNpcOwner(npc);
            mortar = true;
            explosionType = "mortarball";
            maxBounces = 8;
            lifetime = 4f;
            explodeTime = Time.time + lifetime;
            rb.useGravity = true;
        }

        internal void StartCosmetic(Vector3 launchVelocity)
        {
            Cosmetic = true;
            lifetime = 2f;
            explodeTime = Time.time + lifetime;
            lastVelocity = launchVelocity;
            speed = launchVelocity.magnitude;
            rb.isKinematic = true;
            GetComponent<SphereCollider>().enabled = false;
        }

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.useGravity = false;
            rb.mass = mass;
            rb.linearDamping = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            gameObject.AddComponent<Billboard>();
        }

        void OnEnable()
        {
            explodeTime = Time.time + lifetime;
            bounceCount = 0;
            lastBounceTime = -1f;
            exploded = dying = struckEntity = false;
        }

        void Start()
        {
            if (Cosmetic) return;
            if (lastVelocity == Vector3.zero) Launch(transform.forward, speed);
            // HL2COLLISION_GROUP_COMBINE_BALL: only a ball an npc fired can touch the player.
            if (!SourceNpcOwner && GTPlayer.Instance)
            {
                var own = GetComponent<Collider>();
                foreach (var part in GTPlayer.Instance.transform.root.GetComponentsInChildren<Collider>(true))
                    Physics.IgnoreCollision(own, part);
            }
        }

        private void FixedUpdate()
        {
            if (exploded) return;
            if (Cosmetic)
            {
                MoveCosmetic();
                return;
            }
            // nothing slows these down.
            if (!mortar)
            {
                if (rb.velocity.sqrMagnitude < .01f) rb.velocity = -lastVelocity;
                rb.velocity = rb.velocity.normalized * speed;
            }
            lastVelocity = rb.velocity;
        }

        private void MoveCosmetic()
        {
            Vector3 step = lastVelocity * Time.fixedDeltaTime;
            if (step.sqrMagnitude <= 0f) return;
            if (Physics.SphereCast(transform.position, radius * .15f, step.normalized, out var hitInfo, step.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !hitInfo.rigidbody &&
                !hitInfo.collider.GetComponentInParent<GNPC>())
            {
                transform.position = hitInfo.point + hitInfo.normal * (radius * .16f);
                lastVelocity = Vector3.Reflect(lastVelocity, hitInfo.normal);
                BounceEffects(hitInfo.point, hitInfo.normal);
                CountBounce(hitInfo.point);
            }
            else
            {
                transform.position += step;
            }
        }

        void Update()
        {
            if (exploded) return;
            if (Time.time >= explodeTime)
            {
                Explode();
                return;
            }
            Whiz();
        }

        // WhizSoundThink: only when its heading at you and about to pass within 200 units.
        private void Whiz()
        {
            if (Time.time < nextWhizTime || slip == null || slip.Length == 0) return;
            var player = GTPlayer.Instance;
            if (!player || !player.headCollider) return;
            Vector3 toPlayer = player.headCollider.transform.position - transform.position;
            if (toPlayer.sqrMagnitude > 200f * HU * (200f * HU) ||
                Vector3.Dot(toPlayer.normalized, lastVelocity.normalized) <= 0f) return;
            nextWhizTime = Time.time + .5f;
            slip.PlayClipsAtPoint(transform.position);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (exploded || Cosmetic) return;

            var contact = collision.GetContact(0);
            if (!mortar) speed = Mathf.Max(speed, lastVelocity.magnitude);

            var player = GTPlayer.Instance;
            if (player && collision.collider.transform.root == player.transform.root)
            {
                HitPlayer(collision.collider, contact);
                return;
            }

            var npc = collision.collider.GetComponentInParent<GNPC>();
            if (npc && !npc.IsDead)
            {
                HitNpc(npc, contact);
                return;
            }

            var ragdoll = collision.collider.GetComponentInParent<Ragdoll>();
            if (ragdoll && !mortar)
            {
                DissolveRagdoll(ragdoll, contact.point);
                KeepGoing();
                return;
            }

            // a loose prop gets shoved out of the way, anything solid sends it back.
            if (collision.rigidbody && !collision.rigidbody.isKinematic && rb.velocity.sqrMagnitude > .01f)
                SetDirection(rb.velocity);
            else
                Bounce(contact.normal);

            BounceEffects(contact.point, contact.normal);
            CountBounce(contact.point);
        }

        private void HitPlayer(Collider part, ContactPoint contact)
        {
            if (!SourceNpcOwner)
            {
                Physics.IgnoreCollision(GetComponent<Collider>(), part);
                KeepGoing();
                return;
            }
            if (mortar)
            {
                hit.PlayClipsAtPoint(contact.point);
                GTHealth.Instance?.Damage(9999f, GTHealth.DamageType.EnergyBeam, Owner);
                Explode();
                return;
            }
            if (Time.time >= nextDamageTime)
            {
                nextDamageTime = Time.time + .1f;
                kill.PlayClipsAtPoint(contact.point);
                GTHealth.Instance?.Damage(NpcBallDamage, GTHealth.DamageType.EnergyBeam, Owner);
            }
            Bounce(contact.normal);
        }

        private void HitNpc(GNPC npc, ContactPoint contact)
        {
            // goes boom without the kill
            if (npc is Strider || npc is not Hunter && npc.maxHealth > 250f)
            {
                Explode();
                return;
            }
            if (Likes(npc))
            {
                Bounce(contact.normal);
                return;
            }

            struckEntity = true;
            kill.PlayClipsAtPoint(contact.point);
            npc.fizzleWhenDead = true;
            npc.fizzleVelocity = lastVelocity;
            npc.TakeDamage(9999f, Owner);

            if (npc is Hunter) Explode();
            else KeepGoing();
        }

        private void DissolveRagdoll(Ragdoll ragdoll, Vector3 point)
        {
            var body = ragdoll.gameObject;
            var net = ragdoll.GetComponentInParent<NetworkedObject>();
            if (FizzleManager.IsFizzling(body) || net && !net.isMine) return;
            struckEntity = true;
            kill.PlayClipsAtPoint(point);
            foreach (var bone in body.GetComponentsInChildren<Rigidbody>())
            {
                bone.useGravity = false;
                if (!bone.isKinematic) bone.velocity = lastVelocity * .5f;
            }
            FizzleManager.Instance.FizzleObject(body, 1.5f);
        }

        // whoever fired it doesn't get to burn their own side.
        private bool Likes(GNPC npc)
        {
            if (npc == ownerNpc) return true;
            return SourceNpcOwner ? npc.NpcClass == ownerClass
                : string.Equals(npc.NpcClass, "Friendly", StringComparison.OrdinalIgnoreCase);
        }

        private void KeepGoing() => rb.velocity = lastVelocity;

        private void SetDirection(Vector3 direction)
        {
            lastVelocity = direction.normalized * speed;
            rb.velocity = lastVelocity;
        }

        private void Bounce(Vector3 normal)
        {
            Vector3 way = lastVelocity;
            if (Vector3.Dot(way, normal) < 0f) way = Vector3.Reflect(way, normal);
            SetDirection(way);
        }

        private void BounceEffects(Vector3 point, Vector3 normal)
        {
            hit.PlayClipsAtPoint(point);
            if (HL2FXLibrary.Ready)
            {
                HL2FXLibrary.Instance.CombineBallBounce(point + normal * HU, normal);
            }
            else if (Plugin.Instance.GunshipMachineProjectile_FleshHit != null)
            {
                Destroy(Instantiate(Plugin.Instance.GunshipMachineProjectile_FleshHit, point, Quaternion.LookRotation(normal)), 5f);
            }
        }

        private void CountBounce(Vector3 point)
        {
            if (Time.time - lastBounceTime < minBounceInterval) return;
            lastBounceTime = Time.time;
            nextWhizTime = 0f;
            if (!mortar) DeflectTowardEnemy(point);

            bounceCount++;
            if (maxBounces > 0 && bounceCount >= maxBounces && !dying)
            {
                dying = true;
                explodeTime = Time.time + .5f;
            }
        }

        // once it has eaten somebody it hunts for the next one, before that it only helps your aim a little.
        private void DeflectTowardEnemy(Vector3 start)
        {
            const float SeekRadius = 512f * HU, AssistRange = 2048f * HU, AssistDot = .966f;
            Vector3 way = lastVelocity.normalized;
            float best = float.MaxValue;
            Vector3 target = default;

            void Consider(Vector3 center)
            {
                Vector3 delta = center - start;
                float distance = delta.magnitude;
                float dot = Vector3.Dot(delta.normalized, way);
                if (distance >= best || (struckEntity ? distance > SeekRadius || dot <= 0f : distance > AssistRange || dot <= AssistDot)) return;
                best = distance;
                target = center;
            }

            foreach (var npc in GNPC.FindTargets())
                if (!npc.IsDead && npc.CanBeTargeted && npc is not Strider && !Likes(npc) && CanReach(npc))
                    Consider(npc.WorldSpaceCenter());
            var player = GTPlayer.Instance;
            if (SourceNpcOwner && player && player.headCollider) Consider(player.headCollider.transform.position);
            if (best == float.MaxValue) return;

            lastVelocity = (target - start).normalized * speed;
            if (!Cosmetic) rb.velocity = lastVelocity;
        }

        private bool CanReach(GNPC npc)
        {
            if (SourceNpcOwner) return true;
            Vector3 from = transform.position;
            foreach (var blocker in Physics.RaycastAll(from, npc.WorldSpaceCenter() - from,
                Vector3.Distance(from, npc.WorldSpaceCenter()), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var other = blocker.collider.transform;
                if (!other.IsChildOf(transform) && !other.IsChildOf(npc.transform) &&
                    !(GTPlayer.Instance && other.root == GTPlayer.Instance.transform.root)) return false;
            }
            return true;
        }

        public void Explode()
        {
            if (exploded) return;
            exploded = true;

            var lib = ExplosionLibrary.Instance;
            if (lib != null) lib.Explode(lib.GetExplosionData(explosionType), transform.position, mortar ? ownerNpc : null, !Cosmetic);

            rb.isKinematic = true;
            GetComponent<Collider>().enabled = false;
            foreach (var part in GetComponentsInChildren<Renderer>()) part.enabled = false;
            Destroy(gameObject, 0.1f);
        }

        public void Launch(Vector3 direction, float launchSpeed)
        {
            speed = launchSpeed;
            SetDirection(direction);
            explodeTime = Time.time + lifetime;
        }
    }
}
