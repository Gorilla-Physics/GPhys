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
using GPhys.PhysNetwork;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public class AntlionGuard : GNPC, ILegIKHost
    {
        const float HU = HL2Props.HU;
        public const float ANTLIONGUARD_CHARGE_MIN = 256 * HU, ANTLIONGUARD_CHARGE_MAX = 2048 * HU;
        const float ANTLIONGUARD_MELEE1_RANGE = 156 * HU, ANTLIONGUARD_MELEE1_CONE = .7f;
        public const float WalkSpeed = 180 * HU, RunSpeed = 332.5f * HU, ChargeSpeed = 470.85f * HU;
        const float HurtSpeed = 337.74f * HU;
        const float ANTLIONGUARD_POISON_TO = 12;
        public static GConsole.ConVar sk_antlionguard_health = new("sk_antlionguard_health", "0", "guard health (0 uses skill.cfg)");
        public static GConsole.ConVar sk_antlionguard_dmg_charge = new("sk_antlionguard_dmg_charge", "0", "charge damage to players (0 uses skill.cfg)");
        public static GConsole.ConVar sk_antlionguard_dmg_shove = new("sk_antlionguard_dmg_shove", "0", "shove damage to players (0 uses skill.cfg)");
        public static GConsole.ConVar g_debug_antlionguard = new("g_debug_antlionguard", "0", "1 schedules, 2 summons");
        public static GConsole.ConVar g_antlionguard_hemorrhage = new("g_antlionguard_hemorrhage", "1", "bleed when wounded");
        static float Skill(GConsole.ConVar setting, float fallback) => setting.GetFloat() > 0 ? setting.GetFloat() : fallback;

        public override string NpcClass => "Xen-AntlionSpecies";
        public NavMeshAgent agent;
        public Animator animator;
        public ParticleSystem BleedParticle;
        public Transform currentTarget;
        public enum State { Idle, Hunting, FaceCharge, ChargeStart, ChargeLoop, ChargeStop, ChargeCrash,
            Melee, PhysicsAttack, Throw, Bark, Roar, HeavyDamage, Unburrow, FindChargePosition, Dead }
        public State state;
        public bool isCharging => state is State.ChargeStart or State.ChargeLoop;
        public bool canMove => state is State.Idle or State.Hunting or State.PhysicsAttack or State.FindChargePosition;
        bool Navigating => agent && agent.isActiveAndEnabled && agent.isOnNavMesh;
        // two separate keys in the map: cavernbreed is the look, incavern is the attitude
        public bool m_bCavernBreed, m_bInCavern;
        bool Cornered => m_bInCavern && !m_hChargeTarget;
        string Attacker => m_bCavernBreed ? "Antlion Guardian" : "Antlion Guard";
        bool m_bBarkEnabled, m_bPreferPhysicsAttack, m_bDecidedNotToStop, m_bIsBurrowed;
        float m_flChargeTime, m_flNextAttack, m_flNextRoarTime, m_flNextSummonTime, m_flNextHeavyFlinchTime;
        float m_flPhysicsCheckTime, m_flWaitFinished, m_flBreathTime, m_flLastSeen, nextLook;
        float taskStart, taskDuration, m_poseHead_Yaw, m_poseHead_Pitch, gestureEnd;
        int m_iChargeMisses, eventIndex, bleedingLevel = -1;
        Transform m_hChargeTarget, m_hChargeTargetPosition, m_hOldTarget, m_hShoveTarget, head;
        Rigidbody m_hPhysicsTarget;
        Vector3 m_vecPhysicsTargetStartPos, standAt, lastKnown, previousPosition;
        Vector3? possessedAim;
        readonly List<GNPC> summoned = new();
        readonly HashSet<Rigidbody> failed = new();
        readonly HashSet<Rigidbody> shocked = new();
        readonly Collider[] overlaps = new Collider[128];
        readonly RaycastHit[] hits = new RaycastHit[32];
        AudioSource body, voice, impact;
        Envelope m_pGrowlHighSound, m_pConfusedSound, m_pBreathSound, m_pGrowlIdleSound;
        bool m_bStopped;
        float idlePitch = 1, breathPitch = 1, breathFade = 1;
        string gait;
        float moveSpeed, driveSpeed;
        Vector3 driveHeading;
        readonly Vector3[] corners = new Vector3[3];
        Vector3 enemyVelocity, lastEnemyPosition;
        readonly MeshRenderer[] m_hCaveGlow = new MeshRenderer[2];
        Material glowMaterial;
        ParticleSystem mist;
        int variant;
        const string Model = "NPC_Guard/";
        const string Spine = Model + "Antlion_guard_reference.002_skeleton/Antlion_Guard.body/Antlion_Guard.spine1/";
        static AudioClip[] lightSteps, heavy, farLight, farHeavy, anger, death, frustrated, pain, shell;
        static AudioClip[] Clips(params string[] names) => Array.ConvertAll(names, GSounds.Get);
        internal static AudioClip[] StepLight => lightSteps ??= Clips("alg_foot_light1", "alg_foot_light2");
        internal static AudioClip[] StepHeavy => heavy ??= Clips("alg_foot_heavy1", "alg_foot_heavy2");
        internal static AudioClip[] FarStepLight => farLight ??= Clips("alg_far_foot_light1", "alg_far_foot_light2");
        internal static AudioClip[] FarStepHeavy => farHeavy ??= Clips("alg_far_foot_heavy1", "alg_far_foot_heavy2");
        internal static AudioClip[] FrustratedRoar => frustrated ??= Clips("alg_frustrated_growl1", "alg_frustrated_growl2", "alg_frustrated_growl3");
        internal static AudioClip[] Pain_Roar => pain ??= Clips("alg_pain1", "alg_pain2");
        internal static AudioClip[] ShellCrack => shell ??= Clips("alg_shellcrack1", "alg_shellcrack2");
        internal static AudioClip[] Anger => anger ??= new[] { GSounds.Get("alg_angry1"), GSounds.Get("alg_angry2"), GSounds.Get("alg_angry3") };
        internal static AudioClip[] Death => death ??= new[] { GSounds.Get("alg_antlion_guard_die1"), GSounds.Get("alg_antlion_guard_die2") };
        static AudioClip Pick(AudioClip[] clips) => clips[Random.Range(0, clips.Length)];

        protected override void Start()
        {
            maxHealth = Skill(sk_antlionguard_health, 500);
            agent = GetComponent<NavMeshAgent>();
            if (agent)
            {
                agent.updateRotation = false;
                agent.speed = RunSpeed;
                agent.stoppingDistance = 0;
                // Drive does the speeding up and slowing down, the agent only has to keep up
                agent.acceleration = 1000;
            }
            animator = transform.Find("NPC_Guard")?.GetComponent<Animator>();
            head = transform.Find(Spine + "Antlion_Guard.spine2/Antlion_Guard.spine3/Antlion_Guard.head");
            BleedParticle = transform.Find(Model + "Effects/Bleeding")?.GetComponent<ParticleSystem>();
            mist = transform.Find(Model + "Effects/Bleeding/BleedingMist")?.GetComponent<ParticleSystem>();
            BindLegs();
            if (animator && animator.runtimeAnimatorController)
                footsteps = new Footsteps(animator, Footstep);
            body = GetComponent<AudioSource>() ?? gameObject.AddComponent<AudioSource>();
            body.spatialBlend = 1;
            voice = Channel(100);
            impact = Channel(90);
            m_pGrowlHighSound = new Envelope(Channel(100));
            m_pConfusedSound = new Envelope(Channel(90));
            m_pBreathSound = new Envelope(Channel(75));
            m_pGrowlIdleSound = new Envelope(Channel(80));
            SetRange(body, 90);
            if (m_bCavernBreed) CreateGlows();
            previousPosition = transform.position;
            // HL2: no ragdoll till the death anim has finished falling over
            deathCreatesRagdoll = false;
            RagdollCounterpart = Plugin.Instance.AntlionGuardCounterpart;
            CustomRagdollManag += BecomeRagdoll;
            base.Start();
            StartSounds();
        }

        public Transform LegRoot => transform;
        public Animator LegAnimator => animator;
        AntlionGuardFootIK.Driver footTiming;
        public bool LegIKSuspended => m_bIsBurrowed || (IsDead && state != State.Dead);
        public bool UseContactCurves => footTiming != null;
        public float LegGroundHeight => transform.position.y;
        public float LegProbeCeiling => LegGroundHeight + 50 * HU;
        public LayerMask LegGroundMask => groundLayer;
        public bool IgnoreLegHit(Collider c) => c.transform.IsChildOf(transform);
        public void OnLegPlant(LegIK leg, Vector3 point, bool procedural) { }
        public void OnLegLift(LegIK leg) { }

        void BindLegs()
        {
            var legs = new List<AntlionGuardFootIK>(4);
            foreach (string name in new[] { "LFTarget", "RFTarget", "LBTarget", "RBTarget" })
            {
                Transform t = transform.Find(Model + "Rig 1/" + name);
                if (t) legs.Add(t.gameObject.AddComponent<AntlionGuardFootIK>());
                else Log.Warn("guard's missing a foot: " + name);
            }
            var group = legs.ToArray();
            if (group.Length == 4 && animator)
                footTiming = AntlionGuardFootIK.Driver.Create(animator, group);
            foreach (var leg in group) leg.Bind(this, null, group);
            if (footTiming == null) Log.Warn("guard couldn't bind the model's ik chains, using procedural steps");
        }

        Footsteps footsteps;
        void LateUpdate()
        {
            footTiming?.Evaluate(Time.deltaTime);
            foreach (var glow in m_hCaveGlow)
                if (glow) PlaceGlow(glow.transform);
            if (footsteps != null && animator.isActiveAndEnabled && !IsDead && !m_bIsBurrowed)
                footsteps.Evaluate();
        }

        public override Vector3 EyePosition() => head ? head.position : WorldSpaceCenter();
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * (50 * HU);
        public override Vector3 GetHullMins() => new Vector3(-40, 0, -40) * HU;
        public override Vector3 GetHullMaxs() => new Vector3(40, 100, 40) * HU;
        public override Color GetBloodColor() => new Color(.71f, 1, 0);
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        static Vector3 Center(Transform t) => t.TryGetComponent<GNPC>(out var npc) ? npc.WorldSpaceCenter() : t.position;
        static bool Alive(Transform t) => t && t.gameObject.activeInHierarchy && (!t.TryGetComponent<GNPC>(out var npc) || !npc.IsDead);
        Vector3 ToEnemy => Flat(lastKnown - transform.position);
        float Facing(Vector3 delta) => Vector3.Dot(transform.forward, Flat(delta).normalized);

        public override Transform Look()
        {
            Transform best = null;
            float distance = float.PositiveInfinity, health = float.PositiveInfinity;
            void Consider(Transform t, float hp)
            {
                if (!t || hp <= 0 || SourceMapCanTarget?.Invoke(t) == false) return;
                var delta = t.position - transform.position;
                float d = delta.sqrMagnitude;
                if (d > distance || (d == distance && hp >= health) || Facing(delta) < -.4f || !CanSee(t)) return;
                best = t;
                distance = d;
                health = hp;
            }
            foreach (var npc in GNPC.TargetableNPCs)
                if (npc && !npc.IsDead && (SourceMapCanTarget != null || npc.NpcClass != NpcClass)) Consider(npc.transform, npc.CurrentHealth);
            if (GTHealth.Instance) Consider(GlobalGorillaTransform, GTHealth.Instance.currentHealth);
            foreach (var t in RetroPlayerTargets.RemoteHeads()) Consider(t, 100);
            return best;
        }

        protected override void Think()
        {
            if (m_bIsBurrowed || IsDead) return;
            PrescheduleThink();
            if (!canMove) return;
            GatherConditions();
            State next = SelectSchedule();
            if (next != state) StartTask(next);
            if (!Navigating || !canMove || state == State.Idle) return;
            agent.isStopped = false;
            agent.speed = driveSpeed;
            Vector3 goal = state == State.PhysicsAttack ? standAt :
                state == State.FindChargePosition ? m_hChargeTargetPosition.position : lastKnown;
            if (NavMesh.SamplePosition(goal, out var hit, 156 * HU, agent.areaMask))
                agent.SetDestination(hit.position);
        }

        void PrescheduleThink()
        {
            if ((m_hChargeTargetPosition && !Alive(m_hChargeTarget)) || (m_hChargeTarget && !m_hChargeTargetPosition))
                InputClearChargeTarget();
            if (canMove && !m_hChargeTarget && !m_hShoveTarget && Time.time >= nextLook)
            {
                nextLook = Time.time + .5f;
                var seen = Look();
                if (seen && currentTarget != seen)
                {
                    currentTarget = seen;
                    failed.Clear();
                    m_hPhysicsTarget = null;
                    m_flLastSeen = Time.time;
                }
            }
            if (!Alive(m_hShoveTarget)) m_hShoveTarget = null;
            if (!Alive(currentTarget) || SourceMapCanTarget?.Invoke(currentTarget) == false || (!m_hChargeTarget && Time.time - m_flLastSeen > 120))
                currentTarget = null;
            if (currentTarget)
            {
                if (CanSee(currentTarget)) m_flLastSeen = Time.time;
                if (m_hChargeTarget || Time.time - m_flLastSeen <= 60) lastKnown = currentTarget.position;
            }
            UpdateHead();
        }

        void GatherConditions()
        {
            summoned.RemoveAll(n => !n || n.IsDead);
            MaintainPhysicsTarget();
            if (currentTarget && !m_hPhysicsTarget && Time.time >= m_flPhysicsCheckTime &&
                (m_bPreferPhysicsAttack || (!m_bInCavern && (state == State.Hunting || IsUnreachable()))))
                UpdatePhysicsTarget();
        }

        bool IsUnreachable() => Navigating && !agent.pathPending && agent.pathStatus != NavMeshPathStatus.PathComplete;
        bool CanSummon(bool ignoreTime) => m_bBarkEnabled && summoned.Count < 2 && (ignoreTime || Time.time >= m_flNextSummonTime);

        State SelectSchedule()
        {
            if (!currentTarget) return State.Idle;
            if (m_hPhysicsTarget && (m_bPreferPhysicsAttack || state == State.PhysicsAttack)) return State.PhysicsAttack;
            if (m_hChargeTarget && m_hChargeTargetPosition)
                return ShouldCharge(transform.position, lastKnown, false, false) ? State.FaceCharge : State.FindChargePosition;
            return SelectCombatSchedule();
        }

        State SelectCombatSchedule()
        {
            var delta = MeleeDelta();
            if (MeleeAttack1Conditions(Facing(delta), delta.magnitude) && CanSee(currentTarget)) return State.Melee;
            if (CanSummon(false))
            {
                if (summoned.Count > 0 && ShouldCharge(transform.position, lastKnown, true, false)) return State.FaceCharge;
                return State.Bark;
            }
            if (IsUnreachable()) return SelectUnreachableSchedule();
            if (m_hPhysicsTarget) return State.PhysicsAttack;
            if (m_iChargeMisses >= 2 && CanSummon(true))
            {
                m_iChargeMisses--;
                return State.Bark;
            }
            return ShouldCharge(transform.position, lastKnown, true, false) ? State.FaceCharge : State.Hunting;
        }

        // HL2: in the caves he leads his target by a quarter second
        Vector3 MeleeDelta() => Center(currentTarget) - WorldSpaceCenter() + (m_bInCavern ? enemyVelocity * .25f : Vector3.zero);

        State SelectUnreachableSchedule()
        {
            if (Cornered) return State.Hunting;
            if (m_hPhysicsTarget) return State.PhysicsAttack;
            if (Time.time >= m_flNextRoarTime && CanSee(currentTarget))
            {
                m_flNextRoarTime = Time.time + Random.Range(20f, 40f);
                return State.Roar;
            }
            return State.Hunting;
        }

        bool MeleeAttack1Conditions(float dot, float distance) =>
            Time.time >= m_flNextAttack && !isCharging && distance <= ANTLIONGUARD_MELEE1_RANGE && dot >= ANTLIONGUARD_MELEE1_CONE;

        public bool ShouldCharge(Vector3 startPos, Vector3 endPos, bool useTime, bool checkForCancel)
        {
            if (!currentTarget || !Navigating || Cornered) return false;
            float distance = Flat(endPos - startPos).magnitude;
            if (!checkForCancel && ((useTime && Time.time < m_flChargeTime) ||
                distance < ANTLIONGUARD_CHARGE_MIN || distance > ANTLIONGUARD_CHARGE_MAX)) return false;
            if (currentSquad != null)
                foreach (var member in currentSquad.SquadMembers)
                    if (member.NPC is AntlionGuard other && other != this && !other.IsDead &&
                        (other.isCharging || other.state == State.FaceCharge ||
                        (other.transform.position - endPos).sqrMagnitude < (startPos - endPos).sqrMagnitude)) return false;

            if (!NavMesh.SamplePosition(endPos, out var goal, 156 * HU, agent.areaMask)) return false;
            if (agent.Raycast(goal.position, out var wall) &&
                (wall.distance < ANTLIONGUARD_CHARGE_MIN || Mathf.Abs(wall.position.y - goal.position.y) > 18 * HU ||
                Flat(wall.position - goal.position).magnitude > 64 * HU)) return false;
            if (Probe(Flat(endPos - startPos).normalized, distance - 40 * HU, true, out var hit) &&
                (hit.distance < ANTLIONGUARD_CHARGE_MIN || distance - hit.distance > 64 * HU)) return false;
            if (useTime) m_flChargeTime = Time.time + 4;
            return true;
        }

        float MaxYawSpeed()
        {
            if (state is State.Melee or State.Bark) return 0;
            if (gait == "ChargeLoop") return 16;
            if (currentTarget && currentTarget.TryGetComponent<GNPC>(out _)) return 16;
            if (state == State.ChargeStart) return 4;
            if (state == State.ChargeStop) return 8;
            if (state != State.ChargeLoop) return 20;
            float distance = ToEnemy.magnitude;
            return distance > 512 * HU ? 16 : Mathf.Lerp(1, 2, distance / (512 * HU));
        }

        void Face(Vector3 direction)
        {
            if (direction.sqrMagnitude < .0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                MaxYawSpeed() * 10 * Time.fixedDeltaTime);
        }

        float GetIdealSpeed() => m_bInCavern ? ChargeSpeed : GetHealthPercentage() <= .25f ? HurtSpeed : RunSpeed;

        // HL2: CAI_BlendedMotor::BuildVelocityScript. The move turns with the path straight away and the turn costs
        // speed instead. A NavMeshAgent's own acceleration drags the old velocity round the corner, which is the skating.
        void Drive()
        {
            if (!Navigating || agent.isStopped) { driveSpeed = 0; return; }
            if (agent.pathPending && !agent.hasPath) return;
            float ideal = GetIdealSpeed(), accel = ideal + 50 * HU, limit = ideal;
            int count = agent.path.GetCornersNonAlloc(corners);
            if (count > 1)
            {
                Vector3 leg = Flat(corners[1] - transform.position);
                Vector3 heading = leg.normalized;
                if (heading != Vector3.zero)
                {
                    if (driveSpeed > 0) driveSpeed *= Mathf.Clamp01(Vector3.Dot(driveHeading, heading));
                    driveHeading = heading;
                    // slow down in time for the next corner, or for the end of the path
                    float corner = count > 2
                        ? ideal * Mathf.Clamp01(Vector3.Dot(heading, Flat(corners[2] - corners[1]).normalized) + .2f) : 0;
                    limit = Mathf.Min(ideal, Mathf.Sqrt(corner * corner + 2 * accel * leg.magnitude));
                }
            }
            driveSpeed = Mathf.Min(limit, driveSpeed + accel * Time.fixedDeltaTime);
            agent.speed = driveSpeed;
        }

        void StartTask(State next, int choice = 0)
        {
            if (state == State.Melee && next != State.Melee) possessedAim = null;
            if ((state is State.Throw or State.PhysicsAttack) && next is not (State.Throw or State.PhysicsAttack))
                m_hPhysicsTarget = null;
            state = next;
            taskStart = Time.time;
            variant = choice;
            eventIndex = 0;
            if (Navigating)
            {
                agent.isStopped = !canMove || state == State.Idle;
                if (agent.isStopped)
                {
                    agent.ResetPath();
                    agent.velocity = Vector3.zero;
                    // map paths and possession read this one, so don't leave them half a ramp
                    agent.speed = GetIdealSpeed();
                    driveSpeed = 0;
                }
            }
            if (next == State.PhysicsAttack) m_flWaitFinished = Time.time + 30;
            if (next == State.ChargeStart) m_bDecidedNotToStop = false;
            if (g_debug_antlionguard.GetInt() == 1) Log.Chatty("guard picked " + next);
            PlayActivity();
            if (next != State.Dead) Publish("guard_task", new Vector3((int)next, choice, 0));
        }

        void PlayActivity()
        {
            (string clip, float duration) = state switch
            {
                State.ChargeStart => ("ChargeStart", 1.2f),
                State.ChargeLoop => ("ChargeLoop", .5f),
                State.ChargeStop => ("ChargeStop", 55f / 30f),
                State.ChargeCrash => ("ChargeCrash" + (variant + 1), variant == 0 ? 3.266667f : variant == 1 ? 3.3f : 1.933333f),
                State.Melee => ("Shove", 2.1f),
                State.Throw => (variant == 0 ? "ThrowLeft" : variant == 1 ? "ThrowMiddle" : "ThrowRight", 1.4f),
                State.Bark => ("Bark", 2.5f),
                State.Roar => ("Roar", 4.666667f),
                State.HeavyDamage => (variant switch { 0 => "PhysHitFL", 1 => "PhysHitFR", 2 => "PhysHitRL", _ => "PhysHitRR" }, 2.4f),
                State.Unburrow => ("FloorBreak", 3.766667f),
                State.Dead => ("Death", 2.866667f),
                _ => (null, 0f)
            };
            taskDuration = duration;
            if (duration == 0) clip = gait = PickGait();
            else gait = null;
            if (animator)
            {
                animator.speed = state switch
                {
                    State.Melee => 1.75f / duration,
                    State.ChargeLoop or State.ChargeStop => 1,
                    _ => 1.25f
                };
                animator.CrossFadeInFixedTime(clip, .07f, 0, 0);
                animator.SetLayerWeight(1, ShouldWatchEnemy() ? 1 : 0);
            }
            if (state is State.Melee or State.Throw or State.ChargeStart) VoiceGrowl();
            if (state == State.ChargeCrash) { VoicePain(); ImpactSound(); }
            if (state == State.ChargeStop) VoiceSqueeze();
            if (state == State.Unburrow)
            {
                SetBurrowed(false);
                Emit(impact, Clips("antlion_digup1"), 75, .75f, .75f, .95f, 1.05f);
                Shake(transform.position, .5f, 80, 1, 256);
            }
            if (state == State.HeavyDamage) VoicePain();
            if (state == State.Dead) Emit(voice, Death, 100, 1, 1, .95f, 1.05f);
        }

        public override void FixedUpdate()
        {
            if (IsDead || IsNetworkReplica || m_bIsBurrowed) return;
            if (possessedAim.HasValue && !isBeingMindControlled) { StartTask(State.Idle); return; }
            if (!canThink && !possessedAim.HasValue)
            {
                if (driveSpeed > 0)
                {
                    if (agent && agent.speed == driveSpeed) agent.speed = GetIdealSpeed();
                    driveSpeed = 0;
                }
                if (isBeingMindControlled && !canMove) StartTask(State.Idle);
                return;
            }
            RunTask(Time.time - taskStart);
        }

        void RunTask(float elapsed)
        {
            switch (state)
            {
                case State.Idle: return;
                case State.FindChargePosition:
                case State.Hunting:
                    if (Clothesline()) return;
                    Drive();
                    if (currentTarget) Face(Navigating && agent.desiredVelocity.sqrMagnitude > .01f ?
                        Flat(agent.desiredVelocity) : ToEnemy);
                    return;
                case State.PhysicsAttack:
                    if (!m_hPhysicsTarget || !currentTarget) { StartTask(State.Idle); return; }
                    if (Flat(standAt - transform.position).magnitude > 32 * HU)
                    {
                        Drive();
                        Face(Flat(standAt - transform.position));
                        return;
                    }
                    if (Navigating)
                    {
                        agent.isStopped = true;
                        agent.speed = driveSpeed = 0;
                    }
                    Face(ToEnemy);
                    if (Facing(ToEnemy) < .98f) return;
                    Vector3 dir = Flat(m_hPhysicsTarget.worldCenterOfMass - transform.position);
                    float angle = Vector3.SignedAngle(transform.forward, dir, Vector3.up);
                    if (dir.magnitude > 256 * HU || Mathf.Abs(angle) > 55)
                    {
                        RememberFailedPhysicsTarget();
                        StartTask(State.Idle);
                    }
                    else StartTask(State.Throw, angle < -22.5f ? 0 : angle > 22.5f ? 2 : 1);
                    return;
                case State.FaceCharge:
                    if (!Alive(currentTarget) || !Navigating || ToEnemy.sqrMagnitude < .0001f) { StartTask(State.Idle); return; }
                    Face(ToEnemy);
                    if (Facing(ToEnemy) > .995f) StartTask(State.ChargeStart);
                    return;
                case State.ChargeStart:
                case State.ChargeLoop:
                    if (state == State.ChargeStart && elapsed >= taskDuration) StartTask(State.ChargeLoop);
                    RunCharge();
                    return;
                case State.ChargeStop:
                    float brakeStep = 120.11f * HU * Time.fixedDeltaTime;
                    if (Navigating && !Probe(transform.forward, brakeStep, true, out _))
                        agent.Move(transform.forward * brakeStep);
                    break;
                case State.ChargeCrash:
                    if (eventIndex++ == 0) ImpactShock(transform.position + transform.forward * (64 * HU), 200 * HU, 500, null);
                    break;
                default:
                    HandleAnimEvent(elapsed);
                    break;
            }
            if (elapsed >= taskDuration)
            {
                if (state == State.Bark) SummonAntlions();
                StartTask(State.Idle);
            }
        }

        // HL2: the cavern one takes a swing at you on the way past
        bool Clothesline()
        {
            if (!m_bInCavern || !currentTarget) return false;
            if (gait == "ChargeLoop") ChargeLookAhead();
            if (currentTarget.GetComponentInParent<GNPC>() || gait != "ChargeLoop") return false;
            var delta = MeleeDelta();
            if (!MeleeAttack1Conditions(Facing(delta), delta.magnitude) || !CanSee(currentTarget)) return false;
            Gesture(true);
            ChargeDamage(currentTarget);
            m_flNextAttack = Time.time + 2;
            m_iChargeMisses = 0;
            StartTask(State.ChargeStop);
            return true;
        }

        void HandleAnimEvent(float elapsed)
        {
            if (state == State.Bark)
            {
                while (eventIndex < 3 && elapsed >= .5f * (eventIndex + 1)) { VoiceBark(); eventIndex++; }
                return;
            }
            if (eventIndex != 0) return;
            if (state == State.Unburrow && elapsed >= 1f / 30) Dust(transform.position + Vector3.up * (24 * HU));
            else if (state == State.Roar && elapsed >= 1) VoiceRoar();
            else if (state == State.Melee && elapsed >= .5f) Shove();
            else if (state == State.Throw && elapsed >= .5f) ShovePhysicsObject();
            else return;
            eventIndex++;
        }

        bool Probe(Vector3 dir, float length, bool brushOnly, out RaycastHit nearest)
        {
            nearest = default;
            if (length <= 0) return false;
            int count = Physics.BoxCastNonAlloc(transform.position + Vector3.up * (68 * HU),
                new Vector3(40, 31, 40) * HU, dir, hits, transform.rotation, length,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.collider.transform.IsChildOf(transform) || (nearest.collider && nearest.distance <= h.distance)) continue;
                if (brushOnly && (h.collider.GetComponentInParent<GNPC>() || h.collider.GetComponentInParent<VRRig>() ||
                    (h.rigidbody && !h.rigidbody.isKinematic))) continue;
                nearest = h;
            }
            return nearest.collider;
        }

        public float ChargeSteer()
        {
            float length = ChargeSpeed * .15f;
            float Weight(float angle) => Probe(Quaternion.AngleAxis(angle, Vector3.up) * transform.forward, length, true, out var h)
                ? 1 - h.distance / length : 0;
            return Mathf.Atan(.5f * (Weight(-45) - Weight(45))) * Mathf.Rad2Deg;
        }

        void RunCharge()
        {
            if (!Navigating || !Alive(currentTarget)) { StartTask(State.ChargeStop); return; }
            if (Facing(ToEnemy) < .25f)
            {
                if (!m_bDecidedNotToStop && Random.value > .3f)
                {
                    m_iChargeMisses++;
                    StartTask(State.ChargeStop);
                    return;
                }
                m_bDecidedNotToStop = true;
            }
            else m_bDecidedNotToStop = false;
            Face(Quaternion.AngleAxis(ChargeSteer(), Vector3.up) * ToEnemy);
            float step = (state == State.ChargeStart ? 53.01f * HU : ChargeSpeed) * Time.fixedDeltaTime;
            ChargeLookAhead();
            if (Probe(transform.forward, step, false, out var hit))
            {
                Transform victim = hit.collider.GetComponentInParent<GNPC>()?.transform ?? hit.collider.GetComponentInParent<VRRig>()?.transform;
                if (!victim && currentTarget && hit.collider.transform.root == currentTarget.root) victim = currentTarget;
                if (HandleChargeImpact(hit.distance == 0 ? WorldSpaceCenter() : hit.point, victim ?? hit.transform)) return;
            }
            if (ToEnemy.magnitude < 80 * HU + step && EnemyIsRightInFrontOfMe())
            {
                if (HandleChargeImpact(Center(currentTarget), currentTarget)) return;
            }
            Vector3 dest = transform.position + transform.forward * step;
            if (agent.Raycast(dest, out var wall)) { HandleChargeImpact(wall.position, null); return; }
            agent.Move(transform.forward * step);
        }

        bool EnemyIsRightInFrontOfMe() => currentTarget && (Center(currentTarget) - WorldSpaceCenter()).magnitude < 156 * HU &&
            Facing(ToEnemy) > .8f && CanSee(currentTarget);

        public void ChargeLookAhead()
        {
            if (gestureEnd > Time.time) return;
            if (Probe(transform.forward, ChargeSpeed * .75f, true, out _) || (ToEnemy.magnitude < ChargeSpeed * .75f && Facing(ToEnemy) > .8f))
                Gesture(false);
        }

        public bool HandleChargeImpact(Vector3 vecImpact, Transform entity)
        {
            if (IsNetworkReplica) return false;
            ImpactShock(vecImpact, 128 * HU, 350, null);
            if (!entity && EnemyIsRightInFrontOfMe()) entity = currentTarget;
            var npc = entity ? entity.GetComponentInParent<GNPC>() : null;
            if (npc is AntlionGuard) { StartTask(State.ChargeStop); return true; }
            if (npc is Antlion) { npc.TakeDamage(npc.CurrentHealth, Attacker); return false; }
            if (entity && (npc || entity == GlobalGorillaTransform || entity.GetComponentInParent<VRRig>()))
            {
                if (Time.time < m_flNextAttack) return false;
                Gesture(true);
                ChargeDamage(entity);
                m_flNextAttack = Time.time + 2;
                m_iChargeMisses = 0;
                StartTask(State.ChargeStop);
                return true;
            }
            if (entity && entity.TryGetComponent<Rigidbody>(out var rb) && !rb.isKinematic && rb.mass <= 500) return false;
            m_iChargeMisses++;
            if (state == State.ChargeStart) StartTask(State.Hunting);
            else StartTask(State.ChargeCrash, Random.Range(0, 3));
            return true;
        }

        void Shove()
        {
            Transform victim = possessedAim.HasValue ? PossessionAimVictim(possessedAim.Value, ANTLIONGUARD_MELEE1_RANGE)
                : m_hShoveTarget ? m_hShoveTarget : currentTarget;
            m_hShoveTarget = null;
            if (Time.time < m_flNextAttack) return;
            Vector3 delta = victim ? Center(victim) - WorldSpaceCenter() : Vector3.zero;
            bool valid = Alive(victim) && MeleeAttack1Conditions(Facing(delta), delta.magnitude) && CanSee(victim);
            Vector3 path = valid ? delta : transform.forward * ANTLIONGUARD_MELEE1_RANGE;
            float distance = path.magnitude;
            Vector3 end = WorldSpaceCenter() + path;
            int count = Physics.BoxCastNonAlloc(WorldSpaceCenter(), Vector3.one * (16 * HU), path.normalized,
                hits, Quaternion.identity, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance > distance || hit.collider.transform.IsChildOf(transform)) continue;
                distance = hit.distance;
                end = WorldSpaceCenter() + path.normalized * distance;
                if (valid && hit.collider.transform.root == victim.root) continue;
                victim = hit.collider.GetComponentInParent<GNPC>()?.transform ?? hit.collider.GetComponentInParent<VRRig>()?.transform;
                valid = Alive(victim);
            }
            ImpactShock(end, 100 * HU, 250, null);
            if (valid) Hit(victim, false);
        }

        public void ChargeDamage(Transform entity) => Hit(entity, true);

        void Hit(Transform victim, bool charge)
        {
            if (!victim || IsNetworkReplica) return;
            float damage = charge ? Skill(sk_antlionguard_dmg_charge, 20) : Skill(sk_antlionguard_dmg_shove, 10);
            var npc = victim.GetComponentInParent<GNPC>();
            Vector3 impulse = (transform.forward * 400 + Vector3.up * (charge ? 200 : 150)) * HU;
            Publish("guard_shove", Vector3.zero);
            ShoveSound();
            if (npc)
            {
                if (npc == this || npc is AntlionGuard) return;
                npc.TakeDamage(250, DamageType.Slash, npc.WorldSpaceCenter(), -transform.forward, Attacker);
                if (npc.TryGetComponent<Rigidbody>(out var rb) && !rb.isKinematic) rb.AddForce(impulse, ForceMode.VelocityChange);
                return;
            }
            var rig = victim.GetComponentInParent<VRRig>();
            if (rig && !rig.isLocal)
            {
                if (RetroPlayerTargets.DamageRemote(victim, damage, Attacker, this, DamageType.Slash) && m_bInCavern)
                    PhysNetworking.PoisonPlayer(rig, ANTLIONGUARD_POISON_TO, Attacker);
                return;
            }
            if (victim != GlobalGorillaTransform && !rig) return;
            if (PhysNetworking.DamageFromPossession(this, rig, damage, DamageType.Slash)) return;
            GTHealth.Instance.Damage(damage, DamageType.Slash, Attacker);
            // HL2: down to twelve and no further, so you've got a chance before the next pass
            if (m_bInCavern) GTHealth.Instance.PoisonDown(ANTLIONGUARD_POISON_TO, Attacker);
            if (charge) impulse += (Flat((victim.position - WorldSpaceCenter()).normalized) * 250 + Vector3.up * 128) * HU;
            GTHealth.Instance.DoLaunch(impulse);
            GlobalEffects.ScreenEffects.Instance?.FlashScreen(1, new Color32(128, 0, 0, 128));
            if (!charge) Shake(victim.position, 100, 1.5f, 1, 2);
        }

        void MaintainPhysicsTarget()
        {
            if (!m_hPhysicsTarget) return;
            if (!currentTarget || m_hPhysicsTarget.isKinematic ||
                Vector3.Distance(m_hPhysicsTarget.worldCenterOfMass, m_vecPhysicsTargetStartPos) > 360 * HU ||
                (state == State.PhysicsAttack && Time.time > m_flWaitFinished))
                RememberFailedPhysicsTarget();
        }

        void RememberFailedPhysicsTarget()
        {
            if (failed.Count >= 128) failed.Clear();
            if (m_hPhysicsTarget) failed.Add(m_hPhysicsTarget);
            m_hPhysicsTarget = null;
        }

        void UpdatePhysicsTarget()
        {
            m_flPhysicsCheckTime = Time.time + 1;
            if (!Navigating) return;
            bool unreachable = IsUnreachable();
            float radius = (unreachable ? 3000 : m_bPreferPhysicsAttack ? 1200 : 350) * HU;
            m_hPhysicsTarget = FindPhysicsObjectTarget(transform.position, radius, !unreachable && !m_bPreferPhysicsAttack);
            if (!m_hPhysicsTarget && unreachable) m_hPhysicsTarget = FindPhysicsObjectTarget(lastKnown, radius, false);
            if (m_hPhysicsTarget) m_vecPhysicsTargetStartPos = m_hPhysicsTarget.worldCenterOfMass;
        }

        Rigidbody FindPhysicsObjectTarget(Vector3 center, float radius, bool alongLine)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Rigidbody best = null;
            float cost = alongLine ? ToEnemy.sqrMagnitude : radius * radius;
            for (int i = 0; i < count; i++)
            {
                var col = overlaps[i];
                var rb = col.attachedRigidbody;
                if (!rb || rb.isKinematic || rb.mass < 5 || rb.mass > 750 || failed.Contains(rb) ||
                    rb.linearVelocity.magnitude > 16 * HU || rb.GetComponentInParent<GNPC>() ||
                    rb.GetComponentInParent<VRRig>() || rb.GetComponentInParent<GorillaLocomotion.GTPlayer>()) continue;
                if (rb.TryGetComponent<NetworkedObject>(out var owner) && !owner.isMine) continue;
                if (currentSquad != null && currentSquad.SquadMembers.Exists(m =>
                    m.NPC is AntlionGuard ally && ally != this && ally.m_hPhysicsTarget == rb)) continue;
                var pos = rb.worldCenterOfMass;
                var delta = Flat(pos - transform.position);
                float dot = Vector3.Dot(delta.normalized, ToEnemy.normalized);
                if (alongLine && (dot < .707107f || delta.sqrMagnitude > ToEnemy.sqrMagnitude)) continue;
                float score = alongLine ? delta.sqrMagnitude * Mathf.Lerp(4, 1, Mathf.InverseLerp(.707107f, 1, dot))
                    : (pos - center).sqrMagnitude;
                if (score >= cost || !CanStandAtShoveTarget(pos, col.bounds.extents, out var point)) continue;
                if (Physics.Linecast(pos, Center(currentTarget), out var h, groundLayer, QueryTriggerInteraction.Ignore) &&
                    h.rigidbody != rb && h.transform.root != currentTarget.root && !h.rigidbody) continue;
                best = rb;
                standAt = point;
                cost = score;
            }
            return best;
        }

        bool CanStandAtShoveTarget(Vector3 pos, Vector3 extent, out Vector3 point)
        {
            var direction = Flat(lastKnown - pos).normalized;
            float distance = Flat(extent).magnitude + (75.5f + 32) * HU;
            foreach (float angle in standAngles)
            {
                var goal = pos - Quaternion.AngleAxis(angle, Vector3.up) * direction * distance;
                if (NavMesh.SamplePosition(goal, out var hit, 64 * HU, agent.areaMask))
                {
                    point = hit.position;
                    return true;
                }
            }
            point = default;
            return false;
        }

        static readonly float[] standAngles = { 0, 45, -45 };

        Vector3 GetPhysicsShoveDir(Rigidbody prop)
        {
            Vector3 delta = Center(currentTarget) - prop.worldCenterOfMass;
            float speed = Mathf.Lerp(1600, 800, prop.mass / 150) * HU;
            float time = Mathf.Max(.01f, delta.magnitude / speed);
            Vector3 Velocity(float t) => delta / t - Physics.gravity * (.5f * t);
            var mid = prop.worldCenterOfMass + delta * .5f - Physics.gravity * (.125f * time * time);
            if (Physics.Linecast(prop.worldCenterOfMass, mid, groundLayer, QueryTriggerInteraction.Ignore)) return Velocity(time / 1.25f);
            return Velocity(time);
        }

        void ShovePhysicsObject()
        {
            var prop = m_hPhysicsTarget;
            if (!prop || !currentTarget || prop.isKinematic || Vector3.Distance(prop.worldCenterOfMass, WorldSpaceCenter()) > 300 * HU)
            {
                RememberFailedPhysicsTarget();
                return;
            }
            var pos = prop.worldCenterOfMass;
            prop.AddForce(GetPhysicsShoveDir(prop), ForceMode.VelocityChange);
            prop.AddTorque(new Vector3(Random.Range(-180f, 180f), Random.Range(-360f, 360f), 100) * Mathf.Deg2Rad, ForceMode.VelocityChange);
            Dust(pos);
            ShoveSound();
            Publish("guard_shove", Vector3.zero);
            ImpactShock(pos, 150 * HU, 250, prop.transform);
            m_hPhysicsTarget = null;
        }

        public void ImpactShock(Vector3 origin, float radius, float magnitude, Transform ignored)
        {
            if (IsNetworkReplica) return;
            shocked.Clear();
            int count = Physics.OverlapSphereNonAlloc(origin, radius, overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Rigidbody rb = overlaps[i].attachedRigidbody;
                if (!rb || rb.isKinematic || rb.transform == ignored || !shocked.Add(rb) ||
                    rb.transform.IsChildOf(transform) || rb.GetComponentInParent<VRRig>() ||
                    rb.GetComponentInParent<GorillaLocomotion.GTPlayer>()) continue;
                if (rb.TryGetComponent<NetworkedObject>(out var owner) && !owner.isMine) continue;
                var delta = rb.worldCenterOfMass - transform.position;
                if (delta.magnitude > radius) continue;
                float force = Mathf.Max(1, magnitude - delta.magnitude / HU * .4f);
                rb.AddForce(delta.normalized * (force * HU), ForceMode.Impulse);
            }
        }

        static readonly Vector2[] spawnPositions = { new(0, 200), new(0, -200), new(128, 128), new(128, -128),
            new(-128, 128), new(-128, -128), new(200, 0), new(-200, 0) };

        void SummonAntlions()
        {
            foreach (var offset in spawnPositions)
            {
                if (summoned.Count >= 3) break;
                var pos = transform.position + HU * (transform.forward * offset.x + transform.right * offset.y +
                    new Vector3(Random.Range(-64f, 64f), 0, Random.Range(-64f, 64f)));
                if (!NavMesh.SamplePosition(pos, out var hit, 128 * HU, NavMesh.AllAreas) ||
                    Physics.Linecast(WorldSpaceCenter(), hit.position + Vector3.up * (24 * HU), groundLayer, QueryTriggerInteraction.Ignore)) continue;
                var ant = Plugin.Instance.SpawnAntlion(hit.position, transform.rotation, true);
                if (!ant) continue;
                summoned.Add(ant);
                ant.OnDeath += InputSummonedAntlionDied;
                if (currentSquad != null) ant.JoinSquad(currentSquad);
            }
            m_flNextSummonTime = Time.time + (summoned.Count > 2 ? Random.Range(15f, 20f) : Random.Range(10f, 15f));
            m_flPhysicsCheckTime = 0;
            if (g_debug_antlionguard.GetInt() == 2) Log.Chatty("guard's got " + summoned.Count + " mates");
        }

        public void InputSummonedAntlionDied(GNPC ant)
        {
            summoned.Remove(ant);
            ant.OnDeath -= InputSummonedAntlionDied;
        }

        public void InputEnableBark() => m_bBarkEnabled = true;
        public void InputDisableBark() => m_bBarkEnabled = false;
        public void InputEnablePreferPhysicsAttack() => m_bPreferPhysicsAttack = true;
        public void InputDisablePreferPhysicsAttack() => m_bPreferPhysicsAttack = false;
        public void InputSetShoveTarget(Transform target)
        {
            currentTarget = m_hShoveTarget = target;
            m_flLastSeen = Time.time;
        }

        public void InputSetChargeTarget(Transform target, Transform position)
        {
            if (!target || !position) return;
            if (!m_hChargeTarget) m_hOldTarget = currentTarget;
            currentTarget = m_hChargeTarget = target;
            m_hChargeTargetPosition = position;
            lastKnown = target.position;
        }

        public void InputClearChargeTarget()
        {
            currentTarget = m_hOldTarget;
            m_hChargeTarget = m_hChargeTargetPosition = m_hOldTarget = null;
        }

        public void InputUnburrow()
        {
            if (IsDead || !m_bIsBurrowed) return;
            StartTask(State.Unburrow);
        }

        public void SetBurrowed(bool hidden)
        {
            m_bIsBurrowed = hidden;
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>()) renderer.enabled = !hidden;
            if (TryGetComponent<BoxCollider>(out var box)) box.enabled = !hidden;
            if (Navigating) agent.isStopped = hidden;
            MuteLoops();
            foreach (var glow in m_hCaveGlow) if (glow) glow.enabled = !hidden;
        }

        public void InputRagdoll() => ForceKill();

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => !canMove;
        protected internal override float PossessedAttackInterval => .9f;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? 825.24f * HU : WalkSpeed;

        // playable antlion guard, not a thing in ep2. little treat, its midnight, go charge at something zzz
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !canMove || IsDead) return false;
            possessedAim = aim;
            StartTask(State.Melee);
            return true;
        }

        public override string GetCurrentState() => state.ToString();
        public override void HandleForceChangeState(string newState)
        {
            if (IsDead || !Enum.TryParse(newState, true, out State next) || next == state ||
                (uint)next >= (uint)State.Dead) return;
            if (IsNetworkReplica)
            {
                state = next;
                variant = 0;
                PlayActivity();
            }
            else if (next is State.Idle or State.Hunting) StartTask(next);
        }
        protected override void HandleStateChange() { }

        public override void TakeDamage(float damage)
        {
            if (!m_bIsBurrowed) base.TakeDamage(damage);
        }

        public override void TakeDamage(float damage, DamageType type) =>
            TakeDamage(damage, type, WorldSpaceCenter(), -transform.forward);

        public override void TakeDamage(float damage, DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (IsDead || m_bIsBurrowed || damage <= 0) return;
            if (type == DamageType.Bullet) damage = Mathf.Max(1, damage * .25f);
            if (type == DamageType.Crush) damage = Mathf.Min(100, damage);
            float before = currentHealth;
            base.TakeDamage(damage, type, hitPoint, normalHit);
            if (IsNetworkReplica || before <= currentHealth) return;
            OnTakeDamage_Alive(before, type, hitPoint, normalHit);
        }

        void OnTakeDamage_Alive(float before, DamageType type, Vector3 point, Vector3 normal)
        {
            float damage = before - currentHealth;
            bool heavyHit = type == DamageType.Blast && damage > 25 ||
                type == DamageType.Crush && damage >= 20 && before >= maxHealth * .25f;
            if (heavyHit)
            {
                HunterDamage(point, normal);
                Publish("guard_shell", normal, point);
            }
            if (IsDead || Time.time < m_flNextHeavyFlinchTime) return;
            if (!heavyHit && !(type == DamageType.Bullet && !m_bInCavern && CrossedDamagePhase(before, currentHealth, maxHealth))) return;
            m_flNextHeavyFlinchTime = Time.time + 8;
            PainRoar();
            Publish("guard_pain", Vector3.zero);
            if (m_bInCavern) return;
            SetHeavyDamageAnim(point);
        }

        static bool CrossedDamagePhase(float before, float after, float max) =>
            (before >= .95f * max && after < .95f * max && after > .9f * max) ||
            Mathf.CeilToInt(before / (max / 5)) != Mathf.CeilToInt(after / (max / 5));

        void SetHeavyDamageAnim(Vector3 point)
        {
            var local = transform.InverseTransformDirection(point - WorldSpaceCenter());
            StartTask(State.HeavyDamage, local.z >= 0 ? (local.x <= 0 ? 0 : 1) : (local.x <= 0 ? 2 : 3));
        }

        int GetBleedingLevel() => IsDead || !g_antlionguard_hemorrhage.GetBool() || currentHealth > maxHealth * .5f
            ? 0 : currentHealth > maxHealth * .25f ? 1 : 2;

        void SetBleedingLevel(int level)
        {
            if (level == bleedingLevel) return;
            bleedingLevel = level;
            if (BleedParticle)
            {
                if (level > 0) BleedParticle.Play(false);
                else BleedParticle.Stop(false);
            }
            if (mist)
            {
                if (level == 2) mist.Play();
                else mist.Stop();
            }
            if (!IsDead) Publish("guard_bleed", new Vector3(level, 0, 0));
        }

        protected override void OnDie()
        {
            StopLoopingSounds();
            SetBleedingLevel(0);
            StartTask(State.Dead);
            Invoke(nameof(Fallover), 2.832f);
            foreach (var ant in summoned)
                if (ant)
                {
                    ant.OnDeath -= InputSummonedAntlionDied;
                    if (ant is Antlion) ant.StartCoroutine(BurrowAway(ant, Random.Range(.1f, 2f)));
                }
            summoned.Clear();
            DestroyGlows();
        }

        static System.Collections.IEnumerator BurrowAway(GNPC ant, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (ant && !ant.IsDead) ant.HandleForceChangeState("burrowaway");
        }

        void Fallover()
        {
            Emit(impact, Clips("body_medium_break2"), 100, 1, 1, .5f, .6f);
            if (RagdollCounterpart && !ragdolled) CreateRagdoll(Vector3.zero);
        }

        bool ragdolled;

        // both guards share the one ragdoll, it borrows the pose and the materials off whoever just died
        void BecomeRagdoll(GameObject doll)
        {
            ragdolled = true;
            var skin = transform.Find(Model)?.GetComponentInChildren<SkinnedMeshRenderer>();
            var dead = doll.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin || !dead) return;
            dead.sharedMaterials = skin.sharedMaterials;
            doll.AddComponent<Settle>();
            var pose = new Dictionary<string, Transform>();
            foreach (var bone in skin.bones) pose[bone.name] = bone;
            foreach (var bone in dead.bones)
            {
                if (!pose.TryGetValue(bone.name, out var from)) continue;
                bone.localPosition = from.localPosition;
                bone.localRotation = from.localRotation;
            }
            animator.enabled = false;
            foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = false;
        }

        // HL2: CRagdoll::CheckSettleStationaryRagdoll. a tonne of guard on tight little joints never quite stops by itself
        sealed class Settle : MonoBehaviour
        {
            const float RAGDOLL_SLEEP_TOLERANCE = 1 * HU, ragdoll_sleepaftertime = 5;
            Rigidbody[] bodies;
            float[] rotdamping;
            Vector3 m_vecLastOrigin;
            float still;
            bool slept;

            void Awake()
            {
                bodies = GetComponentsInChildren<Rigidbody>();
                rotdamping = System.Array.ConvertAll(bodies, rb => rb.angularDamping);
            }

            // the .phy's own damping, after Ragdoll's had its say
            void Start()
            {
                for (int i = 0; i < bodies.Length; i++) bodies[i].angularDamping = rotdamping[i];
            }

            void FixedUpdate() => Check(Time.fixedDeltaTime);

            void Check(float dt)
            {
                if (bodies.Length == 0 || !bodies[0]) { enabled = false; return; }
                Vector3 delta = bodies[0].position - m_vecLastOrigin;
                m_vecLastOrigin = bodies[0].position;
                bool asleep = true;
                foreach (var rb in bodies) asleep &= !rb || rb.IsSleeping();
                if (asleep) return;
                // something poked him, he gets another five seconds
                if (slept || Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y), Mathf.Abs(delta.z)) > RAGDOLL_SLEEP_TOLERANCE)
                {
                    slept = false;
                    still = 0;
                    return;
                }
                still += dt;
                if (still < ragdoll_sleepaftertime) return;
                slept = true;
                foreach (var rb in bodies)
                {
                    if (!rb || rb.isKinematic) continue;
                    rb.linearVelocity = rb.angularVelocity = Vector3.zero;
                    rb.Sleep();
                }
            }
        }

        bool ShouldWatchEnemy() => state is not (State.Throw or State.HeavyDamage or State.ChargeCrash or State.Dead);

        void UpdateHead()
        {
            bool track = currentTarget && ShouldWatchEnemy() && !isBeingMindControlled;
            Vector3 local = track ? transform.InverseTransformDirection(Center(currentTarget) - EyePosition()) : Vector3.forward;
            float yaw = Mathf.Atan2(-local.x, local.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Atan2(local.y, Flat(local).magnitude) * Mathf.Rad2Deg;
            m_poseHead_Yaw = Mathf.MoveTowards(m_poseHead_Yaw, Mathf.Clamp(yaw, -80, 80), track ? 50 : 10);
            m_poseHead_Pitch = Mathf.MoveTowards(m_poseHead_Pitch, Mathf.Clamp(pitch, -30, 90), track ? 50 : 10);
        }

        protected override void Update()
        {
            base.Update();
            if (IsDead) return;
            bool replica = IsNetworkReplica;
            SetBleedingLevel(GetBleedingLevel());
            var velocity = !replica && Navigating && !isCharging ? agent.velocity :
                (transform.position - previousPosition) / Mathf.Max(.0001f, Time.deltaTime);
            previousPosition = transform.position;
            if (currentTarget && Time.deltaTime > 0)
            {
                var moved = (currentTarget.position - lastEnemyPosition) / Time.deltaTime;
                enemyVelocity = moved.magnitude > 20 ? Vector3.zero : Vector3.Lerp(enemyVelocity, moved, 10 * Time.deltaTime);
                lastEnemyPosition = currentTarget.position;
            }
            if (animator)
            {
                UpdateLocomotion(velocity, replica, Time.deltaTime);
                animator.SetFloat("Pissed", currentTarget ? 1 : 0);
                animator.SetFloat("HurtAmount", bleedingLevel == 2 ? 1 : 0);
                animator.SetFloat("HeadYaw", m_poseHead_Yaw / 80, .08f, Time.deltaTime);
                animator.SetFloat("HeadPitch", m_poseHead_Pitch / (m_poseHead_Pitch < 0 ? 30 : 90), .08f, Time.deltaTime);
                if (gestureEnd > 0 && Time.time >= gestureEnd)
                {
                    animator.CrossFadeInFixedTime("Default", .05f, 2);
                    gestureEnd = 0;
                }
            }
            if (m_bIsBurrowed) return;
            UpdateSounds(Flat(velocity).magnitude < HU);
        }

        string PickGait()
        {
            bool chasing = state is State.Hunting or State.FindChargePosition;
            if (chasing && m_bInCavern && moveSpeed > (gait == "ChargeLoop" ? 90 : 150)) return "ChargeLoop";
            return moveSpeed > (gait == "Run" ? 200 : 240) ? "Run" : "Walk";
        }

        // Walks cover 180 units a second and the run 332.5. The legs play at whatever rate covers the ground the body
        // does. Don't blend a slow walk with idle: Unity syncs the clip lengths and idle is 16 seconds long, so the
        // legs go slow motion while he skates. Replicas get all this from the pose packets.
        void UpdateLocomotion(Vector3 velocity, bool replica, float dt)
        {
            if (replica) return;
            var local = transform.InverseTransformDirection(Flat(velocity)) / HU;
            moveSpeed = local.magnitude;
            if (gait != null && PickGait() is var next && next != gait)
            {
                gait = next;
                animator.CrossFadeInFixedTime(gait, .15f, 0);
            }
            bool moving = moveSpeed > 15;
            float side = moving ? Vector3.Angle(Vector3.forward, local) : 0;
            float stride = gait == "Run" ? Mathf.Lerp((bleedingLevel == 2 ? HurtSpeed : RunSpeed) / HU, 180, side / 45) : 180;
            // the diagonal clips sit in the corners of a square
            local = moving ? local / Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z)) : Vector3.zero;
            animator.SetFloat("MoveX", local.x, .07f, dt);
            animator.SetFloat("MoveZ", local.z, .07f, dt);
            if (gait == "ChargeLoop") animator.speed = Mathf.Clamp(moveSpeed * HU / ChargeSpeed, .25f, 2);
            else if (gait != null) animator.speed = 1.25f * (moving ? Mathf.Clamp(moveSpeed / stride, .3f, 2.5f) : 1);
        }

        sealed class Footsteps
        {
            readonly struct Step
            {
                public readonly float cycle;
                public readonly bool heavy;
                public Step(float cycle, bool heavy) { this.cycle = cycle; this.heavy = heavy; }
            }

            static Step Light(int frame, int last) => new((float)frame / last, false);
            static Step Heavy(int frame, int last) => new((float)frame / last, true);
            static readonly int walk = Animator.StringToHash("Walk"), run = Animator.StringToHash("Run");
            static readonly Dictionary<int, Step[]> events = new()
            {
                [walk] = new[] { Heavy(1,20), Light(10,20), Heavy(12,20), Light(19,20) },
                [run] = new[] { Heavy(4,10), Heavy(5,10), Light(5,10), Light(6,10) },
                [Animator.StringToHash("ChargeStart")] = new[] { Light(23,36), Heavy(35,36), Heavy(35,36), Light(36,36) },
                [Animator.StringToHash("ChargeLoop")] = new[] { Light(0,12), Heavy(2,12), Light(8,12), Heavy(10,12) },
                [Animator.StringToHash("ChargeStop")] = new[] {
                    Light(7,55), Heavy(10,55), Light(10,55), Heavy(12,55), Heavy(21,55), Light(22,55),
                    Heavy(25,55), Heavy(37,55), Light(40,55), Heavy(42,55), Light(48,55)
                },
                [Animator.StringToHash("ChargeCrash1")] = new[] { Heavy(47,98), Heavy(58,98), Light(58,98), Light(71,98), Light(72,98) },
                [Animator.StringToHash("ChargeCrash2")] = new[] { Heavy(26,99), Heavy(64,99), Light(70,99), Light(72,99), Light(82,99) },
                [Animator.StringToHash("ChargeCrash3")] = new[] { Heavy(39,58), Heavy(45,58) },
                [Animator.StringToHash("Shove")] = new[] { Light(10,42) }
            };

            readonly Animator animator;
            readonly Action<bool> play;
            readonly HashSet<AnimationClip> moving = new();
            readonly List<AnimatorClipInfo> clips = new(12);
            AnimatorStateInfo current, incoming;

            public Footsteps(Animator animator, Action<bool> play)
            {
                this.animator = animator;
                this.play = play;
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                    if (clip.name.Contains("_a_walk") || clip.name.EndsWith("_a_uprun1", StringComparison.Ordinal))
                        moving.Add(clip);
            }

            public void Evaluate()
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                bool transition = animator.IsInTransition(0);
                var next = transition ? animator.GetNextAnimatorStateInfo(0) : default;
                if (state.fullPathHash == incoming.fullPathHash &&
                    (!transition || state.fullPathHash != current.fullPathHash))
                    current = incoming;
                Dispatch(current, state, false);
                if (transition) Dispatch(incoming, next, true);
                current = state;
                incoming = next;
            }

            void Dispatch(AnimatorStateInfo previous, AnimatorStateInfo state, bool next)
            {
                int id = state.shortNameHash;
                if (!events.TryGetValue(id, out var steps)) return;
                if (id == walk || id == run)
                {
                    if (next) animator.GetNextAnimatorClipInfo(0, clips);
                    else animator.GetCurrentAnimatorClipInfo(0, clips);
                    bool active = false;
                    foreach (var clip in clips)
                        if (clip.weight > .001f && moving.Contains(clip.clip)) { active = true; break; }
                    if (!active) return;
                }
                float end = state.normalizedTime;
                float start = previous.normalizedTime;
                if (previous.fullPathHash != state.fullPathHash || end < start) start = -1;
                int last = state.loop || id == walk || id == run ? Mathf.FloorToInt(end) : 0;
                for (int loop = Mathf.Max(0, Mathf.FloorToInt(start)); loop <= last; loop++)
                    foreach (var step in steps)
                    {
                        float time = loop + step.cycle;
                        if (time > start && time <= end) play(step.heavy);
                    }
            }
        }

        void Footstep(bool loud)
        {
            if (!body) return;
            // HL2: ep2 also stacks a near_foot layer on top once you're within 80 feet. that's the half that hurt, so it's left out
            var clip = Pick(m_bCavernBreed ? loud ? FarStepHeavy : FarStepLight : loud ? StepHeavy : StepLight);
            if (!clip) return;
            body.pitch = m_bCavernBreed ? Random.Range(.9f, 1) : Random.Range(.7f, loud ? .85f : .8f);
            body.PlayOneShot(clip, Random.Range(.25f, .5f) + (loud ? .25f : 0));
        }

        // soundlevel to falloff, the turrets' maths with the full volume part pulled in a bit. he's big enough already
        static void SetRange(AudioSource channel, float db)
        {
            float radius = CombineTurrets.SoundLevelRadius(db) * HU;
            channel.rolloffMode = AudioRolloffMode.Logarithmic;
            channel.minDistance = radius * .075f;
            channel.maxDistance = radius * 2;
        }

        AudioSource Channel(float db)
        {
            var channel = gameObject.AddEmitter();
            channel.playOnAwake = false;
            channel.spatialBlend = 1;
            channel.dopplerLevel = 0;
            channel.outputAudioMixerGroup = body.outputAudioMixerGroup;
            SetRange(channel, db);
            return channel;
        }

        // one sound per channel like Source, the new one cuts the old one off
        static void Emit(AudioSource channel, AudioClip[] clips, float db, float volumeMin, float volumeMax, float pitchMin, float pitchMax)
        {
            var clip = Pick(clips);
            if (!channel || !clip) return;
            SetRange(channel, db);
            channel.Stop();
            channel.clip = clip;
            channel.volume = Random.Range(volumeMin, volumeMax);
            channel.pitch = Random.Range(pitchMin, pitchMax);
            channel.Play();
        }

        // CSoundEnvelopeController: a silent loop that gets its volume pushed around. x-y volume, z-w seconds, -1 holds
        sealed class Envelope
        {
            readonly AudioSource source;
            readonly Queue<Vector2> points = new();
            float target, rate;
            public float Volume => source.volume;
            public bool Mute { set => source.mute = value; }

            public Envelope(AudioSource source) => this.source = source;

            public void Start(AudioClip clip)
            {
                source.clip = clip;
                source.loop = true;
                source.volume = target = 0;
                if (clip) source.Play();
            }

            public float Play(Vector4[] envelope)
            {
                points.Clear();
                float total = 0;
                foreach (var point in envelope)
                {
                    float time = Random.Range(point.z, point.w);
                    points.Enqueue(new Vector2(point.x < 0 ? -1 : Random.Range(point.x, point.y), time));
                    total += time;
                }
                Next();
                return total;
            }

            float left;
            void Next()
            {
                var point = points.Dequeue();
                target = point.x < 0 ? source.volume : point.x;
                left = Mathf.Max(.01f, point.y);
                rate = Mathf.Abs(target - source.volume) / left;
            }

            public void Fade(float volume, float seconds)
            {
                points.Clear();
                target = volume;
                left = Mathf.Max(.01f, seconds);
                rate = Mathf.Abs(target - source.volume) / left;
            }

            public void Update(float dt)
            {
                source.volume = Mathf.MoveTowards(source.volume, target, rate * dt);
                left -= dt;
                if (left <= 0 && points.Count > 0) Next();
            }

            public void ShiftPitch(float pitch, float step) => source.pitch = Mathf.MoveTowards(source.pitch, pitch, step);
            public void Stop() => source.Stop();
        }

        static readonly Vector4[] envAntlionGuardFastGrowl = { new(1, 1, .2f, .4f), new(.1f, .1f, .8f, 1), new(0, 0, .4f, .8f) };
        static readonly Vector4[] envAntlionGuardBark1 = { new(1, 1, .1f, .2f), new(0, 0, .4f, .6f) };
        static readonly Vector4[] envAntlionGuardBark2 = { new(1, 1, .1f, .2f), new(.2f, .3f, .1f, .2f), new(0, 0, .4f, .6f) };
        static readonly Vector4[] envAntlionGuardPain1 = { new(1, 1, .1f, .2f), new(-1, -1, .5f, .8f), new(.1f, .2f, .1f, .2f), new(0, 0, .5f, .75f) };
        static readonly Vector4[] envAntlionGuardSqueeze = { new(1, 1, .1f, .2f), new(0, 0, 1, 1.5f) };

        void StartSounds()
        {
            m_pGrowlHighSound.Start(GSounds.Get("alg_growl_high"));
            m_pConfusedSound.Start(GSounds.Get("alg_confused1"));
            m_pBreathSound.Start(GSounds.Get("alg_growl_high"));
            m_pGrowlIdleSound.Start(GSounds.Get("alg_growl_idle"));
            MuteLoops();
        }

        void MuteLoops()
        {
            if (m_pGrowlHighSound == null) return;
            m_pGrowlHighSound.Mute = m_pConfusedSound.Mute = m_pBreathSound.Mute = m_pGrowlIdleSound.Mute = m_bIsBurrowed;
        }

        void HoldBreath(float duration)
        {
            m_pBreathSound.Fade(0, .1f);
            m_pGrowlIdleSound.Fade(0, .1f);
            m_flBreathTime = Time.time + duration - .2f;
        }

        void SayAnger() => Emit(voice, Anger, 100, .85f, 1, .95f, 1.05f);

        void VoiceGrowl()
        {
            if (m_pGrowlHighSound == null) return;
            if (Random.Range(0, 11) < 6)
            {
                HoldBreath(m_pGrowlHighSound.Play(envAntlionGuardFastGrowl));
                SayAnger();
                return;
            }
            // HL2: fires Anger straight after on the same channel, so one of the two always loses
            m_pGrowlHighSound.Fade(0, .5f);
            HoldBreath(1);
            Emit(voice, FrustratedRoar, 100, 1, 1, .9f, 1.1f);
        }

        void VoiceBark()
        {
            if (m_pGrowlHighSound == null) return;
            HoldBreath(m_pGrowlHighSound.Play(envAntlionGuardBark1));
            m_pConfusedSound.Play(envAntlionGuardBark2);
        }

        void VoiceRoar()
        {
            if (m_pGrowlHighSound == null) return;
            HoldBreath(m_pGrowlHighSound.Play(envAntlionGuardFastGrowl));
            Emit(voice, Anger, 100, 1, 1, .95f, 1.05f);
        }

        void VoicePain()
        {
            if (m_pGrowlHighSound == null) return;
            HoldBreath(m_pConfusedSound.Play(envAntlionGuardPain1));
            m_pGrowlHighSound.Play(envAntlionGuardBark2);
        }

        void VoiceSqueeze()
        {
            if (m_pGrowlHighSound == null) return;
            float duration = m_pGrowlHighSound.Play(envAntlionGuardSqueeze);
            m_pGrowlIdleSound.Fade(0, .1f);
            breathFade = Random.Range(2f, 4f);
            breathPitch = Random.Range(.6f, .8f);
            m_pBreathSound.Fade(.6f, breathFade);
            m_flBreathTime = Time.time + duration * .5f;
            SayAnger();
        }

        void PainRoar() => Emit(voice, Pain_Roar, 100, 1, 1, .9f, 1.1f);

        void UpdateSounds(bool stopped)
        {
            if (m_bStopped != stopped)
            {
                m_bStopped = stopped;
                breathFade = Random.Range(2f, stopped ? 8f : 4f);
                breathPitch = stopped ? Random.Range(.4f, .6f) : Random.Range(1.4f, 1.6f);
                idlePitch = stopped ? Random.Range(1.2f, 1.4f) : Random.Range(.9f, 1.1f);
                m_pBreathSound.Fade(stopped ? 0 : .6f, breathFade);
                m_pGrowlIdleSound.Fade(0, stopped ? breathFade : 1);
                m_flBreathTime = Time.time + breathFade * .25f;
            }
            if (stopped && Time.time >= m_flBreathTime)
            {
                idlePitch = Random.Range(.8f, 1.2f);
                m_pGrowlIdleSound.Fade(Random.Range(.2f, .3f), Random.Range(.5f, 1f));
                m_flBreathTime = Time.time + Random.Range(1f, 8f);
            }
            float dt = Time.deltaTime;
            m_pGrowlHighSound.Update(dt);
            m_pConfusedSound.Update(dt);
            m_pBreathSound.Update(dt);
            m_pGrowlIdleSound.Update(dt);
            m_pBreathSound.ShiftPitch(breathPitch, dt / breathFade);
            m_pGrowlIdleSound.ShiftPitch(idlePitch, dt);
        }

        void StopLoopingSounds()
        {
            if (m_pGrowlHighSound == null) return;
            m_pGrowlHighSound.Stop();
            m_pConfusedSound.Stop();
            m_pBreathSound.Stop();
            m_pGrowlIdleSound.Stop();
        }

        void ShoveSound() => Emit(impact, Clips("alg_shove1"), 90, 1, 1, .9f, 1);

        // attach_glow1 and attach_glow2, straight out of the ep2 model
        void CreateGlows()
        {
            glowMaterial = AntlionGrub.MakeGlowMaterial();
            if (!glowMaterial) { Log.Chatty("guardian's glow sprite is missing, he'll have to find you in the dark"); return; }
            glowMaterial.SetColor("_BaseColor", new Color(156f / 255, 169f / 255, 121f / 255, 164f / 255));
            Transform spine = transform.Find(Spine.TrimEnd('/')), pelvis = spine ? spine.parent.Find("Antlion_Guard.pelvis") : null;
            m_hCaveGlow[0] = CreateGlow(spine, new Vector3(-11.456f, -21.381f, 0));
            m_hCaveGlow[1] = CreateGlow(pelvis, new Vector3(7.581f, -5.943f, -.365f));
        }

        // the armature is imported at 100x, so a bone's local units are hundredths
        MeshRenderer CreateGlow(Transform bone, Vector3 units)
        {
            if (!bone) return null;
            var anchor = new GameObject("attach_glow").transform;
            anchor.SetParent(bone, false);
            anchor.localPosition = units * (HU / 100);
            var glow = Controller.CreateSprite("grubflare1", glowMaterial, anchor.position, 128 * HU);
            if (!glow) return null;
            glow.transform.SetParent(anchor, true);
            glow.enabled = !m_bIsBurrowed;
            return glow;
        }

        // HL2: glow sprites skip the depth test and fade by a 16 unit visibility probe. pulling it out of the shell does the same job
        static void PlaceGlow(Transform glow)
        {
            var camera = Camera.main;
            if (!camera) return;
            Vector3 anchor = glow.parent.position, toCamera = camera.transform.position - anchor;
            glow.position = anchor + Vector3.ClampMagnitude(toCamera, Mathf.Min(24 * HU, toCamera.magnitude * .5f));
            Controller.OrientSprite(glow);
        }

        void DestroyGlows()
        {
            for (int i = 0; i < m_hCaveGlow.Length; i++)
                if (m_hCaveGlow[i]) Destroy(m_hCaveGlow[i].transform.parent.gameObject);
        }

        protected override void OnDestroy()
        {
            if (glowMaterial) Destroy(glowMaterial);
            base.OnDestroy();
        }

        void Gesture(bool hit)
        {
            if (animator) animator.CrossFadeInFixedTime(hit ? "ChargeHit" : "Anticipate", .05f, 2, 0);
            gestureEnd = Time.time + (hit ? 1 : 1.3f);
            Publish("guard_gesture", new Vector3(hit ? 1 : 0, 0, 0));
        }

        static void Shake(Vector3 at, float amplitude, float frequency, float duration, float radiusHU) =>
            GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(at, amplitude, frequency, duration, radiusHU * HU, false);

        void ImpactSound()
        {
            ShoveSound();
            Shake(transform.position, 32, 4, 1, 512);
        }

        void HunterDamage(Vector3 point, Vector3 normal)
        {
            Shake(transform.position, 32, 8, .5f, 512);
            Emit(impact, ShellCrack, 100, 1, 1, .9f, 1.1f);
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.HunterDamage(point, normal.normalized);
        }

        void Dust(Vector3 point)
        {
            Vector3 direction = Random.onUnitSphere;
            if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Dust(point, direction, 64, 32);
            Publish("guard_dust", direction, point);
        }

        void Publish(string effect, Vector3 data, Vector3? point = null)
        {
            if (!IsNetworkReplica) PhysNetworking.PublishNpcEffect(this, effect, point ?? transform.position, data);
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (!IsNetworkReplica || IsDead) return;
            switch (effect)
            {
                case "guard_task" when direction.x >= 0 && direction.x < (int)State.Dead:
                    state = (State)(int)direction.x;
                    variant = Mathf.Clamp((int)direction.y, 0, 3);
                    PlayActivity();
                    break;
                case "guard_bleed": SetBleedingLevel(Mathf.Clamp((int)direction.x, 0, 2)); break;
                case "guard_gesture": Gesture(direction.x > 0); break;
                case "guard_shove": ShoveSound(); break;
                case "guard_pain": PainRoar(); break;
                case "guard_shell": HunterDamage(point, direction); break;
                case "guard_dust":
                    if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.Dust(point, direction.normalized, 64, 32);
                    break;
            }
        }
    }
}
