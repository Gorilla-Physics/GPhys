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
using System.Threading.Tasks;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class CityScanner : GNPC, IGPhysObservable
    {
        public enum ScannerType
        {
            CityScanner,
            ShieldScanner,
        }
        public ScannerType Type = ScannerType.CityScanner;

        public enum ScannerFlyMode { Photo, Patrol, Fast, Chase, Spot, Attack, Dive, Follow }

        enum NpcState { Idle, Alert, Combat }

        const float HU = HL2Props.HU;

        const float SCANNER_ATTACK_NEAR_DIST = 150f;
        const float SCANNER_ATTACK_FAR_DIST = 300f;
        const float SCANNER_ATTACK_RANGE = 350f;
        const float SCANNER_ATTACK_MIN_DELAY = 8f;
        const float SCANNER_ATTACK_MAX_DELAY = 12f;
        const float SCANNER_MAX_SPEED = 250f;
        const float SCANNER_MAX_DIVE_BOMB_SPEED = 2500f;
        const float SCANNER_SQUAD_HELP_DIST = 4000f;

        const float SCANNER_CIT_INSPECT_DELAY = 10f;
        const float SCANNER_CIT_INSPECT_GROUND_DIST = 500f;
        const float SCANNER_CIT_INSPECT_FLY_DIST = 1500f;
        const float SCANNER_CIT_INSPECT_LENGTH = 5f;
        const float SCANNER_HINT_INSPECT_LENGTH = 5f;
        const float SCANNER_SOUND_INSPECT_LENGTH = 5f;
        const float SCANNER_HINT_INSPECT_DELAY = 15f;
        const float SPOTLIGHT_WIDTH = 32f;
        const float SCANNER_SPOTLIGHT_NEAR_DIST = 64f;
        const float SCANNER_SPOTLIGHT_FAR_DIST = 256f;
        const float SCANNER_SPOTLIGHT_FLY_HEIGHT = 72f;
        const float SCANNER_NOSPOTLIGHT_FLY_HEIGHT = 72f;
        const float SCANNER_FLASH_MAX_VALUE = 240f;
        const float SCANNER_PHOTO_NEAR_DIST = 64f;
        const float SCANNER_PHOTO_FAR_DIST = 128f;
        const float SCANNER_FOLLOW_DIST = 128f;
        const float SCANNER_SCOUT_MAX_SPEED = 150f;

        const float sk_scanner_health = 30f;
        const float sk_scanner_dmg_dive = 25f;

        const float SV_GRAVITY = 600f;
        const float LOOK_DISTANCE = 2048f;
        const float FIELD_OF_VIEW = 0.2f;
        const float ENEMY_DISCARD_TIME = 60f;
        const float TICK_INTERVAL = 0.015f;
        const float HULL_RADIUS = 8f;

        const float COMBAT_SOUND_RADIUS = 1500f;
        const float PLAYER_SOUND_RADIUS = 250f;

        public static readonly GConsole.ConVar gordon_precriminal = new GConsole.ConVar("gordon_precriminal", "0",
            "While 1, scanners are neutral to players and photograph them instead of attacking (HL2 global state).");
        public static readonly GConsole.ConVar g_debug_cscanner = new GConsole.ConVar("g_debug_cscanner", "0",
            "Draw city scanner movement traces.");

        static readonly List<CityScanner> s_Scanners = new List<CityScanner>();
        static readonly HashSet<Hint> s_LockedHints = new HashSet<Hint>();

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);

        public override bool CanBleed => false;
        public override string NpcClass => "Combine";

        public override Vector3 EyePosition() => transform.position + Vector3.up * (10f * HU);

        public Rigidbody rb;
        public Animator animator;
        public Camera ScannerCamera;
        public ParticleSystem effect;

        public bool m_bShouldInspect = true;
        public bool m_bOnlyInspectPlayers = false;
        public bool m_bNeverInspectPlayers = false;
        public bool m_bNoLight = false;
        public float m_flSpotlightMaxLength = 500f;
        public float m_flSpotlightGoalWidth = 100f;
        public bool StriderScout;

        bool m_bIsClawScanner;
        bool m_bIsOpen;

        ScannerFlyMode m_nFlyMode = ScannerFlyMode.Patrol;
        float m_flFlyNoiseBase;
        float m_flEngineStallTime;
        Vector3 m_vecDiveBombDirection;
        float m_flDiveBombRollForce;
        float m_flGoalOverrideDistance;
        float m_flAttackNearDist = SCANNER_ATTACK_NEAR_DIST;
        float m_flAttackFarDist = SCANNER_ATTACK_FAR_DIST;
        float m_flAttackRange = SCANNER_ATTACK_RANGE;
        float m_flNextAttack;
        bool m_bHasSpoken;
        bool m_takedamage = true;
        bool m_bDiving;
        bool m_bKilled;
        bool m_bGibbed;
        float m_flNextDiveSoundThink = -1f;
        HL2FXLibrary.SmokeTrail m_pSmokeTrail;

        float m_flSpeed;
        Vector3 m_vCurrentVelocity;
        Vector3 m_vCurrentBanking;
        Vector3 m_vNoiseMod;
        Vector3 m_vLastPatrolDir;
        float m_fHeadYaw;

        float m_flPoseTail, m_flPoseDynamo, m_flPoseFaceVert, m_flPoseFaceHoriz;
        float m_flShownTail, m_flShownVert, m_flShownHoriz, m_flDynamoRate;

        Transform m_hTarget;
        Vector3 m_vInspectPos;
        bool m_bHasInspectPos;
        float m_fInspectEndTime;
        float m_fCheckCitizenTime;
        float m_fCheckHintTime;
        Hint m_pHintNode;
        float m_fNextPhotographTime;
        bool m_bPhotoTaken;

        bool m_hSpotlight;
        Vector3 m_vSpotlightTargetPos;
        Vector3 m_vSpotlightCurrentPos;
        Vector3 m_vSpotlightDir;
        Vector3 m_vSpotlightAngVelocity;
        float m_flSpotlightCurLength;
        float m_fNextSpotlightTime;
        Vector3 m_vSpotEndPos, m_vSpotEndVel;
        float m_flSpotEndAlpha = 1f, m_flBeamWidth = SPOTLIGHT_WIDTH, m_flBeamFadeLength;

        NpcState m_NPCState = NpcState.Idle;
        Transform m_hEnemy;
        Vector3 m_vEnemyLKP;
        float m_flLastSeenEnemy;
        Vector3 m_vLastDamagePos;
        Vector3 m_vecAttackDir;
        bool m_bHasDamagePos;

        [Flags]
        enum Cond : uint
        {
            None = 0,
            NewEnemy = 1 << 0,
            SeeEnemy = 1 << 1,
            LostEnemy = 1 << 2,
            EnemyDead = 1 << 3,
            LightDamage = 1 << 4,
            HeavyDamage = 1 << 5,
            HearCombat = 1 << 6,
            HearDanger = 1 << 7,
            HearPlayer = 1 << 8,
            CanMeleeAttack1 = 1 << 9,
            TooFarToAttack = 1 << 10,
            NotFacingAttack = 1 << 11,
            ScannerFlyClear = 1 << 12,
            ScannerFlyBlocked = 1 << 13,
            HaveInspectTarget = 1 << 14,
            InspectDone = 1 << 15,
            CanPhotograph = 1 << 16,
            SpotOnTarget = 1 << 17,
            Provoked = 1 << 18,
        }
        Cond m_Conditions;
        Cond m_PendingConditions;

        struct HeardSound { public Vector3 pos; public Transform owner; public bool danger, player; public float time; }
        readonly List<HeardSound> m_HeardSounds = new List<HeardSound>();
        ASOPM m_AudioMonitor;

        readonly List<Vector3> m_Route = new List<Vector3>();
        int m_iRouteIndex;
        bool m_bGoalActive;
        bool m_bGoalReached;
        float m_flGoalTolerance = 32f;
        Transform m_hGoalTarget;

        Transform m_BoneNeck, m_BoneTail, m_BoneDynamo, m_AttachLight, m_HoldMine;

        static UnityEngine.Audio.AudioMixerGroup s_SoundsMixerGroup;
        static UnityEngine.Audio.AudioMixerGroup SoundsMixerGroup
        {
            get
            {
                if (s_SoundsMixerGroup) return s_SoundsMixerGroup;
                try { s_SoundsMixerGroup = Plugin.Instance.mainMixer.FindMatchingGroups("Sounds")[0]; }
                catch (Exception e) { Log.Chatty($"CityScanner.SoundsMixerGroup shrugged off {e.GetType().Name}: {e.Message}"); }
                return s_SoundsMixerGroup;
            }
        }
        Vector3 m_DynamoAxis = Vector3.right;
        CombineMine m_hMine;
        float m_flCloseUpEnd = -1f;
        float m_flFlareEnd = -1f;

        AudioSource m_ChanVoice, m_ChanWeapon, m_ChanItem, m_ChanBody, m_ChanStatic, m_EngineSource;
        float m_flEngineVolume, m_flEngineTargetVolume, m_flEnginePitch = 1f, m_flEngineFadeIn;

        Billboard m_pEyeFlash;
        SourceBeam m_pBeam;
        SpotLightDecal m_pSpotDecal;
        float m_flLastPhotoCapture = -100f;

        enum Chan { Voice, Weapon, Item, Body, Static }

        class SoundEntry
        {
            public Chan channel;
            public float volume, pitchMin, pitchMax, soundLevel;
            public string[] waves;
        }

        static SoundEntry S(Chan c, float vol, float pMin, float pMax, float db, params string[] waves) =>
            new SoundEntry { channel = c, volume = vol, pitchMin = pMin, pitchMax = pMax, soundLevel = db, waves = waves };

        static readonly Dictionary<string, SoundEntry> s_CScannerSounds = new Dictionary<string, SoundEntry>
        {
            { "Shoot", S(Chan.Body, 1f, 100, 100, 90, "scanner_electric1", "scanner_electric2") },
            { "Alert", S(Chan.Item, 1f, 100, 150, 90, "scanner_scan5", "scanner_alert1") },
            { "Die", S(Chan.Voice, 1f, 100, 100, 120, "scanner_explode_crash2") },
            { "Combat", S(Chan.Voice, 0.65f, 165, 195, 85, "scanner_scan_loop1", "scanner_scan_loop2", "scanner_combat_loop1") },
            { "Idle", S(Chan.Voice, 0.6f, 90, 110, 70, "scanner_scan1", "scanner_scan2", "scanner_scan4", "scanner_blip1") },
            { "Pain", S(Chan.Voice, 1f, 100, 120, 90, "scanner_pain1", "scanner_pain2", "scanner_talk1", "scanner_siren2", "cbot_servoscared") },
            { "TakePhoto", S(Chan.Weapon, 0.5f, 100, 100, 75, "scanner_photo1") },
            { "AttackFlash", S(Chan.Weapon, 0.5f, 70, 70, 75, "scanner_photo1") },
            { "DiveBomb", S(Chan.Weapon, 1f, 100, 100, 90, "scanner_siren2") },
            { "DiveBombFlyby", S(Chan.Static, 1f, 95, 105, 120, "scanner_nearmiss1", "scanner_nearmiss2") },
            { "Attention", S(Chan.Voice, 1f, 100, 100, 75, "scanner_scan3", "scanner_scan2") },
            { "Scan", S(Chan.Voice, 1f, 100, 100, 75, "scanner_scan3", "scanner_scan2") },
            { "Proceed", S(Chan.Voice, 1f, 100, 100, 75, "scanner_scan3", "scanner_scan2") },
            { "Curious", S(Chan.Voice, 1f, 100, 100, 75, "scanner_scan3", "scanner_scan2") },
        };

        static readonly Dictionary<string, SoundEntry> s_SScannerSounds = new Dictionary<string, SoundEntry>
        {
            { "Shoot", S(Chan.Body, 1f, 100, 100, 90, "scanner_electric1", "scanner_electric2") },
            { "Alert", S(Chan.Item, 1f, 100, 120, 90, "scanner_talk2") },
            { "Die", S(Chan.Voice, 1f, 100, 100, 120, "cbot_energyexplosion1") },
            { "Combat", S(Chan.Voice, 0.45f, 100, 140, 85, "combat_scan_loop1", "combat_scan_loop2", "combat_scan_loop4", "combat_scan_loop6") },
            { "Idle", S(Chan.Voice, 0.6f, 90, 110, 70, "combat_scan3", "combat_scan5") },
            { "Pain", S(Chan.Voice, 0.5f, 100, 105, 90, "combat_scan4", "cbot_servochatter") },
            { "TakePhoto", S(Chan.Weapon, 0.5f, 100, 100, 75, "combat_scan1") },
            { "AttackFlash", S(Chan.Weapon, 0.5f, 140, 140, 75, "combat_scan2") },
            { "DiveBomb", S(Chan.Weapon, 1f, 100, 100, 90, "combat_scan4") },
            { "DiveBombFlyby", S(Chan.Static, 1f, 95, 105, 120, "scanner_nearmiss1", "scanner_nearmiss2") },
            { "DeployMine", S(Chan.Item, 1f, 100, 100, 90, "scanner_siren1") },
            { "Attention", S(Chan.Voice, 1f, 100, 100, 75, "scanner_scan3", "scanner_scan2") },
            { "Scan", S(Chan.Voice, 1f, 100, 100, 75, "scanner_scan3", "scanner_scan2") },
            { "Proceed", S(Chan.Voice, 1f, 100, 100, 75, "scanner_scan3", "scanner_scan2") },
            { "Curious", S(Chan.Voice, 1f, 100, 100, 75, "scanner_scan3", "scanner_scan2") },
        };

        string GetEngineSound() => m_bIsClawScanner ? "combat_scan_loop6" : "cbot_fly_loop";

        static readonly HashSet<string> s_MissingClips = new HashSet<string>();

        static AudioClip TryClip(string name)
        {
            if (s_MissingClips.Contains(name)) return null;
            var clip = PrecacheAsset<AudioClip>(name);
            if (clip == null) s_MissingClips.Add(name);
            return clip;
        }

        static AudioClip LoadClip(string[] waves, int pick)
        {
            AudioClip clip = TryClip(waves[pick]);
            for (int i = 0; clip == null && i < waves.Length; i++)
                clip = TryClip(waves[i]);
            return clip;
        }

        static float SoundLevelRadius(float db) => 1000f / (db > 50f ? 20f / (db - 50f) : 4f);

        AudioSource MakeChannel(string name)
        {
            var go = new GameObject("ScannerChan_" + name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.spatialBlend = 1f;
            s.playOnAwake = false;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.outputAudioMixerGroup = SoundsMixerGroup;
            return s;
        }

        static void ApplySoundLevel(AudioSource s, float db)
        {
            float r = SoundLevelRadius(db) * HU;
            s.minDistance = r * 0.1f;
            s.maxDistance = r * 2f;
        }

        AudioSource Channel(Chan c)
        {
            switch (c)
            {
                case Chan.Voice: return m_ChanVoice;
                case Chan.Weapon: return m_ChanWeapon;
                case Chan.Item: return m_ChanItem;
                case Chan.Body: return m_ChanBody;
                default: return m_ChanStatic;
            }
        }

        void ScannerEmitSound(string name, bool detached = false)
        {
            var table = m_bIsClawScanner ? s_SScannerSounds : s_CScannerSounds;
            if (!table.TryGetValue(name, out var e)) return;
            m_bHasSpoken = true;

            AudioClip clip = LoadClip(e.waves, Random.Range(0, e.waves.Length));
            if (clip == null) return;
            float pitch = Random.Range(e.pitchMin, e.pitchMax) / 100f;

            if (detached)
            {
                var go = new GameObject("ScannerSound_" + name);
                go.transform.position = transform.position;
                var s = go.AddComponent<AudioSource>();
                s.spatialBlend = 1f;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.outputAudioMixerGroup = SoundsMixerGroup;
                ApplySoundLevel(s, e.soundLevel);
                s.clip = clip; s.volume = e.volume; s.pitch = pitch;
                s.Play();
                Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
                return;
            }

            var src = Channel(e.channel);
            if (src == null) return;
            ApplySoundLevel(src, e.soundLevel);
            src.pitch = pitch;
            if (e.channel == Chan.Static)
            {
                GlobalEffects.AudioEffects.Instance?.HandleNewAudioSourcePlayOneShot(src, clip, e.volume);
                src.PlayOneShot(clip, e.volume);
            }
            else
            {
                src.Stop();
                src.clip = clip;
                src.volume = e.volume;
                src.Play();
            }
        }

        void PlayFlySound()
        {
            if (m_EngineSource == null) return;
            if (!m_EngineSource.isPlaying)
            {
                m_EngineSource.clip = TryClip(GetEngineSound());
                if (m_EngineSource.clip == null) return;
                m_EngineSource.loop = true;
                ApplySoundLevel(m_EngineSource, 75f);
                m_flEngineVolume = 0f;
                m_flEngineFadeIn = Time.time + 2f;
                m_EngineSource.volume = 0f;
                m_EngineSource.Play();
            }

            float speed = m_vCurrentVelocity.magnitude;
            m_flEngineTargetVolume = 0.25f + (0.75f * (speed / GetMaxSpeed()));
            m_flEnginePitch = Mathf.Min(255f, 80f + (20f * (speed / GetMaxSpeed()))) / 100f;
        }

        void UpdateEngineSound()
        {
            if (m_EngineSource == null || !m_EngineSource.isPlaying) return;
            float rate = Time.time < m_flEngineFadeIn ? 0.5f : 10f;
            m_flEngineVolume = Mathf.MoveTowards(m_flEngineVolume, Mathf.Clamp01(m_flEngineTargetVolume), rate * Time.deltaTime);
            m_EngineSource.volume = m_flEngineVolume;
            m_EngineSource.pitch = Mathf.MoveTowards(m_EngineSource.pitch, m_flEnginePitch, 10f * Time.deltaTime);
        }

        void StopLoopingSounds()
        {
            if (m_EngineSource != null) m_EngineSource.Stop();
        }

        protected override void Start()
        {
            isCombine = true;
            m_bIsClawScanner = Type == ScannerType.ShieldScanner;
            if (m_bIsClawScanner) StriderScout = true;
            maxHealth = sk_scanner_health;
            deathCreatesRagdoll = false;
            using (PerfProbe.Time("CityScanner.base.Start")) base.Start();

            rb = GetComponent<Rigidbody>();
            animator = GetComponentInChildren<Animator>();
            ScannerCamera = GetComponentInChildren<Camera>(true);
            var vfx = transform.FindBone("vfx_MuzzleFlash_02");
            if (vfx) effect = vfx.GetComponent<ParticleSystem>();

            if (rb)
            {
                rb.useGravity = false;
                rb.isKinematic = false;
                rb.ResetCenterOfMass();
                rb.ResetInertiaTensor();
                rb.mass = m_bIsClawScanner ? 68.13f : 8.70f;
                rb.linearDamping = 0.01f;
                rb.angularDamping = m_bIsClawScanner ? 1f : 1.5f;
            }

            m_BoneNeck = transform.FindBone("Scanner.Neck");
            m_BoneTail = transform.FindBone("Scanner.Tail");
            m_BoneDynamo = transform.FindBone("Scanner.Dynamo");
            m_AttachLight = transform.FindBone("Scanner.Eye") ?? transform.FindBone("Eyebase_T") ?? vfx ?? transform;
            m_HoldMine = transform.FindBone("HoldMine");
            if (m_BoneDynamo) m_DynamoAxis = ClosestLocalAxis(m_BoneDynamo, transform.up);

            foreach (var b in GetComponentsInChildren<Behaviour>(true))
                if (b && b.GetType().Name == "RigBuilder") b.enabled = false;

            m_ChanVoice = MakeChannel("Voice");
            m_ChanWeapon = MakeChannel("Weapon");
            m_ChanItem = MakeChannel("Item");
            m_ChanBody = MakeChannel("Body");
            m_ChanStatic = MakeChannel("Static");
            m_EngineSource = MakeChannel("Engine");
            foreach (var old in GetComponents<AudioSource>()) old.Stop();

            SpawnScanner();
            Activate();

            m_AudioMonitor = ASOPM.Instance;
            if (m_AudioMonitor != null)
            {
                m_AudioMonitor.OnAudioSourcePlay += OnHeardAudioSource;
                m_AudioMonitor.OnAudioSourcePlayOneShot += OnHeardOneShot;
                m_AudioMonitor.OnLocalFootstep += OnHeardPlayer;
                m_AudioMonitor.OnLocalHandTap += OnHeardPlayer;
            }

            s_Scanners.Add(this);
        }

        void SpawnScanner()
        {
            if (m_flSpotlightMaxLength <= 0) m_flSpotlightMaxLength = 500f;
            if (m_flSpotlightGoalWidth <= 0) m_flSpotlightGoalWidth = 100f;

            currentHealth = sk_scanner_health;
            m_bHasInspectPos = false;
            if (!m_hTarget) m_fInspectEndTime = 0f;
            m_fCheckCitizenTime = Time.time + SCANNER_CIT_INSPECT_DELAY;
            m_fCheckHintTime = Time.time + SCANNER_HINT_INSPECT_DELAY;
            m_fNextPhotographTime = 0f;
            m_hSpotlight = false;
            m_vSpotlightDir = transform.forward;
            m_vSpotlightAngVelocity = Vector3.zero;
            m_fNextSpotlightTime = 0f;
            if (!m_hTarget) m_nFlyMode = ScannerFlyMode.Patrol;
            m_vCurrentBanking = m_vSpotlightDir;
            m_flSpotlightCurLength = m_flSpotlightMaxLength;
            m_bPhotoTaken = false;

            m_fHeadYaw = 0f;
            m_pSmokeTrail = null;
            m_vCurrentVelocity = Vector3.zero;

            Vector3 bob;
            bob.x = Random.Range(-2f, 2f);
            bob.z = Random.Range(-2f, 2f);
            bob.y = Random.Range(2f, 4f);
            if (Random.Range(0, 2) == 1) bob.y *= -1f;
            m_vNoiseMod = bob;

            m_flSpeed = GetMaxSpeed();
            m_flFlyNoiseBase = Random.Range(0f, Mathf.PI);
            m_flNextAttack = Time.time;
            m_fHeadYaw = transform.eulerAngles.y;
        }

        void Activate()
        {
            m_pEyeFlash = Billboard.Create("ScannerEyeFlash", m_AttachLight, Vector3.zero);
            if (m_pEyeFlash != null)
            {
                m_pEyeFlash.SetScale(1.4f);
                m_pEyeFlash.SetBrightness(0);
            }
        }

        static Vector3 ClosestLocalAxis(Transform bone, Vector3 worldAxis)
        {
            Vector3 best = Vector3.right; float bestDot = -1f;
            foreach (var a in new[] { Vector3.right, Vector3.up, Vector3.forward })
            {
                float d = Mathf.Abs(Vector3.Dot(bone.TransformDirection(a), worldAxis));
                if (d > bestDot) { bestDot = d; best = a; }
            }
            return best;
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            s_Scanners.Remove(this);
            if (m_AudioMonitor != null)
            {
                m_AudioMonitor.OnAudioSourcePlay -= OnHeardAudioSource;
                m_AudioMonitor.OnAudioSourcePlayOneShot -= OnHeardOneShot;
                m_AudioMonitor.OnLocalFootstep -= OnHeardPlayer;
                m_AudioMonitor.OnLocalHandTap -= OnHeardPlayer;
                m_AudioMonitor = null;
            }
            ClearHintNode();
            SpotlightDestroy();
            m_pBeam?.Destroy(); m_pBeam = null;
            m_pSpotDecal?.Destroy(); m_pSpotDecal = null;
            if (m_pSmokeTrail != null) { m_pSmokeTrail.Remove(); m_pSmokeTrail = null; }
            if (m_pEyeFlash != null) Destroy(m_pEyeFlash.gameObject);
        }

        float m_flLastThink = -1f;

        protected override void Think()
        {
            if (IsNetworkReplica || isBeingMindControlled || NpcPossession.Controls(this)) return;
            using (PerfProbe.Time("CityScanner.NPCThink")) NPCThink();
        }

        protected override void Update()
        {
            base.Update();
            if (m_bGibbed || rb == null) return;

            if (isDead && m_bDiving && !IsNetworkReplica && Time.time - m_flLastThink >= 0.1f)
                NPCThink();

            if (m_bDiving && m_flNextDiveSoundThink >= 0f && Time.time >= m_flNextDiveSoundThink)
                DiveBombSoundThink();

            if (m_hSpotlight)
                m_vSpotEndPos += m_vSpotEndVel * (HU * Time.deltaTime);

            UpdateEngineSound();
            UpdateAnimator();
        }

        void NPCThink()
        {
            float flInterval = m_flLastThink < 0f ? 0.1f : Mathf.Clamp(Time.time - m_flLastThink, 0.01f, 0.25f);
            m_flLastThink = Time.time;

            if (ShouldPlayIdleSound())
                IdleSound();

            PerformSensing();
            GatherConditions();
            PrescheduleThink();
            if (m_bDiving || MapPath?.Steering != true) MaintainSchedule();

            OverrideMove(flInterval);

            SpotlightUpdate();
        }

        bool ShouldPlayIdleSound() => !m_bDiving && Random.Range(0, 26) == 0;

        void IdleSound() => ScannerEmitSound(m_NPCState == NpcState.Combat ? "Combat" : "Idle");

        void PainSound() => ScannerEmitSound("Pain");

        void SpeakSentence(int sentenceType)
        {
            switch (sentenceType)
            {
                case 0: ScannerEmitSound("Attention"); break;
                case 1: ScannerEmitSound("Scan"); break;
                case 2: ScannerEmitSound("Proceed"); break;
                case 3: ScannerEmitSound("Curious"); break;
            }
        }

        void PrescheduleThink()
        {
            if (m_flFlareEnd >= 0f && Time.time >= m_flFlareEnd)
            {
                m_flFlareEnd = -1f;
                SetActivity(Act.Idle);
            }
        }

        static readonly List<Transform> s_Candidates = new List<Transform>(64);

        enum Disposition { Like, Neutral, Hate }

        static bool IsPlayerTransform(Transform t)
        {
            if (t == null) return false;
            if (t == GlobalGorillaTransform) return true;
            return sharedPotentialTargets.Contains(t) && !t.GetComponentInParent<GNPC>();
        }

        static bool IsLocalPlayer(Transform t) => t != null && t == GlobalGorillaTransform;

        Disposition IRelationType(Transform t)
        {
            if (t == null) return Disposition.Neutral;
            if (SourceMapCanTarget?.Invoke(t) is bool hostile) return hostile ? Disposition.Hate : Disposition.Neutral;
            if (IsPlayerTransform(t))
                return gordon_precriminal.GetBool() ? Disposition.Neutral : Disposition.Hate;
            var npc = t.GetComponentInParent<GNPC>();
            if (npc == null) return Disposition.Neutral;
            if (npc.IsCombine || npc.NpcClass == "Combine") return Disposition.Like;
            switch (npc.NpcClass)
            {
                case "Friendly":
                case "FriendlyButHostile":
                    string n = npc.GetType().Name;
                    if (n == "Boid" || n == "Protozoan" || n == "Chumtoad" || npc is GVehicle) return Disposition.Neutral;
                    return Disposition.Hate;
                case "Xen-AntlionSpecies":
                    return Disposition.Hate;
            }
            return Disposition.Neutral;
        }

        static bool EntAlive(Transform t)
        {
            if (t == null) return false;
            var npc = t.GetComponentInParent<GNPC>();
            return npc == null || !npc.IsDead;
        }

        static Vector3 EntEyePosition(Transform t)
        {
            var npc = t.GetComponentInParent<GNPC>();
            return npc != null && !IsPlayerTransform(t) ? npc.EyePosition() : t.position;
        }

        Vector3 EntOrigin(Transform t)
        {
            var npc = t.GetComponentInParent<GNPC>();
            if (npc != null && !IsPlayerTransform(t)) return npc.transform.position;
            Vector3 head = t.position;
            return Physics.Raycast(head, Vector3.down, out RaycastHit hit, 72f * HU, groundLayer, QueryTriggerInteraction.Ignore)
                ? hit.point : head - Vector3.up * (64f * HU);
        }

        void RefreshCandidates()
        {
            s_Candidates.Clear();
            sharedPotentialTargets.RemoveAll(t => t == null);
            var local = GlobalGorillaTransform;
            if (local != null) s_Candidates.Add(local);
            for (int i = 0; i < sharedPotentialTargets.Count; i++)
                if (sharedPotentialTargets[i] != local) s_Candidates.Add(sharedPotentialTargets[i]);
            var npcs = GNPC.TargetableNPCs;
            for (int i = 0; i < npcs.Count; i++)
            {
                var n = npcs[i];
                if (n == null || n == this || n.IsDead) continue;
                s_Candidates.Add(n.transform);
            }
        }

        bool FInViewCone(Vector3 pos)
        {
            Vector3 los = pos - transform.position; los.y = 0f;
            if (los.sqrMagnitude < 1e-6f) return true;
            Vector3 facing = Quaternion.Euler(0f, m_fHeadYaw, 0f) * Vector3.forward;
            return Vector3.Dot(los.normalized, facing) > FIELD_OF_VIEW;
        }

        bool FVisible(Vector3 targetPos, Transform target)
        {
            Vector3 eye = EyePosition();
            Vector3 d = targetPos - eye;
            float dist = d.magnitude;
            if (dist < 0.01f) return true;
            if (!Physics.Raycast(eye, d / dist, out RaycastHit hit, dist, groundLayer, QueryTriggerInteraction.Ignore))
                return true;
            if (hit.collider.transform.IsChildOf(transform)) return true;
            return target != null && hit.collider.transform.root == target.root;
        }

        void PerformSensing()
        {
            RefreshCandidates();

            bool sawEnemy = false;
            Transform best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < s_Candidates.Count; i++)
            {
                var c = s_Candidates[i];
                if (c == null || IRelationType(c) != Disposition.Hate || !EntAlive(c)) continue;
                Vector3 eye = EntEyePosition(c);
                float dist = Vector3.Distance(EyePosition(), eye) / HU;
                if (dist > LOOK_DISTANCE || !FInViewCone(eye) || !FVisible(eye, c)) continue;
                if (c == m_hEnemy)
                {
                    sawEnemy = true;
                    m_vEnemyLKP = EntOrigin(c);
                    m_flLastSeenEnemy = Time.time;
                }
                if (dist < bestDist) { bestDist = dist; best = c; }
            }

            Cond cond = Cond.None;
            if (m_hEnemy != null && (!EntAlive(m_hEnemy) || SourceMapCanTarget?.Invoke(m_hEnemy) == false))
            {
                cond |= Cond.EnemyDead;
                m_hEnemy = null;
            }
            else if (m_hEnemy == null && !ReferenceEquals(m_hEnemy, null))
            {
                m_hEnemy = null;
                cond |= Cond.EnemyDead;
            }

            if (best != null && (m_hEnemy == null || !sawEnemy) && best != m_hEnemy)
            {
                m_hEnemy = best;
                m_vEnemyLKP = EntOrigin(best);
                m_flLastSeenEnemy = Time.time;
                sawEnemy = true;
                cond |= Cond.NewEnemy;
            }

            if (m_hEnemy != null && !sawEnemy && Time.time - m_flLastSeenEnemy > ENEMY_DISCARD_TIME)
            {
                m_hEnemy = null;
                cond |= Cond.LostEnemy;
            }

            if (sawEnemy && m_hEnemy != null) cond |= Cond.SeeEnemy;
            m_Conditions = cond | m_PendingConditions;
            m_PendingConditions = Cond.None;

            if (m_hEnemy != null) SetState(NpcState.Combat);
            else if (m_NPCState == NpcState.Combat) SetState(NpcState.Alert);

            m_HeardSounds.RemoveAll(s => Time.time - s.time > 0.5f);
            for (int i = 0; i < m_HeardSounds.Count; i++)
            {
                var s = m_HeardSounds[i];
                float d = Vector3.Distance(transform.position, s.pos) / HU;
                if (s.player) { if (d <= PLAYER_SOUND_RADIUS) m_Conditions |= Cond.HearPlayer; }
                else if (d <= COMBAT_SOUND_RADIUS) m_Conditions |= s.danger ? Cond.HearDanger : Cond.HearCombat;
            }
            if ((m_Conditions & (Cond.HearCombat | Cond.HearDanger)) != 0 && m_NPCState == NpcState.Idle)
                SetState(NpcState.Alert);

            if ((m_Conditions & Cond.SeeEnemy) != 0)
            {
                Vector3 toEnemy = m_hEnemy.position - transform.position; toEnemy.y = 0f;
                float flDot = toEnemy.sqrMagnitude > 1e-6f
                    ? Vector3.Dot(toEnemy.normalized, Quaternion.Euler(0f, m_fHeadYaw, 0f) * Vector3.forward) : 1f;
                m_Conditions |= MeleeAttack1Conditions(flDot);
            }
        }

        void SetState(NpcState s)
        {
            if (m_NPCState == s) return;
            m_NPCState = s;
            if (!m_bIsClawScanner && animator) animator.SetBool("Alert", s != NpcState.Idle);
        }

        Cond MeleeAttack1Conditions(float flDot)
        {
            if (m_hEnemy == null) return Cond.None;
            Vector3 d = EntOrigin(m_hEnemy) - transform.position; d.y = 0f;
            float vEnemyDist2D = d.magnitude / HU;
            if (m_flNextAttack > Time.time) return Cond.None;
            if (vEnemyDist2D > m_flAttackRange) return Cond.TooFarToAttack;
            if (flDot < 0.7f) return Cond.NotFacingAttack;
            return Cond.CanMeleeAttack1;
        }

        Vector3 GetEnemyLKP() => m_vEnemyLKP;

        bool IsEnemyPlayerInSuit()
        {
            if (!IsLocalPlayer(m_hEnemy)) return false;
            try { return HEVSuit.Instance != null && HEVSuit.Instance.hevEquiped; } catch { return false; }
        }

        static readonly string[] s_CombatWords = { "shot", "shoot", "fire", "gun", "bullet", "pistol", "smg", "ar2", "357", "rifle", "crossbow", "rpg", "mp5", "glock" };
        static readonly string[] s_DangerWords = { "explo", "blast", "grenade", "boom", "bomb" };

        static bool HasWord(string name, string[] words)
        {
            for (int i = 0; i < words.Length; i++) if (name.Contains(words[i])) return true;
            return false;
        }

        void OnHeardAudioSource(AudioSource s) => Heard(s, s != null ? s.clip : null);

        bool OnHeardOneShot(AudioSource s, AudioClip clip, float volume) { Heard(s, clip); return false; }

        void Heard(AudioSource s, AudioClip clip)
        {
            if (this == null || s == null || clip == null || isDead) return;
            if (s.transform.IsChildOf(transform) || s.spatialBlend < 0.5f) return;
            string n = clip.name.ToLowerInvariant();
            if (n.Contains("scanner") || n.Contains("cbot")) return;
            bool danger = HasWord(n, s_DangerWords);
            if (!danger && !HasWord(n, s_CombatWords)) return;

            Transform owner = null;
            var npc = s.GetComponentInParent<GNPC>();
            if (npc != null) owner = npc.transform;
            else if (s.GetComponentInParent<VRRig>() || s.GetComponentInParent<GorillaLocomotion.GTPlayer>()) owner = GlobalGorillaTransform;
            m_HeardSounds.Add(new HeardSound { pos = s.transform.position, owner = owner, danger = danger, time = Time.time });
        }

        void OnHeardPlayer(Vector3 pos)
        {
            if (this == null || isDead) return;
            m_HeardSounds.Add(new HeardSound { pos = pos, owner = GlobalGorillaTransform, player = true, time = Time.time });
        }

        bool GetBestSound(out HeardSound best)
        {
            best = default;
            float bestDist = float.MaxValue;
            bool found = false;
            foreach (var s in m_HeardSounds)
            {
                if (s.player) continue;
                float d = Vector3.Distance(transform.position, s.pos) / HU;
                if (d > COMBAT_SOUND_RADIUS) continue;
                if (s.danger) d *= 0.5f;
                if (d < bestDist) { bestDist = d; best = s; found = true; }
            }
            return found;
        }

        bool HasCondition(Cond c) => (m_Conditions & c) != 0;
        void SetCondition(Cond c) => m_Conditions |= c;
        void ClearCondition(Cond c) => m_Conditions &= ~c;

        bool MovingToInspectTarget()
        {
            if (m_nFlyMode == ScannerFlyMode.Photo && !m_bPhotoTaken) return true;
            if (HaveInspectTarget() && m_bGoalActive) return true;
            return false;
        }

        void GatherConditions()
        {
            ClearCondition(Cond.InspectDone | Cond.HaveInspectTarget | Cond.SpotOnTarget | Cond.CanPhotograph);

            if (m_hEnemy != null) return;

            if (MovingToInspectTarget())
                m_fInspectEndTime = Time.time + SCANNER_CIT_INSPECT_LENGTH;

            if (HaveInspectTarget() && Time.time > m_fInspectEndTime && m_nFlyMode != ScannerFlyMode.Follow)
            {
                SetCondition(Cond.InspectDone);
                m_fCheckCitizenTime = Time.time + SCANNER_CIT_INSPECT_DELAY;
                m_fCheckHintTime = Time.time + SCANNER_HINT_INSPECT_DELAY;
                ClearInspectTarget();
            }

            if ((HasCondition(Cond.HearCombat) || HasCondition(Cond.HearDanger)) && m_nFlyMode != ScannerFlyMode.Follow)
            {
                if (GetBestSound(out var sound))
                {
                    if (sound.owner != null)
                    {
                        if (IRelationType(sound.owner) != Disposition.Like && FVisible(EntEyePosition(sound.owner), sound.owner))
                            SetInspectTargetToEnt(sound.owner, SCANNER_SOUND_INSPECT_LENGTH);
                    }
                    else
                    {
                        SetInspectTargetToPos(sound.pos, SCANNER_SOUND_INSPECT_LENGTH);
                    }
                    m_nFlyMode = Random.Range(0, 3) == 0 ? ScannerFlyMode.Spot : ScannerFlyMode.Photo;
                }
            }

            if (Time.time > m_fCheckCitizenTime && !HaveInspectTarget())
            {
                Transform pBestEntity = BestInspectTarget();
                if (pBestEntity != null)
                {
                    SetInspectTargetToEnt(pBestEntity, SCANNER_CIT_INSPECT_LENGTH);
                    m_nFlyMode = Random.Range(0, 4) == 0 ? ScannerFlyMode.Spot : ScannerFlyMode.Photo;
                    SetCondition(Cond.HaveInspectTarget);
                }
            }

            if (Time.time > m_fCheckHintTime && !HaveInspectTarget())
            {
                Hint hint = FindWindowHint();
                if (hint != null)
                {
                    m_fCheckHintTime = Time.time + SCANNER_HINT_INSPECT_DELAY;
                    m_nFlyMode = Random.Range(0, 3) == 0 ? ScannerFlyMode.Spot : ScannerFlyMode.Photo;
                    SetInspectTargetToHint(hint, SCANNER_HINT_INSPECT_LENGTH);
                    SetCondition(Cond.HaveInspectTarget);
                }
            }

            if (m_hSpotlight && HaveInspectTarget() && m_vSpotEndVel.magnitude < 25f)
            {
                if (m_hTarget != null)
                {
                    float fInspectDist = (m_vSpotlightTargetPos - m_vSpotlightCurrentPos).magnitude / HU;
                    if (fInspectDist < 100f) SetCondition(Cond.SpotOnTarget);
                }
                else
                {
                    Vector3 vTargetDir = (SpotlightTargetPos() - transform.position).normalized;
                    if (Vector3.Dot(vTargetDir, m_vSpotlightDir) > 0.95f) SetCondition(Cond.SpotOnTarget);
                }
            }

            if (m_nFlyMode == ScannerFlyMode.Photo)
            {
                if (Time.time > m_fNextPhotographTime && HaveInspectTarget() && m_vCurrentVelocity.sqrMagnitude < 64f * 64f)
                {
                    Vector3 d = InspectTargetPosition() - transform.position; d.y = 0f;
                    float fInspectDist = d.magnitude / HU;
                    if (fInspectDist > SCANNER_PHOTO_NEAR_DIST && fInspectDist < SCANNER_PHOTO_FAR_DIST)
                    {
                        float diff = AngleDiffSource(SourceYaw(transform.eulerAngles.y), SourceYaw(VecToYaw(InspectTargetPosition() - transform.position)));
                        if (diff < 4f)
                        {
                            Vector3 from = transform.position, to = InspectTargetPosition();
                            if (!Physics.Linecast(from, to, out RaycastHit hit, groundLayer, QueryTriggerInteraction.Ignore) ||
                                hit.collider.transform.IsChildOf(transform) ||
                                (m_hTarget != null && hit.collider.transform.root == m_hTarget.root))
                                SetCondition(Cond.CanPhotograph);
                        }
                    }
                }
            }
        }

        Transform BestInspectTarget()
        {
            if (!m_bShouldInspect) return null;

            Vector3 vSearchOrigin;
            float fSearchDist;
            if (m_hSpotlight)
            {
                vSearchOrigin = m_vSpotEndPos;
                fSearchDist = SCANNER_CIT_INSPECT_GROUND_DIST;
            }
            else
            {
                vSearchOrigin = WorldSpaceCenter();
                fSearchDist = SCANNER_CIT_INSPECT_FLY_DIST;
            }

            if (m_bOnlyInspectPlayers)
            {
                var p = GlobalGorillaTransform;
                if (p == null) return null;
                return Vector3.Distance(WorldSpaceCenter(), p.position) / HU <= fSearchDist ? p : null;
            }

            Transform pBestEntity = null;
            float fBestDist = float.MaxValue;
            for (int i = 0; i < s_Candidates.Count; i++)
            {
                var e = s_Candidates[i];
                if (e == null) continue;
                bool isPlayer = IsPlayerTransform(e);
                if (isPlayer && m_bNeverInspectPlayers) continue;
                if (Vector3.Distance(vSearchOrigin, EntOrigin(e)) / HU >= fSearchDist) continue;

                if (!isPlayer && IRelationType(e) != Disposition.Neutral) continue;
                if (!isPlayer && (e.GetComponentInParent<GNPC>() is GNPC npc) && npc.NpcClass != "Friendly") continue;
                if (!EntAlive(e)) continue;
                Vector3 eye = EntEyePosition(e);
                if (!FVisible(eye, e)) continue;

                float fTestDist = Vector3.Distance(transform.position, eye) / HU;
                if (fTestDist < fBestDist && IsValidInspectTarget(e))
                {
                    fBestDist = fTestDist;
                    pBestEntity = e;
                }
            }
            return pBestEntity;
        }

        bool IsValidInspectTarget(Transform e)
        {
            for (int i = 0; i < s_Scanners.Count; i++)
                if (s_Scanners[i] != null && s_Scanners[i] != this && s_Scanners[i].m_hTarget == e) return false;
            return IRelationType(e) != Disposition.Like;
        }

        void SetInspectTargetToEnt(Transform e, float fInspectDuration)
        {
            ClearInspectTarget();
            m_hTarget = e;
            m_fInspectEndTime = Time.time + fInspectDuration;
        }

        void SetInspectTargetToPos(Vector3 pos, float fInspectDuration)
        {
            ClearInspectTarget();
            m_vInspectPos = pos;
            m_bHasInspectPos = true;
            m_fInspectEndTime = Time.time + fInspectDuration;
        }

        void SetInspectTargetToHint(Hint hint, float fInspectDuration)
        {
            ClearInspectTarget();

            Vector3 vHintDir = Quaternion.Euler(0f, hint.transform.eulerAngles.y, 0f) * Vector3.forward;
            Vector3 vHintOrigin = hint.transform.position;
            if (!Physics.Raycast(vHintOrigin, vHintDir, out RaycastHit tr, 512f * HU, groundLayer, QueryTriggerInteraction.Ignore))
            {
                Log.Warn("[CityScanner] Scanner hint node not facing a surface!");
                return;
            }
            m_pHintNode = hint;
            s_LockedHints.Add(hint);
            m_vInspectPos = tr.point;
            m_bHasInspectPos = true;
            m_fInspectEndTime = Time.time + fInspectDuration;
        }

        Hint FindWindowHint()
        {
            Hint best = null;
            float bestDist = SCANNER_CIT_INSPECT_FLY_DIST;
            foreach (var h in Hint.activeHints)
            {
                if (h == null || h.hintType != Hint.Hint_e.HINT_WORLD_WINDOW || s_LockedHints.Contains(h)) continue;
                float d = Vector3.Distance(h.transform.position, transform.position) / HU;
                if (d < bestDist) { bestDist = d; best = h; }
            }
            return best;
        }

        void ClearHintNode()
        {
            if (m_pHintNode != null) s_LockedHints.Remove(m_pHintNode);
            m_pHintNode = null;
        }

        void ClearInspectTarget()
        {
            m_hTarget = null;
            ClearHintNode();
            m_bHasInspectPos = false;
        }

        bool HaveInspectTarget() => m_hTarget != null || m_bHasInspectPos;

        Vector3 InspectTargetPosition()
        {
            if (m_hTarget != null)
            {
                Vector3 vEyePos = EntEyePosition(m_hTarget);
                if (m_nFlyMode == ScannerFlyMode.Spot && !IsPlayerTransform(m_hTarget))
                {
                    Vector3 vInspectPos = vEyePos;
                    vInspectPos.y = GetFloorZ(vEyePos);
                    vInspectPos.y += (vEyePos.y - vInspectPos.y) * 0.75f;
                    return vInspectPos;
                }
                return vEyePos;
            }
            return m_vInspectPos;
        }

        float GetFloorZ(Vector3 pos)
        {
            return Physics.Raycast(pos + Vector3.up * (2f * HU), Vector3.down, out RaycastHit hit, 4096f * HU, groundLayer, QueryTriggerInteraction.Ignore)
                ? hit.point.y : pos.y - 4096f * HU;
        }

        void RequestInspectSupport()
        {
            for (int i = 0; i < s_Scanners.Count; i++)
            {
                var m = s_Scanners[i];
                if (m == null || m == this || m.m_bDiving || m.isDead) continue;
                m.HandleSupportRequest(this, m_hTarget, m_vInspectPos);
            }
        }

        void HandleSupportRequest(CityScanner source, Transform target, Vector3 pos)
        {
            if (m_hEnemy != null || HaveInspectTarget()) return;
            Vector3 where = target != null ? target.position : pos;
            if (Vector3.Distance(where, transform.position) / HU >= SCANNER_SQUAD_HELP_DIST) return;

            float fInspectTime = source.m_fInspectEndTime - Time.time;
            if (target != null) SetInspectTargetToEnt(target, fInspectTime);
            else SetInspectTargetToPos(pos, fInspectTime);
            SetSchedule(Random.Range(0, 3) == 0 ? Sched.PhotographHover : Sched.SpotlightHover);
        }

        enum Sched
        {
            None,
            ScannerPatrol, ScannerAttack, ScannerAttackHover, ScannerAttackDivebomb, ScannerChaseEnemy,
            ScannerChaseTarget, ScannerFollowHover, ScannerHeldByPhyscannon,
            SpotlightHover, SpotlightInspectPos, SpotlightInspectCit, PhotographHover, Photograph, AttackFlash,
            MoveToInspect, CScannerPatrol,
            IdleStand, SmallFlinch, TakeCoverFromOrigin,
        }

        enum TaskId
        {
            ScannerSetFlyPatrol, ScannerSetFlyChase, ScannerSetFlyAttack, ScannerSetFlyDive,
            CSetFlyPhoto, CSetFlySpot, CPhotograph, CAttackPreFlash, CAttackFlash, CSpotInspectOn, CSpotInspectWait,
            CSpotInspectOff, CClearInspectTarget, CGetPathToInspectTarget,
            SetToleranceDistance, SetRouteSearchTime, GetPathToRandomNode, RunPath, WaitForMovement, SetActivity, Wait,
            SetFailSchedule, GetPathToEnemy, GetPathToTarget, SpeakSentence, StopMoving, SmallFlinch, FindCoverFromOrigin,
        }

        enum Act { Idle, Walk, ScannerInspect, FlareStart, IdleAngry, Disarm }

        struct T
        {
            public TaskId id; public float data;
            public T(TaskId id, float data = 0f) { this.id = id; this.data = data; }
        }

        class Schedule
        {
            public Sched id; public T[] tasks; public Cond interrupts;
        }

        static Schedule Def(Sched id, Cond interrupts, params T[] tasks) => new Schedule { id = id, tasks = tasks, interrupts = interrupts };

        static readonly Dictionary<Sched, Schedule> s_Schedules = BuildSchedules();

        static Dictionary<Sched, Schedule> BuildSchedules()
        {
            var d = new Dictionary<Sched, Schedule>();
            void Add(Schedule s) => d[s.id] = s;

            Add(Def(Sched.ScannerPatrol,
                Cond.NewEnemy | Cond.SeeEnemy | Cond.HearCombat | Cond.HearDanger | Cond.HearPlayer | Cond.LightDamage | Cond.HeavyDamage | Cond.Provoked,
                new T(TaskId.ScannerSetFlyPatrol), new T(TaskId.SetToleranceDistance, 32), new T(TaskId.SetRouteSearchTime, 5),
                new T(TaskId.GetPathToRandomNode, 2000), new T(TaskId.RunPath), new T(TaskId.WaitForMovement)));

            Add(Def(Sched.ScannerAttack, Cond.TooFarToAttack | Cond.ScannerFlyBlocked | Cond.NewEnemy,
                new T(TaskId.ScannerSetFlyAttack), new T(TaskId.SetActivity, (float)Act.Idle), new T(TaskId.Wait, 0.1f)));

            Add(Def(Sched.ScannerAttackHover, Cond.TooFarToAttack | Cond.ScannerFlyBlocked | Cond.NewEnemy,
                new T(TaskId.ScannerSetFlyAttack), new T(TaskId.SetActivity, (float)Act.Idle), new T(TaskId.Wait, 0.1f)));

            Add(Def(Sched.ScannerAttackDivebomb, Cond.None,
                new T(TaskId.ScannerSetFlyDive), new T(TaskId.SetActivity, (float)Act.Idle), new T(TaskId.Wait, 10f)));

            Add(Def(Sched.ScannerChaseEnemy, Cond.ScannerFlyClear | Cond.NewEnemy | Cond.EnemyDead | Cond.LostEnemy,
                new T(TaskId.ScannerSetFlyChase), new T(TaskId.SetFailSchedule, (float)Sched.ScannerPatrol),
                new T(TaskId.SetToleranceDistance, 120), new T(TaskId.GetPathToEnemy), new T(TaskId.RunPath), new T(TaskId.WaitForMovement)));

            Add(Def(Sched.ScannerChaseTarget, Cond.ScannerFlyClear | Cond.NewEnemy,
                new T(TaskId.ScannerSetFlyChase), new T(TaskId.SetToleranceDistance, 64), new T(TaskId.GetPathToTarget),
                new T(TaskId.RunPath), new T(TaskId.WaitForMovement)));

            Add(Def(Sched.ScannerFollowHover, Cond.ScannerFlyBlocked,
                new T(TaskId.SetActivity, (float)Act.Idle), new T(TaskId.Wait, 0.1f)));

            Add(Def(Sched.ScannerHeldByPhyscannon, Cond.LightDamage | Cond.HeavyDamage,
                new T(TaskId.SetActivity, (float)Act.Idle), new T(TaskId.Wait, 5f)));

            Add(Def(Sched.CScannerPatrol,
                Cond.NewEnemy | Cond.SeeEnemy | Cond.HearCombat | Cond.HearDanger | Cond.HearPlayer | Cond.LightDamage | Cond.HeavyDamage | Cond.Provoked | Cond.HaveInspectTarget,
                new T(TaskId.CClearInspectTarget), new T(TaskId.ScannerSetFlyPatrol), new T(TaskId.SetToleranceDistance, 32),
                new T(TaskId.SetRouteSearchTime, 5), new T(TaskId.GetPathToRandomNode, 2000), new T(TaskId.RunPath), new T(TaskId.WaitForMovement)));

            Add(Def(Sched.SpotlightHover, Cond.SpotOnTarget | Cond.InspectDone | Cond.ScannerFlyBlocked | Cond.NewEnemy,
                new T(TaskId.CSetFlySpot), new T(TaskId.SetActivity, (float)Act.Walk), new T(TaskId.Wait, 1f)));

            Add(Def(Sched.SpotlightInspectPos, Cond.InspectDone | Cond.HearDanger | Cond.HearCombat | Cond.NewEnemy,
                new T(TaskId.CSetFlySpot), new T(TaskId.SetActivity, (float)Act.ScannerInspect), new T(TaskId.SpeakSentence, 3),
                new T(TaskId.Wait, 5f), new T(TaskId.CClearInspectTarget)));

            Add(Def(Sched.SpotlightInspectCit, Cond.NewEnemy,
                new T(TaskId.CSetFlySpot), new T(TaskId.SetActivity, (float)Act.ScannerInspect), new T(TaskId.SpeakSentence, 0),
                new T(TaskId.Wait, 1f), new T(TaskId.CSpotInspectOn), new T(TaskId.Wait, 2f), new T(TaskId.SpeakSentence, 1),
                new T(TaskId.Wait, 1f), new T(TaskId.CSpotInspectWait), new T(TaskId.Wait, 5f), new T(TaskId.SpeakSentence, 2),
                new T(TaskId.Wait, 1f), new T(TaskId.CSpotInspectOff), new T(TaskId.CClearInspectTarget)));

            Add(Def(Sched.PhotographHover, Cond.InspectDone | Cond.CanPhotograph | Cond.ScannerFlyBlocked | Cond.NewEnemy,
                new T(TaskId.CSetFlyPhoto), new T(TaskId.Wait, 2f)));

            Add(Def(Sched.Photograph, Cond.InspectDone | Cond.NewEnemy | Cond.EnemyDead,
                new T(TaskId.CSetFlyPhoto), new T(TaskId.CPhotograph)));

            Add(Def(Sched.AttackFlash, Cond.NewEnemy | Cond.EnemyDead,
                new T(TaskId.ScannerSetFlyAttack), new T(TaskId.SetActivity, (float)Act.Idle), new T(TaskId.CAttackPreFlash),
                new T(TaskId.CAttackFlash), new T(TaskId.Wait, 0.5f)));

            Add(Def(Sched.MoveToInspect, Cond.ScannerFlyClear | Cond.NewEnemy,
                new T(TaskId.SetFailSchedule, (float)Sched.ScannerPatrol), new T(TaskId.SetToleranceDistance, 128),
                new T(TaskId.CGetPathToInspectTarget), new T(TaskId.RunPath), new T(TaskId.WaitForMovement)));

            Add(Def(Sched.SmallFlinch, Cond.None,
                new T(TaskId.StopMoving), new T(TaskId.SmallFlinch)));
            Add(Def(Sched.TakeCoverFromOrigin, Cond.NewEnemy,
                new T(TaskId.StopMoving), new T(TaskId.FindCoverFromOrigin), new T(TaskId.RunPath), new T(TaskId.WaitForMovement)));
            return d;
        }

        enum TaskStatus { New, Running, Complete, Failed }

        Schedule m_pSchedule;
        int m_iScheduleTask;
        TaskStatus m_TaskStatus;
        Sched m_FailSchedule;
        bool m_bScheduleDone = true;
        float m_flWaitFinished;

        void SetWait(float t) => m_flWaitFinished = Time.time + t;
        void SetWait(float min, float max) => m_flWaitFinished = Time.time + Random.Range(min, max);
        bool IsWaitFinished() => Time.time >= m_flWaitFinished;
        void TaskComplete() => m_TaskStatus = TaskStatus.Complete;
        void TaskFail(string why) { m_TaskStatus = TaskStatus.Failed; if (g_debug_cscanner.GetBool()) Log.Info("[CityScanner] task failed: " + why); }
        bool IsCurSchedule(Sched s) => m_pSchedule != null && m_pSchedule.id == s;

        static Sched TranslateSchedule(Sched s)
        {
            switch (s)
            {
                case Sched.IdleStand: return Sched.ScannerPatrol;
                case Sched.ScannerPatrol: return Sched.CScannerPatrol;
            }
            return s;
        }

        void SetSchedule(Sched s)
        {
            s = TranslateSchedule(s);
            if (!s_Schedules.TryGetValue(s, out var sched)) return;
            m_flSpeed = GetMaxSpeed();
            ClearGoal();
            m_pSchedule = sched;
            m_iScheduleTask = 0;
            m_TaskStatus = TaskStatus.New;
            m_FailSchedule = Sched.None;
            m_bScheduleDone = false;
        }

        void MaintainSchedule()
        {
            if (m_pSchedule != null && !m_bScheduleDone && (m_Conditions & m_pSchedule.interrupts) != 0)
                m_bScheduleDone = true;

            for (int i = 0; i < 10; i++)
            {
                if (m_pSchedule == null || m_bScheduleDone)
                    SetSchedule(SelectSchedule());
                if (m_pSchedule == null) return;

                var task = m_pSchedule.tasks[m_iScheduleTask];
                if (m_TaskStatus == TaskStatus.New)
                {
                    m_TaskStatus = TaskStatus.Running;
                    StartTask(task);
                }
                if (m_TaskStatus == TaskStatus.Running)
                    RunTask(task);

                if (m_TaskStatus == TaskStatus.Complete)
                {
                    m_iScheduleTask++;
                    m_TaskStatus = TaskStatus.New;
                    if (m_iScheduleTask >= m_pSchedule.tasks.Length) m_bScheduleDone = true;
                    continue;
                }
                if (m_TaskStatus == TaskStatus.Failed)
                {
                    if (m_FailSchedule != Sched.None) SetSchedule(m_FailSchedule);
                    else m_bScheduleDone = true;
                    continue;
                }
                break;
            }
        }

        Sched SelectSchedule()
        {
            m_pEyeFlash?.SetBrightness(0);

            if (currentHealth <= 0)
            {
                m_flSpeed = SCANNER_MAX_DIVE_BOMB_SPEED;
                return Sched.ScannerAttackDivebomb;
            }

            if (HasCondition(Cond.LightDamage) || HasCondition(Cond.HeavyDamage))
            {
                if (m_NPCState == NpcState.Idle)
                    return Sched.SmallFlinch;

                if (m_NPCState == NpcState.Alert)
                {
                    if (currentHealth < (3f * sk_scanner_health / 4f))
                        return Sched.TakeCoverFromOrigin;
                }
                else if (Random.Range(0, 11) < 4)
                {
                    return Sched.SmallFlinch;
                }
            }

            if (m_hEnemy != null && EntAlive(m_hEnemy) && m_bShouldInspect)
            {
                SetInspectTargetToEnt(m_hEnemy, 9999f);

                if (HasCondition(Cond.LostEnemy)) return Sched.ScannerPatrol;

                if (HasCondition(Cond.ScannerFlyBlocked)) return Sched.ScannerChaseEnemy;

                if (Time.time < m_flNextAttack) return Sched.SpotlightHover;

                if (HasCondition(Cond.CanMeleeAttack1))
                {
                    if (Random.Range(0, 2) == 1) return Sched.AttackFlash;
                    return Sched.ScannerChaseEnemy;
                }

                Vector3 d = GetEnemyLKP() - transform.position; d.y = 0f;
                if (d.magnitude / HU > SCANNER_ATTACK_FAR_DIST) return Sched.SpotlightHover;

                return Sched.ScannerAttackHover;
            }

            if (HaveInspectTarget())
            {
                if (HasCondition(Cond.ScannerFlyBlocked)) return Sched.MoveToInspect;

                if (m_nFlyMode == ScannerFlyMode.Chase)
                    m_nFlyMode = Random.Range(0, 2) == 0 ? ScannerFlyMode.Spot : ScannerFlyMode.Photo;

                if (m_nFlyMode == ScannerFlyMode.Spot)
                {
                    if (HasCondition(Cond.SpotOnTarget))
                    {
                        if (m_hTarget != null)
                        {
                            RequestInspectSupport();
                            return Sched.SpotlightHover;
                        }
                        return Sched.SpotlightInspectPos;
                    }
                    return Sched.SpotlightHover;
                }

                if (m_nFlyMode == ScannerFlyMode.Photo)
                {
                    if (HasCondition(Cond.CanPhotograph)) return Sched.Photograph;
                    return Sched.PhotographHover;
                }

                if (m_nFlyMode == ScannerFlyMode.Follow) return Sched.ScannerFollowHover;

                if (m_nFlyMode == ScannerFlyMode.Patrol || m_nFlyMode == ScannerFlyMode.Fast) return Sched.ScannerPatrol;
            }

            return Sched.ScannerPatrol;
        }

        void StartTask(T task)
        {
            switch (task.id)
            {
                case TaskId.ScannerSetFlyPatrol:
                    m_nFlyMode = ScannerFlyMode.Patrol;
                    TaskComplete();
                    break;
                case TaskId.ScannerSetFlyChase:
                    m_nFlyMode = ScannerFlyMode.Chase;
                    TaskComplete();
                    break;
                case TaskId.ScannerSetFlyAttack:
                    m_nFlyMode = ScannerFlyMode.Attack;
                    TaskComplete();
                    break;
                case TaskId.ScannerSetFlyDive:
                    {
                        if (m_hEnemy != null)
                        {
                            m_vecDiveBombDirection = GetEnemyLKP() - transform.position;
                        }
                        else
                        {
                            m_vecDiveBombDirection = transform.forward + new Vector3(Random.Range(-10f, 10f), Random.Range(-20f, -10f), Random.Range(-10f, 10f));
                        }
                        m_vecDiveBombDirection.Normalize();

                        m_flDiveBombRollForce = Random.Range(20f, 420f);
                        if (Random.Range(0, 2) == 1) m_flDiveBombRollForce *= -1f;

                        DiveBombSoundThink();
                        m_nFlyMode = ScannerFlyMode.Dive;
                        TaskComplete();
                        break;
                    }

                case TaskId.CGetPathToInspectTarget:
                    {
                        if (!HaveInspectTarget()) { TaskFail("No inspection target to fly to!"); return; }
                        if (m_hTarget != null ? SetGoal(EntEyePosition(m_hTarget), m_hTarget) : SetGoal(InspectTargetPosition(), null))
                        {
                            TaskComplete();
                            return;
                        }
                        TaskFail("No route to inspection target!");
                        break;
                    }
                case TaskId.CSpotInspectOn:
                    if (m_hTarget == null || m_hTarget.GetComponentInParent<GNPC>() == null) TaskFail("FAIL_NO_TARGET");
                    else
                    {
                        m_fInspectEndTime = Time.time + SCANNER_CIT_INSPECT_LENGTH;
                        TaskComplete();
                    }
                    break;
                case TaskId.CSpotInspectWait:
                    if (m_hTarget == null) TaskFail("FAIL_NO_TARGET");
                    else
                    {
                        if (m_hTarget.GetComponentInParent<GNPC>() == null) { m_hTarget = null; TaskFail("FAIL_NO_TARGET"); }
                        TaskComplete();
                    }
                    break;
                case TaskId.CSpotInspectOff:
                    if (m_hTarget == null || m_hTarget.GetComponentInParent<GNPC>() == null) TaskFail("FAIL_NO_TARGET");
                    else
                    {
                        m_hTarget = null;
                        m_fCheckCitizenTime = Time.time + SCANNER_CIT_INSPECT_DELAY;
                        TaskComplete();
                    }
                    break;
                case TaskId.CClearInspectTarget:
                    ClearInspectTarget();
                    TaskComplete();
                    break;
                case TaskId.CSetFlySpot:
                    m_nFlyMode = ScannerFlyMode.Spot;
                    TaskComplete();
                    break;
                case TaskId.CSetFlyPhoto:
                    m_nFlyMode = ScannerFlyMode.Photo;
                    m_bPhotoTaken = false;
                    m_fNextSpotlightTime = Time.time + 2f;
                    TaskComplete();
                    break;
                case TaskId.CPhotograph:
                    TakePhoto();
                    SetWait(0.1f);
                    break;
                case TaskId.CAttackPreFlash:
                    if (m_pEyeFlash != null || true)
                    {
                        AttackPreFlash();
                        SetWait(1f);
                    }
                    break;
                case TaskId.CAttackFlash:
                    AttackFlash();
                    SetWait(0.05f);
                    break;
                case TaskId.GetPathToTarget:
                    {
                        if (!HaveInspectTarget()) TaskFail("FAIL_NO_TARGET");
                        else if (m_pHintNode != null) { SetGoal(m_pHintNode.transform.position, null); TaskComplete(); }
                        else { SetGoal(InspectTargetPosition(), m_hTarget); TaskComplete(); }
                        break;
                    }

                case TaskId.SetToleranceDistance:
                    m_flGoalTolerance = task.data;
                    TaskComplete();
                    break;
                case TaskId.SetRouteSearchTime:
                    TaskComplete();
                    break;
                case TaskId.GetPathToRandomNode:
                    if (SetRandomGoal(task.data, m_vLastPatrolDir)) TaskComplete();
                    else TaskFail("FAIL_NO_REACHABLE_NODE");
                    break;
                case TaskId.RunPath:
                    TaskComplete();
                    break;
                case TaskId.WaitForMovement:
                    if (!m_bGoalActive) TaskComplete();
                    break;
                case TaskId.SetActivity:
                    SetActivity((Act)(int)task.data);
                    TaskComplete();
                    break;
                case TaskId.Wait:
                    SetWait(task.data);
                    break;
                case TaskId.SetFailSchedule:
                    m_FailSchedule = (Sched)(int)task.data;
                    TaskComplete();
                    break;
                case TaskId.GetPathToEnemy:
                    if (m_hEnemy == null) { TaskFail("FAIL_NO_ENEMY"); break; }
                    if (SetGoal(EntEyePosition(m_hEnemy), m_hEnemy)) TaskComplete();
                    else TaskFail("FAIL_NO_ROUTE");
                    break;
                case TaskId.SpeakSentence:
                    SpeakSentence((int)task.data);
                    TaskComplete();
                    break;
                case TaskId.StopMoving:
                    ClearGoal();
                    TaskComplete();
                    break;
                case TaskId.SmallFlinch:
                    TaskComplete();
                    break;
                case TaskId.FindCoverFromOrigin:
                    if (FindCoverFromOrigin()) TaskComplete();
                    else TaskFail("FAIL_NO_COVER");
                    break;
            }
        }

        void RunTask(T task)
        {
            switch (task.id)
            {
                case TaskId.CPhotograph:
                    if (IsWaitFinished())
                    {
                        if (m_pEyeFlash != null && m_pEyeFlash.Brightness > 0)
                        {
                            m_pEyeFlash.SetBrightness(0);
                            if (Time.time > m_fInspectEndTime)
                            {
                                ClearInspectTarget();
                                TaskComplete();
                            }
                            else
                            {
                                SetWait(5f, 10f);
                            }
                        }
                        else
                        {
                            TakePhoto();
                            SetWait(0.1f);
                        }
                    }
                    break;
                case TaskId.CAttackPreFlash:
                    AttackPreFlash();
                    if (IsWaitFinished()) TaskComplete();
                    break;
                case TaskId.CAttackFlash:
                    if (IsWaitFinished())
                    {
                        AttackFlashBlind();
                        TaskComplete();
                    }
                    break;
                case TaskId.Wait:
                    if (IsWaitFinished()) TaskComplete();
                    break;
                case TaskId.WaitForMovement:
                    if (!m_bGoalActive || m_bGoalReached) TaskComplete();
                    break;
            }
        }

        int NavMask => AirPatrol.DefaultMask;

        bool LinkAllows(Vector3 a, Vector3 b) => Maps.Source.SourceEntityIO.NodeLinkAllows(this, a, b, true);

        bool CanFlyBetween(Vector3 a, Vector3 b) => LinkAllows(a, b) && ClearBetween(a, b);

        bool ClearBetween(Vector3 a, Vector3 b) =>
            AirPatrol.Reachable(a, b, HULL_RADIUS * HU, NavMask, transform,
                SourceMapCanTarget != null ? Maps.Source.SourceNavIgnore.Blocks : null);

        void ClearGoal()
        {
            m_Route.Clear();
            m_iRouteIndex = 0;
            m_bGoalActive = false;
            m_bGoalReached = false;
            m_hGoalTarget = null;
        }

        bool SetGoal(Vector3 goal, Transform target)
        {
            using var _ = PerfProbe.Time("CityScanner.SetGoal");
            ClearGoal();
            Vector3 from = transform.position;
            if (CanFlyBetween(from, goal))
            {
                m_Route.Add(goal);
            }
            else
            {
                PathFinder.BestPathResult path = null;
                try { path = PathFinder.FindAirRoute(from, goal, ClearBetween, m_bIsClawScanner ? "ShieldScanner" : "CityScanner", LinkAllows); } catch (Exception e) { Log.Warn("[CityScanner] air route failed: " + e.Message); }
                if (path == null || path.Path == null || path.Path.Count == 0) return false;
                foreach (var n in path.Path) m_Route.Add(n.Position);
                if (CanFlyBetween(m_Route[m_Route.Count - 1], goal)) m_Route.Add(goal);
            }
            m_hGoalTarget = target;
            m_bGoalActive = true;
            return true;
        }

        bool SetRandomGoal(float minPathLength, Vector3 dir)
        {
            using var _ = PerfProbe.Time("CityScanner.SetRandomGoal");
            var nodes = new List<Vector3>();
            float farthest = 0f;
            foreach (var n in PathFinder.GetNodesOfType(PathFinder.PathNode.NodeType.Air))
            {
                float d = Vector3.Distance(n.Position, transform.position) / HU;
                farthest = Mathf.Max(farthest, d);
                nodes.Add(n.Position);
            }

            if (nodes.Count > 0)
            {
                float minLength = Mathf.Min(minPathLength, farthest * 0.6f);
                var picks = new List<Vector3>();
                foreach (var p in nodes)
                {
                    Vector3 to = p - transform.position;
                    if (to.magnitude / HU < minLength) continue;
                    if (dir != Vector3.zero && Vector3.Dot(to.normalized, dir) < 0f) continue;
                    picks.Add(p);
                }
                if (picks.Count == 0)
                    foreach (var p in nodes) if ((p - transform.position).magnitude / HU >= minLength) picks.Add(p);

                for (int tries = 0; tries < 6 && picks.Count > 0; tries++)
                {
                    int i = Random.Range(0, picks.Count);
                    Vector3 goal = picks[i];
                    picks.RemoveAt(i);
                    if (SetGoal(goal, null)) return true;
                }
            }

            Vector3 pick = AirPatrol.PickPoint(transform.position, 6f, minPathLength * HU, MinGroundDist() * HU, 600f * HU, NavMask, transform, HULL_RADIUS * HU);
            return SetGoal(pick, null);
        }

        bool FindCoverFromOrigin()
        {
            using var _ = PerfProbe.Time("CityScanner.FindCoverFromOrigin");
            Vector3 origin = m_bHasDamagePos ? m_vLastDamagePos : transform.position - transform.forward * 2f;
            Vector3 best = Vector3.zero; bool found = false; float bestDist = float.MaxValue;
            foreach (var n in PathFinder.GetNodesOfType(PathFinder.PathNode.NodeType.Air))
            {
                float d = Vector3.Distance(n.Position, transform.position) / HU;
                if (d > 1024f || d < 64f) continue;
                if (!Physics.Linecast(origin, n.Position, groundLayer, QueryTriggerInteraction.Ignore)) continue;
                if (d < bestDist) { bestDist = d; best = n.Position; found = true; }
            }
            return found && SetGoal(best, null);
        }

        bool ProgressFlyPath(float flInterval, float strictPointTolerance)
        {
            if (!m_bGoalActive || m_Route.Count == 0) return true;

            if (m_hGoalTarget != null && EntAlive(m_hGoalTarget))
                m_Route[m_Route.Count - 1] = EntEyePosition(m_hGoalTarget);

            Vector3 wp = m_Route[m_iRouteIndex];
            bool last = m_iRouteIndex >= m_Route.Count - 1;
            float dist = Vector3.Distance(transform.position, wp) / HU;
            if (last ? dist <= m_flGoalTolerance : dist <= strictPointTolerance)
            {
                if (last)
                {
                    m_bGoalReached = true;
                    m_bGoalActive = false;
                    return true;
                }
                m_iRouteIndex++;
                wp = m_Route[m_iRouteIndex];
            }
            if (!Maps.Source.SourceEntityIO.NodeLinkAllows(this, transform.position, wp, true))
            {
                var destination = m_Route[m_Route.Count - 1];
                var target = m_hGoalTarget;
                return !SetGoal(destination, target);
            }
            MoveToTarget(flInterval, wp);
            return false;
        }

        bool OverridePathMove(float flInterval)
        {
            Vector3 lastPatrolDir = m_Route.Count > 0 ? m_Route[Mathf.Min(m_iRouteIndex, m_Route.Count - 1)] - transform.position : Vector3.zero;

            if (ProgressFlyPath(flInterval, 64f))
            {
                if (IsCurSchedule(Sched.CScannerPatrol) || IsCurSchedule(Sched.ScannerPatrol))
                    m_vLastPatrolDir = lastPatrolDir.normalized;
                return true;
            }
            return false;
        }

        float GetMaxSpeed() => StriderScout ? SCANNER_SCOUT_MAX_SPEED : SCANNER_MAX_SPEED;

        float MinGroundDist() => (m_nFlyMode == ScannerFlyMode.Spot && m_pHintNode == null) ? SCANNER_SPOTLIGHT_FLY_HEIGHT : SCANNER_NOSPOTLIGHT_FLY_HEIGHT;

        float GetHeadTurnRate()
        {
            if (m_hEnemy != null) return 800f;
            if (HaveInspectTarget()) return 500f;
            return 350f;
        }

        float GetGoalDistance()
        {
            if (m_flGoalOverrideDistance != 0f) return m_flGoalOverrideDistance;
            switch (m_nFlyMode)
            {
                case ScannerFlyMode.Photo:
                    return SCANNER_PHOTO_NEAR_DIST + ((SCANNER_PHOTO_FAR_DIST - SCANNER_PHOTO_NEAR_DIST) / 2f);
                case ScannerFlyMode.Spot:
                    {
                        float goalDist = SCANNER_SPOTLIGHT_NEAR_DIST + ((SCANNER_SPOTLIGHT_FAR_DIST - SCANNER_SPOTLIGHT_NEAR_DIST) / 2f);
                        if (IsEnemyPlayerInSuit()) goalDist *= 0.5f;
                        return goalDist;
                    }
                case ScannerFlyMode.Follow:
                    return SCANNER_FOLLOW_DIST;
                case ScannerFlyMode.Attack:
                    {
                        float goalDist = m_flAttackNearDist + ((m_flAttackFarDist - m_flAttackNearDist) / 2f);
                        if (IsEnemyPlayerInSuit()) goalDist *= 0.5f;
                        return goalDist;
                    }
            }
            return 128f;
        }

        private Transform mapCorner;
        private float nextMapRoute;

        void OverrideMove(float flInterval)
        {
            if (MapPath is { Steering: true } && !m_bDiving && m_nFlyMode != ScannerFlyMode.Dive)
            {
                if (MapPath.Waiting)
                {
                    ClearGoal();
                    m_vCurrentVelocity = Vector3.zero;
                    return;
                }
                if (mapCorner != MapPath.Node || Time.time >= nextMapRoute &&
                    (!m_bGoalActive || m_Route.Count != 0 && (m_Route[m_Route.Count - 1] - MapPath.Goal).sqrMagnitude > 1f))
                {
                    mapCorner = MapPath.Node;
                    nextMapRoute = Time.time + .5f;
                    SetGoal(MapPath.Goal, null);
                    m_flGoalTolerance = MapPath.Tolerance * .75f / HU;
                }
                if (!m_bGoalActive) Decelerate(flInterval, 9.5f);
                else if (OverridePathMove(flInterval)) return;
                MoveExecute_Alive(flInterval);
                return;
            }
            mapCorner = null;
            if (m_nFlyMode == ScannerFlyMode.Dive)
            {
                MoveToDivebomb(flInterval);
            }
            else
            {
                Vector3 vMoveTargetPos = Vector3.zero;
                Transform pMoveTarget = null;

                if (m_hTarget != null) pMoveTarget = m_hTarget;
                else if (m_hEnemy != null) pMoveTarget = m_hEnemy;

                if (HaveInspectTarget()) vMoveTargetPos = InspectTargetPosition();
                else if (m_hEnemy != null) vMoveTargetPos = EntOrigin(m_hEnemy);

                ClearCondition(Cond.ScannerFlyClear | Cond.ScannerFlyBlocked);

                if (pMoveTarget != null || HaveInspectTarget())
                {
                    Vector3 from = transform.position;
                    Vector3 d = vMoveTargetPos - from;
                    float total = d.magnitude;
                    float fTargetDist = 0f;
                    bool hitTarget = false;
                    if (total > 0.001f && Physics.SphereCast(from, HULL_RADIUS * HU, d / total, out RaycastHit tr, total, NavMask, QueryTriggerInteraction.Ignore))
                    {
                        fTargetDist = (total - tr.distance) / HU;
                        hitTarget = pMoveTarget != null && tr.collider.transform.root == pMoveTarget.root;
                    }
                    bool clear = hitTarget || fTargetDist < 50f;
                    SetCondition(clear ? Cond.ScannerFlyClear : Cond.ScannerFlyBlocked);
                    if (g_debug_cscanner.GetBool())
                        Debug.DrawLine(from, vMoveTargetPos, clear ? Color.green : Color.red, 0.1f);
                }

                if (m_bGoalActive)
                {
                    if (OverridePathMove(flInterval))
                        return;
                }
                else if (m_nFlyMode == ScannerFlyMode.Spot)
                {
                    MoveToSpotlight(flInterval);
                }
                else if (m_nFlyMode == ScannerFlyMode.Photo)
                {
                    MoveToPhotograph(flInterval);
                }
                else if (m_nFlyMode == ScannerFlyMode.Follow)
                {
                    MoveToSpotlight(flInterval);
                }
                else if (m_nFlyMode == ScannerFlyMode.Attack)
                {
                    if (m_hSpotlight) SpotlightDestroy();
                    MoveToAttack(flInterval);
                }
                else
                {
                    Decelerate(flInterval, 9.5f);
                }
            }

            MoveExecute_Alive(flInterval);
        }

        Vector3 IdealGoalForMovement(Vector3 goalPos, Vector3 startPos, float idealRange, float idealHeightDiff)
        {
            Vector3 vMoveDir;
            if (!GetGoalDirection(out vMoveDir))
            {
                vMoveDir = goalPos - startPos;
                vMoveDir.y = 0f;
                vMoveDir.Normalize();
            }

            Vector3 vIdealPos = goalPos + Vector3.up * (idealHeightDiff * HU) + vMoveDir * (-idealRange * HU);

            float down = MinGroundDist() * HU;
            if (Physics.SphereCast(vIdealPos + Vector3.up * (HULL_RADIUS * HU), HULL_RADIUS * HU, Vector3.down, out RaycastHit tr, down, NavMask, QueryTriggerInteraction.Ignore))
            {
                float fraction = tr.distance / down;
                vIdealPos.y += down * (1f - fraction);
            }

            if (g_debug_cscanner.GetBool())
                Debug.DrawLine(goalPos, vIdealPos, Color.yellow, 0.1f);
            return vIdealPos;
        }

        bool GetGoalDirection(out Vector3 vOut)
        {
            vOut = Vector3.zero;
            if (m_pHintNode == null) return false;
            vOut = m_pHintNode.transform.forward;
            return true;
        }

        void MoveToAttack(float flInterval)
        {
            if (m_hEnemy == null || flInterval <= 0f) return;
            Vector3 idealPos = IdealGoalForMovement(GetEnemyLKP(), transform.position, GetGoalDistance(), m_flAttackNearDist);
            MoveToTarget(flInterval, idealPos);
        }

        void MoveToSpotlight(float flInterval)
        {
            if (flInterval <= 0f) return;
            Vector3 vTargetPos;
            if (HaveInspectTarget()) vTargetPos = InspectTargetPosition();
            else if (m_hEnemy != null) vTargetPos = GetEnemyLKP();
            else return;

            float flIdealHeightDiff = SCANNER_SPOTLIGHT_NEAR_DIST;
            if (IsEnemyPlayerInSuit()) flIdealHeightDiff *= 0.5f;

            Vector3 idealPos = IdealGoalForMovement(vTargetPos, transform.position, GetGoalDistance(), flIdealHeightDiff);
            MoveToTarget(flInterval, idealPos);
        }

        void MoveToPhotograph(float flInterval)
        {
            if (!HaveInspectTarget()) return;
            Vector3 idealPos = IdealGoalForMovement(InspectTargetPosition(), transform.position, GetGoalDistance(), 32f);
            MoveToTarget(flInterval, idealPos);
        }

        void MoveToTarget(float flInterval, Vector3 vecMoveTarget)
        {
            if (m_flEngineStallTime > Time.time) return;

            if (m_hEnemy != null) TurnHeadToTarget(EntEyePosition(m_hEnemy));
            else if (HaveInspectTarget()) TurnHeadToTarget(InspectTargetPosition());
            else TurnHeadToTarget(vecMoveTarget);

            float myAccel;
            float myZAccel = 400f;
            float myDecay = 0.15f;

            Vector3 vecCurrentDir = m_vCurrentVelocity.normalized;
            Vector3 targetDir = (vecMoveTarget - transform.position) / HU;
            float flDist = targetDir.magnitude;
            targetDir = flDist > 1e-4f ? targetDir / flDist : Vector3.zero;

            float flDot = Vector3.Dot(targetDir, vecCurrentDir);
            myAccel = flDot > 0.25f ? 250f : 128f;

            if (myAccel > flDist / flInterval) myAccel = flDist / flInterval;
            if (myZAccel > flDist / flInterval) myZAccel = flDist / flInterval;

            MoveInDirection(flInterval, targetDir, myAccel, myZAccel, myDecay);

            Vector3 right = transform.right;
            m_vCurrentBanking.x = targetDir.x;
            m_vCurrentBanking.z = 120f * Vector3.Dot(right, targetDir);
            m_vCurrentBanking.y = 0f;

            float speedPerc = SimpleSplineRemapVal(m_vCurrentVelocity.magnitude, 0f, GetMaxSpeed(), 0f, 1f);
            speedPerc = Mathf.Clamp01(speedPerc);
            m_vCurrentBanking *= speedPerc;
        }

        void TurnHeadToTarget(Vector3 moveTarget)
        {
            Vector3 d = moveTarget - transform.position;
            if (new Vector2(d.x, d.z).sqrMagnitude > 1e-8f) m_fHeadYaw = VecToYaw(d);
        }

        void MoveInDirection(float flInterval, Vector3 targetDir, float accelXY, float accelZ, float decay)
        {
            decay = Mathf.Pow(decay, flInterval);
            accelXY *= flInterval;
            accelZ *= flInterval;
            m_vCurrentVelocity.x = decay * m_vCurrentVelocity.x + accelXY * targetDir.x;
            m_vCurrentVelocity.z = decay * m_vCurrentVelocity.z + accelXY * targetDir.z;
            m_vCurrentVelocity.y = decay * m_vCurrentVelocity.y + accelZ * targetDir.y;
        }

        void Decelerate(float flInterval, float decay)
        {
            decay *= flInterval;
            m_vCurrentVelocity *= decay;
        }

        void AddNoiseToVelocity(float noiseScale)
        {
            float t = Time.time;
            if (m_vNoiseMod.x != 0f) m_vCurrentVelocity.x += noiseScale * Mathf.Sin(m_vNoiseMod.x * t + m_vNoiseMod.x);
            if (m_vNoiseMod.z != 0f) m_vCurrentVelocity.z += noiseScale * Mathf.Cos(m_vNoiseMod.z * t + m_vNoiseMod.z);
            if (m_vNoiseMod.y != 0f) m_vCurrentVelocity.y -= noiseScale * Mathf.Cos(m_vNoiseMod.y * t + m_vNoiseMod.y);
        }

        void LimitSpeed(float zLimit)
        {
            float maxSpeed = m_flSpeed;
            if (m_vCurrentVelocity.magnitude > maxSpeed)
                m_vCurrentVelocity = m_vCurrentVelocity.normalized * maxSpeed;
            if (zLimit > 0f && m_vCurrentVelocity.y < -zLimit)
                m_vCurrentVelocity.y = -zLimit;
        }

        Vector3 VelocityToAvoidObstacles(float flInterval)
        {
            Vector3 vTravel = m_vCurrentVelocity * (flInterval * HU);
            float travel = vTravel.magnitude;
            if (travel > 1e-4f && Physics.SphereCast(transform.position, HULL_RADIUS * HU, vTravel / travel, out RaycastHit tr, travel, NavMask, QueryTriggerInteraction.Ignore)
                && !tr.collider.transform.IsChildOf(transform))
            {
                return tr.normal * (0.5f * m_vCurrentVelocity.magnitude);
            }

            float flMinGroundDist = MinGroundDist() * HU;
            if (Physics.Raycast(transform.position, Vector3.down, out tr, flMinGroundDist, NavMask, QueryTriggerInteraction.Ignore))
            {
                float fraction = Mathf.Max(0.1f, tr.distance / flMinGroundDist);
                return new Vector3(0f, 50f / fraction, 0f);
            }
            return Vector3.zero;
        }

        void MoveExecute_Alive(float flInterval)
        {
            float noiseScale = 3f;

            if (m_nFlyMode != ScannerFlyMode.Dive)
            {
                m_vCurrentVelocity += VelocityToAvoidObstacles(flInterval);
            }
            else
            {
                if (AttackDivebombCollide(flInterval)) return;
                noiseScale *= 4f;
            }

            AddNoiseToVelocity(noiseScale);
            AdjustScannerVelocity();

            float maxSpeed = SourcePathSpeed > 0 ? SourcePathSpeed / HU :
                m_hEnemy != null && MapPath?.Steering != true ? GetMaxSpeed() * 2f : GetMaxSpeed();
            if (m_nFlyMode == ScannerFlyMode.Dive) maxSpeed = -1f;

            LimitSpeed(maxSpeed);

            UpdateHead();

            float tailPerc = Mathf.Clamp(m_vCurrentVelocity.y, -150f, 250f);
            m_flPoseTail = SimpleSplineRemapVal(tailPerc, -150f, 250f, -25f, 80f);

            float speed = m_vCurrentVelocity.magnitude;
            float flDynamoSpeed = (maxSpeed > 0f ? speed / maxSpeed : 1f) * 60f;
            m_flDynamoRate = -flDynamoSpeed / Mathf.Max(0.01f, flInterval);
            m_flPoseDynamo -= flDynamoSpeed;
            if (m_flPoseDynamo < -180f) m_flPoseDynamo += 360f;

            PlayFlySound();
        }

        void AdjustScannerVelocity()
        {
            if (m_bIsClawScanner)
                m_vCurrentVelocity *= 1f + Mathf.Sin((Time.time + m_flFlyNoiseBase) * 2.5f) * 0.1f;
        }

        void UpdateHead()
        {
            float yaw = m_flPoseFaceHoriz;
            float pitch = m_flPoseFaceVert;
            Transform pTarget = m_hTarget != null ? m_hTarget : m_hEnemy;

            Vector3 vLookPos = m_BoneNeck ? m_BoneNeck.position : EyePosition();
            Vector3 body = Quaternion.Euler(0f, m_fHeadYaw, 0f) * Vector3.forward;

            if (pTarget != null)
            {
                Vector3 lookDir = (EntEyePosition(pTarget) - vLookPos).normalized;
                if (Vector3.Dot(lookDir, body) < 0f)
                {
                    m_flPoseFaceHoriz = Approach(0f, yaw, 10f);
                    m_flPoseFaceVert = Approach(0f, pitch, 10f);
                    return;
                }

                float facingYaw = VecToYaw(body);
                float yawDiff = Mathf.DeltaAngle(facingYaw + yaw, VecToYaw(lookDir));
                float pitchDiff = Mathf.DeltaAngle(pitch, VecToElevation(lookDir));

                m_flPoseFaceHoriz = Mathf.Clamp(Approach(yaw + yawDiff, yaw, 50f), -20f, 20f);
                m_flPoseFaceVert = Mathf.Clamp(Approach(pitch + pitchDiff, pitch, 50f), -20f, 20f);
            }
            else
            {
                m_flPoseFaceHoriz = Approach(0f, yaw, 10f);
                m_flPoseFaceVert = Approach(0f, pitch, 10f);
            }
        }

        void Simulate(float dt)
        {
            Vector3 actualVelocity = rb.linearVelocity / HU;
            Vector3 linear = (m_vCurrentVelocity - actualVelocity) * (0.1f / dt) * 10f;

            Vector3 e = transform.eulerAngles;
            float pitch = Mathf.DeltaAngle(0f, e.x);
            float yaw = e.y;
            float roll = -Mathf.DeltaAngle(0f, e.z);
            Vector3 w = transform.InverseTransformDirection(rb.angularVelocity) * Mathf.Rad2Deg;

            float angRoll = (AngleDiffSource(m_vCurrentBanking.z, roll) - (-w.z)) / dt;
            float angPitch = (AngleDiffSource(m_vCurrentBanking.x, pitch) - w.x) / dt;
            float angYaw = Mathf.DeltaAngle(yaw + w.y * 0.1f, m_fHeadYaw) / dt;

            if (m_nFlyMode != ScannerFlyMode.Dive)
            {
                linear.x = Mathf.Clamp(linear.x, -500f, 500f);
                linear.y = Mathf.Clamp(linear.y, -500f, 500f);
                linear.z = Mathf.Clamp(linear.z, -500f, 500f);
                linear.y += 800f;
            }

            float rate = GetHeadTurnRate();
            angYaw = Mathf.Clamp(angYaw, -rate, rate);
            if (m_nFlyMode == ScannerFlyMode.Dive)
            {
                angRoll = 0f;
                angPitch = 0f;
            }

            rb.AddForce((linear + Vector3.down * SV_GRAVITY) * HU, ForceMode.Acceleration);
            rb.AddRelativeTorque(new Vector3(angPitch, angYaw, -angRoll) * Mathf.Deg2Rad, ForceMode.Acceleration);
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if (m_bGibbed || rb == null || IsNetworkReplica) return;
            if (isDead && !m_bDiving) return;
            using (PerfProbe.Time("CityScanner.Simulate")) Simulate(Time.fixedDeltaTime);
        }

        void SetActivity(Act act)
        {
            if (!animator) return;
            if (m_bIsClawScanner)
            {
                if (act == Act.Disarm)
                {
                    animator.SetBool("IsOpen", false);
                    animator.CrossFade("CloseUp", 0.2f);
                    m_flCloseUpEnd = Time.time + 1f;
                }
                else if (Time.time >= m_flCloseUpEnd)
                {
                    animator.SetBool("IsOpen", m_bIsOpen);
                }
                return;
            }

            switch (act)
            {
                case Act.ScannerInspect:
                    animator.SetTrigger(Random.Range(0, 2) == 0 ? "Inspect1" : "Inspect2");
                    break;
                case Act.FlareStart:
                    animator.SetBool("Flare", true);
                    m_flFlareEnd = Time.time + 1f;
                    break;
                case Act.Idle:
                    animator.SetBool("Flare", false);
                    break;
            }
        }

        void UpdateAnimator()
        {
            if (m_bIsClawScanner && m_flCloseUpEnd >= 0f && Time.time >= m_flCloseUpEnd)
            {
                m_flCloseUpEnd = -1f;
                m_bIsOpen = false;
                SetActivity(Act.Idle);
            }
        }

        void LateUpdate()
        {
            if (m_bGibbed) return;
            float k = 1f - Mathf.Exp(-10f * Time.deltaTime);
            m_flShownTail = Mathf.Lerp(m_flShownTail, m_flPoseTail, k);
            m_flShownVert = Mathf.Lerp(m_flShownVert, m_flPoseFaceVert, k);
            m_flShownHoriz = Mathf.Lerp(m_flShownHoriz, m_flPoseFaceHoriz, k);

            if (m_BoneNeck)
                m_BoneNeck.rotation = Quaternion.AngleAxis(m_flShownHoriz, transform.up) * Quaternion.AngleAxis(-m_flShownVert, transform.right) * m_BoneNeck.rotation;
            if (m_BoneTail)
                m_BoneTail.rotation = Quaternion.AngleAxis(-m_flShownTail * 0.4f, transform.right) * m_BoneTail.rotation;
            if (m_BoneDynamo)
                m_BoneDynamo.localRotation *= Quaternion.AngleAxis(m_flPoseDynamo, m_DynamoAxis);

            UpdateSpotlightVisuals();
        }

        void SpotlightDestroy()
        {
            if (!m_hSpotlight) return;
            m_hSpotlight = false;
            m_pBeam?.Hide();
            m_pSpotDecal?.Hide();
        }

        void SpotlightCreate()
        {
            if (m_hSpotlight || Time.time < m_fNextSpotlightTime) return;

            if (m_hEnemy != null)
            {
                Vector3 vTargetPos = GetEnemyLKP();
                vTargetPos.y = GetFloorZ(vTargetPos);
                m_vSpotlightDir = (vTargetPos - transform.position).normalized;
            }
            else if (m_hTarget != null)
            {
                Vector3 vTargetPos = m_hTarget.position;
                vTargetPos.y = GetFloorZ(m_hTarget.position);
                m_vSpotlightDir = (vTargetPos - transform.position).normalized;
            }
            else
            {
                m_vSpotlightDir = Vector3.down;
            }

            m_vSpotEndPos = Physics.Raycast(transform.position, m_vSpotlightDir, out RaycastHit tr, 2024f * HU, groundLayer, QueryTriggerInteraction.Ignore)
                ? tr.point : transform.position + m_vSpotlightDir * (2024f * HU);
            m_vSpotEndVel = Vector3.zero;
            m_vSpotlightAngVelocity = Vector3.zero;
            m_hSpotlight = true;
            EnsureSpotlightVisuals();
        }

        Vector3 SpotlightTargetPos()
        {
            if (m_hEnemy != null)
            {
                if (HasCondition(Cond.SeeEnemy))
                {
                    if (IsPlayerTransform(m_hEnemy))
                    {
                        m_vSpotlightTargetPos = EntEyePosition(m_hEnemy);
                    }
                    else
                    {
                        m_vSpotlightTargetPos = EntOrigin(m_hEnemy);
                        m_vSpotlightTargetPos.y = GetFloorZ(m_vSpotlightTargetPos);
                    }
                }
                else
                {
                    Vector3 vLKP = GetEnemyLKP();
                    m_vSpotlightTargetPos = new Vector3(vLKP.x, GetFloorZ(vLKP), vLKP.z);
                }
            }
            else if (HaveInspectTarget())
            {
                m_vSpotlightTargetPos = InspectTargetPosition();
            }
            else
            {
                Vector3 v = m_vCurrentVelocity; v.y = 0f;
                v = v.normalized * 5f;
                float noiseScale = 2.5f, t = Time.time;
                v.x += noiseScale * Mathf.Sin(m_vNoiseMod.x * t + m_vNoiseMod.x);
                v.z += noiseScale * Mathf.Cos(m_vNoiseMod.z * t + m_vNoiseMod.z);
                v.y -= Mathf.Abs(noiseScale * Mathf.Cos(m_vNoiseMod.y * t + m_vNoiseMod.y));
                m_vSpotlightTargetPos = transform.position + v * (2024f * HU);
            }
            return m_vSpotlightTargetPos;
        }

        Vector3 SpotlightCurrentPos()
        {
            Vector3 vTargetDir = (SpotlightTargetPos() - transform.position).normalized;

            float fBeamDist = Mathf.Max(1f, (m_vSpotEndPos - transform.position).magnitude / HU);
            float fBeamTurnRate = Mathf.Atan(50f / fBeamDist);
            Vector3 vNewAngVelocity = fBeamTurnRate * (vTargetDir - m_vSpotlightDir);

            float myDecay = 0.4f;
            m_vSpotlightAngVelocity = myDecay * m_vSpotlightAngVelocity + (1f - myDecay) * vNewAngVelocity;

            if (m_vSpotlightAngVelocity.magnitude > 1f)
                m_vSpotlightAngVelocity = m_vSpotlightAngVelocity.normalized;

            m_vSpotlightDir = (m_vSpotlightDir + m_vSpotlightAngVelocity).normalized;

            float len = 2f * m_flSpotlightMaxLength * HU;
            return Physics.Raycast(transform.position, m_vSpotlightDir, out RaycastHit tr, len, NavMask, QueryTriggerInteraction.Ignore)
                ? tr.point : transform.position + m_vSpotlightDir * len;
        }

        void SpotlightUpdate()
        {
            if (m_bNoLight)
            {
                if (m_hSpotlight) SpotlightDestroy();
                return;
            }

            if (m_nFlyMode != ScannerFlyMode.Spot && m_nFlyMode != ScannerFlyMode.Patrol && m_nFlyMode != ScannerFlyMode.Fast)
            {
                if (m_hSpotlight) SpotlightDestroy();
                return;
            }

            if (!m_hSpotlight)
            {
                SpotlightCreate();
                if (!m_hSpotlight) return;
            }

            m_vSpotlightCurrentPos = SpotlightCurrentPos();

            Vector3 vSpotDir = (m_vSpotlightCurrentPos - transform.position).normalized;
            if (Vector3.Dot(transform.forward, vSpotDir) < 0f)
            {
                m_fNextSpotlightTime = Time.time + 3f;
                SpotlightDestroy();
                return;
            }

            Vector3 vTargetDir = (m_vSpotlightCurrentPos - m_vSpotEndPos) / HU;
            float vTargetDist = vTargetDir.magnitude;
            Vector3 vecNewVelocity = vTargetDir.normalized * (10f * vTargetDist);

            if (vecNewVelocity.magnitude > 200f)
            {
                vecNewVelocity = vecNewVelocity.normalized * 200f;
                m_vSpotEndPos = m_vSpotlightCurrentPos;
            }
            m_vSpotEndVel = vecNewVelocity;

            float flBeamLength = (m_vSpotEndPos - LightAttachment()).magnitude / HU;
            m_flSpotlightCurLength = (0.80f * m_flSpotlightCurLength) + (0.2f * flBeamLength);

            if (m_flSpotlightCurLength > 2f * m_flSpotlightMaxLength)
            {
                m_flSpotEndAlpha = 0f;
                m_flBeamFadeLength = m_flSpotlightMaxLength;
            }
            else if (m_flSpotlightCurLength > m_flSpotlightMaxLength)
            {
                m_flSpotEndAlpha = 1f - ((m_flSpotlightCurLength - m_flSpotlightMaxLength) / m_flSpotlightMaxLength);
                m_flBeamFadeLength = m_flSpotlightMaxLength;
            }
            else
            {
                m_flSpotEndAlpha = 1f;
                m_flBeamFadeLength = m_flSpotlightCurLength;
            }

            m_flBeamWidth = SPOTLIGHT_WIDTH * (flBeamLength / m_flSpotlightMaxLength);
        }

        Vector3 LightAttachment() => m_AttachLight ? m_AttachLight.position : transform.position;

        void EnsureSpotlightVisuals()
        {
            m_pBeam ??= SourceBeam.Create();
            m_pSpotDecal ??= new SpotLightDecal();
        }

        void UpdateSpotlightVisuals()
        {
            if (!m_hSpotlight || m_pBeam == null) return;
            Vector3 start = LightAttachment();
            using (PerfProbe.Time("CityScanner.Beam"))
                m_pBeam.Draw(start, m_vSpotEndPos, Mathf.Max(1f, m_flBeamWidth), m_flBeamFadeLength, 32f, 32f, 0.75f, transform);
            using (PerfProbe.Time("CityScanner.SpotDecal"))
                m_pSpotDecal?.Update(start, m_vSpotEndPos, m_flSpotEndAlpha, Mathf.Max(1f, m_flBeamWidth), transform);
        }

        sealed class SourceBeam
        {
            const int Segments = 16;
            const string BeamTexture = "Assets/BundledAssets/GPhys/Icons/sprites/glow_test02.png";
            const string HaloTexture = "Assets/BundledAssets/GPhys/Icons/sprites/light_glow03.png";

            GameObject beamObject, haloObject;
            MeshRenderer beamRenderer, haloRenderer;
            Mesh beamMesh, haloMesh;
            Material beamMaterial, haloMaterial;
            readonly Vector3[] beamVerts = new Vector3[(Segments + 1) * 2];
            readonly Color[] beamColors = new Color[(Segments + 1) * 2];
            readonly Vector3[] haloVerts = new Vector3[4];
            readonly Color[] haloColors = new Color[4];
            float haloVisible;

            public static SourceBeam Create()
            {
                if (!HL2FXLibrary.Ready) return null;
                Material Particle(string fx, string texture)
                {
                    var t = HL2FXLibrary.Instance.transform.Find("HL2FX " + fx);
                    if (!t || !t.TryGetComponent<MeshRenderer>(out var r) || !r.sharedMaterial) return null;
                    var m = new Material(r.sharedMaterial) { name = "Scanner " + fx };
                    var tex = PrecacheAsset<Texture2D>(texture);
                    if (tex) { tex.wrapMode = TextureWrapMode.Clamp; m.SetTexture("_MainTex", tex); }
                    m.SetFloat("_Mode", 1f);
                    m.SetFloat("_AlphaScale", 1f);
                    m.SetColor("_Tint", Color.white);
                    return m;
                }
                var beam = new SourceBeam
                {
                    beamMaterial = Particle("bluelaser1", BeamTexture),
                    haloMaterial = Particle("light_glow02_add_noz", HaloTexture),
                };
                if (!beam.beamMaterial || !beam.haloMaterial) { beam.Destroy(); return null; }

                (beam.beamObject, beam.beamRenderer, beam.beamMesh) = MakeObject("ScannerSpotlightBeam", beam.beamMaterial);
                var uvs = new Vector2[(Segments + 1) * 2];
                var tris = new int[Segments * 6];
                for (int i = 0; i <= Segments; i++)
                {
                    float v = 1f - i / (float)Segments;
                    uvs[i * 2] = new Vector2(0f, v);
                    uvs[i * 2 + 1] = new Vector2(1f, v);
                    if (i == Segments) break;
                    int a = i * 2, t = i * 6;
                    tris[t] = a; tris[t + 1] = a + 2; tris[t + 2] = a + 1;
                    tris[t + 3] = a + 1; tris[t + 4] = a + 2; tris[t + 5] = a + 3;
                }
                beam.beamMesh.vertices = beam.beamVerts;
                beam.beamMesh.uv = uvs;
                beam.beamMesh.triangles = tris;

                (beam.haloObject, beam.haloRenderer, beam.haloMesh) = MakeObject("ScannerSpotlightHalo", beam.haloMaterial);
                beam.haloMesh.vertices = beam.haloVerts;
                beam.haloMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                beam.haloMesh.triangles = new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
                return beam;
            }

            static (GameObject, MeshRenderer, Mesh) MakeObject(string name, Material material)
            {
                var go = new GameObject(name);
                var mesh = new Mesh { name = name };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                r.enabled = false;
                return (go, r, mesh);
            }

            static float Remap(float val, float a, float b, float c, float d) =>
                Mathf.Approximately(a, b) ? (val >= b ? d : c) : c + (d - c) * (val - a) / (b - a);

            public void Draw(Vector3 start, Vector3 end, float widthHU, float fadeLengthHU, float brightness, float haloScaleHU,
                float hdrColorScale, Transform owner)
            {
                var cam = Camera.main;
                if (beamObject == null || cam == null) return;
                Vector3 view = cam.transform.position;
                Vector3 delta = end - start;
                float length = delta.magnitude;
                if (length < 1e-3f) { Hide(); return; }
                Vector3 beamDir = delta / length;

                Vector3 localDir = (view - start).normalized;
                float dotpr = Vector3.Dot(beamDir, localDir);
                float fade = dotpr < 0f ? 0f : dotpr * 2f;
                float distToLine = Vector3.Cross(view - start, beamDir).magnitude;
                float width = widthHU * HU;
                float distThreshold = width * 4f;

                float color = brightness / 255f * hdrColorScale;
                if (distToLine < distThreshold)
                    color *= Mathf.Clamp01(Remap(distToLine, distThreshold, width, 1f, 0f));
                Vector3 toBeam = start - view;
                color *= 1f - Mathf.Abs(toBeam.sqrMagnitude > 1e-6f ? toBeam.normalized.y : 0f);

                float fadeFraction = Mathf.Clamp(fadeLengthHU * HU / length, 1e-6f, 1f);
                for (int i = 0; i <= Segments; i++)
                {
                    float fraction = i / (float)Segments;
                    Vector3 p = start + delta * fraction;
                    Vector3 side = Vector3.Cross(p - view, beamDir);
                    side = side.sqrMagnitude > 1e-8f ? side.normalized * width : Vector3.zero;
                    beamVerts[i * 2] = p - side;
                    beamVerts[i * 2 + 1] = p + side;
                    float b = Mathf.Clamp01(1f - fraction / fadeFraction) * color;
                    beamColors[i * 2] = beamColors[i * 2 + 1] = new Color(b, b, b, 1f);
                }
                beamMesh.vertices = beamVerts;
                beamMesh.colors = beamColors;
                beamMesh.RecalculateBounds();
                beamRenderer.enabled = color > 0f;

                bool visible = !Physics.Linecast(view, start, out RaycastHit hit, AirPatrol.DefaultMask, QueryTriggerInteraction.Ignore)
                               || owner && hit.transform.IsChildOf(owner);
                haloVisible = Mathf.MoveTowards(haloVisible, visible ? 1f : 0f, Time.deltaTime * 8f);
                float colorFade = Mathf.Clamp01(fade * fade) * haloVisible * hdrColorScale;
                if (fade > 0f && colorFade > 0f)
                {
                    float haloScale = Mathf.Clamp(Remap(distToLine, distThreshold, width * 0.5f, 1f, 2f), 1f, 2f) * haloScaleHU * HU;
                    Vector3 right = cam.transform.right * haloScale, up = cam.transform.up * haloScale;
                    haloVerts[0] = start - right - up; haloVerts[1] = start + right - up;
                    haloVerts[2] = start + right + up; haloVerts[3] = start - right + up;
                    var hc = new Color(colorFade, colorFade, colorFade, 1f);
                    haloColors[0] = haloColors[1] = haloColors[2] = haloColors[3] = hc;
                    haloMesh.vertices = haloVerts;
                    haloMesh.colors = haloColors;
                    haloMesh.RecalculateBounds();
                    haloRenderer.enabled = true;
                }
                else haloRenderer.enabled = false;
            }

            public void Hide()
            {
                if (beamRenderer) beamRenderer.enabled = false;
                if (haloRenderer) haloRenderer.enabled = false;
                haloVisible = 0f;
            }

            public void Destroy()
            {
                if (beamObject) UnityEngine.Object.Destroy(beamObject);
                if (haloObject) UnityEngine.Object.Destroy(haloObject);
                if (beamMesh) UnityEngine.Object.Destroy(beamMesh);
                if (haloMesh) UnityEngine.Object.Destroy(haloMesh);
                if (beamMaterial) UnityEngine.Object.Destroy(beamMaterial);
                if (haloMaterial) UnityEngine.Object.Destroy(haloMaterial);
            }
        }

        sealed class SpotLightDecal
        {
            static Texture2D s_Glow;
            Material material;
            GameObject decal;
            Vector3 lastPoint;
            float nextProject;

            static Texture2D Glow()
            {
                if (s_Glow) return s_Glow;
                const int n = 64;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false, true) { name = "scanner_spot_glow", wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float f = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        px[y * n + x] = new Color32(255, 255, 255, (byte)(255f * f * f));
                    }
                tex.SetPixels32(px);
                tex.Apply(false, true);
                return s_Glow = tex;
            }

            public void Update(Vector3 start, Vector3 end, float alpha, float widthHU, Transform owner)
            {
                if (alpha <= 0.01f || Time.time < nextProject && decal) { SetStrength(alpha); return; }
                float size = Mathf.Max(0.6f, widthHU * HU * 3f);
                Vector3 dir = end - start;
                float dist = dir.magnitude;
                if (dist < 1e-3f) return;
                if (!Physics.Raycast(start, dir / dist, out RaycastHit hit, dist + 1f, AirPatrol.DefaultMask, QueryTriggerInteraction.Ignore)
                    || hit.transform.IsChildOf(owner) || hit.distance < dist - 2f)
                {
                    Hide();
                    return;
                }
                if (decal && (hit.point - lastPoint).sqrMagnitude < size * size * 0.0625f) { SetStrength(alpha); return; }
                nextProject = Time.time + 0.1f;
                if (material == null)
                {
                    var glow = Glow();
                    if (glow) material = DecalSystem.CreateLightMaterial(glow);
                    if (material == null) return;
                }
                var next = DecalSystem.ProjectLight(hit.collider, hit.point, hit.normal, material, size);
                if (decal) UnityEngine.Object.Destroy(decal);
                decal = next;
                lastPoint = hit.point;
                SetStrength(alpha);
            }

            void SetStrength(float alpha)
            {
                if (material && material.HasProperty("_Colour")) material.SetColor("_Colour", new Color(1f, 1f, 1f, 0.35f * alpha));
            }

            public void Hide()
            {
                if (decal) UnityEngine.Object.Destroy(decal);
                decal = null;
            }

            public void Destroy()
            {
                Hide();
                if (material) UnityEngine.Object.Destroy(material);
            }
        }

        void TakePhoto()
        {
            ScannerEmitSound("TakePhoto");
            if (m_pEyeFlash != null)
            {
                m_pEyeFlash.SetScale(1.4f);
                m_pEyeFlash.SetBrightness(255);
                m_pEyeFlash.SetColor(Color.white);
            }

            if (m_hTarget != null)
            {
                if (IsPlayerTransform(m_hTarget))
                {
                    OnPhotographPlayer(m_hTarget);
                    BlindFlashTarget(m_hTarget);
                }
            }

            SetActivity(Act.FlareStart);
            m_bPhotoTaken = true;
        }

        void AttackPreFlash()
        {
            ScannerEmitSound("TakePhoto");
            if (m_pEyeFlash == null) return;
            if (m_pEyeFlash.Brightness == 0)
            {
                m_pEyeFlash.SetScale(0.5f);
                m_pEyeFlash.SetBrightness(255);
                m_pEyeFlash.SetColor(Color.red);
            }
            else
            {
                m_pEyeFlash.SetBrightness(0);
            }
        }

        void AttackFlash()
        {
            ScannerEmitSound("AttackFlash");
            bool hasEnemy = m_hEnemy != null;
            PhysNetworking.PublishNpcEffect(this, hasEnemy ? ScannerFlashEffect : ScannerEyeFlashEffect, transform.position,
                hasEnemy ? GetEnemyLKP() : transform.position, Vector3.zero);
            if (m_pEyeFlash != null)
            {
                m_pEyeFlash.SetScale(1.8f);
                m_pEyeFlash.SetBrightness(255);
                m_pEyeFlash.SetColor(Color.white);
            }

            if (m_hEnemy != null)
            {
                TempLight.Create(GetEnemyLKP(), new Color(200f / 255f, 200f / 255f, 1f), 300f * HU, 0.2f, 50f * HU);
                if (IsPlayerTransform(m_hEnemy))
                    OnPhotographPlayer(m_hEnemy);
            }
        }

        void BlindFlashTarget(Transform pTarget)
        {
            if (StriderScout)
            {
                try { Strider.ForceAllStridersToNoticeTarget(pTarget); } catch (Exception e) { Log.Warn("[CityScanner] strider notify failed: " + e.Message); }
            }

            if (!IsLocalPlayer(pTarget)) return;

            Vector3 eye = pTarget.position;
            Vector3 vFlashDir = (transform.position - eye).normalized;
            float dotPr = Vector3.Dot(vFlashDir, pTarget.forward);

            if (dotPr > 0.5f)
            {
                Vector3 d = eye - transform.position;
                if (!Physics.Raycast(transform.position, d.normalized, out RaycastHit hit, d.magnitude, groundLayer, QueryTriggerInteraction.Ignore) ||
                    hit.collider.transform.IsChildOf(transform) || PhysGun.IsPlayerCollider(hit.collider))
                {
                    var white = new Color(1f, 1f, 1f, SCANNER_FLASH_MAX_VALUE * dotPr / 255f);
                    GlobalEffects.ScreenEffects.Instance?.FlashScreen(3f, white);
                }
            }
        }

        void AttackFlashBlind()
        {
            if (m_hEnemy != null) BlindFlashTarget(m_hEnemy);
            m_pEyeFlash?.SetBrightness(0);

            float fAttackDelay = Random.Range(SCANNER_ATTACK_MIN_DELAY, SCANNER_ATTACK_MAX_DELAY);
            if (StriderScout) fAttackDelay *= 0.5f;
            m_flNextAttack = Time.time + fAttackDelay;
            m_fNextSpotlightTime = Time.time + 1f;
        }

        void OnPhotographPlayer(Transform target)
        {
            if (!IsLocalPlayer(target) || ScannerCamera == null || Time.time - m_flLastPhotoCapture < 2f) return;
            m_flLastPhotoCapture = Time.time;
            StartCoroutine(CapturePhoto(target));
        }

        System.Collections.IEnumerator CapturePhoto(Transform target)
        {
            ScannerCamera.enabled = true;
            ScannerCamera.depth = -1000;
            ScannerCamera.transform.LookAt(target);

            string visibleName = string.Empty;
            using (PerfProbe.Time("CityScanner.PhotoVisibleName"))
            try
            {
                var tagger = GorillaTagger.Instance;
                if (tagger != null && tagger.bodyCollider != null && tagger.offlineVRRig != null &&
                    Vector3.Dot(transform.forward, -tagger.bodyCollider.transform.forward) > 0.5f)
                    visibleName = TextVisibilityUtil.GetVisibleText(ScannerCamera, tagger.offlineVRRig.playerText1);
            }
            catch (Exception e) { Log.Chatty($"CityScanner.Photograph couldn't read the name tag ({e.GetType().Name}): {e.Message}"); }

            Task photoTask = Plugin.TakePhotoAsync(
                ScannerCamera,
                BepInEx.Paths.BepInExRootPath + "/Photos/CityScannerPhoto_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png",
                true,
                visibleName);
            yield return new WaitUntil(() => photoTask.IsCompleted);
            if (ScannerCamera) ScannerCamera.enabled = false;
            if (effect) effect.Play();
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (type == GTHealth.DamageType.Bullet && HL2FXLibrary.Ready && !isDead && m_takedamage)
                HL2FXLibrary.Instance.Ricochet(hitPoint, normalHit);
            m_vLastDamagePos = hitPoint;
            m_bHasDamagePos = true;
            m_vecAttackDir = normalHit.sqrMagnitude > 1e-4f ? -normalHit.normalized : Vector3.zero;
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (m_bGibbed || !m_takedamage) return;
            if (isDead) return;

            if (currentHealth <= 0f)
            {
                currentHealth -= amount;
                if (currentHealth < -40f) Gib();
                return;
            }

            SpotlightDestroy();
            m_fNextSpotlightTime = Time.time + 2f;

            if (currentHealth < (maxHealth - (maxHealth / 4f)))
                StartSmokeTrail();

            currentHealth -= amount;
            OnTakeDamage(amount);
            if (amount > 0f) m_PendingConditions |= Cond.LightDamage;
            if (amount > 20f) m_PendingConditions |= Cond.HeavyDamage;
            if (m_NPCState == NpcState.Idle) SetState(NpcState.Alert);
            PainSound();

            if (currentHealth <= 0f)
                Event_Killed();
        }

        void Event_Killed()
        {
            if (m_bKilled) return;
            m_bKilled = true;

            DeployMine();
            ClearInspectTarget();
            SpotlightDestroy();
            if (m_pEyeFlash != null) { Destroy(m_pEyeFlash.gameObject); m_pEyeFlash = null; }

            if (!m_bIsClawScanner && m_hEnemy != null)
            {
                Vector3 vecDelta = (transform.position - EntOrigin(m_hEnemy)) / HU;
                if (vecDelta.y > 120f && vecDelta.magnitude > 360f)
                {
                    AttackDivebomb();
                    return;
                }
            }

            Gib();
        }

        void AttackDivebomb()
        {
            SpotlightDestroy();
            ScannerEmitSound("DiveBomb");
            m_takedamage = false;
            m_bDiving = true;
            StartSmokeTrail();
            m_bScheduleDone = true;
        }

        void StartSmokeTrail()
        {
            if (m_pSmokeTrail != null || !HL2FXLibrary.Ready) return;
            m_pSmokeTrail = HL2FXLibrary.Instance.CreateSmokeTrail(transform);
            m_pSmokeTrail.spawnRate = 10f;
            m_pSmokeTrail.particleLifetime = 1f;
            m_pSmokeTrail.startSize = 8f;
            m_pSmokeTrail.endSize = 50f;
            m_pSmokeTrail.spawnRadius = 10f;
            m_pSmokeTrail.minSpeed = 15f;
            m_pSmokeTrail.maxSpeed = 25f;
            m_pSmokeTrail.startColor = new Color(0.5f, 0.5f, 0.5f);
            m_pSmokeTrail.SetLifetime(500f);
        }

        void MoveToDivebomb(float flInterval)
        {
            float myAccel = 1600f;
            float myDecay = 0.05f;

            MoveInDirection(flInterval, m_vecDiveBombDirection, myAccel, myAccel, myDecay);

            rb.AddTorque(transform.forward * (m_flDiveBombRollForce / 1856f), ForceMode.VelocityChange);

            rb.AddForce(-transform.right * (2000f * HU), ForceMode.Impulse);
        }

        bool AttackDivebombCollide(float flInterval)
        {
            Vector3 from = transform.position;
            Vector3 travel = m_vCurrentVelocity * (flInterval * HU);
            float dist = travel.magnitude;
            if (dist < 1e-4f) return false;

            var player = GlobalGorillaTransform;
            if (player != null && DistanceToSegment(player.position, from, from + travel) < (HULL_RADIUS + 16f) * HU)
            {
                GTHealth.Instance?.Damage(sk_scanner_dmg_dive, GTHealth.DamageType.Crush, "CityScanner");
                Gib();
                return true;
            }

            var hits = Physics.SphereCastAll(from, HULL_RADIUS * HU, travel / dist, dist, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit best = default; bool any = false;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<CityScanner>() != null) continue;
                if (!any || h.distance < best.distance) { best = h; any = true; }
            }
            if (!any) return false;

            var npc = best.collider.GetComponentInParent<GNPC>();
            if (npc != null)
                npc.TakeDamage(sk_scanner_dmg_dive, GTHealth.DamageType.Crush, best.point, best.normal, "CityScanner");
            else if (PhysGun.IsPlayerCollider(best.collider))
                GTHealth.Instance?.Damage(sk_scanner_dmg_dive, GTHealth.DamageType.Crush, "CityScanner");
            Gib();
            return true;
        }

        static float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        void OnCollisionEnter(Collision c)
        {
            if (m_bDiving && !m_bGibbed && c.collider.GetComponentInParent<CityScanner>() == null)
            {
                var npc = c.collider.GetComponentInParent<GNPC>();
                if (npc != null) npc.TakeDamage(sk_scanner_dmg_dive, GTHealth.DamageType.Crush, "CityScanner");
                Gib();
            }
        }

        void DiveBombSoundThink()
        {
            var player = GlobalGorillaTransform;
            if (player != null && rb != null)
            {
                Vector3 vecPosition = transform.position;
                Vector3 vecVelocity = rb.linearVelocity / HU;
                Vector3 vecDelta = (player.position - vecPosition).normalized;
                if (Vector3.Dot(vecDelta, vecVelocity) > 0.5f)
                {
                    Vector3 vecEndPoint = vecPosition + vecVelocity * (2f * TICK_INTERVAL * HU);
                    float flDist = DistanceToSegment(player.position, vecPosition, vecEndPoint) / HU;
                    if (flDist < 200f)
                    {
                        ScannerEmitSound("DiveBombFlyby");
                        m_flNextDiveSoundThink = Time.time + 0.5f;
                        return;
                    }
                }
            }
            m_flNextDiveSoundThink = Time.time + 2f * TICK_INTERVAL;
        }

        protected override void OnDie()
        {
            if (!m_bKilled) Event_Killed();
        }

        public override void Gib()
        {
            if (m_bGibbed) return;
            m_bGibbed = true;
            m_bDiving = false;

            Vector3 center = transform.position;
            if (HL2FXLibrary.Ready)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 sparkPos = center + new Vector3(Random.Range(-12f, 12f), Random.Range(-12f, 12f), Random.Range(-12f, 12f)) * HU;
                    HL2FXLibrary.Instance.Sparks(sparkPos, 1, 1, Vector3.up);
                }
            }

            TempLight.Create(center, new Color(1f, 180f / 255f, 100f / 255f), 100f * HU, 0.1f, 0f);

            try
            {
                var data = ExplosionLibrary.Instance.GetExplosionData("VisualDefault");
                if (data != null)
                {
                    data = data.WithDamage(64f);
                    data.doWeDamageAtAllOrAreWeVisible = false;
                    data.DamagePlayer = false;
                    data.HL2Effect = ExplosionLibrary.HL2Visual.Explosion;
                    ExplosionLibrary.Instance.Explode(data, center);
                }
            }
            catch (Exception e) { Log.Warn("[CityScanner] gib explosion failed: " + e.Message); }

            if (m_pSmokeTrail != null) { m_pSmokeTrail.Remove(); m_pSmokeTrail = null; }

            try
            {
                var bounds = new Bounds(center, Vector3.zero);
                foreach (var r in GetComponentsInChildren<Renderer>()) if (r.enabled) bounds.Encapsulate(r.bounds);
                if (bounds.size.sqrMagnitude < 1e-4f) bounds.size = Vector3.one * 0.5f;
                HL2Props.SpawnSpecificGibs(bounds, m_vecAttackDir, 500f, 250f,
                    m_bIsClawScanner ? HL2Props.ShieldScannerGibs : HL2Props.CityScannerGibs, rb ? rb.linearVelocity : Vector3.zero);
            }
            catch (Exception e) { Log.Warn("[CityScanner] gibs failed: " + e.Message); }

            if (Random.Range(0f, 1f) < 0.3f)
            {
                try
                {
                    var battery = Plugin.Instance.SpawnBattery(center, transform.rotation);
                    if (battery && battery.TryGetComponent<Rigidbody>(out var brb) && rb) brb.linearVelocity = rb.linearVelocity;
                }
                catch (Exception e) { Log.Warn("[CityScanner] battery drop failed: " + e.Message); }
            }

            DeployMine();
            SpotlightDestroy();
            StopLoopingSounds();

            ScannerEmitSound("Die", true);
            PhysNetworking.MarkObjectGibbed(gameObject);
            if (!isDead) Die();
            Destroy(gameObject, 0.001f);
        }

        public void EquipMine()
        {
            if (m_hMine != null) return;
            Transform attach = m_HoldMine;
            Vector3 pos = attach ? attach.position : transform.position + Vector3.down * (32f * HU);
            Quaternion rot = attach ? attach.rotation : transform.rotation;

            GNPC spawned;
            try { spawned = Plugin.Instance.SpawnHopperMine(pos, rot); }
            catch (Exception e) { Log.Warn("[CityScanner] mine spawn failed: " + e.Message); return; }
            var mine = spawned as CombineMine;
            if (mine == null) return;

            mine.transform.SetParent(attach ? attach : transform, true);
            mine.transform.localPosition = attach ? Vector3.zero : mine.transform.localPosition;
            if (attach) mine.transform.localRotation = Quaternion.identity;
            mine.currentState = CombineMine.State.Deploy;
            if (mine.TryGetComponent<Rigidbody>(out var mrb)) mrb.isKinematic = true;
            m_hMine = mine;

            if (m_bIsClawScanner && attach)
            {
                m_bIsOpen = true;
                if (animator)
                {
                    animator.SetBool("IsOpen", true);
                    animator.CrossFade("OpenHover", 0.2f);
                }
            }
        }

        public void DeployMine()
        {
            if (m_hMine == null) return;
            var mine = m_hMine;
            m_hMine = null;

            mine.transform.SetParent(null, true);
            mine.currentState = CombineMine.State.Deploy;
            if (mine.TryGetComponent<Rigidbody>(out var mrb))
            {
                mrb.isKinematic = false;
                mrb.linearVelocity = rb ? rb.linearVelocity : Vector3.zero;
                mrb.WakeUp();
            }
            ScannerEmitSound("DeployMine");

            if (m_bIsClawScanner) SetActivity(Act.Disarm);
        }

        public void InspectTargetPhoto(Transform target)
        {
            m_vLastPatrolDir = Vector3.zero;
            m_bPhotoTaken = false;
            InspectTarget(target, ScannerFlyMode.Photo);
        }

        public void InspectTargetSpotlight(Transform target) => InspectTarget(target, ScannerFlyMode.Spot);

        public void SetFollowTarget(Transform target) => InspectTarget(target, ScannerFlyMode.Follow);

        public void ClearFollowTarget()
        {
            SetInspectTargetToEnt(null, 0f);
            m_nFlyMode = ScannerFlyMode.Patrol;
        }

        private const string ScannerEyeFlashEffect = "scaneye";
        private const string ScannerFlashEffect = "scanflash";

        public void OnGPhysSerializeView(Dictionary<string, object> data)
        {
            data["scanner.spot"] = m_hSpotlight;
            data["scanner.spotpos"] = string.Join(",",
                m_vSpotEndPos.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                m_vSpotEndPos.y.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                m_vSpotEndPos.z.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            data["scanner.smoke"] = m_pSmokeTrail != null;
        }

        public void OnGPhysDeserializeView(Dictionary<string, object> data)
        {
            if (data.TryGetValue("scanner.spotpos", out var pos) && pos is string text && TryReadScannerPoint(text, out var end))
                m_vSpotEndPos = end;
            if (data.TryGetValue("scanner.spot", out var spot) && spot is bool spotOn)
            {
                if (spotOn)
                {
                    EnsureSpotlightVisuals();
                    m_hSpotlight = true;
                }
                else SpotlightDestroy();
            }
            if (data.TryGetValue("scanner.smoke", out var smoke) && smoke is bool smokeOn)
            {
                if (smokeOn) StartSmokeTrail();
                else if (m_pSmokeTrail != null)
                {
                    m_pSmokeTrail.Remove();
                    m_pSmokeTrail = null;
                }
            }
        }

        private static bool TryReadScannerPoint(string text, out Vector3 point)
        {
            point = default;
            var parts = text.Split(',');
            if (parts.Length != 3 ||
                !float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x) ||
                !float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float y) ||
                !float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float z) ||
                !float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z)) return false;
            point = new Vector3(x, y, z);
            return true;
        }

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            switch (effect)
            {
                case ScannerEyeFlashEffect:
                    PulseEyeFlash();
                    break;
                case ScannerFlashEffect:
                    PulseEyeFlash();
                    TempLight.Create(direction, new Color(200f / 255f, 200f / 255f, 1f), 300f * HU, 0.2f, 50f * HU);
                    break;
                default:
                    base.ReplayNpcEffect(effect, point, direction, extra);
                    break;
            }
        }

        private void PulseEyeFlash()
        {
            if (m_pEyeFlash == null) return;
            m_pEyeFlash.SetScale(1.8f);
            m_pEyeFlash.SetBrightness(255);
            m_pEyeFlash.SetColor(Color.white);
        }

        public void DisableSpotlight() => m_bNoLight = true;

        public void SetDistanceOverride(float distance) => m_flGoalOverrideDistance = distance;

        public void ShouldInspect(bool inspect)
        {
            m_bShouldInspect = inspect;
            if (!m_bShouldInspect)
            {
                if (m_hEnemy == m_hTarget) m_hEnemy = null;
                ClearInspectTarget();
                SpotlightDestroy();
            }
        }

        void InspectTarget(Transform target, ScannerFlyMode eFlyMode)
        {
            if (target == null) return;
            SetInspectTargetToEnt(target, SCANNER_CIT_INSPECT_LENGTH);
            m_nFlyMode = eFlyMode;
            m_PendingConditions |= Cond.HaveInspectTarget;
            ClearGoal();
        }

        protected internal override float PossessedAttackInterval => 3f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            var victim = PossessionAimTarget(aim, 30f);
            if (!victim) return false;
            SetInspectTargetToEnt(victim.transform, SCANNER_CIT_INSPECT_LENGTH);
            TakePhoto();
            ScheduleTaskPublic(() => m_pEyeFlash?.SetBrightness(0), 0.1f);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            DeployMine();
            return true;
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!rb) return false;
            float dt = Time.fixedDeltaTime;
            float mag = Mathf.Clamp01(input.magnitude);
            Vector3 dir = mag > 1e-3f ? input / input.magnitude : Vector3.zero;
            MoveInDirection(dt, dir, 250f * mag * (sprint ? 2f : 1f), 400f * mag, 0.15f);
            m_flSpeed = GetMaxSpeed() * (sprint ? 2f : 1f);
            LimitSpeed(GetMaxSpeed() * 2f);
            Vector3 flat = new Vector3(forward.x, 0f, forward.z);
            if (flat.sqrMagnitude > 1e-6f) m_fHeadYaw = VecToYaw(flat);
            return true;
        }

        public override string GetCurrentState() => m_pSchedule != null ? m_pSchedule.id.ToString() : "None";

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse(newState, true, out Sched s)) SetSchedule(s);
            else if (Enum.TryParse(newState, true, out ScannerFlyMode mode)) m_nFlyMode = mode;
        }

        protected override void HandleStateChange() { }

        static float VecToYaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
        static float VecToElevation(Vector3 v) => Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;
        static float SourceYaw(float unityYaw) => -unityYaw;

        static float AngleDiffSource(float destAngle, float srcAngle)
        {
            float delta = destAngle - srcAngle;
            if (destAngle > srcAngle) { if (delta >= 180f) delta -= 360f; }
            else { if (delta <= -180f) delta += 360f; }
            return delta;
        }

        static float Approach(float target, float value, float speed)
        {
            float delta = target - value;
            if (delta > speed) value += speed;
            else if (delta < -speed) value -= speed;
            else value = target;
            return value;
        }

        static float SimpleSplineRemapVal(float val, float A, float B, float C, float D)
        {
            if (A == B) return val >= B ? D : C;
            float cVal = (val - A) / (B - A);
            float s = cVal * cVal;
            return C + (D - C) * (3f * s - 2f * s * cVal);
        }

        sealed class Billboard : MonoBehaviour
        {
            const float SpriteSizeHU = 32f;
            MeshRenderer mr;
            Mesh mesh;
            Color color = Color.white;
            float scale = 1f, worldSize = -1f;
            public int Brightness { get; private set; }

            static Material s_Glow;
            static bool s_Looked;

            public static Material GlowMaterial()
            {
                if (s_Glow != null || s_Looked && !HL2FXLibrary.Ready) return s_Glow;
                s_Looked = true;
                if (!HL2FXLibrary.Ready) return null;
                var t = HL2FXLibrary.Instance.transform.Find("HL2FX light_glow02_add_noz");
                if (t && t.TryGetComponent<MeshRenderer>(out var r)) s_Glow = r.sharedMaterial;
                return s_Glow;
            }

            public static Billboard Create(string name, Transform parent, Vector3 localPos)
            {
                var mat = GlowMaterial();
                if (mat == null) return null;
                var go = new GameObject(name);
                if (parent) go.transform.SetParent(parent, false);
                go.transform.localPosition = localPos;
                var b = go.AddComponent<Billboard>();
                b.mesh = new Mesh { name = name };
                b.mesh.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(.5f, -.5f, 0), new Vector3(.5f, .5f, 0), new Vector3(-.5f, .5f, 0) };
                b.mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                b.mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                b.mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
                go.AddComponent<MeshFilter>().sharedMesh = b.mesh;
                b.mr = go.AddComponent<MeshRenderer>();
                b.mr.sharedMaterial = mat;
                b.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                b.mr.receiveShadows = false;
                b.Apply();
                return b;
            }

            public void SetScale(float s) { scale = s; worldSize = -1f; Apply(); }
            public void SetBrightness(int b) { Brightness = Mathf.Clamp(b, 0, 255); Apply(); }
            public void SetColor(Color c) { color = c; Apply(); }

            void Apply()
            {
                if (mesh == null) return;
                var c = color; c.a = Brightness / 255f;
                c.r *= c.a; c.g *= c.a; c.b *= c.a;
                mesh.colors = new[] { c, c, c, c };
                mr.enabled = Brightness > 0;
                float size = worldSize > 0f ? worldSize : SpriteSizeHU * scale * HU;
                transform.localScale = Vector3.one * size / Mathf.Max(1e-4f, LossyParentScale());
            }

            float LossyParentScale() => transform.parent ? transform.parent.lossyScale.x : 1f;

            void LateUpdate()
            {
                var cam = Camera.main;
                if (cam && mr.enabled) transform.rotation = cam.transform.rotation;
            }

            void OnDestroy() { if (mesh) Destroy(mesh); }
        }

        sealed class TempLight : MonoBehaviour
        {
            Light l;
            float die, decay;

            public static void Create(Vector3 pos, Color color, float radius, float life, float decayPerSec)
            {
                var go = new GameObject("ScannerDLight");
                go.transform.position = pos;
                var t = go.AddComponent<TempLight>();
                t.l = go.AddComponent<Light>();
                t.l.type = LightType.Point;
                t.l.color = color;
                t.l.range = radius;
                t.l.intensity = 2f;
                t.l.shadows = LightShadows.None;
                t.die = Time.time + life;
                t.decay = decayPerSec;
            }

            void Update()
            {
                l.range -= decay * Time.deltaTime;
                if (Time.time >= die || l.range <= 0f) Destroy(gameObject);
            }
        }
    }
}
