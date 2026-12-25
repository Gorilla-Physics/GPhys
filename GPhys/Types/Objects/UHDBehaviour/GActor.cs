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
using GPhys.Types.Maps.Source;
using GPhys.Types.Studio;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public abstract class GActor : GNPC, ISourceScriptBody
    {
        public const float HU = StudioAnimLibrary.HU;
        public enum NpcState { None, Idle, Alert, Combat, Script, Dead }

        protected StudioActor Actor;
        protected StudioAnimator Anim => Actor ? Actor.Animator : null;
        protected NavMeshAgent agent;
        // stand exactly here and never let the navmesh have an opinion. for people a map puts on a mark.
        internal Vector3? StandAt;
        protected NavMeshPath path;
        protected CapsuleCollider hull;
        public NpcState State { get; private set; } = NpcState.None;
        protected float stateTime;
        public string Activity { get; private set; }
        protected string MovementActivity = "ACT_WALK";
        protected Vector3 destination;
        protected bool moving;
        protected float idealYaw;
        protected bool hasIdealYaw;
        protected float yawSpeed = 250;
        protected float animDelay;
        Vector3 lastPosition;
        Vector3 replicaVelocity;
        float lastAppearanceSent = -100, replicaWaitUntil;
        bool dropDeployPending, dropDeploying, dropDeployHadThinkingDisabled;
        Vector3 dropDeployLanding, dropDeploySpawn, dropDeployRootPos, dropDeployCorrection;
        float dropDeployUntil, dropDeployStart, dropDeployDuration, dropDeployPrevCycle;
        const float DropDeployBlendTime = .75f;

        public StudioActor Body => Actor;
        public abstract string FaceName { get; }
        public abstract string LibraryName { get; }
        protected virtual float HullRadius => 13 * HU;
        protected virtual float HullHeight => 72 * HU;
        // source maps bring their own dots to walk on, everywhere else it's the navmesh.
        SourceNodeWalker legs;
        SourceNodeWalker Legs
        {
            get
            {
                var map = SourceNodeWalk.Active;
                if (!map || IsNetworkReplica) return legs = null;
                if (legs == null || legs.Map != map) legs = new SourceNodeWalker(this, map, HullRadius, HullHeight);
                return legs;
            }
        }
        internal SourceNodeWalker SourceLegs => Legs;
        protected virtual bool OffGround => false;
        bool AgentLive => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
        protected bool OnMesh => Legs != null ? !StandAt.HasValue && !OffGround : AgentLive;
        protected NavMeshQueryFilter Filter => new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        public Vector3 Velocity => IsNetworkReplica ? replicaVelocity : isBeingMindControlled ? possessedVelocity : Legs is { } walker ? walker.Velocity : OnMesh ? agent.velocity : Vector3.zero;
        protected Vector3 DesiredVelocity => Legs is { } walker ? walker.Heading * walker.Speed : OnMesh ? agent.desiredVelocity : Vector3.zero;
        public bool IsMoving => Velocity.sqrMagnitude > .01f;
        public bool IsDropDeploying => dropDeployPending || dropDeploying;
        public bool IsDead => isDead;
        public float Health => currentHealth;
        public float MaxHealth => maxHealth;

        protected override void InitializeGNPC()
        {
            path = new NavMeshPath();
            hull = GetComponent<CapsuleCollider>();
            if (!hull) hull = gameObject.AddComponent<CapsuleCollider>();
            hull.radius = HullRadius;
            hull.height = HullHeight;
            hull.center = Vector3.up * HullHeight * .5f;
            if (!TryGetComponent<Rigidbody>(out var body)) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            agent = GetComponent<NavMeshAgent>();
            if (!agent)
            {
                agent = gameObject.AddComponent<NavMeshAgent>();
                agent.agentTypeID = 0;
            }
            agent.updateRotation = false;
            agent.radius = HullRadius;
            agent.height = HullHeight;
            agent.acceleration = 20;
            agent.angularSpeed = 0;
            agent.autoBraking = true;
            deathCreatesRagdoll = false;
            if (IsNetworkReplica) replicaWaitUntil = Time.time + 3;
            else BuildBody();
            BindAgent();
            lastPosition = transform.position;
            idealYaw = transform.eulerAngles.y;
            base.InitializeGNPC();
            SetState(NpcState.Idle);
        }

        protected virtual string AppearanceToken => null;
        internal string NetworkAppearance => AppearanceToken ?? "";
        string replicaAppearance;

        internal void ReceiveAppearance(string token)
        {
            if (Actor && token == replicaAppearance) return;
            string previousFace = Actor ? FaceName : null;
            if (token.StartsWith("app-", StringComparison.Ordinal)) ApplyAppearanceToken(token);
            if (Actor && replicaAppearance == null && previousFace != FaceName)
            {
                Actor.RemoveFallbackBody();
                Actor = null;
            }
            if (!Actor) BuildBody();
            replicaAppearance = token;
        }
        protected virtual void ApplyAppearanceToken(string token) { }

        protected void BuildBody()
        {
            if (Actor) return;
            Actor = StudioActor.Create(gameObject, FaceName, LibraryName);
            if (!Actor) return;
            Actor.Animator.AnimEvent += e => { if (!isDead) HandleAnimEvent(e); };
            Actor.Nearby = NearbyLookCandidates;
            Actor.IsPlayer = t => t == GlobalGorillaTransform || t.GetComponentInParent<VRRig>() != null;
            Actor.IsMoving = t => VelocityOf(t).sqrMagnitude > .01f;
            Actor.Visible = t => CanSee(t);
            Actor.EyeOf = EyeOf;
            Actor.VelocityOf = VelocityOf;
            Actor.PointAlongPath = () => moving && OnMesh && agent.hasPath ? PointAlongPath(12 * 12 * HU) : (Vector3?)null;
            foreach (var t in Actor.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
            skinnedMeshRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
            OnBodyBuilt();
            SetActivity("ACT_IDLE");
        }

        protected virtual void OnBodyBuilt() { }

        public bool BeginDropshipDeploy(Vector3 landing)
        {
            if (isDead || IsNetworkReplica) return false;
            dropDeployLanding = landing;
            if (dropDeploying) return true;
            if (!dropDeployPending)
            {
                dropDeployPending = true;
                dropDeploySpawn = transform.position;
                if (agent) agent.enabled = false;
                dropDeployHadThinkingDisabled = disableThinking;
                disableThinking = true;
                if (Anim) StartDropDeploy();
            }
            return true;
        }

        void StartDropDeploy()
        {
            int sequence = Anim ? Anim.LookupSequence("Dropship_Deploy") : -1;
            if (sequence < 0)
            {
                dropDeployPending = false;
                transform.position = dropDeployLanding;
                disableThinking = dropDeployHadThinkingDisabled;
                return;
            }
            dropDeployPending = false;
            dropDeploying = true;
            transform.position = dropDeploySpawn;
            dropDeployDuration = Mathf.Max(.1f, Anim.SequenceDuration(sequence));
            dropDeployStart = Time.time;
            dropDeployUntil = dropDeployStart + dropDeployDuration;
            if (moving) StopMoving();
            if (agent)
            {
                if (agent.isOnNavMesh) agent.isStopped = true;
                agent.enabled = false;
            }
            Vector3 flat = Flat(dropDeployLanding - transform.position);
            if (flat.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(flat);
            Anim.SetSequence(sequence, true);
            Activity = "Dropship_Deploy";
            dropDeployPrevCycle = 0f;
            dropDeployRootPos = transform.position;
            // Where the MDL's own root motion would put us; whatever is left to the landing spot gets blended in at the end.
            Vector3 end = dropDeployRootPos;
            if (Anim.SequenceMovement(0f, 1f, out var full, out _)) end += transform.rotation * full;
            dropDeployCorrection = dropDeployLanding - end;
        }

        void UpdateDropDeploy()
        {
            if (isDead)
            {
                dropDeploying = false;
                disableThinking = dropDeployHadThinkingDisabled;
                return;
            }
            if (Time.time < dropDeployUntil)
            {
                StepDropDeployMotion();
                return;
            }
            dropDeploying = false;
            dropDeployPending = false;
            transform.position = dropDeployLanding;
            disableThinking = dropDeployHadThinkingDisabled;
            moving = false;
            BindAgent();
            if (Actor && !isDead)
            {
                if (!PlayActivityOnce("ACT_LAND")) SetActivity(IdleActivity);
            }
        }

        void StepDropDeployMotion()
        {
            float cycle = Anim.Sequence >= 0 ? Mathf.Clamp01(Anim.Cycle) : 1f;
            if (cycle < dropDeployPrevCycle) cycle = dropDeployPrevCycle;
            if (cycle > dropDeployPrevCycle && Anim.SequenceMovement(dropDeployPrevCycle, cycle, out var delta, out float yaw))
            {
                dropDeployRootPos += transform.rotation * delta;
                if (Mathf.Abs(yaw) > 1e-4f) transform.rotation = Quaternion.Euler(0, transform.eulerAngles.y + yaw, 0);
            }
            dropDeployPrevCycle = cycle;
            float blendTime = Mathf.Min(DropDeployBlendTime, dropDeployDuration * .4f);
            float remaining = dropDeployUntil - Time.time;
            float w = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(remaining / blendTime));
            transform.position = dropDeployRootPos + dropDeployCorrection * w;
        }

        protected void BindAgent()
        {
            if (!agent) return;
            if (Legs != null)
            {
                if (!agent.enabled) return;
                agent.enabled = false;
                if (StandAt is { } spot) transform.position = spot;
                return;
            }
            if (StandAt is { } mark)
            {
                if (!agent.enabled) return;
                agent.enabled = false;
                transform.position = mark;
                return;
            }
            agent.enabled = true;
            if (!OnMesh && NavMesh.SamplePosition(transform.position, out var floor, 2f, Filter)) agent.Warp(floor.position);
            if (OnMesh) agent.isStopped = !moving;
        }

        bool ISourceScriptBody.ScriptHeld => StandAt.HasValue;
        bool ISourceScriptBody.ScriptWatch(Transform target, float seconds)
        {
            if (!Actor) return false;
            Actor.AddLookTarget(target, 1f, Mathf.Max(.1f, seconds), .2f);
            return true;
        }

        // sitting on a train seat isn't on the navmesh, and the navmesh takes that personally.
        bool ISourceScriptBody.ScriptHold(Vector3? mark)
        {
            StandAt = mark;
            if (mark.HasValue && agent)
            {
                agent.enabled = false;
                transform.position = mark.Value;
            }
            else BindAgent();
            return true;
        }

        protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        protected Vector3 EyeOf(Transform t)
        {
            if (!t) return Vector3.zero;
            if (t == GlobalGorillaTransform) return SourcePlayerView.Eye(t);
            if (t.TryGetComponent<GActor>(out var actor) && actor.Actor) return actor.Actor.EyePosition();
            if (t.TryGetComponent<GNPC>(out var npc)) return npc.EyePosition();
            return t.position;
        }

        protected Vector3 VelocityOf(Transform t)
        {
            if (!t) return Vector3.zero;
            if (t.TryGetComponent<GActor>(out var actor)) return actor.Velocity;
            if (t.TryGetComponent<NavMeshAgent>(out var a) && a.isActiveAndEnabled) return a.velocity;
            var body = t.GetComponentInParent<Rigidbody>();
            if (body && !body.isKinematic) return body.linearVelocity;
            if (t == GlobalGorillaTransform && GorillaLocomotion.GTPlayer.Instance != null)
                return GorillaLocomotion.GTPlayer.Instance.RigidbodyVelocity;
            return Vector3.zero;
        }

        IEnumerable<Transform> NearbyLookCandidates()
        {
            var player = GlobalGorillaTransform;
            if (player) yield return player;
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc && npc != this && !npc.IsDeadNPC()) yield return npc.transform;
            int n = Physics.OverlapSphereNonAlloc(transform.position, 30 * 12 * HU, propHits, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var body = propHits[i].attachedRigidbody;
                if (body && !body.isKinematic && body.linearVelocity.sqrMagnitude > 1 && !body.GetComponentInParent<GNPC>())
                    yield return body.transform;
            }
        }
        readonly Collider[] propHits = new Collider[32];

        protected Vector3 PointAlongPath(float distance)
        {
            if (Legs is { } walker) return walker.Along(distance);
            var corners = agent.path.corners;
            Vector3 from = transform.position;
            for (int i = 0; i < corners.Length; i++)
            {
                float d = Vector3.Distance(from, corners[i]);
                if (d >= distance) return from + (corners[i] - from).normalized * distance;
                distance -= d;
                from = corners[i];
            }
            return from;
        }

        public override Vector3 EyePosition() => Actor ? Actor.EyePosition() : transform.position + Vector3.up * 64 * HU;

        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * HullHeight * .5f;

        protected RaycastHit Trace(Vector3 origin, Vector3 direction, float range)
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

        protected bool ClearLine(Vector3 from, Vector3 to, Transform target)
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

        protected bool InViewCone(Vector3 point, float fov = -.4f)
        {
            Vector3 d = Flat(point - transform.position);
            return d.sqrMagnitude < .0001f || Vector3.Dot(Flat(transform.forward).normalized, d.normalized) > fov;
        }

        protected void SetState(NpcState state)
        {
            if (state == State) return;
            var old = State;
            State = state;
            stateTime = Time.time;
            if (Actor)
            {
                Actor.InCombat = state == NpcState.Combat;
                Actor.InScript = state == NpcState.Script;
            }
            OnStateChange(old, state);
        }

        protected virtual void OnStateChange(NpcState old, NpcState state)
        {
            if (Actor) Actor.PlayExpression(ExpressionForState(state));
        }

        protected virtual string ExpressionForState(NpcState state) => null;

        public override string GetCurrentState() => State + (Activity != null ? " " + Activity : "");

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse(newState, true, out NpcState s)) SetState(s);
        }

        public bool SetActivity(string activity, bool restart = false)
        {
            if (!Anim) return false;
            if (!restart && Activity == activity && Anim.Current?.activity == activity && !Anim.SequenceFinished) return true;
            if (!Anim.Library.HasActivity(activity)) return false;
            if (!Anim.SetActivity(activity, restart || Activity != activity || Anim.SequenceFinished)) return false;
            Activity = activity;
            return true;
        }

        protected bool PlayActivityOnce(string activity)
        {
            if (!SetActivity(activity, true)) return false;
            StopMoving();
            animDelay = Time.time + Mathf.Max(.1f, Anim.SequenceDuration());
            return true;
        }

        protected bool PlayingOnce => Time.time < animDelay && Anim && !Anim.SequenceFinished;

        protected virtual void HandleAnimEvent(StudioAnimLibrary.Event e)
        {
            switch (e.id)
            {
                case 6004: case 6005: case 6006: case 6007:
                    PlayFootstep(e.id == 6004 || e.id == 6006 ? 0 : 1, e.id <= 6005);
                    break;
            }
        }

        protected virtual void PlayFootstep(int side, bool run) { }

        protected bool TryPath(Vector3 target, out Vector3 goal, float sample = 1.8f)
        {
            goal = default;
            if (!OnMesh) BindAgent();
            if (Legs is { } walker) return OnMesh && walker.Plan(target, sample, out goal);
            if (!OnMesh || !NavMesh.SamplePosition(target, out var hit, sample, Filter)) return false;
            goal = hit.position;
            return agent.CalculatePath(goal, path) && path.status == NavMeshPathStatus.PathComplete &&
                SourceGroundRoute.Allows(this, agent.nextPosition, path);
        }

        protected bool MoveTo(Vector3 target, string activity, float tolerance = .3f)
        {
            // the ai doesn't get to pull the legs out from under whoever's driving.
            if (isBeingMindControlled) return false;
            if (!TryPath(target, out var goal)) return false;
            if (Flat(goal - transform.position).magnitude <= tolerance) return false;
            if (Legs is { } walker)
            {
                if (!moving || !walker.HasPath || (destination - goal).sqrMagnitude > .12f)
                {
                    walker.Take(goal, tolerance);
                    destination = goal;
                }
                walker.Tolerance = tolerance;
                MovementActivity = activity;
                moving = true;
                animDelay = 0;
                return true;
            }
            if (!moving || !agent.hasPath || (destination - goal).sqrMagnitude > .12f)
            {
                if (!agent.SetPath(path)) return false;
                destination = goal;
            }
            agent.isStopped = false;
            agent.stoppingDistance = tolerance;
            MovementActivity = activity;
            moving = true;
            animDelay = 0;
            return true;
        }

        int strideRevision = -1;

        void StopStride()
        {
            bool ownsSequence = Anim && strideRevision == Anim.SequenceRevision;
            strideRevision = -1;
            if (!ownsSequence || isDead || PlayingOnce || IsNetworkReplica) return;
            Anim.StrideRate = 1;
            if (!SetActivity(IdleActivity)) SetActivity("ACT_IDLE");
        }

        protected void StopMoving()
        {
            moving = false;
            StopStride();
            if (Legs is { } walker)
            {
                walker.Stop();
                return;
            }
            if (!OnMesh) return;
            agent.ResetPath();
            agent.isStopped = true;
        }

        protected bool NeedsStride => isBeingMindControlled ? !PlayingOnce && Flat(possessedVelocity).sqrMagnitude > .02f : Legs != null ? EnRoute : OnMesh && !agent.isStopped &&
            (moving ? EnRoute : agent.hasPath && Flat(agent.velocity).sqrMagnitude > .01f);

        protected void PlayMovingShot(string activity)
        {
            if (!Anim || !(IsNetworkReplica ? IsMoving : NeedsStride)) return;
            int sequence = Anim.SelectWeightedSequence(activity);
            if (sequence < 0 || Anim.IsPlayingGesture(sequence)) return;
            Anim.AddGesture(sequence, blendIn: .025f, blendOut: .05f).looping = false;
        }

        protected bool EnRoute => moving && OnMesh && (Legs is { } walker ? walker.HasPath && walker.Remaining > walker.Tolerance + .05f : agent.pathPending ||
            agent.hasPath && agent.remainingDistance > agent.stoppingDistance + .05f);

        protected bool Arrived => moving && OnMesh && (Legs is { } walker ? !walker.HasPath || walker.Remaining <= walker.Tolerance + .05f : !agent.pathPending && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + .05f));

        internal bool ScriptLocomotion;
        // a map clip owns the body until it's done. without this everyone froze on whatever frame they were on.
        bool scriptClip;
        StudioActor ISourceScriptBody.ScriptActor => Actor;
        bool ISourceScriptBody.ScriptMoving => NeedsStride;
        void ISourceScriptBody.ScriptPlaying(bool clip) => scriptClip = clip;

        void ISourceScriptBody.ScriptIdealYaw(float yaw)
        {
            idealYaw = yaw;
            hasIdealYaw = true;
        }

        void ISourceScriptBody.ScriptAim(Vector3 direction)
        {
            if (!Anim || direction.sqrMagnitude < .0001f) return;
            Vector3 local = transform.InverseTransformDirection(direction.normalized);
            Anim.SetPoseParameter("aim_yaw", -Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg);
            Anim.SetPoseParameter("aim_pitch", -Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg);
        }

        StudioAnimator ISourceScriptBody.ScriptAnimator => Anim;
        NavMeshAgent ISourceScriptBody.ScriptAgent => agent;
        bool ISourceScriptBody.ScriptEnRoute => moving && (EnRoute || Legs == null && OnMesh && agent.pathPending);
        protected virtual Transform ScriptEnemy => null;
        Transform ISourceScriptBody.ScriptEnemy => ScriptEnemy;
        int ISourceScriptBody.ScriptState => State switch { NpcState.Combat => 2, NpcState.Alert => 1, NpcState.Script or NpcState.Dead => -1, _ => 0 };

        bool ISourceScriptBody.ScriptMoveTo(Vector3 target, bool run, float tolerance)
        {
            if (MoveTo(target, run ? RunActivity : WalkActivity, tolerance))
            {
                ScriptLocomotion = true;
                return true;
            }
            if (ScriptLocomotion) StopMoving();
            ScriptLocomotion = false;
            return false;
        }

        void ISourceScriptBody.ScriptStopMoving()
        {
            ScriptLocomotion = false;
            StopMoving();
        }

        void ISourceScriptBody.ScriptFace(Vector3 point) => FaceTowards(point);

        void ISourceScriptBody.ScriptSetYaw(float yaw)
        {
            idealYaw = yaw;
            hasIdealYaw = false;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
        }

        void ISourceScriptBody.ScriptRelease()
        {
            scriptClip = false;
            ScriptLocomotion = false;
            animDelay = 0;
            if (moving) StopMoving();
            idealYaw = transform.eulerAngles.y;
            hasIdealYaw = false;
        }

        protected void FaceTowards(Vector3 point)
        {
            Vector3 d = Flat(point - transform.position);
            if (d.sqrMagnitude < .0001f) return;
            idealYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            hasIdealYaw = true;
        }

        protected override void HandleStateChange()
        {
            StopMoving();
        }

        protected override void Update()
        {
            float dt = Time.deltaTime;
            if (dropDeployPending || dropDeploying)
            {
                if (dropDeployPending && Anim) StartDropDeploy();
                if (dropDeploying) UpdateDropDeploy();
                base.Update();
                return;
            }
            if (IsNetworkReplica)
            {
                if (!Actor && Time.time > replicaWaitUntil) BuildBody();
                replicaVelocity = dt > 0 ? (transform.position - lastPosition) / dt : Vector3.zero;
                lastPosition = transform.position;
                if (Actor && !isDead)
                {
                    float speed = Flat(replicaVelocity).magnitude;
                    if (!PlayingOnce && !Anim.HasReplicaPose)
                    {
                        if (speed > .2f) Locomotion(speed > 2.2f ? RunActivity : WalkActivity, replicaVelocity, dt, false);
                        else { Anim.StrideRate = 1; SetActivity(IdleActivity); }
                    }
                    if (!Anim.HasReplicaPose) Actor.MaintainLookTargets(dt);
                }
                base.Update();
                return;
            }
            base.Update();
            if (!Actor || isDead) return;
            if (Legs is { } walker)
            {
                BindAgent();
                if (!StandAt.HasValue && !OffGround && !(SourceMapBlocksThinking && scriptClip) && !transform.parent)
                {
                    if (NeedsStride && !PlayingOnce && !isBeingMindControlled) walker.Move(dt);
                    else walker.Settle(dt);
                }
            }
            else if (moving && OnMesh && agent.hasPath &&
                !SourceGroundRoute.Allows(this, agent.nextPosition, agent.steeringTarget))
                StopMoving();
            if (!OnMesh && !moving) BindAgent();
            if ((canThink || ScriptLocomotion || SourceMapBlocksThinking && !scriptClip && !disableThinking && !globalDisableThinking) &&
                !isBeingMindControlled && !NpcPossession.Controls(this))
            {
                bool travelling = NeedsStride && !PlayingOnce;
                Vector3 velocity = travelling ? Flat(Velocity) : Vector3.zero;
                if (travelling)
                {
                    Vector3 path = Flat(DesiredVelocity);
                    if (!hasIdealYaw && path.sqrMagnitude > .01f)
                        idealYaw = Mathf.Atan2(path.x, path.z) * Mathf.Rad2Deg;
                }
                else
                {
                    StopStride();
                    if (!PlayingOnce && (Anim.Current == null || Anim.IsLooping(Anim.Sequence) || Anim.SequenceFinished) &&
                        !SetActivity(IdleActivity)) SetActivity("ACT_IDLE");
                }

                float target = idealYaw;
                if (canThink && !moving && !hasIdealYaw && Actor.BodyLookPoint is Vector3 look)
                {
                    Vector3 direction = Flat(look - EyePosition());
                    float bearing = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                    float offset = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, bearing));
                    if (direction.sqrMagnitude > .04f && offset > Actor.HeadYawLimit && offset < 150f)
                        idealYaw = target = bearing;
                }
                float yaw = ApproachYaw(transform.eulerAngles.y, target, yawSpeed, dt);
                transform.rotation = Quaternion.Euler(0, yaw, 0);
                hasIdealYaw = false;
                if (travelling) Locomotion(MovementActivity, velocity, dt, moving);
            }
            else if (isBeingMindControlled)
            {
                UpdatePossessed(dt);
                if (!Actor || isDead) return;
            }
            Actor.MaintainLookTargets(dt);
            if (!IsNetworkReplica && Time.time - lastAppearanceSent > 5 && AppearanceToken != null)
            {
                lastAppearanceSent = Time.time;
                PhysNetwork.PhysNetworking.PublishNpcVoice(this, AppearanceToken, 0);
            }
        }

        #region possession

        const float PossessedSightline = 100f;
        Vector3 possessedVelocity;
        bool possessedSprint;
        string possessedStance;
        float possessedStanceUntil;
        readonly Dictionary<string, float> possessedPaces = new();

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => PlayingOnce || IsDropDeploying;

        // everyone walks at the speed their own legs were animated for.
        protected internal override float PossessedGroundSpeed(float speed, bool sprint)
        {
            possessedSprint = sprint;
            return PossessedPace(sprint ? RunActivity : WalkActivity);
        }

        float PossessedPace(string activity)
        {
            if (!Anim) return 1.4f;
            if (possessedPaces.TryGetValue(activity, out float pace)) return pace;
            if (moveYawParam == -2) moveYawParam = Anim.LookupPoseParameter("move_yaw");
            float yaw = moveYawParam >= 0 ? Anim.GetPoseParameter(moveYawParam) : 0f;
            if (moveYawParam >= 0) Anim.SetPoseParameter(moveYawParam, 0f);
            float Speed(string name)
            {
                int sequence = Anim.SelectWeightedSequence(name);
                return sequence < 0 ? 0f : Anim.GroundSpeed(sequence) * Anim.PlaybackRate;
            }
            // same order Locomotion falls back in, or the feet and the floor stop agreeing.
            pace = Speed(activity);
            if (pace <= .05f && activity.StartsWith("ACT_RUN", StringComparison.Ordinal)) pace = Speed("ACT_RUN");
            if (pace <= .05f) pace = Speed("ACT_WALK");
            if (pace <= .05f) pace = 1.4f;
            if (moveYawParam >= 0) Anim.SetPoseParameter(moveYawParam, yaw);
            return possessedPaces[activity] = pace;
        }

        protected internal override void UpdatePossessedMotion(Vector3 localVelocity) =>
            possessedVelocity = NpcPossession.Controls(this) ? NpcPossession.Active.Motion :
                transform.TransformDirection(localVelocity) * (AgentLive ? agent.speed : 1f);

        protected internal override bool TryPossessedStep(Vector3 step, out Vector3 moved)
        {
            moved = Vector3.zero;
            if (StandAt is { } spot)
            {
                transform.position = spot;
                return true;
            }
            if (Legs is not { } walker) return false;
            if (!OffGround && !IsDropDeploying && !transform.parent) moved = walker.Slide(step);
            return true;
        }

        protected internal override void OnPossessed()
        {
            ScriptLocomotion = false;
            StopMoving();
            hasIdealYaw = false;
            possessedVelocity = Vector3.zero;
            possessedStanceUntil = 0f;
            if (!Actor) return;
            Actor.Enemy = null;
            Actor.EnemyVisible = false;
        }

        protected internal override void OnPossessionEnded()
        {
            possessedVelocity = Vector3.zero;
            possessedStanceUntil = 0f;
            StopMoving();
            idealYaw = transform.eulerAngles.y;
            hasIdealYaw = false;
            if (Actor) Actor.GazeOverride = null;
            if (Anim) Anim.StrideRate = 1f;
            if (State == NpcState.Combat) SetState(NpcState.Alert);
        }

        // Think is off while somebody drives, so anything on a timer has to tick here instead.
        protected virtual void PossessedTick(float now) { }

        void UpdatePossessed(float dt)
        {
            if (NpcPossession.Controls(this)) Actor.GazeOverride = EyePosition() + PossessionViewDirection * 8f;
            SetAim(PossessionAimDirection, true);
            if (PossessedMovementLocked) possessedVelocity = Vector3.zero;
            PossessedTick(Time.time);
            if (isDead || !Actor || PlayingOnce || PossessedMoveExternally) return;
            Vector3 travel = Flat(possessedVelocity);
            if (travel.sqrMagnitude > .02f)
            {
                Locomotion(possessedSprint ? RunActivity : WalkActivity, travel, dt, false);
                return;
            }
            Anim.StrideRate = 1f;
            if (Time.time < possessedStanceUntil && SetActivity(possessedStance)) return;
            if (!SetActivity(IdleActivity)) SetActivity("ACT_IDLE");
        }

        // stand like this for a bit instead of idling. walking off wins.
        protected void HoldPossessedStance(string activity, float seconds)
        {
            possessedStance = activity;
            possessedStanceUntil = Time.time + seconds;
        }

        protected Vector3 PossessedTarget(float range = PossessedSightline) => PossessionAimPoint(PossessionAimDirection, range);

        // no sides while possessed, anything but yourself is fair game.
        protected bool PossessedCanHit(Transform target) => isBeingMindControlled && target && target != transform &&
            AGrunt.IsAlive(target) && !(NpcPossession.Controls(this) && target == GlobalGorillaTransform);

        protected bool PossessedDamage(Transform victim, float damage, GTHealth.DamageType type, Vector3 point, Vector3 direction)
        {
            if (!PossessedCanHit(victim)) return false;
            if (victim == GlobalGorillaTransform)
            {
                if (!GTHealth.Instance) return false;
                GTHealth.Instance.Damage(damage, type, name);
                return true;
            }
            if (!victim.TryGetComponent<GNPC>(out var npc)) return RetroPlayerTargets.DamageTarget(victim, damage, type, name, this);
            if (!PhysNetwork.PhysNetworking.RouteDamageToPossession(npc, damage, type)) npc.TakeDamage(damage, type, point, -direction, name);
            return true;
        }

        // closest thing in a bubble gets it.
        protected Transform PossessedMelee(Vector3 center, float radius, float damage, GTHealth.DamageType type, out Vector3 point)
        {
            point = center;
            Transform victim = null;
            float nearest = float.PositiveInfinity;
            foreach (var hit in Physics.OverlapSphere(center, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                if (hit.transform.IsChildOf(transform) || !RetroPlayerTargets.IsAttackCollider(hit)) continue;
                var target = AGrunt.HitTarget(hit);
                if (!PossessedCanHit(target)) continue;
                Vector3 at = hit.bounds.ClosestPoint(center);
                float distance = (at - center).sqrMagnitude;
                if (distance >= nearest || !ClearLine(WorldSpaceCenter(), AGrunt.AimPoint(target), target)) continue;
                nearest = distance;
                victim = target;
                point = at;
            }
            return victim && PossessedDamage(victim, damage, type, point, transform.forward) ? victim : null;
        }

        #endregion possession

        protected virtual string IdleActivity => "ACT_IDLE";
        protected virtual string WalkActivity => "ACT_WALK";
        protected virtual string RunActivity => "ACT_RUN";

        int moveYawParam = -2;
        static float ApproachYaw(float current, float target, float limit, float dt)
        {
            float error = Mathf.DeltaAngle(current, target);
            if (Mathf.Abs(error) < .05f) return current + error;
            float t = Mathf.Clamp01(Mathf.Abs(error) / 45f);
            float rate = limit * t * t * (3 - 2 * t);
            float step = Mathf.Max(rate, Mathf.Abs(error) * 6f);
            return Mathf.MoveTowardsAngle(current, target, Mathf.Min(limit, step) * Mathf.Min(dt, .2f));
        }

        void Locomotion(string requested, Vector3 velocity, float dt, bool driveAgent)
        {
            string fallback = requested.StartsWith("ACT_RUN", System.StringComparison.Ordinal) ? "ACT_RUN" : "ACT_WALK";
            if (moveYawParam == -2) moveYawParam = Anim.LookupPoseParameter("move_yaw");
            if (moveYawParam >= 0 && velocity.sqrMagnitude > .0025f)
            {
                Vector3 local = transform.InverseTransformDirection(velocity);
                float heading = Mathf.Atan2(-local.x, local.z) * Mathf.Rad2Deg;
                Anim.SetPoseParameter(moveYawParam, ApproachYaw(Anim.GetPoseParameter(moveYawParam), heading, 720, dt));
            }

            int Candidate(string activity) => Anim.Current?.activity == activity && !Anim.SequenceFinished
                ? Anim.Sequence : Anim.SelectWeightedSequence(activity);
            int sequence = Candidate(requested);
            float ground = Anim.GroundSpeed(sequence) * Anim.PlaybackRate;
            if (ground <= .05f && requested != fallback)
            {
                sequence = Candidate(fallback);
                ground = Anim.GroundSpeed(sequence) * Anim.PlaybackRate;
            }
            if (ground <= .05f && fallback == "ACT_RUN")
            {
                sequence = Candidate("ACT_WALK");
                ground = Anim.GroundSpeed(sequence) * Anim.PlaybackRate;
            }
            if (ground <= .05f)
            {
                if (driveAgent) StopMoving();
                return;
            }
            if (Anim.Sequence != sequence || Anim.SequenceFinished)
            {
                bool keepStride = !Anim.SequenceFinished && Anim.Sequence >= 0 && Anim.GroundSpeed() > .05f;
                float cycle = Anim.Cycle;
                Anim.SetSequence(sequence, true);
                if (keepStride) Anim.Cycle = cycle;
            }
            Activity = Anim.Current.activity;
            if (driveAgent) strideRevision = Anim.SequenceRevision;
            if (driveAgent)
            {
                float pace = ScriptLocomotion && SourcePathSpeed > 0f ? SourcePathSpeed : ground;
                if (Legs is { } walker) walker.Speed = pace;
                else agent.speed = pace;
            }
            Anim.StrideRate = velocity.magnitude / ground;
        }

        int aimYawParam = -2, aimPitchParam = -2;
        protected void SetAim(Vector3 direction, bool hasEnemy)
        {
            if (!Anim) return;
            if (aimYawParam == -2)
            {
                aimYawParam = Anim.LookupPoseParameter("aim_yaw");
                aimPitchParam = Anim.LookupPoseParameter("aim_pitch");
            }
            if (aimYawParam < 0 || aimPitchParam < 0) return;
            if (direction.sqrMagnitude < 1e-6f) direction = transform.forward;
            float pitch = -Mathf.Atan2(direction.y, Flat(direction).magnitude) * Mathf.Rad2Deg;
            Vector3 local = transform.InverseTransformDirection(direction);
            float relYaw = Mathf.Atan2(-local.x, local.z) * Mathf.Rad2Deg;
            float curPitch = Anim.GetPoseParameter(aimPitchParam), curYaw = Anim.GetPoseParameter(aimYawParam);
            float k = hasEnemy ? .8f : .6f;
            float newPitch = curPitch + k * Mathf.DeltaAngle(curPitch, Mathf.MoveTowardsAngle(curPitch, pitch, 20));
            float newYaw = curYaw + (hasEnemy ? 1 : .6f) * Mathf.DeltaAngle(curYaw, relYaw);
            Anim.SetPoseParameter(aimPitchParam, newPitch);
            Anim.SetPoseParameter(aimYawParam, newYaw);
        }

        protected void RelaxAim()
        {
            if (aimYawParam < 0 || !Anim) return;
            Anim.SetPoseParameter(aimYawParam, Anim.GetPoseParameter(aimYawParam) * .8f);
            Anim.SetPoseParameter(aimPitchParam, Anim.GetPoseParameter(aimPitchParam) * .8f);
        }

        internal override void ReplayNpcVoice(string token, float value)
        {
            if (token.StartsWith("app-", StringComparison.Ordinal))
            {
                if (replicaAppearance == null) ReceiveAppearance(token);
                return;
            }
            if (token.StartsWith("vo_", StringComparison.Ordinal) && Actor)
            {
                Actor.PlaySound(token);
                return;
            }
            if (token.StartsWith("scn-", StringComparison.Ordinal) && Actor &&
                uint.TryParse(token.Substring(4), out uint hash))
            {
                var bank = Choreo.ChoreoAssets.Bank;
                var asset = bank?.Find("hl2", hash);
                if (asset) Actor.Speech.Play(asset);
                return;
            }
            if (token.StartsWith("act-", StringComparison.Ordinal)) PlayActivityOnce(token.Substring(4));
        }

        protected void PublishVoiceTake()
        {
            var take = Actor.Voice.clip;
            if (!IsNetworkReplica && take && take.name.StartsWith("vo_", StringComparison.Ordinal))
                PhysNetwork.PhysNetworking.PublishNpcVoice(this, take.name, 0);
        }

        protected void PublishScene(string expandedPath)
        {
            if (!IsNetworkReplica) PhysNetwork.PhysNetworking.PublishNpcVoice(this, "scn-" + Choreo.SceneBank.Hash(expandedPath), 0);
        }

        protected GameObject corpse;
        internal GameObject DeathBody => corpse;

        protected GameObject BecomeRagdoll()
        {
            if (!Actor || corpse) return corpse;
            Vector3 velocity = Velocity;
            Vector3 hitVelocity = TakeRagdollHit(out Vector3 hitPoint, out bool hasHit);
            corpse = Actor.Ragdoll(velocity, hitVelocity, hitPoint, hasHit);
            if (!corpse) return null;
            if (!corpse.GetComponent<GPhys.Types.Objects.Ragdoll>()) corpse.AddComponent<GPhys.Types.Objects.Ragdoll>().Initialize();
            PhysNetwork.PhysNetworking.MarkLocalOnly(corpse);
            Plugin.Instance?.createdObjects.Add(corpse);
            if (fizzleWhenDead && FizzleManager.Instance != null)
            {
                foreach (var b in corpse.GetComponentsInChildren<Rigidbody>())
                {
                    b.useGravity = false;
                    b.linearVelocity = fizzleVelocity * .5f + Vector3.up * 5;
                }
                FizzleManager.Instance.FizzleObject(corpse, 1.5f);
            }
            if (hull) hull.enabled = false;
            if (agent) agent.enabled = false;
            return corpse;
        }
    }

    internal static class GActorExtensions
    {
        public static bool IsDeadNPC(this GNPC npc) => npc is GActor a ? a.IsDead : npc.CurrentHealth <= 0;
    }
}
