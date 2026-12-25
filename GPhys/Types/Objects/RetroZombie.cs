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
    public sealed class RetroZombie : GNPC
    {
        private const float Unit = .019f;
        private const float Reach = 70f * Unit;
        private const float SightRange = 768f * Unit;
        internal const float WalkSpeed = 194.37172f * Unit * 22f / 59f;
        private const string SoundsPath = "assets/bundledassets/gphys/audio/zombie/";
        private static readonly Dictionary<string, AudioClip> Sounds = new();
        private static readonly int Gait = Animator.StringToHash("Gait");
        private static readonly int WalkState = Animator.StringToHash("Base Layer.walk");

        internal static readonly IReadOnlyDictionary<string, float> SequenceDurations = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
        {
            ["idle1"] = 30f / 15f,
            ["turnleft"] = 15f / 20f,
            ["turnright"] = 15f / 20f,
            ["flinchsmall"] = 6f / 22f,
            ["flinch"] = 20f / 22f,
            ["bigflinch"] = 30f / 20f,
            ["getup"] = 30f / 15f,
            ["falling"] = 20f / 26f,
            ["attack1"] = 35f / 15f,
            ["attack2"] = 20f / 15f,
            ["walk"] = 59f / 22f,
            ["laflinch"] = 15f / 15f,
            ["raflinch"] = 15f / 15f,
            ["llflinch"] = 15f / 15f,
            ["rlflinch"] = 15f / 15f,
            ["dieheadshot"] = 26f / 20f,
            ["dieheadshot2"] = 28f / 22f,
            ["diesimple"] = 20f / 20f,
            ["diebackward"] = 30f / 18f,
            ["dieforward"] = 30f / 18f,
            ["pause"] = 20f / 15f,
            ["busting_through_wall"] = 21f / 20f,
            ["kick_punch_wall"] = 65f / 14f,
            ["bust_window"] = 97f / 26f,
            ["soda"] = 85f / 26f,
            ["slideidle"] = 40f / 16f,
            ["slidewall"] = 40f / 18f,
            ["ventclimbidle"] = 20f / 15f,
            ["ventclimb"] = 110f / 20f,
            ["deadidle"] = 40f / 14f,
            ["deadwall"] = 25f / 16f,
            ["freakdie"] = 8f / 12f,
            ["freak"] = 16f / 16f,
            ["eatbodytable"] = 60f / 20f,
            ["eatbody"] = 40f / 15f,
            ["eatbodystand"] = 60f / 30f,
            ["ripdoor"] = 120f / 20f,
            ["zombie_pull_scientist"] = 120f / 17f,
            ["zombie_eating"] = 30f / 15f,
            ["eat_to_stand"] = 30f / 15f,
            ["vent_zidle"] = 1f / 18f,
            ["vent_c1a3"] = 120f / 18f,
            ["haulzombie"] = 110f / 18f,
            ["c2a3_snack_getup"] = 120f / 12f,
        };

        private static readonly (int Frame, int Clip)[] Steps = { (2, 1), (12, 3), (22, 2), (31, 4), (41, 1), (51, 3) };
        private enum Activity { Idle, Walk, Turn, Claw, Flinch, Dead }
        private enum Claw { Right, Left, Both }

        private readonly RaycastHit[] castHits = new RaycastHit[32];
        private NavMeshAgent agent;
        private Animator animator;
        private AudioSource voice;
        private Transform enemy;
        private Vector3 knownPosition, pushVelocity;
        private Activity activity;
        private string animation;
        private float nextLook, nextPath, nextVoice, nextDoor, nextFlinch, actionStart, actionEnd, lastSeen;
        private int nextClaw, nextStep;
        private bool doubleClaw, fatalHeadHit;
        private float lastWalkPhase = -1f;

        public override string NpcClass => "Xen-Headcrab";
        public override string GetCurrentState() => activity.ToString();
        public override Vector3 EyePosition() => transform.position + Vector3.up * (58f * Unit);
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * (36f * Unit);
        public override Color GetBloodColor() => new(.23f, .51f, .08f);

        protected override void InitializeGNPC()
        {
            maxHealth = 50f;
            isDangerous = true;
            deathCreatesRagdoll = false;
            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;
            animator = GetComponentInChildren<Animator>();
            animator.applyRootMotion = false;
            voice = GetComponent<AudioSource>();
            nextVoice = Time.time + Random.Range(3f, 7f);
            Play("idle1");
            GibType = "AlienGib";
            base.InitializeGNPC();
        }

        private bool OnMesh => agent.enabled && agent.isOnNavMesh;
        private static Vector3 AimAt(Transform target) =>
            target.TryGetComponent<GNPC>(out var npc) ? npc.WorldSpaceCenter() : target.position;
        private static Vector3 Flat(Vector3 position) => Vector3.ProjectOnPlane(position, Vector3.up);

        private static bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target)) return false;
            if (!target.TryGetComponent<GNPC>(out var npc)) return RetroPlayerTargets.IsPlayer(target);
            return npc.NpcClass != "Xen-Headcrab";
        }

        private bool Trace(Vector3 origin, Vector3 delta, float radius, out RaycastHit nearest)
        {
            nearest = default;
            float range = delta.magnitude;
            if (range <= .001f) return false;
            int count = radius > 0f
                ? Physics.SphereCastNonAlloc(origin, radius, delta / range, castHits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(origin, delta / range, castHits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = castHits[i];
                if (!hit.collider || hit.distance >= best || hit.collider.transform.IsChildOf(transform)) continue;
                nearest = hit;
                best = hit.distance;
            }
            return nearest.collider;
        }

        public override bool CanSee(Transform target)
        {
            if (!target) return false;
            return !Trace(EyePosition(), AimAt(target) - EyePosition(), 0f, out var hit) ||
                hit.collider.transform.IsChildOf(target) || AGrunt.HitTarget(hit.collider) == target ||
                (target == GlobalGorillaTransform && GameBindings.IsPlayer(hit.collider.gameObject));
        }

        public override Transform Look()
        {
            Transform best = null;
            float distance = SightRange;
            Consider(GlobalGorillaTransform);
            foreach (var head in RetroPlayerTargets.RemoteHeads()) Consider(head);
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc && npc != this) Consider(npc.transform);
            return best;

            void Consider(Transform candidate)
            {
                if (!Hostile(candidate)) return;
                Vector3 delta = AimAt(candidate) - EyePosition();
                if (delta.magnitude >= distance || Vector3.Dot(transform.forward, delta.normalized) < .5f || !CanSee(candidate)) return;
                best = candidate;
                distance = delta.magnitude;
            }
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + .2f;
                if (!Hostile(enemy) || Time.time - lastSeen > 5f)
                {
                    var found = Look();
                    if (found && found != enemy) PlaySound("zo_alert", 3, "0");
                    enemy = found;
                }
                if (enemy && CanSee(enemy))
                {
                    knownPosition = enemy.position;
                    lastSeen = Time.time;
                }
            }
            if (activity == Activity.Claw || Time.time < actionEnd) return;
            if (!enemy)
            {
                Stop();
                activity = Activity.Idle;
                Play("idle1");
                if (Time.time >= nextVoice)
                {
                    nextVoice = Time.time + Random.Range(4f, 9f);
                    PlaySound("zo_idle", 4);
                }
                return;
            }

            Vector3 delta = AimAt(enemy) - WorldSpaceCenter();
            Vector3 horizontal = Flat(delta);
            float facing = Vector3.Dot(transform.forward, horizontal.normalized);
            if (CanSee(enemy) && Mathf.Abs(delta.y) <= .65f && horizontal.magnitude <= 64f * Unit)
            {
                Stop();
                if (facing >= .7f)
                {
                    doubleClaw = Random.Range(0, 6) == 0;
                    nextClaw = 0;
                    StartAction(Activity.Claw, doubleClaw ? "attack2" : "attack1");
                }
                else if (activity != Activity.Turn)
                {
                    string turn = Vector3.Dot(transform.right, horizontal) > 0 ? "turnright" : "turnleft";
                    StartAction(Activity.Turn, turn);
                }
                return;
            }
            Chase();
        }

        private void Chase()
        {
            if (Time.time < nextPath) return;
            nextPath = Time.time + .25f;
            Vector3 toward = Flat(knownPosition - transform.position);
            if (Time.time >= nextDoor && Trace(WorldSpaceCenter(), toward.normalized * Mathf.Min(toward.magnitude, 1.65f), .12f, out var hit) &&
                hit.collider.TryGetComponent<GoldSrcActor>(out var actor) && actor.TryOpenForMonster(gameObject))
                nextDoor = Time.time + .65f;
            if (!OnMesh)
            {
                if (!NavMesh.SamplePosition(transform.position, out var ground, .45f, NavMesh.AllAreas)) return;
                agent.enabled = true;
                if (!agent.Warp(ground.position)) return;
            }
            if (!NavMesh.SamplePosition(knownPosition, out var goal, 1.1f, NavMesh.AllAreas)) return;
            agent.speed = WalkSpeed;
            agent.isStopped = false;
            agent.SetDestination(goal.position);
        }

        private void Stop()
        {
            if (!OnMesh || agent.isStopped || !agent.updatePosition) return;
            agent.ResetPath();
            agent.isStopped = true;
        }

        private bool possessedClaw;
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => activity == Activity.Claw;

        private void StartAction(Activity next, string clip)
        {
            Stop();
            activity = next;
            actionStart = Time.time;
            actionEnd = actionStart + SequenceDurations[clip];
            Play(clip, true);
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead) return;
            bool possessed = isBeingMindControlled;
            if (!possessed && possessedClaw)
            {
                possessedClaw = false;
                activity = Activity.Idle;
                actionEnd = 0f;
            }
            if (!canThink && !possessed)
            {
                if (activity is Activity.Claw or Activity.Flinch or Activity.Turn)
                {
                    activity = Activity.Idle;
                    actionEnd = 0f;
                    animation = null;
                }
                pushVelocity = Vector3.zero;
                Stop();
                return;
            }

            if (OnMesh && pushVelocity.sqrMagnitude > .001f)
            {
                agent.Move(pushVelocity * Time.deltaTime);
                pushVelocity = Vector3.MoveTowards(pushVelocity, Vector3.zero, 17f * Time.deltaTime);
            }

            bool walking = OnMesh && !agent.isStopped && agent.velocity.sqrMagnitude > .015f;
            Vector3 direction = walking ? Flat(agent.desiredVelocity) : enemy ? Flat(knownPosition - transform.position) : Vector3.zero;
            if (!possessed && activity != Activity.Claw && direction.sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 120f * Time.deltaTime);

            if (activity == Activity.Claw)
            {
                AdvanceClaws(doubleClaw, Time.time - actionStart, ref nextClaw);
                if (Time.time < actionEnd) return;
                possessedClaw = false;
                activity = Activity.Idle;
            }
            if (Time.time < actionEnd) return;
            activity = walking ? Activity.Walk : Activity.Idle;
            HandleStateChange();
            if (walking) PlaySteps();
        }

        private void PlaySteps()
        {
            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (state.fullPathHash != WalkState) return;
            float time = state.normalizedTime;
            if (lastWalkPhase < 0f || Mathf.Floor(lastWalkPhase) != Mathf.Floor(time) || time < lastWalkPhase)
                nextStep = 0;
            lastWalkPhase = time;
            float frame = Mathf.Repeat(time, 1f) * 59f;
            while (nextStep < Steps.Length && frame >= Steps[nextStep].Frame)
                PlayClip("npc_step" + Steps[nextStep++].Clip, .45f, 1f);
        }

        internal void AdvanceClaws(bool both, float elapsed, ref int next)
        {
            if (next == 0 && elapsed >= (both ? 6f : 10f) / 15f)
            {
                next++;
                Strike(both ? Claw.Both : Claw.Right);
            }
            if (!both && next == 1 && elapsed >= 19f / 15f)
            {
                next++;
                Strike(Claw.Left);
            }
        }

        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => WalkSpeed;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (activity == Activity.Claw) return true;
            possessedClaw = doubleClaw = true;
            nextClaw = 0;
            StartAction(Activity.Claw, "attack2");
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (activity == Activity.Claw) return true;
            possessedClaw = true;
            doubleClaw = false;
            nextClaw = 0;
            StartAction(Activity.Claw, "attack1");
            return true;
        }

        protected internal override void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction)
        {
            target.TakeDamage(20f, DamageType.Slash, point, -direction, "Retro Zombie");
            if (target.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic)
                body.AddForce(direction * (100f * Unit), ForceMode.VelocityChange);
            PlaySound("claw_strike", 3);
        }

        private void Strike(Claw claw)
        {
            Vector3 shove = (claw == Claw.Both ? -transform.forward : transform.right * (claw == Claw.Right ? -1f : 1f)) * (100f * Unit);
            float damage = claw == Claw.Both ? 40f : 20f;
            bool struck = false;
            if (Trace(WorldSpaceCenter(), transform.forward * Reach, .24f, out var hit))
            {
                if (hit.collider.GetComponentInParent<GNPC>() is GNPC npc && !npc.IsDead)
                {
                    npc.TakeDamage(damage, DamageType.Slash, hit.point, hit.normal, "Retro Zombie");
                    if (hit.rigidbody && !hit.rigidbody.isKinematic) hit.rigidbody.AddForce(shove, ForceMode.VelocityChange);
                    struck = true;
                }
                else if (GameBindings.IsPlayer(hit.collider.gameObject) && GTHealth.Instance)
                {
                    GTHealth.Instance.Damage(damage, DamageType.Slash, "Retro Zombie");
                    GTHealth.Instance.DoLaunch(shove);
                    struck = true;
                }
                else struck = RetroPlayerTargets.DamageRemote(AGrunt.HitTarget(hit.collider), damage, "Retro Zombie", this, DamageType.Slash) ||
                    GoldSrcActor.ApplyHit(hit.collider, damage, gameObject);
            }
            PlaySound(struck ? "claw_strike" : "claw_miss", struck ? 3 : 2);
            if (Random.value < .5f) PlaySound("zo_attack", 2);
        }

        public override void TakeDamage(float damage, DamageType type)
        {
            if (type == DamageType.Bullet && damage > 0f && !IsDead)
            {
                PushFromBullet(damage, -transform.forward);
                damage *= .3f;
            }
            base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (type == DamageType.Bullet && damage > 0f && !IsDead)
            {
                Vector3 away = Flat(transform.position - hitPoint);
                PushFromBullet(damage, away.sqrMagnitude > .001f ? away.normalized : -transform.forward);
                damage *= .3f;
                fatalHeadHit = damage >= CurrentHealth && hitPoint.y >= EyePosition().y - .12f;
            }
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        private void PushFromBullet(float damage, Vector3 away)
        {
            float speed = Mathf.Min(damage * (5f * Unit), 4f);
            pushVelocity = Vector3.ClampMagnitude(pushVelocity + away * speed, 4f);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f) return;
            if (Random.value < 1f / 3f) PlaySound("zo_pain", 2);
            if (CurrentHealth <= 0f || !canThink || Time.time < nextFlinch) return;
            nextFlinch = Time.time + 2f;
            string flinch = damage >= 20f ? "bigflinch" : Random.Range(0, 6) == 0 ? "flinch" : "flinchsmall";
            StartAction(Activity.Flinch, flinch);
            if (!enemy && Look() is Transform visible)
            {
                enemy = visible;
                knownPosition = enemy.position;
                lastSeen = Time.time;
            }
        }

        protected override void OnDie()
        {
            Stop();
            agent.enabled = false;
            if (TryGetComponent<Collider>(out var body)) body.enabled = false;
            activity = Activity.Dead;
            Play(fatalHeadHit ? (Random.value < .5f ? "dieheadshot" : "dieheadshot2") :
                new[] { "diesimple", "diebackward", "dieforward" }[Random.Range(0, 3)], true);
        }

        public override void HandleForceChangeState(string state)
        {
            if (!canThink || IsDead) return;
            if (string.Equals(state, "Idle", StringComparison.OrdinalIgnoreCase)) state = "idle1";
            if (!SequenceDurations.ContainsKey(state)) return;
            StartAction(Activity.Idle, state.ToLowerInvariant());
        }

        protected override void HandleStateChange()
        {
            if (activity == Activity.Walk)
            {
                animator.SetFloat(Gait, Mathf.Clamp(agent.velocity.magnitude / WalkSpeed, .15f, 1.15f));
                if (animation != "walk")
                {
                    lastWalkPhase = -1f;
                    Play("walk");
                }
            }
            else Play("idle1");
        }

        private void Play(string name, bool restart = false)
        {
            if (!restart && animation == name) return;
            animation = name;
            animator.CrossFadeInFixedTime("Base Layer." + name, .08f, 0, 0f);
        }

        private void PlaySound(string prefix, int count, string suffix = "") =>
            PlayClip(prefix + Random.Range(1, count + 1) + suffix, 1f, Random.Range(.95f, 1.05f));

        private void PlayClip(string name, float volume, float pitch)
        {
            if (!Sounds.TryGetValue(name, out var clip))
                Sounds[name] = clip = Plugin.Instance.LoadAsset<AudioClip>(SoundsPath + name + ".wav");
            if (!clip) return;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume);
        }
    }
}
