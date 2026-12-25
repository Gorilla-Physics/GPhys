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
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public sealed class RetroBullsquid : GNPC
    {
        internal const float Unit = .019f;
        internal const float WalkSpeed = 255.5154f * Unit * 30f / 149f;
        internal const float RunSpeed = 359.05966f * Unit * 30f / 36f;
        private const float MeleeRange = 85f * Unit;
        private const string SoundFolder = "assets/bundledassets/gphys/audio/bullsquid/";
        private static readonly System.Collections.Generic.Dictionary<string, AudioClip> sounds = new();
        private enum Activity { Idle, Walk, Run, Spit, Bite, TailWhip, Threat, Hurt, Hop, Sniff, Eat, Dead }

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private NavMeshAgent agent;
        private Animator animator;
        private AudioSource voice;
        private Transform enemy, attackTarget;
        private Vector3? food, feedingOrigin;
        private Activity activity;
        private float nextLook, nextPath, nextSpit, nextIdle, lastHurt = -100f, nextMeal;
        private float actionEnd, eventAt, hopAt, throwAt, nextBlink, baseOffset;
        private bool threatShown, eventPending;
        private string sequence;
        private Renderer eyeRenderer;
        private Material openEye, closedEye;
        private readonly List<Material> eyeMaterials = new();
        private int eyeMaterial;
        private bool eyesClosed;

        internal static float ScriptDuration(string clip, float importedDuration) => clip.ToLowerInvariant() switch
        {
            "draggruntidle" => 31f / 14f,
            "draggrunt" => 31f / 10f,
            "scare" => 22f / 20f,
            "squidfallidle" => 100f / 33f,
            "squidfall" => 65f / 32f,
            "idle" => 150f / 30f,
            "walk" => 149f / 30f,
            "run" => 36f / 30f,
            _ => importedDuration
        };

        internal bool IsMapPrisoner { get; private set; }
        internal bool MapAIEnabled { get; private set; } = true;
        private bool CanAct => canThink && MapAIEnabled && !IsMapPrisoner && !IsDead;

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
            eventPending = false;
            actionEnd = throwAt = hopAt = 0f;
            activity = Activity.Idle;
            sequence = null;
            if (agent)
            {
                Stop();
                agent.baseOffset = baseOffset;
            }
        }

        public override string NpcClass => "Xen-DangerousAll";
        public override string GetCurrentState() => activity.ToString();
        public override Vector3 EyePosition() => transform.position + Vector3.up * (.75f);
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * .6f;
        public override Color GetBloodColor() => new(.55f, .65f, .08f);



        protected override void InitializeGNPC()
        {
            maxHealth = 40f;
            isDangerous = !IsMapPrisoner;
            deathCreatesRagdoll = false;
            agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            voice = GetComponent<AudioSource>();
            animator.applyRootMotion = false;
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;
            agent.acceleration = 12f;
            baseOffset = agent.baseOffset;
            RetroBullsquidSpit.Precache();
            FindEyes();
            Play("idle");
            GibType = "AlienGib"; 
            base.InitializeGNPC();
        }

        private bool OnMesh => agent.enabled && agent.isOnNavMesh;
        private static bool IsCrab(GNPC npc) => npc is Headcrab or RetroHeadcrab;
        private bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target)) return false;
            if (!target.TryGetComponent<GNPC>(out var npc)) return RetroPlayerTargets.IsPlayer(target);
            if (npc == this || npc is RetroBullsquid or Bullchicken) return false;
            return IsCrab(npc) ? Time.time - lastHurt >= 5f : !(npc is Houndeye or RetroHoundeye);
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
                float weight = candidate.TryGetComponent<GNPC>(out var npc) && IsCrab(npc) ? 32f : 24f;
                float priority = weight - delta.magnitude;
                if (priority <= score || Vector3.Dot(transform.forward, delta.normalized) < .2f || !CanSee(candidate)) return;
                best = candidate;
                score = priority;
            }
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            if (!CanAct || Time.time < actionEnd) return;
            FinishAction();
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + .25f;
                if (!Hostile(enemy) || (enemy.position - transform.position).sqrMagnitude > 32f * 32f)
                {
                    enemy = Look();
                    if (enemy) PlaySound("idle", 2, 1.5f);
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
            float facing = Vector3.Dot(transform.forward, flat.normalized);
            float distance = flat.magnitude;
            if (enemy.TryGetComponent<GNPC>(out var npc) && IsCrab(npc) && !threatShown && CanSee(enemy))
            {
                threatShown = true;
                StartAction(Activity.Threat, "seecrab", 100f / 30f);
            }
            else if (distance <= MeleeRange && facing >= .7f && CanSee(enemy))
            {
                float health = npc ? npc.CurrentHealth : enemy == GlobalGorillaTransform && GTHealth.Instance
                    ? GTHealth.Instance.currentHealth : float.MaxValue;
                StartMelee(health <= 35f);
            }
            else if (distance > 64f * Unit && distance <= 784f * Unit &&
                Mathf.Abs(delta.y) <= 256f * Unit && facing >= .5f && Time.time >= nextSpit && CanSee(enemy) &&
                (!OnMesh || agent.velocity.sqrMagnitude < .04f || distance < 512f * Unit))
            {
                nextSpit = Time.time + (OnMesh && agent.velocity.sqrMagnitude >= .04f ? 5f : .5f);
                StartAction(Activity.Spit, "range", 41f / 30f, 11f / 30f);
            }
            else if (distance > MeleeRange * .85f)
                Move(enemy.position, distance <= 256f * Unit ? RunSpeed : WalkSpeed);
            else
                Stop();
        }

        private void Forage()
        {
            if (food == null && Time.time >= nextMeal && Time.time - lastHurt > 20f)
            {
                float closest = 10f * 10f;
                foreach (var scent in ScentManager.cachedScents)
                {
                    if (!scent || scent.ScentKind is not (ScentManager.Scents.Meat or ScentManager.Scents.Gib or ScentManager.Scents.DeadBody)) continue;
                    float distance = (scent.transform.position - transform.position).sqrMagnitude;
                    if (distance >= closest) continue;
                    closest = distance;
                    food = scent.transform.position;
                }
                if (food.HasValue)
                {
                    feedingOrigin = transform.position;
                    StartAction(Activity.Sniff, "sniff", 56f / 15f);
                    return;
                }
            }

            if (food.HasValue)
            {
                if (Vector3.Distance(food.Value, transform.position) > 1f)
                    Move(food.Value, WalkSpeed);
                else
                {
                    food = null;
                    nextMeal = Time.time + 50f;
                    StartAction(Activity.Eat, "eat", 100f / 30f);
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
            if (Time.time < nextIdle) return;
            nextIdle = Time.time + Random.Range(6f, 12f);
            PlaySound("idle", 5);
        }

        private void Move(Vector3 position, float speed)
        {
            if (Time.time < nextPath) return;
            nextPath = Time.time + .25f;
            if (!OnMesh)
            {
                if (!NavMesh.SamplePosition(transform.position, out var ground, .6f, NavMesh.AllAreas)) return;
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

        private void StartAction(Activity next, string clip, float duration, float impact = -1f)
        {
            Stop();
            activity = next;
            attackTarget = enemy;
            possessedAim = null;
            actionEnd = Time.time + duration;
            eventPending = impact >= 0f;
            eventAt = Time.time + impact;
            Play(clip, true);
        }

        private void FinishAction()
        {
            if (actionEnd <= 0f) return;
            eventPending = false;
            actionEnd = 0f;
            possessedAim = null;
            agent.baseOffset = baseOffset;
            activity = Activity.Idle;
            Play("idle");
        }

        protected override void Update()
        {
            base.Update();
            if (!IsDead) Blink();
            bool possessed = isBeingMindControlled;
            if ((IsDead || !possessed) && possessedAim.HasValue) FinishAction();
            if (IsDead || (!possessed && !CanAct)) return;
            bool moving = OnMesh && !agent.isStopped && agent.velocity.sqrMagnitude > .01f;
            Vector3 direction = moving ? agent.desiredVelocity : enemy ? enemy.position - transform.position : Vector3.zero;
            direction.y = 0;
            if (!possessed && direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 150f * Time.deltaTime);
            if (eventPending && Time.time >= eventAt)
            {
                eventPending = false;
                if (activity == Activity.Hop) hopAt = Time.time;
                else AttackImpact();
            }
            if (activity == Activity.Hop && hopAt > 0f && OnMesh)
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
            activity = moving ? agent.speed == RunSpeed ? Activity.Run : Activity.Walk : Activity.Idle;
            HandleStateChange();
        }

        protected internal override float PossessedAttackInterval => 1.1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (Time.time < actionEnd) return true;
            StartAction(Activity.Spit, "range", 41f / 30f, 11f / 30f);
            possessedAim = PossessionAimPoint(aim, 75f);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (Time.time < actionEnd) return true;
            var target = PossessionAimTarget(aim, 70f * Unit);
            StartMelee(target && target.CurrentHealth <= 35f);
            possessedAim = PossessionAimPoint(aim, 70f * Unit);
            return true;
        }

        private void StartMelee(bool whip) =>
            StartAction(whip ? Activity.TailWhip : Activity.Bite, whip ? "whip" : "bite",
                whip ? 54f / 30f : 28f / 30f, whip ? 23f / 30f : 7f / 30f);

        protected internal override void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction)
        {
            target.TakeDamage(25f, DamageType.Slash, point, -direction, "Retro Bullsquid");
            PlaySound("bite", 3);
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect != "squidspit" || direction.sqrMagnitude is < .98f or > 1.02f) return;
            PlaySound("attack", 3);
            RetroBullsquidSpit.Launch(this, point, direction, false);
        }

        private void AttackImpact()
        {
            if (IsNetworkReplica) return;
            if (!possessedAim.HasValue && (!Hostile(attackTarget) || !CanSee(attackTarget))) return;
            if (activity == Activity.Spit)
            {
                var muzzle = transform.TransformPoint(new Vector3(.08f, .74f, .63f));
                var direction = ((possessedAim ?? AimAt(attackTarget)) - muzzle).normalized;
                PlaySound("attack", 3);
                RetroBullsquidSpit.Launch(this, muzzle, direction);
                GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "squidspit", muzzle, direction);
                return;
            }

            bool whip = activity == Activity.TailWhip;
            var point = possessedAim ?? AimAt(attackTarget);
            if (Trace(EyePosition(), (point - EyePosition()).normalized, 70f * Unit, .24f, out var hit) &&
                DamageTarget(hit.collider, whip ? 35f : 25f, whip ? DamageType.Blast : DamageType.Slash, this))
            {
                PlaySound("bite", 3);
                var force = (whip ? transform.right * 200f : -transform.forward * 100f) * Unit + Vector3.up * (100f * Unit);
                if (GameBindings.IsPlayer(hit.collider.gameObject) && GTHealth.Instance)
                {
                    GTHealth.Instance.DoLaunch(force);
                    if (!whip) throwAt = Time.time + .1f;
                }
                else if (hit.rigidbody && !hit.rigidbody.isKinematic) hit.rigidbody.AddForce(force, ForceMode.VelocityChange);
            }
        }

        internal static bool DamageTarget(Collider hit, float damage, DamageType kind, GNPC source = null)
        {
            if (hit.GetComponentInParent<GNPC>() is GNPC npc && npc && !npc.IsDead)
            {
                npc.TakeDamage(damage, kind, "Retro Bullsquid");
                return true;
            }
            return RetroPlayerTargets.DamageHit(hit, damage, kind, "Retro Bullsquid", source);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0 || IsDead || CurrentHealth <= 0) return;
            bool surprised = Time.time - lastHurt > 3f && enemy && OnMesh &&
                (enemy.position - transform.position).sqrMagnitude > 256f * Unit * 256f * Unit;
            lastHurt = Time.time;
            PlaySound("pain", 4);
            if (CanAct && actionEnd <= Time.time)
            {
                if (surprised)
                {
                    hopAt = 0f;
                    StartAction(Activity.Hop, "suprisedhop", 40f / 42f, 11f / 42f);
                }
                else StartAction(Activity.Hurt, damage >= 15f ? "flinchb" : "flinchs", damage >= 15f ? .54f : .25f);
            }
        }

        protected override void OnDie()
        {
            Stop();
            agent.baseOffset = baseOffset;
            activity = Activity.Dead;
            eventPending = false;
            PlaySound("die", 3);
            Play(Random.value < .5f ? "die" : "die1", true);
        }

        public override void HandleForceChangeState(string newState)
        {
            if (!CanAct || !Enum.TryParse<Activity>(newState, true, out var next)) return;
            if (next is Activity.Idle or Activity.Walk or Activity.Run)
            {
                FinishAction();
                activity = next;
                HandleStateChange();
            }
        }

        protected override void HandleStateChange() =>
            Play(activity == Activity.Run ? "run" : activity == Activity.Walk ? "walk" : "idle");

        private void Play(string clip, bool restart = false)
        {
            if (!restart && clip == sequence) return;
            sequence = clip;
            animator.CrossFadeInFixedTime("Base Layer." + clip, .09f, 0, 0f);
        }

        private void FindEyes()
        {
            closedEye = Plugin.Instance.LoadAsset<Material>("assets/bundledassets/gphys/models/retrosquid/eye2.mat");
            if (!closedEye) return;
            foreach (var surface in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                surface.GetSharedMaterials(eyeMaterials);
                for (int i = 0; i < eyeMaterials.Count; i++)
                {
                    var material = eyeMaterials[i];
                    if (!material || !material.name.Equals("eye.bmp", StringComparison.OrdinalIgnoreCase)) continue;
                    eyeRenderer = surface;
                    eyeMaterial = i;
                    openEye = material;
                    nextBlink = Time.time + Random.Range(2f, 6f);
                    return;
                }
            }
        }

        private void Blink()
        {
            if (!eyeRenderer || Time.time < nextBlink) return;
            eyeRenderer.GetSharedMaterials(eyeMaterials);
            if (eyeMaterial >= eyeMaterials.Count) return;
            eyesClosed = !eyesClosed;
            nextBlink = Time.time + (eyesClosed ? .12f : Random.Range(3f, 8f));
            eyeMaterials[eyeMaterial] = eyesClosed ? closedEye : openEye;
            eyeRenderer.SetSharedMaterials(eyeMaterials);
        }

        internal static AudioClip Sound(string suffix)
        {
            if (!sounds.TryGetValue(suffix, out var clip))
                sounds.Add(suffix, clip = Plugin.Instance.LoadAsset<AudioClip>(SoundFolder + "bc_" + suffix + ".wav"));
            return clip;
        }

        private void PlaySound(string group, int count, float pitch = 1f)
        {
            var sound = Sound(group + Random.Range(1, count + 1));
            if (!voice || !sound) return;
            voice.pitch = pitch;
            voice.PlayOneShot(sound);
        }
    }
}
