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

using System.Collections.Generic;
using GPhys.Abstracts;
using GPhys.Types.Studio;
using UnityEngine;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Crow : GNPC
    {
        public enum FlyState
        {
            Walking,
            Flying,
            Falling,
            Landing,
        }

        const float HU = StudioAnimLibrary.HU;
        const float CrowHealth = 1f;
        const float TakeoffSpeed = 170f * HU;
        const float AirSpeed = 220f * HU;
        const float WalkSpeed = 42f * HU;
        const float RunSpeed = 88f * HU;
        const float HopSpeedLimit = 650f * HU;
        const float BodyRadius = 2.5f * HU;
        const float BodyHeight = 12f * HU;
        const float BodyCenter = 5f * HU;
        const float EyeHeight = 11f * HU;
        const float FlightClearance = 14f * HU;
        const float MarchHeight = 3f * HU;
        const float ProbeTime = .35f;
        const float FlyNodeMinDistance = 100f * HU;
        const float FlyNodeMaxDistance = 480f * HU;
        const float GroundNodeMinDistance = 18f * HU;
        const float GroundNodeMaxDistance = 56f * HU;
        const float EnemyWayTooClose = 512f * HU;
        const float EnemyTooClose = 1024f * HU;
        const float EnemyWalkDistance = 400f * HU;
        const float EnemyRunDistance = 300f * HU;
        const float DangerSoundRadius = 1024f * HU;
        const float DangerCooldown = 10f;
        const float DangerFlightTime = 5f;
        const int FlyNodeAttempts = 32;
        const int NodeAttempts = 24;

        static readonly string[] CrowHopClips = { "crow_hop1", "crow_hop2" };
        static readonly string[] CrowIdleClips = { "crow_idle1", "crow_idle2", "crow_idle3", "crow_idle4" };
        static readonly string[] CrowAlertClips = { "crow_alert1", "crow_alert2", "crow_alert3" };
        static readonly string[] CrowPainClips = { "crow_pain1", "crow_pain2" };
        static readonly string[] CrowDieClips = { "crow_die1", "crow_die2" };
        static readonly string[] CrowFlapClips = { "crow_flap2" };
        static readonly string[] CrowSquawkClips = { "crow_squawk2", "crow_squawk3" };
        static readonly string[] CrowGibClips = { "crow_gib" };

        protected virtual string FaceName => "CrowFace";
        protected virtual string LibraryName => "CrowAnims";
        protected virtual string IdleClip => "Idle01";
        protected virtual string WalkClip => "Walk";
        protected virtual string RunClip => "Run";
        protected virtual string FlyClip => "Fly01";
        protected virtual string SoarClip => "Soar";
        protected virtual string TakeoffClip => "Takeoff";
        protected virtual string LandClip => "Land";
        protected virtual string HopClip => "Hop";
        protected virtual string DeathClip => "ragdoll";
        protected virtual string[] HopClips => CrowHopClips;
        protected virtual string[] IdleClips => CrowIdleClips;
        protected virtual string[] AlertClips => CrowAlertClips;
        protected virtual string[] PainClips => CrowPainClips;
        protected virtual string[] DieClips => CrowDieClips;
        protected virtual string[] FlapClips => CrowFlapClips;
        protected virtual string[] SquawkClips => CrowSquawkClips;
        protected virtual string[] GibClips => CrowGibClips;

        readonly List<PathFinder.PathNode> groundNodes = new List<PathFinder.PathNode>();
        readonly RaycastHit[] casts = new RaycastHit[32];
        readonly HashSet<ScentManager.Scent> countedScents = new HashSet<ScentManager.Scent>();

        StudioRig rig;
        StudioAnimator animator;
        AudioSource voice;
        FlyState flyState = FlyState.Walking;
        Vector3 groundTarget;
        Vector3 flightTarget;
        Vector3 flightApproach;
        Vector3 hopGoal;
        Vector3 hopVelocity;
        Vector3 velocity;
        Vector3 deathVelocity;
        Vector3 moveDir;
        float nextGroundMove;
        float nextDecision;
        float nextIdleSound;
        float nextFlap;
        float soarTime;
        float dangerSoundTime;
        int morale;
        bool movingGround;
        bool runningGround;
        bool hopping;
        bool hopPending;
        bool takingOff;
        bool forcedFly;
        bool soaring;
        bool deaf;
        bool deadGrounded;
        string currentClip;

        public override bool CanBleed => true;
        public override string NpcClass => "Earth-Fauna";
        public virtual string ClassName => "npc_crow";
        public FlyState State => flyState;
        public bool Deaf { get => deaf; set => deaf = value; }
        public StudioRig Rig => rig;
        public StudioAnimator Animator => animator;
        public bool IsFlying => flyState == FlyState.Flying || flyState == FlyState.Landing;
        public bool IsAirborne => flyState != FlyState.Walking;
        public bool IsHopping => hopping || hopPending;
        public bool IsTakingOff => takingOff;
        public string CurrentClip => currentClip;
        public Vector3 FlightVelocity => velocity;
        public Vector3 TargetGroundPoint { get; private set; }
        public Vector3? TargetNode { get; private set; }
        public Vector3? TargetFlightPoint => TargetNode.HasValue ? TargetNode.Value + Vector3.up * FlightClearance : null;
        public bool TargetFromGroundNodes { get; private set; }
        public bool TargetPathClear { get; private set; }
        public int TargetNodeAttempts { get; private set; }
        public int RejectedTargets { get; private set; }
        public int RejectedBlockedPaths { get; private set; }
        public int ProbeDeflections { get; private set; }
        public int WallContacts { get; private set; }
        public int GroundNodesSeen => groundNodes.Count;
        public bool PathBlocked { get; private set; }
        public bool LastDamageFled { get; private set; }
        public bool LastGunshotFled { get; private set; }
        public bool DeathSoundPlayed { get; private set; }
        public bool GibSoundPlayed { get; private set; }
        public bool IdleSoundPlayed { get; private set; }
        public bool AlertSoundPlayed { get; private set; }
        public bool PainSoundPlayed { get; private set; }
        public bool HopSoundPlayed { get; private set; }
        public bool FlapSoundPlayed { get; private set; }
        public bool SquawkSoundPlayed { get; private set; }
        public int AnimationEventCount { get; private set; }
        public bool TakeoffEventSeen { get; private set; }
        public bool HopEventSeen { get; private set; }
        public int Morale => morale;

        public void SetSpawnFlagsBits(int bits)
        {
            SpawnFlags = (SpawnFlags)(ulong)(uint)bits;
        }

        protected override void InitializeGNPC()
        {
            maxHealth = CrowHealth;
            isDangerous = false;
            deathCreatesRagdoll = false;
            base.InitializeGNPC();
            currentHealth = maxHealth;
            BuildBody();
            voice = gameObject.AddEmitter();
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.maxDistance = 18f;
            voice.playOnAwake = false;
            voice.dopplerLevel = 0f;
            morale = Random.Range(0, 13);
            nextGroundMove = Time.time + Random.Range(0f, 5f);
            nextIdleSound = Time.time + Random.Range(2f, 6f);
            soarTime = Time.time + Random.Range(3f, 5f);
            dangerSoundTime = Time.time;
            nextDecision = 0f;
            if (((ulong)SpawnFlags & 16u) != 0)
                BeginFlightNow(false, default);
        }

        void BuildBody()
        {
            var face = StudioAssets.Face(FaceName);
            var library = StudioAssets.Library(LibraryName);
            if (face == null || library == null) return;
            var modelRoot = new GameObject("model").transform;
            modelRoot.SetParent(transform, false);
            rig = face.Build(modelRoot);
            animator = rig.gameObject.AddComponent<StudioAnimator>();
            animator.Init(library, rig);
            animator.IgnoreGround = c => c && c.transform.IsChildOf(transform);
            animator.FootIK = false;
            animator.AnimEvent += OnAnimationEvent;
            for (int i = 0; i < rig.Renderers.Length; i++)
            {
                var renderer = rig.Renderers[i];
                if (!renderer) continue;
                renderer.updateWhenOffscreen = true;
                if (i < face.Meshes.Length)
                {
                    var bounds = face.Meshes[i].mesh.bounds;
                    bounds.Expand(BodyRadius * 2f);
                    renderer.localBounds = bounds;
                }
            }
            var collider = gameObject.AddComponent<SphereCollider>();
            collider.center = Vector3.up * BodyCenter;
            collider.radius = BodyRadius;
            transform.position = GroundPoint(transform.position);
            PlayClip(IdleClip, true);
        }

        protected override void Update()
        {
            base.Update();
            if (isDead || IsNetworkReplica) return;
            AnimateState();
        }

        public override void FixedUpdate()
        {
            if (isDead)
            {
                FixedFallDead(Time.fixedDeltaTime);
                return;
            }
            base.FixedUpdate();
            if (IsNetworkReplica || isBeingMindControlled) return;
            if (Time.time >= nextDecision)
            {
                nextDecision = Time.time + .1f;
                Think();
            }
            Step(Time.fixedDeltaTime);
        }

        protected override void Think()
        {
            if (isDead || !canThink) return;
            float now = Time.time;
            if (SourcePathGoal is Vector3 waypoint && flyState == FlyState.Walking && !takingOff)
            {
                FlyTo(waypoint);
                TargetNode = waypoint;
                return;
            }
            if (forcedFly)
            {
                forcedFly = false;
                if (flyState == FlyState.Walking) StartTakeoff(false, default);
                return;
            }
            Vector3 threat;
            float threatDistance;
            bool hasEnemy = FindThreat(out threat, out threatDistance);
            if (flyState == FlyState.Walking)
            {
                if (takingOff || hopping || hopPending) return;
                if (hasEnemy && threatDistance < EnemyWayTooClose)
                {
                    if (morale > 0)
                    {
                        StartHop(threat);
                        return;
                    }
                    morale = 0;
                    StartTakeoff(true, threat);
                    return;
                }
                if (!deaf && now >= dangerSoundTime && HearDangerSound())
                {
                    dangerSoundTime = now + DangerCooldown;
                    LastGunshotFled = true;
                    StartTakeoff(true, hasEnemy ? threat : transform.position - transform.forward);
                    return;
                }
                if (hasEnemy && threatDistance < EnemyTooClose && now >= dangerSoundTime)
                {
                    if (threatDistance > EnemyWalkDistance)
                    {
                        PickGroundTarget(true, threat);
                        if (movingGround)
                        {
                            runningGround = false;
                            PlayClip(WalkClip);
                        }
                        return;
                    }
                    if (threatDistance > EnemyRunDistance)
                    {
                        morale -= 1;
                        PickGroundTarget(true, threat);
                        if (movingGround)
                        {
                            runningGround = true;
                            PlayClip(RunClip);
                        }
                        return;
                    }
                    if (morale > 0)
                    {
                        StartHop(threat);
                        return;
                    }
                    morale = 0;
                    StartTakeoff(true, threat);
                    return;
                }
                if (now >= nextGroundMove && !movingGround)
                {
                    nextGroundMove = now + Random.Range(10f, 20f);
                    PickGroundTarget(false, default);
                    if (movingGround)
                    {
                        runningGround = false;
                        PlayClip(WalkClip);
                    }
                }
                if (now >= nextIdleSound && !takingOff && !hopping && !movingGround)
                {
                    nextIdleSound = now + Random.Range(4f, 9f);
                    IdleSoundPlayed = true;
                    EmitSfx(IdleClips, .5f);
                }
            }
            else if (flyState == FlyState.Flying)
            {
                if (!takingOff)
                {
                    if (now >= soarTime)
                    {
                        if (Random.Range(0, 101) <= 50 && !soaring && velocity.y < 0f)
                        {
                            soaring = true;
                            soarTime = now + Random.Range(1f, 4f);
                        }
                        else
                        {
                            soaring = false;
                            soarTime = now + Random.Range(3f, 5f);
                        }
                    }
                    PlayClip(soaring ? SoarClip : FlyClip);
                }
                if (takingOff && animator && animator.SequenceFinished)
                {
                    takingOff = false;
                    soaring = false;
                    soarTime = now + Random.Range(3f, 5f);
                    PlayClip(FlyClip);
                }
                if (!TargetNode.HasValue)
                {
                    BeginFlightNow(true, default);
                }
                dangerSoundTime = now + DangerFlightTime;
                if (now >= nextFlap)
                {
                    nextFlap = now + Random.Range(.7f, 1.3f);
                    FlapSoundPlayed = true;
                    EmitSfx(FlapClips, .5f, .9f, 1.2f);
                }
            }
            else if (flyState == FlyState.Landing)
            {
                dangerSoundTime = now + DangerFlightTime;
            }
        }

        #region possession

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override float PossessedAttackInterval => 1f;

        protected internal override void OnPossessed()
        {
            movingGround = forcedFly = soaring = false;
            hopPending = takingOff = false;
            if (flyState == FlyState.Landing) flyState = FlyState.Flying;
            PlayClip(flyState == FlyState.Flying ? FlyClip : IdleClip);
        }

        protected internal override void OnPossessionEnded()
        {
            movingGround = takingOff = hopPending = false;
            TargetNode = null;
            moveDir = velocity.sqrMagnitude > .001f ? velocity.normalized : transform.forward;
            nextGroundMove = Time.time + Random.Range(3f, 7f);
        }

        // birds don't bite, but they never shut up either.
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            EmitSfx(reload ? IdleClips : AlertClips, 1f);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (flyState == FlyState.Walking && !takingOff && !hopping && !hopPending) StartHop(transform.position - Flat(aim));
            return true;
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            float dt = Time.fixedDeltaTime;
            if (isDead) return true;
            bool finished = !animator || animator.SequenceFinished;
            if (hopPending && finished) LaunchHop();
            if (flyState == FlyState.Falling && input.y > .3f)
            {
                flyState = FlyState.Flying;
                PlayClip(FlyClip, true);
            }
            if (hopping || hopPending || flyState == FlyState.Falling)
            {
                Step(dt);
                return true;
            }
            if (flyState == FlyState.Walking) PossessedWalk(input, forward, sprint, finished, dt);
            else PossessedFly(input, forward, sprint, finished, dt);
            return true;
        }

        void PossessedWalk(Vector3 input, Vector3 forward, bool sprint, bool finished, float dt)
        {
            if (takingOff)
            {
                if (finished) LaunchTakeoff();
                return;
            }
            if (input.y > .3f)
            {
                StartTakeoff(false, default);
                TargetNode = transform.position + forward * 3f + Vector3.up * 2f;
                return;
            }
            float floor = GroundHeight(transform.position, transform.position.y + 1f);
            if (transform.position.y > floor + .12f)
            {
                flyState = FlyState.Falling;
                velocity = Vector3.zero;
                return;
            }
            transform.position = new Vector3(transform.position.x, floor, transform.position.z);
            Vector3 dir = Flat(input);
            if (dir.sqrMagnitude < .01f)
            {
                velocity = Vector3.zero;
                PlayClip(IdleClip);
                return;
            }
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 540f * dt);
            PlayClip(sprint ? RunClip : WalkClip);
            velocity = dir * (sprint ? RunSpeed : WalkSpeed);
            Vector3 next = transform.position + velocity * dt;
            if (SphereBlocked(transform.position + Vector3.up * MarchHeight, next + Vector3.up * MarchHeight, BodyRadius)) return;
            float step = GroundHeight(next, next.y + 1f);
            if (step - next.y > .12f) return;
            if (next.y - step < .12f) next.y = step;
            transform.position = next;
        }

        void PossessedFly(Vector3 input, Vector3 forward, bool sprint, bool finished, float dt)
        {
            if (takingOff && finished) takingOff = false;
            velocity = Vector3.MoveTowards(velocity, input * (AirSpeed * (sprint ? 1.5f : 1f)), AirSpeed * 3f * dt);
            SafeMove(velocity * dt);
            Vector3 heading = Flat(velocity).sqrMagnitude > .05f ? velocity : forward;
            FaceFlight(heading, Mathf.Clamp(Vector3.Dot(transform.right, heading.normalized) * 45f, -45f, 45f), dt);
            soaring = velocity.y < -.3f;
            if (!takingOff) PlayClip(soaring ? SoarClip : FlyClip);
            if (!soaring && Time.time >= nextFlap)
            {
                nextFlap = Time.time + Random.Range(.7f, 1.3f);
                EmitSfx(FlapClips, .5f, .9f, 1.2f);
            }
            if (input.y > -.1f || takingOff) return;
            float floor = GroundHeight(transform.position, transform.position.y + 1f);
            if (transform.position.y > floor + .05f) return;
            transform.position = new Vector3(transform.position.x, floor, transform.position.z);
            transform.rotation = Quaternion.LookRotation(Flat(transform.forward).sqrMagnitude > .001f ? Flat(transform.forward) : forward, Vector3.up);
            velocity = Vector3.zero;
            flyState = FlyState.Walking;
            PlayClip(IdleClip, true);
        }

        #endregion possession

        void Step(float dt)
        {
            if (flyState == FlyState.Flying)
                StepFlight(dt);
            else if (flyState == FlyState.Landing)
                StepLanding(dt);
            else if (flyState == FlyState.Falling)
                StepFalling(dt);
            else
                StepGround(dt);
        }

        void StepGround(float dt)
        {
            if (hopPending) return;
            if (hopping)
            {
                hopVelocity += Physics.gravity * dt;
                Vector3 next = transform.position + hopVelocity * dt;
                float floor = GroundHeight(next, transform.position.y + 1f);
                if (next.y <= floor && hopVelocity.y < 0f)
                {
                    next.y = floor;
                    transform.position = next;
                    hopping = false;
                    hopVelocity = Vector3.zero;
                    velocity = Vector3.zero;
                    PlayClip(IdleClip);
                    nextGroundMove = Time.time + Random.Range(5f, 12f);
                }
                else
                {
                    transform.position = next;
                    if (hopVelocity.sqrMagnitude > .001f)
                        transform.rotation = Quaternion.LookRotation(Flat(hopVelocity).sqrMagnitude > .001f ? Flat(hopVelocity) : transform.forward, Vector3.up);
                }
                return;
            }
            float groundY = GroundHeight(transform.position, transform.position.y + 1f);
            if (transform.position.y > groundY + .05f && Time.time > 2f)
            {
                flyState = FlyState.Falling;
                velocity = Vector3.zero;
                PlayClip(IdleClip);
                return;
            }
            if (Mathf.Abs(transform.position.y - groundY) > .001f)
            {
                Vector3 p = transform.position;
                p.y = groundY;
                transform.position = p;
            }
            if (!movingGround) return;
            Vector3 delta = groundTarget - transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance <= BodyRadius * .6f)
            {
                movingGround = false;
                velocity = Vector3.zero;
                PlayClip(IdleClip);
                nextGroundMove = Time.time + Random.Range(10f, 20f);
                return;
            }
            Vector3 dir = delta / distance;
            float step = Mathf.Min((runningGround ? RunSpeed : WalkSpeed) * dt, distance);
            Vector3 from = transform.position + Vector3.up * MarchHeight;
            Vector3 to = from + dir * step;
            if (SphereBlocked(from, to, BodyRadius))
            {
                StopGroundMove(true);
                return;
            }
            Vector3 moved = transform.position + dir * step;
            moved.y = GroundHeight(moved, moved.y + 1f);
            if (Mathf.Abs(moved.y - transform.position.y) > .12f)
            {
                StopGroundMove(true);
                return;
            }
            transform.position = moved;
            velocity = dir * (runningGround ? RunSpeed : WalkSpeed);
            if (dir.sqrMagnitude > .001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), Mathf.Clamp01(dt * 8f));
        }

        void StepFlight(float dt)
        {
            if (!TargetNode.HasValue)
                BeginFlightNow(true, default);
            Vector3 center = transform.position + Vector3.up * BodyCenter;
            if (MapPath is { Steering: true, Waiting: true })
            {
                velocity = Vector3.zero;
                return;
            }
            var waypoint = SourcePathGoal;
            Vector3 approach = waypoint.HasValue ? waypoint.Value + Vector3.up * BodyCenter : TargetNode.Value + Vector3.up * FlightClearance;
            flightApproach = approach;
            Vector3 to = approach - center;
            float distance = to.magnitude;
            Vector3 horizontal = Flat(to);
            float capture = Mathf.Max(BodyRadius * 4f, AirSpeed * .35f);
            if (waypoint.HasValue && distance < .2f)
            {
                velocity = Vector3.zero;
                return;
            }
            if (!waypoint.HasValue && (distance <= capture || horizontal.magnitude <= capture && Mathf.Abs(to.y) <= FlightClearance * 2f))
            {
                takingOff = false;
                BeginLanding();
                return;
            }
            if (takingOff)
            {
                Vector3 dir = velocity.sqrMagnitude > .0001f ? velocity.normalized : transform.forward;
                SafeMove(dir * TakeoffSpeed * dt);
                FaceFlight(dir, 0f, dt);
                return;
            }
            Vector3 desired = to.normalized;
            if (moveDir.sqrMagnitude < .001f) moveDir = desired;
            float close = Mathf.Clamp01(1f - distance / (4f * HU * 12f));
            moveDir = Vector3.Slerp(moveDir, desired, Mathf.Clamp01(dt * 3f + close * dt * 5f)).normalized;
            float lookAhead = Mathf.Max(AirSpeed * ProbeTime, AirSpeed * dt * 2f);
            Vector3 steer = ProbeAndDeflect(moveDir, lookAhead);
            if ((steer - desired).sqrMagnitude > .0001f)
                moveDir = Vector3.Slerp(moveDir, steer, Mathf.Clamp01(dt * 9f)).normalized;
            else
                moveDir = steer;
            Vector3 stepDir = Avoidance(moveDir, lookAhead, center);
            float speed = takingOff ? TakeoffSpeed : SourcePathSpeed > 0 ? SourcePathSpeed : AirSpeed;
            velocity = stepDir * speed;
            if (SafeMove(velocity * dt))
            {
                if (!waypoint.HasValue && !takingOff && horizontal.magnitude <= AirSpeed * dt * 1.5f)
                {
                    BeginLanding();
                    return;
                }
            }
            if (Time.time >= nextFlap && !takingOff)
            {
                nextFlap = Time.time + Random.Range(.7f, 1.3f);
                FlapSoundPlayed = true;
                EmitSfx(FlapClips, .5f, .9f, 1.2f);
            }
            float bank = Mathf.Clamp(Vector3.Dot(transform.right, desired) * 45f, -45f, 45f);
            FaceFlight(stepDir, bank, dt);
        }

        void StepLanding(float dt)
        {
            Vector3 goal = TargetNode ?? GroundPoint(transform.position);
            Vector3 center = transform.position + Vector3.up * BodyCenter;
            Vector3 targetCenter = goal + Vector3.up * BodyCenter;
            Vector3 to = targetCenter - center;
            float flatDistance = Flat(to).magnitude;
            float groundY = GroundHeight(goal + Vector3.up * .5f, goal.y + 1f);
            float floorCenter = groundY + BodyCenter;
            if (flatDistance <= BodyRadius * 1.2f && center.y <= floorCenter + .06f)
            {
                Vector3 landed = new Vector3(transform.position.x, groundY, transform.position.z);
                if (flatDistance > .03f)
                {
                    Vector3 direct = Flat(to);
                    landed += direct.normalized * Mathf.Min(flatDistance, AirSpeed * .35f * dt);
                    landed.y = groundY;
                }
                if (SphereBlocked(transform.position + Vector3.up * MarchHeight, landed + Vector3.up * MarchHeight, BodyRadius))
                {
                    landed = new Vector3(transform.position.x, groundY, transform.position.z);
                }
                transform.position = landed;
                velocity = Vector3.zero;
                moveDir = Vector3.zero;
                flyState = FlyState.Walking;
                TargetFromGroundNodes = false;
                nextGroundMove = Time.time + Random.Range(10f, 20f);
                PlayClip(IdleClip, true);
                return;
            }
            Vector3 horizontalDir = Flat(to);
            float horizontalDistance = horizontalDir.magnitude;
            float height = Mathf.Max(0f, center.y - floorCenter);
            float hSpeed = horizontalDistance > .0001f ? Mathf.Min(AirSpeed * .75f, Mathf.Max(.08f, horizontalDistance * 5f)) : 0f;
            float desiredHeight = horizontalDistance * .18f;
            float vSpeed = Mathf.Min(AirSpeed * .75f, Mathf.Max(0f, height - desiredHeight) * 5f);
            if (horizontalDistance <= BodyRadius * 2f)
                vSpeed = Mathf.Max(vSpeed, Mathf.Min(AirSpeed * .75f, height * 5f));
            Vector3 hVelocity = horizontalDistance > .0001f ? horizontalDir / horizontalDistance * hSpeed : Vector3.zero;
            Vector3 move = (hVelocity + Vector3.down * vSpeed) * dt;
            Vector3 dir = move.sqrMagnitude > .000001f ? move.normalized : Vector3.down;
            velocity = dir * (hSpeed + vSpeed);
            if (!SafeMove(move))
            {
                if (center.y - floorCenter > .2f)
                {
                    float drop = Mathf.Min(.05f, center.y - floorCenter - .04f);
                    transform.position += Vector3.down * drop;
                }
                else
                {
                    transform.position = new Vector3(transform.position.x, groundY, transform.position.z);
                    velocity = Vector3.zero;
                    flyState = FlyState.Walking;
                    PlayClip(IdleClip, true);
                    return;
                }
            }
            FaceFlight(dir, 0f, dt);
            Vector3 landedCenter = transform.position + Vector3.up * BodyCenter;
            float landedFlat = Flat(goal - transform.position).magnitude;
            if (landedCenter.y <= floorCenter + .06f && landedFlat <= BodyRadius * 2f)
            {
                transform.position = new Vector3(transform.position.x, groundY, transform.position.z);
                velocity = Vector3.zero;
                moveDir = Vector3.zero;
                flyState = FlyState.Walking;
                TargetFromGroundNodes = false;
                nextGroundMove = Time.time + Random.Range(10f, 20f);
                PlayClip(IdleClip, true);
            }
        }

        void StepFalling(float dt)
        {
            velocity += Physics.gravity * dt;
            SafeMove(velocity * dt);
            float groundY = GroundHeight(transform.position, transform.position.y + 1f);
            if (transform.position.y <= groundY + .005f && velocity.y <= 0f)
            {
                Vector3 p = transform.position;
                p.y = groundY;
                transform.position = p;
                velocity = Vector3.zero;
                flyState = FlyState.Walking;
                PlayClip(IdleClip, true);
            }
        }

        void FixedFallDead(float dt)
        {
            if (deadGrounded) return;
            deathVelocity += Physics.gravity * dt;
            Vector3 step = deathVelocity * dt;
            Vector3 pos = transform.position;
            Vector3 from = pos + Vector3.up * BodyCenter;
            Vector3 dir = step.sqrMagnitude > .000001f ? step.normalized : Vector3.down;
            if (NearestHit(from, dir, step.magnitude + BodyRadius, BodyRadius, out float hitDistance, out Vector3 hitNormal, out _))
            {
                float travel = Mathf.Max(0f, hitDistance - BodyRadius * .2f);
                pos += dir * Mathf.Min(step.magnitude, travel);
                if (deathVelocity.y <= 0f && hitNormal.y > .5f)
                {
                    deadGrounded = true;
                    deathVelocity = Vector3.zero;
                }
                else deathVelocity = Vector3.Project(deathVelocity, hitNormal);
            }
            else pos += step;
            float groundY = GroundHeight(pos, pos.y + 1f);
            if (pos.y <= groundY + .005f)
            {
                pos.y = groundY;
                deadGrounded = true;
                deathVelocity = Vector3.zero;
            }
            transform.position = pos;
        }

        void StartHop(Vector3 threat)
        {
            Vector3 away = Flat(transform.position - threat);
            if (away.sqrMagnitude < .001f) away = -Flat(transform.forward);
            if (away.sqrMagnitude < .001f) away = Vector3.back;
            away.Normalize();
            float distance = (32f + Random.Range(0f, 32f)) * HU;
            Vector3 candidate = transform.position + away * distance;
            candidate.y = GroundHeight(candidate, transform.position.y + 1f);
            if (SphereBlocked(transform.position + Vector3.up * MarchHeight, candidate + Vector3.up * MarchHeight, BodyRadius))
            {
                candidate = GroundPoint(transform.position + away * Mathf.Min(distance, .4f));
                if (SphereBlocked(transform.position + Vector3.up * MarchHeight, candidate + Vector3.up * MarchHeight, BodyRadius))
                {
                    StartTakeoff(true, threat);
                    return;
                }
            }
            hopGoal = candidate;
            hopPending = true;
            movingGround = false;
            transform.rotation = Quaternion.LookRotation(away, Vector3.up);
            PlayClip(HopClip, true);
        }

        void LaunchHop()
        {
            if (!hopPending) return;
            hopPending = false;
            Vector3 pos = transform.position;
            float distance = Vector3.Distance(hopGoal, pos);
            float gravity = Mathf.Max(1f, Mathf.Abs(Physics.gravity.y));
            float height = .25f * distance;
            float speed = Mathf.Sqrt(2f * gravity * height);
            float time = Mathf.Max(.05f, speed / gravity);
            Vector3 jump = (hopGoal - pos) / time;
            jump.y = speed;
            if (jump.magnitude > HopSpeedLimit) jump = jump.normalized * HopSpeedLimit;
            hopVelocity = jump;
            hopping = true;
            transform.position = pos + Vector3.up * .01f;
            morale = Mathf.Max(0, morale - Random.Range(1, 7));
            HopSoundPlayed = true;
            EmitSfx(HopClips, .5f, 1f, 2f);
        }

        void StartTakeoff(bool flee, Vector3 threat)
        {
            if (flyState != FlyState.Walking || takingOff) return;
            takingOff = true;
            movingGround = false;
            hopping = false;
            hopPending = false;
            hopVelocity = Vector3.zero;
            velocity = Vector3.zero;
            MoveDirClear();
            if (flee)
                PickFlightTarget(threat);
            else
                PickFlightTarget(default);
            if (Random.Range(1, 5) == 1)
            {
                AlertSoundPlayed = true;
                EmitSfx(AlertClips, 1f);
            }
            FlapSoundPlayed = true;
            EmitSfx(FlapClips, .5f, .9f, 1.2f);
            nextFlap = Time.time + Random.Range(.7f, 1.3f);
            PlayClip(TakeoffClip, true);
        }

        void BeginFlightNow(bool flee, Vector3 threat)
        {
            movingGround = false;
            hopping = false;
            hopPending = false;
            takingOff = false;
            if (!TargetNode.HasValue || flee)
                PickFlightTarget(threat);
            if (!TargetNode.HasValue)
            {
                Vector3 dir = Flat(transform.forward);
                if (dir.sqrMagnitude < .001f) dir = Vector3.forward;
                flightTarget = transform.position + dir.normalized * GroundNodeMaxDistance;
                TargetNode = flightTarget;
            }
            Vector3 target = TargetNode.Value + Vector3.up * FlightClearance;
            Vector3 from = transform.position + Vector3.up * BodyCenter;
            Vector3 dir2 = (target - from).sqrMagnitude > .0001f ? (target - from).normalized : Flat(transform.forward).normalized;
            flyState = FlyState.Flying;
            moveDir = dir2;
            velocity = dir2 * AirSpeed;
            soarTime = Time.time + Random.Range(3f, 5f);
            soaring = false;
            transform.position += Vector3.up * .01f;
            PlayClip(FlyClip, true);
            nextFlap = Time.time + Random.Range(.7f, 1.3f);
        }

        void LaunchTakeoff()
        {
            if (!takingOff) return;
            Vector3 target = TargetNode ?? transform.position + transform.forward * 2f;
            Vector3 goal = target + Vector3.up * FlightClearance;
            Vector3 from = transform.position + Vector3.up * BodyCenter;
            Vector3 dir = goal - from;
            if (dir.sqrMagnitude < .0001f) dir = Flat(transform.forward);
            if (dir.sqrMagnitude < .0001f) dir = Vector3.forward;
            dir.Normalize();
            transform.position += Vector3.up * .01f;
            flyState = FlyState.Flying;
            moveDir = dir;
            velocity = dir * TakeoffSpeed;
            soarTime = Time.time + Random.Range(2f, 5f);
            soaring = false;
        }

        void BeginLanding()
        {
            if (flyState == FlyState.Landing) return;
            flyState = FlyState.Landing;
            velocity = Vector3.zero;
            PlayClip(LandClip, true);
        }

        void PickFlightTarget(Vector3 avoid)
        {
            TargetNode = null;
            TargetFromGroundNodes = false;
            TargetPathClear = false;
            RejectedTargets = 0;
            RejectedBlockedPaths = 0;
            TargetNodeAttempts = 0;
            LoadGroundNodes();
            Vector3 origin = transform.position + Vector3.up * BodyCenter;
            bool haveAvoid = avoid != default;
            float bestScore = float.NegativeInfinity;
            PathFinder.PathNode best = null;
            Vector3 bestApproach = default;
            int attempts = Mathf.Min(FlyNodeAttempts, Mathf.Max(groundNodes.Count, 1));
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                PathFinder.PathNode node = groundNodes.Count > 0 ? groundNodes[Random.Range(0, groundNodes.Count)] : null;
                TargetNodeAttempts++;
                if (node == null)
                {
                    RejectedTargets++;
                    continue;
                }
                Vector3 nodePos = GroundPoint(node.Position);
                float distance = Vector3.Distance(Flat(nodePos), Flat(transform.position));
                if (distance < FlyNodeMinDistance || distance > FlyNodeMaxDistance)
                {
                    RejectedTargets++;
                    continue;
                }
                if (haveAvoid)
                {
                    Vector3 away = Flat(nodePos - avoid);
                    if (away.sqrMagnitude < .001f || Vector3.Dot(Flat(transform.position - avoid).normalized, away.normalized) < -.2f)
                    {
                        RejectedTargets++;
                        continue;
                    }
                }
                Vector3 approach = nodePos + Vector3.up * FlightClearance;
                if (!DestinationClear(nodePos, approach))
                {
                    RejectedTargets++;
                    RejectedBlockedPaths++;
                    continue;
                }
                if (!PathClear(origin, approach + Vector3.up * BodyCenter, BodyRadius))
                {
                    RejectedTargets++;
                    RejectedBlockedPaths++;
                    continue;
                }
                float score = distance;
                if (haveAvoid)
                {
                    float separation = Vector3.Distance(Flat(nodePos), Flat(avoid));
                    score = separation * 2f + distance * .25f;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = node;
                    bestApproach = approach;
                    if (!haveAvoid && attempt >= attempts / 2) break;
                }
            }
            if (best == null)
            {
                for (int attempt = 0; attempt < NodeAttempts; attempt++)
                {
                    PathFinder.PathNode node = groundNodes.Count > 0 ? groundNodes[Random.Range(0, groundNodes.Count)] : PathFinder.GetRandomGroundNode();
                    if (node == null) continue;
                    Vector3 nodePos = GroundPoint(node.Position);
                    Vector3 approach = nodePos + Vector3.up * FlightClearance;
                    float distance = Vector3.Distance(Flat(nodePos), Flat(transform.position));
                    if (distance < BodyRadius * 8f || distance > FlyNodeMaxDistance * 1.5f) continue;
                    if (!DestinationClear(nodePos, approach)) continue;
                    if (!PathClear(origin, approach + Vector3.up * BodyCenter, BodyRadius * .75f)) continue;
                    if (haveAvoid && Vector3.Dot(Flat(transform.position - avoid).normalized, Flat(nodePos - avoid).normalized) < 0f) continue;
                    best = node;
                    bestApproach = approach;
                    TargetFromGroundNodes = true;
                    break;
                }
            }
            if (best != null)
            {
                TargetNode = GroundPoint(best.Position);
                flightTarget = TargetNode.Value;
                flightApproach = bestApproach;
                TargetFromGroundNodes = true;
                TargetPathClear = PathClear(origin, bestApproach + Vector3.up * BodyCenter, BodyRadius);
            }
            if (!TargetNode.HasValue)
            {
                Vector3 dir = haveAvoid ? Flat(transform.position - avoid) : Flat(transform.forward);
                if (dir.sqrMagnitude < .001f) dir = Vector3.back;
                dir.Normalize();
                Vector3 fallback = transform.position + dir * GroundNodeMaxDistance;
                fallback.y = GroundHeight(fallback, transform.position.y + 2f);
                TargetNode = fallback;
                flightTarget = fallback;
                flightApproach = fallback + Vector3.up * FlightClearance;
                TargetFromGroundNodes = false;
                TargetPathClear = PathClear(origin, flightApproach + Vector3.up * BodyCenter, BodyRadius);
            }
        }

        void PickGroundTarget(bool away, Vector3 avoid)
        {
            movingGround = false;
            TargetGroundPoint = Vector3.zero;
            bool pickClear = false;
            Vector3 chosen = transform.position;
            TargetNodeAttempts = 0;
            LoadGroundNodes();
            int attempts = 0;
            int maxAttempts = Mathf.Min(NodeAttempts, Mathf.Max(groundNodes.Count, 1));
            if (groundNodes.Count > 0 || PathFinder.GetRandomGroundNode() != null)
            {
                for (int attempt = 0; attempt < maxAttempts; attempt++)
                {
                    PathFinder.PathNode node = groundNodes.Count > 0 ? groundNodes[Random.Range(0, groundNodes.Count)] : PathFinder.GetRandomGroundNode();
                    TargetNodeAttempts++;
                    if (node == null)
                    {
                        RejectedTargets++;
                        continue;
                    }
                    Vector3 candidate = GroundPoint(node.Position);
                    if (Mathf.Abs(candidate.y - transform.position.y) > .55f)
                    {
                        RejectedTargets++;
                        continue;
                    }
                    float distance = Vector3.Distance(Flat(candidate), Flat(transform.position));
                    if (distance < GroundNodeMinDistance || distance > GroundNodeMaxDistance)
                    {
                        RejectedTargets++;
                        continue;
                    }
                    if (away && Vector3.Dot(Flat(transform.position - avoid).normalized, Flat(candidate - transform.position).normalized) < .35f)
                    {
                        RejectedTargets++;
                        continue;
                    }
                    attempts++;
                    if (!PathClear(transform.position + Vector3.up * MarchHeight, candidate + Vector3.up * MarchHeight, BodyRadius))
                    {
                        RejectedTargets++;
                        RejectedBlockedPaths++;
                        continue;
                    }
                    chosen = candidate;
                    pickClear = true;
                    TargetFromGroundNodes = true;
                    break;
                }
            }
            if (!pickClear)
            {
                Vector3 dir;
                if (away)
                {
                    dir = Flat(transform.position - avoid);
                    if (dir.sqrMagnitude < .001f) dir = -Flat(transform.forward);
                    if (dir.sqrMagnitude < .001f) dir = Vector3.back;
                }
                else
                {
                    float angle = Random.Range(0f, 360f);
                    dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                }
                dir.Normalize();
                for (int attempt = 0; attempt < NodeAttempts; attempt++)
                {
                    float distance = Random.Range(GroundNodeMinDistance, GroundNodeMaxDistance);
                    Vector3 candidate = transform.position + dir * distance;
                    candidate.y = GroundHeight(candidate, transform.position.y + 2f);
                    attempts++;
                    TargetNodeAttempts++;
                    if (Mathf.Abs(candidate.y - transform.position.y) > .4f) continue;
                    if (!PathClear(transform.position + Vector3.up * MarchHeight, candidate + Vector3.up * MarchHeight, BodyRadius))
                    {
                        RejectedTargets++;
                        RejectedBlockedPaths++;
                        continue;
                    }
                    chosen = candidate;
                    pickClear = true;
                    TargetFromGroundNodes = false;
                    break;
                }
            }
            if (!pickClear)
            {
                movingGround = false;
                PlayClip(IdleClip);
                return;
            }
            groundTarget = chosen;
            TargetGroundPoint = chosen;
            movingGround = true;
            TargetPathClear = true;
            Vector3 look = Flat(chosen - transform.position);
            if (look.sqrMagnitude > .001f)
                transform.rotation = Quaternion.LookRotation(look, Vector3.up);
            if (attempts == 0) PlayClip(IdleClip);
        }

        void StopGroundMove(bool blocked)
        {
            movingGround = false;
            velocity = Vector3.zero;
            PlayClip(IdleClip);
            nextGroundMove = Time.time + Random.Range(3f, 7f);
            if (!blocked) return;
            WallContacts++;
            Vector3 away = Flat(transform.position - groundTarget);
            if (away.sqrMagnitude < .001f) away = -Flat(transform.forward);
            if (away.sqrMagnitude > .001f)
                transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);
        }

        void LoadGroundNodes()
        {
            groundNodes.Clear();
            foreach (var node in PathFinder.GetNodesOfType(PathFinder.PathNode.NodeType.Ground))
                if (node != null) groundNodes.Add(node);
        }

        bool DestinationClear(Vector3 nodePos, Vector3 approach)
        {
            Vector3 from = nodePos + Vector3.up * (BodyCenter + .02f);
            if (Physics.CheckSphere(from, BodyRadius, groundLayer, QueryTriggerInteraction.Ignore))
            {
                var overlaps = Physics.OverlapSphere(from, BodyRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool selfOnly = true;
                for (int i = 0; i < overlaps.Length; i++)
                    if (overlaps[i] && !overlaps[i].transform.IsChildOf(transform)) { selfOnly = false; break; }
                if (!selfOnly) return false;
            }
            if (!PathClear(from, approach + Vector3.up * BodyCenter, BodyRadius)) return false;
            if (!PathClear(approach + Vector3.up * BodyCenter, from, BodyRadius)) return false;
            return true;
        }

        bool PathClear(Vector3 from, Vector3 to, float radius)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance <= .0001f) return true;
            return !SphereBlocked(from, to, radius);
        }

        bool SphereBlocked(Vector3 from, Vector3 to, float radius)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance <= .0001f) return false;
            Vector3 dir = delta / distance;
            return NearestHit(from, dir, distance, radius, out _, out _, out _);
        }

        bool NearestHit(Vector3 from, Vector3 dir, float distance, float radius, out float hitDistance, out Vector3 hitNormal, out Collider hitCollider)
        {
            hitDistance = 0f;
            hitNormal = -dir;
            hitCollider = null;
            if (dir.sqrMagnitude < .000001f) return false;
            dir.Normalize();
            var overlaps = Physics.OverlapSphere(from, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float bestContact = float.MaxValue;
            for (int i = 0; i < overlaps.Length; i++)
            {
                var col = overlaps[i];
                if (!col || col.isTrigger || col.transform.IsChildOf(transform)) continue;
                Vector3 closest = col.ClosestPoint(from);
                Vector3 normal = from - closest;
                if (normal.sqrMagnitude < .000001f) normal = -dir;
                float depth = (from - closest).sqrMagnitude;
                if (depth < bestContact)
                {
                    bestContact = depth;
                    hitCollider = col;
                    hitNormal = normal.normalized;
                    hitDistance = 0f;
                }
            }
            if (hitCollider != null) return true;
            bool found = false;
            float best = float.MaxValue;
            int count = Physics.SphereCastNonAlloc(from, radius, dir, casts, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = casts[i];
                if (!hit.collider || hit.collider.isTrigger || hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.distance < 0f) continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    hitDistance = hit.distance;
                    hitNormal = hit.normal.sqrMagnitude > .0001f ? hit.normal.normalized : -dir;
                    hitCollider = hit.collider;
                    found = true;
                }
            }
            if (found) return true;
            if (Physics.Raycast(from, dir, out var ray, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (ray.collider && !ray.collider.isTrigger && !ray.collider.transform.IsChildOf(transform))
                {
                    hitDistance = ray.distance;
                    hitNormal = ray.normal.sqrMagnitude > .0001f ? ray.normal.normalized : -dir;
                    hitCollider = ray.collider;
                    return true;
                }
            }
            return false;
        }

        Vector3 ProbeAndDeflect(Vector3 dir, float lookAhead)
        {
            Vector3 center = transform.position + Vector3.up * BodyCenter;
            if (!NearestHit(center, dir, lookAhead, BodyRadius, out _, out Vector3 normal, out _))
                return dir;
            ProbeDeflections++;
            if (normal.sqrMagnitude < .001f) normal = -dir;
            normal.Normalize();
            Vector3 deflect = Vector3.ProjectOnPlane(dir, normal);
            if (deflect.sqrMagnitude < .01f)
            {
                Vector3 right = Vector3.Cross(Vector3.up, dir);
                if (right.sqrMagnitude < .001f) right = transform.right;
                right.Normalize();
                Vector3 leftSpace = Vector3.Cross(Vector3.up, right).normalized;
                deflect = (right * (ClearDistance(center, right, lookAhead) >= ClearDistance(center, -right, lookAhead) ? 1f : -1f) + normal * .65f).normalized;
                if (deflect.sqrMagnitude < .01f)
                    deflect = (Vector3.up * .7f + right).normalized;
            }
            if (deflect.y < -.15f)
                deflect = (deflect + Vector3.up * (-deflect.y + .2f)).normalized;
            if (!PathClear(center, center + deflect * lookAhead, BodyRadius))
            {
                Vector3 best = deflect;
                float bestClear = ClearDistance(center, deflect, lookAhead);
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                Vector3 left = -right;
                Vector3 up = Vector3.up;
                Vector3[] options = { deflect + up * .6f, right + normal * .4f, left + normal * .4f, up + normal * .4f, -dir + normal * .4f };
                for (int i = 0; i < options.Length; i++)
                {
                    Vector3 option = options[i];
                    if (option.sqrMagnitude < .001f) continue;
                    option.Normalize();
                    if (Vector3.Dot(option, dir) < -.7f) continue;
                    float clear = ClearDistance(center, option, lookAhead);
                    if (clear > bestClear + .02f)
                    {
                        bestClear = clear;
                        best = option;
                    }
                }
                deflect = best.sqrMagnitude > .001f ? best.normalized : (-normal + Vector3.up * .4f).normalized;
            }
            return deflect;
        }

        Vector3 Avoidance(Vector3 dir, float lookAhead, Vector3 center)
        {
            float full = ClearDistance(center, dir, lookAhead);
            if (full >= lookAhead - .001f)
                return dir;
            ProbeDeflections++;
            Vector3 normal = Vector3.up;
            if (NearestHit(center, dir, lookAhead, BodyRadius, out _, out Vector3 normalHit, out _))
                normal = normalHit;
            Vector3 tangent = Vector3.ProjectOnPlane(dir, normal);
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < .001f) right = Vector3.Cross(Vector3.up, normal);
            if (right.sqrMagnitude < .001f) right = transform.right;
            right.Normalize();
            Vector3 left = -right;
            float rClear = ClearDistance(center, (right + normal * .25f).normalized, lookAhead);
            float lClear = ClearDistance(center, (left + normal * .25f).normalized, lookAhead);
            Vector3 side = rClear >= lClear ? right : left;
            Vector3 best = (tangent + side * .85f + normal * .35f).normalized;
            if (best.sqrMagnitude < .001f) best = (side + Vector3.up * .5f).normalized;
            if (ClearDistance(center, best, lookAhead) < BodyRadius * 2f)
            {
                Vector3 upDir = (Vector3.up + side * .6f + normal * .4f).normalized;
                if (ClearDistance(center, upDir, lookAhead) > ClearDistance(center, best, lookAhead))
                    best = upDir;
                else
                {
                    Vector3 back = (-dir + side + Vector3.up * .4f).normalized;
                    if (ClearDistance(center, back, lookAhead) > ClearDistance(center, best, lookAhead))
                        best = back;
                }
            }
            return best.sqrMagnitude > .001f ? best.normalized : normal;
        }

        float ClearDistance(Vector3 from, Vector3 dir, float distance)
        {
            if (dir.sqrMagnitude < .001f) return 0f;
            dir.Normalize();
            if (!NearestHit(from, dir, distance, BodyRadius, out float hitDistance, out _, out _)) return distance;
            return Mathf.Clamp(hitDistance, 0f, distance);
        }

        bool SafeMove(Vector3 delta)
        {
            float distance = delta.magnitude;
            if (distance <= .000001f) return true;
            Vector3 dir = delta / distance;
            Vector3 center = transform.position + Vector3.up * BodyCenter;
            if (!NearestHit(center, dir, distance, BodyRadius, out float hitDistance, out Vector3 hitNormal, out _))
            {
                transform.position += delta;
                return true;
            }
            WallContacts++;
            ProbeDeflections++;
            float travel = Mathf.Max(0f, hitDistance - .015f);
            if (NearestHit(center, dir, travel, BodyRadius * .8f, out float innerDistance, out _, out _))
                travel = Mathf.Max(0f, innerDistance - .012f);
            transform.position += dir * Mathf.Min(distance, travel);
            if (hitNormal.sqrMagnitude > .001f)
            {
                Vector3 tangent = Vector3.ProjectOnPlane(dir, hitNormal);
                if (tangent.sqrMagnitude > .001f)
                {
                    Vector3 push = (tangent.normalized + hitNormal * .35f).normalized;
                    float slide = Mathf.Min(distance * .5f, (AirSpeed * ProbeTime) * .25f);
                    Vector3 nextOrigin = transform.position + Vector3.up * BodyCenter;
                    if (!SphereBlocked(nextOrigin, nextOrigin + push * slide, BodyRadius * .7f))
                        transform.position += push * slide;
                }
            }
            return false;
        }

        bool FindThreat(out Vector3 threat, out float distance)
        {
            threat = default;
            distance = float.MaxValue;
            var player = GlobalGorillaTransform;
            if (player)
            {
                threat = player.position;
                distance = Vector3.Distance(transform.position, player.position);
            }
            return player != null;
        }

        bool HearDangerSound()
        {
            Vector3 center = transform.position;
            bool heard = false;
            for (int i = ScentManager.cachedScents.Count - 1; i >= 0; i--)
            {
                var scent = ScentManager.cachedScents[i];
                if (!scent || scent.Duration <= 0f) continue;
                if (scent.ScentKind != ScentManager.Scents.Gunfire && scent.ScentKind != ScentManager.Scents.Explosion &&
                    scent.ScentKind != ScentManager.Scents.SmellDanger) continue;
                if (countedScents.Contains(scent)) continue;
                if ((scent.transform.position - center).sqrMagnitude > DangerSoundRadius * DangerSoundRadius) continue;
                countedScents.Add(scent);
                heard = true;
            }
            return heard;
        }

        bool ForceFlyAwayFrom(Vector3 point)
        {
            if (isDead) return false;
            if (flyState == FlyState.Walking)
            {
                forcedFly = true;
                StartTakeoff(true, point);
                return true;
            }
            PickFlightTarget(point);
            return true;
        }

        public void FlyAway() => ForceFlyAwayFrom(transform.position - transform.forward);
        public void FlyAwayFrom(Vector3 point) => ForceFlyAwayFrom(point);

        public void FlyTo(Vector3 point)
        {
            if (isDead) return;
            Vector3 node = GroundPoint(point);
            TargetNode = node;
            flightTarget = node;
            flightApproach = node + Vector3.up * FlightClearance;
            TargetFromGroundNodes = false;
            TargetPathClear = PathClear(transform.position + Vector3.up * BodyCenter, flightApproach + Vector3.up * BodyCenter, BodyRadius);
            movingGround = false;
            hopping = false;
            hopPending = false;
            if (flyState == FlyState.Walking)
            {
                takingOff = true;
                velocity = Vector3.zero;
                moveDir = Vector3.zero;
                PlayClip(TakeoffClip, true);
            }
            else
            {
                takingOff = false;
                flyState = FlyState.Flying;
                Vector3 to = (flightApproach + Vector3.up * BodyCenter) - (transform.position + Vector3.up * BodyCenter);
                moveDir = to.sqrMagnitude > .0001f ? to.normalized : transform.forward;
                velocity = moveDir * AirSpeed;
                PlayClip(FlyClip, true);
            }
        }

        void MoveDirClear() => moveDir = Vector3.zero;

        void FaceFlight(Vector3 dir, float bank, float dt)
        {
            Vector3 flat = Flat(dir);
            if (flat.sqrMagnitude < .0001f) return;
            float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(dir.normalized.y, -1f, 1f)) * Mathf.Rad2Deg * .6f, -35f, 35f);
            Quaternion target = Quaternion.LookRotation(flat.normalized, Vector3.up) * Quaternion.Euler(pitch, 0f, bank);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, Mathf.Clamp01(dt * 8f));
        }

        void AnimateState()
        {
            if (!animator) return;
            if (currentClip != null && (currentClip == FlyClip || currentClip == SoarClip) && flyState == FlyState.Flying && !takingOff)
                PlayClip(soaring ? SoarClip : FlyClip);
        }

        void PlayClip(string name, bool restart = false)
        {
            if (name == null) return;
            if (!restart && currentClip == name) return;
            if (!animator) { currentClip = name; return; }
            if (!animator.SetSequence(name, restart)) return;
            currentClip = name;
        }

        void OnAnimationEvent(StudioAnimLibrary.Event e)
        {
            AnimationEventCount++;
            string name = e.name ?? "";
            if (string.Equals(name, "AE_CROW_TAKEOFF", System.StringComparison.OrdinalIgnoreCase))
            {
                TakeoffEventSeen = true;
                LaunchTakeoff();
            }
            else if (string.Equals(name, "AE_CROW_HOP", System.StringComparison.OrdinalIgnoreCase))
            {
                HopEventSeen = true;
                LaunchHop();
            }
            else if (string.Equals(name, "AE_CROW_FLY", System.StringComparison.OrdinalIgnoreCase))
            {
                soaring = false;
                soarTime = Time.time + Random.Range(3f, 5f);
                takingOff = false;
                PlayClip(FlyClip, true);
            }
        }

        void EmitSfx(string[] names, float volume, float pitchMin = 1f, float pitchMax = 1f)
        {
            if (!voice || names == null || names.Length == 0) return;
            string clipName = names[Random.Range(0, names.Length)];
            var clip = GSounds.Get(clipName);
            if (!clip) return;
            voice.pitch = pitchMax > pitchMin ? Random.Range(pitchMin, pitchMax) : pitchMin;
            voice.PlayOneShot(clip, volume);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (isDead || damage <= 0f) return;
            if (currentHealth > 0f)
            {
                PainSoundPlayed = true;
                EmitSfx(PainClips, .8f);
                LastDamageFled = true;
                dangerSoundTime = Time.time + DangerCooldown;
                if (flyState == FlyState.Walking)
                    StartTakeoff(true, GlobalGorillaTransform ? GlobalGorillaTransform.position : transform.position - transform.forward);
                else if (flyState != FlyState.Falling)
                {
                    PickFlightTarget(GlobalGorillaTransform ? GlobalGorillaTransform.position : transform.position - transform.forward);
                    takingOff = false;
                    flyState = FlyState.Flying;
                }
            }
        }

        protected override void OnDie()
        {
            DeathSoundPlayed = true;
            EmitSfx(DieClips, .8f, .9f, 1.05f);
            SquawkSoundPlayed = true;
            EmitSfx(SquawkClips, .6f);
            GibSoundPlayed = true;
            EmitSfx(GibClips, .7f);
            deathVelocity = velocity;
            deadGrounded = false;
            velocity = Vector3.zero;
            takingOff = false;
            hopping = false;
            hopPending = false;
            movingGround = false;
            PlayClip(DeathClip, true);
        }

        protected override void OnDestroy()
        {
            if (animator) animator.AnimEvent -= OnAnimationEvent;
            base.OnDestroy();
        }

        public override void OnHitByObject(float mass, Vector3 basePos)
        {
            if (isDead || mass <= 0f) return;
            TakeDamage(maxHealth, DamageType.Normal, basePos, Vector3.up);
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (isDead) { base.ApplyDamageAmount(amount, context); return; }
            base.ApplyDamageAmount(amount, context);
        }

        protected override void HandleStateChange() { }

        public override void HandleForceChangeState(string newState)
        {
            if (newState == null) return;
            if (newState.Equals("Fly", System.StringComparison.OrdinalIgnoreCase) ||
                newState.Equals("FlyAway", System.StringComparison.OrdinalIgnoreCase) ||
                newState.Equals("Flying", System.StringComparison.OrdinalIgnoreCase))
                FlyAway();
        }

        public override string GetCurrentState() => isDead ? "Dead" : flyState.ToString();

        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * 6f * HU;
        public override Vector3 EyePosition() => transform.position + Vector3.up * EyeHeight;
        public override Vector3 GetHullMins() => new Vector3(-BodyRadius, 0f, -BodyRadius);
        public override Vector3 GetHullMaxs() => new Vector3(BodyRadius, BodyHeight, BodyRadius);

        Vector3 GroundPoint(Vector3 point) => new Vector3(point.x, GroundHeight(point + Vector3.up * .5f, point.y + 1.5f), point.z);

        float GroundHeight(Vector3 point, float maxY)
        {
            Vector3 origin = new Vector3(point.x, Mathf.Max(point.y, maxY), point.z);
            Vector3 downOrigin = origin + Vector3.up * .5f;
            int count = Physics.RaycastNonAlloc(downOrigin, Vector3.down, casts, 3f, groundLayer, QueryTriggerInteraction.Ignore);
            float best = float.MinValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = casts[i];
                if (!hit.collider || hit.collider.isTrigger || hit.collider.transform.IsChildOf(transform)) continue;
                if (hit.point.y > maxY + .25f) continue;
                if (hit.point.y > best)
                {
                    best = hit.point.y;
                    found = true;
                }
            }
            if (found) return best;
            if (Physics.Raycast(downOrigin, Vector3.down, out var single, 3f, groundLayer, QueryTriggerInteraction.Ignore) &&
                !single.collider.transform.IsChildOf(transform) && !single.collider.isTrigger)
                return single.point.y;
            return point.y;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
