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
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using System.Linq;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public sealed class Barney : GNPC, IAllyTalker
    {
        public enum CorpsePose { Back, Side, Stomach }
        private enum Schedule { Idle, Follow, MoveAside, Order, Draw, Attack, Chase, Cover, Flinch, Holster, Corpse, Dead }

        private const float ShotRange = 26f;
        private const float FollowRange = 2.2f;
        private const float WalkSpeed = 1.55f;
        private const float RunSpeed = 3.35f;
        private const float ThreatMemory = 5f;
        private static int useFrame = -1;
        private static bool useHeld;
        private readonly Dictionary<string, float> lengths = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly HashSet<ScentManager.Scent> reactedDangers = new HashSet<ScentManager.Scent>();
        private readonly RaycastHit[] floorHits = new RaycastHit[8];
        private Animator animator;
        private static readonly int AimPitch = Animator.StringToHash("AimPitch");
        private bool hasAimPitch, releasedShot;
        private NavMeshAgent agent;
        private NavMeshPath path;
        private Transform enemy;
        private Schedule schedule;
        private string sequence;
        private Vector3 destination, lastSeen, moveOrder, modelOrigin;
        private float until, nextPath, nextSight, lastContact, nextBind, nextUse, floorOffset, floorVelocity, turnUntil;
        private bool moving, running, holding, hasOrder, gunDrawn, pendingShot, suspicious, provoked, hurt, heavyDamage;

        public CorpsePose? InitialCorpse { get; set; }
        public override string NpcClass => "Friendly";
        private bool OnMesh => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
        private NavMeshQueryFilter Filter => new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        private bool EnRoute => moving && OnMesh && (agent.pathPending ||
            agent.hasPath && agent.remainingDistance > agent.stoppingDistance + .1f);

        protected override void InitializeGNPC()
        {
            maxHealth = InitialCorpse.HasValue ? 8f : 35f;
            isDangerous = false;
            path = new NavMeshPath();
            agent = GetComponent<NavMeshAgent>();
            if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                modelOrigin = animator.transform.localPosition;
                hasAimPitch = Array.Exists(animator.parameters, parameter => parameter.nameHash == AimPitch);
                animator.gameObject.AddComponent<BarneyAnimationEvents>().Owner = this;
                if (animator.runtimeAnimatorController != null)
                    foreach (var clip in animator.runtimeAnimatorController.animationClips)
                        lengths[clip.name] = clip.length;
            }
            InitializeEffects();
            RagdollCounterpart = Plugin.Instance.BarneyCalhounCounterpart;
            CustomRagdollManag += MatchRagdoll;
            if (InitialCorpse is CorpsePose corpse)
            {
                agent.enabled = false;
                SetPistol(false, false);
                Begin(Schedule.Corpse, corpse == CorpsePose.Back ? "lying_on_back" :
                    corpse == CorpsePose.Side ? "lying_on_side" : "lying_on_stomach");
            }
            else
            {
                BindAgent();
                Begin(Schedule.Idle, "idle");
            }
            base.InitializeGNPC();
        }

        private void BindAgent()
        {
            agent.enabled = true;
            agent.updateRotation = false;
            agent.radius = .17f;
            agent.height = 1.5f;
            agent.acceleration = 14f;
            agent.speed = WalkSpeed;
            if (!OnMesh && NavMesh.SamplePosition(transform.position, out var floor, 1.5f, Filter))
                agent.Warp(floor.position);
            if (OnMesh && !moving) agent.isStopped = true;
        }

        private Transform Leader
        {
            get
            {
                var leader = currentSquad?.Leader;
                var suit = HEVSuit.Instance;
                return leader != null && suit != null && leader.Player == suit && currentSquad == suit.currentSquad &&
                    GTHealth.Instance != null && GTHealth.Instance.currentHealth > 0f ? leader.Transform : null;
            }
        }

        public override void HandleFindSquad()
        {
            var suit = HEVSuit.Instance;
            var player = GlobalGorillaTransform;
            if (IsDead || InitialCorpse.HasValue || provoked || suit == null || player == null) return;
            var squad = suit.currentSquad;
            if (squad == null || squad.Leader == null)
                suit.currentSquad = squad = Squad.CreateSquad(Squad.SquadType.HostedByPlayer, new Squad.Member(player, suit));
            if (squad.Leader.Player != suit) return;
            squad.Leader.Transform = player;
            if (currentSquad == squad) return;
            LeaveSquad();
            JoinSquad(squad);
        }

        public override void LeaveSquad()
        {
            var squad = currentSquad;
            base.LeaveSquad();
            squad?.SquadMembers.RemoveAll(member => member.NPC == this);
            holding = hasOrder = false;
        }

        public override void FollowCommand(string action, string[] param)
        {
            if (IsDead || InitialCorpse.HasValue) return;
            switch (action)
            {
                case "follow":
                    if (Time.time < nextUse) return;
                    nextUse = Time.time + .28f;
                    if (provoked) { Speak(refusal, GlobalGorillaTransform); return; }
                    if (Leader != null && !holding && !hasOrder)
                    {
                        LeaveSquad();
                        if (enemy == null) Begin(Schedule.Idle, IdleClip);
                        Speak(waitLines, GlobalGorillaTransform);
                    }
                    else
                    {
                        HandleFindSquad();
                        if (Leader == null) return;
                        holding = hasOrder = false;
                        if (enemy == null) Begin(Schedule.Follow, IdleClip);
                        Speak(followLines, Leader);
                    }
                    break;
                case "stay":
                    if (Leader == null) return;
                    holding = true;
                    hasOrder = false;
                    if (enemy == null) Begin(Schedule.Idle, IdleClip);
                    Speak(waitLines, Leader);
                    break;
                case "goto":
                    if (Leader == null || param == null || param.Length < 3 ||
                        !float.TryParse(param[0], out float x) || !float.TryParse(param[1], out float y) ||
                        !float.TryParse(param[2], out float z)) return;
                    moveOrder = new Vector3(x, y, z);
                    if (float.IsNaN(moveOrder.sqrMagnitude) || float.IsInfinity(moveOrder.sqrMagnitude)) return;
                    holding = hasOrder = true;
                    nextPath = 0f;
                    if (enemy == null) Begin(Schedule.Idle, IdleClip);
                    break;
            }
        }

        protected override void Think()
        {
            SetNextThink(.1f);
            if (IsDead || InitialCorpse.HasValue) return;
            float now = Time.time;
            if (!OnMesh && now >= nextBind)
            {
                nextBind = now + 1f;
                BindAgent();
            }
            Transform leader = Leader;
            if (currentSquad != null && leader == null) LeaveSquad();
            UpdateEnemy(now);

            reactedDangers.RemoveWhere(scent => scent == null || scent.Duration <= 0f);
            if (FindDanger(out var danger))
            {
                reactedDangers.Add(danger);
                if (FindCover(danger.transform.position, now)) return;
            }
            if (schedule is Schedule.Cover or Schedule.MoveAside)
            {
                if (EnRoute && now < until) return;
                Begin(Schedule.Idle, IdleClip);
            }
            if (now < until && schedule != Schedule.Order) return;
            if (hurt)
            {
                hurt = false;
                bool takeCover = heavyDamage && enemy != null;
                heavyDamage = false;
                if (takeCover && FindCover(lastSeen, now)) return;
                Begin(Schedule.Flinch, "flinch", true);
                return;
            }

            if (enemy != null)
            {
                if (!gunDrawn)
                {
                    Begin(Schedule.Draw, "draw", true);
                    return;
                }
                if (CanAttack(enemy))
                {
                    Begin(Schedule.Attack, "shoot", true);
                    return;
                }
                if (now < nextPath) return;
                nextPath = now + .28f;
                if (!Move(Schedule.Chase, lastSeen, RunSpeed, 2.25f) && !EnRoute)
                    Begin(Schedule.Idle, IdleClip);
                return;
            }
            if (gunDrawn)
            {
                Begin(Schedule.Holster, "holster", true);
                return;
            }

            if (hasOrder && leader != null)
            {
                if (schedule != Schedule.Order && Move(Schedule.Order, moveOrder, RunSpeed, .3f))
                {
                    until = now + 12f;
                    return;
                }
                if (schedule == Schedule.Order && EnRoute && now < until) return;
                hasOrder = false;
                Begin(Schedule.Idle, IdleClip);
                return;
            }
            var player = leader != null ? leader : GlobalGorillaTransform;
            if (TryMoveAside(player, now)) return;
            if (leader != null && !holding)
            {
                float distance = Flat(leader.position - transform.position).magnitude;
                if (distance > FollowRange + (moving ? .1f : .4f))
                {
                    if (now >= nextPath)
                    {
                        nextPath = now + .25f;
                        bool run = distance > (running ? 4.2f : 5.9f);
                        if (!Move(Schedule.Follow, leader.position, run ? RunSpeed : WalkSpeed, FollowRange) && !EnRoute)
                            Begin(Schedule.Follow, IdleClip);
                    }
                    return;
                }
                if (moving || schedule != Schedule.Follow) Begin(Schedule.Follow, IdleClip);
            }
            else if (schedule != Schedule.Idle) Begin(Schedule.Idle, IdleClip);
            IdleTalk(now, player);
        }

        public override Vector3 EyePosition() => head != null ? head.position + transform.forward * .045f :
            transform.position + Vector3.up * 1.2f;

        private bool Hostile(Transform target)
        {
            if (!AGrunt.IsAlive(target) || target == transform) return false;
            if (target == GlobalGorillaTransform) return provoked;
            return target.TryGetComponent<GNPC>(out var npc) && npc.IsDangerous && npc.NpcClass != NpcClass &&
                (currentSquad == null || currentSquad != npc.currentSquad);
        }

        public override Transform Look()
        {
            Transform best = null;
            float range = ShotRange * ShotRange;
            void Check(Transform candidate)
            {
                if (!Hostile(candidate)) return;
                Vector3 delta = candidate.position - transform.position;
                if (delta.sqrMagnitude >= range || delta.sqrMagnitude > 9f &&
                    Vector3.Dot(transform.forward, Flat(delta).normalized) < -.35f || !CanSee(candidate)) return;
                range = delta.sqrMagnitude;
                best = candidate;
            }
            if (provoked) Check(GlobalGorillaTransform);
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc != null) Check(npc.transform);
            return best;
        }

        private void UpdateEnemy(float now)
        {
            if (now < nextSight) return;
            nextSight = now + .2f;
            if (!Hostile(enemy))
            {
                if (enemy != null && enemy.TryGetComponent<GNPC>(out var defeated) && defeated.IsDead) Speak(killLines);
                enemy = null;
            }
            if (enemy != null && CanSee(enemy))
            {
                lastContact = now;
                lastSeen = enemy.position;
                return;
            }
            Transform seen = Look();
            if (seen != null)
            {
                bool newEnemy = enemy != seen;
                enemy = seen;
                lastSeen = seen.position;
                lastContact = now;
                if (newEnemy) Speak(alertLines, seen);
            }
            else if (now - lastContact >= ThreatMemory) enemy = null;
        }

        private RaycastHit Trace(Vector3 origin, Vector3 direction, float range)
        {
            RaycastHit best = default;
            float distance = range;
            foreach (var hit in Physics.RaycastAll(origin, direction, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= distance || hit.transform.IsChildOf(transform)) continue;
                distance = hit.distance;
                best = hit;
            }
            return best;
        }

        private bool ClearLine(Vector3 from, Vector3 to, Transform target)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < .01f) return true;
            var hit = Trace(from, delta / distance, distance);
            return hit.collider == null || target != null &&
                (hit.transform.IsChildOf(target) || AGrunt.HitTarget(hit.collider) == target);
        }

        public override bool CanSee(Transform target) =>
            target != null && ClearLine(EyePosition(), AGrunt.AimPoint(target), target);

        private bool CanAttack(Transform target)
        {
            Vector3 origin = GunPosition;
            Vector3 aim = AGrunt.AimPoint(target);
            Vector3 delta = aim - origin;
            return delta.sqrMagnitude <= ShotRange * ShotRange && Vector3.Dot(transform.forward, Flat(delta).normalized) > .54f &&
                ClearLine(origin, aim, target);
        }

        private bool FindDanger(out ScentManager.Scent danger)
        {
            danger = null;
            float closest = 36f;
            foreach (var scent in ScentManager.cachedScents)
            {
                if (scent == null || scent.ScentKind != ScentManager.Scents.SmellDanger || scent.Duration <= 0f ||
                    reactedDangers.Contains(scent)) continue;
                float distance = (transform.position - scent.transform.position).sqrMagnitude;
                if (distance > closest) continue;
                closest = distance;
                danger = scent;
            }
            return danger != null;
        }

        private bool FindCover(Vector3 danger, float now)
        {
            Vector3 away = Flat(transform.position - danger).normalized;
            if (away.sqrMagnitude < .01f) away = -transform.forward;
            Vector3 best = default;
            float score = float.NegativeInfinity;
            for (int i = 0; i < 10; i++)
            {
                var sample = transform.position + Quaternion.AngleAxis((i % 5 - 2) * 33f, Vector3.up) * away * (i < 5 ? 3f : 6f);
                if (!TryPath(sample, out var goal)) continue;
                float rating = (goal - danger).magnitude + (ClearLine(goal + Vector3.up, danger + Vector3.up, enemy) ? 0f : 10f);
                if (rating <= score) continue;
                score = rating;
                best = goal;
            }
            if (score == float.NegativeInfinity || !Move(Schedule.Cover, best, RunSpeed, .25f)) return false;
            until = now + 4f;
            return true;
        }

        private bool TryMoveAside(Transform player, float now)
        {
            if (player == null || moving || now < nextPath || Mathf.Abs(player.position.y - EyePosition().y) > .65f ||
                Flat(player.position - transform.position).sqrMagnitude > .32f) return false;
            Vector3 side = Flat(player.right).normalized;
            if (!Move(Schedule.MoveAside, transform.position + side * .95f, WalkSpeed, .13f) &&
                !Move(Schedule.MoveAside, transform.position - side * .95f, WalkSpeed, .13f)) return false;
            until = now + 1.25f;
            nextPath = now + 1.5f;
            return true;
        }

        private bool TryPath(Vector3 target, out Vector3 goal)
        {
            goal = default;
            if (!OnMesh || !NavMesh.SamplePosition(target, out var hit, 1.8f, Filter)) return false;
            goal = hit.position;
            return Flat(goal - transform.position).sqrMagnitude > .08f && agent.CalculatePath(goal, path) &&
                path.status == NavMeshPathStatus.PathComplete;
        }

        private bool Move(Schedule next, Vector3 target, float speed, float stoppingDistance)
        {
            if (!TryPath(target, out var goal)) return false;
            if (!moving || !agent.hasPath || (destination - goal).sqrMagnitude > .12f)
            {
                if (!agent.SetPath(path)) return false;
                destination = goal;
            }
            agent.isStopped = false;
            agent.speed = speed;
            agent.stoppingDistance = stoppingDistance;
            schedule = next;
            moving = true;
            running = speed > WalkSpeed;
            return true;
        }

        protected override void HandleStateChange()
        {
            moving = running = pendingShot = releasedShot = false;
            turnUntil = 0f;
            if (!OnMesh) return;
            agent.isStopped = true;
            agent.ResetPath();
        }

        private string IdleClip => gunDrawn ? "idle_gun" : "idle";

        private void Begin(Schedule next, string clip, bool timed = false)
        {
            schedule = next;
            HandleStateChange();
            until = Time.time + (timed ? (lengths.TryGetValue(clip, out float length) ? length : .7f) : 0f);
            Play(clip, true);
        }

        private void Play(string clip, bool restart = false)
        {
            if (animator == null || animator.runtimeAnimatorController == null || !restart && sequence == clip) return;
            int state = Animator.StringToHash("Base Layer." + clip);
            if (!animator.HasState(0, state)) return;
            sequence = clip;
            animator.CrossFadeInFixedTime(state, .07f, 0, 0f);
        }

        protected override void Update()
        {
            talk?.RestoreAnimatedJaw();
            RestoreHeadTurn();
            base.Update();
            if (canThink && !IsDead && schedule == Schedule.Attack && enemy != null && hasAimPitch)
            {
                Vector3 aim = AGrunt.AimPoint(enemy) - GunPosition;
                float pitchDegrees = Mathf.Atan2(aim.y, Flat(aim).magnitude) * Mathf.Rad2Deg;
                float t = Mathf.InverseLerp(-90f, 90f, pitchDegrees);
                float mappedPitch = Mathf.Lerp(5.1f, 70.7f, t);
                animator.SetFloat(AimPitch, mappedPitch);
            }

            if (!canThink || IsDead || InitialCorpse.HasValue || useFrame == Time.frameCount) return;
            useFrame = Time.frameCount;
            bool held = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerPrimaryButton;
            bool use = held && !useHeld || Keyboard.current?.eKey.wasPressedThisFrame == true;
            useHeld = held;
            var player = GlobalGorillaTransform;
            if (use && player != null &&
                Physics.Raycast(player.position, player.forward, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                hit.collider.GetComponentInParent<Barney>()?.FollowCommand("follow", null);
        }

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;

        protected internal override void UpdatePossessedMotion(Vector3 localVelocity)
        {
            if (!OnMesh || Time.time < possessedAnimationUntil) return;
            bool sprint = agent.speed > PossessedGroundSpeed(agent.speed, false) + .01f;
            Play(localVelocity.sqrMagnitude <= .01f ? IdleClip : sprint ? (gunDrawn ? "run_gun" : "run") : (gunDrawn ? "walk_gun" : "walk"));
        }

        private Vector3 possessedAim;
        protected internal override bool PossessedMovementLocked => Time.time < possessedAnimationUntil;
        private float possessedAnimationUntil;

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isBeingMindControlled) return;
            if (IsDead || InitialCorpse.HasValue) return;
            if (!canThink)
            {
                if (moving) HandleStateChange();
                return;
            }
            Vector3 facing = Vector3.zero;
            if (moving && OnMesh)
            {
                facing = Flat(agent.desiredVelocity);
                if (facing.sqrMagnitude < .03f && EnRoute) facing = Flat(agent.steeringTarget - transform.position);
                if (facing.sqrMagnitude > .01f && Time.time >= turnUntil)
                {
                    float angle = Vector3.SignedAngle(transform.forward, facing, Vector3.up);
                    if (Mathf.Abs(angle) > 80f)
                    {
                        string turn = angle < 0f ? "turn_left" : "turn_right";
                        if (lengths.ContainsKey(turn))
                        {
                            Play(turn, true);
                            turnUntil = Time.time + .42f;
                        }
                    }
                }
                if (Time.time >= turnUntil)
                    Play(agent.velocity.sqrMagnitude < .03f ? IdleClip : running ? (gunDrawn ? "run_gun" : "run") : (gunDrawn ? "walk_gun" : "walk"));
            }
            else if (enemy != null) facing = Flat(lastSeen - transform.position);
            else if (schedule == Schedule.Follow && Leader is Transform leader) facing = Flat(leader.position - transform.position);
            if (facing.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(facing),
                    (moving ? 385f : 250f) * Time.fixedDeltaTime);
        }

        private void LateUpdate()
        {
            if (IsDead || InitialCorpse.HasValue) return;
            bool shooting = schedule == Schedule.Attack;
            if (canThink)
            {
                if (!shooting) TurnHead();
            }
            if (canThink || talk != null && talk.HasScriptedVoice) talk?.ApplyAnimatedJaw();
            if (!shooting && OnMesh && animator != null)
            {
                float offset = 0f, closest = float.PositiveInfinity;
                int count = Physics.RaycastNonAlloc(transform.position + Vector3.up * .26f, Vector3.down, floorHits, .55f, groundLayer, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var hit = floorHits[i];
                    if (hit.distance >= closest || hit.normal.y < .55f || hit.transform.GetComponentInParent<GNPC>() != null) continue;
                    closest = hit.distance;
                    offset = Mathf.Clamp(hit.point.y - transform.position.y, -.18f, .11f);
                }
                floorOffset = Mathf.SmoothDamp(floorOffset, offset, ref floorVelocity, .055f);
                animator.transform.localPosition = modelOrigin + animator.transform.parent.InverseTransformVector(Vector3.up * floorOffset);
            }
            if (!pendingShot) return;
            pendingShot = false;
            if (isBeingMindControlled && PossessedMovementLocked && gunDrawn)
                FirePistolAlong((possessedAim - GunPosition).normalized);
            else if (canThink) FirePistol();
        }

        internal void HandleAnimationEvent(AnimationEvent evt)
        {
            if (IsDead || (!canThink && !isBeingMindControlled)) return;
            if (isBeingMindControlled && evt.intParameter is not (4 or 5) && !PossessedMovementLocked) return;
            if (evt.isFiredByAnimator)
            {
                string clip = evt.animatorClipInfo.clip.name;
                if (clip != sequence && clip + "_gun" != sequence && !(sequence == "shoot" && clip == "shootgun_blend02")) return;
            }
            if (evt.intParameter == 1 && schedule == Schedule.Draw) SetPistol(true);
            if (evt.intParameter == 2 && schedule == Schedule.Attack && !releasedShot)
                pendingShot = releasedShot = true;
            if (evt.intParameter == 3 && schedule == Schedule.Holster) SetPistol(false);
            if (evt.intParameter is 4 or 5 && (moving || isBeingMindControlled) && OnMesh && agent.velocity.sqrMagnitude > .03f)
                PlayFootstep(evt.intParameter - 4);
        }

        public override string GetCurrentState() => schedule.ToString();

        public override void HandleForceChangeState(string newState)
        {
            if (IsDead || InitialCorpse.HasValue || string.IsNullOrEmpty(newState)) return;
            switch (newState.ToLowerInvariant())
            {
                case "idle": enemy = null; LeaveSquad(); Begin(Schedule.Idle, IdleClip); break;
                case "follow": FollowCommand("follow", null); break;
                case "draw": Begin(Schedule.Draw, "draw", true); break;
                case "holster": Begin(Schedule.Holster, "holster", true); break;
                case "flinch": Begin(Schedule.Flinch, "flinch", true); break;
            }
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private const string AudioRoot = "assets/bundledassets/gphys/audio/barney/";
        private const string FootstepRoot = "assets/bundledassets/gphys/audio/player/";
        private readonly AudioSource[] feet = new AudioSource[2];
        private AudioSource voice, effects;
        private TalkMonster talk;
        private Transform head, muzzle, talkTarget, glanceTarget;
        private Vector3 faceForward;
        private SkinnedMeshRenderer pistol, holsteredPistol;
        private Material flash;
        private AudioClip shot;
        private AudioClip[] footstepClips, idleLines, greetings, questions, answers, waitLines, followLines, alertLines,
            killLines, refusal, smells, shotLines, madLines, painLines, deathLines, injuryLines;
        private Quaternion unturnedHead;
        private bool turnedHead, greeted, commentedOnHealth;
        private float headYaw, headPitch, nextLook, nextTalk, nextPain;
        private GameObject lastRagdoll;

        private Vector3 GunPosition => muzzle != null ? muzzle.position : transform.position + Vector3.up * 1.18f + transform.forward * .32f;

        private void InitializeEffects()
        {
            var bones = GetComponentsInChildren<Transform>(true);
            head = bones.FirstOrDefault(bone => bone.name == "Bip01 Head");
            if (head != null) faceForward = head.InverseTransformDirection(transform.forward);
            muzzle = bones.FirstOrDefault(bone => bone.name == "BarneyMuzzle");
            var mesh = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            pistol = mesh.FirstOrDefault(renderer => renderer.name.Contains("(Gun)"));
            holsteredPistol = mesh.FirstOrDefault(renderer => renderer.name.Contains("(Gun-Hlstr)"));
            SetPistol(false);
            if (InitialCorpse.HasValue) return;
            voice = GetComponent<AudioSource>();
            if (voice == null) voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.minDistance = 1.5f;
            effects = gameObject.AddEmitter();
            effects.playOnAwake = false;
            effects.spatialBlend = 1f;
            effects.minDistance = 2f;
            var jaw = head != null ? head.Find("Bone05") : null;
            talk = gameObject.AddComponent<TalkMonster>();
            talk.audioSource = voice;
            if (jaw != null)
            {
                talk.jawBone = jaw;
                talk.volumeScale = 5f;
                talk.openScale = 6f;
                talk.InitAnimatedJaw(jaw.InverseTransformDirection(transform.right));
            }

            for (int i = 0; i < feet.Length; i++)
            {
                string name = i == 0 ? "Bip01 L Foot" : "Bip01 R Foot";
                var foot = bones.FirstOrDefault(bone => bone.name == name);
                if (foot == null) continue;
                feet[i] = foot.gameObject.AddEmitter();
                feet[i].playOnAwake = false;
                feet[i].spatialBlend = 1f;
                feet[i].maxDistance = 18f;
            }
            footstepClips = Enumerable.Range(1, 4).Select(i => Plugin.Instance.LoadAsset<AudioClip>(FootstepRoot + "pl_step" + i + ".wav"))
                .Where(clip => clip != null).ToArray();

            greetings = Clips("hellonicesuit", "howdy", "howyoudoing", "heybuddy", "hayfella");
            questions = Clips("beertopside", "wayout", "getanyworse", "whatsgoingon", "youhearthat", "nodrill");
            answers = Clips("ireckon", "soundsright", "yessir", "youbet", "hardtosay", "maybe");
            idleLines = Clips("coldone", "guyresponsible", "bigmess", "luckwillturn", "bigplace", "badfeeling", "ambush");
            followLines = Clips("teamup2", "imwithyou", "gladtolendhand", "letsgo", "letsmoveit");
            waitLines = Clips("iwaithere", "illwait", "standguard", "helpothers");
            alertLines = Clips("openfire", "standback", "aimforhead", "diebloodsucker");
            killLines = Clips("ba_gotone", "ba_another", "ba_buttugly", "ba_seethat");
            refusal = Clips("ba_post", "ba_duty", "ba_raincheck");
            smells = Clips("somethingdied", "somethingstinky", "stench");
            shotLines = Clips("ba_whoathere", "ba_watchit", "ba_friends");
            madLines = Clips("ba_stepoff", "ba_iwish", "ba_endline");
            painLines = Clips("ba_pain1", "ba_pain2", "ba_pain3");
            deathLines = Clips("ba_die1", "ba_die2", "ba_die3");
            injuryLines = Clips("checkwounds", "youneedmedic", "realbadwound");
            shot = Clip("ba_attack2");
            flash = Plugin.Instance.LoadAsset<Material>("assets/bundledassets/gphys/models/betteragrunt/agrunt_muzzleflash.mat");
            nextTalk = Time.time + Random.Range(2f, 4f);
        }

        private static AudioClip Clip(string name) => Plugin.Instance.LoadAsset<AudioClip>(AudioRoot + name + ".wav");
        private static AudioClip[] Clips(params string[] names) => names.Select(Clip).Where(clip => clip != null).ToArray();
        private static AudioClip Choose(AudioClip[] clips) => clips != null && clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : null;

        private float Speak(AudioClip[] clips, Transform partner = null, bool urgent = false)
        {
            if (IsNetworkReplica || voice == null || talk != null && talk.HasScriptedVoice || !urgent && (voice.isPlaying || Time.time < TalkMonster.RoomVoiceReady)) return 0f;
            AudioClip line = Choose(clips);
            if (line == null) return 0f;
            talkTarget = partner;
            voice.clip = line;
            voice.Play();
            GPhys.PhysNetwork.PhysNetworking.PublishNpcVoice(this, line.name, voice.pitch);
            TalkMonster.RoomVoiceReady = Time.time + line.length + .4f;
            return line.length;
        }

        internal override void ReplayNpcVoice(string token, float pitch)
        {
            if (!voice || (talk != null && talk.HasScriptedVoice) || pitch is < .5f or > 2f) return;
            var clip = Clip(token);
            if (!clip) return;
            voice.pitch = pitch;
            voice.clip = clip;
            voice.Play();
        }

        bool IAllyTalker.CanTradeLines => (talk == null || !talk.HasScriptedVoice) && canThink && !IsDead && !InitialCorpse.HasValue && enemy == null && !moving && !provoked;
        void IAllyTalker.AnswerAlly(Transform speaker) => Speak(answers, speaker);

        private void IdleTalk(float now, Transform player)
        {
            if (moving || provoked || now < nextTalk || now < TalkMonster.RoomVoiceReady) return;
            nextTalk = now + Random.Range(8f, 17f);
            bool nearby = player != null && (player.position - EyePosition()).sqrMagnitude < 16f && CanSee(player);
            if (nearby && !greeted)
            {
                greeted = Speak(greetings, player) > 0f;
                return;
            }
            if (nearby && !commentedOnHealth && GTHealth.Instance != null && GTHealth.Instance.GetHealthPercentage(0f, 1f) < .5f)
            {
                commentedOnHealth = Speak(injuryLines, player) > 0f;
                return;
            }
            ScentManager.GetScentFromPosition(transform.position, 4f, out var scent);
            if (scent != null && scent.ScentKind is ScentManager.Scents.Meat or ScentManager.Scents.Garbage or ScentManager.Scents.HumanBlood)
            {
                Speak(smells);
                return;
            }
            var partner = TalkMonster.FindChatPartner(this);
            float duration = partner != null && Random.value < .5f ? Speak(questions, partner.transform) : 0f;
            if (duration > 0f) TalkMonster.ReserveReply(this, partner, duration);
            else Speak(idleLines, nearby ? player : null);
        }

        private void TurnHead()
        {
            if (head == null || head.parent == null) return;
            if (schedule == Schedule.Draw || gunDrawn && schedule != Schedule.Holster)
            {
                Vector3 gaze = enemy != null && !moving ? AGrunt.AimPoint(enemy) - EyePosition() : transform.forward;
                if (gaze.sqrMagnitude > .01f)
                {
                    unturnedHead = head.localRotation;
                    Quaternion shift = Quaternion.FromToRotation(head.TransformDirection(faceForward), gaze);
                    head.rotation = Quaternion.RotateTowards(Quaternion.identity, shift, 65f) * head.rotation;
                    turnedHead = true;
                    headYaw = headPitch = 0f;
                    return;
                }
            }
            var target = voice != null && voice.isPlaying ? talkTarget : null;
            if (target == null && !moving && enemy == null)
            {
                if (Time.time >= nextLook)
                {
                    nextLook = Time.time + .2f;
                    var player = GlobalGorillaTransform;
                    glanceTarget = player != null && (player.position - EyePosition()).sqrMagnitude < 16f && CanSee(player) ? player : null;
                }
                target = glanceTarget;
            }
            float yaw = 0f, pitch = 0f;
            if (target != null)
            {
                Vector3 eyes = target.TryGetComponent<GNPC>(out var npc) ? npc.EyePosition() : target.position;
                Vector3 gaze = eyes - EyePosition();
                Vector3 bearing = Flat(gaze);
                yaw = Mathf.Clamp(Vector3.SignedAngle(transform.forward, bearing, transform.up), -60f, 60f);
                pitch = Mathf.Clamp(Mathf.Atan2(gaze.y, bearing.magnitude) * Mathf.Rad2Deg, -35f, 35f);
            }
            headYaw = Mathf.MoveTowardsAngle(headYaw, yaw, 180f * Time.deltaTime);
            headPitch = Mathf.MoveTowards(headPitch, pitch, 120f * Time.deltaTime);
            if (Mathf.Abs(headYaw) > .01f || Mathf.Abs(headPitch) > .01f)
            {
                unturnedHead = head.localRotation;
                Quaternion turn = Quaternion.AngleAxis(headYaw, transform.up);
                head.rotation = Quaternion.AngleAxis(-headPitch, turn * transform.right) * turn * head.rotation;
                turnedHead = true;
            }
        }

        private void RestoreHeadTurn()
        {
            if (turnedHead && head != null) head.localRotation = unturnedHead;
            turnedHead = false;
        }

        private void SetPistol(bool drawn, bool hasPistol = true)
        {
            gunDrawn = drawn && hasPistol;
            if (pistol != null) pistol.enabled = gunDrawn;
            if (holsteredPistol != null) holsteredPistol.enabled = !drawn && hasPistol;
        }

        private void FirePistol()
        {
            if (!gunDrawn || !Hostile(enemy) || !CanAttack(enemy)) return;
            FirePistolAlong((AGrunt.AimPoint(enemy) - GunPosition).normalized);
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || InitialCorpse.HasValue) return true;
            if (PossessedMovementLocked) return true;
            possessedAim = PossessionAimPoint(aim, 45f);
            if (gunDrawn) Begin(Schedule.Attack, "shoot", true);
            else Begin(Schedule.Draw, "draw", true);
            possessedAnimationUntil = until;
            return true;
        }

        private void FirePistolAlong(Vector3 direction)
        {
            var shooting = ShootLibrary.Instance;
            var config = shooting?.GetBulletConfig(BulletType.Defense);
            if (config == null) return;

            Vector3 start = GunPosition;
            Vector3 right = Vector3.Cross(Vector3.up, direction).normalized;
            Vector3 up = Vector3.Cross(direction, right);
            Vector2 spread = Random.insideUnitCircle * .01745f;
            var ignored = new List<Transform> { transform };
            if (!provoked && GorillaTagger.Instance != null) ignored.Add(GorillaTagger.Instance.transform);
            foreach (var npc in Plugin.SpawnedGNPCs_GNPCType)
                if (npc != null && npc != this && !Hostile(npc.transform))
                    ignored.Add(npc.transform);

            shooting.FireShot(BulletType.Defense, start, start + direction + right * spread.x + up * spread.y, transform,
                damageMultiplier: 5f / config.damage, ignoreTransforms: ignored);
            if (shot != null && effects != null)
            {
                effects.pitch = Random.value < .5f ? 1f : Random.Range(.95f, 1.05f);
                effects.PlayOneShot(shot);
            }
            var sprite = Controller.CreateSprite("Barney muzzle flash", flash, start + direction * .02f, .20f);
            if (sprite != null) Destroy(sprite.gameObject, .04f);
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Gunfire, start, 1f, .3f, true);
        }

        private void PlayFootstep(int side)
        {
            var source = feet[side];
            if (source == null) return;
            int count = Physics.RaycastNonAlloc(source.transform.position + Vector3.up * .12f, Vector3.down, floorHits,
                .45f, groundLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = floorHits[i];
                if (hit.normal.y < .45f || hit.transform.GetComponentInParent<GNPC>() != null) continue;
                var clip = Choose(footstepClips);
                if (clip != null) source.PlayOneShot(clip, running ? .55f : .4f);
                return;
            }
        }

        internal bool HelmetHit(Vector3 point) =>
            head != null && point.y >= head.position.y + .085f && (point - head.position).sqrMagnitude < .22f * .22f;

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal)
        {
            float height = transform.InverseTransformPoint(point).y;
            if (HelmetHit(point) &&
                type is DamageType.Bullet or DamageType.Slash or DamageType.Normal)
                damage = Mathf.Max(.01f, damage - 20f);
            else if (height is >= .6f and <= 1.17f && type is DamageType.Bullet or DamageType.Slash or DamageType.Blast)
                damage *= .5f;
            base.TakeDamage(damage, type, point, normal);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (IsBarnacleCaptive || damage <= .01f || CurrentHealth <= 0f || InitialCorpse.HasValue) return;
            hurt = true;
            heavyDamage |= damage >= 18f;
            var player = GlobalGorillaTransform;
            bool fromPlayer = GorillaTagger.Instance != null && player != null && lastAttacker == LocalNickname();
            if (fromPlayer && !provoked)
            {
                bool aimed = Vector3.Dot(Flat(player.forward).normalized, Flat(transform.position - player.position).normalized) > .96f;
                if (enemy == null && (aimed || suspicious))
                {
                    provoked = true;
                    LeaveSquad();
                    enemy = player;
                    lastSeen = player.position;
                    lastContact = Time.time;
                    Speak(madLines, player, true);
                }
                else
                {
                    suspicious |= enemy == null;
                    Speak(shotLines, player, true);
                }
            }
            else if (Time.time >= nextPain)
            {
                nextPain = Time.time + Random.Range(.5f, .75f);
                Speak(painLines, urgent: true);
            }
        }

        private void MatchRagdoll(GameObject ragdoll)
        {
            lastRagdoll = ragdoll;
            var model = ragdoll.transform.Find("barney");
            if (model != null && animator != null) AnimatedRagdollHandoff.CopyPose(animator.transform, model);
            foreach (var live in GetComponentsInChildren<Renderer>(true)) live.enabled = false;
            var colliders = ragdoll.GetComponentsInChildren<Collider>();
            var liveColliders = GetComponentsInChildren<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                for (int j = i + 1; j < colliders.Length; j++) Physics.IgnoreCollision(colliders[i], colliders[j]);
                foreach (var live in liveColliders) Physics.IgnoreCollision(colliders[i], live);
            }
            Vector3 momentum = OnMesh ? agent.velocity : Vector3.zero;
            foreach (var body in ragdoll.GetComponentsInChildren<Rigidbody>())
            {
                if (momentum.sqrMagnitude > .01f) body.linearVelocity += momentum;
                body.WakeUp();
            }
            if (model != null && animator != null && animator.runtimeAnimatorController != null &&
                animator.isInitialized && !fizzleWhenDead)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash != 0) ragdoll.AddComponent<AnimatedRagdollHandoff>().Sample(model, animator.runtimeAnimatorController, state);
            }
            var clip = Choose(deathLines);
            if (clip != null)
            {
                var sound = ragdoll.AddEmitter();
                sound.spatialBlend = 1f;
                sound.PlayOneShot(clip);
            }
        }

        protected override void OnDie()
        {
            LeaveSquad();
            SetPistol(false, false);
            if (lastRagdoll == null)
            {
                Begin(Schedule.Dead, "diesimple");
                Speak(deathLines, urgent: true);
            }
            else
            {
                schedule = Schedule.Dead;
                HandleStateChange();
            }
            if (agent != null) agent.enabled = false;
            if (TryGetComponent<Collider>(out var hull)) hull.enabled = false;
            Destroy(gameObject, lastRagdoll != null ? .05f : 5f);
        }

        protected override void OnDestroy()
        {
            LeaveSquad();
            base.OnDestroy();
        }
    }

    internal sealed class BarneyAnimationEvents : MonoBehaviour
    {
        internal Barney Owner;
        public void BarneyEvent(AnimationEvent evt) => Owner?.HandleAnimationEvent(evt);
    }
}
