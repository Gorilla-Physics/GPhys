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

using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public sealed class RetroHeadcrab : GNPC
    {
        private enum Activity { Idle, Walk, Run, Leap, Recover, Flinch, Dead }

        private const float Unit = .019f;
        private const float WalkSpeed = 10.807f * Unit * 30f / 34f;
        private const float RunSpeed = 46.85428f * Unit * 30f / 28f;
        private const float AttackRange = 256f * Unit;
        private const string AudioPath = "assets/bundledassets/gphys/audio/headcrab/retro/";

        private readonly Collider[] contacts = new Collider[24];
        private readonly RaycastHit[] sight = new RaycastHit[24];
        private NavMeshAgent agent;
        private Rigidbody body;
        private Collider hull;
        private Animator animator;
        private AudioSource voice;
        private Transform enemy;
        private Activity activity;
        private float nextSearch, nextPath, nextAttack, nextIdle, recoverAt, launchedAt;
        private bool airborne, biteArmed, landed;
        private string sequence;
        private AudioClip[] idle, alert, pain, attacks, deaths;
        private AudioClip bite;

        public override string NpcClass => "Xen-Headcrab";
        public override Vector3 EyePosition() => transform.position + Vector3.up * (20f * Unit);
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * (6f * Unit);
        public override Color GetBloodColor() => new(.55f, .65f, .08f);
        public override string GetCurrentState() => activity.ToString();

        public override void HandleForceChangeState(string newState)
        {
            if (!canThink || IsDead || airborne || !System.Enum.TryParse<Activity>(newState, true, out var requested)) return;
            if (requested == Activity.Leap && Grounded())
                BeginLeap(enemy ? AimAt(enemy) : transform.position + transform.forward * 2f);
            else if (requested is Activity.Idle or Activity.Walk or Activity.Run)
                SetGroundActivity(requested);
        }

        protected override void HandleStateChange() =>
            Play(activity == Activity.Walk ? "walk" : activity == Activity.Run ? "run" : "idle1");

        protected override void InitializeGNPC()
        {
            maxHealth = 10f;
            deathCreatesRagdoll = false;
            agent = GetComponent<NavMeshAgent>();
            hull = GetComponent<Collider>();
            animator = GetComponentInChildren<Animator>();
            voice = GetComponent<AudioSource>();
            body = GetComponent<Rigidbody>();
            if (!body) body = gameObject.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.mass = 8f;
            agent.enabled = false;
            agent.radius = 12f * Unit;
            agent.height = 24f * Unit;
            agent.acceleration = 8f;
            agent.stoppingDistance = .2f;
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            body.isKinematic = true;
            body.useGravity = true;
            GibType = "AlienGib";
            LoadSounds();
            Play("idle1");
            base.InitializeGNPC();
            if (Grounded()) BindAgent();
            else Fall();
        }



        private void LoadSounds()
        {
            AudioClip[] Group(string name, int count)
            {
                var clips = new AudioClip[count];
                for (int i = 0; i < count; i++) clips[i] = Plugin.Instance.LoadAsset<AudioClip>($"{AudioPath}hc_{name}{i + 1}.wav");
                return clips;
            }
            idle = Group("idle", 3);
            alert = Group("alert", 1);
            pain = Group("pain", 3);
            attacks = Group("attack", 3);
            deaths = Group("die", 2);
            bite = Plugin.Instance.LoadAsset<AudioClip>(AudioPath + "hc_headbite.wav");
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
            (!target.TryGetComponent<GNPC>(out var npc) || (npc is not (RetroHeadcrab or Headcrab) &&
                !npc.NpcClass.StartsWith("Xen-Headcrab", System.StringComparison.OrdinalIgnoreCase)));

        public override bool CanSee(Transform target)
        {
            if (!target) return false;
            var direction = AimAt(target) - EyePosition();
            int count = Physics.RaycastNonAlloc(EyePosition(), direction.normalized, sight, direction.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float first = direction.magnitude;
            bool clear = true;
            for (int i = 0; i < count; i++)
            {
                var hit = sight[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(transform) || hit.distance >= first) continue;
                first = hit.distance;
                clear = AGrunt.HitTarget(hit.collider) == target || hit.collider.transform.IsChildOf(target);
            }
            return clear && count < sight.Length;
        }

        private static Vector3 AimAt(Transform target) =>
            target.TryGetComponent<GNPC>(out var npc) ? npc.EyePosition() : target.position;

        public override Transform Look()
        {
            Transform best = null;
            float distance = 18f * 18f;
            Consider(GlobalGorillaTransform);
            foreach (var head in RetroPlayerTargets.RemoteHeads()) Consider(head);
            foreach (var candidate in GNPC.TargetableNPCs)
                if (candidate && candidate != this) Consider(candidate.transform);
            return best;

            void Consider(Transform candidate)
            {
                if (!Hostile(candidate)) return;
                var offset = AimAt(candidate) - EyePosition();
                if (offset.sqrMagnitude >= distance || Vector3.Dot(transform.forward, offset.normalized) < .5f || !CanSee(candidate)) return;
                best = candidate;
                distance = offset.sqrMagnitude;
            }
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            if (airborne || Time.time < recoverAt) return;
            if (!Grounded()) { Fall(); return; }
            BindAgent();
            if (Time.time >= nextSearch)
            {
                nextSearch = Time.time + .25f;
                if (!Hostile(enemy) || (enemy.position - transform.position).sqrMagnitude > 22f * 22f)
                {
                    enemy = Look();
                    if (enemy) PlaySound(alert);
                }
            }

            if (!enemy)
            {
                StopPath();
                SetGroundActivity(Activity.Idle);
                if (Time.time >= nextIdle)
                {
                    nextIdle = Time.time + Random.Range(5f, 11f);
                    PlaySound(idle);
                    Play("idle" + Random.Range(1, 4), true);
                }
                return;
            }

            var offset = AimAt(enemy) - transform.position;
            if (Time.time >= nextAttack && offset.sqrMagnitude <= AttackRange * AttackRange && CanSee(enemy))
            {
                StopPath();
                SetGroundActivity(Activity.Idle);
                if (Vector3.Dot(transform.forward, offset.normalized) >= .65f || (offset.x * offset.x + offset.z * offset.z) < .04f)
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
            Vector3 direction = walking ? agent.desiredVelocity : enemy ? enemy.position - transform.position : Vector3.zero;
            direction.y = 0;
            if (!possessed && direction.sqrMagnitude > .0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                    (walking ? 70f : 140f) * Time.deltaTime);
            SetGroundActivity(walking ? (agent.speed == RunSpeed ? Activity.Run : Activity.Walk) : Activity.Idle);
        }

        internal static Vector3 LeapVelocity(Vector3 origin, Vector3 target, float gravity)
        {
            gravity = Mathf.Max(gravity, .1f);
            var offset = target - origin;
            float verticalSpeed = Mathf.Sqrt(2f * gravity * Mathf.Max(16f * Unit, offset.y));
            offset.y = 0f;
            var velocity = offset * (gravity / verticalSpeed) + Vector3.up * verticalSpeed;
            return Vector3.ClampMagnitude(velocity, 650f * Unit);
        }

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => Time.time < recoverAt;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;
        protected internal override bool PossessedMoveExternally => airborne;
        protected internal override bool TryPossessedJump(Vector3 direction) => UsePossessedAbility(direction, false);
        protected internal override float PossessedAttackInterval => 1.1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || airborne || !body || !agent || Time.time < recoverAt) return false;
            BeginLeap(PossessionAimPoint(aim, 4f));
            return true;
        }

        private void BeginLeap(Vector3 point)
        {
            PlaySound(attacks[0]);
            Play(Random.Range(0, 3) switch { 1 => "jump_variation1", 2 => "jump_variation2", _ => "jump" }, true);
            activity = Activity.Leap;
            Fall();
            body.position += Vector3.up * Unit;
            body.linearVelocity = LeapVelocity(body.position, point, -Physics.gravity.y);
            int attackCall = Random.Range(0, attacks.Length);
            if (attackCall > 0) PlaySound(attacks[attackCall]);
            biteArmed = true;
            nextAttack = Time.time + 2f;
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
                int count = Physics.OverlapSphereNonAlloc(hull.bounds.center, .24f, contacts,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
                for (int i = 0; i < count && biteArmed; i++) TryBite(contacts[i]);
            }
            bool touchingGround = landed || (body.IsSleeping() && Grounded(.1f));
            landed = false;
            if (Time.time - launchedAt < .1f || body.linearVelocity.y > .1f || !touchingGround) return;
            biteArmed = false;
            Vector3 momentum = body.linearVelocity;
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
            if ((canThink || isBeingMindControlled) && biteArmed) TryBite(collision.collider);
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

        private void TryBite(Collider hit)
        {
            if (!hit || hit.transform.IsChildOf(transform)) return;
            var target = hit.GetComponentInParent<GNPC>();
            if (target && Hostile(target.transform))
                target.TakeDamage(10f, DamageType.Slash, "Retro Headcrab");
            else if (!RetroPlayerTargets.DamageHit(hit, 10f, DamageType.Slash, "Retro Headcrab", this)) return;
            biteArmed = false;
            PlaySound(bite);
        }

        public override void TakeDamage(float damage, DamageType type)
        {
            if (type != DamageType.Acid) base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal)
        {
            if (type != DamageType.Acid) base.TakeDamage(damage, type, point, normal);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || CurrentHealth <= 0f) return;
            PlaySound(pain);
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
            PlaySound(deaths);
            Play("dieback", true);
        }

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
            if (clip == sequence && !restart) return;
            sequence = clip;
            animator.CrossFadeInFixedTime("Base Layer." + clip, .075f, 0, 0f);
        }

        private void PlaySound(AudioClip[] group) => PlaySound(group[Random.Range(0, group.Length)]);
        private void PlaySound(AudioClip clip) { if (voice && clip) voice.PlayOneShot(clip); }
    }
}
