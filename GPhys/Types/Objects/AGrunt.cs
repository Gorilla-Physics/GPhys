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
using System.Linq;
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public sealed class AGrunt : GNPC
    {
        private const float Unit = .019f;
        private const float MeleeRange = 100f * Unit;
        private const float SightRange = 1024f * Unit;
        private const float ChaseStopDistance = .25f;
        private const float WalkSpeed = 58.43407f * 15f / 19f * Unit;
        private const float RunSpeed = 208.73485f * 35f / 25f * Unit;
        private const string Attacker = "Alien Grunt";

        private enum State { Idle, Alert, Chasing, MeleeAttack, RangedAttack, HiddenRangeAttack, Suppress,
            Flinch, TakeCover, Standoff, Failed, ThreatDisplay, ApproachCorpse, VictoryDance, Scripted, Dead }

        private static readonly string[] VictoryClips = {
            "victorysquat", "victoryeat", "victoryeat", "victorysquat_2", "threat",
            "victorysquat", "victoryeat", "victoryeat", "victoryeat", "victoryeat", "victorysquat_2"
        };
        private static readonly float[] VictoryTimes = { 2.8f, 3.625f, 3.625f, 2.8f, 5.933f,
            2.8f, 3.625f, 3.625f, 3.625f, 3.625f, 2.8f };

        private NavMeshAgent agent;
        private Animator animator;
        private CapsuleCollider hull;
        private Transform enemy;
        private Transform muzzle;
        private Transform head;
        private XenStealth stealth;
        private State state;
        private string animationName;
        private Vector3 lastKnownFoot;
        private Vector3 lastKnownAim;
        private Vector3 moveGoal;
        private Vector3 aimDirection;
        private Vector3 lastProgressPosition;
        private float stateEnds;
        private float nextPathCheck;
        private float lastProgressTime;
        private float nextRangeCheck;
        private float nextPain;
        private float nextSpeak;
        private float nextWord;
        private float lastSeen;
        private float nextCover;
        private float nextNavBind;
        private uint firedEvents;
        private bool canRangeAttack;
        private bool enemyVisible;
        private bool heavyDamage;
        private bool moving;
        private bool wasThinking;
        private int lastWord = -1;
        private int victoryStep;
        private ScentManager.Scent lastDanger;

        public override string NpcClass => "Xen-AlienForces";
        internal static bool IsAlienGrunt(GNPC npc) => npc is AGrunt or AlienGrunt;
        public event Action<string> ScriptEvent;

        protected override void InitializeGNPC()
        {
            maxHealth = 90f;
            deathCreatesRagdoll = false;
            agent = GetComponent<NavMeshAgent>();
            hull = GetComponent<CapsuleCollider>();
            animator = GetComponentsInChildren<Animator>().FirstOrDefault(a => a.enabled);
            head = FindBone("Bip01 Head");
            muzzle = FindBone("HornetMuzzle") ?? FindBone("Bip01 R Hand");
            if (animator != null)
            {
                animator.applyRootMotion = false;
                animator.gameObject.AddComponent<AGruntAnimationEvents>().Owner = this;
            }
            BindAgent();
            StopTalking();
            InitializeEffects();
            Play("idle1");
            stealth = XenStealth.Instance;
            if (stealth != null)
                stealth.OnAlertAllNPCs += AlertPlayer;
            base.InitializeGNPC();
        }

        protected override void OnDestroy()
        {
            if (stealth != null)
                stealth.OnAlertAllNPCs -= AlertPlayer;
            base.OnDestroy();
        }

        private Transform FindBone(string name)
        {
            if (animator != null)
                foreach (var bone in animator.GetComponentsInChildren<Transform>(true))
                    if (bone.name == name)
                        return bone;
            return null;
        }

        private void BindAgent()
        {
            if (agent == null)
                return;
            agent.updatePosition = true;
            agent.updateRotation = false;
            agent.angularSpeed = 100f;
            if (!OnNavMesh && NavMesh.SamplePosition(transform.position, out var hit, 1.25f, NavFilter))
            {
                agent.enabled = false;
                transform.position = hit.position;
                agent.enabled = true;
                moving = false;
            }
            if (OnNavMesh)
                agent.isStopped = true;
        }

        private bool OnNavMesh => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
        private NavMeshQueryFilter NavFilter => new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        private Vector3 MuzzlePosition => muzzle != null ? muzzle.position : WorldSpaceCenter() + transform.right * .3f;
        public override Vector3 EyePosition() => head != null ? head.position : transform.position + Vector3.up * 1.35f;

        private static Vector3 Flat(Vector3 vector) => Vector3.ProjectOnPlane(vector, Vector3.up);

        internal static Vector3 AimPoint(Transform target)
        {
            if (target.TryGetComponent<GNPC>(out var npc))
                return npc.WorldSpaceCenter();
            if (target == GlobalGorillaTransform && GTPlayer.Instance != null && GTPlayer.Instance.bodyCollider != null)
                return GTPlayer.Instance.bodyCollider.bounds.center;
            return target.position - Vector3.up * .25f;
        }

        private static Vector3 FootPoint(Transform target) =>
            target.TryGetComponent<GNPC>(out _) ? target.position : AimPoint(target) - Vector3.up * .55f;

        private static bool IsEnemy(GNPC npc)
        {
            if (npc == null || npc.IsDead || !npc.isActiveAndEnabled || npc is Hornet || Gargantua.IsGargantua(npc))
                return false;
            return !npc.NpcClass.StartsWith("Xen-AlienForces", StringComparison.OrdinalIgnoreCase)
                && !npc.NpcClass.Equals("Xen-Social", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsAlive(Transform target)
        {
            if (target == null || !target.gameObject.activeInHierarchy)
                return false;
            if (target == GlobalGorillaTransform)
                return GTHealth.Instance != null && GTHealth.Instance.currentHealth > 0f;
            return !target.TryGetComponent<GNPC>(out var npc) || !npc.IsDead;
        }

        private IEnumerable<Transform> Targets()
        {
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc != this && IsEnemy(npc))
                    yield return npc.transform;
            if (IsAlive(GlobalGorillaTransform))
                yield return GlobalGorillaTransform;
            if (GlobalPlayerManager.Instance == null)
                yield break;
            foreach (VRRig rig in GlobalPlayerManager.Instance.ActiveRigs)
                if (rig != null && !rig.isLocal && rig.headMesh != null)
                    yield return rig.headMesh.transform;
        }

        internal static Transform HitTarget(Collider hit)
        {
            var npc = hit.GetComponentInParent<GNPC>();
            if (npc != null)
                return npc.transform;
            if (GTPlayer.Instance != null && hit.transform.IsChildOf(GTPlayer.Instance.transform))
                return GlobalGorillaTransform;
            var rig = hit.GetComponentInParent<VRRig>();
            return rig != null && !rig.isLocal && rig.headMesh != null ? rig.headMesh.transform : null;
        }

        private bool Trace(Vector3 start, Vector3 end, float radius, out RaycastHit nearest, bool worldOnly = false)
        {
            Vector3 delta = end - start;
            nearest = default;
            float distance = delta.magnitude;
            if (distance <= .001f)
                return false;
            var hits = radius > 0f
                ? Physics.SphereCastAll(start, radius, delta / distance, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide)
                : Physics.RaycastAll(start, delta / distance, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            float closest = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (hit.distance >= closest || !RetroPlayerTargets.IsAttackCollider(hit.collider) || hit.transform.IsChildOf(transform)
                    || hit.collider.GetComponent<AGruntHornet>() != null || (worldOnly && HitTarget(hit.collider) != null))
                    continue;
                closest = hit.distance;
                nearest = hit;
            }
            return nearest.collider != null;
        }

        private bool ClearShot(Vector3 start, Transform target) =>
            !Trace(start, AimPoint(target), 0f, out var hit) || HitTarget(hit.collider) == target;

        public override bool CanSee(Transform target) => IsAlive(target) && ClearShot(EyePosition(), target);

        public override Transform Look()
        {
            Transform best = null;
            float bestScore = float.PositiveInfinity;
            foreach (var target in Targets())
            {
                Vector3 delta = Flat(AimPoint(target) - transform.position);
                if (delta.sqrMagnitude > SightRange * SightRange
                    || Vector3.Dot(transform.forward, delta.normalized) < .2f || !CanSee(target))
                    continue;
                float score = delta.sqrMagnitude * (target.GetComponent<HumanGrunt>() != null ? .25f : 1f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = target;
                }
            }
            return best;
        }

        private void AlertPlayer() => Alert(GlobalGorillaTransform);

        public void Alert(Transform target)
        {
            if (!IsAlive(target) || isDead || Gargantua.IsGargantua(target.GetComponentInParent<GNPC>()))
                return;
            enemy = target;
            lastSeen = Time.time;
            lastKnownFoot = FootPoint(target);
            lastKnownAim = AimPoint(target);
            nextRangeCheck = 0f;
            canRangeAttack = false;
            aimDirection = lastKnownAim - transform.position;
            StopTalking();
            PlaySound(alertSounds);
            Begin(State.Alert, "idle1", .35f);
        }

        protected override void Think()
        {
            float now = Time.time;
            PrescheduleThink(now);

            if (state == State.Scripted && now < stateEnds)
                return;

            if (enemy != null && !IsAlive(enemy))
            {
                var corpse = lastKnownFoot;
                enemy = null;
                enemyVisible = false;
                victoryStep = 0;
                Vector3 approach = corpse - Flat(corpse - transform.position).normalized * (50f * Unit);
                if (!Move(State.ApproachCorpse, approach, true, .35f))
                    Begin(State.ThreatDisplay, "threat", 5.933f);
                return;
            }

            if (TryDangerCover(now))
                return;

            enemyVisible = CanSee(enemy);
            if (enemyVisible)
            {
                lastSeen = now;
                lastKnownFoot = FootPoint(enemy);
                lastKnownAim = AimPoint(enemy);
            }
            else if (state != State.RangedAttack && state != State.HiddenRangeAttack && state != State.Suppress)
            {
                var replacement = Look();
                if (replacement != null && replacement != enemy)
                {
                    Alert(replacement);
                    return;
                }
            }

            if (heavyDamage && state != State.MeleeAttack && state != State.Flinch && state != State.TakeCover)
            {
                heavyDamage = false;
                Begin(State.Flinch, "smallflinch", .6f);
                return;
            }

            if (state == State.TakeCover || state == State.ApproachCorpse)
            {
                if (moving && now < stateEnds && !Arrived())
                    return;
                if (state == State.ApproachCorpse && Arrived())
                {
                    aimDirection = lastKnownFoot - transform.position;
                    Begin(State.VictoryDance, VictoryClips[0], VictoryTimes[0]);
                    return;
                }
                Begin(state == State.ApproachCorpse ? State.ThreatDisplay : State.Standoff,
                    state == State.ApproachCorpse ? "threat" : "idle1", state == State.ApproachCorpse ? 5.933f : 2f);
                return;
            }

            if (state == State.VictoryDance && enemy == null)
            {
                if (now < stateEnds)
                    return;
                if (++victoryStep < VictoryClips.Length)
                {
                    Begin(State.VictoryDance, VictoryClips[victoryStep], VictoryTimes[victoryStep]);
                    return;
                }
            }

            if ((state == State.Alert || state == State.MeleeAttack || state == State.Flinch || state == State.RangedAttack
                || state == State.HiddenRangeAttack || state == State.Suppress || state == State.ThreatDisplay
                || state == State.Failed) && now < stateEnds)
                return;

            if (!IsAlive(enemy) || now > lastSeen + 8f)
            {
                enemy = null;
                if (state != State.Idle)
                    Begin(State.Idle, "idle1");
                return;
            }

            Vector3 direction = Flat(lastKnownAim - transform.position);
            float distance = Vector3.Distance(lastKnownAim, WorldSpaceCenter());
            float facing = Vector3.Dot(transform.forward, direction.normalized);
            if (enemyVisible && distance <= MeleeRange && facing >= .6f)
            {
                StartMelee();
                return;
            }
            if (CheckRangeAttack(facing, distance) && HasSquadSlot(State.RangedAttack, 2))
            {
                StartRange(State.RangedAttack);
                return;
            }
            if (enemyVisible && distance <= MeleeRange)
            {
                aimDirection = direction;
                if (state != State.Standoff)
                    Begin(State.Standoff, "idle1", 2f);
                return;
            }
            if (!HasSquadSlot(State.Chasing, 1))
            {
                aimDirection = direction;
                if (state != State.Standoff)
                    Begin(State.Standoff, "idle1", 2f);
                return;
            }
            if (!Move(State.Chasing, lastKnownFoot, false, ChaseStopDistance))
            {
                aimDirection = direction;
                Begin(State.Failed, "idle1", .55f);
            }
        }

        private bool CheckRangeAttack(float facing, float distance)
        {
            if (!enemyVisible || distance < MeleeRange || distance > SightRange || facing < .5f)
                return false;
            if (Time.time >= nextRangeCheck)
            {
                canRangeAttack = ClearShot(MuzzlePosition, enemy);
                nextRangeCheck = Time.time + (canRangeAttack ? Random.Range(2f, 5f) : .2f);
            }
            else if (canRangeAttack && !ClearShot(MuzzlePosition, enemy))
            {
                canRangeAttack = false;
                nextRangeCheck = Time.time + .2f;
            }
            return canRangeAttack;
        }

        private bool HasSquadSlot(State task, int capacity)
        {
            if (currentSquad == null)
                return true;
            var leader = currentSquad.Leader?.NPC as AGrunt;
            if (leader != null && leader != this && !leader.IsDead && leader.state == task)
                capacity--;
            foreach (var member in currentSquad.SquadMembers)
                if (member.NPC is AGrunt grunt && grunt != this && grunt != leader && !grunt.IsDead && grunt.state == task)
                    capacity--;
            return capacity > 0;
        }

        private bool TryDangerCover(float now)
        {
            if (now < nextCover || state == State.TakeCover)
                return false;
            ScentManager.GetScentFromPosition(transform.position, 8f, out var scent);
            if (scent == null || scent == lastDanger || (scent.ScentKind != ScentManager.Scents.Explosion
                && scent.ScentKind != ScentManager.Scents.SmellDanger))
                return false;
            lastDanger = scent;
            nextCover = now + 2f;
            return TakeCover(scent.transform.position);
        }

        private bool TakeCover(Vector3 threat)
        {
            if (!OnNavMesh)
                return false;
            Vector3 away = Flat(transform.position - threat).normalized;
            if (away == Vector3.zero)
                away = -transform.forward;
            var path = new NavMeshPath();
            foreach (float angle in new[] { 90f, -90f, 45f, -45f, 0f })
            {
                Vector3 candidate = transform.position + Quaternion.AngleAxis(angle, Vector3.up) * away * 3f;
                if (!NavMesh.SamplePosition(candidate, out var hit, 1f, agent.areaMask)
                    || !Trace(threat + Vector3.up * .5f, hit.position + Vector3.up * 1f, 0f, out _, true)
                    || !agent.CalculatePath(hit.position, path) || path.status != NavMeshPathStatus.PathComplete)
                    continue;
                if (Move(State.TakeCover, hit.position, false, .25f))
                    return true;
            }
            return false;
        }

        private bool Move(State next, Vector3 goal, bool walk, float stopDistance)
        {
            bool newMove = !moving || state != next;
            if (OnNavMesh && next == State.Chasing)
            {
                if (!FollowChasePath(goal, newMove))
                    return false;
                moving = true;
                state = next;
                Play("run");
                return true;
            }

            if (OnNavMesh && (newMove || (Time.time >= nextPathCheck && (moveGoal - goal).sqrMagnitude > .09f)))
            {
                if (!NavMesh.SamplePosition(goal, out var hit, 1.5f, agent.areaMask))
                    return false;
                if (!agent.SetDestination(hit.position))
                    return false;
                agent.stoppingDistance = stopDistance;
                agent.speed = walk ? WalkSpeed : RunSpeed;
                agent.isStopped = false;
                moveGoal = goal;
                nextPathCheck = Time.time + .2f;
            }
            if (OnNavMesh && !newMove && !agent.pathPending &&
                (agent.pathStatus == NavMeshPathStatus.PathInvalid ||
                 (agent.pathStatus == NavMeshPathStatus.PathPartial && Arrived())))
                return false;
            if (!OnNavMesh)
                moveGoal = goal;
            if (newMove)
                stateEnds = Time.time + (next == State.Chasing ? 8f : 4f);
            moving = true;
            state = next;
            Play(walk ? "walk" : "run");
            return true;
        }

        private bool FollowChasePath(Vector3 goal, bool newMove)
        {
            float now = Time.time;
            Vector3 position = agent.nextPosition;
            if (newMove || (position - lastProgressPosition).sqrMagnitude >= .0225f)
            {
                lastProgressPosition = position;
                lastProgressTime = now;
            }

            bool hasRoute = agent.hasPath && !agent.isPathStale &&
                agent.pathStatus != NavMeshPathStatus.PathInvalid && !Arrived();
            bool stalled = now - lastProgressTime >= .85f;
            if (!newMove && (agent.pathPending || now < nextPathCheck ||
                (hasRoute && !stalled && (moveGoal - goal).sqrMagnitude <= .09f)))
                return true;

            nextPathCheck = now + .3f;
            moveGoal = goal;
            if (!TrySetChasePath(goal))
                return hasRoute && !stalled;

            agent.speed = RunSpeed;
            agent.stoppingDistance = ChaseStopDistance;
            agent.isStopped = false;
            if (stalled)
                lastProgressTime = now;
            return true;
        }

        private bool TrySetChasePath(Vector3 goal)
        {
            var path = new NavMeshPath();
            Vector3 position = agent.nextPosition;
            Vector3 ground = goal;
            if (Trace(goal + Vector3.up * .2f, goal - Vector3.up * 6f, 0f, out var floor, worldOnly: true))
                ground = floor.point;

            Vector3 partialEnd = position;
            float bestPartialDistance = (ground - position).sqrMagnitude;
            bool foundPartial = false;
            bool TryDestination(Vector3 point, float radius)
            {
                if (!NavMesh.SamplePosition(point, out var hit, radius, NavFilter) ||
                    !agent.CalculatePath(hit.position, path))
                    return false;

                var corners = path.corners;
                if (corners.Length < 2)
                    return false;
                Vector3 end = corners[corners.Length - 1];
                if ((end - position).sqrMagnitude <= .16f)
                    return false;
                if (path.status == NavMeshPathStatus.PathComplete)
                    return agent.SetPath(path);

                float distance = (ground - end).sqrMagnitude;
                if (path.status == NavMeshPathStatus.PathPartial && distance < bestPartialDistance)
                {
                    bestPartialDistance = distance;
                    partialEnd = end;
                    foundPartial = true;
                }
                return false;
            }

            if (TryDestination(ground, 1f))
                return true;

            Vector3 towardAgent = Flat(position - ground).normalized;
            if (towardAgent == Vector3.zero)
                towardAgent = -transform.forward;
            foreach (float angle in ApproachAngles)
            {
                Vector3 candidate = ground + Quaternion.AngleAxis(angle, Vector3.up) * towardAgent * 2f;
                if ((position - candidate).sqrMagnitude < (position - ground).sqrMagnitude &&
                    TryDestination(candidate, 1f))
                    return true;
            }

            return foundPartial && agent.CalculatePath(partialEnd, path) &&
                path.status == NavMeshPathStatus.PathComplete && agent.SetPath(path);
        }

        private static readonly float[] ApproachAngles = { 0f, 45f, -45f, 85f, -85f };

        private bool Arrived() => OnNavMesh
            ? !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + .1f
            : Flat(moveGoal - transform.position).sqrMagnitude < .24f;

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;

        protected internal override void UpdatePossessedMotion(Vector3 localVelocity)
        {
            if (!OnNavMesh || Time.time < possessedAnimationUntil) return;
            bool sprint = agent.speed > PossessedGroundSpeed(agent.speed, false) + .01f;
            Play(localVelocity.sqrMagnitude <= .01f ? "idle1" : sprint ? "run" : "walk");
        }

        private Vector3 possessedAim;
        protected internal override bool PossessedMovementLocked => Time.time < possessedAnimationUntil;
        private float possessedAnimationUntil;

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isBeingMindControlled) return;
            if (isDead)
                return;
            if (!canThink)
            {
                if (wasThinking)
                    StopMoving();
                wasThinking = false;
                return;
            }
            wasThinking = true;
            Vector3 direction = aimDirection;
            if (moving)
            {
                direction = OnNavMesh ? agent.desiredVelocity : Flat(moveGoal - transform.position);
                if (!OnNavMesh)
                    MoveWithoutNavMesh(direction);
            }
            if (Flat(direction).sqrMagnitude > .001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(Flat(direction)),
                    (moving ? 100f : 110f) * Time.fixedDeltaTime);
        }

        private void MoveWithoutNavMesh(Vector3 direction)
        {
            float stop = state == State.ApproachCorpse ? .35f : MeleeRange * .68f;
            if (direction.sqrMagnitude <= stop * stop || Vector3.Dot(transform.forward, direction.normalized) < .65f)
                return;
            Vector3 next = transform.position + transform.forward * ((state == State.ApproachCorpse ? WalkSpeed : RunSpeed) * Time.fixedDeltaTime);
            if (Trace(transform.position + Vector3.up * .7f, next + Vector3.up * .7f, (hull != null ? hull.radius : .42f) * .85f, out _))
                return;
            if (Physics.Raycast(next + Vector3.up * .35f, Vector3.down, out var ground, .9f, groundLayer, QueryTriggerInteraction.Ignore)
                && !ground.transform.IsChildOf(transform) && ground.normal.y >= .6f)
                transform.position = ground.point;
        }

        private void StopMoving()
        {
            moving = false;
            if (OnNavMesh)
            {
                agent.isStopped = true;
                if (agent.hasPath || agent.pathPending)
                    agent.ResetPath();
            }
        }

        private void StartMelee()
        {
            aimDirection = lastKnownAim - transform.position;
            PlaySound(attackSounds);
            StopTalking();
            Begin(State.MeleeAttack, Random.value < .5f ? "mattack2" : "mattack3", 1f);
        }

        private void StartRange(State attack)
        {
            if (attack != State.HiddenRangeAttack)
                aimDirection = lastKnownAim - transform.position;
            float pitch = Mathf.Atan2(-aimDirection.y, Flat(aimDirection).magnitude) * Mathf.Rad2Deg;
            if (animator != null)
                animator.SetFloat("AimPitch", Mathf.InverseLerp(-30f, 45f, pitch));
            Begin(attack, "hornetattack", 1.5f);
        }

        private void Begin(State next, string clip, float duration = 0f)
        {
            state = next;
            stateEnds = Time.time + duration;
            firedEvents = 0;
            HandleStateChange();
            Play(clip, duration > 0f);
        }

        protected override void HandleStateChange() => StopMoving();

        private void Play(string clip, bool restart = false)
        {
            if (!restart && animationName == clip)
                return;
            animationName = clip;
            int hash = Animator.StringToHash("Base Layer." + clip);
            if (animator != null && animator.HasState(0, hash))
                animator.CrossFadeInFixedTime(hash, .07f, 0, 0f);
        }

        public override string GetCurrentState() => state.ToString();

        public override void HandleForceChangeState(string newState)
        {
            if (isDead || string.IsNullOrWhiteSpace(newState))
                return;
            switch (newState.ToLowerInvariant())
            {
                case "idle":
                case "patrol":
                    enemy = null;
                    aimDirection = Vector3.zero;
                    Begin(State.Idle, "idle1");
                    return;
                case "dead":
                    ForceKill();
                    return;
                case "alert":
                case "chase":
                case "chasing":
                    Alert(Look() ?? GlobalGorillaTransform);
                    return;
                case "rangedattack":
                case "suppress":
                    StartRange(newState.Equals("Suppress", StringComparison.OrdinalIgnoreCase) ? State.Suppress : State.RangedAttack);
                    return;
                case "hiddenrangeattack":
                    if (SetupHiddenAttack()) StartRange(State.HiddenRangeAttack);
                    else Begin(State.Standoff, "idle1", 2f);
                    return;
                case "meleeattack":
                    StartMelee();
                    return;
                case "takecover":
                    TakeCover(lastKnownFoot);
                    return;
                case "standoff":
                    Begin(State.Standoff, "idle1", 2f);
                    return;
                case "threatdisplay":
                    Begin(State.ThreatDisplay, "threat", 5.933f);
                    return;
                case "victorydance":
                    enemy = null;
                    victoryStep = 0;
                    Begin(State.VictoryDance, VictoryClips[0], VictoryTimes[0]);
                    return;
            }
            if (animator != null && animator.HasState(0, Animator.StringToHash("Base Layer." + newState)))
            {
                Begin(State.Scripted, newState, .1f);
                waitForScriptedClip = true;
            }
        }

        private bool waitForScriptedClip;

        protected override void Update()
        {
            base.Update();
            if (!isDead && agent != null && !OnNavMesh && Time.time >= nextNavBind)
            {
                nextNavBind = Time.time + .5f;
                BindAgent();
            }
            if (state != State.Scripted || !waitForScriptedClip || animator == null)
                return;
            var info = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (info.IsName("Base Layer." + animationName) && info.speed > 0f)
            {
                stateEnds = Time.time + info.length / info.speed;
                waitForScriptedClip = false;
            }
        }

        private bool SetupHiddenAttack()
        {
            if (!IsAlive(enemy))
                return false;
            Vector3 sideways = Vector3.Cross(Vector3.up, Flat(lastKnownAim - transform.position)).normalized;
            foreach (float distance in new[] { 128f, -128f, 256f, -256f })
            {
                Vector3 offset = sideways * (distance * Unit);
                if (Trace(MuzzlePosition, MuzzlePosition + offset, 0f, out _, true)
                    || Trace(MuzzlePosition + offset, lastKnownAim, 0f, out _, true))
                    continue;
                aimDirection = offset;
                return true;
            }
            return false;
        }

        protected override void OnDie()
        {
            StopTalking();
            PlaySound(deathSounds);
            Begin(State.Dead, deathClip, deathDuration);
            if (agent != null)
                agent.enabled = false;
            Destroy(gameObject, 16f);
        }

        private AudioSource voice, weapon, body;
        private AudioClip[] idleSounds, alertSounds, attackSounds, deathSounds, painSounds;
        private AudioClip[] fireSounds, hitSounds, missSounds, leftSteps, rightSteps, bodyDrops;
        private AudioClip[] hornetBuzz, hornetHit;
        private readonly Dictionary<string, AudioClip> scriptedSounds = new Dictionary<string, AudioClip>();
        private Transform[] armorBones;
        private MeshRenderer flash;
        private float flashUntil;
        private string deathClip = "diesimple";
        private float deathDuration = 1f;
        private int ricochetFrame = -1;
        private const SpawnFlags GagFlag = (SpawnFlags)2;

        private void InitializeEffects()
        {
            voice = GetComponent<AudioSource>();
            if (voice == null) voice = NewSource();
            weapon = NewSource();
            body = NewSource();
            idleSounds = LoadNumbered("ag_idle", 1, 2, 3, 4);
            alertSounds = LoadNumbered("ag_alert", 1, 3, 4, 5);
            attackSounds = LoadNumbered("ag_attack", 1, 2, 3);
            deathSounds = LoadNumbered("ag_die", 1, 4, 5);
            painSounds = LoadNumbered("ag_pain", 1, 2, 3, 4, 5);
            fireSounds = LoadNumbered("ag_fire", 1, 2, 3);
            hornetBuzz = LoadNumbered("ag_buzz", 1, 2, 3);
            hornetHit = LoadNumbered("ag_hornethit", 1, 2, 3);
            hitSounds = LoadNumbered("zombie_claw_strike", 1, 2, 3);
            missSounds = LoadNumbered("zombie_claw_miss", 1, 2);
            leftSteps = LoadNumbered("pl_ladder", 2, 4);
            rightSteps = LoadNumbered("pl_ladder", 1, 3);
            bodyDrops = LoadNumbered("bodydrop", 1, 4);
            foreach (string name in new[] { "bullet_hit1", "bullet_hit2", "ag_alert3", "ag_alert1" })
                scriptedSounds[name] = Plugin.Instance.LoadAsset<AudioClip>(name);
            armorBones = new[] { "Bip01 Pelvis", "Bip01 Spine3", "Bip01 L Arm", "Bip01 L Arm1",
                "Bip01 R Arm", "Bip01 R Arm1", "Bip01 L Foot", "Bip01 R Foot" }.Select(FindBone).ToArray();
            var material = Plugin.Instance.LoadAsset<Material>("agrunt_muzzleflash");
            if (material != null)
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "Hornet Muzzle Flash";
                quad.transform.SetParent(transform, false);
                quad.transform.localScale = Vector3.one * .38f;
                var collider = quad.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                flash = quad.GetComponent<MeshRenderer>();
                flash.sharedMaterial = material;
                flash.enabled = false;
            }
        }

        private AudioSource NewSource()
        {
            var source = gameObject.AddEmitter();
            source.spatialBlend = 1f;
            source.playOnAwake = false;
            source.maxDistance = 30f;
            return source;
        }

        private static AudioClip[] LoadNumbered(string prefix, params int[] indices) =>
            indices.Select(i => Plugin.Instance.LoadAsset<AudioClip>(prefix + i)).Where(clip => clip != null).ToArray();

        private void PlaySound(AudioClip[] sounds) => PlaySound(voice, sounds);

        internal static void PlaySound(AudioSource source, AudioClip[] sounds)
        {
            if (source != null && sounds != null && sounds.Length > 0)
                source.PlayOneShot(sounds[Random.Range(0, sounds.Length)]);
        }

        private void StopTalking()
        {
            nextSpeak = nextWord = Time.time + Random.Range(10f, 20f);
        }

        private void PrescheduleThink(float now)
        {
            if (now < nextSpeak || now < nextWord || idleSounds.Length == 0)
                return;
            if (enemy == null && HasFlag(GagFlag))
            {
                nextSpeak = now + 3f;
                return;
            }
            int pick = Random.Range(0, idleSounds.Length);
            if (pick == lastWord)
                pick = (pick + 1) % idleSounds.Length;
            lastWord = pick;
            voice.PlayOneShot(idleSounds[pick]);
            if (Random.value < .1f)
                StopTalking();
            else
                nextWord = now + Random.Range(.5f, 1f);
        }

        internal void HandleAnimationEvent(AnimationEvent evt)
        {
            if (isDead)
            {
                if (evt.intParameter == 2002)
                    PlaySound(body, bodyDrops);
                return;
            }
            if (!canThink && state != State.Scripted && !isBeingMindControlled)
                return;
            if (isBeingMindControlled && evt.intParameter is not (10 or 11) &&
                (!PossessedMovementLocked || evt.isFiredByAnimator && !IsPossessedHornetClip(evt.animatorClipInfo.clip)))
                return;
            switch (evt.intParameter)
            {
                case >= 1 and <= 5 when state == State.RangedAttack || state == State.Suppress
                    || state == State.HiddenRangeAttack || state == State.Scripted:
                    uint shot = 1u << Mathf.RoundToInt(evt.time * 24f);
                    if ((firedEvents & shot) == 0)
                    {
                        firedEvents |= shot;
                        FireHornet();
                    }
                    break;
                case 10:
                    PlaySound(body, leftSteps);
                    break;
                case 11:
                    PlaySound(body, rightSteps);
                    break;
                case 12 when state == State.MeleeAttack || state == State.Scripted:
                case 13 when state == State.MeleeAttack || state == State.Scripted:
                    Punch(evt.intParameter == 12);
                    break;
                case 1003 when state == State.Scripted:
                    ScriptEvent?.Invoke(evt.stringParameter);
                    break;
                case 1004 when state == State.Scripted:
                case 1008 when state == State.Scripted:
                    if (scriptedSounds.TryGetValue(evt.stringParameter, out var clip) && clip != null)
                        (evt.intParameter == 1008 ? voice : body).PlayOneShot(clip);
                    break;
            }
        }

        internal static bool IsPossessedHornetClip(AnimationClip clip) => clip &&
            clip.name.Contains("hornetattack", StringComparison.OrdinalIgnoreCase);

        private void FireHornet()
        {
            Vector3 start = MuzzlePosition;
            if (isBeingMindControlled)
            {
                if (PossessedMovementLocked) FireHornetAlong(start, (possessedAim - start).normalized, null);
                return;
            }
            Vector3 direction = enemyVisible && IsAlive(enemy) && state != State.HiddenRangeAttack
                ? (AimPoint(enemy) - start).normalized : transform.forward;
            if (enemyVisible && IsAlive(enemy) && state != State.HiddenRangeAttack && !ClearShot(start, enemy))
                return;
            FireHornetAlong(start, direction, enemy);
        }

        protected internal override float PossessedAttackInterval => .27f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            if (PossessedMovementLocked) return true;
            possessedAim = PossessionAimPoint(aim, 55f);
            Begin(State.RangedAttack, "hornetattack", 1.5f);
            possessedAnimationUntil = stateEnds;
            return true;
        }

        private void FireHornetAlong(Vector3 start, Vector3 direction, Transform target)
        {
            Vector3 launch = start + direction * (32f * Unit);
            if (Trace(start, launch, .06f, out var obstruction))
            {
                launch = start + direction * Mathf.Max(0f, obstruction.distance - .075f);
                if (HitTarget(obstruction.collider) is Transform closest && !CanHurt(closest))
                    return;
            }
            var prefab = Plugin.Instance.HornetPrefab;
            if (prefab == null)
                return;
            LaunchHornet(prefab, launch, direction, target, visualOnly: false);
            PhysNetworking.PublishPossessionHornet(this, launch, direction);
        }

        internal override void ReplayPossessionHornet(Vector3 launch, Vector3 direction)
        {
            var prefab = Plugin.Instance?.HornetPrefab;
            if (prefab) LaunchHornet(prefab, launch, direction, null, visualOnly: true);
        }

        private void LaunchHornet(GameObject prefab, Vector3 launch, Vector3 direction, Transform target, bool visualOnly)
        {
            var hornet = Instantiate(prefab, launch, Quaternion.LookRotation(direction));
            hornet.AddComponent<AGruntHornet>().Launch(this, target, direction, hornetBuzz, hornetHit, visualOnly);
            PlaySound(weapon, fireSounds);
            if (flash != null)
            {
                flash.transform.position = launch;
                flash.transform.rotation = Camera.main != null ? Camera.main.transform.rotation : Quaternion.LookRotation(direction);
                flash.enabled = true;
                flashUntil = Time.time + .09f;
            }
        }

        private void LateUpdate()
        {
            if (flash != null && flash.enabled && Time.time >= flashUntil)
                flash.enabled = false;
        }

        private void Punch(bool left)
        {
            Vector3 start = WorldSpaceCenter();
            Vector3 end = start + transform.forward * MeleeRange;
            Transform victim = Trace(start, end, .25f, out var hit) ? HitTarget(hit.collider) : null;
            if (victim == null && IsAlive(enemy) && CanSee(enemy))
            {
                Vector3 delta = AimPoint(enemy) - start;
                if (Flat(delta).magnitude <= MeleeRange && Mathf.Abs(delta.y) <= .55f
                    && Vector3.Dot(transform.forward, Flat(delta).normalized) >= .75f
                    && !Trace(start, AimPoint(enemy), 0f, out _))
                    victim = enemy;
            }
            if (victim == null || !CanHurt(victim))
            {
                PlaySound(weapon, missSounds);
                return;
            }
            ApplyDamage(victim, 20f, DamageType.Crush, this);
            PlaySound(weapon, hitSounds);
            if (victim == GlobalGorillaTransform && GTHealth.Instance != null)
                GTHealth.Instance.DoLaunch(transform.right * (left ? 250f * Unit : -250f * Unit));
            if (victim.TryGetComponent<GNPC>(out var npc))
                npc.OnBleedEffect(hit.collider != null ? hit.point : MuzzlePosition, .45f);
        }

        protected internal override void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction)
        {
            if (!CanHurt(target.transform)) return;
            ApplyDamage(target.transform, 20f, DamageType.Crush, this);
            PlaySound(weapon, hitSounds);
            target.OnBleedEffect(point, .45f);
        }

        internal static bool CanHurt(Transform target) =>
            IsAlive(target) && (!target.TryGetComponent<GNPC>(out var npc) || IsEnemy(npc));

        internal static void ApplyDamage(Transform target, float damage, DamageType type, GNPC source = null)
        {
            if (target.TryGetComponent<GNPC>(out var npc))
                npc.TakeDamage(damage, type, Attacker);
            else if (target == GlobalGorillaTransform && GTHealth.Instance != null)
                GTHealth.Instance.Damage(damage, type, Attacker);
            else RetroPlayerTargets.DamageRemote(target, damage, Attacker, source, type);
        }

        internal bool IsArmoredHit(Vector3 point)
        {
            if (head != null && Vector3.Distance(point, head.position + transform.forward * .13f) <= .22f)
                return false;
            foreach (var bone in armorBones)
                if (bone != null && (point - bone.position).sqrMagnitude <= .30f * .30f)
                    return true;
            return false;
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 point, Vector3 normal)
        {
            if (isDead || damage <= 0f)
                return;
            if ((type == DamageType.Bullet || type == DamageType.Slash || type == DamageType.Crush)
                && IsArmoredHit(point))
            {
                damage = Mathf.Max(.1f, damage - 20f);
                if (ricochetFrame != Time.frameCount || Random.value < 1f / 11f)
                {
                    Usings.SpawnRic(point, normal.sqrMagnitude > .001f ? Quaternion.LookRotation(normal) : Quaternion.identity);
                    ricochetFrame = Time.frameCount;
                }
            }
            else
            {
                OnBleedEffect(point);
            }
            if (damage >= currentHealth)
            {
                if (head != null && Vector3.Distance(point, head.position) < .24f)
                {
                    deathClip = "diehead";
                    deathDuration = 1.25f;
                }
                else if (Vector3.Dot(transform.forward, normal) > .5f)
                {
                    deathClip = "diebackward";
                    deathDuration = 35f / 15f;
                }
                else if (Vector3.Dot(transform.forward, normal) < -.5f)
                {
                    deathClip = "dieforward";
                    deathDuration = 1.25f;
                }
            }
            base.TakeDamage(damage, type, point, normal);
        }

        public override Color GetBloodColor() => new Color(.56f, .8f, .12f);
        public override void OnBleedEffect(Vector3 hit, float size = 1f) =>
            BloodSystem.SplashBlood(hit, size, new[] { .56f, .8f, .12f });

        protected override void OnTakeDamage(float damage)
        {
            if (damage <= 0f || currentHealth <= 0f)
                return;
            if (damage >= 20f)
                heavyDamage = true;
            if (state == State.VictoryDance || state == State.ApproachCorpse || state == State.ThreatDisplay)
                Begin(State.Idle, "idle1");
            if (Time.time >= nextPain)
            {
                PlaySound(painSounds);
                nextPain = Time.time + .6f;
            }
        }
    }

    internal sealed class AGruntAnimationEvents : MonoBehaviour
    {
        internal AGrunt Owner;
        public void OnAGruntEvent(AnimationEvent evt) => Owner?.HandleAnimationEvent(evt);
    }

    internal sealed class AGruntHornet : MonoBehaviour
    {
        private AGrunt owner;
        private Transform target;
        private Rigidbody body;
        private SphereCollider sphere;
        private Vector3 flight;
        private Vector3 lastKnown;
        private AudioSource source;
        private AudioClip[] buzzSounds, hitSounds;
        private float nextTrack;
        private float expires;
        private bool red;
        private bool impacted, visualOnly;

        internal void Launch(AGrunt shooter, Transform enemy, Vector3 direction, AudioClip[] buzz, AudioClip[] hit, bool visualOnly = false)
        {
            owner = shooter;
            this.visualOnly = visualOnly;
            target = enemy;
            lastKnown = AGrunt.IsAlive(target) ? AGrunt.AimPoint(target) : transform.position + direction * 20f;
            body = GetComponent<Rigidbody>();
            sphere = GetComponent<SphereCollider>();
            source = GetComponentInChildren<AudioSource>();
            buzzSounds = buzz;
            hitSounds = hit;
            red = Random.value < .4f;
            nextTrack = Time.time + .1f;
            expires = Time.time + 3.5f;
            flight = direction * 5.7f;
            body.isKinematic = true;
            body.useGravity = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            sphere.isTrigger = true;
            foreach (var particle in GetComponentsInChildren<ParticleSystem>())
            {
                var main = particle.main;
                main.startColor = red ? new Color(1f, .16f, .06f) : new Color(1f, .5f, 0f);
            }
        }

        private void FixedUpdate()
        {
            if (impacted)
                return;
            if (Time.time >= expires)
            {
                Destroy(gameObject);
                return;
            }
            if (Time.time >= nextTrack)
                Track();
            Vector3 step = flight * Time.fixedDeltaTime;
            if (step.sqrMagnitude <= .000001f)
                return;
            Vector3 direction = step.normalized;
            var hits = Physics.SphereCastAll(body.position, sphere.radius, direction, step.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var hit in hits)
            {
                if (!RetroPlayerTargets.IsAttackCollider(hit.collider) || hit.collider.GetComponent<AGruntHornet>() != null ||
                    (owner != null && hit.transform.IsChildOf(owner.transform)))
                    continue;
                Transform victim = AGrunt.HitTarget(hit.collider);
                if (victim != null && !AGrunt.CanHurt(victim))
                {
                    flight = Vector3.Reflect(direction, hit.normal) * flight.magnitude;
                    body.MovePosition(body.position + direction * Mathf.Max(0f, hit.distance - .01f));
                    return;
                }
                body.position += direction * hit.distance;
                Impact(victim);
                return;
            }
            body.MovePosition(body.position + step);
            body.MoveRotation(Quaternion.LookRotation(direction));
        }

        private void Track()
        {
            nextTrack = Time.time + (red ? Random.Range(.1f, .3f) : .1f);
            if (AGrunt.IsAlive(target))
                lastKnown = AGrunt.AimPoint(target);
            Vector3 goal = (lastKnown - body.position).normalized;
            Vector3 current = flight.normalized;
            float dot = Vector3.Dot(goal, current);
            if (dot < .5f)
                AGrunt.PlaySound(source, buzzSounds);
            Vector3 blended = (current + goal + Random.insideUnitSphere * .1f).normalized;
            flight = blended * (red ? 11.4f * (dot <= 0f ? .25f : dot) : 15.2f);
        }

        private void Impact(Transform victim)
        {
            impacted = true;
            sphere.enabled = false;
            if (!visualOnly && AGrunt.CanHurt(victim))
                AGrunt.ApplyDamage(victim, 5f, DamageType.Bullet, owner);
            AGrunt.PlaySound(source, hitSounds);
            foreach (var renderer in GetComponentsInChildren<Renderer>())
                if (renderer is not ParticleSystemRenderer)
                    renderer.enabled = false;
            foreach (var particle in GetComponentsInChildren<ParticleSystem>())
                particle.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(gameObject, .5f);
        }

        internal void ShotDown()
        {
            if (!impacted)
                Impact(null);
        }
    }
}
