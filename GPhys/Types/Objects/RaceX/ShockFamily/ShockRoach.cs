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
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.ShockFamily
{
    public sealed class Shockroach : GNPC
    {
        private enum Activity { Idle, Walk, Run, Leap, Recover, Flinch, Dead }

        internal const float Unit = .019f;

        internal const float WalkSpeed = 10.487f * Unit * 30f / 20f;      
        internal const float RunSpeed = 10.487f * Unit * 50f / 20f;        

        private const float AttackRange = 256f * Unit;
        private const float AttackDot = .65f;
        private const float MinLeapHeight = 16f * Unit;
        private const float MaxLeapSpeed = 650f * Unit;
        private const float AttackCooldown = 2f;

        private const float HullRadius = 12f * Unit;
        private const float EyeHeight = 20f * Unit;
        private const float CentreHeight = 6f * Unit;

        internal const float Health = 10f;
        internal const float BiteDamage = 10f;
        internal const float Lifespan = 30f;
        private const string Attacker = "Shock Roach";

        private const float BirthGrace = 2f;
        private const float SettleTime = .2f;

        private const string AudioPath = "assets/bundledassets/gphys/audio/shockroach/";

        private readonly Collider[] contacts = new Collider[16];

        private NavMeshAgent agent;
        private Collider hull;
        private Animator animator;
        private AudioSource voice;
        private Rigidbody body;
        private Transform enemy;
        private Activity activity;
        private string sequence;
        private AudioClip bite;

        private float nextSearch, nextPath, nextAttack, nextIdle, recoverAt, launchedAt;
        private float birthTime;
        private bool airborne, biteArmed, landed, roachSolid;

        public override string NpcClass => "Race-X";
        public override string GetCurrentState() => activity.ToString();
        public override Vector3 EyePosition() => transform.position + Vector3.up * EyeHeight;
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * CentreHeight;
        public override Color GetBloodColor() => new(.55f, .65f, .08f);
        public override Vector3 GetHullMins() => new(-HullRadius, 0f, -HullRadius);
        public override Vector3 GetHullMaxs() => new(HullRadius, 4f * Unit, HullRadius);

        internal float Age => Time.time - birthTime;

        protected override void InitializeGNPC()
        {
            maxHealth = Health;
            deathCreatesRagdoll = false;
            birthTime = Time.time;

            agent = GetComponent<NavMeshAgent>();
            hull = GetComponent<Collider>();
            animator = GetComponentInChildren<Animator>();
            voice = GetComponent<AudioSource>();
            body = GetComponent<Rigidbody>();
            if (!body) body = gameObject.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.mass = 6f;
            body.isKinematic = true;
            body.useGravity = true;

            agent.enabled = false;
            agent.radius = HullRadius;
            agent.height = 20f * Unit;
            agent.acceleration = 8f;
            agent.stoppingDistance = .2f;
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var relay = animator.GetComponent<AnimSoundRelay>();
            if (!relay) relay = animator.gameObject.AddComponent<AnimSoundRelay>();
            relay.owner = this;

            GibType = null;
            bite = Plugin.Instance.LoadAsset<AudioClip>(AudioPath + "shock_bite.wav");

            Play("idle1");
            base.InitializeGNPC();
            if (Grounded()) BindAgent();
            else Fall();
        }

        internal sealed class AnimSoundRelay : MonoBehaviour
        {
            internal Shockroach owner;

            private void PlayAnimSound(string sound)
            {
                if (owner) owner.OnAnimSound(sound);
            }
        }

        internal void OnAnimSound(string sound)
        {
            if (string.IsNullOrEmpty(sound) || !voice) return;
            var clip = Plugin.Instance.LoadAsset<AudioClip>(AudioPath + sound + ".wav");
            if (clip) voice.PlayOneShot(clip);
        }

        private bool OnMesh => agent.enabled && agent.isOnNavMesh;

        private bool BindAgent()
        {
            if (OnMesh) return true;
            if (!NavMesh.SamplePosition(transform.position, out var point, .3f, NavMesh.AllAreas) ||
                Mathf.Abs(point.position.y - transform.position.y) > .13f) return false;
            agent.enabled = true;
            if (agent.Warp(point.position)) return true;
            agent.enabled = false;
            return false;
        }

        private bool Grounded(float rayLength = .18f) => Physics.Raycast(transform.position + Vector3.up * .08f,
            Vector3.down, out var hit, rayLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && hit.normal.y > .55f && !hit.collider.transform.IsChildOf(transform);

        private static bool Hostile(Transform target) => AGrunt.IsAlive(target) &&
            (!target.TryGetComponent<GNPC>(out var npc)
                ? RetroPlayerTargets.IsPlayer(target)
                : !IsShockFamily(npc));

        private static readonly string[] ShockFamily =
            { "Shockroach", "ShockRoach", "ClassicShockRoach", "ShockTrooper"};

        private static bool IsShockFamily(GNPC npc)
        {
            string name = npc.GetType().Name;
            foreach (string kin in ShockFamily)
                if (string.Equals(name, kin, StringComparison.Ordinal)) return true;
            return false;
        }

        private static Vector3 AimAt(Transform target) =>
            target.TryGetComponent<GNPC>(out var npc) ? npc.WorldSpaceCenter() : target.position;

        public override bool CanSee(Transform target)
        {
            if (!target) return false;
            var delta = AimAt(target) - EyePosition();
            return !Physics.Raycast(EyePosition(), delta.normalized, out var hit, delta.magnitude,
                       Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                   AGrunt.HitTarget(hit.collider) == target || hit.collider.transform.IsChildOf(target);
        }

        public override Transform Look()
        {
            Transform best = null;
            float score = 0f;
            Consider(GlobalGorillaTransform);
            foreach (var head in RetroPlayerTargets.RemoteHeads()) Consider(head);
            foreach (var candidate in GNPC.TargetableNPCs)
                if (candidate) Consider(candidate.transform);
            return best;

            void Consider(Transform candidate)
            {
                if (!candidate || !Hostile(candidate)) return;
                var delta = AimAt(candidate) - EyePosition();
                float priority = 22f - delta.magnitude;
                if (priority <= score || Vector3.Dot(transform.forward, delta.normalized) < .5f || !CanSee(candidate))
                    return;
                best = candidate;
                score = priority;
            }
        }

        protected override void Think()
        {
            SetNextThink(.1f);

            if (!roachSolid && Age >= BirthGrace)
            {
                roachSolid = true;
                if (hull) hull.enabled = true;
            }
            if (Age >= Lifespan && !IsDead)
            {
                ForceKill(Attacker);
                return;
            }

            if (airborne || Time.time < recoverAt) return;
            if (!Grounded()) { Fall(); return; }
            BindAgent();

            if (Time.time >= nextSearch)
            {
                nextSearch = Time.time + .25f;
                if (!Hostile(enemy) || (enemy.position - transform.position).sqrMagnitude > 22f * 22f)
                {
                    enemy = Look();
                    if (enemy) Play("angry", true);
                }
            }

            if (!enemy)
            {
                StopPath();
                SetGroundActivity(Activity.Idle);
                if (Time.time >= nextIdle)
                {
                    nextIdle = Time.time + Random.Range(5f, 11f);
                    Play("idle" + Random.Range(1, 4), true);
                }
                return;
            }

            if (Random.Range(0f, 5f) < .1f) Play("idle" + Random.Range(1, 4), true);

            var offset = AimAt(enemy) - transform.position;
            if (Time.time >= nextAttack && offset.sqrMagnitude <= AttackRange * AttackRange && CanSee(enemy))
            {
                StopPath();
                SetGroundActivity(Activity.Idle);
                if (Vector3.Dot(transform.forward, offset.normalized) >= AttackDot ||
                    (offset.x * offset.x + offset.z * offset.z) < .04f)
                    BeginLeap(AimAt(enemy));
                return;
            }

            if (OnMesh && Time.time >= nextPath)
            {
                nextPath = Time.time + .25f;
                bool close = offset.sqrMagnitude < 2.25f;
                agent.speed = close ? WalkSpeed : RunSpeed;
                if (NavMesh.SamplePosition(enemy.position, out var target, 2f, NavMesh.AllAreas))
                {
                    agent.isStopped = false;
                    agent.SetDestination(target.position);
                }
            }
        }

        protected override void Update()
        {
            if (IsNetworkReplica) return;
            base.Update();
            bool possessed = isBeingMindControlled;
            if ((!canThink && !possessed) || IsDead || airborne || Time.time < recoverAt) return;
            bool walking = OnMesh && !agent.isStopped && agent.velocity.sqrMagnitude > .005f;
            var direction = walking ? agent.desiredVelocity : enemy ? enemy.position - transform.position : Vector3.zero;
            direction.y = 0f;
            if (!possessed && direction.sqrMagnitude > .0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), (walking ? 30f : 90f) * Time.deltaTime);
            SetGroundActivity(walking ? agent.speed == RunSpeed ? Activity.Run : Activity.Walk : Activity.Idle);
        }

        internal static Vector3 LeapVelocity(Vector3 origin, Vector3 target, float gravity)
        {
            gravity = Mathf.Max(gravity, .1f);
            var offset = target - origin;
            float verticalSpeed = Mathf.Sqrt(2f * gravity * Mathf.Max(MinLeapHeight, offset.y));
            offset.y = 0f;
            var velocity = offset * (gravity / verticalSpeed) + Vector3.up * verticalSpeed;
            return Vector3.ClampMagnitude(velocity, MaxLeapSpeed);
        }

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => Time.time < recoverAt;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;
        protected internal override bool PossessedMoveExternally => airborne;
        protected internal override bool TryPossessedJump(Vector3 direction) => UsePossessedAbility(direction, false);
        protected internal override float PossessedAttackInterval => 1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || airborne || !body || !agent || Time.time < recoverAt) return false;
            BeginLeap(PossessionAimPoint(aim, 3f));
            return true;
        }

        private void BeginLeap(Vector3 point)
        {
            Play(Random.Range(0, 3) switch { 1 => "jump_variation1", 2 => "jump_variation2", _ => "jump" }, true);
            activity = Activity.Leap;
            Fall();
            body.position += Vector3.up * Unit;
            body.linearVelocity = LeapVelocity(body.position, point, -Physics.gravity.y);
            biteArmed = true;
            nextAttack = Time.time + AttackCooldown;
        }

        private void Fall()
        {
            StopPath();
            agent.enabled = false;
            body.isKinematic = false;
            airborne = true;
            landed = false;
            launchedAt = Time.time;
        }

        public override void FixedUpdate()
        {
            if (IsNetworkReplica) return;
            if (!airborne || IsDead) return;
            if (biteArmed && (canThink || isBeingMindControlled))
            {
                int count = Physics.OverlapSphereNonAlloc(hull.bounds.center, .22f, contacts,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                for (int i = 0; i < count && biteArmed; i++) LeapTouch(contacts[i]);
            }
            bool touchingGround = landed || (body.IsSleeping() && Grounded(.1f));
            landed = false;
            if (Time.time - launchedAt < .1f || body.linearVelocity.y > .1f || !touchingGround) return;
            biteArmed = false;
            var momentum = body.linearVelocity;
            if (!BindAgent()) return;

            airborne = false;
            body.isKinematic = true;
            agent.isStopped = false;
            agent.velocity = momentum;
            activity = Activity.Recover;
            recoverAt = Time.time + Random.Range(.1f, .5f);
            Play("idle1");
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsNetworkReplica) return;
            if (!airborne) return;
            if ((canThink || isBeingMindControlled) && biteArmed) LeapTouch(collision.collider);
            TrackGroundContact(collision);
        }

        private void OnCollisionStay(Collision collision)
        {
            if (IsNetworkReplica) return;
            if (airborne) TrackGroundContact(collision);
        }

        private void TrackGroundContact(Collision collision)
        {
            for (int i = 0; i < collision.contactCount; i++)
                if (collision.GetContact(i).normal.y > .55f) landed = true;
        }

        private void LeapTouch(Collider hit)
        {
            if (!hit || hit.transform.IsChildOf(transform)) return;

            var target = hit.GetComponentInParent<GNPC>();
            bool player = !target && RetroPlayerTargets.IsPlayer(hit.transform);

            if (player || (!target && GameBindings.IsPlayer(hit.gameObject)))
            {
                if (GiveShockRifle())
                {
                    biteArmed = false;
                    ForceKill(Attacker);
                    return;
                }
            }
            else if (!target || !Hostile(target.transform)) return;

            if (!airborne) return;

            if (target) target.TakeDamage(BiteDamage, DamageType.Slash, Attacker);
            else if (!RetroPlayerTargets.DamageHit(hit, BiteDamage, DamageType.Slash, Attacker)) return;

            biteArmed = false;
            if (voice && bite) voice.PlayOneShot(bite);
        }

        private static bool GiveShockRifle() => false;

        private bool Invulnerable(DamageType type) => type == DamageType.Acid || Age < BirthGrace;

        public override void TakeDamage(float damage, DamageType type)
        {
            if (!Invulnerable(type)) base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, DamageType type, string damager)
        {
            if (!Invulnerable(type)) base.TakeDamage(damage, type, damager);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal)
        {
            if (!Invulnerable(type)) base.TakeDamage(damage, type, point, normal);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal, string damager)
        {
            if (!Invulnerable(type)) base.TakeDamage(damage, type, point, normal, damager);
        }

        public override void Gib() => ForceKill(Attacker);

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || CurrentHealth <= 0f) return;
            if (airborne || !canThink) return;
            StopPath();
            activity = Activity.Flinch;
            recoverAt = Time.time + .3f;
            Play("flinch", true);
        }

        protected override void OnDie()
        {
            activity = Activity.Dead;
            biteArmed = false;
            StopPath();
            agent.enabled = false;
            Play("dieback", true);
        }

        public override void HandleForceChangeState(string newState)
        {
            if (!canThink || IsDead || !Enum.TryParse<Activity>(newState, true, out var requested)) return;
            if (requested == Activity.Leap && Grounded())
            {
                BeginLeap(enemy ? AimAt(enemy) : transform.position + transform.forward * 2f);
                return;
            }
            if (airborne) return;
            SetGroundActivity(requested);
        }

        protected override void HandleStateChange() =>
            Play(activity == Activity.Run ? "run" : activity == Activity.Walk ? "walk" : "idle1");

        private void StopPath()
        {
            if (!OnMesh || agent.isStopped) return;
            agent.ResetPath();
            agent.isStopped = true;
        }

        private void SetGroundActivity(Activity next)
        {
            if (activity == next) return;
            activity = next;
            HandleStateChange();
        }

        private void Play(string clip, bool restart = false)
        {
            if (!animator) return;
            if (clip == sequence && !restart) return;
            sequence = clip;
            animator.CrossFadeInFixedTime("Base Layer." + clip, .075f, 0, 0f);
        }

        internal static float ScriptDuration(string clip, float importedDuration) => clip.ToLowerInvariant() switch
        {
            "idle1" => 30f / 20f,
            "idle2" => 30f / 20f,
            "idle3" => 30f / 30f,
            "walk" => 20f / 30f,
            "run" => 20f / 50f,
            "angry" => 90f / 30f,
            "flinch" => 9f / 30f,
            "dieback" => 30f / 30f,
            "180_left" => 22f / 15f,
            "180_right" => 22f / 15f,
            "jump" => 30f / 30f,
            "jump_variation1" => 30f / 30f,
            "jump_variation2" => 30f / 30f,
            _ => importedDuration
        };

        internal static bool LoopingSequence(string clip) => clip.ToLowerInvariant()
            is "idle1" or "idle2" or "idle3" or "walk" or "run";
    }
}
