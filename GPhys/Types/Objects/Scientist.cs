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
using GPhys.Types.Achievements;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;
using System.Collections;
using System.Linq;

namespace GPhys.Types.Objects
{
    public sealed class Scientist : GNPC, IAllyTalker
    {
        // lowk dr kleiner is hot asf
        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("donuteater"),                                     // Do you know who ate all the donuts?
            GSounds.Get("weartie"),                                        // Why do we all have to wear these ridiculous ties?
            GSounds.Get("purereadings"),                                   // Wouldn't it be fantastic if we could get pure readings?
            GSounds.Get("noidea"),                                         // You have no idea what is going on, do you?
            GSounds.Get("nogrant"),                                        // Well, there goes our grant money.
            GSounds.Get("newsample"),                                      // Any idea what this new sample is?
            GSounds.Get("neverseen"),                                      // Facinating. I've never seen anything like it.
            GSounds.Get("hungryyet"),                                      // Is anyone else getting hungry?
            GSounds.Get("howinteresting"),                                 // How interesting, just look at that!
            GSounds.Get("fascinating"),                                    // Don't you find this fascinating?
        };
        private static AudioClip[] _PanicSoundsClips;
        internal static AudioClip[] PanicSounds => _PanicSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("scream01"),
            GSounds.Get("scream02"),
            GSounds.Get("scream03"),
            GSounds.Get("scream04"),
            GSounds.Get("scream05"),
            GSounds.Get("scream06"),
            GSounds.Get("scream07"),
            GSounds.Get("scream08"),
            GSounds.Get("scream09"),
            GSounds.Get("scream10"),
            GSounds.Get("scream11"),
            GSounds.Get("scream12"),
            GSounds.Get("scream13"),
            GSounds.Get("scream14"),
            GSounds.Get("scream15"),
            GSounds.Get("scream16"),
            GSounds.Get("scream17"),
            GSounds.Get("scream18"),
            GSounds.Get("scream19"),
            GSounds.Get("scream20"),
            GSounds.Get("scream21"),
            GSounds.Get("scream22"),
            GSounds.Get("scream23"),
            GSounds.Get("scream24"),
            GSounds.Get("scream25"),
        };
        private static AudioClip[] _PainSoundsClips;
        internal static AudioClip[] PainSounds => _PainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("pain1s"),
            GSounds.Get("pain2s"),
            GSounds.Get("pain3s"),
            GSounds.Get("pain4s"),
            GSounds.Get("pain5s"),
            GSounds.Get("pain6s"),
            GSounds.Get("pain7s"),
            GSounds.Get("pain8s"),
            GSounds.Get("pain9s"),
            GSounds.Get("pain10s"),
        };
        private static AudioClip[] _HealSoundsClips;
        internal static AudioClip[] HealSounds => _HealSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("heal1"),
            GSounds.Get("heal2"),
            GSounds.Get("heal3"),
            GSounds.Get("heal4"),
            GSounds.Get("heal5"),
        };
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("die1"),
            GSounds.Get("die2"),
            GSounds.Get("die3"),
            GSounds.Get("die4"),
        };
        private static AudioClip[] _FollowSoundsClips;
        internal static AudioClip[] FollowSounds => _FollowSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("yesletsgo"),                                      // "Yes, let's go!" shut the fuck up.
        };
        private static AudioClip[] _StaySoundsClips;
        internal static AudioClip[] StaySounds => _StaySoundsClips ??= new AudioClip[]
        {
            GSounds.Get("stop1"),
            GSounds.Get("stop2"),
            GSounds.Get("stop3"),
            GSounds.Get("stop4"),
            GSounds.Get("stop5"),
        };

        public enum CorpsePose { Back, Stomach, Sitting, Hanging, Table1, Table2, Table3 }
        private enum Schedule { Idle, Follow, FollowScared, Startle, Fear, Flee, Hide, Arm, Inject, Disarm, Flinch, GoTo, MoveAway, Seated, Corpse, Dead }

        private const float WalkSpeed = 1.5f;
        private const float RunSpeed = 3.2f;
        private const float FollowDistance = 2.2f;
        private const float HealApproach = 1.05f;
        private const float HealReach = 1.35f;
        private const float ForgetThreatAfter = 15f;
        private const float SightRange = 11f;
        private const float UseRange = 4f;
        private static int useFrame = -1;
        private static bool useHeld;

        public AudioClip[] idleSounds, painSounds, deathSounds, healSounds, panicSounds, staySounds, followSounds;
        public bool Seated { get; set; }
        public CorpsePose? InitialCorpse { get; set; }
        internal int? AuthoredHead { get; set; }
        public override string NpcClass => "Friendly";

        private readonly Dictionary<string, float> lengths = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly HashSet<ScentManager.Scent> reactedDangers = new HashSet<ScentManager.Scent>();
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private Animator animator;
        private NavMeshAgent agent;
        private NavMeshPath path;
        private Transform head, threat;
        private Schedule schedule;
        private string sequence;
        private Vector3 modelOrigin, destination, threatPosition, order;
        private float until, fearUntil, nextSight, nextBind, nextPath, turnUntil, nextHeal, nextStartle;
        private float groundOffset, groundVelocity, nextUse;
        private bool moving, running, holding, hasOrder, injured, provoked;
        private bool OnMesh => agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh;
        private bool Healing => schedule is Schedule.Arm or Schedule.Inject or Schedule.Disarm;
        private NavMeshQueryFilter Filter => new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

        protected override void InitializeGNPC()
        {
            maxHealth = InitialCorpse.HasValue ? 8f : 20f;
            isDangerous = false;
            path = new NavMeshPath();
            agent = GetComponent<NavMeshAgent>();
            if (agent == null) agent = gameObject.AddComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                modelOrigin = animator.transform.localPosition;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.gameObject.AddComponent<ScientistAnimationEvents>().Owner = this;
                if (animator.runtimeAnimatorController != null)
                    foreach (var clip in animator.runtimeAnimatorController.animationClips)
                        lengths[ClipName(clip.name)] = clip.length;
            }
            InitializeAppearanceAndVoice();
            RagdollCounterpart = Plugin.Instance.ScientistCounterpart;
            CustomRagdollManag += MatchRagdoll;
            if (InitialCorpse is CorpsePose corpse)
            {
                agent.enabled = false;
                Begin(Schedule.Corpse, CorpseClip(corpse));
            }
            else if (Seated)
            {
                agent.enabled = false;
                Begin(Schedule.Seated, "sitidle");
            }
            else
            {
                BindAgent();
                Begin(Schedule.Idle, "idle1");
            }
            base.InitializeGNPC();
        }

        private void BindAgent()
        {
            agent.enabled = true;
            agent.updateRotation = false;
            agent.speed = WalkSpeed;
            agent.acceleration = 12f;
            agent.radius = .16f;
            agent.height = 1.32f;
            if (!OnMesh && NavMesh.SamplePosition(transform.position, out var hit, 1.5f, Filter))
                agent.Warp(hit.position);
            if (OnMesh && !moving) agent.isStopped = true;
        }

        public override Vector3 EyePosition() => head != null ? head.position + transform.forward * .045f :
            transform.position + Vector3.up * 1.15f;

        public override bool CanSee(Transform target)
        {
            if (target == null) return false;
            Vector3 point = target.TryGetComponent<GNPC>(out var npc) ? npc.EyePosition() : target.position;
            return ClearLine(EyePosition(), point, target);
        }

        private bool ClearLine(Vector3 from, Vector3 to, Transform target = null)
        {
            Vector3 delta = to - from;
            float range = delta.magnitude;
            if (range < .01f) return true;
            foreach (var hit in Physics.RaycastAll(from, delta / range, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || target != null &&
                    (hit.transform.IsChildOf(target) || hit.transform.IsChildOf(target.root))) continue;
                return false;
            }
            return true;
        }

        public override Transform Look()
        {
            float closest = SightRange * SightRange;
            Transform result = null;
            foreach (var npc in GNPC.TargetableNPCs)
            {
                if (npc == null || npc == this || npc.IsDead || !npc.IsDangerous ||
                    npc.NpcClass == NpcClass || currentSquad != null && npc.currentSquad == currentSquad) continue;
                Vector3 direction = npc.transform.position - transform.position;
                if (direction.sqrMagnitude >= closest || direction.sqrMagnitude > 9f &&
                    Vector3.Dot(transform.forward, Flat(direction).normalized) < -.35f || !CanSee(npc.transform)) continue;
                closest = direction.sqrMagnitude;
                result = npc.transform;
            }
            return result;
        }

        private Transform Leader
        {
            get
            {
                var suit = HEVSuit.Instance;
                var leader = currentSquad?.Leader;
                if (leader == null || suit == null || currentSquad != suit.currentSquad || leader.Player != suit) return null;
                if (GTHealth.Instance == null || GTHealth.Instance.currentHealth <= 0f) return null;
                return leader.Transform;
            }
        }

        public override void HandleFindSquad()
        {
            var suit = HEVSuit.Instance;
            var player = GlobalGorillaTransform;
            if (IsDead || Seated || InitialCorpse.HasValue || provoked || suit == null || player == null) return;
            var squad = suit.currentSquad;
            if (squad == null || squad.Leader == null)
                suit.currentSquad = squad = Squad.CreateSquad(Squad.SquadType.HostedByPlayer, new Squad.Member(player, suit));
            if (squad.Leader.Player != suit) return;
            squad.Leader.Transform = player;
            if (currentSquad != squad)
            {
                LeaveSquad();
                JoinSquad(squad);
            }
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
            if (IsDead || Seated || InitialCorpse.HasValue) return;
            switch (action)
            {
                case "follow":
                    if (Time.time < nextUse) return;
                    nextUse = Time.time + .28f;
                    if (provoked || schedule is Schedule.Flee or Schedule.Fear && Leader == null)
                    {
                        Speak(fearSounds, lookAt: GlobalGorillaTransform);
                        return;
                    }
                    if (Leader != null && !holding && !hasOrder)
                    {
                        LeaveSquad();
                        if (!Healing) Begin(Schedule.Idle, "idle1");
                        Speak(staySounds, lookAt: GlobalGorillaTransform);
                    }
                    else
                    {
                        HandleFindSquad();
                        if (Leader == null) return;
                        holding = hasOrder = false;
                        if (!Healing) Begin(Schedule.Follow, "idle1");
                        Speak(followSounds, lookAt: GlobalGorillaTransform);
                    }
                    break;
                case "stay":
                    if (Leader == null) return;
                    holding = true;
                    hasOrder = false;
                    if (!Healing) Begin(Schedule.Idle, "idle1");
                    Speak(staySounds, lookAt: GlobalGorillaTransform);
                    break;
                case "goto":
                    if (Leader == null || param == null || param.Length < 3 ||
                        !float.TryParse(param[0], out float x) || !float.TryParse(param[1], out float y) ||
                        !float.TryParse(param[2], out float z)) return;
                    order = new Vector3(x, y, z);
                    if (float.IsNaN(order.sqrMagnitude) || float.IsInfinity(order.sqrMagnitude)) return;
                    holding = hasOrder = true;
                    nextPath = 0f;
                    break;
            }
        }

        protected override void Think()
        {
            SetNextThink(.12f);
            if (IsDead || schedule == Schedule.Corpse) return;
            float now = Time.time;
            if (Seated)
            {
                if (now >= until) Play("sitidle");
                IdleTalk(now, GlobalGorillaTransform);
                return;
            }
            if (!OnMesh && now >= nextBind)
            {
                nextBind = now + 1f;
                BindAgent();
            }
            Transform leader = Leader;
            if (currentSquad != null && leader == null) LeaveSquad();
            if (Healing)
            {
                if (now < until) return;
                if (schedule == Schedule.Arm && CanHeal(leader, HealReach))
                    Begin(Schedule.Inject, "give_shot", true);
                else if (schedule != Schedule.Disarm)
                    Begin(Schedule.Disarm, "return_needle", true);
                else
                    Begin(leader != null && !holding ? Schedule.Follow : Schedule.Idle, "idle1");
                return;
            }
            FindThreat(now);
            reactedDangers.RemoveWhere(scent => scent == null || scent.Duration <= 0f);
            if (FindSound(ScentManager.Scents.SmellDanger, out var danger))
            {
                reactedDangers.Add(danger);
                threatPosition = danger.transform.position;
                fearUntil = Mathf.Max(fearUntil, now + 3f);
                Speak(panicSounds);
                Escape(threatPosition, now);
                return;
            }
            if (injured)
            {
                injured = false;
                Begin(Schedule.Flinch, "flinch", true);
                return;
            }
            if (now < until && schedule is not Schedule.Flee and not Schedule.GoTo and not Schedule.MoveAway) return;
            if (schedule is Schedule.Flee or Schedule.MoveAway)
            {
                if (EnRoute && now < until) return;
                if (schedule == Schedule.Flee)
                {
                    Begin(Schedule.Hide, "crouch", true);
                    return;
                }
                Begin(Schedule.Idle, "idle1");
            }
            bool afraid = now < fearUntil;
            if (schedule == Schedule.Hide && afraid)
            {
                Play("crouch_idle");
                if (threat != null && (threat.position - transform.position).sqrMagnitude < 12.25f &&
                    now >= nextPath && CanSee(threat))
                    Escape(threat.position, now);
                return;
            }
            if (afraid && (leader == null || holding))
            {
                Escape(threatPosition, now);
                return;
            }
            if (!afraid && !hasOrder && TryStartle(now)) return;
            if (hasOrder && leader != null)
            {
                if (schedule == Schedule.GoTo)
                {
                    if (EnRoute && now < until) return;
                    hasOrder = false;
                    Begin(Schedule.Idle, "idle1");
                }
                else if (MoveTo(Schedule.GoTo, order, RunSpeed, .25f))
                    until = now + 12f;
                else
                {
                    hasOrder = false;
                    Begin(Schedule.Idle, "idle1");
                }
                return;
            }
            if (TryMoveAside(leader != null ? leader : GlobalGorillaTransform, now)) return;
            if (leader != null && !holding)
            {
                FollowLeader(leader, afraid, now);
                return;
            }
            if (schedule != Schedule.Idle) Begin(Schedule.Idle, "idle1");
            IdleTalk(now, GlobalGorillaTransform);
        }

        private void FindThreat(float now)
        {
            if (now < nextSight) return;
            nextSight = now + .28f;
            Transform seen = Look();
            if (seen == null)
            {
                if (threat == null || threat.TryGetComponent<GNPC>(out var previous) && previous.IsDead)
                {
                    if (fearUntil - now > 3f) fearUntil = now + 3f;
                    threat = null;
                }
                return;
            }
            threatPosition = seen.position;
            fearUntil = now + ForgetThreatAfter;
            if (seen == threat) return;
            threat = seen;
            if (schedule is Schedule.Flee or Schedule.Flinch) return;
            Speak(fearSounds, lookAt: seen);
            Begin(Schedule.Fear, "fear1", true);
        }

        private bool FindSound(ScentManager.Scents kind, out ScentManager.Scent sound)
        {
            sound = null;
            float closest = 36f;
            foreach (var scent in ScentManager.cachedScents)
            {
                if (scent == null || scent.ScentKind != kind || scent.Duration <= 0f || reactedDangers.Contains(scent)) continue;
                float distance = (transform.position - scent.transform.position).sqrMagnitude;
                if (distance > closest) continue;
                closest = distance;
                sound = scent;
            }
            return sound != null;
        }

        private bool TryStartle(float now)
        {
            if (now < nextStartle) return false;
            if (!FindSound(ScentManager.Scents.Gunfire, out var sound)) return false;
            nextStartle = now + 3f;
            threatPosition = sound.transform.position;
            if (Random.value < .3f) Speak(panicSounds);
            Begin(Schedule.Startle, "startle", true);
            return true;
        }

        private void Escape(Vector3 danger, float now)
        {
            nextPath = now + 1f;
            if (FindCover(danger, out var cover) && MoveTo(Schedule.Flee, cover, RunSpeed, .2f))
                until = now + 5f;
            else
                Begin(Schedule.Hide, "cowering_in_corner", true);
        }

        private bool FindCover(Vector3 danger, out Vector3 cover)
        {
            cover = default;
            if (!OnMesh) return false;
            Vector3 origin = transform.position;
            Vector3 away = Flat(origin - danger).normalized;
            if (away.sqrMagnitude < .01f) away = -transform.forward;
            float best = float.NegativeInfinity;
            for (int i = 0; i < 14; i++)
            {
                float angle = (i % 7 - 3) * 27f;
                Vector3 sample = origin + Quaternion.AngleAxis(angle, Vector3.up) * away * (i < 7 ? 4f : 7f);
                if (!TryPath(sample, out var goal)) continue;
                float distance = Flat(goal - danger).magnitude;
                if (distance <= Flat(origin - danger).magnitude + 1f) continue;
                bool concealed = !ClearLine(goal + Vector3.up * .85f, danger + Vector3.up * .8f, threat);
                float score = distance + (concealed ? 12f : 0f);
                if (score <= best) continue;
                best = score;
                cover = goal;
            }
            return best > float.NegativeInfinity;
        }

        private void FollowLeader(Transform leader, bool scared, float now)
        {
            float distance = Flat(leader.position - transform.position).magnitude;
            bool heal = !scared && CanHeal(leader);
            if (heal && CanHeal(leader, HealApproach))
            {
                Speak(healSounds, lookAt: leader);
                Begin(Schedule.Arm, "pull_needle", true);
                return;
            }
            float stop = heal ? .65f : FollowDistance;
            var next = scared ? Schedule.FollowScared : Schedule.Follow;
            if (distance <= stop + (moving && schedule == next ? .06f : .35f))
            {
                if (moving || schedule != next) Begin(next, scared ? "crouch_idle" : "idle1");
                IdleTalk(now, leader);
                return;
            }
            if (now < nextPath) return;
            nextPath = now + .25f;
            bool run = distance > (running ? 4.1f : 5.8f);
            if (!MoveTo(next, leader.position, run ? RunSpeed : WalkSpeed, stop) && !EnRoute)
                Begin(next, scared ? "crouch_idle" : "idle1");
        }

        protected internal override float PossessedAttackInterval => 1.1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || InitialCorpse.HasValue || Seated || possessedHealing || Time.time < nextHeal) return true;
            var patient = PossessionAimTarget(aim, HealReach);
            if (!patient || patient.IsDead || patient.CurrentHealth >= patient.maxHealth) return true;
            possessedPatient = patient;
            possessedHealing = true;
            Begin(Schedule.Arm, "pull_needle", true);
            return true;
        }

        private bool CanHeal(Transform leader, float range = float.PositiveInfinity)
        {
            var health = GTHealth.Instance;
            return leader != null && health != null && health.currentHealth > 0f && Time.time >= nextHeal &&
                health.GetHealthPercentage(0, 1) <= .5f && Flat(leader.position - transform.position).sqrMagnitude <= range * range &&
                (float.IsPositiveInfinity(range) || Mathf.Abs(leader.position.y - EyePosition().y) < 1.1f && CanSee(leader));
        }

        private bool TryMoveAside(Transform player, float now)
        {
            if (player == null || !OnMesh || moving || now < nextPath ||
                Mathf.Abs(player.position.y - EyePosition().y) > .65f || Flat(player.position - transform.position).sqrMagnitude > .32f) return false;
            Vector3 sideways = Flat(player.right).normalized;
            if (!MoveTo(Schedule.MoveAway, transform.position + sideways * .9f, WalkSpeed, .1f) &&
                !MoveTo(Schedule.MoveAway, transform.position - sideways * .9f, WalkSpeed, .1f)) return false;
            until = now + 1.2f;
            nextPath = now + 1.4f;
            return true;
        }

        private bool TryPath(Vector3 point, out Vector3 goal)
        {
            goal = default;
            if (!OnMesh || !NavMesh.SamplePosition(point, out var hit, 1.8f, Filter)) return false;
            goal = hit.position;
            return Flat(goal - transform.position).sqrMagnitude > .08f && agent.CalculatePath(goal, path) &&
                path.status == NavMeshPathStatus.PathComplete;
        }

        private bool MoveTo(Schedule next, Vector3 point, float speed, float stop)
        {
            if (!TryPath(point, out var goal)) return false;
            if (!moving || !agent.hasPath || (destination - goal).sqrMagnitude > .12f)
            {
                if (!agent.SetPath(path)) return false;
                destination = goal;
            }
            agent.isStopped = false;
            agent.stoppingDistance = stop;
            agent.speed = speed;
            schedule = next;
            moving = true;
            running = speed > WalkSpeed;
            return true;
        }

        private bool EnRoute => moving && OnMesh && (agent.pathPending ||
            agent.hasPath && agent.remainingDistance > agent.stoppingDistance + .1f);

        protected override void HandleStateChange()
        {
            moving = running = false;
            turnUntil = 0f;
            if (!OnMesh) return;
            agent.isStopped = true;
            agent.ResetPath();
        }

        private void Begin(Schedule next, string clip, bool timed = false)
        {
            schedule = next;
            HandleStateChange();
            if (!Healing) SetNeedle(false);
            until = Time.time + (timed ? (lengths.TryGetValue(clip, out float length) ? length : .7f) : 0f);
            Play(clip, true);
        }

        private void Play(string clip, bool restart = false)
        {
            if (!restart && sequence == clip) return;
            if (animator == null || animator.runtimeAnimatorController == null) return;
            int state = Animator.StringToHash("Base Layer." + clip);
            if (!animator.HasState(0, state)) return;
            sequence = clip;
            animator.CrossFadeInFixedTime(state, .07f, 0, 0f);
        }

        protected override void Update()
        {
            talk?.RestoreAnimatedJaw();
            RestoreHeadPose();
            base.Update();
            if (possessedHealing && (!isBeingMindControlled || IsDead))
            {
                possessedHealing = false;
                possessedPatient = null;
                SetNeedle(false);
                if (!IsDead) Begin(Schedule.Idle, "idle1");
            }
            else if (possessedHealing && Time.time >= until)
            {
                if (schedule == Schedule.Arm && PossessedPatientInReach())
                    Begin(Schedule.Inject, "give_shot", true);
                else if (schedule != Schedule.Disarm)
                    Begin(Schedule.Disarm, "return_needle", true);
                else
                {
                    possessedHealing = false;
                    possessedPatient = null;
                    Begin(Schedule.Idle, "idle1");
                }
            }
            if (canThink && !IsDead && !Seated && !InitialCorpse.HasValue) PollUse();
        }

        private static void PollUse()
        {
            if (useFrame == Time.frameCount) return;
            useFrame = Time.frameCount;
            bool pressed = ControllerInputPoller.instance != null && ControllerInputPoller.instance.rightControllerPrimaryButton;
            bool use = pressed && !useHeld || Keyboard.current?.eKey.wasPressedThisFrame == true;
            useHeld = pressed;
            Transform player = GlobalGorillaTransform;
            if (!use || player == null) return;
            if (Physics.Raycast(player.position, player.forward, out var hit, UseRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                hit.collider.GetComponentInParent<Scientist>()?.FollowCommand("follow", null);
        }

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? RunSpeed : WalkSpeed;

        protected internal override void UpdatePossessedMotion(Vector3 localVelocity)
        {
            if (!OnMesh || possessedHealing || Seated || InitialCorpse.HasValue) return;
            bool sprint = agent.speed > PossessedGroundSpeed(agent.speed, false) + .01f;
            Play(localVelocity.sqrMagnitude <= .01f ? "idle1" : sprint ? "run" : "walk");
        }

        private GNPC possessedPatient;
        private bool possessedHealing;
        protected internal override bool PossessedMovementLocked => possessedHealing || Seated || InitialCorpse.HasValue;

        private bool PossessedPatientInReach() => possessedPatient && !possessedPatient.IsDead &&
            Vector3.Distance(EyePosition(), possessedPatient.EyePosition()) <= HealReach && CanSee(possessedPatient.transform);

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (isBeingMindControlled) return;
            if (IsDead || Seated || InitialCorpse.HasValue) return;
            if (!canThink)
            {
                if (moving) HandleStateChange();
                return;
            }
            Vector3 direction = Vector3.zero;
            if (moving && OnMesh)
            {
                direction = Flat(agent.desiredVelocity);
                if (direction.sqrMagnitude < .04f && EnRoute)
                    direction = Flat(agent.steeringTarget - transform.position);
                if (direction.sqrMagnitude > .01f && Time.time >= turnUntil)
                {
                    float turn = Vector3.SignedAngle(transform.forward, direction, Vector3.up);
                    if (Mathf.Abs(turn) > 80f)
                    {
                        Play(turn > 0 ? "180_Right" : "180_Left", true);
                        turnUntil = Time.time + .43f;
                    }
                }
                if (Time.time >= turnUntil)
                {
                    if (agent.velocity.sqrMagnitude < .03f)
                        Play(schedule == Schedule.FollowScared ? "crouch_idle" : "idle1");
                    else
                        Play(running ? (schedule is Schedule.Flee or Schedule.FollowScared ? "run1" : "run") :
                            schedule == Schedule.FollowScared ? "walk_scared" : "walk");
                }
            }
            else if (schedule is Schedule.Fear or Schedule.Startle)
                direction = Flat(threatPosition - transform.position);
            else if ((Healing || schedule is Schedule.Follow or Schedule.FollowScared) && Leader is Transform leader)
                direction = Flat(leader.position - transform.position);

            if (direction.sqrMagnitude > .01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
                    (moving ? 390f : 230f) * Time.fixedDeltaTime);
        }

        private void LateUpdate()
        {
            if (!IsDead && !InitialCorpse.HasValue)
            {
                if (canThink) TurnHead();
                if (canThink || talk != null && talk.HasScriptedVoice) talk?.ApplyAnimatedJaw();
            }
            if (!OnMesh || animator == null || animator.transform.parent == null || IsDead) return;
            Vector3 position = transform.position;
            float offset = 0f;
            float best = float.PositiveInfinity;
            int count = Physics.RaycastNonAlloc(position + Vector3.up * .26f, Vector3.down, groundHits,
                .55f, groundLayer, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.distance >= best || hit.normal.y < .55f || hit.transform.GetComponentInParent<GNPC>() != null) continue;
                best = hit.distance;
                offset = Mathf.Clamp(hit.point.y - position.y, -.18f, .11f);
            }
            groundOffset = Mathf.SmoothDamp(groundOffset, offset, ref groundVelocity, .055f);
            animator.transform.localPosition = modelOrigin + animator.transform.parent.InverseTransformVector(Vector3.up * groundOffset);
        }

        internal void HandleAnimationEvent(AnimationEvent evt)
        {
            if (IsDead || (!canThink && !isBeingMindControlled) || evt.isFiredByAnimator && ClipName(evt.animatorClipInfo.clip.name) != sequence) return;
            if (evt.intParameter is 4 or 5)
            {
                if ((moving || isBeingMindControlled) && OnMesh && agent.velocity.sqrMagnitude > .03f)
                    PlayFootstep(evt.intParameter - 4);
                return;
            }
            if (!Healing || isBeingMindControlled && !possessedHealing) return;
            if (evt.intParameter == 1 && schedule == Schedule.Arm) SetNeedle(true);
            if (evt.intParameter == 3 && schedule == Schedule.Disarm) SetNeedle(false);
            if (evt.intParameter != 2 || schedule != Schedule.Inject) return;
            if (possessedHealing)
            {
                if (Time.time < nextHeal || !PossessedPatientInReach()) return;
                possessedPatient.Heal(25f);
                nextHeal = Time.time + 60f;
                return;
            }
            if (!CanHeal(Leader, HealReach)) return;
            GTHealth.Instance.Heal(25f);
            nextHeal = Time.time + 60f;
        }

        protected override void OnTakeDamage(float damage)
        {
            if (IsBarnacleCaptive || damage <= 0f || InitialCorpse.HasValue || CurrentHealth <= 0f) return;
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.HumanBlood, transform.position, damage * .5f, 15f, true);
            if (GorillaTagger.Instance != null && lastAttacker == LocalNickname())
            {
                provoked = true;
                if (GlobalGorillaTransform != null) threatPosition = GlobalGorillaTransform.position;
            }
            LeaveSquad();
            if (!provoked) threatPosition = threat != null ? threat.position : transform.position + transform.forward;
            fearUntil = Time.time + 5f;
            if (!Seated)
            {
                if (Healing) SetNeedle(false);
                until = 0f;
                schedule = Schedule.Flinch;
                injured = true;
            }
            Pain();
        }

        protected override void OnDie()
        {
            LeaveSquad();
            if (!IsNetworkReplica && !InitialCorpse.HasValue) AchievementsManager.Instance?.AddProgress("ach_troublemaker", 1);
            if (lastRagdoll == null)
            {
                Begin(Schedule.Dead, "diesimple");
                Speak(deathSounds, true);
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

        public override string GetCurrentState() => Healing ? "Heal" : schedule.ToString();

        public override void HandleForceChangeState(string newState)
        {
            if (IsDead || InitialCorpse.HasValue || string.IsNullOrEmpty(newState)) return;
            switch (newState.ToLowerInvariant())
            {
                case "idle": LeaveSquad(); Begin(Schedule.Idle, "idle1"); break;
                case "follow": FollowCommand("follow", null); break;
                case "panic": case "fear":
                    threatPosition = transform.position + transform.forward;
                    fearUntil = Time.time + 5f;
                    Speak(panicSounds);
                    Begin(Schedule.Fear, "panic", true);
                    break;
                case "hide":
                    fearUntil = Mathf.Max(fearUntil, Time.time + 3f);
                    Begin(Schedule.Hide, "crouch", true);
                    break;
                case "heal":
                    if (CanHeal(Leader, HealApproach)) Begin(Schedule.Arm, "pull_needle", true);
                    break;
            }
        }

        private static string CorpseClip(CorpsePose pose) => pose switch
        {
            CorpsePose.Stomach => "lying_on_stomach", CorpsePose.Sitting => "dead_sitting",
            CorpsePose.Hanging => "ceiling_dangle", CorpsePose.Table1 => "dead_table1",
            CorpsePose.Table2 => "dead_table2", CorpsePose.Table3 => "dead_table3", _ => "lying_on_back"
        };

        private static string ClipName(string name) => name.Replace("scientist.qc_skeleton_", "").Replace("Action", "");
        private static Vector3 Flat(Vector3 value) => new Vector3(value.x, 0f, value.z);

        private const string AudioRoot = "assets/bundledassets/gphys/audio/scientist/";
        private const string ModelRoot = "assets/bundledassets/gphys/models/betterscience/";
        private static readonly string[] Heads = { "(NerdHead)", "(EinstienHead)", "(LutherHead)", "(SlickHead)" };
        private const string FootstepAudio = "assets/bundledassets/gphys/audio/player/";
        private enum Head { Glasses, Einstein, Luther, Slick }
        private Head variant;
        private Material darkHands, darkKnuckles;
        private SkinnedMeshRenderer needle;
        private AudioSource voice;
        private TalkMonster talk;
        private readonly AudioSource[] footSources = new AudioSource[2];
        private AudioClip[] footstepClips;
        private Transform talkTarget, idleLookTarget;
        private Quaternion animatedHeadPose;
        private float headYaw, headPitch, nextIdleLook;
        private bool headTurnApplied;
        private AudioClip[] greetings, questions, answers, fearSounds, smellSounds;
        private float nextPain, nextTalk;
        private bool greeted;
        private GameObject lastRagdoll;

        private void InitializeAppearanceAndVoice()
        {
            variant = (Head)(AuthoredHead is int body && body >= 0 ? body % Heads.Length : Random.Range(0, Heads.Length));
            if (variant == Head.Luther)
            {
                darkHands = Plugin.Instance.LoadAsset<Material>(ModelRoot + "sci2_hand1.bmp black.mat");
                darkKnuckles = Plugin.Instance.LoadAsset<Material>(ModelRoot + "sci2_knuckles.bmp black.mat");
                if (darkHands == null || darkKnuckles == null) variant = Head.Glasses;
            }
            head = GetComponentsInChildren<Transform>(true).FirstOrDefault(bone => bone.name == "Bip02 Head");
            needle = GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(renderer => renderer.name.Contains("(Needle_Hand)"));
            ApplyAppearance(gameObject);
            if (InitialCorpse.HasValue) return;

            voice = GetComponent<AudioSource>();
            if (voice == null) voice = gameObject.AddComponent<AudioSource>();
            voice.spatialBlend = 1f;
            voice.minDistance = 1.5f;
            voice.pitch = VoicePitch;
            InitializeFootsteps();
            var jaw = head != null ? head.Find("Bone01") : null;
            talk = gameObject.AddComponent<TalkMonster>();
            talk.audioSource = voice;
            if (jaw != null)
            {
                talk.jawBone = jaw;
                talk.volumeScale = 5f;
                talk.openScale = 6f;
                talk.InitAnimatedJaw(jaw.InverseTransformDirection(transform.right));
            }

            idleSounds = Prefer(Clips("ipredictedthis", "chaostheory", "howinteresting", "neverseen", "nogrant", "lambdalab"), idleSounds);
            greetings = Clips("hellothere", "freemanalive", "hello", "goodtoseeyou");
            questions = Clips("everseen", "needsleep", "evergetout", "whatnext");
            answers = Clips("notsure", "perhaps", "inconclusive", "absolutely");
            staySounds = Prefer(Clips("illwaithere", "istay", "illwait", "reconsider"), staySounds);
            followSounds = Prefer(Clips("excellentteam", "leadtheway", "letsgo", "yesletsgo"), followSounds);
            healSounds = Prefer(Clips("heal1", "heal2", "heal3", "heal4", "heal5"), healSounds);
            painSounds = Prefer(Clips("sci_pain1", "sci_pain2", "sci_pain3", "sci_pain4", "sci_pain5"), painSounds);
            deathSounds = Prefer(painSounds, deathSounds);
            fearSounds = Prefer(Clips("nooo", "noo", "whatyoudoing", "noplease"), panicSounds);
            panicSounds = Prefer(Clips("scream1", "scream2", "scream3", "scream4", "scream5", "scream6"), panicSounds);
            smellSounds = Clips("somethingfoul", "peculiarodor", "stench");
            nextTalk = Time.time + Random.Range(2f, 4f);
        }

        private float VoicePitch => variant == Head.Glasses ? 1.05f : variant == Head.Luther ? .95f : 1f;

        private static AudioClip[] Prefer(AudioClip[] clips, AudioClip[] fallback) =>
            clips != null && clips.Length > 0 ? clips : fallback;

        private static AudioClip[] Clips(params string[] names) =>
            names.Select(name => Plugin.Instance.LoadAsset<AudioClip>(AudioRoot + name + ".wav")).Where(clip => clip != null).ToArray();

        private void ApplyAppearance(GameObject instance)
        {
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.Contains("(Needle_Hand)") || renderer.name == "Icosphere")
                {
                    renderer.enabled = false;
                    if (renderer.name.Contains("(Needle_Hand)")) AdjustHands(renderer);
                    continue;
                }
                if (Heads.Any(suffix => renderer.name.Contains(suffix)))
                    renderer.enabled = renderer.name.Contains(Heads[(int)variant]);
                if (renderer.name.Contains("Headless_Body")) AdjustHands(renderer);
            }
        }

        private void AdjustHands(Renderer renderer)
        {
            if (variant != Head.Luther) return;
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                string name = materials[i]?.name;
                if (string.Equals(name, "Sci2_Hand1.bmp", StringComparison.OrdinalIgnoreCase)) materials[i] = darkHands;
                if (string.Equals(name, "Sci2_Knuckles.bmp", StringComparison.OrdinalIgnoreCase)) materials[i] = darkKnuckles;
            }
            renderer.sharedMaterials = materials;
        }

        private void SetNeedle(bool visible)
        {
            if (needle != null) needle.enabled = visible;
        }

        private float Speak(AudioClip[] choices, bool urgent = false, Transform lookAt = null)
        {
            if (IsNetworkReplica || voice == null || talk != null && talk.HasScriptedVoice || !urgent && (voice.isPlaying || Time.time < TalkMonster.RoomVoiceReady)) return 0f;
            var clip = Choose(choices);
            if (clip == null) return 0f;
            voice.clip = clip;
            talkTarget = lookAt;
            voice.Play();
            GPhys.PhysNetwork.PhysNetworking.PublishNpcVoice(this, clip.name, voice.pitch);
            float duration = clip.length / VoicePitch;
            TalkMonster.RoomVoiceReady = Time.time + duration + .4f;
            return duration;
        }

        internal override void ReplayNpcVoice(string token, float pitch)
        {
            if (!voice || (talk != null && talk.HasScriptedVoice) || pitch is < .5f or > 2f) return;
            var clip = Plugin.Instance.LoadAsset<AudioClip>(AudioRoot + token + ".wav");
            if (!clip) return;
            voice.pitch = pitch;
            voice.clip = clip;
            voice.Play();
        }

        private static AudioClip Choose(AudioClip[] choices)
        {
            if (choices == null || choices.Length == 0) return null;
            int start = Random.Range(0, choices.Length);
            for (int i = 0; i < choices.Length; i++)
            {
                var clip = choices[(start + i) % choices.Length];
                if (clip != null) return clip;
            }
            return null;
        }

        private void IdleTalk(float now, Transform player)
        {
            if (now < nextTalk || now < TalkMonster.RoomVoiceReady || moving || now < fearUntil) return;
            nextTalk = now + Random.Range(8f, 18f);
            if (!greeted && player != null && (player.position - EyePosition()).sqrMagnitude < 16f && CanSee(player))
            {
                greeted = Speak(greetings, lookAt: player) > 0f;
                if (greeted && Seated)
                {
                    string clip = Vector3.Dot(player.position - transform.position, transform.right) > 0f ? "sitlookright" : "sitlookleft";
                    Begin(Schedule.Seated, clip, true);
                }
                return;
            }
            ScentManager.GetScentFromPosition(transform.position, 4f, out var scent);
            if (scent != null && scent.ScentKind is ScentManager.Scents.Meat or ScentManager.Scents.Garbage or ScentManager.Scents.HumanBlood)
            {
                Speak(smellSounds);
                return;
            }
            var friend = TalkMonster.FindChatPartner(this);
            float duration = friend != null && Random.value < .5f ? Speak(questions, lookAt: friend.transform) : 0f;
            if (duration > 0f) TalkMonster.ReserveReply(this, friend, duration);
            else Speak(idleSounds, lookAt: idleLookTarget);
        }

        bool IAllyTalker.CanTradeLines => (talk == null || !talk.HasScriptedVoice) && canThink && !IsDead && !InitialCorpse.HasValue && !moving && !Healing && Time.time >= fearUntil;
        void IAllyTalker.AnswerAlly(Transform speaker) => Speak(answers, lookAt: speaker);

        private void TurnHead()
        {
            if (head == null || head.parent == null) return;
            Transform target = voice != null && voice.isPlaying ? talkTarget : null;
            bool idle = !moving && (schedule is Schedule.Idle or Schedule.Seated or Schedule.Follow or Schedule.FollowScared);
            if (target == null && idle)
            {
                if (Time.time >= nextIdleLook)
                {
                    nextIdleLook = Time.time + .2f;
                    var player = GlobalGorillaTransform;
                    idleLookTarget = player != null && (player.position - EyePosition()).sqrMagnitude <= 16f &&
                        CanSee(player) ? player : null;
                }
                target = idleLookTarget;
            }
            if (sequence is "sitlookleft" or "sitlookright") target = null;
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
            if (Mathf.Abs(headYaw) <= .01f && Mathf.Abs(headPitch) <= .01f) return;
            animatedHeadPose = head.localRotation;
            Quaternion turn = Quaternion.AngleAxis(headYaw, transform.up);
            head.rotation = Quaternion.AngleAxis(-headPitch, turn * transform.right) * turn * head.rotation;
            headTurnApplied = true;
        }

        private void RestoreHeadPose()
        {
            if (!headTurnApplied) return;
            if (head != null) head.localRotation = animatedHeadPose;
            headTurnApplied = false;
        }

        private void InitializeFootsteps()
        {
            if (Seated) return;
            footstepClips = Enumerable.Range(1, 4).Select(i => Plugin.Instance.LoadAsset<AudioClip>(FootstepAudio + "pl_step" + i + ".wav"))
                .Where(clip => clip != null).ToArray();
            var bones = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < footSources.Length; i++)
            {
                string name = i == 0 ? "Bip02 L Foot" : "Bip02 R Foot";
                var foot = bones.FirstOrDefault(bone => bone.name == name);
                if (foot == null) continue;
                var source = foot.gameObject.AddEmitter();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.minDistance = 1f;
                source.maxDistance = 18f;
                footSources[i] = source;
            }
        }

        private void PlayFootstep(int foot)
        {
            var source = footSources[foot];
            if (source == null) return;
            int count = Physics.RaycastNonAlloc(source.transform.position + Vector3.up * .12f, Vector3.down, groundHits,
                .45f, groundLayer, QueryTriggerInteraction.Ignore);
            bool grounded = false;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.normal.y < .45f || hit.transform.GetComponentInParent<GNPC>() != null) continue;
                grounded = true;
                break;
            }
            if (!grounded) return;
            var clip = Choose(footstepClips);
            if (clip == null) return;
            source.clip = clip;
            source.volume = running ? .55f : .37f;
            source.Play();
        }

        private void Pain()
        {
            if (Time.time < nextPain) return;
            nextPain = Time.time + Random.Range(.5f, .75f);
            Speak(painSounds, true);
        }

        private void MatchRagdoll(GameObject ragdoll)
        {
            lastRagdoll = ragdoll;
            var liveModel = animator != null ? animator.transform : transform.Find("scientist");
            var ragModel = ragdoll.transform.Find("scientist");
            if (liveModel != null && ragModel != null) AnimatedRagdollHandoff.CopyPose(liveModel, ragModel);
            ApplyAppearance(ragdoll);
            foreach (var renderer in ragdoll.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                renderer.updateWhenOffscreen = true;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                renderer.enabled = false;

            var colliders = ragdoll.GetComponentsInChildren<Collider>();
            var liveColliders = GetComponentsInChildren<Collider>();
            for (int i = 0; i < colliders.Length; i++)
            {
                for (int j = i + 1; j < colliders.Length; j++)
                    Physics.IgnoreCollision(colliders[i], colliders[j]);
                foreach (var liveCollider in liveColliders)
                    Physics.IgnoreCollision(colliders[i], liveCollider);
            }
            Vector3 motion = OnMesh ? agent.velocity : Vector3.zero;
            foreach (var rigidBody in ragdoll.GetComponentsInChildren<Rigidbody>())
            {
                if (motion.sqrMagnitude > .01f) rigidBody.linearVelocity += motion;
                rigidBody.WakeUp();
            }
            if (ragModel != null && animator != null && animator.runtimeAnimatorController != null &&
                animator.isInitialized && !fizzleWhenDead)
            {
                var state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash != 0)
                    ragdoll.AddComponent<AnimatedRagdollHandoff>().Sample(ragModel, animator.runtimeAnimatorController, state);
            }

            if (InitialCorpse.HasValue) return;
            var clip = Choose(deathSounds);
            if (clip == null) return;
            var sound = ragdoll.AddEmitter();
            sound.spatialBlend = 1f;
            sound.pitch = VoicePitch;
            sound.PlayOneShot(clip);
        }
    }

    internal sealed class ScientistAnimationEvents : MonoBehaviour
    {
        internal Scientist Owner;
        public void ScientistEvent(AnimationEvent evt) => Owner?.HandleAnimationEvent(evt);
    }

    internal sealed class AnimatedRagdollHandoff : MonoBehaviour
    {
        internal static void CopyPose(Transform live, Transform ragdoll)
        {
            ragdoll.SetLocalPositionAndRotation(live.localPosition, live.localRotation);
            for (int i = 0; i < live.childCount; i++)
            {
                var source = live.GetChild(i);
                var target = ragdoll.Find(source.name);
                if (target != null) CopyPose(source, target);
            }
        }
        internal void Sample(Transform model, RuntimeAnimatorController controller, AnimatorStateInfo state)
        {
            StartCoroutine(Release(model, controller, state));
        }

        private IEnumerator Release(Transform model, RuntimeAnimatorController controller, AnimatorStateInfo state)
        {
            var bones = model.GetComponentsInChildren<Transform>(true);
            var pose = bones.Select(bone => (bone.localPosition, bone.localRotation)).ToArray();
            var bodies = model.GetComponentsInChildren<Rigidbody>();
            var velocities = bodies.Select(body => (body.linearVelocity, body.angularVelocity)).ToArray();
            foreach (var body in bodies) body.isKinematic = true;

            var animator = model.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.fireEvents = false;
            animator.speed = 0f;
            animator.Play(state.fullPathHash, 0, state.normalizedTime);
            animator.Update(0f);
            RestorePose();
            yield return new WaitForSecondsRealtime(.012f);

            animator.enabled = false;
            RestorePose();
            Destroy(animator);
            for (int i = 0; i < bodies.Length; i++)
            {
                bodies[i].isKinematic = false;
                bodies[i].linearVelocity = velocities[i].linearVelocity;
                bodies[i].angularVelocity = velocities[i].angularVelocity;
                bodies[i].WakeUp();
            }
            Destroy(this);

            void RestorePose()
            {
                for (int i = 0; i < bones.Length; i++)
                    bones[i].SetLocalPositionAndRotation(pose[i].localPosition, pose[i].localRotation);
            }
        }
    }
}
