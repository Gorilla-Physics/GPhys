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
using System.IO;
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using GPhys.Types.Studio;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    // npc_advisor_roaming.cpp, the episode three grub that fights back. he hovers, wears your furniture as a shield,
    // throws it at you, spits, and if you stand under him he pulls you up and has a taste.
    // valve's one flew along path_tracks and waited for the map to order an avalanche. here he picks his own spots and his own moment.
    public sealed class Advisor : GNPC, IGPhysObservable
    {
        const float HU = StudioAnimLibrary.HU;
        const int NpcLayer = 18;
        const float ThinkTime = .1f;
        const float AccelRate = 500f;
        const float SourceGravity = 600f;
        const float MaxPhysicsSpeed = 4000f; // vphysics wont let anything go faster than this
        const string Killer = "Advisor";

        static GConsole.ConVar Number(string name, string value, string help) => new GConsole.ConVar(name, value, help);

        public static readonly GConsole.ConVar sk_advisor_roaming_health = Number("sk_advisor_roaming_health", "105", "Advisor health.");
        static readonly GConsole.ConVar sk_advisor_roaming_health_increments = Number("sk_advisor_roaming_health_increments", "15", "How many pieces the Advisor's health comes in. One hit never takes more than one.");
        static readonly GConsole.ConVar sk_advisor_roaming_speed_max = Number("sk_advisor_roaming_speed_max", "4096", "Advisor top speed.");
        static readonly GConsole.ConVar sk_advisor_roaming_enemydist_min = Number("sk_advisor_roaming_enemydist_min", "1024", "How far the Advisor likes to stay from his enemy.");
        static readonly GConsole.ConVar sk_advisor_roaming_levitate_count = Number("sk_advisor_roaming_levitate_count", "10", "How many heavy objects the Advisor holds.");
        static readonly GConsole.ConVar sk_advisor_roaming_levitate_count_small = Number("sk_advisor_roaming_levitate_count_small", "20", "How many small objects the Advisor holds.");
        static readonly GConsole.ConVar sk_advisor_roaming_levitate_count_mass_min = Number("sk_advisor_roaming_levitate_count_mass_min", "10", "Anything over this mass counts as heavy.");
        static readonly GConsole.ConVar sk_advisor_roaming_levitate_mass_min = Number("sk_advisor_roaming_levitate_mass_min", "1", "Lightest object the Advisor picks up.");
        static readonly GConsole.ConVar sk_advisor_roaming_levitate_mass_max = Number("sk_advisor_roaming_levitate_mass_max", "250", "Heaviest object the Advisor picks up.");
        static readonly GConsole.ConVar sk_advisor_roaming_levitate_box = Number("sk_advisor_roaming_levitate_box", "512", "How far to the side the Advisor finds objects.");
        static readonly GConsole.ConVar sk_advisor_roaming_levitate_shield = Number("sk_advisor_roaming_levitate_shield", "30", "Size of the Advisor's shield of junk.");
        static readonly GConsole.ConVar sk_advisor_roaming_levitate_drop_time = Number("sk_advisor_roaming_levitate_drop_time", "8", "How long an explosion knocks the shield out.");
        static readonly GConsole.ConVar sk_advisor_roaming_throw_vel = Number("sk_advisor_roaming_throw_vel", "8000", "How hard the Advisor throws.");
        static readonly GConsole.ConVar sk_advisor_roaming_throw_time_warn = Number("sk_advisor_roaming_throw_time_warn", "0.4", "Warning before a throw.");
        static readonly GConsole.ConVar sk_advisor_roaming_throw_time = Number("sk_advisor_roaming_throw_time", "1", "Rest between throws.");
        static readonly GConsole.ConVar sk_advisor_roaming_throw_acc = Number("sk_advisor_roaming_throw_acc", "2500", "How hard a thrown object steers.");
        static readonly GConsole.ConVar sk_advisor_roaming_dmg_min = Number("sk_advisor_roaming_dmg_min", "20", "Hits under this only take one health.");
        static readonly GConsole.ConVar sk_advisor_roaming_dmg_factor = Number("sk_advisor_roaming_dmg_factor", "0.25", "What gets through of the bigger hits.");
        static readonly GConsole.ConVar sk_advisor_roaming_player_remap_dmg_min = Number("sk_advisor_roaming_player_remap_dmg_min", "5", "Damage from the lightest thrown object.");
        static readonly GConsole.ConVar sk_advisor_roaming_player_remap_dmg_max = Number("sk_advisor_roaming_player_remap_dmg_max", "15", "Damage from the heaviest thrown object.");
        static readonly GConsole.ConVar sk_advisor_roaming_av_vel = Number("sk_advisor_roaming_av_vel", "1000", "Speed of the avalanche.");
        static readonly GConsole.ConVar sk_advisor_roaming_av_acc = Number("sk_advisor_roaming_av_acc", "4000", "How hard the avalanche pushes.");
        static readonly GConsole.ConVar sk_advisor_roaming_av_delaythrow = Number("sk_advisor_roaming_av_delaythrow", "8", "Rest after an avalanche.");
        static readonly GConsole.ConVar sk_advisor_roaming_pull_dist = Number("sk_advisor_roaming_pull_dist", "382", "How close you have to be to get pulled up.");
        static readonly GConsole.ConVar sk_advisor_roaming_pull_height = Number("sk_advisor_roaming_pull_height", "400", "Highest the Advisor can hang and still pull.");
        static readonly GConsole.ConVar sk_advisor_roaming_pull_vel = Number("sk_advisor_roaming_pull_vel", "150", "How fast he reels you in.");
        static readonly GConsole.ConVar sk_advisor_roaming_pull_timeout = Number("sk_advisor_roaming_pull_timeout", "4", "How long he tries.");
        static readonly GConsole.ConVar sk_advisor_roaming_pull_suck_dist = Number("sk_advisor_roaming_pull_suck_dist", "200", "How close to the mouth he starts feeding.");
        static readonly GConsole.ConVar sk_advisor_roaming_pull_delay_succ = Number("sk_advisor_roaming_pull_delay_succ", "15", "Rest after a pull.");
        static readonly GConsole.ConVar sk_advisor_roaming_pull_delay_fail = Number("sk_advisor_roaming_pull_delay_fail", "5", "Rest after a pull that never started.");
        static readonly GConsole.ConVar sk_advisor_roaming_pull_tongue_len = Number("sk_advisor_roaming_pull_tongue_len", "50", "How far his tongue goes.");
        static readonly GConsole.ConVar sk_advisor_roaming_dmgc_interval = Number("sk_advisor_roaming_dmgc_interval", "5", "Seconds of damage he remembers.");
        static readonly GConsole.ConVar sk_advisor_roaming_dmgc_threshold = Number("sk_advisor_roaming_dmgc_threshold", "8", "Damage in that time that makes him back off.");
        static readonly GConsole.ConVar sk_advisor_roaming_dmgc_invuln = Number("sk_advisor_roaming_dmgc_invuln", "3", "How long nothing hurts him when he backs off.");
        static readonly GConsole.ConVar sk_advisor_roaming_dmgc_comeback = Number("sk_advisor_roaming_dmgc_comeback", "10", "How long before he comes back.");
        static readonly GConsole.ConVar sk_advisor_roaming_dmgc_retreat_speed = Number("sk_advisor_roaming_dmgc_retreat_speed", "512", "How fast he backs off.");
        static readonly GConsole.ConVar sk_advisor_spit_grenade_gravity = Number("sk_advisor_spit_grenade_gravity", "200", "Gravity on the Advisor's spit.");
        static readonly GConsole.ConVar sk_advisor_spit_grenade_velocity = Number("sk_advisor_spit_grenade_velocity", "800", "Speed of the Advisor's spit.");

        enum ThrowStage { Clear, MoveOut, Throw }
        enum AvalancheStage { None, Descending, Warning, Shockwave }
        enum PullStage { None, Pulling, Suck }

        sealed class Held
        {
            public Rigidbody body;
            public float radius, thrownAt = -1f, homeUntil;
            public bool exploitable, spent;
            public Vector3 last;
            public readonly HashSet<Transform> struck = new HashSet<Transform>();
            public CollisionDetectionMode detection;
            public SourceParticleEffectHandle glow;
        }

        // the particle player is internal, this keeps the null checks in one place.
        sealed class SourceParticleEffectHandle
        {
            readonly Maps.Source.SourceParticleEffect effect;
            SourceParticleEffectHandle(Maps.Source.SourceParticleEffect effect) => this.effect = effect;
            internal static SourceParticleEffectHandle Between(string name, Transform from, Transform to)
            {
                if (!from || !to || SourceEffects.Play(name, from.position, from.rotation) is not { } made) return null;
                made.Follow(0, from, true);
                made.Follow(1, to, true);
                return new SourceParticleEffectHandle(made);
            }
            internal static SourceParticleEffectHandle On(string name, Transform to) =>
                to && SourceEffects.Attach(name, to) is { } made ? new SourceParticleEffectHandle(made) : null;
            internal void Stop() => effect.Stop();
        }

        public override string NpcClass => "Combine";
        public StudioAnimator animator;
        public StudioRig Rig { get; private set; }

        Rigidbody rb;
        SphereCollider hull;
        AudioSource voice, noise;
        Transform mouth, head, beamEnd;
        HL2FXLibrary.SmokeTrail smoke;

        Transform enemy;
        bool enemyVisible, dying;
        float enemySeenAt = -100f, nextThink, nextPing, nextSeeSound, nextSpeak, spawnedAt;

        Vector3 desired, faceDirection, wantedSpot;
        float nextSpot, thrust, thinkLeft, retreatUntil;
        Vector3 angles, angularVelocity, angularAcceleration, impulse; // pitch, yaw, roll. roll is source's, right side down.
        Vector3? possessedAim;

        readonly List<Held> held = new List<Held>();
        readonly List<Held> volley = new List<Held>();
        readonly List<Transform> victims = new List<Transform>();
        static readonly Collider[] found = new Collider[512];
        float nextLevitate, shieldDownUntil;
        ThrowStage throwStage;
        float throwAt, throwReady;
        AvalancheStage avalanche;
        float avalancheUntil, avalancheFront, nextAvalanche;
        float nextSpit;
        PullStage pull;
        float pullUntil, nextPull, tongue, tongueTime, nextHurtPlayer, hurtPlayerTaken;
        GNPC pulledNpc;
        bool pulledPlayer, playerWasInVehicle, victimThinkingWasOff, victimAgentWasOn, victimWasKinematic;
        int playerLayers;
        Quaternion playerRotation;
        SourceParticleEffectHandle beam, shieldGlow;

        readonly List<(float at, float amount)> hurts = new List<(float, float)>();
        float invulnerableUntil, nextPain;
        DamageType lastType;

        // what he is doing with his body. the model has no pose parameters, so these get bent in after the clip.
        float busyUntil, flexHorizontal, flexVertical, armAccel, armSway;
        Vector3 tailLag;
        Transform[] neckBones, tailBones, tongueBones, leftArm, rightArm;
        float[] tongueLengths;

        internal int HeldCount => held.Count;
        internal bool Pulling => pull != PullStage.None;
        internal bool ShieldUp => held.Count > 0 && Time.time >= shieldDownUntil;
        internal Vector3 Velocity => velocity;
        internal Transform Enemy => enemy;
        Vector3 velocity;

        public override Vector3 GetHullMins() => Vector3.one * (-64f * HU);
        public override Vector3 GetHullMaxs() => Vector3.one * (64f * HU);
        public override Vector3 WorldSpaceCenter() => transform.position;
        public override Vector3 GetAbsOrigin() => transform.position;
        public override Vector3 EyePosition() => head ? head.position : transform.position + transform.forward * (60f * HU);
        public override Color GetBloodColor() => new Color(.9f, .92f, .8f);
        public override bool CanBleed => true;

        protected override void Start()
        {
            maxHealth = sk_advisor_roaming_health.GetFloat();
            deathCreatesRagdoll = false;
            isCombine = true;
            isMachineryOrPowerful = true;
            Spawn();
            base.Start();
            spawnedAt = Time.time;
            nextSpit = Time.time + 10f;
            nextPull = Time.time + Random.Range(1f, 2f);
            nextAvalanche = Time.time + Random.Range(20f, 30f);
            nextSpeak = Time.time + Random.Range(3f, 7f);
            angles = new Vector3(0f, transform.eulerAngles.y, 0f);
            desired = wantedSpot = transform.position;
            faceDirection = transform.forward;
            OneShot("wake");
        }

        void Spawn()
        {
            rb = GetComponent<Rigidbody>();
            if (!rb) rb = gameObject.AddComponent<Rigidbody>();
            rb.mass = 1000f;
            rb.useGravity = false;
            rb.linearDamping = rb.angularDamping = 0f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            hull = gameObject.AddComponent<SphereCollider>();
            hull.radius = 48f * HU;

            voice = MakeSource(100f);
            noise = MakeSource(80f);
            beamEnd = new GameObject("advisor beam end").transform;

            var face = StudioAssets.Face("AdvisorFace");
            var library = StudioAssets.Library("AdvisorAnims");
            if (face == null || library == null)
            {
                Log.Error("[Advisor] AdvisorFace or AdvisorAnims isnt in the bundle, rebuild it. have fun with an invisible grub.");
                return;
            }
            Rig = face.Build(transform);
            animator = Rig.gameObject.AddComponent<StudioAnimator>();
            animator.Init(library, Rig);
            animator.FootIK = false;
            animator.PoseBuilt += BendBody;
            head = Rig.Bone("advisor.head");
            foreach (var box in Rig.Face.Hitboxes)
            {
                var part = new GameObject("hitbox") { layer = NpcLayer };
                part.transform.SetParent(Rig.Bones[box.bone], false);
                var col = part.AddComponent<BoxCollider>();
                col.center = (box.min + box.max) * .5f;
                col.size = box.max - box.min;
                col.excludeLayers = ~0; // shots only, the hull does the bumping
            }
            foreach (var renderer in Rig.Renderers)
                if (renderer) renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * (420f * HU));
            foreach (var a in Rig.Face.Attachments)
            {
                if (!string.Equals(a.name, "attach_mouth", StringComparison.OrdinalIgnoreCase)) continue;
                mouth = new GameObject("mouth").transform;
                mouth.SetParent(Rig.Bones[a.bone], false);
                Rig.Attachment(a.name, out var at, out var turn);
                mouth.SetPositionAndRotation(at, turn);
            }
            if (!mouth) mouth = head ? head : transform;
            neckBones = Bones("neck1", "neck2", "head");
            tailBones = Bones("tail1", "tail2");
            leftArm = Bones("l_shoulder", "l_up_arm");
            rightArm = Bones("r_shoulder", "r_up_arm");
            tongueBones = Bones("tongue_1", "tongue_2", "tongue_3", "tongue_4", "tongue_5", "tongue_6", "tongue_7", "tongue_8", "tongue_9", "tongue_10");
            tongueLengths = new float[tongueBones.Length];
            for (int i = 1; i < tongueBones.Length; i++) tongueLengths[i] = Mathf.Max(.001f, Vector3.Distance(tongueBones[i].position, tongueBones[i - 1].position));
        }

        Transform[] Bones(params string[] names) => Array.FindAll(Array.ConvertAll(names, n => Rig.Bone("advisor." + n)), b => b);

        AudioSource MakeSource(float db)
        {
            var source = gameObject.AddEmitter();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 3f;
            source.maxDistance = Mathf.Max(60f, CombineTurrets.SoundLevelRadius(db) * HU);
            return source;
        }

        void Say(string clip, float volume = 1f, float pitch = 1f, bool tell = true)
        {
            var sound = GSounds.Get(clip);
            if (sound)
            {
                var source = clip.Contains("headvx") || clip.Contains("scream") || clip.Contains("speak") || clip.Contains("pain") ? voice : noise;
                source.pitch = pitch;
                source.PlayOneShot(sound, volume);
            }
            if (tell && !IsNetworkReplica) PhysNetworking.PublishNpcVoice(this, clip, pitch);
        }

        internal override void ReplayNpcVoice(string token, float value) => Say(token, 1f, Mathf.Clamp(value, .5f, 2f), false);

        void BlastSound() => Say("advisorheadvx0" + Random.Range(1, 7), 1f, Random.Range(.9f, 1.1f));
        void Speak() => Say("advisor_screenvx0" + Random.Range(1, 9), .8f);

        // ---- thinking ----

        protected override void Think() { }

        protected override void Update()
        {
            base.Update();
            if (isDead) return;
            if (!IsNetworkReplica && Time.time >= nextThink)
            {
                nextThink = Time.time + ThinkTime;
                if (canThink || isBeingMindControlled) NPCThink();
                else if (Pulling) PullDrop();
            }
            UpdateAnimation();
            UpdateEffects();
        }

        void NPCThink()
        {
            if (!isBeingMindControlled)
            {
                possessedAim = null;
                GatherEnemy();
                Ping();
            }
            if (Time.time >= nextLevitate) LevitateUpdate();
            ThrowUpdate();
            AvalancheUpdate();
            if (!isBeingMindControlled) SpitUpdate();
            PullUpdate();
            if (isBeingMindControlled) return;
            UpdateDesiredPosition();
            UpdateFacing();
        }

        void GatherEnemy()
        {
            Transform best = null;
            float nearest = float.MaxValue;
            // omniscient, like valve's. he knows where you are, he just prefers the ones he can see.
            foreach (var target in CombineTurrets.Candidates(this))
            {
                if (!CombineTurrets.Hostile(this, target)) continue;
                float distance = Vector3.Distance(target.position, transform.position);
                if (distance > 8192f * HU) continue;
                if (target == enemy) distance *= .7f;
                if (!Sees(target)) distance += 2048f * HU;
                if (distance >= nearest) continue;
                nearest = distance;
                best = target;
            }
            if (best != enemy)
            {
                if (Pulling) PullDrop();
                enemy = best;
                nextSpot = 0f;
            }
            enemyVisible = enemy && Sees(enemy);
            if (!enemyVisible) return;
            if (Time.time - enemySeenAt > 3f && Time.time >= nextSeeSound)
            {
                nextSeeSound = Time.time + 5f;
                Say("see_enemy");
            }
            enemySeenAt = Time.time;
        }

        static readonly RaycastHit[] sightHits = new RaycastHit[64];
        readonly HashSet<Rigidbody> heldBodies = new HashSet<Rigidbody>();

        // his own shield hangs right in his face, so he looks past whatever he is holding.
        bool Sees(Transform target)
        {
            Vector3 from = EyePosition(), to = CombineTurrets.BodyTarget(target) - from;
            heldBodies.Clear();
            foreach (var item in held) if (item.body) heldBodies.Add(item.body);
            int count = Physics.RaycastNonAlloc(from, to.normalized, sightHits, to.magnitude, ~LayerMask.GetMask("Ignore Raycast", "Gorilla Trigger"), QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Collider block = null;
            for (int i = 0; i < count; i++)
            {
                var hit = sightHits[i];
                if (!hit.collider || hit.distance >= nearest || hit.transform.IsChildOf(transform) || hit.rigidbody && heldBodies.Contains(hit.rigidbody)) continue;
                nearest = hit.distance;
                block = hit.collider;
            }
            return !block || block.transform.IsChildOf(target) || AGrunt.HitTarget(block) == target || block.transform.root == target.root;
        }

        void Ping()
        {
            if (Time.time >= nextSpeak && enemy)
            {
                nextSpeak = Time.time + Random.Range(6f, 12f);
                Speak();
            }
            if (Time.time < nextPing || enemyVisible) return;
            nextPing = Time.time + 3f;
            Say(enemy ? "ping_search" : "ping_patrol");
        }

        static float Height(Vector3 at) => AirPatrol.GroundBelow(at, AirPatrol.DefaultMask, out float floor) ? at.y - floor : 0f;

        static Vector3 Level(Vector3 v) => new Vector3(v.x, 0f, v.z);

        Vector3 EnemyFeet() => !enemy ? transform.position : enemy.GetComponentInParent<GNPC>() is { } npc ? npc.transform.position : enemy.position - Vector3.up * (64f * HU);

        // a spot in the air instead of a path_track. mostly well back, sometimes right over your head because he is hungry.
        void PickSpot()
        {
            nextSpot = Time.time + Random.Range(4f, 7f);
            Vector3 around = enemy ? enemy.position : transform.position;
            bool hungry = enemy && Time.time >= nextPull && Time.time - spawnedAt > 6f && CanPull(enemy) && Random.value < .5f;
            float keep = sk_advisor_roaming_enemydist_min.GetFloat() * HU;
            Vector3 best = transform.position;
            float score = float.MinValue;
            for (int i = 0; i < 12; i++)
            {
                float distance = hungry ? Random.Range(.35f, .75f) * sk_advisor_roaming_pull_dist.GetFloat() * HU : enemy ? keep * Random.Range(.6f, 1.05f) : Random.Range(200f, 900f) * HU;
                float turn = Random.Range(0f, 360f);
                // short hops around you look a lot better than flying straight across.
                if (enemy && !hungry) turn = Quaternion.LookRotation(Level(transform.position - around) + Vector3.forward * .001f).eulerAngles.y + Random.Range(-100f, 100f);
                Vector3 spot = around + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * distance;
                spot.y = around.y + 300f * HU;
                spot = AirPatrol.ClampToBand(spot, 150f * HU, Random.Range(260f, 380f) * HU, AirPatrol.DefaultMask);
                float value = Random.value;
                if (AirPatrol.Reachable(transform.position, spot, hull.radius, AirPatrol.DefaultMask, transform)) value += 2f;
                if (enemy && !Physics.Linecast(spot, enemy.position, AirPatrol.DefaultMask, QueryTriggerInteraction.Ignore)) value += 1.5f;
                if (value <= score) continue;
                score = value;
                best = spot;
            }
            wantedSpot = best;
        }

        void UpdateDesiredPosition()
        {
            if (avalanche is AvalancheStage.Descending or AvalancheStage.Warning or AvalancheStage.Shockwave) return; // he already picked the floor
            if (Pulling && enemy)
            {
                Vector3 reach = Level(mouth.position - transform.position);
                desired = Level(enemy.position) - reach + Vector3.up * transform.position.y;
                return;
            }
            if (Time.time < retreatUntil)
            {
                desired = wantedSpot;
                return;
            }
            if (Time.time >= nextSpot || (Vector3.Distance(transform.position, wantedSpot) < 128f * HU && nextSpot - Time.time > 3f && !enemyVisible && enemy)) PickSpot();
            desired = AirPatrol.AvoidTerrain(transform, velocity, wantedSpot, 120f * HU, hull.radius, AirPatrol.DefaultMask);
        }

        void UpdateFacing()
        {
            if (enemy && Time.time - enemySeenAt < 5f) faceDirection = Level(enemy.position - transform.position);
            else if (Level(desired - transform.position).magnitude > 96f * HU) faceDirection = Level(desired - transform.position);
        }

        // ---- flying ----

        float MaxSpeed => Time.time < retreatUntil ? sk_advisor_roaming_dmgc_retreat_speed.GetFloat() : sk_advisor_roaming_speed_max.GetFloat();

        public override void FixedUpdate()
        {
            if (isDead) return;
            if (HoldsNetworkedFlight(rb))
            {
                return;
            }
            if (rb.isKinematic) rb.isKinematic = false;
            if (!isBeingMindControlled) FlyStep(Time.fixedDeltaTime);
            SimulateHeld(Time.fixedDeltaTime);
            SimulatePull(Time.fixedDeltaTime);
        }

        void FlyStep(float dt)
        {
            velocity = rb.linearVelocity; // walls get a say
            thinkLeft -= dt;
            if (thinkLeft <= 0f)
            {
                thinkLeft += ThinkTime;
                if (thinkLeft < 0f) thinkLeft = ThinkTime;
                Flight();
            }
            velocity += impulse * (dt / ThinkTime);
            angles += angularVelocity * dt;
            angles.y = Mathf.Repeat(angles.y, 360f);
            angles.x = Mathf.Clamp(angles.x, -60f, 75f);
            angles.z = Mathf.Clamp(angles.z, -60f, 60f);
            rb.linearVelocity = velocity;
            rb.MoveRotation(Facing);
        }

        Quaternion Facing => Quaternion.Euler(angles.x, angles.y, -angles.z);

        // CNPC_CombineAdvisorRoaming::Flight. he is a helicopter without the helicopter: leans toward where he wants to go and pushes along his own up.
        void Flight()
        {
            Vector3 forward = Facing * Vector3.forward, right = Facing * Vector3.right, up = Facing * Vector3.up;
            Vector3 speed = velocity / HU;
            float reach = Mathf.Min(speed.magnitude + AccelRate, MaxSpeed);
            Vector3 delta = Vector3.ClampMagnitude((desired - transform.position) / HU, reach);
            Vector3 accel = 2f * (delta - speed);
            accel.y += 384f;
            accel += AvoidWalls();
            accel.y = Mathf.Clamp(accel.y, 384f * .2f, 384f * 2f);

            Vector3 goalUp = accel.normalized;
            float goalPitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(Vector3.Dot(forward, goalUp), -1f, 1f)) * Mathf.Rad2Deg, -45f, 60f);
            float goalRoll = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(Vector3.Dot(right, goalUp), -1f, 1f)) * Mathf.Rad2Deg, -45f, 45f);
            float goalYaw = faceDirection.sqrMagnitude > .0001f ? Mathf.Atan2(faceDirection.x, faceDirection.z) * Mathf.Rad2Deg : angles.y;

            const float dt = .6f;
            var goal = new Vector3(Mathf.DeltaAngle(angles.x, goalPitch), Mathf.DeltaAngle(angles.y, goalYaw), Mathf.DeltaAngle(angles.z, goalRoll));
            Vector3 wanted = 2f * (goal - angularVelocity * dt) / (dt * dt);
            wanted = new Vector3(Mathf.Clamp(wanted.x, -300f, 300f), Mathf.Clamp(wanted.y, -120f, 120f), Mathf.Clamp(wanted.z, -300f, 300f));
            for (int i = 0; i < 3; i++)
                angularAcceleration[i] += Mathf.Clamp((wanted[i] - angularAcceleration[i]) / .1f, -1000f, 1000f) * .1f;

            velocity -= right * (Vector3.Dot(velocity, right) * .04f);
            velocity *= .995f;
            angularVelocity += angularAcceleration * .1f;
            angularVelocity.y = Mathf.Clamp(angularVelocity.y, -120f, 120f);

            thrust = thrust * .8f + (accel.y + Mathf.Abs(accel.x) * .1f + Mathf.Abs(accel.z) * .1f) * .1f * .2f;
            Vector3 push = thrust * up;
            push.y -= 38.4f;
            impulse = push * HU;

            Vector3 travel = Level(speed.normalized), pushing = Level(push.normalized);
            armAccel = Mathf.MoveTowards(armAccel, SplineRemap(thrust * Vector3.Dot(travel, pushing)), .5f);
            armSway = Mathf.MoveTowards(armSway, SplineRemap(thrust * Vector3.Dot(travel, Level(right))), .5f);
        }

        static float SplineRemap(float value)
        {
            float t = Mathf.Clamp01((value + 60f) / 120f);
            return Mathf.Lerp(-1f, 1f, 3f * t * t - 2f * t * t * t);
        }

        // maps have no npc_avoidance spheres in them, so feel for the wall instead. same 350 units.
        Vector3 AvoidWalls()
        {
            const float feel = 350f;
            if (velocity.sqrMagnitude < .05f || !Physics.SphereCast(transform.position, hull.radius * .8f, velocity.normalized, out var hit, feel * HU, AirPatrol.DefaultMask, QueryTriggerInteraction.Ignore)) return Vector3.zero;
            if (hit.collider.transform.IsChildOf(transform) || (hit.rigidbody && !hit.rigidbody.isKinematic)) return Vector3.zero;
            return hit.normal * (2f * AccelRate * (1f - hit.distance / (feel * HU)));
        }

        // ---- wearing the furniture ----

        bool LevitateFilter(Rigidbody body)
        {
            if (!body || body == rb || body.isKinematic || body.mass < sk_advisor_roaming_levitate_mass_min.GetFloat() || body.mass > sk_advisor_roaming_levitate_mass_max.GetFloat()) return false;
            // no gravity means a gun has it, or it flies by itself.
            if (!body.useGravity || body.constraints == RigidbodyConstraints.FreezeAll) return false;
            if (body.GetComponentInParent<GNPC>() || body.GetComponentInParent<GVehicle>() || body.GetComponentInParent<Ragdoll>() || body.GetComponentInParent<VRRig>() || body.TryGetComponent<Joint>(out _)) return false;
            if (GTPlayer.Instance && body.transform.IsChildOf(GTPlayer.Instance.transform)) return false;
            if (GorillaTagger.Instance && body.transform.IsChildOf(GorillaTagger.Instance.transform)) return false;
            return !body.TryGetComponent<NetworkedObject>(out var net) || net.isMine;
        }

        void LevitateUpdate()
        {
            nextLevitate = Time.time + .3f;
            for (int i = held.Count - 1; i >= 0; i--)
                if (!held[i].body || (held[i].thrownAt < 0f && !LevitateFilter(held[i].body))) Release(held[i]);
            if (Time.time < shieldDownUntil) return;

            float side = sk_advisor_roaming_levitate_box.GetFloat() * HU;
            int count = Physics.OverlapBoxNonAlloc(transform.position, new Vector3(side, 4096f * HU, side), found, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            int heavy = 0, small = 0;
            float line = sk_advisor_roaming_levitate_count_mass_min.GetFloat();
            foreach (var h in held) if (h.body.mass > line) heavy++; else small++;
            bool grabbed = false;
            for (int i = 0; i < count; i++)
            {
                var body = found[i].attachedRigidbody;
                if (!LevitateFilter(body) || held.Exists(h => h.body == body)) continue;
                bool grenade = body.GetComponent<HL2Grenade>(); // yours. he always wants those.
                if (!grenade && (body.mass > line ? heavy >= sk_advisor_roaming_levitate_count.GetInt() : small >= sk_advisor_roaming_levitate_count_small.GetInt())) continue;
                if (body.mass > line) heavy++; else small++;
                var bounds = found[i].bounds;
                held.Add(new Held { body = body, radius = Mathf.Clamp(bounds.extents.magnitude, .1f, 2f), exploitable = grenade, last = body.position, detection = body.collisionDetectionMode });
                body.WakeUp();
                grabbed = true;
            }
            Array.Clear(found, 0, count);
            if (grabbed && shieldGlow == null) Say("advisor_shieldup");
        }

        void Release(Held item)
        {
            held.Remove(item);
            volley.Remove(item);
            item.glow?.Stop();
            item.glow = null;
            if (item.body) item.body.collisionDetectionMode = item.detection;
        }

        void LevitateStop(float seconds)
        {
            shieldDownUntil = Mathf.Max(shieldDownUntil, Time.time + seconds);
            if (held.Count > 0) Say("advisor_shielddown");
            for (int i = held.Count - 1; i >= 0; i--) Release(held[i]);
            throwStage = ThrowStage.Clear;
        }

        // CAdvisorRoamingLevitate::Simulate in shield mode. everything wants to be between him and you, give or take.
        void SimulateHeld(float dt)
        {
            Vector3 me = transform.position, target = ThrowTarget(), toEnemy = target - me;
            Vector3 dir = toEnemy.sqrMagnitude > .01f ? toEnemy.normalized : transform.forward;
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized, top = Vector3.Cross(dir, side);
            float floor = AirPatrol.GroundBelow(me, AirPatrol.DefaultMask, out float ground) ? ground : me.y - 300f * HU;
            Vector3 gravity = -Physics.gravity;
            if (avalanche == AvalancheStage.Shockwave) avalancheFront += sk_advisor_roaming_av_vel.GetFloat() * HU * dt;

            for (int i = held.Count - 1; i >= 0; i--)
            {
                var item = held[i];
                if (!item.body) { Release(item); continue; }
                var body = item.body;
                Vector3 pos = body.worldCenterOfMass;
                Vector3? pull = null;
                if (item.thrownAt >= 0f)
                {
                    Strike(item, pos, dt);
                    if (Time.time - item.thrownAt > 3f || body.linearVelocity.magnitude < 60f * HU && Time.time - item.thrownAt > .3f) { Release(item); continue; }
                    // SIM_NOTHING once it is close. what happens next is between you and the filing cabinet.
                    if (Vector3.Distance(pos, target) < 128f * HU) item.spent = true;
                    if (!item.spent && body.linearVelocity.magnitude > 1000f * HU) pull = (target - pos).normalized * (sk_advisor_roaming_throw_acc.GetFloat() * HU);
                }
                else if (avalanche == AvalancheStage.Shockwave)
                {
                    Vector3 flat = Level(toEnemy).normalized;
                    Strike(item, pos, dt);
                    if (Vector3.Distance(pos, target) > 128f * HU && Vector3.Dot(flat, pos - me) < avalancheFront)
                        pull = flat * (sk_advisor_roaming_av_acc.GetFloat() * HU) + gravity;
                }
                else if (volley.Contains(item))
                {
                    body.linearVelocity = dir * (200f * HU);
                    pull = gravity;
                }
                else
                {
                    float size = sk_advisor_roaming_levitate_shield.GetFloat(), close = 1f, k = .003f;
                    if (item.exploitable) { size /= 4f; close = .75f; k *= 2f; }
                    Vector3 drift = Random.insideUnitSphere * (item.exploitable ? size / 100f : size);
                    Vector3 spot = me + dir * (250f * close * HU) + velocity * .1f + ((drift.x + size) * dir + drift.y * side + drift.z * top) * HU;
                    Vector3 to = spot - pos;
                    float distance = to.magnitude / HU, height = (pos.y - floor) / HU, strength = 400f;
                    if (height > 128f && distance > size) strength *= Mathf.Pow(2f, Mathf.Min(3f, (height - 128f) * k + (distance - size) * k));
                    pull = to.normalized * (strength * HU) + gravity;
                    // vphysics air drag. without it they orbit him like moons.
                    body.linearVelocity *= 1f - Mathf.Clamp01(.6f * dt);
                    // no poltergeist hits while it is only floating.
                    foreach (var other in held)
                        if (other != item && other.body && body.mass > 10f && other.thrownAt < 0f)
                        {
                            Vector3 apart = other.body.worldCenterOfMass - pos;
                            float gap = apart.magnitude;
                            if (gap < 50f * HU + item.radius && gap > .01f) other.body.AddForce(apart / gap * (300f * HU * (1f - gap / (50f * HU + item.radius))), ForceMode.Acceleration);
                        }
                }
                if (pull is not { } force) { item.last = pos; continue; }
                body.AddForce(force, ForceMode.Acceleration);
                float far = Level(pos - me).magnitude / HU;
                float fall = Mathf.Clamp01(1f - (far - 150f) / 362f);
                float spin = Mathf.Lerp(35f, 400f, Random.value) * fall * Mathf.Deg2Rad;
                if (body.angularVelocity.magnitude < 3f) body.AddTorque(new Vector3(spin, 0f, -spin), ForceMode.Acceleration);
                item.last = pos;
            }
        }

        // ---- throwing it ----

        Vector3 ThrowTarget()
        {
            if (possessedAim.HasValue) return possessedAim.Value;
            if (!enemy) return transform.position + transform.forward * (512f * HU);
            Vector3 at = CombineTurrets.BodyTarget(enemy);
            // looking the other way? then the first ones go past your ears instead of into your back.
            if (throwStage == ThrowStage.Clear || !CombineTurrets.IsPlayer(enemy)) return at;
            Vector3 toMe = Level(transform.position - at).normalized;
            if (Vector3.Dot(Level(enemy.forward).normalized, toMe) < -.5f)
                at += Vector3.up * (120f * HU) + Vector3.Cross(Vector3.up, toMe) * (missSide * 70f * HU);
            return at;
        }
        float missSide = 1f;

        bool OtherAttack(bool throwing = false, bool falling = false, bool sucking = false) =>
            (!throwing && throwStage != ThrowStage.Clear) || (!falling && avalanche != AvalancheStage.None) || (!sucking && Pulling);

        void ThrowUpdate()
        {
            switch (throwStage)
            {
                case ThrowStage.Clear:
                    if (isBeingMindControlled || !enemy || !enemyVisible || Time.time < throwReady || Time.time < retreatUntil || OtherAttack(throwing: true)) return;
                    FindObjects();
                    if (volley.Count == 0) { throwReady = Time.time + .5f; return; }
                    StartThrow();
                    break;
                case ThrowStage.MoveOut:
                    MoveObjectsOutOfWay();
                    if (Time.time < throwAt) return;
                    PerformThrow();
                    throwStage = ThrowStage.Throw;
                    throwAt = Time.time + .5f;
                    break;
                case ThrowStage.Throw:
                    if (Time.time < throwAt) return;
                    throwStage = ThrowStage.Clear;
                    throwReady = Time.time + sk_advisor_roaming_throw_time.GetFloat();
                    break;
            }
        }

        void FindObjects()
        {
            volley.Clear();
            Vector3 eyes = enemy.position;
            var picks = new List<Held>();
            foreach (var item in held)
                if (item.body && item.thrownAt < 0f && !item.exploitable && item.body.worldCenterOfMass.y - eyes.y >= 32f * HU) picks.Add(item);
            // one of each weight, heaviest first, and never two from the same place.
            picks.Sort((a, b) => b.body.mass.CompareTo(a.body.mass));
            foreach (var pick in picks)
            {
                if (volley.Count >= 3) break;
                if (volley.FindAll(v => (v.body.worldCenterOfMass - pick.body.worldCenterOfMass).magnitude < 64f * HU).Count > 1) continue;
                if (volley.FindAll(v => Mathf.Abs(v.body.mass - pick.body.mass) < 200f).Count > 1) continue;
                volley.Add(pick);
            }
        }

        void StartThrow()
        {
            missSide = Random.value < .5f ? -1f : 1f;
            throwStage = ThrowStage.MoveOut;
            throwAt = Time.time + sk_advisor_roaming_throw_time_warn.GetFloat() * 2f;
            foreach (var item in volley)
            {
                item.glow = SourceParticleEffectHandle.Between("Advisor_Psychic_Beam", head ? head : transform, item.body.transform);
                PhysNetworking.PublishNpcEffect(this, "advisorbeam", transform.position, item.body.worldCenterOfMass - transform.position, new Vector3(throwAt - Time.time, 0f, 0f));
            }
            Say(Random.value < .5f ? "advisor_charge1" : "advisor_charge4", .8f);
            OneShot("throw", 2.4f);
        }

        void MoveObjectsOutOfWay()
        {
            volley.RemoveAll(v => !v.body);
            Vector3 dir = (ThrowTarget() - transform.position).normalized;
            foreach (var going in volley)
                foreach (var item in held)
                {
                    if (!item.body || volley.Contains(item) || item.thrownAt >= 0f) continue;
                    Vector3 off = item.body.worldCenterOfMass - going.body.worldCenterOfMass;
                    if (Vector3.Dot(off, dir) < 0f) continue;
                    Vector3 away = Vector3.ProjectOnPlane(off, dir);
                    if (away.magnitude < going.radius + item.radius) item.body.linearVelocity += (away.sqrMagnitude > .0001f ? away.normalized : Vector3.up) * (300f * HU);
                }
        }

        void PerformThrow()
        {
            Vector3 at = ThrowTarget();
            if (enemy && !possessedAim.HasValue) at += EnemyVelocity() * Mathf.Min(.9f, Vector3.Distance(at, transform.position) / (MaxPhysicsSpeed * HU));
            foreach (var item in volley)
            {
                if (!item.body) continue;
                item.glow?.Stop();
                item.glow = null;
                item.thrownAt = Time.time;
                item.last = item.body.worldCenterOfMass;
                item.struck.Clear();
                item.body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                item.body.linearVelocity = (at - item.last).normalized * (Mathf.Min(sk_advisor_roaming_throw_vel.GetFloat(), MaxPhysicsSpeed) * HU);
                Say("advisor_blast1", .7f, Random.Range(.95f, 1.1f));
            }
            volley.Clear();
            BlastSound();
            Shove(at);
        }

        void Shove(Vector3 at)
        {
            PushEffect("Advisor_Psychic_Shove", at);
            PhysNetworking.PublishNpcEffect(this, "advisorshove", transform.position, at - transform.position);
        }

        void PushEffect(string name, Vector3 at)
        {
            Vector3 from = head ? head.position : transform.position, to = at - from;
            if (to.sqrMagnitude > .01f) SourceEffects.Play(name, from, Quaternion.LookRotation(to))?.Pin(1, at, Quaternion.LookRotation(to));
        }

        Vector3 EnemyVelocity()
        {
            if (enemy == GlobalGorillaTransform) return GTPlayer.Instance ? GTPlayer.Instance.AveragedVelocity : Vector3.zero;
            var npc = enemy ? enemy.GetComponentInParent<GNPC>() : null;
            if (npc && npc.TryGetComponent<NavMeshAgent>(out var agent) && agent.enabled) return agent.velocity;
            return npc && npc.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic ? body.linearVelocity : Vector3.zero;
        }

        // gorilla bodies dont always collide with props, so sweep for whoever is in the way.
        void Strike(Held item, Vector3 pos, float dt)
        {
            float speed = item.body.linearVelocity.magnitude;
            if (speed < 150f * HU) return;
            victims.Clear();
            victims.AddRange(CombineTurrets.Candidates(this));
            foreach (var victim in victims)
            {
                if (!victim || item.struck.Contains(victim) || !CombineTurrets.Hostile(this, victim)) continue;
                Vector3 centre = CombineTurrets.BodyTarget(victim), along = pos - item.last;
                float t = along.sqrMagnitude > .0001f ? Mathf.Clamp01(Vector3.Dot(centre - item.last, along) / along.sqrMagnitude) : 0f;
                if (Vector3.Distance(item.last + along * t, centre) > item.radius + .35f) continue;
                item.struck.Add(victim);
                if (CombineTurrets.IsPlayer(victim)) HurtPlayer(victim, item);
                else RetroPlayerTargets.DamageTarget(victim, ImpactDamage(item.body.mass, speed / HU), DamageType.Crush, Killer, this);
                Say("advisor_blast6", .6f);
            }
        }

        // gDefaultNPCImpactDamageTable
        static float ImpactDamage(float mass, float speed)
        {
            float damage = speed >= 1000f ? 500f : speed >= 500f ? 100f : speed >= 350f ? 50f : speed >= 250f ? 10f : 5f;
            return mass < 5f ? Mathf.Min(damage, 10f) : damage;
        }

        void HurtPlayer(Transform victim, Held item)
        {
            float damage = Mathf.Lerp(sk_advisor_roaming_player_remap_dmg_min.GetFloat(), sk_advisor_roaming_player_remap_dmg_max.GetFloat(), item.body.mass / 200f);
            bool behind = Vector3.Dot(Level(victim.forward).normalized, Level(item.last - victim.position).normalized) < 0f;
            if (behind) damage *= .5f;
            if (victim != GlobalGorillaTransform)
            {
                RetroPlayerTargets.DamageRemote(victim, damage, Killer, this, DamageType.Crush);
                return;
            }
            if (!GTHealth.Instance) return;
            // never more than fifteen in a fifth of a second, and he wont kill you from behind. what a gentleman.
            if (Time.time >= nextHurtPlayer) { nextHurtPlayer = Time.time + .2f; hurtPlayerTaken = 0f; }
            damage = Mathf.Min(damage, sk_advisor_roaming_player_remap_dmg_max.GetFloat() - hurtPlayerTaken);
            if (behind) damage = Mathf.Min(damage, GTHealth.Instance.currentHealth - 1f);
            if (damage <= 0f) return;
            hurtPlayerTaken += damage;
            GTHealth.Instance.Damage(damage, DamageType.Crush, Killer);
        }

        // ---- the avalanche: down to the floor, scream, and everything he had goes at you at once ----

        void AvalancheUpdate()
        {
            switch (avalanche)
            {
                case AvalancheStage.None:
                    if (isBeingMindControlled || Time.time < nextAvalanche || !enemy || !enemyVisible || Time.time < retreatUntil || OtherAttack(falling: true)) return;
                    if (held.Count < 3 || !AvalanchePrepare()) { nextAvalanche = Time.time + 3f; return; }
                    break;
                case AvalancheStage.Descending:
                    if (Mathf.Abs(transform.position.y - desired.y) > 96f * HU && Time.time < avalancheUntil) return;
                    avalanche = AvalancheStage.Warning;
                    avalancheUntil = Time.time + .3f;
                    OneShot("scream");
                    Say("advisor_scream");
                    break;
                case AvalancheStage.Warning:
                    if (Time.time < avalancheUntil) return;
                    avalanche = AvalancheStage.Shockwave;
                    avalancheFront = 0f;
                    foreach (var item in held) item.struck.Clear();
                    BlastSound();
                    PushEffect("Advisor_Psychic_Blast", ThrowTarget());
                    PhysNetworking.PublishNpcEffect(this, "advisorblast", transform.position, ThrowTarget() - transform.position);
                    GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(transform.position, 10f, 100f, 1f, 1500f * HU, false);
                    break;
                case AvalancheStage.Shockwave:
                    if (avalancheFront < Vector3.Distance(ThrowTarget(), transform.position) * 1.2f) return;
                    AvalancheFinished();
                    break;
            }
        }

        bool AvalanchePrepare()
        {
            if (!AirPatrol.GroundBelow(transform.position, AirPatrol.DefaultMask, out float floor) || transform.position.y - floor > 2048f * HU) return false;
            Vector3 low = new Vector3(transform.position.x, floor + 64f * HU, transform.position.z), to = ThrowTarget();
            if (Physics.Raycast(low, to - low, out var wall, Vector3.Distance(low, to) * .8f, AirPatrol.DefaultMask, QueryTriggerInteraction.Ignore) &&
                !(wall.rigidbody && !wall.rigidbody.isKinematic)) return false;
            avalanche = AvalancheStage.Descending;
            avalancheUntil = Time.time + 3f;
            desired = low + Vector3.up * (32f * HU);
            Say(Random.value < .5f ? "advisor_charge1" : "advisor_charge4");
            return true;
        }

        void AvalancheFinished()
        {
            for (int i = held.Count - 1; i >= 0; i--) Release(held[i]);
            avalanche = AvalancheStage.None;
            nextLevitate = Time.time + 1f;
            throwReady = Time.time + sk_advisor_roaming_av_delaythrow.GetFloat();
            nextAvalanche = Time.time + Random.Range(20f, 35f);
            nextSpot = 0f;
        }

        // ---- spit ----

        void SpitUpdate()
        {
            if (Time.time < nextSpit || !enemy || !enemyVisible || Time.time < retreatUntil || OtherAttack()) return;
            SpitThrow(CombineTurrets.BodyTarget(enemy));
        }

        bool SpitThrow(Vector3 target)
        {
            Vector3 from = mouth.position;
            nextSpit = Time.time + Vector3.Distance(from, target) / (sk_advisor_spit_grenade_velocity.GetFloat() * HU) + Random.Range(.5f, 2.5f);
            float speed = sk_advisor_spit_grenade_velocity.GetFloat() * HU;
            if (!Toss(from, target, speed, out var toss) && !Toss(from, target, speed * 2f, out toss)) return false;
            for (int i = 0; i < 6; i++)
            {
                int size = i == 0 ? 3 : Random.Range(1, 3);
                Vector3 way = i == 0 ? toss : (toss.normalized + Random.insideUnitSphere * .05f).normalized * (toss.magnitude * Random.Range(.85f, 1.1f));
                Loogie(size, from, way);
                PhysNetworking.PublishNpcEffect(this, "advisorspit", from, way, new Vector3(size, 0f, 0f));
            }
            Say("antlion_shoot" + Random.Range(1, 4), .9f, Random.Range(.7f, .85f));
            OneShot("taste", 2.2f);
            return true;
        }

        void Loogie(int size, Vector3 from, Vector3 way)
        {
            var spit = Antlion.LionSpit.SpawnSpit(size, from, way, this);
            if (!spit) return;
            spit.gravity = sk_advisor_spit_grenade_gravity.GetFloat();
            spit.attacker = Killer;
        }

        // VecCheckThrowTolerance with his own gravity.
        static bool Toss(Vector3 from, Vector3 to, float speed, out Vector3 toss)
        {
            float time = Mathf.Max(.05f, Vector3.Distance(from, to) / speed), gravity = sk_advisor_spit_grenade_gravity.GetFloat() * HU;
            toss = (to - from) / time + Vector3.up * (gravity * time * .5f);
            Vector3 top = (from + to) * .5f + Vector3.up * (.5f * gravity * (time * .5f) * (time * .5f));
            return !Physics.Linecast(from, top, AirPatrol.DefaultMask, QueryTriggerInteraction.Ignore) &&
                (!Physics.Linecast(top, to, out var hit, AirPatrol.DefaultMask, QueryTriggerInteraction.Ignore) || Vector3.Distance(hit.point, to) < 120f * HU);
        }

        // ---- come here ----

        bool CanPull(Transform target)
        {
            if (!target) return false;
            if (target == GlobalGorillaTransform) return !Barnacle.isABarnacleAttackingAlready && !GPhysGorTag.isInVehicle && !NpcPossession.Active;
            var npc = target.GetComponentInParent<GNPC>();
            return npc && !npc.IsDead && !npc.IsNetworkReplica && !npc.IsBarnacleCaptive && !npc.isMachineryOrPowerful && !npc.isBeingMindControlled; // somebody elses gorilla is not ours to move
        }

        bool PullCheckCondition() => CanPull(enemy) && enemyVisible && Height(transform.position) <= sk_advisor_roaming_pull_height.GetFloat() * HU &&
            enemy.position.y < transform.position.y && Level(enemy.position - transform.position).magnitude <= sk_advisor_roaming_pull_dist.GetFloat() * HU;

        void PullUpdate()
        {
            switch (pull)
            {
                case PullStage.None:
                    if (isBeingMindControlled || Time.time < nextPull) return;
                    if (Time.time < retreatUntil || Time.time - spawnedAt < 4f || OtherAttack(sucking: true) || !PullCheckCondition()) { nextPull = Time.time + Random.Range(.5f, 1f); return; }
                    PullPrepare();
                    break;
                case PullStage.Pulling:
                    if (!enemy || Time.time > pullUntil || !CombineTurrets.IsAlive(enemy)) { PullDrop(); return; }
                    if (Vector3.Distance(mouth.position, enemy.position) > sk_advisor_roaming_pull_suck_dist.GetFloat() * HU) return;
                    pull = PullStage.Suck;
                    break;
                case PullStage.Suck:
                    if (!enemy || !CombineTurrets.IsAlive(enemy)) { PullDrop(); return; }
                    if (tongue < sk_advisor_roaming_pull_tongue_len.GetFloat() || Vector3.Distance(mouth.position, enemy.position) > 70f * HU && Time.time < pullUntil + 1f) return;
                    Feed();
                    PullDrop();
                    break;
            }
        }

        void PullPrepare()
        {
            pull = PullStage.Pulling;
            tongue = 12f;
            tongueTime = 0f;
            pulledPlayer = enemy == GlobalGorillaTransform;
            pulledNpc = pulledPlayer ? null : enemy.GetComponentInParent<GNPC>();
            if (pulledPlayer) HoldPlayer();
            else HoldNpc();
            float timeout = sk_advisor_roaming_pull_timeout.GetFloat();
            pullUntil = Time.time + timeout;
            LevitateStop(timeout + 2f);
            if (pulledPlayer) GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(enemy.position, 16f, 150f, 3f, 512f * HU, true); // valve asks for 1000 and the engine caps it at 16
            Say("gunship_explode2", .7f);
            OneShot("feed_start", 1.4f);
        }

        void HoldPlayer()
        {
            playerWasInVehicle = GPhysGorTag.isInVehicle;
            GPhysGorTag.isInVehicle = true;
            var p = GTPlayer.Instance;
            if (!p) return;
            playerRotation = p.turnParent ? p.turnParent.transform.rotation : Quaternion.identity;
            playerLayers = p.locomotionEnabledLayers;
            p.locomotionEnabledLayers = 0;
            EZBHaptic.GPhysHaptics.PlayNPCHaptic("barnacle", "grab");
        }

        void HoldNpc()
        {
            victimThinkingWasOff = pulledNpc.disableThinking;
            pulledNpc.disableThinking = true;
            pulledNpc.IsBarnacleCaptive = true;
            victimAgentWasOn = pulledNpc.TryGetComponent<NavMeshAgent>(out var agent) && agent.enabled;
            if (agent) agent.enabled = false;
            if (!pulledNpc.TryGetComponent<Rigidbody>(out var body)) return;
            victimWasKinematic = body.isKinematic;
            body.isKinematic = true;
        }

        void SimulatePull(float dt)
        {
            if (!Pulling || !enemy) return;
            tongueTime += dt;
            tongue += 3.8f * tongueTime * dt; // valve adds speed * total time every tick, so it creeps out and then lunges
            if (pull == PullStage.Pulling && tongue > 35f) tongue = 12f;

            Vector3 eyes = enemy.position, goal = mouth.position - Vector3.up * (12f * HU);
            Vector3 next = Vector3.MoveTowards(eyes, goal, sk_advisor_roaming_pull_vel.GetFloat() * HU * dt), step = next - eyes;
            if (step.sqrMagnitude > 0f && Physics.SphereCast(eyes, 12f * HU, step.normalized, out var wall, step.magnitude + .02f, AirPatrol.DefaultMask, QueryTriggerInteraction.Ignore) &&
                !wall.collider.transform.IsChildOf(enemy.root) && !wall.collider.transform.IsChildOf(transform) && !(wall.rigidbody && !wall.rigidbody.isKinematic))
                step = Vector3.ProjectOnPlane(step, wall.normal);
            if (pulledPlayer)
            {
                var p = GTPlayer.Instance;
                if (!p) return;
                Vector3 at = p.transform.position + step;
                p.transform.position = at;
                p.lastHeadPosition = eyes + step;
                if (p.turnParent) p.turnParent.transform.rotation = playerRotation;
                if (GTHealth.Instance) GTHealth.Instance.DoLaunch(Vector3.zero);
            }
            else if (pulledNpc) pulledNpc.transform.position += step;
        }

        // half of whatever you have left. technically you can survive this forever.
        void Feed()
        {
            Vector3 at = enemy.position;
            if (pulledPlayer)
            {
                if (GTHealth.Instance) GTHealth.Instance.Damage(GTHealth.Instance.currentHealth * .5f, DamageType.Shock, Killer);
            }
            else if (pulledNpc) RetroPlayerTargets.DamageTarget(pulledNpc.transform, pulledNpc.GetHealthPercentage() * pulledNpc.maxHealth * .5f, DamageType.Shock, Killer, this);
            BloodSystem.SplashBlood(at, .6f, null);
            PhysNetworking.PublishNpcEffect(this, "advisorfeed", at, Vector3.up);
        }

        void PullDrop(bool success = true)
        {
            if (!Pulling) return;
            pull = PullStage.None;
            tongue = 0f;
            nextPull = Time.time + (success ? sk_advisor_roaming_pull_delay_succ : sk_advisor_roaming_pull_delay_fail).GetFloat();
            nextSpit = Mathf.Max(nextSpit, Time.time + 10f);
            throwReady = Time.time + sk_advisor_roaming_throw_time.GetFloat();
            nextSpot = 0f;
            if (pulledPlayer)
            {
                GPhysGorTag.isInVehicle = playerWasInVehicle;
                var p = GTPlayer.Instance;
                if (p)
                {
                    p.locomotionEnabledLayers = playerLayers;
                    if (p.turnParent) p.turnParent.transform.rotation = playerRotation;
                }
            }
            if (pulledNpc) StartFall(pulledNpc);
            pulledPlayer = false;
            pulledNpc = null;
            if (!isDead) OneShot("feed_end", 1.3f);
        }

        void StartFall(GNPC npc)
        {
            var fall = npc.gameObject.AddComponent<AdvisorDrop>();
            fall.Init(npc, victimThinkingWasOff, victimAgentWasOn, victimWasKinematic);
        }

        // npcs dont know how to fall, so somebody has to do it for them.
        sealed class AdvisorDrop : MonoBehaviour
        {
            GNPC npc;
            bool thinkingWasOff, agentWasOn, wasKinematic;
            float speed, began;

            internal void Init(GNPC who, bool thinking, bool agent, bool kinematic)
            {
                npc = who;
                thinkingWasOff = thinking;
                agentWasOn = agent;
                wasKinematic = kinematic;
                began = Time.time;
            }

            void FixedUpdate()
            {
                if (!npc || npc.IsDead) { Land(); return; }
                speed += SourceGravity * HU * Time.fixedDeltaTime;
                float drop = speed * Time.fixedDeltaTime;
                Vector3 feet = transform.position;
                if (AirPatrol.GroundBelow(feet, AirPatrol.DefaultMask, out float floor, transform) && feet.y - drop <= floor)
                {
                    transform.position = new Vector3(feet.x, floor, feet.z);
                    float hit = speed / HU;
                    Land();
                    // sv_falldamage: safe under 526, dead at 922
                    if (hit > 526.5f && npc && !npc.IsDead) npc.TakeDamage((hit - 526.5f) * (100f / (922.5f - 526.5f)), DamageType.Fall, Killer);
                    return;
                }
                transform.position = feet + Vector3.down * drop;
                if (Time.time - began > 6f) Land();
            }

            void Land()
            {
                if (npc)
                {
                    npc.IsBarnacleCaptive = false;
                    npc.disableThinking = thinkingWasOff;
                    if (npc.TryGetComponent<Rigidbody>(out var body)) body.isKinematic = wasKinematic;
                    if (agentWasOn && !npc.IsDead && npc.TryGetComponent<NavMeshAgent>(out var agent) && NavMesh.SamplePosition(transform.position, out var near, 1f, NavMesh.AllAreas))
                    {
                        agent.enabled = true;
                        agent.Warp(near.position);
                    }
                }
                Destroy(this);
            }
        }

        // ---- getting hurt ----

        public override void TakeDamage(float damage, DamageType type)
        {
            lastType = type;
            base.TakeDamage(damage, type);
            lastType = DamageType.Normal;
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            lastType = type;
            if (!isDead && !IsNetworkReplica && damage > 0f) SourceEffects.Play("blood_spurt_synth_01", hitPoint, normalHit.sqrMagnitude > 0f ? Quaternion.LookRotation(normalHit) : Quaternion.identity);
            base.TakeDamage(damage, type, hitPoint, normalHit);
            lastType = DamageType.Normal;
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (isDead) return;
            if (amount <= 0f || Time.time < invulnerableUntil || lastAttacker == Killer) return;
            bool blast = lastType == DamageType.Blast || ExplosionLibrary.LastBlast is var (where, frame) && frame == Time.frameCount && Vector3.Distance(where, transform.position) < 12f;
            // anything he does with his mouth full, he stops doing.
            if (Pulling) PullDrop();
            if (blast && held.Count > 0)
            {
                // the junk eats the first one, and then he hasnt got any junk.
                LevitateStop(sk_advisor_roaming_levitate_drop_time.GetFloat());
                if (avalanche != AvalancheStage.None) { avalanche = AvalancheStage.None; nextAvalanche = Time.time + 15f; }
                Stun();
                return;
            }
            float damage = amount < sk_advisor_roaming_dmg_min.GetFloat() ? 1f : Mathf.Min(amount * sk_advisor_roaming_dmg_factor.GetFloat(), maxHealth / Mathf.Max(1f, sk_advisor_roaming_health_increments.GetFloat()));
            if (blast)
            {
                damage = 8f;
                Vector3 from = ExplosionLibrary.LastBlast.frame == Time.frameCount ? ExplosionLibrary.LastBlast.at : ThrowTarget();
                if (rb && !rb.isKinematic) rb.linearVelocity += (transform.position - from).normalized * (200f * HU);
            }
            base.ApplyDamageAmount(damage, context);
            if (isDead) return;
            Pain(damage);
            RecordDamage(damage);
        }

        void Pain(float damage)
        {
            if (animator && !animator.IsPlayingGesture(animator.LookupSequence("flinch"))) animator.AddGesture(animator.LookupSequence("flinch"));
            if (Time.time < nextPain) return;
            nextPain = Time.time + Random.Range(1.5f, 3f);
            Say("gunship_pain");
            if (damage >= 7f && !Busy) OneShot("pain");
        }

        void Stun()
        {
            Say("advisor_scream", 1f, 1.15f);
            OneShot("stun", 1f, 2.6f);
        }

        void RecordDamage(float damage)
        {
            float now = Time.time;
            hurts.RemoveAll(h => now - h.at > sk_advisor_roaming_dmgc_interval.GetFloat());
            hurts.Add((now, damage));
            float total = 0f;
            foreach (var h in hurts) total += h.amount;
            if (total < sk_advisor_roaming_dmgc_threshold.GetFloat()) return;
            hurts.Clear();
            // enough of that. shield back up, three seconds of nothing hurting, and off he goes.
            shieldDownUntil = 0f;
            nextLevitate = 0f;
            invulnerableUntil = now + sk_advisor_roaming_dmgc_invuln.GetFloat();
            if (isBeingMindControlled || avalanche != AvalancheStage.None) return;
            Retreat();
        }

        void Retreat()
        {
            retreatUntil = Time.time + sk_advisor_roaming_dmgc_comeback.GetFloat();
            Vector3 from = enemy ? enemy.position : transform.position - transform.forward;
            Vector3 best = transform.position;
            float score = float.MinValue;
            for (int i = 0; i < 12; i++)
            {
                Vector3 spot = transform.position + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * (Random.Range(700f, 1400f) * HU);
                spot = AirPatrol.ClampToBand(spot + Vector3.up * (250f * HU), 200f * HU, 800f * HU, AirPatrol.DefaultMask);
                float value = Vector3.Distance(spot, from) * HU;
                if (AirPatrol.Reachable(transform.position, spot, hull.radius, AirPatrol.DefaultMask, transform)) value += 100f;
                if (value <= score) continue;
                score = value;
                best = spot;
            }
            wantedSpot = desired = best;
            nextSpot = retreatUntil;
            if (Time.time >= busyUntil) OneShot("dash", 1.2f);
        }

        protected override void OnDestroy()
        {
            if (Pulling) PullDrop();
            for (int i = held.Count - 1; i >= 0; i--) Release(held[i]);
            shieldGlow?.Stop();
            beam?.Stop();
            smoke?.Remove();
            if (beamEnd) Destroy(beamEnd.gameObject);
            base.OnDestroy();
        }

        // ---- looking alive ----

        bool Busy => Time.time < busyUntil;

        void OneShot(string clip, float rate = 1f, float seconds = 0f)
        {
            if (!animator || !animator.SetSequence(clip, true)) return;
            animator.PlaybackRate = rate;
            busyUntil = Time.time + (seconds > 0f ? seconds : animator.SequenceDuration() / rate) - .15f;
        }

        void UpdateAnimation()
        {
            if (!animator || IsNetworkReplica) return;
            if (Busy) return;
            float speed = velocity.magnitude / HU;
            string current = animator.Current?.name;
            string clip = Pulling ? "feed" : Time.time < shieldDownUntil && Time.time - enemySeenAt < 1f && held.Count == 0 && speed < 120f ? "idle"
                : speed > (current == "fly" ? 170f : 260f) ? "fly" : held.Count > 0 ? "levitate" : enemy && !enemyVisible ? "search" : "idle";
            animator.SetSequence(clip);
            animator.PlaybackRate = clip == "fly" ? Mathf.Clamp(speed / 350f, .8f, 1.6f) : 1f;
        }

        void UpdateEffects()
        {
            if (!Rig) return;
            bool shield = IsNetworkReplica ? replicaShield : held.Count > 0;
            if (shield && shieldGlow == null) shieldGlow = SourceParticleEffectHandle.On("Advisor_Psychic_Shield_Idle", head ? head : transform);
            else if (!shield && shieldGlow != null) { shieldGlow.Stop(); shieldGlow = null; }

            bool pulling = IsNetworkReplica ? replicaPull : Pulling;
            if (pulling)
            {
                beamEnd.position = IsNetworkReplica ? transform.position + replicaTarget : enemy ? enemy.position : beamEnd.position;
                beam ??= SourceParticleEffectHandle.Between("Advisor_Psychic_Beam", mouth, beamEnd); // Advisor_Pull_Beam never shipped
            }
            else if (beam != null) { beam.Stop(); beam = null; }

            bool smoking = currentHealth < maxHealth * .5f || (IsNetworkReplica && replicaSmoke);
            if (smoking && smoke == null && HL2FXLibrary.Ready) smoke = MakeSmoke(transform, 24f, .2f);
            else if (!smoking && smoke != null) { smoke.Remove(); smoke = null; }
        }

        static HL2FXLibrary.SmokeTrail MakeSmoke(Transform on, float size, float opacity)
        {
            var trail = HL2FXLibrary.Instance.CreateSmokeTrail(on);
            if (trail == null) return null;
            trail.spawnRate = 48f;
            trail.particleLifetime = 2.5f;
            trail.startSize = size;
            trail.endSize = 128f;
            trail.spawnRadius = 4f;
            trail.minSpeed = 8f;
            trail.maxSpeed = 64f;
            trail.opacity = opacity;
            trail.SetLifetime(-1f);
            return trail;
        }

        // flex_horz, flex_vert, arm_accel, arm_sway and tongue_length were pose parameters on a model that never left valve. do it by hand.
        void BendBody()
        {
            float dt = Time.deltaTime;
            MoveHead(dt);
            Vector3 up = transform.up, right = transform.right, forward = transform.forward;
            for (int i = 0; i < neckBones.Length; i++)
            {
                float share = 1f / neckBones.Length;
                neckBones[i].rotation = Quaternion.AngleAxis(flexHorizontal * share, up) * Quaternion.AngleAxis(flexVertical * share, right) * neckBones[i].rotation;
            }

            var spin = IsNetworkReplica ? Vector3.zero : angularVelocity;
            tailLag = Vector3.Lerp(tailLag, new Vector3(Mathf.Clamp(-spin.x * .3f, -20f, 20f), Mathf.Clamp(-spin.y * .35f, -28f, 28f), Mathf.Clamp(spin.z * .15f, -10f, 10f)), 1f - Mathf.Exp(-4f * dt));
            float wave = Mathf.Sin(Time.time * 1.7f) * 3f;
            foreach (var bone in tailBones)
                bone.rotation = Quaternion.AngleAxis(-tailLag.y * .5f + wave, up) * Quaternion.AngleAxis(-tailLag.x * .5f, right) * bone.rotation;

            Swing(leftArm, armAccel, armSway, right, forward);
            Swing(rightArm, armAccel, armSway, right, forward);
            BendTongue();
        }

        static void Swing(Transform[] arm, float accel, float sway, Vector3 right, Vector3 forward)
        {
            foreach (var bone in arm)
                bone.rotation = Quaternion.AngleAxis(accel * 9f, right) * Quaternion.AngleAxis(-sway * 8f, forward) * bone.rotation;
        }

        void MoveHead(float dt)
        {
            if (IsNetworkReplica) return;
            float horizontal = 0f, vertical = 0f;
            Vector3 look = possessedAim ?? (enemy ? CombineTurrets.BodyTarget(enemy) : transform.position + transform.forward);
            Vector3 to = look - (mouth ? mouth.position : transform.position);
            if (pull == PullStage.None && (enemy || possessedAim.HasValue) && Vector3.Dot(to.normalized, transform.forward) > .3f)
            {
                Vector3 local = transform.InverseTransformDirection(to.normalized);
                horizontal = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg * .9f, -45f, 45f);
                vertical = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg * .9f, -40f, 40f);
            }
            else if (pull == PullStage.None)
            {
                horizontal = Mathf.Clamp(angularVelocity.y * .3f, -30f, 30f);
                vertical = Mathf.Clamp(angularVelocity.x * .3f, -20f, 20f);
            }
            // five degrees a think
            flexHorizontal = Mathf.MoveTowards(flexHorizontal, horizontal, 50f * dt);
            flexVertical = Mathf.MoveTowards(flexVertical, vertical, 50f * dt);
        }

        void BendTongue()
        {
            float length = IsNetworkReplica ? replicaTongue : tongue;
            if (length <= 0f || tongueBones.Length < 2) return;
            Vector3 root = tongueBones[0].position;
            Vector3 to = beamEnd.position - root;
            if (to.sqrMagnitude < .0001f) return;
            float natural = 0f;
            foreach (float part in tongueLengths) natural += part;
            float stretch = Mathf.Min(length * HU, to.magnitude) / natural;
            Vector3 way = Vector3.Slerp(mouth.forward, to.normalized, .85f), side = Vector3.Cross(way, Vector3.up).normalized;
            Vector3 at = root;
            var spots = new Vector3[tongueBones.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                if (i > 0) at += way * (tongueLengths[i] * stretch);
                float t = i / (float)(spots.Length - 1);
                spots[i] = at + (side * Mathf.Sin(Time.time * 7f + t * 5f) + Vector3.up * Mathf.Cos(Time.time * 5f + t * 4f)) * (t * (1f - t * .5f) * 3f * HU);
            }
            for (int i = 0; i < tongueBones.Length; i++)
            {
                tongueBones[i].position = spots[i];
                if (i == tongueBones.Length - 1) break;
                Vector3 now = tongueBones[i + 1].position - tongueBones[i].position;
                if (now.sqrMagnitude > 1e-8f) tongueBones[i].rotation = Quaternion.FromToRotation(now, spots[i + 1] - spots[i]) * tongueBones[i].rotation;
            }
        }

        // ---- dying ----

        static readonly (string bone, string joint, float mass)[] CorpseParts =
        {
            ("body", null, 60f), ("tail1", "body", 14f), ("tail2", "tail1", 8f), ("neck1", "body", 12f), ("head", "neck1", 12f),
            ("l_up_arm", "body", 6f), ("l_low_arm", "l_up_arm", 5f), ("l_hand", "l_low_arm", 3f),
            ("r_up_arm", "body", 6f), ("r_low_arm", "r_up_arm", 5f), ("r_hand", "r_low_arm", 3f),
        };

        protected override void OnDie()
        {
            if (Pulling) PullDrop();
            for (int i = held.Count - 1; i >= 0; i--) Release(held[i]);
            shieldGlow?.Stop();
            shieldGlow = null;
            smoke?.Remove();
            smoke = null;
            if (!Rig) { Destroy(gameObject); return; }
            Vector3 speed = Vector3.ClampMagnitude(velocity, 700f * HU);
            var corpse = MakeCorpse(speed);
            corpse.AddComponent<AdvisorCrash>().Begin();
            Destroy(gameObject);
        }

        GameObject MakeCorpse(Vector3 speed)
        {
            var rig = Rig;
            var corpse = rig.gameObject;
            corpse.name = "Advisor_Ragdoll";
            corpse.transform.SetParent(null, true);
            if (animator) { animator.PoseBuilt -= BendBody; animator.enabled = false; Destroy(animator); }
            foreach (var old in corpse.GetComponentsInChildren<BoxCollider>()) { old.enabled = false; Destroy(old.gameObject); }
            var bodies = new Dictionary<string, Rigidbody>();
            foreach (var (name, joint, mass) in CorpseParts)
            {
                var bone = rig.Bone("advisor." + name);
                if (!bone) continue;
                int index = Array.IndexOf(rig.Bones, bone);
                bool boxed = false;
                foreach (var box in rig.Face.Hitboxes)
                {
                    if (box.bone != index) continue;
                    var col = bone.gameObject.AddComponent<BoxCollider>();
                    col.center = (box.min + box.max) * .5f;
                    col.size = (box.max - box.min) * .85f;
                    boxed = true;
                    break;
                }
                if (!boxed) bone.gameObject.AddComponent<SphereCollider>().radius = 9f * HU;
                var body = bone.gameObject.AddComponent<Rigidbody>();
                body.mass = mass;
                body.linearVelocity = speed;
                body.angularDamping = .5f;
                bodies[name] = body;
                if (joint == null || !bodies.TryGetValue(joint, out var parent)) continue;
                var hinge = bone.gameObject.AddComponent<CharacterJoint>();
                hinge.connectedBody = parent;
                hinge.lowTwistLimit = new SoftJointLimit { limit = -20f };
                hinge.highTwistLimit = new SoftJointLimit { limit = 20f };
                hinge.swing1Limit = hinge.swing2Limit = new SoftJointLimit { limit = name.Contains("arm") || name.Contains("hand") ? 45f : 22f };
                hinge.enableProjection = true;
            }
            corpse.AddComponent<Ragdoll>().Initialize();
            PhysNetworking.MarkLocalOnly(corpse);
            Plugin.Instance.createdObjects.Add(corpse);
            if (bodies.TryGetValue("body", out var middle)) middle.AddTorque(Random.onUnitSphere * 3f, ForceMode.VelocityChange);
            return corpse;
        }

        // BeginDestruct, then SelfDestruct. he comes down smoking, pops for three seconds, and then really pops.
        sealed class AdvisorCrash : MonoBehaviour
        {
            HL2FXLibrary.SmokeTrail trail;
            Transform middle;

            internal void Begin()
            {
                middle = transform.childCount > 0 && GetComponentInChildren<Rigidbody>() is { } body ? body.transform : transform;
                if (HL2FXLibrary.Ready) trail = MakeSmoke(middle, 64f, .5f);
                SniperRound.Play("gunship_crashing1", middle.position, 1f, 1f, 4f, 120f);
                StartCoroutine(Fall());
            }

            static void Pop(Vector3 at)
            {
                if (ExplosionLibrary.Instance) ExplosionLibrary.Instance.ExplodeVisualOnly("Default", at);
            }

            IEnumerator Fall()
            {
                float end = Time.time + 3f;
                while (Time.time < end)
                {
                    yield return new WaitForSeconds(Random.Range(.25f, .6f));
                    Pop(middle.position + Random.insideUnitSphere * (60f * HU));
                }
                for (int i = 0; i < 6; i++) Pop(middle.position + Vector3.Scale(Random.insideUnitSphere, new Vector3(1f, .6f, 1f)) * (128f * HU));
                if (HL2FXLibrary.Ready) HL2FXLibrary.Instance.AR2Explosion(middle.position, Vector3.up, 128f);
                SniperRound.Play("gunship_explode2", middle.position, 1f, 1f, 4f, 140f);
                BloodSystem.SplashBlood(middle.position, 1.4f, new[] { .9f, .92f, .8f });
                foreach (var body in GetComponentsInChildren<Rigidbody>())
                    body.AddForce((Vector3.up * 3f + Random.onUnitSphere * 2f), ForceMode.VelocityChange);
                yield return new WaitForSeconds(4f);
                trail?.Remove();
                trail = null;
            }

            void OnDestroy() => trail?.Remove();
        }

        // ---- somebody else driving ----

        protected internal override float PossessedCameraDistance => 6f;
        protected internal override float PossessedAttackInterval => .9f;

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!rb) return false;
            faceDirection = Level(forward);
            possessedAim = transform.position + PossessionViewDirection * (1500f * HU);
            if (avalanche == AvalancheStage.None) desired = transform.position + Vector3.ClampMagnitude(input, 1f) * ((sprint ? 1100f : 550f) * HU);
            if (rb.isKinematic) rb.isKinematic = false;
            FlyStep(Time.fixedDeltaTime);
            return true;
        }

        // attack throws what he is holding, or spits when his hands are empty. reload is the avalanche.
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (OtherAttack()) return false;
            possessedAim = PossessionAimPoint(aim, 4096f * HU);
            if (reload) return held.Count > 0 && AvalanchePrepare();
            var pick = held.FindAll(h => h.body && h.thrownAt < 0f);
            if (pick.Count == 0) return SpitThrow(possessedAim.Value);
            pick.Sort((a, b) => b.body.mass.CompareTo(a.body.mass));
            volley.Clear();
            volley.Add(pick[0]);
            StartThrow();
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (Pulling) { PullDrop(); return true; }
            if (OtherAttack()) return false;
            var target = PossessionAimTarget(aim, 700f * HU);
            if (!target || !CanPull(target.transform)) return false;
            enemy = target.transform;
            PullPrepare();
            return true;
        }

        // ---- the other people in the room ----

        bool replicaShield, replicaPull, replicaSmoke;
        float replicaTongue;
        Vector3 replicaTarget;

        public void OnGPhysSerializeView(Dictionary<string, object> data)
        {
            if (!animator || animator.Sequence < 0 || isDead) return;
            using var stream = new MemoryStream(40);
            using var w = new BinaryWriter(stream);
            w.Write((byte)1);
            w.Write((byte)animator.Sequence);
            w.Write((ushort)(Mathf.Clamp01(animator.Cycle) * 65535f));
            w.Write(animator.PlaybackRate);
            w.Write((byte)((held.Count > 0 ? 1 : 0) | (Pulling ? 2 : 0) | (currentHealth < maxHealth * .5f ? 4 : 0)));
            w.Write((sbyte)Mathf.Clamp(flexHorizontal, -120f, 120f));
            w.Write((sbyte)Mathf.Clamp(flexVertical, -120f, 120f));
            w.Write((sbyte)(armAccel * 100f));
            w.Write((sbyte)(armSway * 100f));
            w.Write((byte)Mathf.Clamp(tongue, 0f, 255f));
            Vector3 target = Pulling && enemy ? enemy.position - transform.position : Vector3.zero;
            w.Write(target.x); w.Write(target.y); w.Write(target.z);
            data["advisor.pose"] = stream.ToArray();
        }

        public void OnGPhysDeserializeView(Dictionary<string, object> data)
        {
            if (!IsNetworkReplica || !animator || !data.TryGetValue("advisor.pose", out var value) || value is not byte[] { Length: 26 } bytes || bytes[0] != 1) return;
            using var r = new BinaryReader(new MemoryStream(bytes, false));
            r.ReadByte();
            int sequence = r.ReadByte();
            float cycle = r.ReadUInt16() / 65535f, rate = r.ReadSingle();
            int flags = r.ReadByte();
            float horizontal = r.ReadSByte(), vertical = r.ReadSByte(), accel = r.ReadSByte() / 100f, sway = r.ReadSByte() / 100f, reach = r.ReadByte();
            var target = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            if (sequence >= animator.Library.Sequences.Length || !(rate >= 0f && rate <= 8f) || !(target.sqrMagnitude <= 10000f)) return;
            flexHorizontal = horizontal;
            flexVertical = vertical;
            armAccel = accel;
            armSway = sway;
            replicaTongue = reach;
            replicaTarget = target;
            replicaShield = (flags & 1) != 0;
            replicaPull = (flags & 2) != 0;
            replicaSmoke = (flags & 4) != 0;
            bool changed = sequence != animator.Sequence;
            animator.SetSequence(sequence);
            animator.PlaybackRate = rate;
            float gap = Mathf.Abs(animator.Cycle - cycle);
            if (animator.IsLooping(sequence)) gap = Mathf.Min(gap, 1f - gap);
            if (changed || gap > .08f) animator.Cycle = cycle;
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            switch (effect)
            {
                case "advisorspit": Loogie(Mathf.Clamp((int)extra.x, 1, 3), point, Vector3.ClampMagnitude(direction, 3000f * HU)); break;
                case "advisorshove": PushEffect("Advisor_Psychic_Shove", point + direction); break;
                case "advisorblast": PushEffect("Advisor_Psychic_Blast", point + direction); break;
                case "advisorfeed": BloodSystem.SplashBlood(point, .6f, null); break;
                case "advisorbeam": StartCoroutine(ReplayBeam(point + direction, Mathf.Clamp(extra.x, .1f, 3f))); break;
                default: base.ReplayNpcEffect(effect, point, direction, extra); break;
            }
        }

        IEnumerator ReplayBeam(Vector3 at, float seconds)
        {
            var end = new GameObject("advisor beam").transform;
            end.position = at;
            var made = SourceParticleEffectHandle.Between("Advisor_Psychic_Beam", head ? head : transform, end);
            yield return new WaitForSeconds(seconds);
            made?.Stop();
            Destroy(end.gameObject);
        }

        protected override void HandleStateChange() { }

        public override string GetCurrentState() => isDead ? "Dead" : Pulling ? "Pull" + pull : avalanche != AvalancheStage.None ? "Avalanche" + avalanche : throwStage != ThrowStage.Clear ? "Throw" + throwStage
            : Time.time < retreatUntil ? "Retreat" : enemy ? enemyVisible ? "Combat" : "Search" : "Patrol";

        // for the console, and for people who like to see him angry.
        public override void HandleForceChangeState(string newState)
        {
            if (isDead || IsNetworkReplica) return;
            switch ((newState ?? "").ToLowerInvariant())
            {
                case "avalanche": nextAvalanche = 0f; break;
                case "throw": throwReady = 0f; break;
                case "spit": nextSpit = 0f; break;
                case "pull": nextPull = 0f; break;
                case "retreat": Retreat(); break;
                case "dropshield": LevitateStop(sk_advisor_roaming_levitate_drop_time.GetFloat()); Stun(); break;
            }
        }
    }
}
