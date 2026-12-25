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
using System.Collections.Generic;
using GPhys.Abstracts;
using GPhys.Types.Maps.GoldSrc;
using GPhys.Types.Objects.RaceX.ShockFamily;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.PitFamily
{
    public sealed class PitDrone : GNPC
    {
        internal const float Unit = .019f;

        internal const float WalkSpeed = 69.562f * Unit * 30f / 50f;          
        internal const float GallopSpeed = 83.938f * Unit * 30f / 30f;      
        internal const float RunSpeed = 136.986f * Unit * 50f / 24f;           

        private const float MeleeRange = 64f * Unit;
        private const float SpitMinRange = 128f * Unit;
        private const float SpitMaxRange = 784f * Unit;
        private const float SpitMaxRise = 256f * Unit;
        private const float SpitMovingCutoff = 512f * Unit;
        private const float SprintDistance = 256f * Unit;
        private const float MeleeTraceRange = 70f * Unit;

        internal const float Health = 40f;
        internal const float BiteDamage = 25f;
        internal const float WhipDamage = 35f;
        internal const float SpitDamage = 10f;

        private const int WeaponEmpty = 0;
        private const int WeaponFull = 1;
        private const int WeaponOne = 6;
        private const int MaxAmmo = 6;

        private const float IdleTime = 60f / 30f;
        private const float Idle2Time = 120f / 30f;
        private const float BiteTime = 28f / 25f;
        private const float WhipTime = 60f / 30f;
        private const float RangeTime = 41f / 30f;
        private const float ReloadTime = 16f / 13f;
        private const float JumpTime = 42f / 30f;
        private const float FlinchSmallTime = 7f / 30f;
        private const float FlinchBigTime = 16f / 30f;
        private const float EatTime = 120f / 30f;
        private const float DieTime = 30f / 30f;
        private const float Die2Time = 40f / 30f;
        private const float CounterJumpTime = 30f / 17f;

        private const float BiteImpact = 12f / 25f;             
        private const float BiteImpactSecond = 14f / 25f;       
        private const float WhipImpact = 13f / 30f;       
        private const float WhipImpactSecond = 24f / 30f;
        private const float SpitEvent = 11f / 30f;        
        private const float ReloadEvent = 14f / 13f;      
        private const float HopEvent = 11f / 30f;         

        internal static float ScriptDuration(string clip, float importedDuration) => clip.ToLowerInvariant() switch
        {
            "idle" => IdleTime,
            "idle_2" => Idle2Time,
            "walk" => 50f / 30f,
            "gallop" => 30f / 30f,
            "run" => 24f / 50f,
            "jump" => JumpTime,
            "jump_over_counter" => CounterJumpTime,
            "flinchs" => FlinchSmallTime,
            "flinchb" => FlinchBigTime,
            "turnleft" => 20f / 30f,
            "turnright" => 20f / 30f,
            "bite" => BiteTime,
            "whip" => WhipTime,
            "range" => RangeTime,
            "eat" => EatTime,
            "reload" => ReloadTime,
            "die" => DieTime,
            "die1" => DieTime,
            "die2" => Die2Time,
            _ => importedDuration
        };

        internal static bool LoopingSequence(string clip) => clip.ToLowerInvariant()
            is "idle" or "idle_2" or "walk" or "gallop" or "run" or "eat";

        private const string SoundFolder = "assets/bundledassets/gphys/audio/pitdrone/";
        private const string WeaponFolder = "assets/bundledassets/gphys/audio/weapons/";
        private const string BullsquidFolder = "assets/bundledassets/gphys/audio/bullsquid/";
        private const string CommonFolder = "assets/bundledassets/gphys/audio/common/";
        private static readonly Dictionary<string, AudioClip> sounds = new();

        private enum Activity
        {
            Idle, Walk, Gallop, Run,
            Spit, Bite, TailWhip, Reload,
            Hurt, HurtHop, Sniff, Eat, Wallow,
            CounterJump, Dead
        }

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private readonly Renderer[] horns = new Renderer[MaxAmmo + 1];

        private NavMeshAgent agent;
        private Animator animator;
        private AudioSource voice;
        private Transform enemy, attackTarget;
        private Vector3? food, feedingOrigin;
        private Activity activity;
        private string sequence;

        private float nextLook, nextPath, nextIdle, baseOffset;
        private float actionEnd, eventAt, secondEventAt, hopAt, throwAt;
        private bool eventPending, secondEventPending, inCover;

        private float nextSpikeTime;
        private float lastHurtTime = -100f;
        private float nextEatTime;

        private int ammoLoaded = MaxAmmo;

        private bool carriesSpikes = true;

        internal bool IsMapPrisoner { get; private set; }
        internal bool MapAIEnabled { get; private set; } = true;
        private bool CanAct => canThink && MapAIEnabled && !IsMapPrisoner && !IsDead;
        private bool OnMesh => agent && agent.enabled && agent.isOnNavMesh;
        private bool Moving => OnMesh && !agent.isStopped && agent.velocity.sqrMagnitude > .04f;

        public override string NpcClass => "Race-X";
        public override string GetCurrentState() => activity.ToString();
        public override Vector3 EyePosition() => transform.position + Vector3.up * (40f * Unit);
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * (24f * Unit);
        public override Color GetBloodColor() => new(.33f, .55f, .07f);
        public override Vector3 GetHullMins() => new(-16f * Unit, 0f, -16f * Unit);
        public override Vector3 GetHullMaxs() => new(16f * Unit, 48f * Unit, 16f * Unit);

        internal int AmmoLoaded => ammoLoaded;

        internal void ConfigureMap(bool prisoner)
        {
            IsMapPrisoner = prisoner;
            isDangerous = !prisoner;
        }

        internal void SetMapAI(bool enabled)
        {
            MapAIEnabled = enabled;
            if (!enabled) InterruptMapCombat();
            else nextLook = 0f;
        }

        internal void InterruptMapCombat()
        {
            enemy = attackTarget = null;
            food = feedingOrigin = null;
            eventPending = secondEventPending = false;
            actionEnd = throwAt = hopAt = 0f;
            inCover = false;
            activity = Activity.Idle;
            sequence = null;
            if (agent)
            {
                Stop();
                agent.baseOffset = baseOffset;
            }
        }

        internal void SetInitialAmmo(int initialAmmo)
        {
            if (initialAmmo == -1)
            {
                carriesSpikes = true;
                ammoLoaded = MaxAmmo;
                SetWeaponBodygroup(WeaponFull);
            }
            else if (initialAmmo <= 0)
            {
                carriesSpikes = false;
                ammoLoaded = 0;
                SetWeaponBodygroup(WeaponEmpty);
            }
            else
            {
                carriesSpikes = true;
                ammoLoaded = Mathf.Clamp(initialAmmo, 1, MaxAmmo);
                SetWeaponBodygroup(WeaponOne + 1 - ammoLoaded);
            }
        }

        protected override void InitializeGNPC()
        {
            maxHealth = Health;
            isDangerous = !IsMapPrisoner;
            deathCreatesRagdoll = false;

            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            voice = GetComponent<AudioSource>();
            if (animator) animator.applyRootMotion = false;
            if (agent)
            {
                agent.updateRotation = false;
                agent.autoTraverseOffMeshLink = false;
                agent.acceleration = 12f;
                baseOffset = agent.baseOffset;
            }

            FindHorns();
            SetInitialAmmo(-1);

            nextSpikeTime = Time.time;
            nextEatTime = Time.time;

            PitDroneSpike.Precache();
            GibType = "PitDroneGibs";

            Play("idle");
            base.InitializeGNPC();
        }

        private void FindHorns()
        {
            foreach (var surface in GetComponentsInChildren<Renderer>(true))
            {
                string name = surface.gameObject.name;
                if (!name.StartsWith("pit_drone_horns", StringComparison.OrdinalIgnoreCase)) continue;
                if (!int.TryParse(name.Substring("pit_drone_horns".Length), out int submodel)) continue;
                if (submodel >= WeaponFull && submodel <= WeaponOne) horns[submodel] = surface;
            }
        }

        private void SetWeaponBodygroup(int submodel)
        {
            for (int i = WeaponFull; i <= WeaponOne; i++)
                if (horns[i]) horns[i].enabled = i == submodel;
        }

        private bool NoAmmoLoaded => carriesSpikes && ammoLoaded <= 0;

        private bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target)) return false;
            if (!target.TryGetComponent<GNPC>(out var npc)) return RetroPlayerTargets.IsPlayer(target);
            if (npc == this || npc is PitDrone || npc is ShockTrooper) return false;
            return true;
        }

        private static Vector3 AimAt(Transform target) =>
            target.TryGetComponent<GNPC>(out var npc) ? npc.WorldSpaceCenter() : target.position;

        internal bool Trace(Vector3 start, Vector3 direction, float distance, float radius, out RaycastHit nearest)
        {
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(start, radius, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                : Physics.RaycastNonAlloc(start, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            nearest = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= best || !RetroPlayerTargets.IsAttackCollider(hit.collider) ||
                    hit.collider.transform.IsChildOf(transform)) continue;
                best = hit.distance;
                nearest = hit;
            }
            return nearest.collider;
        }

        public override bool CanSee(Transform target)
        {
            if (!target) return false;
            var delta = AimAt(target) - EyePosition();
            return !Trace(EyePosition(), delta.normalized, delta.magnitude, 0f, out var hit) ||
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
                if (!Hostile(candidate)) return;
                var delta = AimAt(candidate) - EyePosition();
                float priority = SpitMaxRange - delta.magnitude;
                if (priority <= score || Vector3.Dot(transform.forward, delta.normalized) < -.7f || !CanSee(candidate)) return;
                best = candidate;
                score = priority;
            }
        }

        private bool CheckRangeAttack1(float dot, float distance, float rise)
        {
            if (!carriesSpikes || ammoLoaded <= 0 || (Moving && distance >= SpitMovingCutoff)) return false;
            if (distance <= SpitMinRange || distance > SpitMaxRange || dot < .5f || Time.time < nextSpikeTime) return false;
            if (rise > SpitMaxRise) return false;
            nextSpikeTime = Time.time + (Moving ? 5f : .5f);
            return true;
        }

        private bool CheckMeleeAttack1(float dot, float distance) =>
            distance <= MeleeRange && dot >= .7f && Random.Range(0, 4) == 0;

        private bool CheckMeleeAttack2(float dot, float distance) =>
            distance <= MeleeRange && dot >= .7f;

        protected override void Think()
        {
            SetNextThink(.1f);
            if (!CanAct || Time.time < actionEnd) return;
            FinishAction();

            if (Time.time >= nextLook)
            {
                nextLook = Time.time + .25f;
                if (!Hostile(enemy) || (enemy.position - transform.position).sqrMagnitude > SpitMaxRange * SpitMaxRange)
                {
                    var found = Look();
                    if (found && found != enemy) AlertSound();
                    enemy = found;
                }
            }

            if (!enemy)
            {
                Forage();
                return;
            }

            food = feedingOrigin = null;
            var delta = AimAt(enemy) - EyePosition();
            var flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            float dot = Vector3.Dot(transform.forward, flat.normalized);
            float distance = flat.magnitude;
            float rise = Mathf.Abs(delta.y);
            bool visible = CanSee(enemy);

            if (NoAmmoLoaded)
            {
                CoverAndReload();
                return;
            }

            if (visible && CheckRangeAttack1(dot, distance, rise))
                StartAction(Activity.Spit, "range", RangeTime, SpitEvent);
            else if (visible && CheckMeleeAttack1(dot, distance))
                StartAction(Activity.Bite, "bite", BiteTime, BiteImpact, BiteImpactSecond);
            else if (visible && CheckMeleeAttack2(dot, distance))
                StartAction(Activity.TailWhip, "whip", WhipTime, WhipImpact, WhipImpactSecond);
            else if (distance > MeleeRange * .85f)
                Move(enemy.position, distance <= SprintDistance ? RunSpeed : GallopSpeed);
            else
                Stop();
        }

        private void CoverAndReload()
        {
            if (!inCover)
            {
                var away = (transform.position - enemy.position).normalized;
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    var direction = Quaternion.Euler(0f, attempt * 45f, 0f) * away;
                    var candidate = transform.position + direction * (320f * Unit);
                    if (!NavMesh.SamplePosition(candidate, out var spot, 2f, NavMesh.AllAreas)) continue;
                    var toEnemy = AimAt(enemy) - (spot.position + Vector3.up * (40f * Unit));
                    if (attempt < 7 && !Trace(spot.position + Vector3.up * (40f * Unit), toEnemy.normalized, toEnemy.magnitude, 0f, out _))
                        continue;     
                    inCover = true;
                    Move(spot.position, RunSpeed);
                    return;
                }
                inCover = true;
                return;
            }

            if (Moving) return;
            inCover = false;
            StartAction(Activity.Reload, "reload", ReloadTime, ReloadEvent);
        }

        private void Forage()
        {
            if (food == null && Time.time >= nextEatTime && Time.time - lastHurtTime > 20f)
            {
                float closest = 10f * 10f;
                bool stench = false;
                foreach (var scent in ScentManager.cachedScents)
                {
                    if (!scent) continue;
                    bool edible = scent.ScentKind is ScentManager.Scents.Meat or ScentManager.Scents.Gib
                        or ScentManager.Scents.DeadBody;
                    bool filth = scent.ScentKind is ScentManager.Scents.Garbage;
                    if (!edible && !filth) continue;
                    float distance = (scent.transform.position - transform.position).sqrMagnitude;
                    if (distance >= closest) continue;
                    closest = distance;
                    food = scent.transform.position;
                    stench = filth;
                }
                if (food.HasValue)
                {
                    feedingOrigin = transform.position;
                    nextEatTime = Time.time + 90f;
                    var scentPoint = food.Value;
                    bool occluded = Vector3.Dot(transform.forward, (scentPoint - transform.position).normalized) < 0f;
                    if (occluded && !stench) StartAction(Activity.Sniff, "idle_2", Idle2Time);
                    if (stench) activity = Activity.Wallow;
                    return;
                }
            }

            if (food.HasValue)
            {
                if (Vector3.Distance(food.Value, transform.position) > 1f)
                    Move(food.Value, WalkSpeed);
                else
                {
                    bool wallow = activity == Activity.Wallow;
                    food = null;
                    StartAction(Activity.Eat, wallow ? "idle_2" : "eat", wallow ? Idle2Time : EatTime * 3f);
                    if (!wallow) EatSound();
                }
                return;
            }

            if (feedingOrigin.HasValue && Vector3.Distance(feedingOrigin.Value, transform.position) > .7f)
            {
                Move(feedingOrigin.Value, WalkSpeed);
                return;
            }
            feedingOrigin = null;
            Stop();
            IdleSound();
        }

        private void Move(Vector3 position, float speed)
        {
            if (Time.time < nextPath) return;
            nextPath = Time.time + .25f;
            if (!OnMesh)
            {
                if (!agent || !NavMesh.SamplePosition(transform.position, out var ground, .6f, NavMesh.AllAreas)) return;
                agent.enabled = true;
                if (!agent.Warp(ground.position)) return;
            }
            if (!NavMesh.SamplePosition(position, out var goal, 2f, NavMesh.AllAreas)) return;
            agent.speed = speed;
            agent.isStopped = false;
            agent.SetDestination(goal.position);
        }

        private void Stop()
        {
            if (!OnMesh || !agent.updatePosition) return;
            agent.ResetPath();
            agent.isStopped = true;
        }

        private Vector3? possessedAim;
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => Time.time < actionEnd;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;

        private void StartAction(Activity next, string clip, float duration, float impact = -1f, float secondImpact = -1f)
        {
            Stop();
            activity = next;
            attackTarget = enemy;
            possessedAim = null;
            actionEnd = Time.time + duration;
            eventPending = impact >= 0f;
            eventAt = Time.time + impact;
            secondEventPending = secondImpact >= 0f;
            secondEventAt = Time.time + secondImpact;
            Play(clip, true);
        }

        private void FinishAction()
        {
            if (actionEnd <= 0f) return;
            eventPending = secondEventPending = false;
            actionEnd = 0f;
            possessedAim = null;
            if (agent) agent.baseOffset = baseOffset;
            activity = Activity.Idle;
            Play("idle");
        }

        protected override void Update()
        {
            base.Update();
            bool possessed = isBeingMindControlled;
            if ((IsDead || !possessed) && possessedAim.HasValue) FinishAction();
            if (IsDead || (!possessed && !CanAct)) return;

            bool moving = Moving;
            var direction = moving ? agent.desiredVelocity : enemy ? enemy.position - transform.position : Vector3.zero;
            direction.y = 0f;
            if (!possessed && direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 90f * 3f * Time.deltaTime);

            if (eventPending && Time.time >= eventAt)
            {
                eventPending = false;
                if (activity == Activity.HurtHop) hopAt = Time.time;
                else HandleAnimEvent();
            }
            if (secondEventPending && Time.time >= secondEventAt)
            {
                secondEventPending = false;
                HandleAnimEvent();
            }

            if (activity == Activity.HurtHop && hopAt > 0f && OnMesh)
            {
                float elapsed = Time.time - hopAt;
                agent.baseOffset = baseOffset + Mathf.Max(0f, -Physics.gravity.y * elapsed * (.3125f - .5f * elapsed));
            }

            if (throwAt > 0f && Time.time >= throwAt)
            {
                throwAt = 0f;
                if (attackTarget == GlobalGorillaTransform && attackTarget && GTHealth.Instance &&
                    (attackTarget.position - transform.position).sqrMagnitude < MeleeRange * MeleeRange)
                    GTHealth.Instance.DoLaunch((transform.forward + Vector3.up) * (300f * Unit));
            }

            if (possessed && actionEnd > 0f && Time.time >= actionEnd) FinishAction();
            if (actionEnd > 0f) return;
            activity = moving ? agent.speed >= RunSpeed - .01f ? Activity.Run
                : agent.speed >= GallopSpeed - .01f ? Activity.Gallop : Activity.Walk : Activity.Idle;
            HandleStateChange();
        }

        private void HandleAnimEvent()
        {
            switch (activity)
            {
                case Activity.Spit: Spit(); break;
                case Activity.Bite: Bite(); break;
                case Activity.TailWhip: TailWhip(); break;
                case Activity.Reload: Reload(); break;
            }
        }

        private void Spit()
        {
            if (!carriesSpikes || ammoLoaded <= 0 || (!possessedAim.HasValue && !attackTarget)) return;

            var muzzle = transform.position + transform.forward * (15f * Unit) + Vector3.up * (36f * Unit);
            var direction = ((possessedAim ?? AimAt(attackTarget)) - muzzle).normalized;
            direction.x += Random.Range(-.03f, .03f);
            direction.y += Random.Range(-.03f, 0f);
            direction.z += Random.Range(-.03f, .03f);
            LaunchSpike(muzzle, direction.normalized);
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (!carriesSpikes) return !reload && UsePossessedSecondary(aim);
            if (Time.time < actionEnd || reload && ammoLoaded >= MaxAmmo) return true;
            if (reload || ammoLoaded <= 0)
                StartAction(Activity.Reload, "reload", ReloadTime, ReloadEvent);
            else
                StartAction(Activity.Spit, "range", RangeTime, SpitEvent);
            possessedAim = PossessionAimPoint(aim, 75f);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (Time.time < actionEnd) return true;
            if (Random.Range(0, 4) == 0)
                StartAction(Activity.Bite, "bite", BiteTime, BiteImpact, BiteImpactSecond);
            else
                StartAction(Activity.TailWhip, "whip", WhipTime, WhipImpact, WhipImpactSecond);
            possessedAim = PossessionAimPoint(aim, MeleeTraceRange);
            return true;
        }

        protected internal override void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction)
        {
            target.TakeDamage(BiteDamage, DamageType.Slash, point, -direction, name);
            PlayBullsquidBite();
        }

        private void LaunchSpike(Vector3 muzzle, Vector3 direction)
        {

            PlaySound("attack_spike", 2);
            PitDroneSpike.Spray(this, muzzle, direction);
            PitDroneSpike.Shoot(this, muzzle, direction);

            int submodel = WeaponOne + 1 - ammoLoaded;
            submodel = submodel == WeaponOne ? WeaponEmpty : submodel + 1;
            SetWeaponBodygroup(submodel);
            ammoLoaded--;
        }

        private void Bite()
        {
            if (!possessedAim.HasValue && (!Hostile(attackTarget) || !CanSee(attackTarget))) return;
            var point = possessedAim ?? AimAt(attackTarget);
            if (!Trace(EyePosition(), (point - EyePosition()).normalized, MeleeTraceRange, .24f, out var hit) ||
                !DamageTarget(hit.collider, BiteDamage, DamageType.Slash, this)) return;

            PlayBullsquidBite();
            var force = (-transform.forward * 100f + Vector3.up * 100f) * Unit;
            if (GameBindings.IsPlayer(hit.collider.gameObject) && GTHealth.Instance)
            {
                GTHealth.Instance.DoLaunch(force);
                throwAt = Time.time + .1f;
            }
            else if (hit.rigidbody && !hit.rigidbody.isKinematic) hit.rigidbody.AddForce(force, ForceMode.VelocityChange);
        }

        private void TailWhip()
        {
            if (!possessedAim.HasValue && (!Hostile(attackTarget) || !CanSee(attackTarget))) return;
            var point = possessedAim ?? AimAt(attackTarget);
            if (!Trace(EyePosition(), (point - EyePosition()).normalized, MeleeTraceRange, .24f, out var hit) ||
                !DamageTarget(hit.collider, WhipDamage, DamageType.Blast, this)) return;

            PlayBullsquidBite();
            var force = (transform.right * 200f + Vector3.up * 100f) * Unit;
            if (GameBindings.IsPlayer(hit.collider.gameObject) && GTHealth.Instance)
                GTHealth.Instance.DoLaunch(force);
            else if (hit.rigidbody && !hit.rigidbody.isKinematic) hit.rigidbody.AddForce(force, ForceMode.VelocityChange);
        }

        private void Reload()
        {
            if (!carriesSpikes)
            {
                ammoLoaded = 0;
                return;
            }
            SetWeaponBodygroup(WeaponFull);
            ammoLoaded = MaxAmmo;
        }

        internal static bool DamageTarget(Collider hit, float damage, DamageType kind, GNPC source = null)
        {
            if (hit.GetComponentInParent<GNPC>() is GNPC npc && npc && !npc.IsDead)
            {
                npc.TakeDamage(damage, kind, "Pit Drone");
                return true;
            }
            return RetroPlayerTargets.DamageHit(hit, damage, kind, "Pit Drone", source);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || IsDead || CurrentHealth <= 0f) return;

            bool hurtHop = Time.time - lastHurtTime > 3f && enemy;
            lastHurtTime = Time.time;
            PainSound();

            if (!CanAct || actionEnd > Time.time) return;
            if (hurtHop)
            {
                hopAt = 0f;
                StartAction(Activity.HurtHop, "jump", JumpTime, HopEvent);
            }
            else
                StartAction(Activity.Hurt, damage >= 15f ? "flinchb" : "flinchs",
                    damage >= 15f ? FlinchBigTime : FlinchSmallTime);
        }

        protected override void OnDie()
        {
            Stop();
            if (agent) agent.baseOffset = baseOffset;
            activity = Activity.Dead;
            eventPending = secondEventPending = false;
            int pick = Random.Range(0, 3);
            PlayClip("pit_drone_die" + (pick + 1), SoundFolder);
            Play(pick == 0 ? "die" : pick == 1 ? "die1" : "die2", true);
            actionEnd = Time.time + (pick == 2 ? Die2Time : DieTime);
        }

        public override void Gib()
        {
            PlayClip("bodysplat", CommonFolder);
            base.Gib();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (!CanAct || !Enum.TryParse<Activity>(newState, true, out var next)) return;
            switch (next)
            {
                case Activity.Idle:
                case Activity.Walk:
                case Activity.Gallop:
                case Activity.Run:
                    FinishAction();
                    activity = next;
                    HandleStateChange();
                    break;
                case Activity.Spit: StartAction(Activity.Spit, "range", RangeTime, SpitEvent); break;
                case Activity.Bite: StartAction(Activity.Bite, "bite", BiteTime, BiteImpact, BiteImpactSecond); break;
                case Activity.TailWhip: StartAction(Activity.TailWhip, "whip", WhipTime, WhipImpact, WhipImpactSecond); break;
                case Activity.Reload: StartAction(Activity.Reload, "reload", ReloadTime, ReloadEvent); break;
                case Activity.HurtHop: hopAt = 0f; StartAction(Activity.HurtHop, "jump", JumpTime, HopEvent); break;
                case Activity.Hurt: StartAction(Activity.Hurt, "flinchb", FlinchBigTime); break;
                case Activity.Eat: StartAction(Activity.Eat, "eat", EatTime); EatSound(); break;
                case Activity.CounterJump:
                    StartAction(Activity.CounterJump, "jump_over_counter", CounterJumpTime);
                    PlaySound("hunt", 3);
                    break;
            }
        }

        protected override void HandleStateChange() =>
            Play(activity == Activity.Run ? "run" : activity == Activity.Gallop ? "gallop"
                : activity == Activity.Walk ? "walk" : "idle");

        private void Play(string clip, bool restart = false)
        {
            if (!animator) return;
            if (!restart && clip == sequence) return;
            sequence = clip;
            animator.CrossFadeInFixedTime("Base Layer." + clip, .09f, 0, 0f);
        }

        private void IdleSound()
        {
            if (Time.time < nextIdle) return;
            nextIdle = Time.time + Random.Range(6f, 12f);
            if (enemy) PlaySound("hunt", 3);
            else if (Random.value < .5f) PlaySound("idle", 3);
            else PlaySound("communicate", 4);
        }

        private void AlertSound() => PlaySound("alert", 3, Random.Range(1.40f, 1.60f));

        private void PainSound() => PlaySound("pain", 4, Random.Range(.85f, 1.20f));

        private void EatSound() => PlayClip("pit_drone_eat", SoundFolder);

        private void PlayBullsquidBite() =>
            PlayClip(Random.value < .5f ? "bc_bite2" : "bc_bite3", BullsquidFolder, Random.Range(.90f, 1.10f));

        internal static AudioClip WeaponSound(string name) => Load(WeaponFolder + name + ".wav", name);

        private static AudioClip Load(string path, string key)
        {
            if (!sounds.TryGetValue(key, out var clip))
                sounds.Add(key, clip = Plugin.Instance.LoadAsset<AudioClip>(path));
            return clip;
        }

        private void PlaySound(string group, int count, float pitch = 1f) =>
            PlayClip("pit_drone_" + group + Random.Range(1, count + 1), SoundFolder, pitch);

        private void PlayClip(string name, string folder, float pitch = 1f)
        {
            var sound = Load(folder + name + ".wav", name);
            if (!voice || !sound) return;
            voice.pitch = pitch;
            voice.PlayOneShot(sound);
        }
    }
}
