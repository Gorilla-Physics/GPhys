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

using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.ShockFamily.Heavy
{
    public abstract class VoltigoreFamily : GNPC
    {
        internal const float Unit = .019f;

        protected const float IdleTime = 49f / 40f;
        protected const float Idle2Time = 160f / 40f;
        protected const float WalkTime = 48f / 25f;
        protected const float RunTime = 36f / 50f;
        protected const float TurnTime = 48f / 20f;
        protected const float Attack2Time = 40f / 45f;
        protected const float Attack3Time = 43f / 37f;
        protected const float VictoryTime = 110f / 30f;
        protected const float ShockTime = 80f / 45f;
        protected const float DieForwardTime = 35f / 25f;
        protected const float DieSimpleTime = 46f / 40f;
        protected const float DieSidewaysTime = 34f / 45f;
        protected const float FlinchTime = 6f / 30f;

        protected const float RightPunchEvent = 20f / 45f;      
        protected const float LeftPunchEvent = 30f / 37f;       
        protected const float BoltEvent = 40f / 45f;            
        protected const float RunGruntEvent = 25f / 50f;        

        private const float RangeMax = 1024f * Unit;
        private const float MovingCutoff = 512f * Unit;

        protected const string VoiceFolder = "assets/bundledassets/gphys/audio/voltigore/";
        private const string ZombieFolder = "assets/bundledassets/gphys/audio/zombie/";
        private const string MamaFolder = "assets/bundledassets/gphys/audio/bigmama/";
        private const string CommonFolder = "assets/bundledassets/gphys/audio/common/";
        private static readonly Dictionary<string, AudioClip> sounds = new();

        protected enum Activity
        {
            Idle, Walk, Run, TurnLeft, TurnRight,
            Melee, Shock, Flinch,
            VictoryEat, VictorySniff, Dead
        }

        private readonly RaycastHit[] hits = new RaycastHit[32];

        protected NavMeshAgent agent;
        protected Animator animator;
        protected AudioSource voice;
        protected Transform enemy, attackTarget;
        protected Activity activity;
        private string sequence;

        private float nextLook, nextPath, nextIdle;
        protected float actionEnd, eventAt;
        protected bool eventPending;

        protected float nextBeamAttackCheck;
        private float nextPainTime;
        private float nextSpeakTime;

        protected abstract float MeleeDistance { get; }
        protected abstract float PunchDamage { get; }
        protected abstract bool FiresChargedBolt { get; }
        protected abstract float WalkSpeed { get; }
        protected abstract float RunSpeed { get; }
        protected abstract float MeleePitch { get; }
        protected abstract float HullRadiusUnits { get; }
        protected abstract float HullHeightUnits { get; }

        internal bool IsMapPrisoner { get; private set; }
        internal bool MapAIEnabled { get; private set; } = true;
        protected bool CanAct => canThink && MapAIEnabled && !IsMapPrisoner && !IsDead;
        protected bool OnMesh => agent && agent.enabled && agent.isOnNavMesh;
        protected bool Moving => OnMesh && !agent.isStopped && agent.velocity.sqrMagnitude > .04f;

        public override string NpcClass => "Race-X";
        public override string GetCurrentState() => activity.ToString();
        public override Vector3 EyePosition() => transform.position + Vector3.up * (HullHeightUnits * .8f * Unit);
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * (HullHeightUnits * .5f * Unit);
        public override Color GetBloodColor() => new(.33f, .55f, .07f);
        public override Vector3 GetHullMins() => new(-HullRadiusUnits * Unit, 0f, -HullRadiusUnits * Unit);
        public override Vector3 GetHullMaxs() => new(HullRadiusUnits * Unit, HullHeightUnits * Unit, HullRadiusUnits * Unit);

        public override bool CanTakeDamageOfType(DamageType type) =>
            type != DamageType.Shock && base.CanTakeDamageOfType(type);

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

        internal virtual void InterruptMapCombat()
        {
            enemy = attackTarget = null;
            eventPending = false;
            actionEnd = 0f;
            PossessedAttackPoint = null;
            activity = Activity.Idle;
            sequence = null;
            if (agent) Stop();
        }

        protected override void InitializeGNPC()
        {
            isDangerous = !IsMapPrisoner;
            deathCreatesRagdoll = false;

            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            voice = GetComponent<AudioSource>();
            if (animator)
            {
                animator.applyRootMotion = false;
                var relay = animator.GetComponent<AnimSoundRelay>();
                if (!relay) relay = animator.gameObject.AddComponent<AnimSoundRelay>();
                relay.owner = this;
            }
            if (agent)
            {
                agent.updateRotation = false;
                agent.autoTraverseOffMeshLink = false;
                agent.acceleration = 12f;
                // The prefab ships with its agent off, and GNPC.PlaceNavMeshAgent skips disabled agents.
                if (!IsNetworkReplica && !IsBarnacleCaptive && !SourceMapBlocksThinking) agent.enabled = true;
            }

            nextSpeakTime = Time.time + 10f + Random.Range(0, 11);
            nextBeamAttackCheck = Time.time;

            Play("idle1");
            base.InitializeGNPC();
        }

        protected virtual bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target)) return false;
            if (!target.TryGetComponent<GNPC>(out var npc)) return RetroPlayerTargets.IsPlayer(target);
            if (npc == this || npc is VoltigoreFamily) return false;
            return true;
        }

        protected static Vector3 AimAt(Transform target) =>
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
                float weight = candidate.TryGetComponent<GNPC>(out var npc) && IsGrunt(npc) ? RangeMax * 1.5f : RangeMax;
                float priority = weight - delta.magnitude;
                if (priority <= score || Vector3.Dot(transform.forward, delta.normalized) < .2f || !CanSee(candidate)) return;
                best = candidate;
                score = priority;
            }
        }

        private static bool IsGrunt(GNPC npc) =>
            npc.GetType().Name.IndexOf("Grunt", StringComparison.OrdinalIgnoreCase) >= 0 &&
            npc.GetType().Name.IndexOf("Alien", StringComparison.OrdinalIgnoreCase) < 0 &&
            npc.GetType().Name.IndexOf("AGrunt", StringComparison.OrdinalIgnoreCase) < 0;

        private bool CheckMeleeAttack1(float dot, float distance) =>
            distance <= MeleeDistance * Unit && dot >= .6f;

        private bool CheckRangeAttack1(float dot, float distance)
        {
            if (!FiresChargedBolt) return false;
            if (Moving && distance >= MovingCutoff) return false;
            if (distance < MeleeDistance * Unit || distance > RangeMax || dot < .5f || Time.time < nextBeamAttackCheck)
                return false;

            var muzzle = BoltOrigin();
            var delta = AimAt(attackTarget ? attackTarget : enemy) - muzzle;
            if (Trace(muzzle, delta.normalized, delta.magnitude, 0f, out var hit) &&
                AGrunt.HitTarget(hit.collider) != enemy && !hit.collider.transform.IsChildOf(enemy))
            {
                nextBeamAttackCheck = Time.time + .2f;
                return false;
            }

            nextBeamAttackCheck = Time.time + Random.Range(20f, 30f);
            return true;
        }

        protected Vector3 BoltOrigin() =>
            transform.position + transform.forward * (50f * Unit) + Vector3.up * (32f * Unit);

        protected override void Think()
        {
            SetNextThink(.1f);
            if (!CanAct || Time.time < actionEnd) return;
            FinishAction();

            if (Time.time >= nextLook)
            {
                nextLook = Time.time + .25f;
                if (!Hostile(enemy) || (enemy.position - transform.position).sqrMagnitude > RangeMax * RangeMax)
                {
                    var found = Look();
                    if (found && found != enemy) AlertSound();
                    enemy = found;
                }
            }

            if (!enemy)
            {
                Stop();
                IdleSound();
                return;
            }

            var delta = AimAt(enemy) - EyePosition();
            var flat = Vector3.ProjectOnPlane(delta, Vector3.up);
            float dot = Vector3.Dot(transform.forward, flat.normalized);
            float distance = flat.magnitude;
            bool visible = CanSee(enemy);
            attackTarget = enemy;

            if (visible && CheckMeleeAttack1(dot, distance))
            {
                bool right = Random.value < .5f;
                StartAction(Activity.Melee, right ? "mattack2" : "mattack3",
                    right ? Attack2Time : Attack3Time, right ? RightPunchEvent : LeftPunchEvent);
                MeleeAttackSound();
            }
            else if (visible && CheckRangeAttack1(dot, distance))
                BeginChargedAttack();
            else if (distance > MeleeDistance * Unit * .85f)
                Move(enemy.position, distance <= MovingCutoff ? RunSpeed : WalkSpeed);
            else
                Stop();
        }

        protected virtual void BeginChargedAttack()
        {
            StartAction(Activity.Shock, "distanceattack", ShockTime, BoltEvent);
            PlayVoice("voltigore_attack_shock");
        }

        protected void Move(Vector3 position, float speed)
        {
            if (Time.time < nextPath) return;
            nextPath = Time.time + .25f;
            if (!OnMesh)
            {
                if (!agent || !NavMesh.SamplePosition(transform.position, out var ground, .8f, NavMesh.AllAreas)) return;
                agent.enabled = true;
                if (!agent.Warp(ground.position)) return;
            }
            if (!NavMesh.SamplePosition(position, out var goal, 2f, NavMesh.AllAreas)) return;
            agent.speed = speed;
            agent.isStopped = false;
            agent.SetDestination(goal.position);
        }

        protected void Stop()
        {
            if (!OnMesh || !agent.updatePosition) return;
            agent.ResetPath();
            agent.isStopped = true;
        }

        protected Vector3? PossessedAttackPoint { get; private set; }
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => Time.time < actionEnd;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (PossessedMovementLocked) return true;
            if (FiresChargedBolt && !PossessionAimVictim(aim, MeleeDistance * Unit))
            {
                PossessedAttackPoint = PossessionAimPoint(aim, 65f);
                BeginChargedAttack();
                return true;
            }
            return UsePossessedSecondary(aim);
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (PossessedMovementLocked) return true;
            PossessedAttackPoint = PossessionAimPoint(aim, MeleeDistance * Unit);
            bool right = Random.value < .5f;
            StartAction(Activity.Melee, right ? "mattack2" : "mattack3",
                right ? Attack2Time : Attack3Time, right ? RightPunchEvent : LeftPunchEvent);
            MeleeAttackSound();
            return true;
        }

        protected internal override void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction)
        {
            target.TakeDamage(PunchDamage, DamageType.Crush, point, -direction, name);
        }

        protected void StartAction(Activity next, string clip, float duration, float impact = -1f)
        {
            Stop();
            activity = next;
            attackTarget = enemy;
            actionEnd = Time.time + duration;
            eventPending = impact >= 0f;
            eventAt = Time.time + impact;
            Play(clip, true);
        }

        protected virtual void FinishAction()
        {
            if (actionEnd <= 0f) return;
            eventPending = false;
            actionEnd = 0f;
            activity = Activity.Idle;
            Play("idle1");
        }

        protected override void Update()
        {
            base.Update();
            bool possessed = isBeingMindControlled;
            if ((IsDead || !possessed) && PossessedAttackPoint.HasValue) FinishAction();
            if (IsDead || (!CanAct && !possessed)) return;

            bool moving = Moving;
            var direction = moving ? agent.desiredVelocity : enemy ? enemy.position - transform.position : Vector3.zero;
            direction.y = 0f;
            float yaw = activity is Activity.TurnLeft or Activity.TurnRight ? 80f : 70f;
            if (!possessed && direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), yaw * 3f * Time.deltaTime);

            if (eventPending && Time.time >= eventAt)
            {
                eventPending = false;
                HandleAnimEvent();
            }

            if (possessed && actionEnd > 0f && Time.time >= actionEnd) FinishAction();
            if (actionEnd > 0f) return;
            activity = moving ? agent.speed >= RunSpeed - .01f ? Activity.Run : Activity.Walk : Activity.Idle;
            HandleStateChange();
        }

        internal sealed class AnimSoundRelay : MonoBehaviour
        {
            internal VoltigoreFamily owner;

            private void PlayAnimSound(string sound)
            {
                if (owner) owner.OnAnimSound(sound);
            }
        }

        internal void OnAnimSound(string sound)
        {
            if (IsDead || string.IsNullOrEmpty(sound)) return;
            bool grunt = sound.Contains("run_grunt");
            PlayClip(sound, VoiceFolder, grunt ? RunGruntPitch : FootstepPitch);
        }

        protected virtual float FootstepPitch => 1f;

        protected virtual float RunGruntPitch => 1f;

        protected virtual void HandleAnimEvent()
        {
            switch (activity)
            {
                case Activity.Melee: Punch(); break;
                case Activity.Shock: FireBolt(); break;
            }
        }

        private void Punch()
        {
            bool right = sequence == "mattack2";
            if ((PossessedAttackPoint.HasValue || Hostile(attackTarget) && CanSee(attackTarget)) &&
                Trace(EyePosition(), ((PossessedAttackPoint ?? AimAt(attackTarget)) - EyePosition()).normalized,
                    MeleeDistance * Unit, .3f, out var hit) &&
                DamageTarget(hit.collider, PunchDamage, DamageType.Crush))
            {
                PlayClip("claw_strike" + Random.Range(1, 4), MamaFolder, MeleePitch);
                var force = transform.right * ((right ? -250f : 250f) * Unit);
                if (GameBindings.IsPlayer(hit.collider.gameObject) && GTHealth.Instance)
                    GTHealth.Instance.DoLaunch(force);
                else if (hit.rigidbody && !hit.rigidbody.isKinematic)
                    hit.rigidbody.AddForce(force, ForceMode.VelocityChange);
                BloodSystem.SplashBlood(hit.point);
            }
            else
                PlayClip("claw_miss" + Random.Range(1, 3), ZombieFolder, MeleePitch);
        }

        protected virtual void FireBolt() { }

        internal static bool DamageTarget(Collider hit, float damage, DamageType kind, string attacker, GNPC source = null)
        {
            if (hit.GetComponentInParent<GNPC>() is GNPC npc && npc && !npc.IsDead)
            {
                npc.TakeDamage(damage, kind, attacker);
                return true;
            }
            return RetroPlayerTargets.DamageHit(hit, damage, kind, attacker, source);
        }

        protected abstract string AttackerName { get; }

        private bool DamageTarget(Collider hit, float damage, DamageType kind) =>
            DamageTarget(hit, damage, kind, AttackerName, this);

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || IsDead || CurrentHealth <= 0f) return;
            PainSound();
            if (!CanAct || actionEnd > Time.time || damage < 20f) return;
            StartAction(Activity.Flinch, Random.value < .5f ? "flinch" : "flinch_2", FlinchTime);
        }

        protected override void OnDie()
        {
            Stop();
            activity = Activity.Dead;
            eventPending = false;
            int pick = Random.Range(0, 3);
            PlayVoice("voltigore_die" + (pick + 1));
            string clip = pick == 0 ? "dieforward" : pick == 1 ? "diesimple" : "diesideways";
            Play(clip, true);
            actionEnd = Time.time + (pick == 0 ? DieForwardTime : pick == 1 ? DieSimpleTime : DieSidewaysTime);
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
                case Activity.Run:
                    FinishAction();
                    activity = next;
                    HandleStateChange();
                    break;
                case Activity.TurnLeft: StartAction(next, "turnl", TurnTime); break;
                case Activity.TurnRight: StartAction(next, "turnr", TurnTime); break;
                case Activity.Melee:
                    StartAction(next, "mattack2", Attack2Time, RightPunchEvent);
                    MeleeAttackSound();
                    break;
                case Activity.Shock: BeginChargedAttack(); break;
                case Activity.Flinch: StartAction(next, "flinch", FlinchTime); break;
                case Activity.VictoryEat: StartAction(next, "victoryeat", VictoryTime); PlayVoice("voltigore_eat"); break;
                case Activity.VictorySniff: StartAction(next, "victorysniff", VictoryTime); PlayVoice("voltigore_communicate3"); break;
            }
        }

        protected override void HandleStateChange() =>
            Play(activity == Activity.Run ? "run" : activity == Activity.Walk ? "walk" : "idle1");

        protected void Play(string clip, bool restart = false)
        {
            if (!animator) return;
            if (!restart && clip == sequence) return;
            sequence = clip;
            animator.CrossFadeInFixedTime("Base Layer." + clip, .12f, 0, 0f);
        }

        protected void StopTalking() => nextSpeakTime = Time.time + 10f + Random.Range(0, 11);

        private bool ShouldSpeak() => Time.time >= nextSpeakTime;

        private void IdleSound()
        {
            if (!ShouldSpeak() || Time.time < nextIdle) return;
            nextIdle = Time.time + Random.Range(6f, 12f);
            StopTalking();
            PlayVoice("voltigore_communicate" + Random.Range(1, 4));
        }

        protected void AlertSound()
        {
            StopTalking();
            PlayVoice("voltigore_alert" + Random.Range(1, 4));
        }

        private void PainSound()
        {
            if (Time.time < nextPainTime) return;
            nextPainTime = Time.time + .6f;
            StopTalking();
            PlayVoice("voltigore_pain" + Random.Range(1, 5));
        }

        protected virtual void MeleeAttackSound() =>
            PlayVoice("voltigore_attack_melee" + Random.Range(1, 3));

        protected void PlayVoice(string name, float pitch = 1f) => PlayClip(name, VoiceFolder, pitch);

        protected static AudioClip Load(string path, string key)
        {
            if (!sounds.TryGetValue(key, out var clip))
                sounds.Add(key, clip = Plugin.Instance.LoadAsset<AudioClip>(path));
            return clip;
        }

        protected void PlayClip(string name, string folder, float pitch = 1f)
        {
            var sound = Load(folder + name + ".wav", name);
            if (!voice || !sound) return;
            voice.pitch = pitch;
            voice.PlayOneShot(sound);
        }

        internal static float ScriptDuration(string clip, float importedDuration) => clip.ToLowerInvariant() switch
        {
            "idle1" => IdleTime,
            "idle2" => Idle2Time,
            "walk" => WalkTime,
            "run" => RunTime,
            "turnl" => TurnTime,
            "turnr" => TurnTime,
            "mattack2" => Attack2Time,
            "mattack3" => Attack3Time,
            "victoryeat" => VictoryTime,
            "victorysniff" => VictoryTime,
            "distanceattack" => ShockTime,
            "dieforward" => DieForwardTime,
            "diesimple" => DieSimpleTime,
            "diesideways" => DieSidewaysTime,
            _ => importedDuration
        };

        internal static bool LoopingSequence(string clip) => clip.ToLowerInvariant()
            is "idle1" or "idle2" or "walk" or "run";
    }
}
