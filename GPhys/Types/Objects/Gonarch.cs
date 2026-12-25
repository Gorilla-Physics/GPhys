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
using System.Collections;
using System.Collections.Generic;
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types.Maps;
using GPhys.Types.Studio;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    /// <summary>
    /// Black Mesa's Gonarch, as Lawrence's XEN NPC addon plays her (npc_vj_xen_gonarch), with what it gets from VJ Base.
    /// </summary>
    public partial class Gonarch : GNPC
    {
        const float HU = StudioAnimLibrary.HU;
        const float FullHealth = 14000f;
        const float SecondPhase = 8000f;
        const float HullWidth = 120f * HU;
        const float HullHeight = 220f * HU;
        const float Step = 50f * HU;
        const float WalkSpeed = 223f * HU;
        const float RunSpeed = 603f * HU;
        const float YawSpeed = 200f;
        const float SightDistance = 8000f * HU;
        const float SightAngle = 200f;
        const float EnemyTimeout = 15f;
        const float MeleeStart = 230f * HU;
        const float MeleeReach = 400f * HU;
        const float ChargeMin = 500f * HU;
        const float ChargeMax = 1800f * HU;
        const float ChargeHit = 240f * HU;
        const float MortarRange = 4000f * HU;
        const float BusyRange = 3000f * HU; // taunts and babies
        const float SpitHeight = 200f * HU;
        const float SourceGravity = 600f * HU;
        const int Shell = 4097;
        const float ShellDamage = .23f;
        const int NpcLayer = 18;
        static readonly float AttackCos = Mathf.Cos(100f * Mathf.Deg2Rad);

        static readonly GConsole.ConVar babyLimit = new GConsole.ConVar("vj_xen_gonarch_babylimit", "20", "How many babies one Gonarch can have out at once.");
        static readonly GConsole.ConVar music = new GConsole.ConVar("vj_xen_gonarch_music", "0", "Whether a spawned Gonarch brings her own music.");

        static AudioClip[] Clips(params string[] names) => Array.ConvertAll(names, GSounds.Get);

        static AudioClip[] Clips(string name, int count)
        {
            var clips = new AudioClip[count];
            for (int i = 0; i < count; i++) clips[i] = GSounds.Get(name + (i + 1));
            return clips;
        }

        static AudioClip[] footstepClips, chargeClips, sackClips, deathClips, attackClips, attackHitClips, attackMissClips, birthClips, alertClips, painClips, chatClips, moanClips, breathClips, tauntClips;
        internal static AudioClip Intro => GSounds.Get("gonarch_roar1");
        internal static AudioClip[] FootstepSounds => footstepClips ??= Clips("gonarch_step", 3);
        internal static AudioClip[] ChargeSteps => chargeClips ??= Clips("gonarch_step4", "gonarch_step5", "gonarch_step6");
        internal static AudioClip[] SackSounds => sackClips ??= Clips("gonarch_spit1");
        internal static AudioClip[] DeathSounds => deathClips ??= Clips("gonarch_death");
        internal static AudioClip[] AttackSounds => attackClips ??= Clips("gonarch_attack", 5);
        internal static AudioClip[] AttackHitSounds => attackHitClips ??= Clips("gonarch_impact1");
        internal static AudioClip[] AttackMissSounds => attackMissClips ??= Clips("gonarch_swish1");
        internal static AudioClip[] BirthSounds => birthClips ??= Clips("gonarch_birth", 3);
        internal static AudioClip[] AlertSounds => alertClips ??= Clips("gonarch_roar_hiss", 3);
        internal static AudioClip[] PainSounds => painClips ??= Clips("gonarch_pain", 8);
        internal static AudioClip[] ChatSounds => chatClips ??= Clips("gonarch_chat", 9);
        internal static AudioClip[] MoanSounds => moanClips ??= Clips("gonarch_moan", 6);
        internal static AudioClip[] BreathSounds => breathClips ??= Clips("gonarch_breath", 4);
        internal static AudioClip[] TauntSounds => tauntClips ??= Clips("gonarch_screech1", "gonarch_roar1");

        public AudioClip[] footstepSounds, sackSounds, deathSounds, attackSounds, attackHitSounds, birthSounds, alertSounds, painSounds;

        public override string NpcClass => "Xen-Headcrab";
        public override bool CanBleed => true;

        enum Move { None, Taunt, Melee, Range, Birth, Charge, Hurt }

        public StudioAnimator animator;
        public StudioRig Rig { get; private set; }
        public AudioSource audioSource;
        public List<Headcrab> childrenGonarch = new List<Headcrab>();

        AudioSource stepSource, breathSource, musicSource, deathSource;
        float deathSoundEnds;
        BoxCollider body;
        Move move;
        float busyUntil;
        Transform enemy;
        Vector3 enemySeenAt;
        float enemySeenTime;
        bool alerted;
        float alertedUntil;
        float nextTick, nextRange, nextBirth, nextTaunt, nextCharge, nextBarrage, barrageUntil, nextIdleSound, nextPain, nextWander, nextPath;
        bool charging, chargeLanded, hurt, protectedNow, wentDown, barrages;
        Vector3? possessedAim;
        Vector3? wanderTo;
        Vector3 wish;
        Vector3 faceDirection;
        Vector3? travelTo;
        float travelSpeed, nextPlace, nextLook, swerve, heading, headingSpeed, yawSpeed;
        bool grounded;
        float blockedTime, detourUntil, detourSide, fallSpeed;
        DamageType lastDamage;
        bool gibbed;
        NavMeshAgent agent;
        readonly RaycastHit[] hits = new RaycastHit[24];

        internal int Babies { get; private set; }
        internal Transform Enemy => enemy;
        internal bool Grounded => grounded;
        internal Vector3 Velocity { get; private set; }
        internal bool Busy => Time.time < busyUntil;
        internal string Doing => Busy ? move.ToString() : wish.sqrMagnitude > .01f ? wish.magnitude > WalkSpeed + 1f ? "Chase" : "Wander" : "Idle";

        public override Vector3 GetHullMins() => new Vector3(-60f, 0f, -60f) * HU;
        public override Vector3 GetHullMaxs() => new Vector3(60f, 220f, 60f) * HU;
        public override float StepHeight() => Step;
        public override Vector3 EyePosition() => transform.position + Vector3.up * (160f * HU);
        public override Vector3 GetAbsOrigin() => WorldSpaceCenter();
        public override Vector3 WorldSpaceCenter() => transform.position + Vector3.up * (100f * HU);

        protected override void Start()
        {
            maxHealth = FullHealth;
            deathCreatesRagdoll = false;
            isMachineryOrPowerful = true;
            BuildBody();
            base.Start();
            nextIdleSound = Time.time + Random.Range(1f, 4f);
            Play("idle");
            StartMusic();
        }

        void BuildBody()
        {
            // bundles from before the agent still have one, and it would pull her off it.
            if (TryGetComponent<Rigidbody>(out var old))
            {
                old.isKinematic = true;
                Destroy(old);
            }
            audioSource = GetComponent<AudioSource>();
            if (!audioSource) audioSource = gameObject.AddComponent<AudioSource>();
            stepSource = gameObject.AddEmitter();
            breathSource = gameObject.AddEmitter();
            deathSource = gameObject.AddEmitter();
            foreach (var source in new[] { audioSource, stepSource, breathSource, deathSource })
            {
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Linear;
                source.minDistance = 4f;
                source.maxDistance = 60f;
                source.dopplerLevel = 0f;
            }

            // she steps over anything under 50 units, so only the hull above that pushes on the world. shots go for the hitboxes.
            body = GetComponent<BoxCollider>();
            if (!body) body = gameObject.AddComponent<BoxCollider>();
            body.center = Vector3.up * ((HullHeight + Step) * .5f);
            body.size = new Vector3(HullWidth, HullHeight - Step, HullWidth);

            agent = GetComponent<NavMeshAgent>();
            if (!agent)
            {
                agent = gameObject.AddComponent<NavMeshAgent>();
                agent.radius = HullWidth * .5f;
                agent.height = HullHeight;
            }
            agent.enabled = false;
            // every map bakes for the first agent type, and a new agent doesnt always get that one.
            agent.agentTypeID = 0;
            agent.updatePosition = false;
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;
            agent.autoBraking = false;
            agent.acceleration = 60f;
            // small things get out of her way before she gets out of theirs.
            agent.avoidancePriority = 20;

            var face = StudioAssets.Face("GonarchFace");
            var library = StudioAssets.Library("GonarchAnims");
            if (face == null || library == null)
            {
                Log.Error("[Gonarch] GonarchFace or GonarchAnims isnt in the bundle, rebuild it.");
                return;
            }
            Rig = BakedRig(face) ?? face.Build(transform);
            animator = Rig.gameObject.AddComponent<StudioAnimator>();
            animator.Init(library, Rig);
            // feet look for the floor a step height up and down, and hers is 50 units.
            animator.FootReach = Step / .45f;
            animator.SmoothFeet = true;
            // her own hull is in the way of her feet otherwise.
            animator.GroundMask = Physics.DefaultRaycastLayers & ~(1 << NpcLayer);
            animator.IgnoreGround = c => !IsGround(c);
            animator.AnimEvent += OnAnimEvent;
            BuildHitboxes();
            // the old entrance burst starts by itself. in gmod she just shows up.
            if (transform.Find("Escape") is { } burst) burst.gameObject.SetActive(false);
            foreach (var renderer in Rig.Renderers)
                if (renderer) renderer.localBounds = new Bounds(Vector3.up * (HullHeight * .5f), Vector3.one * (HullHeight * 2.5f));
        }

        // valve's own boxes on the bones, so a leg can be shot where the leg is.
        void BuildHitboxes()
        {
            foreach (var box in Rig.Face.Hitboxes)
            {
                var part = new GameObject("hitbox") { layer = NpcLayer };
                part.transform.SetParent(Rig.Bones[box.bone], false);
                var col = part.AddComponent<BoxCollider>();
                col.center = (box.min + box.max) * .5f;
                col.size = box.max - box.min;
                col.excludeLayers = ~0;
            }
        }

        void StartMusic()
        {
            if (music.GetInt() == 0 || GSounds.Get("gonarch_music") is not { } tune) return;
            musicSource = gameObject.AddEmitter();
            // score, not a sound in the room.
            musicSource.bypassEffects = true;
            musicSource.clip = tune;
            musicSource.loop = true;
            musicSource.volume = .5f;
            musicSource.Play();
        }

        // the prefab already carries her, so previews can show her. use that one.
        StudioRig BakedRig(StudioFace face)
        {
            var model = transform.Find("model");
            if (!model) return null;
            var named = new Dictionary<string, Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) named[t.name] = t;
            var bones = new Transform[face.Bones.Length];
            for (int i = 0; i < bones.Length; i++)
                if (!named.TryGetValue(face.Bones[i].name, out bones[i]))
                {
                    Destroy(model.gameObject);
                    return null;
                }
            var rig = model.gameObject.AddComponent<StudioRig>();
            rig.Init(face, bones, model.GetComponentsInChildren<SkinnedMeshRenderer>(true));
            return rig;
        }

        bool IsGround(Collider c) => c && !c.transform.IsChildOf(transform) && !c.GetComponentInParent<GNPC>() &&
            !(GTPlayer.Instance && c.transform.IsChildOf(GTPlayer.Instance.transform)) && !(c.attachedRigidbody && !c.attachedRigidbody.isKinematic);

        bool Play(string sequence, bool restart = false) => animator && animator.SetSequence(sequence, restart);

        float PlayMove(Move kind, string clip)
        {
            move = kind;
            wish = Vector3.zero;
            if (!Play(clip, true)) return 0f;
            float length = animator.SequenceDuration();
            busyUntil = Time.time + length;
            return length;
        }

        void OnAnimEvent(StudioAnimLibrary.Event e)
        {
            switch (e.name)
            {
                case "AE_GONARCH_FOOTSTEP_LIGHT":
                case "AE_GONARCH_FOOTSTEP_HEAVY":
                    Sound(charging ? ChargeSteps : footstepSounds, stepSource);
                    break;
                case "AE_GONARCH_SCREENSHAKE":
                    Shake(4f, .5f, 1024f);
                    break;
                case "AE_CL_CREATE_PARTICLE_EFFECT":
                    // "gonarch_footstep start_at_attachment flfoot"
                    var words = e.options.Split(' ');
                    Vector3 at = transform.position;
                    Quaternion facing = transform.rotation;
                    if (words[0] == "") break;
                    if (words.Length > 2 && Rig) Rig.Attachment(words[2], out at, out facing);
                    if (words.Length > 2 && words[1].StartsWith("follow") && Rig && Array.Find(Rig.Face.Attachments, a => string.Equals(a.name, words[2], StringComparison.OrdinalIgnoreCase)) is { } spot)
                        SourceEffects.Attach(words[0], Rig.Bones[spot.bone], Rig.Bones[spot.bone].InverseTransformPoint(at));
                    else SourceEffects.Play(words[0], at, facing);
                    break;
            }
        }

        void Shake(float amplitude, float duration, float radius) =>
            GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(transform.position, amplitude, 100f, duration, radius * HU, false);

        float Sound(AudioClip[] clips, AudioSource source = null)
        {
            if (clips == null || clips.Length == 0) return 0f;
            var clip = clips[Random.Range(0, clips.Length)];
            if (!clip) return 0f;
            (source ? source : audioSource).PlayOneShot(clip);
            return clip.length;
        }

        static Transform Player => GlobalGorillaTransform;

        bool Hostile(Transform target)
        {
            if (!target || !target.gameObject.activeInHierarchy) return false;
            var npc = target.GetComponentInParent<GNPC>();
            if (npc && (npc == this || npc.IsDead || !npc.CanBeTargeted)) return false;
            if (SourceMapCanTarget?.Invoke(target) is bool hostile) return hostile;
            if (npc) return npc.NpcClass != NpcClass && npc.NpcClass != "Zombie";
            return !RetroPlayerTargets.IsPlayer(target) || target != Player || (GTHealth.Instance && GTHealth.Instance.currentHealth > 0f);
        }

        IEnumerable<Transform> Targets()
        {
            if (Hostile(Player)) yield return Player;
            foreach (var head in RetroPlayerTargets.RemoteHeads()) if (Hostile(head)) yield return head;
            foreach (var npc in FindTargets()) if (npc && Hostile(npc.transform)) yield return npc.transform;
        }

        // GetPos() in source is where they stand, a headset is where they look from.
        static Vector3 FeetOf(Transform target)
        {
            if (target.GetComponentInParent<GNPC>() is { } npc) return npc.transform.position;
            return target.position - Vector3.up * (64f * HU);
        }

        bool InView(Transform target, float angle)
        {
            Vector3 to = Flat(target.position - transform.position);
            return to.sqrMagnitude < .01f || Vector3.Dot(transform.forward, to.normalized) > Mathf.Cos(angle * .5f * Mathf.Deg2Rad);
        }

        // bounds to bounds, the way VJ.GetNearestDistance has it.
        float NearestDistance(Transform target)
        {
            var npc = target.GetComponentInParent<GNPC>();
            var col = npc ? npc.GetComponentInChildren<Collider>() : null;
            var mine = body.bounds;
            mine.Encapsulate(transform.position);
            if (!col) return Mathf.Max(0f, Vector3.Distance(mine.ClosestPoint(target.position), target.position) - 16f * HU);
            Vector3 theirs = col.bounds.ClosestPoint(mine.center);
            return Vector3.Distance(mine.ClosestPoint(theirs), theirs);
        }

        void UpdateEnemy()
        {
            float now = Time.time;
            if (enemy && (!Hostile(enemy) || now - enemySeenTime > EnemyTimeout)) enemy = null;
            Transform best = null;
            float nearest = SightDistance;
            foreach (var target in Targets())
            {
                float distance = Vector3.Distance(transform.position, target.position);
                if (distance >= nearest || (!InView(target, SightAngle) && target != enemy) || !CanSee(target)) continue;
                nearest = distance;
                best = target;
            }
            if (best)
            {
                enemy = best;
                enemySeenAt = FeetOf(best);
                enemySeenTime = now;
            }
            if (enemy)
            {
                if (!alerted) OnAlert();
                alertedUntil = now + Random.Range(14f, 16f);
            }
            else if (now > alertedUntil) alerted = false;
        }

        void OnAlert()
        {
            alerted = true;
            Sound(alertSounds);
        }

        // vj thinks ten times a second, so that happens in Update.
        protected override void Think() { }

        protected override void Update()
        {
            base.Update();
            if (!IsNetworkReplica) Go();
            if (isDead || !canThink || IsNetworkReplica || Time.time < nextTick) return;
            nextTick = Time.time + .1f;
            Brain();
        }

        void Brain()
        {
            float now = Time.time;
            UpdateEnemy();
            Mutter();
            if (currentHealth <= SecondPhase && !hurt)
            {
                hurt = true;
                protectedNow = true;
            }
            if (enemy && !charging && move != Move.Hurt) faceDirection = Flat(enemy.position - transform.position);
            if (Busy) return;
            travelTo = null;
            move = Move.None;
            if (protectedNow && !wentDown)
            {
                wentDown = true;
                StartCoroutine(Collapse());
                return;
            }
            if (!enemy)
            {
                Wander();
                return;
            }
            wanderTo = null;
            bool visible = enemySeenTime == now;
            float near = NearestDistance(enemy), distance = Vector3.Distance(transform.position, enemy.position);
            if (!barrages && distance <= BusyRange && now > nextTaunt) { StartTaunt(); return; }
            if (!barrages && distance <= BusyRange && now > nextBirth) { TryBirth(); return; }
            if (barrages && now > nextBarrage && distance <= MortarRange) StartCoroutine(Barrage());
            bool ahead = Vector3.Dot(transform.forward, faceDirection.normalized) > AttackCos;
            if (visible && ahead && now > nextCharge && distance > ChargeMin && near < ChargeMax) { StartCoroutine(ChargeAttack()); return; }
            if (visible && ahead && near < MeleeStart) { StartMelee(); return; }
            if (visible && ahead && now > nextRange && now > barrageUntil && distance < MortarRange) { StartRange(); return; }
            if (visible && near < MeleeStart)
            {
                wish = Vector3.zero;
                Play("idle");
                return;
            }
            Travel(enemySeenAt, RunSpeed);
        }

        void Mutter()
        {
            if (!breathSource.isPlaying) Sound(BreathSounds, breathSource);
            if (Time.time < nextIdleSound || Busy || SuppressSourceIdleVoice) return;
            nextIdleSound = Time.time + Sound(enemy ? MoanSounds : ChatSounds) + Random.Range(2f, 6f);
        }

        void Wander()
        {
            if (wanderTo is { } goal)
            {
                if (Time.time < nextWander && Flat(goal - transform.position).magnitude > 1.5f)
                {
                    Travel(goal, WalkSpeed);
                    return;
                }
                wanderTo = null;
                nextWander = Time.time + Random.Range(3f, 7f);
            }
            wish = Vector3.zero;
            faceDirection = Vector3.zero;
            if (animator && animator.Current?.activity != "ACT_IDLE") animator.SetActivity("ACT_IDLE");
            if (Time.time < nextWander) return;
            nextWander = Time.time + Random.Range(3f, 7f);
            if (Random.Range(1, 4) != 1) return;
            Vector2 way = Random.insideUnitCircle.normalized * Random.Range(4f, 10f);
            wanderTo = transform.position + new Vector3(way.x, 0f, way.y);
            nextWander = Time.time + 8f;
        }

        void Travel(Vector3 goal, float speed)
        {
            travelTo = goal;
            travelSpeed = speed;
            Steer();
        }

        // the agent works out where to go, her body and her clips do the going.
        void Steer()
        {
            if (travelTo is not { } goal) return;
            Vector3 way = Flat(NextStep(goal));
            if (way.sqrMagnitude < .04f) { wish = Vector3.zero; Play("idle"); return; }
            bool going = wish != Vector3.zero;
            way = FitThrough(way.normalized, Flat(goal - transform.position).magnitude);
            if (Time.time < detourUntil) way = Quaternion.Euler(0f, 70f * detourSide, 0f) * way;
            // the way ahead changes in jumps. she curves into it, as fast as ever.
            float toward = Quaternion.LookRotation(way).eulerAngles.y;
            if (!going) { heading = toward; headingSpeed = 0f; }
            else heading = Mathf.SmoothDampAngle(heading, toward, ref headingSpeed, .04f, Mathf.Infinity, Time.deltaTime);
            way = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
            wish = way * travelSpeed;
            faceDirection = way;
            Play(travelSpeed > WalkSpeed + 1f ? "run" : "walk");
        }

        Vector3 NextStep(Vector3 goal)
        {
            Vector3 straight = goal - transform.position;
            if (!Navigating) return straight;
            if (agent.isOnOffMeshLink)
            {
                Vector3 over = Flat(agent.currentOffMeshLinkData.endPos - transform.position);
                if (over.magnitude > 1.5f) return over;
                agent.CompleteOffMeshLink();
            }
            agent.isStopped = false;
            agent.speed = travelSpeed;
            if (Time.time >= nextPath)
            {
                nextPath = Time.time + .4f;
                if (NavMesh.SamplePosition(goal, out var to, 6f, Walkable)) agent.SetDestination(to.position);
                else agent.ResetPath();
            }
            if (!agent.hasPath || agent.remainingDistance < 1.5f) return straight;
            Vector3 way = Flat(agent.desiredVelocity);
            return way.sqrMagnitude > .04f ? way : agent.steeringTarget - transform.position;
        }

        // maps bake their navmesh for somebody a lot thinner, so the path cuts corners she would hang on.
        // she looks ahead with her own size and takes the nearest way that she fits through.
        Vector3 FitThrough(Vector3 way, float distance)
        {
            if (Time.time >= nextLook)
            {
                nextLook = Time.time + .1f;
                distance = Mathf.Min(distance, 3f);
                float best = -1f, side = swerve < 0f ? -1f : 1f;
                for (int i = 0; i < 13; i++)
                {
                    float angle = (i + 1) / 2 * 15f * (i % 2 == 1 ? side : -side);
                    float clear = Clearance(Vector3.zero, Quaternion.Euler(0f, angle, 0f) * way, distance, out _);
                    if (clear <= best + .05f) continue;
                    best = clear;
                    swerve = angle;
                    if (clear >= distance) break;
                }
            }
            return Quaternion.Euler(0f, swerve, 0f) * way;
        }

        float Clearance(Vector3 from, Vector3 way, float distance, out Vector3 wall, bool people = false)
        {
            const float radius = HullWidth * .5f - .04f;
            Vector3 low = transform.position + from + Vector3.up * (Step + radius), high = transform.position + from + Vector3.up * (HullHeight - radius);
            int count = Physics.CapsuleCastNonAlloc(low, high, radius, way, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float clear = distance;
            wall = Vector3.zero;
            for (int i = 0; i < count; i++)
                if (hits[i].distance > 0f && hits[i].distance < clear && hits[i].normal.y < .6f && InTheWay(hits[i].collider, people))
                {
                    clear = hits[i].distance;
                    wall = hits[i].normal;
                }
            if (!people) return clear;

            // that shape is round underneath and she isnt, so people get checked from the ground up. what fits under her can stay there.
            low = transform.position + from + Vector3.up * radius;
            count = Physics.CapsuleCastNonAlloc(low, high, radius, way, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = hits[i].collider;
                if (hits[i].distance >= clear || c.bounds.max.y < transform.position.y + Step || !IsPerson(c)) continue;
                Vector3 to = Flat(c.bounds.center - transform.position - from);
                if (Vector3.Dot(to, way) <= 0f) continue;
                clear = hits[i].distance;
                wall = -to.normalized;
            }
            return clear;
        }

        bool IsPerson(Collider c) => !c.transform.IsChildOf(transform) &&
            ((GTPlayer.Instance && c.transform.IsChildOf(GTPlayer.Instance.transform)) || c.GetComponentInParent<GNPC>());

        // loose props get shoved. whoever she is after is where she wants to be, but she still cant walk through them.
        bool InTheWay(Collider c, bool people)
        {
            if (c.transform.IsChildOf(transform)) return false;
            if (GTPlayer.Instance && c.transform.IsChildOf(GTPlayer.Instance.transform)) return people;
            var npc = c.GetComponentInParent<GNPC>();
            if (npc) return people || !(enemy && enemy.IsChildOf(npc.transform));
            return !(c.attachedRigidbody && !c.attachedRigidbody.isKinematic);
        }

        NavMeshQueryFilter Walkable => new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };

        bool Navigating => agent && agent.enabled && agent.isOnNavMesh;

        // the agent only takes her where she says, so it never fights the charge and the lunges.
        void SyncAgent()
        {
            if (!agent) return;
            if (Navigating && Flat(agent.nextPosition - transform.position).magnitude < 1.5f)
            {
                if (agent.isOnOffMeshLink) return;
                agent.nextPosition = transform.position;
                if (Busy || wish == Vector3.zero || isBeingMindControlled || !canThink) agent.isStopped = true;
                return;
            }
            if (Time.time < nextPlace) return;
            nextPlace = Time.time + .5f;
            agent.enabled = false;
            if (!NavMesh.SamplePosition(transform.position, out _, 1.5f, Walkable)) return;
            agent.enabled = true;
            nextPath = 0f;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static readonly (string clip, float at, Vector2 damage, float angle, bool knock)[] Melees =
        {
            ("MeleeStab1", .4f, new Vector2(30f, 38f), 50f, false),
            ("Shockwave", 1.6f, new Vector2(60f, 70f), 180f, true),
            ("web_slash", 1.3f, new Vector2(30f, 38f), 50f, false),
        };

        static readonly string[] Stabs = { "MeleeStab1", "MeleeStab2", "SACK_WHACK_ATTACK" };

        // seconds into the clip that each ball leaves, and how long until she may do it again.
        static readonly (string clip, SpitKind kind, float wide, float[] at, Vector2 rest)[] Volleys =
        {
            ("BallSpit", SpitKind.Spit, 300f, new[] { .8f, .8f, .8f, .8f }, new Vector2(5f, 8f)),
            ("BallSpit_3x", SpitKind.Spit, 300f, new[] { .8f, .8f, .8f, 1.9f, 1.9f, 1.9f, 3.5f, 3.5f, 3.5f }, new Vector2(10f, 16f)),
            ("MortarSpit", SpitKind.Bomb, 200f, new[] { 2.2f, 2.2f, 2.2f, 2.2f, 2.2f }, new Vector2(7f, 10f)),
            ("MortarSpit_Rapid", SpitKind.Bomb, 700f, new[] { 1f, 1f, 1f, 1.6f, 1.6f, 1.6f, 2.3f, 2.3f, 2.3f }, new Vector2(10f, 18f)),
        };

        void StartMelee() => StartMelee(Random.Range(0, Melees.Length));

        void StartMelee(int which)
        {
            var melee = Melees[which];
            Sound(attackSounds);
            PlayMove(Move.Melee, which == 0 ? Stabs[Random.Range(0, Stabs.Length)] : melee.clip);
            StartCoroutine(MeleeLands(which));
        }

        IEnumerator MeleeLands(int which)
        {
            var melee = Melees[which];
            yield return new WaitForSeconds(melee.at);
            if (isDead || move != Move.Melee) yield break;
            if (melee.knock) Thump();
            MeleeHit(Random.Range(melee.damage.x, melee.damage.y), melee.angle, melee.knock ? transform.forward * (560f * HU) + Vector3.up * (Random.Range(200f, 280f) * HU) : Vector3.zero);
        }

        void StartRange() => StartRange(barrages ? 3 : Random.Range(0, Volleys.Length));

        void StartRange(int which)
        {
            Sound(attackSounds);
            PlayMove(Move.Range, Volleys[which].clip);
            StartCoroutine(Volley(which));
        }

        IEnumerator Volley(int which)
        {
            var volley = Volleys[which];
            float began = Time.time;
            nextRange = began + volley.at[0] + Random.Range(volley.rest.x, volley.rest.y);
            foreach (float at in volley.at)
            {
                while (Time.time - began < at) yield return null;
                if (isDead || move != Move.Range) yield break;
                Spit(barrages ? SpitKind.Acid : volley.kind, volley.wide);
            }
        }

        // she sheds pools of acid for a while without stopping whatever else she was doing.
        IEnumerator Barrage()
        {
            nextBarrage = Time.time + 19f + 12f * .6f;
            barrageUntil = float.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                yield return new WaitForSeconds(Random.Range(.4f, .8f));
                if (isDead) yield break;
                if (!enemy) continue;
                Spit(SpitKind.Acid, 1100f);
                Spit(SpitKind.Acid, 1100f);
            }
            barrageUntil = Time.time + 2f;
        }

        void StartTaunt()
        {
            nextTaunt = Time.time + Random.Range(8f, 16f);
            if (nextBirth == 0f) nextBirth = Time.time + 3f;
            Sound(TauntSounds);
            PlayMove(Move.Taunt, Random.Range(0, 2) == 0 ? "Taunt" : "Taunt_OnDeath_Laugh");
        }

        // seven seconds on the floor where nothing hurts, then she gets up looking worse and only spits acid.
        IEnumerator Collapse()
        {
            float length = PlayMove(Move.Hurt, "c4a2a_injured");
            faceDirection = Vector3.zero;
            ShowDamage();
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "gonarchhurt", transform.position, Vector3.zero);
            Sound(TauntSounds);
            yield return new WaitForSeconds(.4f);
            Thump();
            yield return new WaitForSeconds(Mathf.Max(0f, length - .4f));
            barrages = true;
            protectedNow = false;
        }

        void ShowDamage()
        {
            var skin = StudioAssets.Material("gonarch_gonarch_dmg1_d");
            if (!skin || !Rig) return;
            foreach (var renderer in Rig.Renderers) if (renderer) renderer.sharedMaterial = skin;
        }

        IEnumerator ChargeAttack()
        {
            nextCharge = Time.time + Random.Range(26f, 30f);
            PlayMove(Move.Charge, "idletoCharge");
            busyUntil = float.MaxValue;
            yield return new WaitForSeconds(.8f);
            Sound(Clips("gonarch_roar_sing1"));
            yield return new WaitForSeconds(1.87f);
            if (isDead) yield break;
            charging = true;
            chargeLanded = false;
            Vector3 way = faceDirection.sqrMagnitude > .01f ? faceDirection.normalized : transform.forward;
            faceDirection = way;
            Play("charge", true);
            float began = Time.time, nextShake = 0f;
            while (Time.time - began < 1.7f && !chargeLanded && !isDead)
            {
                if (Time.time > nextShake)
                {
                    nextShake = Time.time + .45f;
                    Shake(16f, 1f, 2000f);
                }
                if (blockedTime > .25f) break;
                ChargeInto();
                yield return new WaitForFixedUpdate();
            }
            if (isDead) yield break;
            Thump();
            Play("ChargeStop", true);
            charging = false;
            // she keeps sliding, and still flattens whoever is in the way.
            for (float stop = Time.time + animator.SequenceDuration(); Time.time < stop && !isDead;)
            {
                if (!chargeLanded && Time.time - began < 5f && animator.Cycle < .4f) ChargeInto();
                yield return new WaitForFixedUpdate();
            }
            busyUntil = 0f;
        }

        void ChargeInto()
        {
            Vector3 middle = transform.position + transform.forward * (60f * HU);
            foreach (var target in new List<Transform>(Targets()))
            {
                if (Vector3.Distance(FeetOf(target), middle) > ChargeHit || !CanSee(target)) continue;
                chargeLanded = true;
                Hurt(target, Random.Range(70f, 80f), transform.forward * (1000f * HU) + Vector3.up * (400f * HU), DamageType.Crush);
                return;
            }
        }

        void Thump()
        {
            Shake(16f, 1f, 2000f);
            Sound(Clips("gonarch_thump1"));
        }

        void Hurt(Transform target, float damage, Vector3 knock, DamageType type)
        {
            if (target == Player)
            {
                GTHealth.Instance.Damage(damage, type, "Gonarch");
                if (knock != Vector3.zero) GTHealth.Instance.DoLaunch(knock);
                return;
            }
            RetroPlayerTargets.DamageTarget(target, damage, type, "Gonarch", this);
            var npc = target.GetComponentInParent<GNPC>();
            if (knock != Vector3.zero && npc && npc.TryGetComponent<Rigidbody>(out var push) && !push.isKinematic && !npc.isMachineryOrPowerful) push.linearVelocity += knock;
        }

        void MeleeHit(float damage, float angle, Vector3 knock)
        {
            Transform aimed = possessedAim is { } aim ? PossessionAimVictim(aim, MeleeReach + HullWidth) : enemy;
            var mine = body.bounds;
            mine.Encapsulate(transform.position);
            Vector3 origin = aimed ? mine.ClosestPoint(aimed.position) : transform.position + transform.forward;
            float cos = Mathf.Cos(angle * Mathf.Deg2Rad);
            bool hit = false;
            foreach (var target in new List<Transform>(Targets()))
            {
                var npc = target.GetComponentInParent<GNPC>();
                var col = npc ? npc.GetComponentInChildren<Collider>() : null;
                Vector3 closest = col ? col.bounds.ClosestPoint(origin) : target.position;
                if (Vector3.Distance(origin, closest) > MeleeReach) continue;
                Vector3 to = Flat(target.position - transform.position);
                if (angle < 180f && to.sqrMagnitude > .01f && Vector3.Dot(transform.forward, to.normalized) <= cos) continue;
                hit = true;
                Hurt(target, damage, knock, DamageType.Slash);
            }
            Sound(hit ? attackHitSounds : AttackMissSounds);
        }

        // where she aims is off by a random corner of her own space, more sideways the faster she fires.
        void Spit(SpitKind kind, float wide)
        {
            Vector3 goal;
            if (possessedAim is { } aim) goal = PossessionAimPoint(aim, MortarRange);
            else if (enemy) goal = FeetOf(enemy);
            else return;
            bool small = kind == SpitKind.Spit;
            Vector3 miss = small ? new Vector3(Random.Range(-60f, 20f), Random.Range(-wide, wide), Random.Range(20f, 60f))
                : wide > 1000f ? new Vector3(Random.Range(-wide, wide), Random.Range(-wide, wide), Random.Range(-100f, 500f))
                : new Vector3(Random.Range(-300f, 500f), Random.Range(-wide, wide), Random.Range(-300f, 500f));
            Vector3 from = transform.position + Vector3.up * (small ? SpitHeight * .5f : SpitHeight);
            Vector3 velocity = (goal - transform.position - transform.rotation * FromSource(miss)) * (small ? 1.2f : .42f) + Vector3.up * ((small ? 180f : 600f) * HU);
            GonarchSpit.Launch(this, kind, from, velocity, true);
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, "gonarchspit", from, velocity, new Vector3((int)kind, 0f, 0f));
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            if (effect == "gonarchspit") GonarchSpit.Launch(this, (SpitKind)Mathf.Clamp((int)extra.x, 0, 2), point, direction, false);
            else if (effect == "gonarchhurt") ShowDamage();
            else base.ReplayNpcEffect(effect, point, direction, extra);
        }

        bool CanBirth() => Time.time > nextBirth && Babies < babyLimit.GetInt();

        bool TryBirth()
        {
            nextBirth = Time.time + Random.Range(28f, 38f);
            Sound(birthSounds);
            if (PlayMove(Move.Birth, "BebcrabSpawn") <= 0f) return false;
            StartCoroutine(GiveBirth());
            return true;
        }

        static readonly Vector3[] Litter = { new Vector3(-26f, 26f, 10f), new Vector3(26f, -26f, 10f), new Vector3(-26f, 0f, 10f), new Vector3(26f, 0f, 10f) };

        IEnumerator GiveBirth()
        {
            yield return new WaitForSeconds(.9f);
            if (isDead || move != Move.Birth) yield break;
            foreach (var spot in Litter)
                if (Babies < babyLimit.GetInt()) SpawnBaby(transform.position + transform.rotation * FromSource(spot));
        }

        Headcrab SpawnBaby(Vector3 at)
        {
            var baby = Plugin.Instance.SpawnHeadcrab(at, transform.rotation, HeadcrabType.Baby) as Headcrab;
            if (!baby) return null;
            foreach (var theirs in baby.GetComponentsInChildren<Collider>())
                foreach (var mine in GetComponents<Collider>()) Physics.IgnoreCollision(theirs, mine);
            Babies++;
            childrenGonarch.Add(baby);
            baby.onDeathOrDestroyed += () =>
            {
                Babies--;
                childrenGonarch.Remove(baby);
            };
            return baby;
        }

        // where the ground under the four legs and the middle averages out. the foot ik covers the difference.
        bool FindSupport(out float height)
        {
            height = 0f;
            int found = 0;
            for (int i = 0; i < 5; i++)
            {
                Vector3 offset = i == 4 ? Vector3.zero : new Vector3(i % 2 == 0 ? 1.4f : -1.4f, 0f, i < 2 ? 1.4f : -1.4f);
                Vector3 from = transform.position + transform.rotation * offset + Vector3.up * (Step + .3f);
                int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, Step * 2f + .6f, groundLayer, QueryTriggerInteraction.Ignore);
                float top = float.MinValue;
                for (int k = 0; k < count; k++)
                    if (hits[k].normal.y > .6f && hits[k].point.y > top && IsGround(hits[k].collider)) top = hits[k].point.y;
                if (top == float.MinValue) continue;
                height += top;
                found++;
            }
            if (found == 0) return false;
            height /= found;
            return true;
        }

        void Stand(ref Vector3 at)
        {
            // she never leaves the ground on purpose, so once she has it she keeps it, or stepping up onto something would count as flying.
            bool floor = FindSupport(out float height);
            if (!grounded)
            {
                fallSpeed += 600f * HU * Time.deltaTime;
                at.y -= fallSpeed * Time.deltaTime;
            }
            grounded = floor && (grounded || height > at.y - .02f);
            if (!grounded) return;
            fallSpeed = 0f;
            at.y = Mathf.MoveTowards(at.y, height, Mathf.Min(9f, Mathf.Abs(height - at.y) * 12f) * Time.deltaTime);
        }

        // how fast the clip itself carries her right now.
        Vector3 Stride()
        {
            if (!animator || animator.Current == null) return Vector3.zero;
            float at = Mathf.Clamp(animator.Cycle, 0f, .96f), length = animator.SequenceDuration();
            if (length <= 0f || !animator.SequenceMovement(at, at + .04f, out Vector3 delta, out _)) return Vector3.zero;
            return transform.rotation * Flat(delta) * (animator.PlaybackRate / (.04f * length));
        }

        void Turn()
        {
            if (faceDirection.sqrMagnitude < .01f) { yawSpeed = 0f; return; }
            // same top speed, it just eases in and out of it.
            float yaw = Mathf.SmoothDampAngle(transform.eulerAngles.y, Quaternion.LookRotation(faceDirection).eulerAngles.y, ref yawSpeed, .05f, YawSpeed, Time.deltaTime);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        // no rigidbody. the agent carries her, and where there is no navmesh she goes by her own hull.
        void Go()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 was = transform.position, at = was;
            Stand(ref at);
            if (isDead)
            {
                transform.position = at;
                return;
            }
            SyncAgent();
            if (isBeingMindControlled && !Busy)
            {
                transform.position = at;
                return;
            }
            if (!canThink) wish = Vector3.zero;
            else if (!Busy) Steer();
            if (canThink) Turn();
            var velocity = Busy ? Stride() : wish;
            if (velocity.sqrMagnitude > .01f && grounded)
            {
                Vector3 step = Slide(velocity * dt);
                if (Navigating && !agent.isOnOffMeshLink)
                {
                    agent.Move(step);
                    step = Flat(agent.nextPosition - was);
                }
                at += step;
                blockedTime = step.magnitude < velocity.magnitude * dt * .3f ? blockedTime + dt : 0f;
                if (blockedTime > .8f && !Busy)
                {
                    blockedTime = 0f;
                    detourUntil = Time.time + 1.2f;
                    detourSide = Random.value < .5f ? -1f : 1f;
                }
            }
            else blockedTime = 0f;
            transform.position = at;
            Velocity = (at - was) / dt;
        }

        // as far as her hull goes, then along whatever stopped it.
        Vector3 Slide(Vector3 step)
        {
            Vector3 gone = Vector3.zero;
            for (int i = 0; i < 2 && step.sqrMagnitude > .000001f; i++)
            {
                float length = step.magnitude;
                Vector3 way = step / length;
                float clear = Clearance(gone, way, length + .05f, out Vector3 wall, true);
                if (clear >= length + .05f) return gone + step;
                float moved = Mathf.Max(0f, clear - .05f);
                gone += way * moved;
                step = Vector3.ProjectOnPlane(way * (length - moved), Flat(wall).normalized);
            }
            return gone;
        }

        public override void TakeDamage(float damage, DamageType type)
        {
            lastDamage = type;
            base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            lastDamage = type;
            base.TakeDamage(GroupAt(hitPoint) == Shell ? damage * ShellDamage : damage, type, hitPoint, normalHit);
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (isDead || protectedNow || lastDamage is DamageType.Acid or DamageType.NerveGas or DamageType.Radiation) return;
            if (string.Equals(context, "explosion", StringComparison.OrdinalIgnoreCase)) lastDamage = DamageType.Blast;
            base.ApplyDamageAmount(amount, context);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (Time.time > nextPain && currentHealth > 0f)
                nextPain = Time.time + Mathf.Max(.5f, Sound(painSounds));
            // VJ's DamageResponse: hurt with nobody to blame, so turn around and look.
            if (!enemy && !Busy && FindAttacker() is { } attacker)
            {
                enemy = attacker;
                enemySeenAt = FeetOf(attacker);
                enemySeenTime = Time.time;
            }
        }

        Transform FindAttacker()
        {
            Transform best = null;
            float nearest = SightDistance;
            foreach (var target in Targets())
            {
                float distance = Vector3.Distance(transform.position, target.position);
                if (distance >= nearest || !CanSee(target)) continue;
                nearest = distance;
                best = target;
            }
            return best;
        }

        protected override void OnDie()
        {
            wish = Vector3.zero;
            busyUntil = 0f;
            charging = false;
            if (agent) agent.enabled = false;
            if (musicSource) musicSource.Stop();
            if (breathSource) breathSource.Stop();
            DeathSound(deathSounds);
            Play("death", true);
            StartCoroutine(FallApart());
        }

        void DeathSound(AudioClip[] clips) => deathSoundEnds = Mathf.Max(deathSoundEnds, Time.time + Sound(clips, deathSource));

        IEnumerator FallApart()
        {
            yield return new WaitForSeconds(1.5f);
            Thump();
            DeathSound(Clips("gonarch_explode"));
            yield return new WaitForSeconds(.3f);
            Gib();
        }

        // where each piece starts and how hard it may be thrown, forward, right and up.
        static readonly (string model, Vector3 at, Vector2 forward, Vector2 right, Vector2 up)[] Pieces =
        {
            ("Gonarch_ball_gib_01", new Vector3(0, 0, 60), new Vector2(-400, 500), new Vector2(-400, 400), new Vector2(-40, 200)),
            ("Gonarch_ball_gib_02", new Vector3(0, 120, 50), new Vector2(-400, 500), new Vector2(-400, 400), new Vector2(-40, 700)),
            ("Gonarch_ball_gib_03", new Vector3(0, -120, 50), new Vector2(-400, 500), new Vector2(-400, 400), new Vector2(-40, 70)),
            ("Gonarch_carapace_gib_01", new Vector3(0, 130, 50), new Vector2(-100, 100), new Vector2(-100, 100), new Vector2(-40, 700)),
            ("Gonarch_leg_gib_01", new Vector3(44, 110, 60), new Vector2(-500, 400), new Vector2(-440, 440), new Vector2(-40, 700)),
            ("Gonarch_leg_gib_05", new Vector3(-44, -150, 30), new Vector2(-500, 400), new Vector2(-440, 440), new Vector2(-40, 700)),
            ("Gonarch_leg_gib_02", new Vector3(44, 140, 30), new Vector2(-440, 440), new Vector2(-440, 440), new Vector2(-40, 70)),
        };

        static Vector3 FromSource(Vector3 v) => new Vector3(-v.y, v.z, v.x) * HU;

        static Quaternion FromSource(float pitch, float yaw, float roll) =>
            Quaternion.AngleAxis(-yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.right) * Quaternion.AngleAxis(-roll, Vector3.forward);

        public override void Gib()
        {
            if (gibbed) return;
            gibbed = true;
            GPhys.PhysNetwork.PhysNetworking.MarkObjectGibbed(gameObject);
            foreach (var (model, at, forward, right, up) in Pieces)
                SpawnPiece(model, transform.TransformPoint(FromSource(at)), transform.rotation * FromSource(0f, -90f, 0f),
                    (transform.forward * Random.Range(forward.x, forward.y) + transform.right * Random.Range(right.x, right.y) + Vector3.up * Random.Range(up.x, up.y)) * HU);
            foreach (var renderer in GetComponentsInChildren<Renderer>()) renderer.enabled = false;
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
            // she goes before her death sounds are done, so they stay behind without her.
            if (deathSource && deathSoundEnds > Time.time)
            {
                deathSource.transform.SetParent(null, true);
                Destroy(deathSource.gameObject, deathSoundEnds - Time.time + .1f);
            }
            Destroy(gameObject, .001f);
        }

        void SpawnPiece(string model, Vector3 at, Quaternion rotation, Vector3 thrown)
        {
            var face = StudioAssets.Face(model);
            if (face == null) return;
            var piece = new GameObject(model);
            piece.transform.SetPositionAndRotation(at, rotation);
            face.Build(piece.transform);
            var bounds = face.Meshes[0].mesh.bounds;
            foreach (var mesh in face.Meshes) bounds.Encapsulate(mesh.mesh.bounds);
            var box = piece.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size * .8f;
            box.includeLayers = Physics.AllLayers;
            box.excludeLayers = 0;
            foreach (var renderer in piece.GetComponentsInChildren<SkinnedMeshRenderer>()) renderer.localBounds = bounds;
            var chunk = piece.AddComponent<Rigidbody>();
            chunk.mass = 60f;
            chunk.maxDepenetrationVelocity = 2f;
            chunk.linearVelocity = thrown;
            chunk.angularVelocity = Random.insideUnitSphere * 2f;
            SourceEffects.Attach("blood_trail_gib_gonarch", piece.transform);
            GibSystem.AttachProp(piece, chunk);
            // everyone throws their own pieces, so these don't get sent.
            GPhys.PhysNetwork.PhysNetworking.MarkLocalOnly(piece);
            Plugin.Instance.createdObjects.Add(piece);
            Destroy(piece, 90f);
        }

        // possessing her has to work where there is no navmesh, so that moves her by hand.
        protected internal override NavMeshAgent PossessedAgent => null;
        protected internal override float PossessedAttackInterval => .1f;
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => Busy;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => (possessedRun = sprint) ? RunSpeed : WalkSpeed;
        bool possessedRun;

        protected internal override void UpdatePossessedMotion(Vector3 localVelocity)
        {
            if (Busy || isDead) return;
            move = Move.None;
            float speed = localVelocity.magnitude;
            Play(speed < .02f ? "idle" : possessedRun ? "run" : "walk");
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (Busy || isDead) return false;
            if (reload)
            {
                if (barrages || Time.time < nextTaunt) return false;
                StartTaunt();
                return true;
            }
            possessedAim = aim;
            if (Time.time > nextCharge) StartCoroutine(ChargeAttack());
            else StartMelee();
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (Busy || isDead || Time.time < nextRange || Time.time < barrageUntil) return true;
            possessedAim = aim;
            StartRange();
            return true;
        }

        // "SPACE (JUMP): Spawn baby headcrab", and acid once she is in her second phase.
        protected internal override bool TryPossessedJump(Vector3 direction)
        {
            if (Busy || isDead) return false;
            if (!barrages) return CanBirth() && TryBirth();
            if (Time.time < nextBarrage) return false;
            StartCoroutine(Barrage());
            return true;
        }

        protected override void HandleStateChange() { }

        public override string GetCurrentState() => isDead ? "Dead" : Doing;

        public override void HandleForceChangeState(string newState)
        {
            if (isDead) return;
            if (Busy) return;
            switch (newState)
            {
                case "Melee": StartMelee(); break;
                case "Range": StartRange(); break;
                case "Birth": TryBirth(); break;
                case "Taunt": StartTaunt(); break;
                case "Charge": StartCoroutine(ChargeAttack()); break;
            }
        }

        internal enum SpitKind { Spit, Bomb, Acid }

        /// <summary>
        /// The three things she throws: obj_g_range bursts where it lands, npc_vj_objxen sits there and blows up, npc_vj_objxen2 leaves a pool.
        /// Thrown by hand since they fall at Source's gravity, not ours.
        /// </summary>
        public sealed class GonarchSpit : MonoBehaviour
        {
            Gonarch owner;
            SpitKind kind;
            Vector3 velocity;
            bool authoritative, landed;
            float dies, nextBurn, explodes;
            readonly RaycastHit[] hits = new RaycastHit[16];

            internal SpitKind Kind => kind;
            internal bool Landed => landed;

            internal static GonarchSpit Launch(Gonarch owner, SpitKind kind, Vector3 from, Vector3 velocity, bool authoritative)
            {
                var ball = new GameObject("Gonarch" + kind);
                ball.transform.position = from;
                // only the bomb has a body, the rest is all particles.
                if (kind == SpitKind.Bomb) StudioAssets.Face("Gonarch_bomb")?.Build(ball.transform);
                SourceEffects.Attach(kind == SpitKind.Spit ? "gonarch_local" : "mortar_acid_trail", ball.transform);
                var spit = ball.AddComponent<GonarchSpit>();
                spit.owner = owner;
                spit.kind = kind;
                spit.velocity = velocity;
                spit.authoritative = authoritative;
                spit.dies = Time.time + 15f;
                var hiss = ball.AddComponent<AudioSource>();
                hiss.spatialBlend = 1f;
                hiss.loop = true;
                hiss.clip = GSounds.Get(kind == SpitKind.Spit ? "gonarch_acid_idle" : "gonarch_fumer");
                hiss.Play();
                return spit;
            }

            void FixedUpdate()
            {
                if (Time.time > dies)
                {
                    Destroy(gameObject);
                    return;
                }
                if (landed)
                {
                    Sit();
                    return;
                }
                float dt = Time.fixedDeltaTime;
                velocity += Vector3.down * (SourceGravity * dt);
                Vector3 step = velocity * dt;
                int count = Physics.SphereCastNonAlloc(transform.position, 4f * HU, step.normalized, hits, step.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                RaycastHit first = default;
                float nearest = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    if (hits[i].distance >= nearest || (owner && hits[i].transform.IsChildOf(owner.transform)) || hits[i].collider.GetComponentInParent<Headcrab>()) continue;
                    // the big ones only care about ground.
                    if (kind != SpitKind.Spit && hits[i].collider.GetComponentInParent<GNPC>()) continue;
                    nearest = hits[i].distance;
                    first = hits[i];
                }
                if (!first.collider)
                {
                    transform.position += step;
                    return;
                }
                if (nearest > 0f) transform.position = first.point + first.normal * (4f * HU);
                if (kind == SpitKind.Spit) Splash();
                else if (nearest <= 0f || first.normal.y > .7f) Land();
                else velocity = Vector3.ProjectOnPlane(velocity, first.normal) * .5f;
            }

            void Splash()
            {
                SourceEffects.Play("gonarch_spit_explode", transform.position, Quaternion.identity);
                PlayAt("gonarch_acid_splat");
                Burn(120f * HU, Random.Range(28f, 36f), true, false);
                Destroy(gameObject);
            }

            void Land()
            {
                landed = true;
                bool bomb = kind == SpitKind.Bomb;
                PlayAt(bomb ? "gonarch_mortar1" : "gonarch_acid_splat");
                Shake(22f, 400f);
                if (bomb) SourceEffects.Play("mortar_explosion_all", transform.position, Quaternion.identity);
                else SourceEffects.Attach("mortar_acid_all", transform);
                explodes = bomb ? Time.time + 2f : float.MaxValue;
                dies = Time.time + (bomb ? 2.1f : 4f);
            }

            void Sit()
            {
                if (Time.time > explodes)
                {
                    explodes = float.MaxValue;
                    Shake(32f, 500f);
                    PlayAt("gonarch_bomb_explode");
                    Burn(440f * HU, Random.Range(30f, 40f), false, false);
                }
                if (Time.time < nextBurn) return;
                nextBurn = Time.time + .1f;
                if (kind == SpitKind.Bomb) Burn(300f * HU, Random.Range(2f, 3f), false, true);
                else Burn(140f * HU, Random.Range(7f, 10f), false, true);
            }

            void Shake(float amplitude, float radius) =>
                GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(transform.position, amplitude * .36f, 100f, 1f, radius * HU, false);

            void PlayAt(string clip)
            {
                if (GSounds.Get(clip) is { } sound) AudioSource.PlayClipAtPoint(sound, transform.position);
            }

            void Burn(float radius, float damage, bool fades, bool mustSee)
            {
                if (!authoritative || !owner) return;
                Vector3 at = transform.position;
                foreach (var target in new List<Transform>(owner.Targets()))
                {
                    var npc = target.GetComponentInParent<GNPC>();
                    var col = npc ? npc.GetComponentInChildren<Collider>() : null;
                    // a headset is a point, a player is 72 units of person below it.
                    Vector3 closest = col ? col.bounds.ClosestPoint(at) :
                        new Vector3(target.position.x, Mathf.Clamp(at.y, target.position.y - 64f * HU, target.position.y), target.position.z);
                    float distance = Vector3.Distance(closest, at);
                    if (distance > radius) continue;
                    if (mustSee && Physics.Linecast(at + Vector3.up * .2f, closest + Vector3.up * .1f, out var wall, owner.groundLayer, QueryTriggerInteraction.Ignore) && owner.IsGround(wall.collider)) continue;
                    // VJ.ApplyRadiusDamage pads the falloff by 150 units.
                    float dealt = fades ? Mathf.Clamp(damage * (radius - distance + 150f * HU) / radius, damage * .5f, damage) : damage;
                    owner.Hurt(target, dealt, Vector3.zero, DamageType.Acid);
                }
            }
        }
    }
}
