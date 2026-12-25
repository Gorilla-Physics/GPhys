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
using GPhys.Types.Achievements;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using DamageType = GPhys.Types.GTHealth.DamageType;

namespace GPhys.Types.Objects
{
    public enum HeadcrabType
    {
        Normal,
        Fast,
        Poison,
        Baby
    }

    public class Headcrab : GNPC
    {
        const float HU = HL2Props.HU;

        public static GConsole.ConVar g_debug_headcrab = new GConsole.ConVar("g_debug_headcrab", "0", "1 = draw the hidden/burrow checks");
        public static GConsole.ConVar sk_headcrab_health = new GConsole.ConVar("sk_headcrab_health", "10", "Headcrab (and fast headcrab, HL2 uses the same cvar) health.");
        public static GConsole.ConVar sk_headcrab_fast_health = new GConsole.ConVar("sk_headcrab_fast_health", "10", "Declared in skill.cfg but HL2's CFastHeadcrab::Spawn never reads it.");
        public static GConsole.ConVar sk_headcrab_poison_health = new GConsole.ConVar("sk_headcrab_poison_health", "35", "Poison headcrab health.");
        public static GConsole.ConVar sk_headcrab_melee_dmg = new GConsole.ConVar("sk_headcrab_melee_dmg", "5", "Damage a headcrab leap bite does.");
        public static GConsole.ConVar sk_headcrab_poison_npc_damage = new GConsole.ConVar("sk_headcrab_poison_npc_damage", "20", "Extra poison bite damage vs NPCs (episodic rule).");

        const float HEADCRAB_RUN_MINSPEED = 0.5f;
        const float HEADCRAB_RUN_MAXSPEED = 1.0f;
        const float HEADCRAB_ACCELERATION = 0.1f;
        const float HEADCRAB_BURROWED_FOV = -1.0f;
        const float HEADCRAB_UNBURROWED_FOV = 0.5f;
        const float HEADCRAB_IGNORE_WORLD_COLLISION_TIME = 0.5f;
        const float HEADCRAB_MIN_JUMP_DIST = 48;
        const float HEADCRAB_MAX_JUMP_DIST = 256;
        const float HEADCRAB_BURROW_POINT_SEARCH_RADIUS = 256;
        const int HEADCRAB_BURN_SOUND_FREQUENCY = 10;
        const float HEADCRAB_MAX_LEDGE_HEIGHT = 12;
        const float HEADCRAB_ROLL_ELIMINATION_TIME = 0.3f;
        const float HEADCRAB_PITCH_ELIMINATION_TIME = 0.3f;
        const float HEADCRAB_ATTACK_PLAYER_FROM_CANISTER_DIST = 250;
        const float HEADCRAB_ATTACK_PLAYER_FROM_CANISTER_COSANGLE = 0.866f;
        const float HEADCRAB_ILLUMINATED_TIME = 0.15f;
        const float CRAB_360_VIEW_DIST_SQR = 12 * 12 * 24 * 24;
        const float MAX_HEADCRAB_RAGDOLL_SPEED = 100f * 12f * 5f;
        const float DIST_LOOK = 2048;
        const float ENEMY_DISCARD_TIME = 60;
        const float FREE_KNOWLEDGE = 5;
        const float NPC_THINK = 0.1f;

        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new[] { GSounds.Get("hc_idle1"), GSounds.Get("hc_idle2"), GSounds.Get("hc_idle3"), GSounds.Get("hc_idle4"), GSounds.Get("hc_idle5") };
        private static AudioClip[] _AttackSoundsClips;
        internal static AudioClip[] AttackSounds => _AttackSoundsClips ??= new[] { GSounds.Get("hc_headbite"), GSounds.Get("hc_attack2"), GSounds.Get("hc_attack3") };
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new[] { GSounds.Get("hc_die1"), GSounds.Get("hc_die2") };
        private static AudioClip[] _SlowidleSoundsClips;
        internal static AudioClip[] SlowidleSounds => _SlowidleSoundsClips ??= new[]
        {
            GSounds.Get("idle_chirp_01"), GSounds.Get("idle_chirp_02"), GSounds.Get("idle_chirp_03"), GSounds.Get("idle_chirp_04"),
            GSounds.Get("idle_chirp_05"), GSounds.Get("idle_chirp_06"), GSounds.Get("idle_chirp_07"), GSounds.Get("idle_chirp_08"),
            GSounds.Get("idle_chirp_09"), GSounds.Get("idle_chirp_10"), GSounds.Get("idle_chirp_11"), GSounds.Get("idle_chirp_12"),
            GSounds.Get("idle_chirp_13"), GSounds.Get("idle_chirp_14"), GSounds.Get("idle_chirp_15"),
            GSounds.Get("attack_warning_growl_01"), GSounds.Get("attack_warning_growl_02"), GSounds.Get("attack_warning_growl_03"), GSounds.Get("burrow_in_grunt"),
        };
        private static AudioClip[] _SlowattackSoundsClips;
        internal static AudioClip[] SlowattackSounds => _SlowattackSoundsClips ??= new[] { GSounds.Get("bold_hiss_01"), GSounds.Get("bold_hiss_02"), GSounds.Get("alerted_01"), GSounds.Get("alerted_02"), GSounds.Get("attack_grunt_01") };
        private static AudioClip[] _SlowdeathSoundsClips;
        internal static AudioClip[] SlowdeathSounds => _SlowdeathSoundsClips ??= new[] { GSounds.Get("elevator_drown_gargle") };
        private static AudioClip[] _PoisonidleSoundsClips;
        internal static AudioClip[] PoisonidleSounds => _PoisonidleSoundsClips ??= new[] { GSounds.Get("ph_idle1"), GSounds.Get("ph_idle2"), GSounds.Get("ph_idle3"), GSounds.Get("ph_talk1"), GSounds.Get("ph_talk2"), GSounds.Get("ph_talk3") };
        private static AudioClip[] _PoisonattackSoundsClips;
        internal static AudioClip[] PoisonattackSounds => _PoisonattackSoundsClips ??= new[] { GSounds.Get("ph_poisonbite1"), GSounds.Get("ph_poisonbite2"), GSounds.Get("ph_poisonbite3") };
        private static AudioClip[] _PoisondeathSoundsClips;
        internal static AudioClip[] PoisondeathSounds => _PoisondeathSoundsClips ??= new[] { GSounds.Get("ph_pain1"), GSounds.Get("ph_pain2"), GSounds.Get("ph_pain3") };

        public AudioClip[] HeadcrabidleSounds;
        public AudioClip[] HeadcrabattackSounds;
        public AudioClip[] PoisionScreams;
        public AudioClip[] poisionJunmps;
        public AudioClip[] HeadcrabdeathSounds;


        enum Chan { Voice, Weapon, Body, Static }

        sealed class Snd
        {
            public readonly string[] waves; public readonly float vol, pitchMin, pitchMax, sndlvl; public readonly Chan chan;
            public Snd(Chan c, float v, float lvl, params string[] w) : this(c, v, 100, 100, lvl, w) { }
            public Snd(Chan c, float v, float pMin, float pMax, float lvl, params string[] w) { chan = c; vol = v; pitchMin = pMin; pitchMax = pMax; sndlvl = lvl; waves = w; }
        }

        const string DIE1 = "assets/bundledassets/gphys/audio/headcrab/die1.wav";
        static readonly string[] PH_STEP = { "ph_step1", "ph_step2", "ph_step3", "ph_step4" };
        static readonly string[] PH_RATTLE = { "ph_rattle1", "ph_rattle2", "ph_rattle3" };

        static readonly Snd NPC_HeadCrab_Gib = new Snd(Chan.Weapon, 1, 75, "flesh_squishy_impact_hard2");
        static readonly Snd NPC_HeadCrab_Burning = new Snd(Chan.Static, 0.45f, 75, "headcrab_burning_loop2");
        static readonly Snd NPC_HeadCrab_Idle = new Snd(Chan.Voice, 1, 60, "idle1", "idle2", "idle3");
        static readonly Snd NPC_HeadCrab_Alert = new Snd(Chan.Voice, 1, 60, "alert1");
        static readonly Snd NPC_HeadCrab_Pain = new Snd(Chan.Voice, 1, 60, "pain1", "pain2", "pain3");
        static readonly Snd NPC_HeadCrab_Die = new Snd(Chan.Voice, 1, 60, DIE1, "die2");
        static readonly Snd NPC_HeadCrab_Bite = new Snd(Chan.Weapon, 1, 60, "headbite");
        static readonly Snd NPC_Headcrab_Attack = new Snd(Chan.Voice, 1, 60, "attack1", "attack2", "attack3");
        static readonly Snd NPC_Headcrab_Footstep = new Snd(Chan.Body, 0.01f, 70, PH_STEP);
        static readonly Snd NPC_Headcrab_BurrowIn = new Snd(Chan.Body, 0.4f, 95, 105, 75, "digdown1");
        static readonly Snd NPC_Headcrab_BurrowOut = new Snd(Chan.Body, 0.6f, 75, "digdown1");
        static readonly Snd NPC_FastHeadcrab_Idle = NPC_HeadCrab_Idle;
        static readonly Snd NPC_FastHeadcrab_Alert = NPC_HeadCrab_Alert;
        static readonly Snd NPC_FastHeadcrab_Pain = NPC_HeadCrab_Pain;
        static readonly Snd NPC_FastHeadcrab_Die = NPC_HeadCrab_Die;
        static readonly Snd NPC_FastHeadcrab_Bite = NPC_HeadCrab_Bite;
        static readonly Snd NPC_FastHeadcrab_Attack = NPC_Headcrab_Attack;
        static readonly Snd NPC_BlackHeadcrab_Bite = new Snd(Chan.Weapon, 1, 70, "ph_poisonbite1", "ph_poisonbite2", "ph_poisonbite3");
        static readonly Snd NPC_BlackHeadcrab_Attack = new Snd(Chan.Body, 1, 70, "ph_jump1", "ph_jump2", "ph_jump3");
        static readonly Snd NPC_BlackHeadcrab_Footstep = new Snd(Chan.Body, 0.6f, 60, PH_STEP);
        static readonly Snd NPC_BlackHeadcrab_FootstepWalk = new Snd(Chan.Body, 1, 60, PH_STEP);
        static readonly Snd NPC_BlackHeadcrab_Telegraph = new Snd(Chan.Voice, 1, 70, "ph_scream1", "ph_scream2", "ph_scream3");
        static readonly Snd NPC_BlackHeadcrab_Threat = new Snd(Chan.Voice, 1, 70, "ph_warning1", "ph_warning2", "ph_warning3");
        static readonly Snd NPC_BlackHeadcrab_Alert = new Snd(Chan.Body, 1, 70, PH_RATTLE);
        static readonly Snd NPC_BlackHeadcrab_Idle = new Snd(Chan.Voice, 1, 70, "ph_idle1", "ph_idle2", "ph_idle3");
        static readonly Snd NPC_BlackHeadcrab_Talk = new Snd(Chan.Voice, 1, 70, "ph_talk1", "ph_talk2", "ph_talk3");
        static readonly Snd NPC_BlackHeadcrab_AlertVoice = new Snd(Chan.Voice, 1, 70, PH_RATTLE);
        static readonly Snd NPC_BlackHeadcrab_Pain = new Snd(Chan.Voice, 1, 75, "ph_pain1", "ph_pain2", "ph_pain3");
        static readonly Snd NPC_BlackHeadcrab_Die = new Snd(Chan.Voice, 1, 85, PH_RATTLE);
        static readonly Snd NPC_BlackHeadcrab_Impact = new Snd(Chan.Body, 1, 70, "ph_wallhit1", "ph_wallhit2");
        static readonly Snd NPC_BlackHeadcrab_ImpactAngry = new Snd(Chan.Voice, 1, 70, "ph_wallpain1", "ph_wallpain2", "ph_wallpain3");

        static readonly Dictionary<string, AudioClip> s_Clips = new Dictionary<string, AudioClip>();
        static AudioClip Clip(string n)
        {
            if (!s_Clips.TryGetValue(n, out var c)) s_Clips[n] = c = GSounds.Get(n);
            return c;
        }


        enum Act
        {
            Idle, Walk, Run, TurnLeft, TurnRight, RangeAttack1, ThreatDisplay, HopLeft, HopRight, Drown,
            BurrowIn, BurrowOut, BurrowIdle, CrawlLeft, CrawlCenter, CrawlRight,
            CeilingIdle, CeilingDetach, CeilingFall, CeilingLand, SmallFlinch, RunPanic, DieRagdoll
        }

        enum Ev { JumpAttack, JumpTelegraph, BurrowIn, BurrowInFinish, BurrowOut, CeilingDetach, PoisonFootstep, PoisonThreatSound, PoisonFlinchHop, Footstep }

        sealed class Seq
        {
            public string[] states; public float length; public bool loop; public float speedHU; public (float cycle, Ev ev)[] events;
            public Seq(float len, bool loop, float speed, (float, Ev)[] ev, params string[] states) { length = len; this.loop = loop; speedHU = speed; events = ev ?? Array.Empty<(float, Ev)>(); this.states = states; }
        }

        static readonly (float, Ev)[] CLASSIC_RUN_STEPS = { (0.152f, Ev.Footstep), (0.333f, Ev.Footstep), (0.515f, Ev.Footstep), (0.667f, Ev.Footstep), (0.848f, Ev.Footstep), (1f, Ev.Footstep) };
        const string FP = "headcrab_reference_skeleton_";
        const string CANL = FP + "canister_left", CANC = FP + "canister_center", CANR = FP + "canister_right";

        static readonly Dictionary<Act, Seq> s_Classic = new Dictionary<Act, Seq>
        {
            [Act.Idle] = new Seq(2.267f, true, 0, null, "Idle"),
            [Act.Run] = new Seq(1.1f, true, 50f, CLASSIC_RUN_STEPS, "Run"),
            [Act.TurnLeft] = new Seq(1f, true, 0, null, "TurnLeft", "Idle"),
            [Act.TurnRight] = new Seq(1f, true, 0, null, "TurnRight", "Idle"),
            [Act.RangeAttack1] = new Seq(1.267f, false, 0, new[] { (0f, Ev.JumpTelegraph), (0.132f, Ev.JumpAttack) }, "Jump"),
            [Act.Drown] = new Seq(1.5f, true, 0, null, "Drown", "Idle"),
            [Act.BurrowIn] = new Seq(1.4f, false, 0, new[] { (0.595f, Ev.BurrowIn), (1f, Ev.BurrowInFinish) }, "BurrowIn", "Idle"),
            [Act.BurrowOut] = new Seq(1.5f, false, 0, new[] { (0f, Ev.BurrowOut) }, "BurrowOut", "Idle"),
            [Act.BurrowIdle] = new Seq(0.1f, true, 0, null, "BurrowIdle", "Idle"),
            [Act.CrawlLeft] = new Seq(1.533f, false, 11.6f, null, CANL),
            [Act.CrawlCenter] = new Seq(1.533f, false, 16.8f, null, CANC),
            [Act.CrawlRight] = new Seq(1.533f, false, 24.4f, null, CANR),
            [Act.DieRagdoll] = new Seq(0.333f, false, 0, null, "ragdoll"),
        };

        static readonly Dictionary<Act, Seq> s_Fast = new Dictionary<Act, Seq>
        {
            [Act.Idle] = new Seq(1.5f, true, 0, null, FP + "Idle02", FP + "Idle01"),
            [Act.Run] = new Seq(0.409f, true, 187.7f, null, FP + "Run1"),
            [Act.RangeAttack1] = new Seq(1.167f, false, 0, new[] { (0f, Ev.JumpAttack) }, FP + "attack"),
            [Act.HopLeft] = new Seq(0.3f, false, 0, null, FP + "hopleft"),
            [Act.HopRight] = new Seq(0.3f, false, 0, null, FP + "hopright"),
            [Act.ThreatDisplay] = new Seq(0.833f, false, 0, null, FP + "rearup"),
            [Act.Drown] = new Seq(1.8f, true, 0, null, FP + "Drown"),
            [Act.CrawlLeft] = new Seq(1.3f, false, 45.4f, null, CANL),
            [Act.CrawlCenter] = new Seq(1.3f, false, 52.0f, null, FP + "cannisterDeploy_Middle", CANC),
            [Act.CrawlRight] = new Seq(1.3f, false, 49.7f, null, CANR),
            [Act.DieRagdoll] = new Seq(0.033f, false, 0, null, FP + "ragdoll"),
        };

        static readonly Dictionary<Act, Seq> s_Black = new Dictionary<Act, Seq>
        {
            [Act.Idle] = new Seq(3.8f, true, 0, null, "Idle"),
            [Act.Walk] = new Seq(1.067f, true, 20.2f, null, "Walk"),
            [Act.Run] = new Seq(1.067f, true, 25.0f, null, "Run"),
            [Act.RunPanic] = new Seq(0.237f, true, 111.0f, new[] { (0.333f, Ev.PoisonFootstep), (0.889f, Ev.PoisonFootstep) }, "headcrabblack_reference_panic_run"),
            [Act.TurnLeft] = new Seq(0.286f, true, 0, null, "TurnLeft", "Idle"),
            [Act.TurnRight] = new Seq(0.286f, true, 0, null, "TurnRight", "Idle"),
            [Act.RangeAttack1] = new Seq(2.533f, false, 0, new[] { (0.2f, Ev.JumpTelegraph), (0.56f, Ev.JumpAttack) }, "RangeAttack1", "Jump"),
            [Act.ThreatDisplay] = new Seq(1.5f, false, 0, new[] { (0.067f, Ev.PoisonThreatSound) }, "headcrabblack_reference_threat"),
            [Act.SmallFlinch] = new Seq(0.567f, false, 0, new[] { (0.235f, Ev.PoisonFlinchHop) }, "headcrabblack_reference_flinch"),
            [Act.Drown] = new Seq(1.5f, true, 0, null, "Drown", "Idle"),
            [Act.CrawlLeft] = new Seq(1.6f, false, 14.0f, null, CANL),
            [Act.CrawlCenter] = new Seq(1.6f, false, 14.9f, null, CANC),
            [Act.CrawlRight] = new Seq(1.6f, false, 13.7f, null, CANR),
            [Act.DieRagdoll] = new Seq(0.033f, false, 0, null, "ragdoll"),
        };

        static readonly Dictionary<Act, Seq> s_Baby = new Dictionary<Act, Seq>
        {
            [Act.Idle] = new Seq(2.267f, true, 0, null, "Idle"),
            [Act.Run] = new Seq(1.1f, true, 50f, null, "Run"),
            [Act.RangeAttack1] = new Seq(1.267f, false, 0, new[] { (0f, Ev.JumpTelegraph), (0.132f, Ev.JumpAttack) }, "Jump"),
        };


        public override string NpcClass => "Xen-Headcrab";
        public HeadcrabType headcrabType = HeadcrabType.Normal;
        public Transform player;
        public AudioSource audioSource;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;
        public AnimationCurve jumpCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        public bool WillCrawlFromCanisterWhenSpawned = false;
        public Action onDeathOrDestroyed;
        public bool alreadyCalledEvent = false;
        public bool m_bStartBurrowed = false;
        public bool m_bStartHanging = false;


        enum NpcState { Idle, Alert, Combat, Prone, Dead }
        NpcState m_NPCState = NpcState.Idle;

        bool m_bHidden;
        internal bool Hidden => m_bHidden;
        float m_flTimeDrown;
        bool m_bCommittedToJump;
        Vector3 m_vecCommittedJumpPos;
        float m_flIgnoreWorldCollisionTime;
        bool m_bBurrowed;
        float m_flBurrowTime;
        bool m_bCrawlFromCanister;
        bool m_bMidJump;
        int m_nJumpFromCanisterDir;
        bool m_bHangingFromCeiling;
        float m_flIlluminatedTime = -1;
        bool m_bAttackFailed;
        float m_flNextAttack;
        float m_flFieldOfView = HEADCRAB_UNBURROWED_FOV;
        float m_flNextFlinchTime;
        float m_flNextPainSoundTime;
        bool m_bTouchActive;
        Hint m_pHintNode;
        static readonly HashSet<Hint> s_LockedHints = new HashSet<Hint>();
        Quaternion m_qMoveParent;

        const int HEADCRAB_RUNMODE_ACCELERATE = 1, HEADCRAB_RUNMODE_IDLE = 2, HEADCRAB_RUNMODE_DECELERATE = 3, HEADCRAB_RUNMODE_FULLSPEED = 4, HEADCRAB_RUNMODE_PAUSE = 5;
        int m_iRunMode = HEADCRAB_RUNMODE_IDLE;
        float m_flRealGroundSpeed, m_flSlowRunTime, m_flPauseTime = 999999;
        float m_flPlaybackRate = 1;
        static int s_FastAttackSlots, s_FastEngageSlots;
        bool m_bHasAttackSlot, m_bHasEngageSlot;

        bool m_bPanicState;
        float m_flPanicStopTime;
        float m_flNextHopTime;
        bool m_bFlinchedMemory;
        bool m_bInCoverMemory;
        bool m_bEjectTouch;

        Transform m_hEnemy;
        float m_flEnemyFirstSeen, m_flEnemyLastSeen;
        Vector3 m_vecEnemyLKP;
        Transform m_hLastEnemy;

        bool COND_SEE_ENEMY, COND_NEW_ENEMY, COND_ENEMY_OCCLUDED, COND_ENEMY_DEAD, COND_CAN_RANGE_ATTACK1, COND_TOO_CLOSE_TO_ATTACK,
             COND_TOO_FAR_TO_ATTACK, COND_NOT_FACING_ATTACK, COND_LIGHT_DAMAGE, COND_HEAVY_DAMAGE, COND_HEADCRAB_IN_WATER,
             COND_HEADCRAB_ILLEGAL_GROUNDENT, COND_HEADCRAB_UNHIDE, COND_FLOATING_OFF_GROUND, COND_PROVOKED, COND_TASK_FAILED;

        enum Sched
        {
            None, IdleStand, PatrolWalk, AlertFace, WakeAngry, WakeAngryNoDisplay, MoveToWeaponRange, ChaseEnemy, CombatFace,
            BackAwayFromEnemy, EstablishLineOfFire, TakeCoverFromEnemy, TakeCoverFromOrigin, SmallFlinch, ChaseEnemyFailed, CombatPatrol,
            HeadcrabRangeAttack1, FastHeadcrabRangeAttack1, HeadcrabDrown, HeadcrabFailDrown, HeadcrabAmbush, HeadcrabHopRandomly,
            HeadcrabUnhide, HeadcrabHarassEnemy, HeadcrabFallToGround, HeadcrabCrawlFromCanister, HeadcrabBurrowIn,
            HeadcrabRunToBurrowIn, HeadcrabRunToSpecificBurrow, HeadcrabBurrowWait, HeadcrabBurrowOut, HeadcrabWaitForClearUnburrow,
            HeadcrabCeilingWait, HeadcrabCeilingDrop, RangeAttack1, FallToGround, WakeAngryGeneric
        }

        Sched m_eSched = Sched.None;
        Sched m_eFailSched = Sched.None;
        IEnumerator m_pSchedule;
        float m_flNextNPCThink;

        Act m_eActivity = Act.Idle;
        Seq m_pSeq;
        float m_flCycle;
        int m_iNextEvent;
        string m_sPlayingState;
        Dictionary<Act, Seq> m_Seqs;

        float m_flIdealYaw;
        bool m_bGoalActive;
        Vector3 m_vecGoal;
        Act m_eMoveActivity = Act.Run;
        readonly List<Vector3> m_Path = new List<Vector3>();
        int m_iPathCorner;
        float m_flRepathTime;
        float m_flGoalTolerance = 8 * HU;
        float m_flGravityScale = 1f;
        GameObject navAgentObject;
        NavMeshAgent navAgent;

        AudioSource m_ChanVoice, m_ChanWeapon, m_ChanBody, m_ChanStatic;

        bool attackAfterPossessedLeap;
        string possessedGait;
        float m_flLastLeapTime = -10;

        static readonly List<Transform> s_Targets = new List<Transform>(32);
        static float s_TargetsTime = -100;


        protected override void InitializeGNPC()
        {
            rb ??= GetComponent<Rigidbody>();
            bodyCollider ??= GetComponent<Collider>();
            animator ??= GetComponentInChildren<Animator>();
            audioSource ??= GetComponent<AudioSource>();
            if (rb)
            {
                rb.interpolation = RigidbodyInterpolation.None;
                rb.freezeRotation = true;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }

            m_Seqs = headcrabType switch
            {
                HeadcrabType.Fast => s_Fast,
                HeadcrabType.Poison => s_Black,
                HeadcrabType.Baby => s_Baby,
                _ => s_Classic,
            };

            maxHealth = headcrabType switch
            {
                HeadcrabType.Poison => sk_headcrab_poison_health.GetFloat(),
                HeadcrabType.Baby => 20f,
                _ => sk_headcrab_health.GetFloat(),
            };
            base.InitializeGNPC();
            cameraDistance = 4.5f;
            cameraHeight = 0f;

            m_ChanVoice = MakeChannel("voice");
            m_ChanWeapon = MakeChannel("weapon");
            m_ChanBody = MakeChannel("body");
            m_ChanStatic = MakeChannel("static");

            navAgentObject = new GameObject($"{name}_NavAgent") { hideFlags = HideFlags.HideInHierarchy };
            navAgentObject.transform.SetPositionAndRotation(transform.position, transform.rotation);
            navAgent = navAgentObject.AddComponent<NavMeshAgent>();
            navAgent.agentTypeID = 0;
            navAgent.radius = 12 * HU;
            navAgent.height = 24 * HU;
            navAgent.updatePosition = false;
            navAgent.updateRotation = false;
            navAgent.updateUpAxis = false;
            navAgent.autoTraverseOffMeshLink = false;

            RagdollCounterpart = headcrabType switch
            {
                HeadcrabType.Fast => Plugin.Instance.HeadcrabCounterpart,
                HeadcrabType.Poison => Plugin.Instance.PoisonHeadcrabCounterpart,
                HeadcrabType.Baby => Plugin.Instance.BabyHeadcrabCounterpart,
                _ => Plugin.Instance.SlowHeadcrabCounterpart,
            };
            CustomRagdollManag += OnRagdoll;

            m_flIdealYaw = transform.eulerAngles.y;
            m_qMoveParent = transform.rotation;
            m_flFieldOfView = HEADCRAB_UNBURROWED_FOV;
            m_flNextNPCThink = Time.time + UnityEngine.Random.Range(0f, NPC_THINK);
            SetActivity(Act.Idle);

            if (WillCrawlFromCanisterWhenSpawned) CrawlFromCanister();
            HeadcrabInit();
            m_pAfterInit?.Invoke();
            m_pAfterInit = null;
        }

        void HeadcrabInit()
        {
            if (m_bStartBurrowed)
            {
                SetBurrowed(true);
                SetSchedule(Sched.HeadcrabBurrowWait);
            }
            if (m_bStartHanging)
            {
                SetSchedule(Sched.HeadcrabCeilingWait);
                m_flIlluminatedTime = -1;
            }
        }

        public void ApplyHeadcrab()
        {
            if (m_Seqs == null) return;
            m_Seqs = headcrabType switch { HeadcrabType.Fast => s_Fast, HeadcrabType.Poison => s_Black, HeadcrabType.Baby => s_Baby, _ => s_Classic };
            maxHealth = headcrabType switch
            {
                HeadcrabType.Poison => sk_headcrab_poison_health.GetFloat(),
                HeadcrabType.Baby => 20f,
                _ => sk_headcrab_health.GetFloat(),
            };
            currentHealth = maxHealth;
            RagdollCounterpart = headcrabType switch
            {
                HeadcrabType.Fast => Plugin.Instance.HeadcrabCounterpart,
                HeadcrabType.Poison => Plugin.Instance.PoisonHeadcrabCounterpart,
                HeadcrabType.Baby => Plugin.Instance.BabyHeadcrabCounterpart,
                _ => Plugin.Instance.SlowHeadcrabCounterpart,
            };
            m_sPlayingState = null;
            SetActivity(m_eActivity);
        }

        void OnRagdoll(object gameobject)
        {
            var obj = (GameObject)gameobject;
            string root = headcrabType switch
            {
                HeadcrabType.Fast => "HCfast.body",
                HeadcrabType.Poison => "HCblack.body",
                HeadcrabType.Baby => "bebcrab_root",
                _ => "HeadcrabClassic.HipControl",
            };
            var baseRB = FindBone(root, obj.transform)?.GetComponent<Rigidbody>();
            if (baseRB && rb)
            {
                Vector3 v = Vector3.ClampMagnitude(rb.linearVelocity, MAX_HEADCRAB_RAGDOLL_SPEED * HU);
                baseRB.AddForce(v, ForceMode.VelocityChange);
            }
            foreach (var r in obj.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
            Destroy(obj.GetComponent<Collider>());
            Destroy(obj.GetComponent<Rigidbody>());
        }

        AudioSource MakeChannel(string chan)
        {
            var go = new GameObject("HeadcrabChan_" + chan);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            if (audioSource) s.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
            return s;
        }


        static float SoundLevelRadius(float db) => 1000f / (db > 50f ? 20f / (db - 50f) : 4f);

        void EmitSound(Snd snd)
        {
            if (snd == null || snd.waves.Length == 0) return;
            var clip = Clip(snd.waves[UnityEngine.Random.Range(0, snd.waves.Length)]);
            if (!clip) return;
            var s = snd.chan switch { Chan.Voice => m_ChanVoice, Chan.Weapon => m_ChanWeapon, Chan.Body => m_ChanBody, _ => m_ChanStatic };
            if (!s) return;
            float r = SoundLevelRadius(snd.sndlvl) * HU;
            s.minDistance = r * 0.1f;
            s.maxDistance = r * 2f;
            s.pitch = UnityEngine.Random.Range(snd.pitchMin, snd.pitchMax) / 100f;
            if (snd.chan == Chan.Body) { s.PlayOneShot(clip, snd.vol); return; }
            s.Stop();
            s.clip = clip;
            s.volume = snd.vol;
            s.Play();
        }

        void PlayLegacy(AudioClip[] bank)
        {
            if (bank == null || bank.Length == 0 || !m_ChanVoice) return;
            var c = bank[UnityEngine.Random.Range(0, bank.Length)];
            if (c) m_ChanVoice.PlayOneShot(c);
        }

        bool IsOnFire() => FlameManager.IsEntityBurning(gameObject);

        void IdleSound()
        {
            if (SuppressSourceIdleVoice) return;
            switch (headcrabType)
            {
                case HeadcrabType.Fast: EmitSound(NPC_FastHeadcrab_Idle); break;
                case HeadcrabType.Poison:
                    if (m_NPCState == NpcState.Idle) EmitSound(NPC_BlackHeadcrab_Idle);
                    else if (m_NPCState == NpcState.Alert) EmitSound(NPC_BlackHeadcrab_Talk);
                    break;
                case HeadcrabType.Baby: PlayLegacy(HeadcrabidleSounds); break;
                default: EmitSound(NPC_HeadCrab_Idle); break;
            }
        }

        void AlertSound()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: EmitSound(NPC_FastHeadcrab_Alert); break;
                case HeadcrabType.Poison: EmitSound(NPC_BlackHeadcrab_AlertVoice); break;
                case HeadcrabType.Baby: PlayLegacy(HeadcrabattackSounds); break;
                default: EmitSound(NPC_HeadCrab_Alert); break;
            }
        }

        void PainSound()
        {
            if (IsOnFire() && UnityEngine.Random.Range(0, HEADCRAB_BURN_SOUND_FREQUENCY + 1) > 0) return;
            switch (headcrabType)
            {
                case HeadcrabType.Fast: EmitSound(NPC_FastHeadcrab_Pain); break;
                case HeadcrabType.Poison: EmitSound(NPC_BlackHeadcrab_Pain); break;
                case HeadcrabType.Baby: break;
                default: EmitSound(NPC_HeadCrab_Pain); break;
            }
        }

        void DeathSound()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: EmitSound(NPC_FastHeadcrab_Die); break;
                case HeadcrabType.Poison: EmitSound(NPC_BlackHeadcrab_Die); break;
                case HeadcrabType.Baby: PlayLegacy(HeadcrabdeathSounds); break;
                default: EmitSound(NPC_HeadCrab_Die); break;
            }
        }

        void TelegraphSound()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Poison: EmitSound(NPC_BlackHeadcrab_Telegraph); break;
                case HeadcrabType.Baby: break;
                default: EmitSound(NPC_HeadCrab_Alert); break;
            }
        }

        void AttackSound()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: EmitSound(NPC_FastHeadcrab_Attack); break;
                case HeadcrabType.Poison: EmitSound(NPC_BlackHeadcrab_Attack); break;
                case HeadcrabType.Baby: PlayLegacy(HeadcrabattackSounds); break;
                default: EmitSound(NPC_Headcrab_Attack); break;
            }
        }

        void BiteSound()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: EmitSound(NPC_FastHeadcrab_Bite); break;
                case HeadcrabType.Poison: EmitSound(NPC_BlackHeadcrab_Bite); break;
                case HeadcrabType.Baby: PlayLegacy(HeadcrabattackSounds); break;
                default: EmitSound(NPC_HeadCrab_Bite); break;
            }
        }

        void ImpactSound()
        {
            if (headcrabType != HeadcrabType.Poison) return;
            EmitSound(NPC_BlackHeadcrab_Impact);
            if (!isGrounded) EmitSound(NPC_BlackHeadcrab_ImpactAngry);
        }


        void SetActivity(Act act)
        {
            if (!m_Seqs.TryGetValue(act, out var seq) && !m_Seqs.TryGetValue(TranslateFallback(act), out seq))
                seq = m_Seqs[Act.Idle];
            bool same = act == m_eActivity && m_pSeq == seq && m_sPlayingState != null;
            m_eActivity = act;
            m_pSeq = seq;
            if (same && seq.loop) return;
            m_flCycle = 0;
            m_iNextEvent = 0;
            m_flPlaybackRate = 1;

            float offset = act == Act.Idle ? UnityEngine.Random.Range(0f, 0.75f) : act == Act.Run ? UnityEngine.Random.Range(0f, 0.25f) : 0f;
            if (seq.loop) { m_flCycle = offset; while (m_iNextEvent < seq.events.Length && seq.events[m_iNextEvent].cycle < offset) m_iNextEvent++; }

            if (!animator) return;
            string state = null;
            foreach (var s in seq.states)
                if (animator.HasState(0, Animator.StringToHash(s))) { state = s; break; }
            state ??= m_Seqs[Act.Idle].states[0];
            if (state == m_sPlayingState && seq.loop) return;
            m_sPlayingState = state;
            animator.speed = 1;
            animator.CrossFade(state, 0.1f, 0, seq.loop ? offset : 0f);
        }

        static Act TranslateFallback(Act a) => a switch
        {
            Act.Walk => Act.Run,
            Act.RunPanic => Act.Run,
            Act.HopLeft or Act.HopRight => Act.RangeAttack1,
            Act.CeilingIdle or Act.CeilingDetach or Act.CeilingFall or Act.CeilingLand => Act.Drown,
            _ => Act.Idle,
        };

        Act TranslateActivity(Act a)
        {
            if (headcrabType == HeadcrabType.Normal && a == Act.Walk) return Act.Run;
            if (headcrabType == HeadcrabType.Poison && (a == Act.Run || a == Act.Walk) && (m_bPanicState || IsOnFire())) return Act.RunPanic;
            if (headcrabType == HeadcrabType.Fast && a == Act.Walk) return Act.Run;
            return a;
        }

        void SetIdealActivity(Act a) => SetActivity(TranslateActivity(a));
        bool IsActivityFinished() => m_pSeq != null && !m_pSeq.loop && m_flCycle >= 1f;
        bool HaveSequenceForActivity(Act a) => m_Seqs.ContainsKey(a);

        void StudioFrameAdvance()
        {
            if (m_pSeq == null) return;
            float rate = m_flPlaybackRate;
            if (animator) animator.speed = rate;
            m_flCycle += Time.deltaTime * rate / Mathf.Max(m_pSeq.length, 0.001f);
            var ev = m_pSeq.events;
            while (m_iNextEvent < ev.Length && ev[m_iNextEvent].cycle <= m_flCycle)
                HandleAnimEvent(ev[m_iNextEvent++].ev);
            if (m_pSeq.loop && m_flCycle >= 1f)
            {
                m_flCycle -= Mathf.Floor(m_flCycle);
                m_iNextEvent = 0;
                while (m_iNextEvent < ev.Length && ev[m_iNextEvent].cycle <= m_flCycle) HandleAnimEvent(ev[m_iNextEvent++].ev);
            }
            else if (!m_pSeq.loop) m_flCycle = Mathf.Min(m_flCycle, 1f);
        }

        void HandleAnimEvent(Ev e)
        {
            if (headcrabType == HeadcrabType.Poison)
            {
                switch (e)
                {
                    case Ev.PoisonFootstep:
                        EmitSound(m_eActivity == Act.Walk ? NPC_BlackHeadcrab_FootstepWalk : NPC_BlackHeadcrab_Footstep);
                        return;
                    case Ev.JumpTelegraph:
                        EmitSound(NPC_BlackHeadcrab_Telegraph);
                        if (m_hEnemy) { m_vecCommittedJumpPos = EnemyEyePosition(); m_bCommittedToJump = true; }
                        return;
                    case Ev.PoisonThreatSound:
                        EmitSound(NPC_BlackHeadcrab_Threat);
                        EmitSound(NPC_BlackHeadcrab_Alert);
                        return;
                    case Ev.PoisonFlinchHop:
                        if (m_bPanicState) { Vector3 fwd = transform.forward; JumpFlinch(fwd); }
                        else JumpFlinch(null);
                        Panic(UnityEngine.Random.Range(2f, 5f));
                        return;
                }
            }

            switch (e)
            {
                case Ev.JumpAttack:
                    if (m_bMidJump) return;
                    if (m_hEnemy)
                    {
                        if (m_bCommittedToJump) JumpAttack(false, m_vecCommittedJumpPos);
                        else JumpAttack(false, EnemyEyePosition());
                        m_bCommittedToJump = false;
                    }
                    else JumpAttack(true, Vector3.zero);
                    return;

                case Ev.CeilingDetach:
                    m_bHangingFromCeiling = false;
                    if (rb) { rb.isKinematic = false; rb.useGravity = true; rb.linearVelocity = new Vector3(0, -128 * HU, 0); }
                    return;

                case Ev.JumpTelegraph:
                    TelegraphSound();
                    if (m_hEnemy) { m_vecCommittedJumpPos = EnemyEyePosition(); m_bCommittedToJump = true; }
                    return;

                case Ev.BurrowIn:
                    EmitSound(NPC_Headcrab_BurrowIn);
                    CreateDust(true);
                    return;

                case Ev.BurrowInFinish:
                    SetBurrowed(true);
                    return;

                case Ev.BurrowOut:
                    if (m_bBurrowed)
                    {
                        EmitSound(NPC_Headcrab_BurrowOut);
                        CreateDust(true);
                        SetBurrowed(false);
                        GrabHintNode(null);
                    }
                    return;

                case Ev.Footstep:
                    EmitSound(NPC_Headcrab_Footstep);
                    return;
            }
        }


        protected override void Think() { }

        protected override void Update()
        {
            base.Update();
            if (isDead || IsNetworkReplica || m_Seqs == null) return;

            StudioFrameAdvance();

            if (isBeingMindControlled)
            {
                if (m_bTouchActive) LeapTouchProbe();
                if (attackAfterPossessedLeap && !PossessedMoveExternally) attackAfterPossessedLeap = false;
                return;
            }

            if (Time.time >= m_flNextNPCThink)
            {
                m_flNextNPCThink = Time.time + NPC_THINK;
                if (!SourceMapBlocksThinking && !disableThinking && !globalDisableThinking) NPCThink();
            }

            if (!movingOnMap) RunSchedule();
            UpdateYaw();
            EliminateRollAndPitch();
        }

        public override void FixedUpdate()
        {
            if (isDead || IsNetworkReplica) return;
            base.FixedUpdate();
            if (NpcPossession.Controls(this)) { if (m_bTouchActive) LeapTouchProbe(); return; }
            if (m_bTouchActive || m_bEjectTouch) LeapTouchProbe();
            ApplyGravityScale();
            MoveGround();
        }

        private bool movingOnMap;

        void NPCThink()
        {
            GatherConditions();
            if (!m_hEnemy && !m_bHidden && !m_bBurrowed && !m_bHangingFromCeiling && SourcePathGoal is Vector3 waypoint)
            {
                if (!movingOnMap || !m_bGoalActive || (waypoint - m_vecGoal).sqrMagnitude > .01f)
                    movingOnMap = SetGoal(waypoint, SourcePathRun ? Act.Run : Act.Walk);
                if (movingOnMap) return;
            }
            if (movingOnMap)
            {
                movingOnMap = false;
                m_bGoalActive = false;
                m_pSchedule = null;
            }
            PrescheduleThink();
            if (m_pSchedule == null || COND_TASK_FAILED || IsScheduleInterrupted())
            {
                Sched next = COND_TASK_FAILED && m_eFailSched != Sched.None ? m_eFailSched : SelectSchedule();
                COND_TASK_FAILED = false;
                SetSchedule(next);
                COND_LIGHT_DAMAGE = COND_HEAVY_DAMAGE = COND_PROVOKED = false;
                COND_NEW_ENEMY = false;
            }
            player = m_hEnemy;
        }

        void SetSchedule(Sched s)
        {
            s = TranslateSchedule(s);
            ReleaseSlots();
            m_eSched = s;
            m_eFailSched = Sched.None;
            COND_TASK_FAILED = false;
            m_pSchedule = BuildSchedule(s);
        }

        readonly Stack<IEnumerator> m_ScheduleStack = new Stack<IEnumerator>();
        IEnumerator m_pRunning;

        void RunSchedule()
        {
            if (m_pSchedule == null) return;
            if (m_pRunning != m_pSchedule) { m_ScheduleStack.Clear(); m_ScheduleStack.Push(m_pSchedule); m_pRunning = m_pSchedule; }
            var owner = m_pSchedule;
            while (m_ScheduleStack.Count > 0)
            {
                var top = m_ScheduleStack.Peek();
                bool more = top.MoveNext();
                if (m_pSchedule != owner) return;
                if (!more) { m_ScheduleStack.Pop(); continue; }
                if (top.Current is IEnumerator nested) { m_ScheduleStack.Push(nested); continue; }
                return;
            }
            m_pSchedule = null;
            m_pRunning = null;
        }

        void TaskFail(string why)
        {
            if (g_debug_headcrab.GetInt() != 0) Log.Chatty($"headcrab {name} task failed in {m_eSched}: {why}");
            COND_TASK_FAILED = true;
            m_pSchedule = null;
            m_flNextNPCThink = Time.time;
        }

        bool IsCurSchedule(Sched s) => m_eSched == s;

        bool IsScheduleInterrupted()
        {
            if (!IsCurSchedule(Sched.HeadcrabDrown) && !IsCurSchedule(Sched.HeadcrabFailDrown) && COND_HEADCRAB_IN_WATER) return true;
            if (!IsCurSchedule(Sched.HeadcrabHopRandomly) && COND_HEADCRAB_ILLEGAL_GROUNDENT) return true;

            bool dmg = COND_LIGHT_DAMAGE || COND_HEAVY_DAMAGE;
            if (headcrabType == HeadcrabType.Poison)
            {
                bool immune = IsCurSchedule(Sched.HeadcrabCrawlFromCanister) || IsRangeAttackSched() || (IsCurSchedule(Sched.TakeCoverFromEnemy) && m_bFlinchedMemory);
                if (!immune && dmg) return true;
            }

            switch (m_eSched)
            {
                case Sched.HeadcrabRangeAttack1:
                    return (COND_ENEMY_OCCLUDED && !(headcrabType == HeadcrabType.Poison && m_bCommittedToJump));
                case Sched.HeadcrabAmbush:
                    return COND_SEE_ENEMY || COND_CAN_RANGE_ATTACK1 || dmg || COND_PROVOKED;
                case Sched.HeadcrabHarassEnemy:
                    return COND_NEW_ENEMY;
                case Sched.HeadcrabRunToBurrowIn:
                    return COND_CAN_RANGE_ATTACK1;
                case Sched.HeadcrabBurrowWait:
                case Sched.HeadcrabCeilingWait:
                    return COND_NEW_ENEMY || COND_CAN_RANGE_ATTACK1;
                case Sched.IdleStand:
                case Sched.PatrolWalk:
                case Sched.AlertFace:
                    return COND_NEW_ENEMY || COND_SEE_ENEMY || dmg || COND_PROVOKED || COND_CAN_RANGE_ATTACK1;
                case Sched.MoveToWeaponRange:
                case Sched.ChaseEnemy:
                case Sched.EstablishLineOfFire:
                    return COND_CAN_RANGE_ATTACK1 || COND_ENEMY_DEAD || COND_HEAVY_DAMAGE || COND_TOO_CLOSE_TO_ATTACK;
                case Sched.CombatFace:
                    return COND_CAN_RANGE_ATTACK1 || COND_ENEMY_DEAD || COND_NEW_ENEMY || dmg;
                case Sched.CombatPatrol:
                    return COND_SEE_ENEMY || COND_NEW_ENEMY || COND_CAN_RANGE_ATTACK1 || dmg;
                case Sched.BackAwayFromEnemy:
                    return COND_CAN_RANGE_ATTACK1 || COND_ENEMY_DEAD;
                default:
                    return false;
            }
        }

        bool IsRangeAttackSched() => IsCurSchedule(Sched.HeadcrabRangeAttack1) || IsCurSchedule(Sched.FastHeadcrabRangeAttack1);


        void GatherConditions()
        {
            if (m_bHidden)
            {
                if (!Physics.CheckBox(transform.position + Vector3.up * 12 * HU, Vector3.one * 12 * HU, transform.rotation, groundLayer, QueryTriggerInteraction.Ignore))
                {
                    COND_PROVOKED = true;
                    COND_HEADCRAB_UNHIDE = true;
                }
                return;
            }

            UpdateEnemy();

            COND_HEADCRAB_IN_WATER = GetWaterLevel() > 1;

            COND_HEADCRAB_ILLEGAL_GROUNDENT = false;
            if (isGrounded && !IsHangingFromCeiling() && Physics.Raycast(transform.position + Vector3.up * HU, Vector3.down, out var hit, 4 * HU, ~0, QueryTriggerInteraction.Ignore))
            {
                var col = hit.collider;
                if (col.GetComponentInParent<GNPC>() is GNPC n && n != this) COND_HEADCRAB_ILLEGAL_GROUNDENT = true;
                else if (IsPlayerCollider(col)) COND_HEADCRAB_ILLEGAL_GROUNDENT = true;
            }

            COND_FLOATING_OFF_GROUND = !isGrounded && !m_bMidJump && !m_bHangingFromCeiling && !m_bCrawlFromCanister;

            COND_CAN_RANGE_ATTACK1 = COND_TOO_CLOSE_TO_ATTACK = COND_TOO_FAR_TO_ATTACK = COND_NOT_FACING_ATTACK = false;
            if (m_hEnemy && COND_SEE_ENEMY)
            {
                Vector3 to = m_hEnemy.position - transform.position;
                Vector3 flat = new Vector3(to.x, 0, to.z);
                float flDot = flat.sqrMagnitude > 1e-6f ? Vector3.Dot(transform.forward, flat.normalized) : 1f;
                switch (RangeAttack1Conditions(flDot, to.magnitude / HU))
                {
                    case 1: COND_CAN_RANGE_ATTACK1 = true; break;
                    case 2: COND_NOT_FACING_ATTACK = true; break;
                    case 3: COND_TOO_CLOSE_TO_ATTACK = true; break;
                    case 4: COND_TOO_FAR_TO_ATTACK = true; break;
                }
            }
        }

        int RangeAttack1Conditions(float flDot, float flDistHU)
        {
            if (Time.time < m_flNextAttack) return 0;
            if (!isGrounded) return 0;
            if (!m_bBurrowed && flDot < 0.65f) return 2;
            if (flDistHU < HEADCRAB_MIN_JUMP_DIST) return 3;
            if (flDistHU > HEADCRAB_MAX_JUMP_DIST) return 4;

            if (m_hEnemy)
            {
                Vector3 eye = EyePosition(), target = EnemyEyePosition();
                if (Physics.Linecast(eye, target, out var tr, groundLayer, QueryTriggerInteraction.Ignore) && !IsEnemyCollider(tr.collider))
                    return 0;

                if (target.y - 36 * HU > transform.position.y)
                {
                    Vector3 start = transform.position + Vector3.up * HU;
                    Vector3 dir = (target - transform.position).normalized;
                    if (Physics.BoxCast(start + Vector3.up * 12 * HU, Vector3.one * 11 * HU, dir, out var hit, transform.rotation, 8 * HU, groundLayer, QueryTriggerInteraction.Ignore)
                        && hit.collider != bodyCollider && !IsEnemyCollider(hit.collider))
                        return 3;
                }
            }
            return 1;
        }

        void PrescheduleThink()
        {
            if (headcrabType == HeadcrabType.Fast) FastPrescheduleThink();

            if (m_NPCState == NpcState.Combat && UnityEngine.Random.Range(0f, 5f) < 0.1f) IdleSound();

            if (m_bBurrowed && m_eActivity != Act.BurrowIdle && m_eActivity != Act.BurrowOut && m_eActivity != Act.BurrowIn)
            {
                Log.Warn($"headcrab {name} failed to unburrow properly, popping it out");
                SetBurrowed(false);
            }
        }

        void FastPrescheduleThink()
        {
            if (!isDead && m_bGoalActive)
            {
                switch (m_iRunMode)
                {
                    case HEADCRAB_RUNMODE_IDLE:
                        if (m_eActivity == Act.Run)
                        {
                            m_flRealGroundSpeed = m_pSeq.speedHU;
                            m_iRunMode = HEADCRAB_RUNMODE_ACCELERATE;
                            m_flPlaybackRate = HEADCRAB_RUN_MINSPEED;
                        }
                        break;
                    case HEADCRAB_RUNMODE_FULLSPEED:
                        if (Time.time > m_flSlowRunTime) m_iRunMode = HEADCRAB_RUNMODE_DECELERATE;
                        break;
                    case HEADCRAB_RUNMODE_ACCELERATE:
                        if (m_flPlaybackRate < HEADCRAB_RUN_MAXSPEED) m_flPlaybackRate += HEADCRAB_ACCELERATION;
                        if (m_flPlaybackRate >= HEADCRAB_RUN_MAXSPEED)
                        {
                            m_flPlaybackRate = HEADCRAB_RUN_MAXSPEED;
                            m_iRunMode = HEADCRAB_RUNMODE_FULLSPEED;
                            m_flSlowRunTime = Time.time + UnityEngine.Random.Range(0.1f, 1.0f);
                        }
                        break;
                    case HEADCRAB_RUNMODE_DECELERATE:
                        m_flPlaybackRate -= HEADCRAB_ACCELERATION;
                        if (m_flPlaybackRate <= HEADCRAB_RUN_MINSPEED)
                        {
                            m_flPlaybackRate = HEADCRAB_RUN_MINSPEED;
                            m_iRunMode = HEADCRAB_RUNMODE_PAUSE;
                            SetActivity(Act.Idle);
                            m_eMoveActivity = Act.Idle;
                            m_flPauseTime = Time.time + UnityEngine.Random.Range(0.2f, 0.5f);
                            m_flRealGroundSpeed = 0;
                        }
                        break;
                    case HEADCRAB_RUNMODE_PAUSE:
                        if (Time.time > m_flPauseTime)
                        {
                            m_iRunMode = HEADCRAB_RUNMODE_IDLE;
                            SetActivity(Act.Run);
                            m_eMoveActivity = Act.Run;
                            m_flPauseTime = Time.time - 1;
                            m_flRealGroundSpeed = m_pSeq.speedHU;
                        }
                        break;
                }
            }
            else m_flPauseTime = Time.time - 1;
        }


        static bool IsPlayerCollider(Collider c) => c && GorillaTagger.Instance && c.transform.root == GorillaTagger.Instance.transform.root;

        bool IsEnemyCollider(Collider c)
        {
            if (!c || !m_hEnemy) return false;
            return c.transform == m_hEnemy || c.transform.root == m_hEnemy.root;
        }

        static void UpdateTargetCache()
        {
            if (Time.time - s_TargetsTime < 0.3f) return;
            s_TargetsTime = Time.time;
            s_Targets.Clear();
            if (GlobalGorillaTransform && !noTarget.GetBool()) s_Targets.Add(GlobalGorillaTransform);
            foreach (var npc in GNPC.FindTargets())
            {
                if (!npc || npc.IsDead) continue;
                s_Targets.Add(npc.transform);
            }
        }

        bool IsAliveTarget(Transform t)
        {
            if (!t) return false;
            if (t == GlobalGorillaTransform) return !noTarget.GetBool();
            var n = t.GetComponent<GNPC>();
            return n == null || !n.IsDead;
        }

        Vector3 EnemyEyePosition()
        {
            if (!m_hEnemy) return transform.position;
            if (m_hEnemy == GlobalGorillaTransform && GorillaTagger.Instance) return GorillaTagger.Instance.headCollider.transform.position;
            var n = m_hEnemy.GetComponent<GNPC>();
            return n ? n.EyePosition() : m_hEnemy.position;
        }

        public override Vector3 EyePosition() => transform.TransformPoint(new Vector3(0, 11 * HU, 6 * HU));

        bool QuerySee(Transform t)
        {
            Vector3 eye = EyePosition();
            Vector3 pos = t == GlobalGorillaTransform && GorillaTagger.Instance ? GorillaTagger.Instance.headCollider.transform.position : t.position;
            Vector3 to = pos - transform.position;
            if (to.sqrMagnitude > (DIST_LOOK * HU) * (DIST_LOOK * HU)) return false;

            if (headcrabType == HeadcrabType.Fast && !IsHangingFromCeiling() && m_NPCState != NpcState.Combat && Mathf.Abs(to.y) >= 150 * HU) return false;

            bool inCone;
            if (headcrabType == HeadcrabType.Poison && IsCurSchedule(Sched.HeadcrabAmbush) && (to / HU).sqrMagnitude <= CRAB_360_VIEW_DIST_SQR) inCone = true;
            else
            {
                Vector3 flat = new Vector3(to.x, 0, to.z);
                inCone = flat.sqrMagnitude < 1e-6f || Vector3.Dot(transform.forward, flat.normalized) > m_flFieldOfView;
            }
            if (!inCone) return false;
            if (Physics.Linecast(eye, pos, out var hit, groundLayer, QueryTriggerInteraction.Ignore))
                return hit.transform == t || hit.transform.root == t.root;
            return true;
        }

        void UpdateEnemy()
        {
            UpdateTargetCache();
            COND_ENEMY_DEAD = m_hEnemy && (!IsAliveTarget(m_hEnemy) || SourceMapCanTarget?.Invoke(m_hEnemy) == false);
            if (COND_ENEMY_DEAD) { m_hLastEnemy = m_hEnemy; m_hEnemy = null; }

            Transform best = null;
            float bestDist = float.MaxValue;
            if (!m_bBurrowed || m_flFieldOfView > -1f)
            {
                for (int i = 0; i < s_Targets.Count; i++)
                {
                    var t = s_Targets[i];
                    if (!t || !IsAliveTarget(t)) continue;
                    if (SourceMapCanTarget?.Invoke(t) is bool hostile)
                    {
                        if (!hostile) continue;
                    }
                    else if (t.TryGetComponent<GNPC>(out var candidate) && candidate is not (ClassicScientist or ClassicBarneyCalhoun) &&
                        !IsFriendlyAlliance(candidate)) continue;
                    float d = (t.position - transform.position).sqrMagnitude;
                    if (d < bestDist && QuerySee(t)) { best = t; bestDist = d; }
                }
            }
            if (m_bBurrowed)
            {
                for (int i = 0; best == null && i < s_Targets.Count; i++)
                    if (s_Targets[i] && (s_Targets[i].position - transform.position).sqrMagnitude <= (DIST_LOOK * HU) * (DIST_LOOK * HU)) best = s_Targets[i];
            }

            if (best)
            {
                if (best != m_hEnemy)
                {
                    COND_NEW_ENEMY = true;
                    m_flEnemyFirstSeen = Time.time;
                    m_hEnemy = best;
                }
                m_flEnemyLastSeen = Time.time;
                m_vecEnemyLKP = best.position;
            }
            else if (m_hEnemy && Time.time - m_flEnemyLastSeen < FREE_KNOWLEDGE)
                m_vecEnemyLKP = m_hEnemy.position;
            else if (m_hEnemy && Time.time - m_flEnemyLastSeen > ENEMY_DISCARD_TIME)
                m_hEnemy = null;

            COND_SEE_ENEMY = m_hEnemy && m_hEnemy == best;
            COND_ENEMY_OCCLUDED = m_hEnemy && !COND_SEE_ENEMY;

            if (m_hEnemy && m_NPCState != NpcState.Combat && m_NPCState != NpcState.Prone && !m_bBurrowed && !m_bHidden) m_NPCState = NpcState.Combat;
            else if (!m_hEnemy && m_NPCState == NpcState.Combat) m_NPCState = NpcState.Alert;
        }

        int GetWaterLevel()
        {
            Vector3 p = transform.position;
            const int water = 1 << 4;
            if (!Physics.CheckSphere(p + Vector3.up * 2 * HU, 2 * HU, water, QueryTriggerInteraction.Collide)) return 0;
            return Physics.CheckSphere(p + Vector3.up * 12 * HU, 2 * HU, water, QueryTriggerInteraction.Collide) ? 2 : 1;
        }


        Sched SelectSchedule()
        {
            if (headcrabType == HeadcrabType.Fast)
            {
                if (COND_CAN_RANGE_ATTACK1 && !IsHangingFromCeiling())
                {
                    if (OccupyAttackSlot()) return Sched.RangeAttack1;
                    COND_CAN_RANGE_ATTACK1 = false;
                }
            }
            else if (headcrabType == HeadcrabType.Poison && !IsHangingFromCeiling())
            {
                if (COND_LIGHT_DAMAGE || COND_HEAVY_DAMAGE)
                {
                    if (Time.time >= m_flNextHopTime && HaveSequenceForActivity(Act.SmallFlinch))
                    {
                        m_flNextHopTime = Time.time + UnityEngine.Random.Range(1f, 3f);
                        return Sched.SmallFlinch;
                    }
                }
                if (m_bPanicState)
                {
                    if (m_bInCoverMemory)
                    {
                        m_bPanicState = false;
                        m_flPanicStopTime = Time.time;
                        return Sched.HeadcrabAmbush;
                    }
                    return Sched.TakeCoverFromEnemy;
                }
            }

            return BaseSelectSchedule();
        }

        Sched BaseSelectSchedule()
        {
            if (m_bCrawlFromCanister)
            {
                m_bCrawlFromCanister = false;
                return Sched.HeadcrabCrawlFromCanister;
            }

            if (m_bHidden)
            {
                if (COND_HEADCRAB_UNHIDE) return Sched.HeadcrabUnhide;
                return m_bBurrowed ? Sched.HeadcrabBurrowWait : Sched.IdleStand;
            }

            if (m_bStartHanging && !IsHangingFromCeiling()) return Sched.HeadcrabCeilingWait;

            if (IsHangingFromCeiling())
            {
                if (COND_CAN_RANGE_ATTACK1 || COND_NEW_ENEMY || COND_SEE_ENEMY) return Sched.HeadcrabCeilingDrop;
                if (COND_LIGHT_DAMAGE || COND_HEAVY_DAMAGE) return Sched.HeadcrabCeilingDrop;
                return Sched.HeadcrabCeilingWait;
            }

            if (m_bBurrowed)
            {
                if (COND_CAN_RANGE_ATTACK1 || (m_hEnemy && COND_SEE_ENEMY && (m_hEnemy.position - transform.position).magnitude / HU <= HEADCRAB_MAX_JUMP_DIST))
                    return Sched.HeadcrabBurrowOut;
                return Sched.HeadcrabBurrowWait;
            }

            if (COND_HEADCRAB_IN_WATER) return Sched.HeadcrabDrown;
            if (COND_HEADCRAB_ILLEGAL_GROUNDENT) return Sched.HeadcrabHopRandomly;

            if (m_NPCState == NpcState.Alert)
            {
                if (COND_LIGHT_DAMAGE || COND_HEAVY_DAMAGE)
                {
                    if (Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, m_flIdealYaw)) < (1.0f - m_flFieldOfView) * 60) return Sched.TakeCoverFromOrigin;
                    if (HaveSequenceForActivity(Act.SmallFlinch))
                    {
                        m_flNextFlinchTime = Time.time + UnityEngine.Random.Range(1f, 3f);
                        return Sched.SmallFlinch;
                    }
                }
                else return Sched.PatrolWalk;
            }

            if (COND_FLOATING_OFF_GROUND)
            {
                m_flGravityScale = 1f;
                return Sched.FallToGround;
            }

            if (m_pHintNode && m_pHintNode.hintType == Hint.Hint_e.HINT_HEADCRAB_BURROW_POINT)
            {
                if (!m_hEnemy || (m_hEnemy.position - transform.position).magnitude / HU > HEADCRAB_MAX_JUMP_DIST) return Sched.HeadcrabRunToSpecificBurrow;
                GrabHintNode(null);
            }

            switch (m_NPCState)
            {
                case NpcState.Combat: return SelectCombatSchedule();
                case NpcState.Prone: return Sched.HeadcrabDrown;
                default: return Sched.IdleStand;
            }
        }

        Sched SelectCombatSchedule()
        {
            if (COND_NEW_ENEMY && Time.time - m_flEnemyFirstSeen < 2.0f) return Sched.WakeAngryGeneric;

            if (COND_ENEMY_DEAD || !m_hEnemy)
            {
                m_NPCState = NpcState.Alert;
                return Sched.PatrolWalk;
            }

            if (!COND_SEE_ENEMY)
            {
                if (!COND_ENEMY_OCCLUDED) return Sched.CombatFace;
                return Sched.EstablishLineOfFire;
            }

            if (COND_TOO_CLOSE_TO_ATTACK) return Sched.BackAwayFromEnemy;
            if (COND_CAN_RANGE_ATTACK1) return Sched.RangeAttack1;
            if (COND_NOT_FACING_ATTACK) return Sched.CombatFace;
            if (COND_TOO_FAR_TO_ATTACK) return Sched.MoveToWeaponRange;
            return Sched.TakeCoverFromEnemy;
        }

        Sched TranslateSchedule(Sched s)
        {
            if (headcrabType == HeadcrabType.Fast)
            {
                switch (s)
                {
                    case Sched.IdleStand: return Sched.PatrolWalk;
                    case Sched.RangeAttack1: return Sched.FastHeadcrabRangeAttack1;
                    case Sched.ChaseEnemy:
                        if (!OccupyEngageSlot()) return Sched.PatrolWalk;
                        break;
                }
            }

            switch (s)
            {
                case Sched.FallToGround: return Sched.HeadcrabFallToGround;
                case Sched.WakeAngryGeneric:
                    return HaveSequenceForActivity(Act.ThreatDisplay) ? Sched.WakeAngry : Sched.WakeAngryNoDisplay;
                case Sched.RangeAttack1: return Sched.HeadcrabRangeAttack1;
                case Sched.ChaseEnemyFailed:
                    {
                        if (!m_hEnemy || !COND_SEE_ENEMY) return Sched.AlertFace;
                        float flZDiff = (m_hEnemy.position.y - transform.position.y) / HU;
                        if (flZDiff < 128.0f || flZDiff > 512.0f) return Sched.CombatPatrol;
                        Vector3 d = m_hEnemy.position - transform.position; d.y = 0;
                        if (d.magnitude / HU > 384.0f) return Sched.CombatPatrol;
                        return Sched.HeadcrabHarassEnemy;
                    }
            }
            return s;
        }

        Sched FailTakeCover()
        {
            if (headcrabType == HeadcrabType.Poison && m_bPanicState && Time.time > m_flPanicStopTime)
            {
                m_bPanicState = false;
                return Sched.MoveToWeaponRange;
            }
            return Sched.AlertFace;
        }

        Sched SelectFailSchedule(Sched failed, bool findBackawayFailed)
        {
            if (failed == Sched.BackAwayFromEnemy && findBackawayFailed && COND_SEE_ENEMY) return Sched.RangeAttack1;
            if ((failed == Sched.BackAwayFromEnemy || failed == Sched.PatrolWalk || failed == Sched.CombatPatrol) && !IsFirmlyOnGround())
                return Sched.HeadcrabHopRandomly;
            return Sched.IdleStand;
        }

        bool OccupyAttackSlot()
        {
            if (m_bHasAttackSlot) return true;
            if (s_FastAttackSlots >= 2) return false;
            s_FastAttackSlots++; m_bHasAttackSlot = true; return true;
        }

        bool OccupyEngageSlot()
        {
            if (m_bHasEngageSlot) return true;
            if (s_FastEngageSlots >= 4) return false;
            s_FastEngageSlots++; m_bHasEngageSlot = true; return true;
        }

        void ReleaseSlots()
        {
            if (m_bHasAttackSlot) { s_FastAttackSlots = Mathf.Max(0, s_FastAttackSlots - 1); m_bHasAttackSlot = false; }
            if (m_bHasEngageSlot) { s_FastEngageSlots = Mathf.Max(0, s_FastEngageSlots - 1); m_bHasEngageSlot = false; }
        }


        IEnumerator BuildSchedule(Sched s)
        {
            switch (s)
            {
                case Sched.HeadcrabRangeAttack1:
                case Sched.FastHeadcrabRangeAttack1: return SchedRangeAttack1(s == Sched.FastHeadcrabRangeAttack1);
                case Sched.WakeAngry: return SchedWakeAngry(true);
                case Sched.WakeAngryNoDisplay: return SchedWakeAngry(false);
                case Sched.HeadcrabDrown: return SchedDrown(true);
                case Sched.HeadcrabFailDrown: return SchedDrown(false);
                case Sched.HeadcrabAmbush: return SchedAmbush();
                case Sched.HeadcrabHopRandomly: return SchedHopRandomly();
                case Sched.HeadcrabUnhide: return SchedUnhide();
                case Sched.HeadcrabHarassEnemy: return SchedHarassEnemy();
                case Sched.HeadcrabFallToGround: return SchedFallToGround();
                case Sched.HeadcrabCrawlFromCanister: return SchedCrawlFromCanister();
                case Sched.HeadcrabBurrowIn: return SchedBurrowIn();
                case Sched.HeadcrabRunToBurrowIn: return SchedRunToBurrowIn();
                case Sched.HeadcrabRunToSpecificBurrow: return SchedRunToSpecificBurrow();
                case Sched.HeadcrabBurrowWait: return SchedBurrowWait();
                case Sched.HeadcrabBurrowOut: return SchedBurrowOut();
                case Sched.HeadcrabWaitForClearUnburrow: return SchedWaitForClearUnburrow();
                case Sched.HeadcrabCeilingWait: return SchedCeilingWait();
                case Sched.HeadcrabCeilingDrop: return SchedCeilingDrop();
                case Sched.SmallFlinch: return SchedSmallFlinch();
                case Sched.PatrolWalk: return SchedPatrol(Act.Walk, false);
                case Sched.CombatPatrol: return SchedPatrol(Act.Run, true);
                case Sched.MoveToWeaponRange:
                case Sched.ChaseEnemy:
                case Sched.EstablishLineOfFire: return SchedMoveToEnemy(s);
                case Sched.CombatFace: return SchedCombatFace();
                case Sched.AlertFace: return SchedAlertFace();
                case Sched.BackAwayFromEnemy: return SchedBackAway();
                case Sched.TakeCoverFromEnemy: return SchedTakeCover(true);
                case Sched.TakeCoverFromOrigin: return SchedTakeCover(false);
                default: return SchedIdleStand();
            }
        }

        IEnumerator TaskWait(float t)
        {
            float end = Time.time + t;
            while (Time.time < end) yield return null;
        }

        void SetTurnActivity()
        {
            float flYD = Mathf.DeltaAngle(transform.eulerAngles.y, m_flIdealYaw);
            Act turn = flYD >= 45 ? Act.TurnRight : flYD <= -45 ? Act.TurnLeft : Act.Idle;
            if (turn != Act.Idle && !HaveSequenceForActivity(turn)) turn = Act.Idle;
            if (turn != Act.Idle && m_eActivity != turn) SetActivity(turn);
        }

        void EndTurnActivity()
        {
            if (m_eActivity == Act.TurnLeft || m_eActivity == Act.TurnRight) SetActivity(Act.Idle);
        }

        IEnumerator TaskFaceIdeal()
        {
            float give = Time.time + 2f;
            SetTurnActivity();
            while (!FacingIdeal() && Time.time < give) yield return null;
            EndTurnActivity();
        }

        IEnumerator TaskFaceEnemy()
        {
            float give = Time.time + 2f;
            while (Time.time < give)
            {
                if (m_hEnemy) SetIdealYawToTarget(m_hEnemy.position);
                if (FacingIdeal()) break;
                SetTurnActivity();
                yield return null;
            }
            EndTurnActivity();
        }

        IEnumerator TaskPlaySequence(Act a, bool faceEnemy = false)
        {
            SetIdealActivity(a);
            while (!IsActivityFinished())
            {
                if (faceEnemy && m_hEnemy) SetIdealYawToTarget(m_hEnemy.position);
                yield return null;
            }
        }

        IEnumerator TaskWaitForMovement()
        {
            while (m_bGoalActive) yield return null;
        }

        void TaskStopMoving()
        {
            m_bGoalActive = false;
            m_Path.Clear();
            if (rb && isGrounded && !m_bMidJump) rb.linearVelocity = new Vector3(0, rb.linearVelocity.y, 0);
        }

        IEnumerator SchedIdleStand()
        {
            TaskStopMoving();
            SetIdealActivity(Act.Idle);
            float end = Time.time + UnityEngine.Random.Range(5f, 10f);
            while (Time.time < end) yield return null;
        }

        IEnumerator SchedRangeAttack1(bool fast)
        {
            TaskStopMoving();
            yield return TaskFaceEnemy();

            SetIdealActivity(Act.RangeAttack1);
            while (true)
            {
                if (fast && m_hEnemy) SetIdealYawToTarget(m_hEnemy.position);
                if (IsActivityFinished())
                {
                    m_bMidJump = false;
                    m_bTouchActive = false;
                    SetActivity(Act.Idle);
                    if (m_bAttackFailed)
                    {
                        m_bAttackFailed = false;
                        m_flNextAttack = Time.time + 1.2f;
                    }
                    break;
                }
                yield return null;
            }

            SetIdealActivity(Act.Idle);
            yield return TaskFaceIdeal();
            yield return TaskWait(UnityEngine.Random.Range(0f, 0.5f));
            ReleaseSlots();
        }

        IEnumerator SchedWakeAngry(bool display)
        {
            TaskStopMoving();
            SetIdealActivity(Act.Idle);
            yield return TaskFaceIdeal();
            AlertSound();
            if (display) yield return TaskPlaySequence(Act.ThreatDisplay, true);
            else yield return TaskFaceEnemy();
        }

        IEnumerator SchedDrown(bool setActivity)
        {
            m_eFailSched = Sched.HeadcrabFailDrown;
            if (setActivity) SetIdealActivity(Act.Drown);
            m_flGravityScale = 80f / 600f;
            m_flTimeDrown = Time.time + 4;
            while (true)
            {
                if (Time.time > m_flTimeDrown)
                {
                    m_eLastDamageType = DamageType.Drown;
                    TakeDamage(currentHealth * 2, DamageType.Drown, "Water");
                    yield break;
                }
                yield return null;
            }
        }

        IEnumerator SchedAmbush()
        {
            TaskStopMoving();
            SetIdealActivity(Act.Idle);
            m_bInCoverMemory = false;
            while (true) yield return null;
        }

        IEnumerator SchedHopRandomly()
        {
            TaskStopMoving();
            if (!isGrounded) yield break;
            Vector3 vecJumpDir = Vector3.zero;
            while (vecJumpDir.x == 0 && vecJumpDir.z == 0)
                vecJumpDir = new Vector3(UnityEngine.Random.Range(-1, 2), 0, UnityEngine.Random.Range(-1, 2));
            vecJumpDir.Normalize();
            if (HasHeadroom()) MoveOrigin(Vector3.up * HU);
            if (rb) rb.linearVelocity = (vecJumpDir * 200 + Vector3.up * 200) * HU;
            yield return null;
            float give = Time.time + 3f;
            while (!isGrounded && Time.time < give)
            {
                if (rb) SetIdealYawToTarget(transform.position + rb.linearVelocity);
                yield return null;
            }
        }

        IEnumerator SchedUnhide()
        {
            m_bHidden = false;
            SetVisible(true);
            if (bodyCollider) bodyCollider.enabled = true;
            yield break;
        }

        IEnumerator SchedHarassEnemy()
        {
            yield return TaskFaceEnemy();
            if (!m_hEnemy) { TaskFail("No enemy"); yield break; }
            m_vecCommittedJumpPos = transform.position + transform.up * UnityEngine.Random.Range(80f, 150f) * HU + transform.forward * UnityEngine.Random.Range(32f, 80f) * HU;
            m_bCommittedToJump = true;
            SetIdealActivity(Act.RangeAttack1);
            while (!IsActivityFinished()) yield return null;
            m_bMidJump = false;
            m_bTouchActive = false;
            SetIdealActivity(Act.Idle);
            if (m_bAttackFailed) { m_bAttackFailed = false; m_flNextAttack = Time.time + 1.2f; }

            float end = Time.time + 1;
            while (Time.time < end) { if (m_hEnemy) SetIdealYawToTarget(m_hEnemy.position); yield return null; }
            if (!SetGoal(RandomNavPoint(transform.position, 300 * HU), Act.Walk)) { TaskFail("no random node"); yield break; }
            yield return TaskWaitForMovement();
        }

        IEnumerator SchedFallToGround()
        {
            SetIdealActivity(Act.Drown);
            float give = Time.time + 5f;
            while (!isGrounded && Time.time < give) yield return null;
        }

        IEnumerator SchedCrawlFromCanister()
        {
            BeginClimbFromCanister();
            while (!IsActivityFinished())
            {
                AutoMovement();
                yield return null;
            }
            JumpFromCanister();
            float give = Time.time + 1f;
            while (!FacingIdeal() && Time.time < give) yield return null;
        }

        IEnumerator SchedBurrowIn()
        {
            m_eFailSched = Sched.ChaseEnemyFailed;
            Burrow();
            TaskStopMoving();
            yield return TaskPlaySequence(Act.BurrowIn);
            yield return TaskPlaySequence(Act.BurrowIdle);
            SetSchedule(Sched.HeadcrabBurrowWait);
            yield return null;
        }

        IEnumerator SchedRunToBurrowIn()
        {
            m_eFailSched = Sched.ChaseEnemyFailed;
            if (!FindBurrow(transform.position, 512 * HU, true)) { TaskFail("TASK_HEADCRAB_FIND_BURROW_IN_POINT: Unable to find burrow in position"); yield break; }
            m_flGoalTolerance = 8 * HU;
            yield return TaskWaitForMovement();
            SetSchedule(Sched.HeadcrabBurrowIn);
            yield return null;
        }

        IEnumerator SchedRunToSpecificBurrow()
        {
            m_eFailSched = Sched.ChaseEnemyFailed;
            m_flGoalTolerance = 8 * HU;
            if (!m_pHintNode || !SetGoal(m_pHintNode.transform.position, Act.Run)) { TaskFail("no path to hint"); yield break; }
            yield return TaskWaitForMovement();
            SetSchedule(Sched.HeadcrabBurrowIn);
            yield return null;
        }

        IEnumerator SchedBurrowWait()
        {
            m_eFailSched = Sched.HeadcrabBurrowWait;
            TaskStopMoving();
            while (!COND_CAN_RANGE_ATTACK1) yield return null;
        }

        IEnumerator SchedBurrowOut()
        {
            m_eFailSched = Sched.HeadcrabBurrowWait;
            Unburrow();
            yield return TaskPlaySequence(Act.BurrowOut);
        }

        IEnumerator SchedWaitForClearUnburrow()
        {
            m_eFailSched = Sched.HeadcrabBurrowWait;
            while (true)
            {
                if (m_flBurrowTime <= Time.time)
                {
                    if (ValidBurrowPoint(transform.position))
                    {
                        if (bodyCollider) bodyCollider.enabled = true;
                        break;
                    }
                    m_flBurrowTime = Time.time + UnityEngine.Random.Range(0.5f, 1.0f);
                }
                yield return null;
            }
            SetSchedule(Sched.HeadcrabBurrowOut);
            yield return null;
        }

        IEnumerator SchedCeilingWait()
        {
            m_eFailSched = Sched.HeadcrabCeilingDrop;
            SetIdealActivity(Act.CeilingIdle);
            if (!m_bHangingFromCeiling)
            {
                Vector3 p = transform.position;
                float up = 512 * HU;
                if (Physics.BoxCast(p + Vector3.up * 12 * HU, Vector3.one * 11 * HU, Vector3.up, out var hit, Quaternion.identity, up, groundLayer, QueryTriggerInteraction.Ignore))
                    up = hit.distance;
                transform.position = p + Vector3.up * up;
                m_bHangingFromCeiling = true;
                m_bStartHanging = false;
                if (rb) { rb.isKinematic = true; rb.useGravity = false; }
            }
            while (!COND_CAN_RANGE_ATTACK1) yield return null;
        }

        IEnumerator SchedCeilingDrop()
        {
            m_eFailSched = Sched.HeadcrabCeilingWait;
            SetIdealActivity(Act.CeilingDetach);
            float detachEnd = Time.time + (m_Seqs.ContainsKey(Act.CeilingDetach) ? 5f : 0f);
            while (!IsActivityFinished() && Time.time < detachEnd) yield return null;
            HandleAnimEvent(Ev.CeilingDetach);
            COND_CAN_RANGE_ATTACK1 = false;

            SetIdealActivity(Act.CeilingFall);
            float give = Time.time + 5f;
            while (Time.time < give)
            {
                yield return null;
                Vector3 vecPrPos = transform.position + (rb ? rb.linearVelocity : Vector3.zero) * 0.25f;
                if (isGrounded || Physics.CheckBox(vecPrPos + Vector3.up * 12 * HU, Vector3.one * 11 * HU, transform.rotation, groundLayer, QueryTriggerInteraction.Ignore)) break;
            }

            SetIdealActivity(Act.CeilingLand);
            if (m_Seqs.ContainsKey(Act.CeilingLand)) while (!IsActivityFinished()) yield return null;
            m_bHangingFromCeiling = false;
        }

        IEnumerator SchedSmallFlinch()
        {
            TaskStopMoving();
            m_bFlinchedMemory = true;
            yield return TaskPlaySequence(Act.SmallFlinch);
            m_bFlinchedMemory = false;
        }

        IEnumerator SchedPatrol(Act move, bool combat)
        {
            TaskStopMoving();
            if (!SetGoal(RandomNavPoint(transform.position, UnityEngine.Random.Range(128f, 512f) * HU), move))
            {
                bool hop = !IsFirmlyOnGround();
                if (hop) { SetSchedule(Sched.HeadcrabHopRandomly); yield return null; yield break; }
                yield return SchedIdleStand();
                yield break;
            }
            yield return TaskWaitForMovement();
            SetIdealActivity(Act.Idle);
            yield return TaskWait(UnityEngine.Random.Range(1f, 3f));
        }

        IEnumerator SchedMoveToEnemy(Sched which)
        {
            while (true)
            {
                if (!m_hEnemy) yield break;
                Vector3 goal = COND_SEE_ENEMY ? m_hEnemy.position : m_vecEnemyLKP;
                if (!SetGoal(goal, Act.Run))
                {
                    m_flGoalTolerance = 8 * HU;
                    SetSchedule(Sched.ChaseEnemyFailed);
                    yield return null;
                    yield break;
                }
                float repath = Time.time + 0.5f;
                while (m_bGoalActive && Time.time < repath) yield return null;
                if (!m_bGoalActive && which == Sched.EstablishLineOfFire) yield break;
            }
        }

        IEnumerator SchedCombatFace()
        {
            TaskStopMoving();
            SetIdealActivity(Act.Idle);
            yield return TaskFaceEnemy();
            yield return TaskWait(UnityEngine.Random.Range(0.3f, 0.6f));
        }

        IEnumerator SchedAlertFace()
        {
            TaskStopMoving();
            SetIdealActivity(Act.Idle);
            if (m_hLastEnemy) SetIdealYawToTarget(m_hLastEnemy.position);
            yield return TaskFaceIdeal();
            yield return TaskWait(UnityEngine.Random.Range(1f, 2f));
        }

        IEnumerator SchedBackAway()
        {
            if (!m_hEnemy) yield break;
            Vector3 away = transform.position - m_hEnemy.position; away.y = 0;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            Vector3 target = transform.position + away.normalized * 96 * HU;
            if (!NavMesh.SamplePosition(target, out var nh, 32 * HU, NavMesh.AllAreas) || !SetGoal(nh.position, Act.Run))
            {
                SetSchedule(SelectFailSchedule(Sched.BackAwayFromEnemy, true));
                yield return null;
                yield break;
            }
            yield return TaskWaitForMovement();
        }

        IEnumerator SchedTakeCover(bool fromEnemy)
        {
            Vector3 threat = fromEnemy && m_hEnemy ? EnemyEyePosition() : transform.position;
            Vector3 best = Vector3.zero; bool found = false;
            for (int i = 0; i < 12 && !found; i++)
            {
                Vector3 p = RandomNavPoint(transform.position, UnityEngine.Random.Range(128f, 512f) * HU);
                if ((p - threat).sqrMagnitude < (transform.position - threat).sqrMagnitude) continue;
                if (Physics.Linecast(threat, p + Vector3.up * 12 * HU, groundLayer, QueryTriggerInteraction.Ignore)) { best = p; found = true; }
            }
            if (!found || !SetGoal(best, Act.Run))
            {
                SetSchedule(FailTakeCover());
                yield return null;
                yield break;
            }
            yield return TaskWaitForMovement();
            m_bInCoverMemory = true;
            SetIdealActivity(Act.Idle);
            if (fromEnemy) yield return TaskWait(1f);
        }


        bool IsFirmlyOnGround()
        {
            if (!isGrounded) return false;
            return Physics.Raycast(transform.position + Vector3.up * 0.01f, Vector3.down, HEADCRAB_MAX_LEDGE_HEIGHT * HU, groundLayer, QueryTriggerInteraction.Ignore);
        }

        void MoveOrigin(Vector3 delta)
        {
            if (rb) rb.position += delta;
            transform.position += delta;
        }

        public void ThrowAt(Vector3 vecPos) => JumpAttack(false, vecPos, true);

        void JumpToBurrowHint(Hint pHint)
        {
            Vector3 vecVel = VecCheckToss(transform.position, pHint.transform.position);
            vecVel *= 0.9f;
            Leap(vecVel);
            GrabHintNode(pHint);
        }

        Vector3 VecCheckToss(Vector3 start, Vector3 end)
        {
            float g = GetCurrentGravity();
            float peak = Mathf.Max(start.y, end.y) + 0.5f * Mathf.Abs(end.y - start.y) + 16 * HU;
            float up = Mathf.Sqrt(2 * g * (peak - start.y));
            float tUp = up / g, tDown = Mathf.Sqrt(2 * Mathf.Max(peak - end.y, 0.001f) / g);
            Vector3 flat = end - start; flat.y = 0;
            return flat / (tUp + tDown) + Vector3.up * up;
        }

        float GetCurrentGravity() => Mathf.Max(Mathf.Abs(Physics.gravity.y) * m_flGravityScale, 1 * HU);

        void Leap(Vector3 vecVel)
        {
            m_bTouchActive = true;
            COND_FLOATING_OFF_GROUND = true;
            m_flIgnoreWorldCollisionTime = Time.time + HEADCRAB_IGNORE_WORLD_COLLISION_TIME;
            if (HasHeadroom()) MoveOrigin(Vector3.up * HU);
            m_bGoalActive = false;
            if (rb) { rb.isKinematic = false; rb.linearVelocity = vecVel; }
            m_bMidJump = true;
            m_flLastLeapTime = Time.time;
            m_vecLeapDir = new Vector3(vecVel.x, 0, vecVel.z);
            if (m_vecLeapDir.sqrMagnitude > 1e-4f) m_flIdealYaw = Quaternion.LookRotation(m_vecLeapDir).eulerAngles.y;
        }
        Vector3 m_vecLeapDir;

        void JumpAttack(bool bRandomJump, Vector3 vecPos, bool bThrown = false)
        {
            Vector3 vecJumpVel;
            if (!bRandomJump)
            {
                float gravity = GetCurrentGravity() / HU;
                if (gravity <= 1) gravity = 1;

                float height = (vecPos.y - transform.position.y) / HU;
                if (height < 16) height = 16;
                else
                {
                    float flMaxHeight = bThrown ? 400 : 120;
                    if (height > flMaxHeight) height = flMaxHeight;
                }

                float additionalHeight = height < 32 ? 8 : 0;
                height += additionalHeight;

                float speed = Mathf.Sqrt(2 * gravity * height);
                float time = speed / gravity;
                time += Mathf.Sqrt((2 * additionalHeight) / gravity);

                vecJumpVel = (vecPos - transform.position) / HU / time;
                vecJumpVel.y = speed;

                float flJumpSpeed = vecJumpVel.magnitude;
                float flMaxSpeed = bThrown ? 1000.0f : 650.0f;
                if (flJumpSpeed > flMaxSpeed) vecJumpVel *= flMaxSpeed / flJumpSpeed;
                vecJumpVel *= HU;
            }
            else
            {
                Vector3 forward = transform.forward, up = transform.up;
                vecJumpVel = new Vector3(forward.x, up.y, forward.z) * 350 * HU;
            }

            AttackSound();
            Leap(vecJumpVel);
        }

        void JumpFlinch(Vector3? pvecDir)
        {
            if (HasHeadroom()) MoveOrigin(Vector3.up * HU);
            Vector3 up = transform.up;
            Vector3 v = pvecDir.HasValue
                ? new Vector3(pvecDir.Value.x * 4, up.y, pvecDir.Value.z * 4) * UnityEngine.Random.Range(40f, 80f)
                : new Vector3(UnityEngine.Random.Range(-4f, 4f), up.y, UnityEngine.Random.Range(-4f, 4f)) * UnityEngine.Random.Range(40f, 80f);
            if (rb) rb.linearVelocity = v * HU;
        }

        public void Eject(Vector3 angles, float flVelocityScale, Transform pEnemy)
        {
            m_NPCState = NpcState.Alert;
            if (pEnemy) { m_hEnemy = pEnemy; m_flEnemyFirstSeen = m_flEnemyLastSeen = Time.time; m_vecEnemyLKP = pEnemy.position; }
            SetActivity(Act.RangeAttack1);
            m_flIdealYaw = angles.y;
            if (rb)
                rb.linearVelocity = flVelocityScale * UnityEngine.Random.Range(20, 51) *
                    new Vector3(UnityEngine.Random.Range(-1f, 1f), UnityEngine.Random.Range(0.5f, 1.0f), UnityEngine.Random.Range(-1f, 1f)) * HU;
            m_bMidJump = false;
            m_bEjectTouch = true;
        }

        System.Action m_pAfterInit;
        void RunAfterInit(System.Action a) { if (m_Seqs != null) a(); else m_pAfterInit += a; }

        public void ReleasedFromZombie(Transform pEnemy, Vector3 vecVelocity, float flIdealYaw, bool bIgnite) => RunAfterInit(() =>
        {
            SetActivity(Act.Idle);
            m_flIdealYaw = flIdealYaw;
            if (rb) rb.linearVelocity = vecVelocity;
            m_flNextAttack = Time.time + 1.0f;
            if (pEnemy) { m_hEnemy = pEnemy; m_flEnemyFirstSeen = m_flEnemyLastSeen = Time.time; m_vecEnemyLKP = pEnemy.position; m_NPCState = NpcState.Combat; }
            if (bIgnite) FlameManager.IgniteEntity(gameObject, false);
        });

        public void ThrownFromZombie(Transform pEnemy, Vector3? vecTarget, float flIdealYaw, bool bIgnite) => RunAfterInit(() =>
        {
            SetActivity(Act.RangeAttack1);
            m_flIdealYaw = flIdealYaw;
            if (bIgnite) FlameManager.IgniteEntity(gameObject, false);
            if (pEnemy) { m_hEnemy = pEnemy; m_flEnemyFirstSeen = m_flEnemyLastSeen = Time.time; m_vecEnemyLKP = pEnemy.position; }
            if (vecTarget is Vector3 t) ThrowAt(t);
        });

        public void EjectedFromZombie(Vector3 vecAngles, float flVelocityScale, Transform pEnemy, bool bIgnite) => RunAfterInit(() =>
        {
            if (bIgnite) FlameManager.IgniteEntity(gameObject, false);
            Eject(vecAngles, flVelocityScale, pEnemy);
        });

        public void Panic(float flDuration)
        {
            m_flPanicStopTime = Time.time + flDuration;
            m_bPanicState = true;
        }

        public void StartPanicState(float duration) => Panic(duration);

        bool HasHeadroom() => !Physics.CheckBox(transform.position + Vector3.up * 13 * HU, new Vector3(11, 11, 11) * HU, transform.rotation, groundLayer, QueryTriggerInteraction.Ignore);


        void OnCollisionEnter(Collision c)
        {
            if (isDead || !(m_bTouchActive || m_bEjectTouch)) return;
            if (c.collider == bodyCollider) return;
            HandleTouch(c.collider);
        }

        void LeapTouchProbe()
        {
            Transform t = isBeingMindControlled ? null : m_hEnemy;
            Vector3 center = transform.position + Vector3.up * 12 * HU;
            float r = 14 * HU;
            if (t)
            {
                foreach (var col in t.root.GetComponentsInChildren<Collider>())
                {
                    if (!col.enabled) continue;
                    if ((col.ClosestPoint(center) - center).sqrMagnitude <= r * r) { HandleTouch(col); return; }
                }
                if (t == GlobalGorillaTransform && GorillaTagger.Instance)
                {
                    var head = GorillaTagger.Instance.headCollider;
                    var body = GorillaTagger.Instance.bodyCollider;
                    if (head && (head.ClosestPoint(center) - center).sqrMagnitude <= r * r) { HandleTouch(head); return; }
                    if (body && (body.ClosestPoint(center) - center).sqrMagnitude <= r * r) { HandleTouch(body); return; }
                }
            }
            else if (isBeingMindControlled)
            {
                var victim = PossessionAimVictim(transform.forward, 24 * HU);
                if (victim) foreach (var col in victim.GetComponentsInChildren<Collider>())
                        if ((col.ClosestPoint(center) - center).sqrMagnitude <= r * r) { HandleTouch(col); return; }
            }
        }

        void HandleTouch(Collider other)
        {
            if (m_bEjectTouch)
            {
                LeapTouch(other);
                if (isGrounded) { m_bEjectTouch = false; Panic(UnityEngine.Random.Range(2f, 8f)); }
                return;
            }
            LeapTouch(other);
        }

        bool Hates(Collider c)
        {
            if (!c) return false;
            if (isBeingMindControlled) return (c.GetComponentInParent<GNPC>() is GNPC n && n != this) || IsPlayerCollider(c) || IsRemoteHead(c);
            if (IsPlayerCollider(c)) return !noTarget.GetBool();
            if (c.GetComponentInParent<GNPC>() is GNPC npc && npc != this)
                return npc is ClassicScientist || npc is ClassicBarneyCalhoun || IsFriendlyAlliance(npc) || IsEnemyCollider(c);
            return IsRemoteHead(c);
        }

        static bool IsRemoteHead(Collider c)
        {
            foreach (var h in RetroPlayerTargets.RemoteHeads()) if (h && c.transform.root == h.root) return true;
            return false;
        }

        void LeapTouch(Collider pOther)
        {
            m_bMidJump = false;

            if (Hates(pOther))
            {
                if (!isGrounded)
                {
                    BiteSound();
                    TouchDamage(pOther);
                    m_bAttackFailed = false;
                }
                else ImpactSound();
            }
            else if (!isGrounded)
            {
                if (pOther.isTrigger) return;
                m_bAttackFailed = true;
                if (Time.time < m_flIgnoreWorldCollisionTime) return;
            }

            m_bTouchActive = false;
        }

        float CalcDamageInfo() => headcrabType == HeadcrabType.Baby ? 5f : sk_headcrab_melee_dmg.GetFloat();

        void TouchDamage(Collider pOther)
        {
            if (headcrabType == HeadcrabType.Poison) { BlackTouchDamage(pOther); return; }
            DealDamage(pOther, CalcDamageInfo(), DamageType.Slash);
        }

        void BlackTouchDamage(Collider pOther)
        {
            // HL2: takes a player down to one and never finishes them. other people do their own sums, we can't see their health
            if (!IsPlayerCollider(pOther) && !IsNetworkReplica && RemoteRig(pOther) is { } rig &&
                PhysNetwork.PhysNetworking.PoisonPlayer(rig, 1f, "Headcrab", CalcDamageInfo())) return;

            float hp = TargetHealth(pOther);
            if (hp <= 1) return;
            float dmg = CalcDamageInfo();
            if (dmg >= hp) dmg = hp - 1;
            DealDamage(pOther, dmg, DamageType.Slash);
            hp = TargetHealth(pOther);
            if (hp > 1)
            {
                if (IsPlayerCollider(pOther) || IsRemoteHead(pOther)) DealDamage(pOther, hp - 1, DamageType.Poison);
                else DealDamage(pOther, Mathf.Min(sk_headcrab_poison_npc_damage.GetFloat(), hp - 1), DamageType.Slash);
            }
        }

        static VRRig RemoteRig(Collider c)
        {
            foreach (var h in RetroPlayerTargets.RemoteHeads())
                if (h && c.transform.root == h.root) return h.GetComponentInParent<VRRig>();
            return null;
        }

        float TargetHealth(Collider c)
        {
            if (IsPlayerCollider(c)) return GTHealth.Instance ? GTHealth.Instance.currentHealth : 0;
            var n = c.GetComponentInParent<GNPC>();
            if (n) return n.CurrentHealth;
            return IsRemoteHead(c) ? 100 : 0;
        }

        void DealDamage(Collider c, float dmg, DamageType type)
        {
            if (dmg <= 0) return;
            if (IsPlayerCollider(c))
            {
                if (GTHealth.Instance) GTHealth.Instance.Damage(dmg, type, "Headcrab");
                EZBHaptic.GPhysHaptics.PlayEnvironmentalHaptic("headcrab_attach");
                return;
            }
            foreach (var h in RetroPlayerTargets.RemoteHeads())
                if (h && c.transform.root == h.root) { RetroPlayerTargets.DamageRemote(h, dmg, "Headcrab", this, type); return; }
            var npc = c.GetComponentInParent<GNPC>();
            if (npc && npc != this) npc.TakeDamage(dmg, type, transform.position, -transform.forward, "Headcrab");
        }


        public void CrawlFromCanister()
        {
            m_bCrawlFromCanister = true;
            m_qMoveParent = transform.rotation;
            if (rb) { rb.isKinematic = true; rb.useGravity = false; }
            if (bodyCollider) bodyCollider.enabled = false;
            m_flNextNPCThink = Time.time;
        }

        void BeginClimbFromCanister()
        {
            Vector3 vecForward = m_qMoveParent * Vector3.forward; vecForward.y = 0; vecForward.Normalize();
            Vector3 vecSearchCenter = transform.position;

            Hint pHint = FindHint(Hint.Hint_e.HINT_HEADCRAB_BURROW_POINT, vecSearchCenter, HEADCRAB_BURROW_POINT_SEARCH_RADIUS * HU, 0)
                      ?? FindHint(Hint.Hint_e.HINT_HEADCRAB_EXIT_POD_POINT, vecSearchCenter, 120 * HU, 0);
            if (pHint && !s_LockedHints.Contains(pHint))
            {
                GrabHintNode(pHint);
                Vector3 vecDelta = pHint.transform.position - vecSearchCenter; vecDelta.y = 0; vecDelta.Normalize();
                float flAngle = Vector3.Dot(vecDelta, vecForward);
                if (flAngle >= 0.707f) m_nJumpFromCanisterDir = 1;
                else
                {
                    float flCrossY = Vector3.Cross(vecForward, vecDelta).y;
                    m_nJumpFromCanisterDir = flCrossY < 0 ? 0 : 2;
                }
            }
            else m_nJumpFromCanisterDir = UnityEngine.Random.Range(0, 3);

            SetIdealActivity(m_nJumpFromCanisterDir switch { 0 => Act.CrawlLeft, 2 => Act.CrawlRight, _ => Act.CrawlCenter });
        }

        void AutoMovement()
        {
            if (m_pSeq == null || m_pSeq.speedHU <= 0) return;
            Vector3 dir = m_nJumpFromCanisterDir switch { 0 => -(m_qMoveParent * Vector3.right), 2 => m_qMoveParent * Vector3.right, _ => m_qMoveParent * Vector3.forward };
            transform.position += dir * m_pSeq.speedHU * HU * Time.deltaTime;
        }

        void JumpFromCanister()
        {
            Vector3 vecActualForward = m_qMoveParent * Vector3.forward, vecActualRight = m_qMoveParent * Vector3.right;
            Vector3 vecForward = m_nJumpFromCanisterDir switch { 0 => -vecActualRight, 2 => vecActualRight, _ => vecActualForward };
            vecForward.y = 0; vecForward.Normalize();

            SetActivity(Act.RangeAttack1);
            if (rb) { rb.isKinematic = false; rb.useGravity = true; }
            if (bodyCollider) bodyCollider.enabled = true;
            m_flIdealYaw = Quaternion.LookRotation(vecForward).eulerAngles.y;

            bool bJumpedAtEnemy = false;
            UpdateEnemy();
            if (m_hEnemy)
            {
                Vector3 vecDirToEnemy = m_hEnemy.position - transform.position; vecDirToEnemy.y = 0;
                float flDist = vecDirToEnemy.magnitude / HU;
                vecDirToEnemy.Normalize();
                if (flDist < HEADCRAB_ATTACK_PLAYER_FROM_CANISTER_DIST && Vector3.Dot(vecDirToEnemy, vecForward) >= HEADCRAB_ATTACK_PLAYER_FROM_CANISTER_COSANGLE)
                {
                    GrabHintNode(null);
                    JumpAttack(false, EnemyEyePosition(), false);
                    bJumpedAtEnemy = true;
                }
            }

            if (!bJumpedAtEnemy)
            {
                if (m_pHintNode) JumpToBurrowHint(m_pHintNode);
                else JumpAttack(false, transform.position + vecForward * 100 * HU, false);
            }
            m_bEliminateRollAndPitch = true;
        }

        bool m_bEliminateRollAndPitch;

        void EliminateRollAndPitch()
        {
            Vector3 e = transform.eulerAngles;
            float x = Mathf.DeltaAngle(0, e.x), z = Mathf.DeltaAngle(0, e.z);
            if (x == 0 && z == 0) { m_bEliminateRollAndPitch = false; return; }
            float flPitchDelta = 90.0f / HEADCRAB_PITCH_ELIMINATION_TIME * Time.deltaTime;
            float flRollDelta = 180.0f / HEADCRAB_ROLL_ELIMINATION_TIME * Time.deltaTime;
            x = Mathf.Abs(x) <= flPitchDelta ? 0 : x - Mathf.Sign(x) * flPitchDelta;
            z = Mathf.Abs(z) <= flRollDelta ? 0 : z - Mathf.Sign(z) * flRollDelta;
            transform.rotation = Quaternion.Euler(x, e.y, z);
        }


        void SetBurrowed(bool bBurrowed)
        {
            if (bBurrowed)
            {
                SetVisible(false);
                if (bodyCollider) bodyCollider.enabled = false;
                if (rb) { rb.linearVelocity = Vector3.zero; rb.isKinematic = true; rb.useGravity = false; }
                m_flFieldOfView = HEADCRAB_BURROWED_FOV;
                m_NPCState = NpcState.Idle;
                SetActivity(Act.BurrowIdle);
            }
            else
            {
                SetVisible(true);
                if (bodyCollider) bodyCollider.enabled = true;
                if (rb && m_bBurrowed) { rb.isKinematic = false; rb.useGravity = true; }
                m_flFieldOfView = HEADCRAB_UNBURROWED_FOV;
            }
            m_bBurrowed = bBurrowed;
        }

        internal bool NetworkBurrowed
        {
            get => m_bBurrowed;
            set
            {
                if (value == m_bBurrowed) return;
                m_bBurrowed = value;
                SetVisible(!value);
                if (bodyCollider) bodyCollider.enabled = !value;
            }
        }

        void SetVisible(bool on)
        {
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = on;
        }

        public override bool CanTakeDamageOfType(DamageType type) => !m_bBurrowed && base.CanTakeDamageOfType(type);

        void ClearBurrowPoint(Vector3 origin)
        {
            GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(origin, 1.0f, 80.0f, 1.0f, 256f * HU, false);
            foreach (var c in Physics.OverlapSphere(origin, 128 * HU, ~0, QueryTriggerInteraction.Ignore))
            {
                var body = c.attachedRigidbody;
                if (!body || body.isKinematic || body == rb || IsPlayerCollider(c)) continue;
                Vector3 vecForce = (body.worldCenterOfMass - origin) + Vector3.up * 16 * HU;
                if (vecForce.magnitude / HU <= 128.0f)
                {
                    body.WakeUp();
                    body.AddForceAtPosition(vecForce.normalized * 250 * HU, bodyCollider ? bodyCollider.bounds.center : transform.position, ForceMode.Impulse);
                }
            }
        }

        bool ValidBurrowPoint(Vector3 point)
        {
            var hits = Physics.OverlapBox(point + Vector3.up * 13 * HU, Vector3.one * 11 * HU, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h == bodyCollider) continue;
                if (h.attachedRigidbody && !h.attachedRigidbody.isKinematic) ClearBurrowPoint(point);
                return false;
            }
            return true;
        }

        void GrabHintNode(Hint pHint)
        {
            if (m_pHintNode) s_LockedHints.Remove(m_pHintNode);
            m_pHintNode = pHint;
            if (pHint) s_LockedHints.Add(pHint);
        }

        Hint FindHint(Hint.Hint_e type, Vector3 origin, float distance, float excludeRadius)
        {
            Hint best = null; float bestD = float.MaxValue;
            foreach (var h in Hint.activeHints)
            {
                if (!h || h.hintType != type || s_LockedHints.Contains(h)) continue;
                float d = (h.transform.position - origin).sqrMagnitude;
                if (d > distance * distance || d < excludeRadius * excludeRadius) continue;
                if (d < bestD) { bestD = d; best = h; }
            }
            return best;
        }

        bool FindBurrow(Vector3 origin, float distance, bool excludeNear)
        {
            var pHint = FindHint(Hint.Hint_e.HINT_HEADCRAB_BURROW_POINT, origin, distance, excludeNear ? 128 * HU : 0);
            if (!pHint) return false;
            GrabHintNode(pHint);
            return SetGoal(pHint.transform.position, Act.Run);
        }

        void Burrow() { }

        void Unburrow()
        {
            if (bodyCollider) bodyCollider.enabled = true;
            if (m_hEnemy)
            {
                Vector3 dir = m_hEnemy.position - transform.position; dir.y = 0;
                if (dir.sqrMagnitude > 1e-4f)
                {
                    m_flIdealYaw = Quaternion.LookRotation(dir).eulerAngles.y;
                    transform.rotation = Quaternion.Euler(0, m_flIdealYaw, 0);
                }
            }
        }

        public void InputUnburrow() { if (!isDead) SetSchedule(Sched.HeadcrabWaitForClearUnburrow); }
        public void InputBurrow() { if (!isDead) SetSchedule(Sched.HeadcrabRunToBurrowIn); }
        public void InputBurrowImmediate() { if (!isDead) SetSchedule(Sched.HeadcrabBurrowIn); }
        public void InputStartHangingFromCeiling() { if (!isDead) { SetSchedule(Sched.HeadcrabCeilingWait); m_flIlluminatedTime = -1; } }
        public void InputDropFromCeiling() { if (!isDead && IsHangingFromCeiling()) SetSchedule(Sched.HeadcrabCeilingDrop); }

        bool IsHangingFromCeiling() => m_bHangingFromCeiling;

        void CreateDust(bool placeDecal)
        {
            if (!Physics.Raycast(transform.position + Vector3.up * HU, Vector3.down, out var tr, 65 * HU, groundLayer, QueryTriggerInteraction.Ignore)) return;
            HL2FXLibrary.Instance?.Dust(tr.point + Vector3.up * 24 * HU, Vector3.up, 64, 64);
            if (placeDecal) DecalSystem.ProjectBlood(tr, new Color(0.25f, 0.2f, 0.15f, 0.8f), 40 * HU, 60f);
        }


        DamageType m_eLastDamageType = DamageType.Normal;

        public override void TakeDamage(float damage, DamageType type)
        {
            m_eLastDamageType = type;
            base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            m_eLastDamageType = type;
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        public override void TakeDamage(float damage)
        {
            m_eLastDamageType = DamageType.Normal;
            base.TakeDamage(damage);
        }

        bool m_bNextIsClub;

        public void TakeClubDamage(float damage)
        {
            m_bNextIsClub = true;
            TakeDamage(damage, DamageType.Crush);
            m_bNextIsClub = false;
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (isDead) { base.ApplyDamageAmount(amount, context); return; }
            var type = m_eLastDamageType;
            m_eLastDamageType = DamageType.Normal;

            if (type == DamageType.Acid) amount = 0;
            if (m_bNextIsClub) amount = currentHealth;
            if (type == DamageType.Blast && UnityEngine.Random.Range(0, 2) == 0) Ignite();
            if (type == DamageType.Burn)
            {
                amount *= 0.25f;
                if (IsOnFire() && currentHealth <= 1 && (GetInstanceID() & 1) != 0 && !IsRangeAttackSched())
                    SetSchedule(Sched.HeadcrabRangeAttack1);
                Ignite();
            }
            if (amount <= 0) return;

            COND_LIGHT_DAMAGE = true;
            if (IsHeavyDamage(amount)) COND_HEAVY_DAMAGE = true;
            if (m_NPCState == NpcState.Idle || m_NPCState == NpcState.Alert) COND_PROVOKED = true;
            if (IsHangingFromCeiling()) m_flNextNPCThink = Time.time;

            if (currentHealth - amount > 0 && Time.time >= m_flNextPainSoundTime)
            {
                PainSound();
                m_flNextPainSoundTime = Time.time + 1f;
            }

            if (isGrounded == false && currentHealth - amount <= 0) AchievementsManager.Instance.AddProgress("ach_calculated_trajectory");
            base.ApplyDamageAmount(amount, context);
        }

        bool IsHeavyDamage(float amount)
        {
            if (headcrabType == HeadcrabType.Poison) return !m_bFlinchedMemory && amount > 1.0f;
            return amount >= maxHealth * 0.5f;
        }

        void Ignite()
        {
            if (m_bBurrowed) return;
            bool bWasOnFire = IsOnFire();
            FlameManager.IgniteEntity(gameObject, false);
            if (!bWasOnFire)
            {
                EmitSound(NPC_HeadCrab_Burning);
                SetActivity(TranslateActivity(m_eActivity));
            }
        }

        public void Punt(Vector3 force)
        {
            float dmg = maxHealth / 3f;
            PainSound();
            if (rb) rb.AddForce(force, ForceMode.VelocityChange);
            TakeDamage(dmg, DamageType.Crush);
        }


        public override void Gib()
        {
            var c = Clip(NPC_HeadCrab_Gib.waves[0]);
            if (c) AudioSource.PlayClipAtPoint(c, transform.position, NPC_HeadCrab_Gib.vol);
            base.Gib();
        }

        protected override void OnDie()
        {
            if (RagdollCounterpart) SetVisible(false);
            ReleaseSlots();
            GrabHintNode(null);
            m_NPCState = NpcState.Dead;
            DeathSound();
            if (m_ChanStatic) m_ChanStatic.Stop();

            if (Physics.Raycast(transform.position + Vector3.up * HU, Vector3.down, out var tr, 65 * HU, groundLayer, QueryTriggerInteraction.Ignore))
                DecalSystem.ProjectBlood(tr, GetBloodColor(), 24 * HU, 100f);

            onDeathOrDestroyed?.Invoke();
            alreadyCalledEvent = true;
            Destroy(gameObject, 3f);
        }

        public override Color GetBloodColor() => new Color(0.85f, 0.8f, 0.1f);

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (!alreadyCalledEvent)
            {
                onDeathOrDestroyed?.Invoke();
                alreadyCalledEvent = true;
            }
            ReleaseSlots();
            GrabHintNode(null);
            if (navAgentObject) Destroy(navAgentObject);
        }

        protected override void HandleStateChange() { }
        public override string GetCurrentState() => m_eSched == Sched.None ? m_NPCState.ToString() : m_eSched.ToString();

        public override void HandleForceChangeState(string newState)
        {
            switch (newState)
            {
                case "Burrow": InputBurrow(); return;
                case "BurrowImmediate": InputBurrowImmediate(); return;
                case "Unburrow": InputUnburrow(); return;
                case "StartHangingFromCeiling": InputStartHangingFromCeiling(); return;
                case "DropFromCeiling": InputDropFromCeiling(); return;
                case "Panic": Panic(UnityEngine.Random.Range(2f, 8f)); return;
            }
            if (Enum.TryParse<Sched>(newState, out var s)) SetSchedule(s);
        }


        float MaxYawSpeed()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast:
                    return m_eActivity == Act.Run || m_eActivity == Act.Walk ? 150 : 120;
                case HeadcrabType.Poison:
                    if (m_eActivity == Act.RunPanic) return 30;
                    return m_eActivity == Act.Walk || m_eActivity == Act.Run ? 10 : 30;
                default:
                    switch (m_eActivity)
                    {
                        case Act.Run: case Act.Walk: return 20;
                        case Act.TurnLeft: case Act.TurnRight: return 15;
                        case Act.RangeAttack1: return IsCurSchedule(Sched.HeadcrabCrawlFromCanister) ? 15 : 30;
                        default: return 30;
                    }
            }
        }

        void SetIdealYawToTarget(Vector3 target)
        {
            Vector3 d = target - transform.position; d.y = 0;
            if (d.sqrMagnitude > 1e-6f) m_flIdealYaw = Quaternion.LookRotation(d).eulerAngles.y;
        }

        bool FacingIdeal() => Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, m_flIdealYaw)) <= 1f;

        void UpdateYaw()
        {
            if (m_bHangingFromCeiling || IsCurSchedule(Sched.HeadcrabCrawlFromCanister) && m_eActivity != Act.RangeAttack1) return;
            float speed = MaxYawSpeed() * 10f * Time.deltaTime;
            Vector3 e = transform.eulerAngles;
            float y = Mathf.MoveTowardsAngle(e.y, m_flIdealYaw, speed);
            if (!Mathf.Approximately(y, e.y)) transform.rotation = Quaternion.Euler(e.x, y, e.z);
        }

        bool SetGoal(Vector3 goal, Act move)
        {
            m_Path.Clear();
            m_iPathCorner = 0;
            Vector3 start = transform.position;
            if (!NavMesh.SamplePosition(start, out var s, 32 * HU, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(goal, out var g, 64 * HU, NavMesh.AllAreas))
            {
                if (Physics.Linecast(start + Vector3.up * 12 * HU, goal + Vector3.up * 12 * HU, groundLayer, QueryTriggerInteraction.Ignore)) { m_bGoalActive = false; return false; }
                m_Path.Add(goal);
            }
            else
            {
                var path = new NavMeshPath();
                if (!NavMesh.CalculatePath(s.position, g.position, NavMesh.AllAreas, path) || path.status == NavMeshPathStatus.PathInvalid) { m_bGoalActive = false; return false; }
                m_Path.AddRange(path.corners);
                if (m_Path.Count > 0 && (m_Path[0] - start).sqrMagnitude < (4 * HU) * (4 * HU)) m_iPathCorner = 1;
            }
            m_vecGoal = goal;
            m_bGoalActive = true;
            m_eMoveActivity = TranslateActivity(move);
            if (headcrabType == HeadcrabType.Fast && m_iRunMode == HEADCRAB_RUNMODE_PAUSE) m_eMoveActivity = Act.Idle;
            SetActivity(m_eMoveActivity);
            if (navAgent) navAgent.nextPosition = transform.position;
            return true;
        }

        Vector3 RandomNavPoint(Vector3 center, float radius)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 r = UnityEngine.Random.insideUnitCircle * radius;
                if (NavMesh.SamplePosition(center + new Vector3(r.x, 0, r.y), out var hit, 64 * HU, NavMesh.AllAreas)) return hit.position;
            }
            Vector2 f = UnityEngine.Random.insideUnitCircle.normalized * radius;
            return center + new Vector3(f.x, 0, f.y);
        }

        void MoveGround()
        {
            if (!rb || rb.isKinematic || m_bMidJump || m_bHangingFromCeiling) return;
            if (!isGrounded) return;

            if (!m_bGoalActive)
            {
                if (Time.time - m_flLastLeapTime > 0.2f) rb.linearVelocity = new Vector3(0, Mathf.Min(rb.linearVelocity.y, 0), 0);
                return;
            }

            while (m_iPathCorner < m_Path.Count)
            {
                Vector3 c = m_Path[m_iPathCorner]; c.y = transform.position.y;
                float tol = m_iPathCorner == m_Path.Count - 1 ? Mathf.Max(m_flGoalTolerance, 4 * HU) : 4 * HU;
                if ((c - transform.position).sqrMagnitude > tol * tol) break;
                m_iPathCorner++;
            }
            if (m_iPathCorner >= m_Path.Count)
            {
                m_bGoalActive = false;
                rb.linearVelocity = new Vector3(0, rb.linearVelocity.y, 0);
                SetActivity(Act.Idle);
                return;
            }

            Vector3 to = m_Path[m_iPathCorner] - transform.position; to.y = 0;
            SetIdealYawToTarget(m_Path[m_iPathCorner]);
            if (m_eActivity != m_eMoveActivity && !(headcrabType == HeadcrabType.Fast && m_iRunMode == HEADCRAB_RUNMODE_PAUSE)) SetActivity(m_eMoveActivity);

            float groundSpeed = (m_pSeq != null ? m_pSeq.speedHU : 0) * m_flPlaybackRate;
            if (headcrabType == HeadcrabType.Fast) groundSpeed = m_flRealGroundSpeed > 0 ? m_flRealGroundSpeed * m_flPlaybackRate : groundSpeed;

            float off = Mathf.Abs(Mathf.DeltaAngle(transform.eulerAngles.y, m_flIdealYaw));
            Vector3 dir = off > 60f ? Vector3.zero : transform.forward;
            Vector3 v = dir * (movingOnMap && SourcePathSpeed > 0f ? SourcePathSpeed : groundSpeed * HU);
            rb.linearVelocity = new Vector3(v.x, rb.linearVelocity.y, v.z);

            if (Time.time > m_flRepathTime && m_Path.Count > 0)
            {
                m_flRepathTime = Time.time + 1f;
                if (rb.linearVelocity.sqrMagnitude < 0.0001f && off < 60f) TaskFail("stuck");
            }
        }

        void ApplyGravityScale()
        {
            if (!rb || rb.isKinematic || !rb.useGravity) return;
            if (Mathf.Approximately(m_flGravityScale, 1f)) return;
            rb.AddForce(Physics.gravity * (m_flGravityScale - 1f), ForceMode.Acceleration);
        }


        protected internal override NavMeshAgent PossessedAgent => navAgent;
        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => m_bMidJump;
        protected internal override bool PossessedMoveExternally => m_bMidJump && (!isGrounded || Time.time - m_flLastLeapTime < 0.1f);
        protected internal override float PossessedAttackInterval => 1.2f;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint)
        {
            var walk = m_Seqs.TryGetValue(Act.Walk, out var w) ? w : m_Seqs[Act.Run];
            return (sprint ? m_Seqs[Act.Run].speedHU : walk.speedHU) * HU;
        }

        protected internal override void UpdatePossessedMotion(Vector3 localVelocity)
        {
            if (m_bMidJump) return;
            Act gait = localVelocity.sqrMagnitude < .01f ? Act.Idle : localVelocity.magnitude > PossessedGroundSpeed(0, false) * 1.2f ? Act.Run : Act.Walk;
            gait = TranslateActivity(gait);
            string key = gait.ToString();
            if (possessedGait == key) return;
            possessedGait = key;
            SetActivity(gait);
        }

        protected internal override bool TryPossessedJump(Vector3 direction) => UsePossessedAbility(direction, false);

        // you can be the crab now. valve would never. little treat, enjoy the hop
        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || m_bMidJump || !isGrounded || !rb) return false;
            possessedGait = null;
            SetActivity(Act.RangeAttack1);
            m_iNextEvent = m_pSeq.events.Length;
            JumpAttack(false, PossessionAimPoint(aim, HEADCRAB_MAX_JUMP_DIST * HU));
            attackAfterPossessedLeap = true;
            return true;
        }


        static readonly List<Transform> boneSearchList = new List<Transform>(32);

        Transform FindBone(string boneName, Transform targ = null)
        {
            boneSearchList.Clear();
            boneSearchList.Add(targ == null ? transform : targ);
            while (boneSearchList.Count > 0)
            {
                var current = boneSearchList[boneSearchList.Count - 1];
                boneSearchList.RemoveAt(boneSearchList.Count - 1);
                if (current.name == boneName) return current;
                for (int i = 0, count = current.childCount; i < count; i++) boneSearchList.Add(current.GetChild(i));
            }
            return null;
        }
    }
}
