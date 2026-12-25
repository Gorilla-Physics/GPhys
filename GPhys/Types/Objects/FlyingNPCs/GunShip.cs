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

using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.PhysNetwork;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class GunShip : GNPC
    {
        private static AudioClip[] _GSalertSoundsClips;
        internal static AudioClip[] GSalertSounds => _GSalertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("see_enemy"),
        };
        private static AudioClip[] _GSengineSoundsClips;
        internal static AudioClip[] GSengineSounds => _GSengineSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("dropship_dropping_pod_loop1"),
            GSounds.Get("dropship_engine_distant_loop1"),
            GSounds.Get("dropship_onground_loop1"),
        };
        private static AudioClip[] _GSmachineGunSoundsClips;
        internal static AudioClip[] GSmachineGunSounds => _GSmachineGunSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("attack_start2"),
            GSounds.Get("attack_stop2"),
        };

        public abstract class GunShipSequence
        {
            protected GunShip gunShip;

            public GunShipSequence(GunShip gunShip)
            {
                this.gunShip = gunShip;
            }

            public virtual void OnStart() { }
            public virtual void OnUpdate() { }
            public virtual void OnEnd() { }
            public virtual bool ShouldTrigger() => false;
        }

        public override string NpcClass => "Combine";
        public static GunShip onlyOneGunShipInstance;

        public const float HU = 0.019f;
        private const float UNIT = HU;

        private const float HELICOPTER_THINK_INTERVAL = 0.1f;
        private const float GUNSHIP_ACCEL_RATE = 500f;
        private const float GUNSHIP_GRAVITY = 384f;
        private const float GUNSHIP_MAX_SPEED = 1056.0f;
        private const float GUNSHIP_MAX_FIRING_SPEED = 200.0f;
        private const float GUNSHIP_ARRIVE_DIST = 128.0f;
        private const float GUNSHIP_HEAD_MAX_UP = -65f;
        private const float GUNSHIP_HEAD_MAX_DOWN = 60f;
        private const float GUNSHIP_HEAD_MAX_LEFT = 60f;
        private const float GUNSHIP_HEAD_MAX_RIGHT = -60f;
        private const float BASE_STITCH_VELOCITY = 800f;
        private const float GUNSHIP_LEAD_DISTANCE = 800.0f;
        private const float GUNSHIP_STITCH_MIN = 512.0f;
        private const float MIN_GROUND_ATTACK_DIST = 500.0f;
        private const float MIN_GROUND_ATTACK_HEIGHT_DIFF = 128.0f;
        private const float GUNSHIP_WASH_ALTITUDE = 1024.0f;
        private const float GUNSHIP_MIN_DAMAGE_THRESHOLD = 50.0f;
        private const float GUNSHIP_INNER_NAV_DIST = 400.0f;
        private const float GUNSHIP_OUTER_NAV_DIST = 800.0f;
        private const float GUNSHIP_BELLYBLAST_TARGET_HEIGHT = 512.0f;
        private const float GUNSHIP_MISSILE_MAX_RESPONSE_TIME = 0.4f;
        private const int GUNSHIP_MAX_HITS_PER_BURST = 5;
        private const float GUNSHIP_BELLY_BLAST_RADIUS = 256.0f;
        private const int BELLY_BLAST_MAX_PUNCH = 5;
        private const float GUNSHIP_GROUND_ATTACK_CHARGE = 3.0f;
        private const float GUNSHIP_CRASH_ARRIVE_DIST = 384.0f;
        private const float GUNSHIP_DESTRUCT_DELAY = 3.0f;
        private const float ENEMY_SEARCH_DISTANCE = 4092f;
        private const float GUNSHIP_FIELD_OF_VIEW = -0.707f;
        private const float GUNSHIP_BURST_DELAY = 2.0f;
        private const float GUNSHIP_ELUDED_TIME = 3.0f;
        private const float GUNSHIP_SEE_ENEMY_SOUND_DELAY = 5.0f;
        private const float GUNSHIP_PING_DELAY = 3.0f;

        public static GConsole.ConVar sk_gunship_burst_size = new GConsole.ConVar("sk_gunship_burst_size", "15", "Rounds in one gunship cannon burst (HL2 skill.cfg)");
        public static GConsole.ConVar sk_gunship_burst_min = new GConsole.ConVar("sk_gunship_burst_min", "800", "Distance the gunship keeps from its enemy while leading it (HL2 units)");
        public static GConsole.ConVar sk_gunship_burst_dist = new GConsole.ConVar("sk_gunship_burst_dist", "768", "Length of the gunship's stitching run (HL2 units)");
        public static GConsole.ConVar sk_gunship_health_increments = new GConsole.ConVar("sk_gunship_health_increments", "5", "Explosive hits needed to kill a gunship (HL2 skill.cfg)");
        public static GConsole.ConVar sk_npc_dmg_gunship = new GConsole.ConVar("sk_npc_dmg_gunship", "40", "Gunship cannon damage to NPCs");
        public static GConsole.ConVar sk_npc_dmg_gunship_to_plr = new GConsole.ConVar("sk_npc_dmg_gunship_to_plr", "3", "Gunship cannon damage to the player");
        public static GConsole.ConVar g_debug_gunship = new GConsole.ConVar("g_debug_gunship", "0", "1 leading, 2 path, 3 stitching, 4 bellyblast");
        public static GConsole.ConVar Omniscient = new GConsole.ConVar("gunship_omniscient", "0", "InputOmniscientOn: the gunship always knows where its enemy is (but won't fire through cover unless blindfire is on).");
        public static GConsole.ConVar Blindfire = new GConsole.ConVar("gunship_blindfire", "0", "InputBlindfireOn: the gunship fires at an occluded enemy.");
        public static GConsole.ConVar Bellyblast = new GConsole.ConVar("gunship_bellyblast", "1", "Let the gunship pick ground attacks itself (HL2 only compiles CheckGroundAttack with BELLYBLAST defined).");

        private const int GUNSHIP_DEBUG_PATH = 2;
        private const int GUNSHIP_DEBUG_STITCHING = 3;
        private const int GUNSHIP_DEBUG_BELLYBLAST = 4;

        public float maxSpeed = GUNSHIP_MAX_SPEED * HU;
        public float detectionRange = ENEMY_SEARCH_DISTANCE * HU;
        public float attackRange = 900f;
        public float machineGunDamage = 40f;

        public ParticleSystem muzzleFlashParticleSystem;
        public Transform[] gunMounts;

        public AudioClip[] engineSounds;
        public AudioClip[] machineGunSounds;
        public AudioClip[] alertSounds;
        public AudioClip chargeUp_belly;
        public AudioClip attack_belly;
        public AudioSource audioSource;
        public AudioSource weaponAudioSource;
        public AudioSource rotor;
        public AudioSource exhaust;

        public Rigidbody rb;
        public ParticleSystem engineEffect;
        public Light searchLight;
        public Animator Animator;
        public ParticleSystem smokeEffect;
        public GameObject RotorWash;
        public FanManager.ParticleFan rotorWashFan;
        public Transform bellyCannon;
        public ParticleSystem bellyCannonEffect;

        private HL2FXLibrary hl2fx => !isPlasmaGunship && HL2FXLibrary.Ready ? HL2FXLibrary.Instance : null;
        private HL2FXLibrary.GunshipCannon cannonFX;
        private HL2FXLibrary.SmokeTrail smokeTrail;
        private Transform exhaustAttachment;

        public bool isLiveEventShip = false;
        public bool dontPlayMusic = false;
        public bool noTargeting = false;
        public bool isPlasmaGunship = false;
        public float hoverHeight = 5f;

        public List<GameObject> ActiveTargets;
        public List<Transform> allLastTargets = new List<Transform>();
        public List<Vector3> allLastTargetPositions = new List<Vector3>();

        public const string m_poseFin_Sway = "Sway";
        public const string m_poseFin_Accel = "Accel";
        public const string m_poseNeck_Up = "Up";
        public const string m_poseNeck_Right = "Right";

        private enum State
        { Patrol, Hunt, Attack, Dead, BellyCannonAttack, BellyCannonAttack2 }

        private enum LifeState { Alive, Dying, Dead }

        private State currentState = State.Patrol;
        private LifeState m_lifeState = LifeState.Alive;

        private bool isInitialized = false;
        private Vector3 cachedPosition;
        private float m_flLastThinkTime;
        private float m_flDeltaT;

        private Transform currentTarget;
        private GNPC enemyNpc;
        private Rocket enemyRocket;
        private bool m_bNewEnemy;
        private bool m_bEnemyDead;
        private bool m_bEnemyOccluded;
        private float m_flLastSeen = -100f;
        private float m_flPrevSeen = -100f;
        private float lastTargetDetectionTime;
        private Transform pendingBestEnemy;
        public float targetDetectionInterval = 0.3f;

        private Vector3 m_vecDesiredPosition;
        private Vector3 m_vecTargetPosition;
        private Vector3 m_vecDesiredFaceDir = Vector3.forward;
        private Vector3 m_vecRandomOffset = Vector3.zero;
        private float m_flRandomOffsetTime = -1f;
        private Vector3 m_vecAngAcceleration = Vector3.zero;
        private Vector3 m_localAngularVelocity = Vector3.zero;
        private Vector3 m_localAngles = Vector3.zero;
        private bool m_bAnglesInitialized = false;
        private float m_flFlightTickAccum = 0f;
        private float m_finAccelTarget = 0f;
        private float m_finSwayTarget = 0f;
        private float m_flGoalSpeed = 0f;
        public float m_flForce = 0;
        public Vector3 LastVecImpulse;
        public Vector3 lastVel = Vector3.zero;

        private Vector3 patrolTarget;
        public bool didSetTrack = false;

        public Vector3 overrideTargetPosition = Vector3.zero;
        public bool useOverrideTargetPosition = false;
        public Vector3 overrideTargetRotation = Vector3.zero;
        public bool useOverrideTargetRotation = false;
        public bool overrideHasSpeed = false;

        private bool m_bIsFiring;
        private bool m_bPreFire;
        private int m_iBurstSize;
        private int m_iBurstHits;
        private float m_flTimeNextAttack;
        private float m_flNextSeeEnemySound;
        private Vector3 m_vecAttackPosition;
        private Vector3 m_vecAttackVelocity;
        public Vector3 currentInaccurateShootPoint;
        public bool isToggledWeaponLoop = false;
        private NpcPossession gunneryPossession;

        private float m_flHeadYaw;
        private float m_flHeadPitch;
        public Quaternion lastRotation;
        public float currentTailSway = 0f;

        private bool m_bCanGroundAttack = true;
        private bool m_bIsGroundAttacking;
        private bool m_bGroundAttackSuper;
        private float m_flGroundAttackTime;
        private float m_flNextGroundAttack;
        private Transform m_hGroundAttackTarget;
        private Vector3 m_vecHitPos;
        private float m_flNextWarningBeamDamage;

        private bool m_bInvulnerable;
        private Transform m_hCrashTarget;
        private Maps.Source.SourceEntityIO.CrashTarget mapCrash;
        private float m_flNextGunshipCrashFind;
        private float m_flEndDestructTime;
        private float m_flDyingThinkAccum;
        private GameObject m_hRagdoll;
        public Vector3 bestDeathPos = Vector3.zero;
        public bool isUsingDeathTarget;

        public float lastPing = 0f;
        public float pingDelay = GUNSHIP_PING_DELAY;
        private float m_flTimeNextPing;
        private List<GunShipSequence> sequences = new List<GunShipSequence>();
        private GunShipSequence activeSequence;

        private Vector3 mindControlMovementInput = Vector3.zero;
        private Vector3 mindControlTargetPosition = Vector3.zero;
        private Vector3 mindControlVelocity = Vector3.zero;
        private float mindControlSpeed = 20f;
        private float mindControlAcceleration = 25f;
        private float mindControlDeceleration = 15f;
        private float mindControlMaxSpeed = 30f;
        private float mindControlBoostMultiplier = 1.8f;
        private bool mindControlAttacking = false;
        private bool mindControlAttackDebounce = false;
        private Transform fallbackTarget;
        public bool isBellyControlMind = false;
        public bool isBellyControlMindDebounce = false;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 100f;
            base.Start();

            InitializeGunShip();
        }

        private void InitializeGunShip()
        {
            if (isLiveEventShip)
            {
                PhysNetworking.SendNetwEvent("GunShipSpawned", PhysNetworking.SpawnedObjectAndIDs[this.gameObject]);
            }

            if (onlyOneGunShipInstance != null)
            {
                Log.Warn("Multiple GunShip instances detected, only one will be used.");
                Destroy(gameObject);
                return;
            }

            rotor = findBone("Whine").GetComponent<AudioSource>();
            exhaust = findBone("RotorLoop").GetComponent<AudioSource>();
            airBlast = findBone("Machine")?.GetComponent<AudioSource>();
            rotor.dopplerLevel = 0f;
            exhaust.dopplerLevel = 0f;
            exhaust.volume = 0f;
            if (airBlast != null) { airBlast.dopplerLevel = 0f; airBlast.volume = 0f; }
            var nearFar = rotor.AddComponent<NearFarSourceManager>();
            nearFar.nearDistance = 0f;
            nearFar.farDistance = 25f;
            nearFar.farVolumeDistance = 200f;

            findBone("gunship.qc_skeleton").localRotation = Quaternion.Euler(270f, 270f, 0f);

            isMachineryOrPowerful = true;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            rb.mass = 100;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.includeLayers = groundLayer;
            GetComponent<Collider>().includeLayers = groundLayer;

            bellyCannon = findBone("Ilovevore123");
            bellyCannonEffect = bellyCannon.GetComponentInChildren<ParticleSystem>();

            exhaustAttachment = findBone("exhaustl") ?? findBone("Steam") ?? transform;

            var sources = gameObject.SplitEmitters();
            audioSource = sources.Length > 0 ? sources[0] : gameObject.AddComponent<AudioSource>();

            ExplosiveObject.ignoreColliders_Global.Add(this.GetComponent<Collider>());

            weaponAudioSource = sources.Length > 1 ? sources[1] : null;
            if (weaponAudioSource == null)
            {
                GameObject weaponAudio = new GameObject("WeaponAudio");
                weaponAudio.transform.SetParent(transform);
                weaponAudioSource = weaponAudio.AddComponent<AudioSource>();
            }

            SetupGunMounts();

            SetRandomPatrolTarget();
            m_vecDesiredPosition = patrolTarget;
            cachedPosition = transform.position;

            Animator = GetComponentInChildren<Animator>();

            if (searchLight != null)
                searchLight.enabled = true;

            if (ActiveTargets == null)
                ActiveTargets = new List<GameObject>();

            cameraDistance = 25f;
            cameraHeight = 3f;

            fallbackTarget = new GameObject("GunShipFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            StartNamedCoroutine("UpdatePersTargets", UpdateActiveTargets());

            RotorWash = Instantiate(Plugin.Instance.RotorWash);
            rotorWashFan = RotorWash.AddComponent<FanManager.ParticleFan>();
            rotorWashFan.Spawn(
                FanManager.ParticleFan.ParticleFanType_t.PARTICLE_FAN_TYPE_ROTOR_WASH,
                transform.position,
                Vector3.down,
                new List<ParticleSystem>() { RotorWash.transform.GetChild(0).GetComponent<ParticleSystem>() },
                new List<ParticleSystem>() { RotorWash.transform.GetChild(1).GetComponent<ParticleSystem>(), RotorWash.transform.GetChild(1).GetChild(0).GetComponent<ParticleSystem>(), RotorWash.transform.GetChild(1).GetChild(1).GetComponent<ParticleSystem>() },
                true
            );

            rb.linearDamping = 0f;
            rb.angularDamping = 0.05f;
            rb.maxAngularVelocity = 999f;
            rb.useGravity = false;

            Animator.SetLayerWeight(2, 1);

            Transform smokeOwner = findBone("Steam");
            if (smokeOwner != null)
                smokeEffect = smokeOwner.GetComponent<ParticleSystem>();

            m_flTimeNextAttack = Time.time;
            m_flNextSeeEnemySound = Time.time;
            m_flTimeNextPing = Time.time + 2f;
            m_flLastThinkTime = Time.time;
            m_flGoalSpeed = GUNSHIP_MAX_SPEED;

            isInitialized = true;
        }

        private AudioSource airBlast;

        public void UpdateRotor(int iPitch)
        {
            if (rotor == null || exhaust == null) return;
            float lerp = 1f - Mathf.Exp(-10f * Time.deltaTime);
            float pitch = Mathf.Clamp(iPitch / 100f, 0.5f, 2.5f);
            exhaust.pitch = Mathf.Lerp(exhaust.pitch, pitch, lerp);
            rotor.pitch = Mathf.Lerp(rotor.pitch, pitch, lerp);
            if (!isDead) rotor.volume = Mathf.Lerp(rotor.volume, 1f, lerp);

            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 delta = cam.transform.position - transform.position;
            delta.y = 0f;
            float distSqr = delta.sqrMagnitude / (HU * HU);

            float flVolume = Mathf.Clamp01(Mathf.InverseLerp(1800f * 1800f, 900f * 900f, distSqr));
            exhaust.volume = Mathf.Lerp(exhaust.volume, flVolume, lerp);

            if (airBlast != null)
            {
                flVolume = Mathf.Clamp01(Mathf.InverseLerp(700f * 700f, 600f * 600f, distSqr));
                airBlast.volume = Mathf.Lerp(airBlast.volume, flVolume, lerp);
            }
        }

        public void LateUpdate()
        {
            if (isDead) return;
            if (bellyCannon != null)
                bellyCannon.rotation = Quaternion.Euler(359.993f, 0.002732762f, -0.001194001f);

            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 dir = (cam.transform.position - transform.position).normalized;
            Vector3 playerVelocity = GTPlayer.Instance.playerRigidBody?.linearVelocity ?? Vector3.zero;
            Vector3 myVelocity = rb?.linearVelocity ?? Vector3.zero;
            float velReceiver = Vector3.Dot(playerVelocity, dir);
            float velTransmitter = -Vector3.Dot(myVelocity, dir);
            const float SPEED_OF_SOUND = 13049f * HU;
            int iPitch = Mathf.RoundToInt(100f * ((1f - velReceiver / SPEED_OF_SOUND) / (1f + velTransmitter / SPEED_OF_SOUND)));
            UpdateRotor(Mathf.Clamp(iPitch, 50, 250));
        }

        private void PlaySound(AudioClip[] clips, float[] pitchRange = null)
        {
            if (clips != null && clips.Length > 0 && audioSource != null)
            {
                audioSource.pitch = pitchRange != null && pitchRange.Length == 2 ? UnityEngine.Random.Range(pitchRange[0], pitchRange[1]) : 1f;
                AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
                if (clip != null)
                    audioSource.PlayOneShot(clip);
            }
        }

        private void PlaySound(string clip) => PlaySound(new[] { PrecacheAsset<AudioClip>(clip) });

        private void PlayWeaponSound(AudioClip clip)
        {
            if (clip != null && weaponAudioSource != null)
                weaponAudioSource.PlayOneShot(clip);
        }

        public void ToggleWeaponShootLoop(bool on)
        {
            if (cannonLoopSource == null)
            {
                if (!on || weaponAudioSource == null) { isToggledWeaponLoop = false; return; }
                cannonLoopSource = weaponAudioSource.gameObject.AddEmitter();
                cannonLoopSource.spatialBlend = weaponAudioSource.spatialBlend;
                cannonLoopSource.rolloffMode = weaponAudioSource.rolloffMode;
                cannonLoopSource.minDistance = weaponAudioSource.minDistance;
                cannonLoopSource.maxDistance = weaponAudioSource.maxDistance;
                cannonLoopSource.outputAudioMixerGroup = weaponAudioSource.outputAudioMixerGroup;
                cannonLoopSource.playOnAwake = false;
                cannonLoopSource.loop = true;
                cannonLoopSource.pitch = 0.9f;
                cannonLoopSource.clip = PrecacheAsset<AudioClip>(isPlasmaGunship ? "plasmaship_gunship_fire_loop1" : "gunship_weapon_fire_loop6");
            }
            if (on)
            {
                if (!cannonLoopSource.isPlaying) cannonLoopSource.Play();
                isToggledWeaponLoop = true;
            }
            else
            {
                cannonLoopSource.Stop();
                isToggledWeaponLoop = false;
            }
        }

        private AudioSource cannonLoopSource;

        private void StopLoopingSounds()
        {
            ToggleWeaponShootLoop(false);
            if (rotor) rotor.Stop();
            if (exhaust) exhaust.Stop();
            if (airBlast) airBlast.Stop();
        }

        private void SetupGunMounts()
        {
            if (gunMounts == null || gunMounts.Length == 0)
                gunMounts = new Transform[1];

            Transform pewpewpart = findBone("pewpewpart");
            if (pewpewpart != null)
            {
                gunMounts[0] = pewpewpart;
            }
            else
            {
                Log.Warn("Could not find 'pewpewpart' bone, creating placeholder gun mount");
                GameObject gunMount = new GameObject("GunMount");
                gunMount.transform.SetParent(transform);
                gunMounts[0] = gunMount.transform;
            }

            if (gunMounts[0] != null && gunMounts[0].childCount > 0)
                muzzleFlashParticleSystem = gunMounts[0].GetChild(0).gameObject.GetComponent<ParticleSystem>();
        }

        private Transform findBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name == name)
                    return current;
                for (int i = 0; i < current.childCount; i++)
                    stack.Push(current.GetChild(i));
            }
            return null;
        }

        private const float PATROL_MIN_AGL = 10f, PATROL_MAX_AGL = 25f, TERRAIN_CLEARANCE = 8f, HULL_RADIUS = 3f;
        private const float PATROL_ARRIVE_RADIUS = 6f, PATROL_PATIENCE = 8f, PATROL_MAX_DIST = 80f;
        private readonly AirPatrol.Progress patrolProgress = new AirPatrol.Progress();

        private void SetRandomPatrolTarget()
        {
            patrolTarget = AirPatrol.PickPoint(transform.position, 4f * PATROL_ARRIVE_RADIUS, PATROL_MAX_DIST, PATROL_MIN_AGL, PATROL_MAX_AGL, AirPatrol.DefaultMask, transform, HULL_RADIUS);
        }

        private Vector3 ClearOfTerrain(Vector3 target) =>
            AirPatrol.AvoidTerrain(transform, rb != null ? rb.linearVelocity : Vector3.zero, target, TERRAIN_CLEARANCE, HULL_RADIUS, AirPatrol.DefaultMask);

        private IEnumerator UpdateActiveTargets()
        {
            while (!isDead)
            {
                ActiveTargets.Clear();
                var allNPCs = Plugin.EmulateFindGNPC();
                for (int i = 0; i < allNPCs.Length; i++)
                {
                    var npc = allNPCs[i];
                    if (npc != null && npc.gameObject.activeInHierarchy && npc != this)
                        ActiveTargets.Add(npc.gameObject);
                }
                yield return new WaitForSeconds(10f);
            }
        }

        protected override void Think()
        {
            if (isDead || !isInitialized) return;

            if (mindControl)
            {
                if (mindControlCamera == null)
                    CreateMindControlCamera();
                HandleMindControlCameraInput();
                HandleMindControlInput();
                return;
            }
            else if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            m_flDeltaT = Time.time - m_flLastThinkTime;
            m_flLastThinkTime = Time.time;
            cachedPosition = transform.position;

            if (isBeingMindControlled || disableThinking)
                return;

            PrescheduleThink();

            Hunt();

            if (currentTarget != null && !IsEnemyAlive())
                SetEnemy(null);

            HelicopterPostThink();
        }

        private void PrescheduleThink()
        {
            Ping();
            DoCombat();
            MoveHead();
        }

        private void Hunt()
        {
            UpdateEnemy();
            UpdateTrackNavigation();
            UpdateDesiredPosition();
            UpdateFacingDirection();
            FireWeapons();
        }

        private void HelicopterPostThink()
        {
            if (m_bEnemyDead)
            {
                if (m_bIsFiring && m_iBurstSize > 8)
                    m_iBurstSize = 8;
                m_bEnemyDead = false;
            }
        }

        private void Ping()
        {
            if (m_lifeState != LifeState.Alive || Time.time <= m_flTimeNextPing) return;

            if (currentTarget != null)
            {
                if (!m_bEnemyOccluded && HasSeenEnemyThisThink()) return;
                PlaySound(isPlasmaGunship ? "plasmaship_ping_search" : "ping_search");
            }
            else
            {
                PlaySound("ping_search");
            }
            lastPing = Time.time;
            m_flTimeNextPing = Time.time + pingDelay;
        }

        public void UpdatePing() => Ping();

        private bool HasSeenEnemyThisThink() => m_flLastSeen >= Time.time - HELICOPTER_THINK_INTERVAL * 1.5f;

        private bool HasEnemy => currentTarget != null;

        private bool IsTargettingMissile() => enemyRocket != null;

        private bool IsPlayerTransform(Transform t) =>
            t != null && GorillaTagger.Instance != null && t.root == GorillaTagger.Instance.transform.root;

        private bool IsEnemyAlive()
        {
            if (currentTarget == null || !currentTarget.gameObject.activeInHierarchy) return false;
            if (SourceMapCanTarget?.Invoke(currentTarget) == false) return false;
            if (enemyNpc != null) return !enemyNpc.IsDead;
            if (enemyRocket != null) return enemyRocket.isActiveAndEnabled && !enemyRocket.isAuger;
            if (IsPlayerTransform(currentTarget)) return GlobalGorillaTransform != null;
            return true;
        }

        private void SetEnemy(Transform enemy)
        {
            if (enemy == currentTarget) return;
            if (currentTarget != null && enemy == null && enemyNpc == null && enemyRocket == null)
            {
                allLastTargets.Add(currentTarget);
                allLastTargetPositions.Add(currentTarget.position);
            }
            currentTarget = enemy;
            enemyNpc = enemy ? enemy.GetComponentInParent<GNPC>() : null;
            enemyRocket = enemy ? enemy.GetComponent<Rocket>() : null;
            m_bEnemyOccluded = false;
        }

        private void UpdateEnemy()
        {
            if (m_lifeState != LifeState.Alive)
            {
                SetEnemy(null);
                return;
            }

            if (Time.time - lastTargetDetectionTime >= targetDetectionInterval)
            {
                lastTargetDetectionTime = Time.time;
                pendingBestEnemy = BestEnemy();
            }

            ChooseEnemy();

            if (HasEnemy)
            {
                GatherEnemyConditions();
                if (!HasEnemy) return;

                if (FVisible(currentTarget))
                {
                    if (m_flLastSeen < Time.time - 2f)
                        m_flPrevSeen = Time.time;
                    m_flLastSeen = Time.time;
                    m_vecTargetPosition = EnemyWorldSpaceCenter();
                }
            }
            else
            {
                m_vecTargetPosition = m_vecDesiredPosition;
            }
        }

        private void ChooseEnemy()
        {
            if (m_bIsFiring)
                return;

            Transform pNewEnemy = pendingBestEnemy;
            if (pNewEnemy != null && !pNewEnemy.gameObject.activeInHierarchy) pNewEnemy = null;

            if (pNewEnemy != currentTarget)
            {
                SetEnemy(pNewEnemy);
                if (pNewEnemy != null)
                {
                    m_bNewEnemy = true;
                    m_flLastSeen = m_flPrevSeen = Time.time;
                }
            }
        }

        private void GatherEnemyConditions()
        {
            if (!IsEnemyAlive())
            {
                m_bEnemyDead = true;
                return;
            }

            if (!FVisible(currentTarget) && Time.time - m_flLastSeen >= GUNSHIP_ELUDED_TIME && !m_bIsFiring)
            {
                pendingBestEnemy = null;
                SetEnemy(null);
            }
        }

        private Transform BestEnemy()
        {
            if (noTargeting) return null;

            float searchSqr = detectionRange * detectionRange;

            Rocket bestRocket = null;
            float bestRocketDist = float.MaxValue;
            foreach (var rocket in Rocket.activeRockets)
            {
                if (rocket == null || !rocket.isActiveAndEnabled || rocket.isAuger) continue;
                float d = (rocket.transform.position - cachedPosition).sqrMagnitude;
                if (d < searchSqr && d < bestRocketDist && InViewCone(rocket.transform.position))
                {
                    bestRocket = rocket;
                    bestRocketDist = d;
                }
            }
            if (bestRocket != null)
                return bestRocket.transform;

            Transform best = null;
            float bestDist = float.MaxValue;

            var npcs = Plugin.SpawnedGNPCs_GNPCType;
            for (int i = 0; i < npcs.Count; i++)
            {
                var npc = npcs[i];
                if (npc == null || npc == this || !npc.gameObject.activeInHierarchy || npc.IsDead ||
                    !(SourceMapCanTarget?.Invoke(npc.transform) ?? (!npc.IsCombine && npc.NpcClass != "Combine")))
                    continue;
                float d = (npc.transform.position - cachedPosition).sqrMagnitude;
                if (d < searchSqr && d < bestDist && InViewCone(npc.transform.position) && CanSee(npc.transform) == SeeResult.SawNormally)
                {
                    best = npc.transform;
                    bestDist = d;
                }
            }

            var player = GlobalGorillaTransform;
            if (player != null)
            {
                float d = (player.position - cachedPosition).sqrMagnitude;
                if (d < searchSqr && d <= bestDist && SourceMapCanTarget?.Invoke(player) != false && InViewCone(player.position) && CanSee(player) == SeeResult.SawNormally)
                {
                    best = player;
                    bestDist = d;
                }
            }

            if (best == null && HasEnemy && Time.time - m_flLastSeen < GUNSHIP_ELUDED_TIME)
                return currentTarget;

            return best;
        }

        private bool InViewCone(Vector3 pos)
        {
            Vector3 dir = (pos - cachedPosition).normalized;
            return Vector3.Dot(transform.forward, dir) > GUNSHIP_FIELD_OF_VIEW;
        }

        private bool FVisible(Transform target)
        {
            if (target == null) return false;
            bool fReturn = enemyRocket != null && target == enemyRocket.transform
                ? !Physics.Linecast(MuzzlePosition(), target.position, groundLayer)
                : CanSee(target) == SeeResult.SawNormally;

            m_bEnemyOccluded = !fReturn;
            return fReturn || Omniscient.GetInt() == 1;
        }

        public enum SeeResult
        {
            SawNormally,
            DidNotSee
        }

        public new SeeResult CanSee(Transform target)
        {
            if (target == null) return SeeResult.DidNotSee;

            Vector3 baseOrigin = skinnedMeshRenderers != null && skinnedMeshRenderers.Length > 0 && skinnedMeshRenderers[0] != null
                ? skinnedMeshRenderers[0].bounds.ClosestPoint(target.position)
                : transform.position;

            const float gridSize = 0.5f;
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++)
                {
                    Vector3 origin = baseOrigin + transform.TransformDirection(new Vector3((col - 1) * gridSize, (row - 1) * gridSize, 0f));
                    Vector3 toTarget = target.position - origin;
                    if (!Physics.Raycast(origin, toTarget.normalized, out RaycastHit hit, toTarget.magnitude, groundLayer))
                        return SeeResult.SawNormally;
                    if (hit.transform.root == target.root)
                        return SeeResult.SawNormally;
                }
            }
            return SeeResult.DidNotSee;
        }

        private Vector3 EnemyWorldSpaceCenter()
        {
            if (currentTarget == null) return m_vecAttackPosition;
            if (enemyNpc != null) return enemyNpc.WorldSpaceCenter();
            if (IsPlayerTransform(currentTarget) && GorillaTagger.Instance.bodyCollider != null)
                return GorillaTagger.Instance.bodyCollider.bounds.center;
            return currentTarget.position;
        }

        private Vector3 EnemyEyePosition()
        {
            if (currentTarget == null) return m_vecAttackPosition;
            if (enemyNpc != null) return enemyNpc.EyePosition();
            return currentTarget.position;
        }

        private Vector3 EnemyAbsOrigin()
        {
            if (currentTarget == null) return m_vecAttackPosition;
            if (enemyNpc != null) return enemyNpc.GetAbsOrigin();
            if (IsPlayerTransform(currentTarget) && GorillaTagger.Instance.bodyCollider != null)
                return new Vector3(currentTarget.position.x, GorillaTagger.Instance.bodyCollider.bounds.min.y, currentTarget.position.z);
            return currentTarget.position;
        }

        private static Vector3 EntityVelocity(Transform t)
        {
            if (t == null) return Vector3.zero;
            if (GorillaTagger.Instance != null && t.root == GorillaTagger.Instance.transform.root)
                return GTPlayer.Instance?.playerRigidBody?.linearVelocity ?? Vector3.zero;
            var agent = t.GetComponentInParent<UnityEngine.AI.NavMeshAgent>();
            if (agent != null && agent.enabled) return agent.velocity;
            var body = t.GetComponentInParent<Rigidbody>();
            return body != null ? body.linearVelocity : Vector3.zero;
        }

        private static Vector3 PredictedPosition(Transform t, float time) => t.position + EntityVelocity(t) * time;

        private void UpdateTrackNavigation()
        {
            if (OnMapTrack)
            {
                m_vecDesiredPosition = MapPath.Goal;
                return;
            }

            if (useOverrideTargetPosition)
            {
                m_vecDesiredPosition = overrideTargetPosition;
                return;
            }

            if (pathTrack != null && MapPath == null)
            {
                var nextTrack = pathTrack.GetNext();
                Vector3 trackPos = (nextTrack ?? pathTrack).transform.position;
                float arrive = Mathf.Max(GUNSHIP_ARRIVE_DIST * HU, PATROL_ARRIVE_RADIUS, nextTrack != null ? nextTrack.m_flRadius : 0f);
                bool reached = (trackPos - cachedPosition).magnitude < arrive || patrolProgress.Stalled(trackPos, cachedPosition, PATROL_PATIENCE);
                if (reached && nextTrack != null)
                {
                    pathTrack.InputPass();
                    SetPathTrack(nextTrack);
                }
                else if (reached)
                {
                    RemovePathTrack();
                    SetRandomPatrolTarget();
                    m_vecDesiredPosition = ClearOfTerrain(patrolTarget);
                    return;
                }
                m_vecDesiredPosition = ClearOfTerrain(trackPos);
                return;
            }

            if (HasEnemy && enemyRocket == null && Plugin.Instance.gayTrack != null && !didSetTrack)
            {
                this.DelayedAction(5f, () => SetPathTrack(Plugin.Instance.gayTrack));
                didSetTrack = true;
            }

            if ((patrolTarget - cachedPosition).sqrMagnitude <= PATROL_ARRIVE_RADIUS * PATROL_ARRIVE_RADIUS
                || patrolProgress.Stalled(patrolTarget, cachedPosition, PATROL_PATIENCE))
                SetRandomPatrolTarget();

            m_vecDesiredPosition = ClearOfTerrain(patrolTarget);
        }

        private bool OnMapTrack => m_lifeState == LifeState.Alive && !mindControl && !isBeingMindControlled &&
            !m_hCrashTarget && MapPath is { Steering: true };

        private void UpdateDesiredPosition()
        {
            if (m_hCrashTarget != null)
                m_vecDesiredPosition = m_hCrashTarget.position + Vector3.up * (128f * HU);
            else if (!OnMapTrack && m_hGroundAttackTarget != null)
                m_vecDesiredPosition = m_hGroundAttackTarget.position + Vector3.up * (GUNSHIP_BELLYBLAST_TARGET_HEIGHT * HU);
        }

        private void UpdateFacingDirection()
        {
            if (HasEnemy)
            {
                if (m_lifeState == LifeState.Alive && m_flLastSeen + 5f > Time.time)
                    m_vecDesiredFaceDir = m_vecTargetPosition - transform.position;
            }
            else
            {
                if ((m_vecDesiredPosition - transform.position).sqrMagnitude > HU * HU)
                    m_vecDesiredFaceDir = m_vecDesiredPosition - transform.position;
                else
                    m_vecDesiredFaceDir = transform.forward;
            }
            if (m_vecDesiredFaceDir.sqrMagnitude < 1e-6f) m_vecDesiredFaceDir = transform.forward;
            m_vecDesiredFaceDir.Normalize();
        }

        public void SetTargetPosition(Vector3 targetPosition, float speed)
        {
            overrideTargetPosition = targetPosition;
            useOverrideTargetPosition = true;
            m_flGoalSpeed = speed / HU;
        }

        private void DoCombat()
        {
            if (HasEnemy && m_bNewEnemy)
            {
                m_bNewEnemy = false;
                if (IsPlayerTransform(currentTarget) && m_flNextSeeEnemySound < Time.time)
                {
                    m_flNextSeeEnemySound = Time.time + GUNSHIP_SEE_ENEMY_SOUND_DELAY;
                    {
                        AudioClip[] clips = !isPlasmaGunship
                            ? (alertSounds != null && alertSounds.Length > 0 ? alertSounds : new[] { PrecacheAsset<AudioClip>("see_enemy") })
                            : new[]
                            {
                                PrecacheAsset<AudioClip>("plasmaship_gunship_alert1"),
                                PrecacheAsset<AudioClip>("plasmaship_gunship_alert2."),
                                PrecacheAsset<AudioClip>("plasmaship_gunship_alert3"),
                            };
                        PlaySound(clips);
                    }
                }

                if (IsTargettingMissile())
                {
                    PlaySound(isPlasmaGunship ? "plasmaship_forget_flare-temp2" : "gunship_moan");
                    if (m_flTimeNextAttack > Time.time && m_flTimeNextAttack - Time.time > GUNSHIP_MISSILE_MAX_RESPONSE_TIME)
                    {
                        m_flTimeNextAttack = Time.time + GUNSHIP_MISSILE_MAX_RESPONSE_TIME;
                        m_iBurstSize = sk_gunship_burst_size.GetInt();
                    }
                }
            }
            else
            {
                m_bNewEnemy = false;
            }

            if (m_hGroundAttackTarget != null && !m_bIsGroundAttacking)
            {
                Vector3 vecTarget = m_hGroundAttackTarget.position + Vector3.up * (GUNSHIP_BELLYBLAST_TARGET_HEIGHT * HU);
                float flDistance = (vecTarget - transform.position).magnitude;
                Vector3 vec2DVelocity = rb.linearVelocity;
                Vector3 vec2DTargetVelocity = EntityVelocity(m_hGroundAttackTarget);
                vec2DVelocity.y = vec2DTargetVelocity.y = 0f;
                float flVelocityDiff = (vec2DVelocity - vec2DTargetVelocity).magnitude;
                if (flDistance < 100f * HU && flVelocityDiff < 200f * HU)
                    StartGroundAttack();
            }

            if (m_bIsFiring)
            {
                if (m_iBurstSize > 0 && Time.time > m_flTimeNextAttack)
                {
                    UpdateEnemyTarget();
                    FireCannonRound();
                }
                else if (m_iBurstSize < 1)
                {
                    bool missile = IsTargettingMissile();
                    StopCannonBurst();
                    if (missile)
                        m_flTimeNextAttack = Time.time + 0.5f;
                }
            }
            else
            {
                if (HasEnemy)
                    m_vecAttackPosition = EnemyEyePosition();

                if (Bellyblast.GetInt() == 1 && CheckGroundAttack())
                    StartGroundAttack(isPlasmaGunship && UnityEngine.Random.value < 0.5f);

                if (m_bIsGroundAttacking)
                {
                    m_vecHitPos = GetGroundAttackHitPosition();
                    if (cannonFX != null) cannonFX.Target = m_vecHitPos;
                    ManageWarningBeam();

                    if (m_flGroundAttackTime < Time.time)
                        StopGroundAttack(true);
                }
            }

            if (m_bIsFiring) currentState = State.Attack;
            else if (m_bIsGroundAttacking) currentState = m_bGroundAttackSuper ? State.BellyCannonAttack2 : State.BellyCannonAttack;
            else currentState = HasEnemy ? State.Hunt : State.Patrol;
        }

        private void FireWeapons()
        {
            if (FireGun())
            {
                if (m_flGoalSpeed > GetMaxSpeedFiring())
                    m_flGoalSpeed = GetMaxSpeedFiring();
            }
        }

        private float GetMaxSpeed() => SourcePathSpeed > 0 ? SourcePathSpeed / HU : GUNSHIP_MAX_SPEED;
        private float GetMaxSpeedFiring() => GUNSHIP_MAX_SPEED;

        private float GroundDistToPosition(Vector3 pos)
        {
            Vector3 vecDiff = transform.position - pos;
            vecDiff.y = 0f;
            return vecDiff.magnitude;
        }

        private bool FireGun()
        {
            if (m_lifeState != LifeState.Alive || m_bIsGroundAttacking)
                return false;

            if (!HasEnemy || m_bIsFiring || Time.time <= m_flTimeNextAttack)
                return false;

            if (m_flGoalSpeed > GetMaxSpeedFiring())
                m_flGoalSpeed = GetMaxSpeedFiring();

            bool bTargetingMissile = IsTargettingMissile();
            if (!bTargetingMissile && !m_bPreFire)
            {
                m_bPreFire = true;
                m_flTimeNextAttack = Time.time + 0.5f;
                PlayWeaponSound(machineGunSounds != null && machineGunSounds.Length > 0 ? machineGunSounds[0] : null);
                return false;
            }

            if (m_bEnemyOccluded && Blindfire.GetInt() != 1)
                return false;

            if (!bTargetingMissile && GroundDistToPosition(EnemyAbsOrigin()) < GUNSHIP_STITCH_MIN * HU)
                return false;

            Vector3 vecToEnemy = (GetEnemyTarget() - MuzzlePosition()).normalized;
            if (Vector3.Dot(vecToEnemy, AimDirection()) > 0.9f)
            {
                StartCannonBurst(sk_gunship_burst_size.GetInt());
                return true;
            }

            return false;
        }

        private void FireCannonRound()
        {
            Vector3 vecMuzzle = MuzzlePosition();
            Vector3 vecAimDir = AimDirection();
            Vector3 vecEnemyTarget = GetEnemyTarget();
            Vector3 vecToEnemy = (vecEnemyTarget - vecMuzzle).normalized;

            if (g_debug_gunship.GetInt() == GUNSHIP_DEBUG_STITCHING)
            {
                VisualDebug.Instance.DrawLine(vecMuzzle, vecEnemyTarget, Color.yellow);
                VisualDebug.Instance.DrawLine(vecMuzzle, vecMuzzle + vecAimDir * (64f * HU), Color.red);
            }

            Vector3 vecDotCheck = vecToEnemy;
            if (HasEnemy)
                vecDotCheck = (EnemyAbsOrigin() - vecMuzzle).normalized;

            if (Vector3.Dot(vecDotCheck, vecAimDir) < 0.8f)
            {
                StopCannonBurst();
                return;
            }

            m_flTimeNextAttack = Time.time + 0.05f;

            if (IsTargettingMissile())
            {
                Vector3 coneDir = (vecToEnemy + UnityEngine.Random.insideUnitSphere * Mathf.Tan(5f * Mathf.Deg2Rad)).normalized;
                FireShot(vecMuzzle, coneDir, 1f, null);

                Rocket pMissile = enemyRocket;
                Vector3 missileDir = pMissile.rb != null && pMissile.rb.linearVelocity.sqrMagnitude > 0.01f
                    ? pMissile.rb.linearVelocity.normalized
                    : pMissile.transform.forward;
                Vector3 threatDir = WorldSpaceCenter() - pMissile.transform.position;
                float threatDist = threatDir.magnitude;
                threatDir /= Mathf.Max(threatDist, 0.0001f);

                if (Vector3.Dot(threatDir, missileDir) > 0.95f && threatDist < 1024f * HU)
                {
                    if (UnityEngine.Random.Range(0, 2) == 0)
                        pMissile.ShotDown();
                }
            }
            else
            {
                m_iBurstSize--;

                bool targettingPlayer = IsPlayerTransform(currentTarget);
                float damage = targettingPlayer
                    ? (m_iBurstHits >= GUNSHIP_MAX_HITS_PER_BURST ? 1f : sk_npc_dmg_gunship_to_plr.GetFloat())
                    : sk_npc_dmg_gunship.GetFloat();

                Transform enemyRoot = currentTarget ? currentTarget.root : null;
                FireShot(vecMuzzle, vecToEnemy, damage, enemyRoot);
            }
        }

        private void FireShot(Vector3 origin, Vector3 dir, float damage, Transform countHitsOn)
        {
            if (!ShootLibrary.Instance) return;

            BulletType type = isPlasmaGunship ? BulletType.PlasmaGunshipFlechette : BulletType.AR2;
            Vector3 end = Physics.Raycast(origin, dir, out RaycastHit hit, attackRange, groundLayer) ? hit.point : origin + dir * attackRange;

            if (hl2fx != null)
            {
                hl2fx.GunshipMuzzleFlash(gunMounts[0], dir);
                GPhys.PhysNetwork.NpcParticleRelay.Publish(this, GPhys.PhysNetwork.NpcParticleRelay.GunshipMuzzleKind, gunMounts[0], dir);
            }
            else if (muzzleFlashParticleSystem != null)
            {
                muzzleFlashParticleSystem.transform.rotation = Quaternion.LookRotation(dir);
                GPhys.PhysNetwork.NpcParticleRelay.Play(this, muzzleFlashParticleSystem, orient: true);
            }

            ShootLibrary.Instance.FireShot(type, origin, origin + dir * attackRange, gunMounts[0],
                (t, f, p) =>
                {
                    if (countHitsOn != null && t != null && t.root == countHitsOn)
                        m_iBurstHits++;
                },
                ShootLibrary.Instance.ShotDamageMultiplier(type, damage),
                new List<Transform> { transform });
            currentInaccurateShootPoint = end;
        }

        private void StartCannonBurst(int iBurstSize)
        {
            m_iBurstSize = iBurstSize;
            m_iBurstHits = 0;
            m_flTimeNextAttack = Time.time;

            ToggleWeaponShootLoop(true);
            m_bIsFiring = true;

            if (HasEnemy)
            {
                Vector3 enemyPos = PredictedPosition(currentTarget, 2.0f);

                Vector3 offsetDir = WorldSpaceCenter() - enemyPos;
                float yaw = Yaw2D(offsetDir);
                int angleOffset = UnityEngine.Random.Range(15, 31);
                if (UnityEngine.Random.Range(0, 2) == 1)
                    angleOffset *= -1;
                offsetDir = YawToDir(yaw + angleOffset);

                float enemyDist = GroundDistToPosition(EnemyAbsOrigin());
                float stitchOffset = enemyDist < (sk_gunship_burst_dist.GetFloat() + GUNSHIP_STITCH_MIN) * HU
                    ? GUNSHIP_STITCH_MIN * HU
                    : sk_gunship_burst_dist.GetFloat() * HU;

                m_vecAttackPosition = enemyPos + offsetDir * stitchOffset;
                m_vecAttackPosition.y = enemyPos.y;

                m_vecAttackVelocity = -offsetDir * (BASE_STITCH_VELOCITY * HU);
            }
        }

        private void StopCannonBurst()
        {
            m_iBurstHits = 0;
            m_bIsFiring = false;
            m_bPreFire = false;

            float flPerc = maxHealth > 0f ? currentHealth / maxHealth : 1f;
            float flDelay = Mathf.Clamp(flPerc * GUNSHIP_BURST_DELAY, 0.5f, GUNSHIP_BURST_DELAY);

            flPerc = 1.0f - (m_iBurstSize / Mathf.Max(1f, sk_gunship_burst_size.GetFloat()));
            flDelay *= flPerc;

            m_flTimeNextAttack = Time.time + flDelay;
            m_iBurstSize = 0;

            if (isToggledWeaponLoop)
            {
                ToggleWeaponShootLoop(false);
                PlayWeaponSound(machineGunSounds != null && machineGunSounds.Length > 1 ? machineGunSounds[1] : null);
            }
        }

        private void UpdateEnemyTarget()
        {
            Vector3 enemyPos;
            bool bTargettingPlayer;
            if (HasEnemy)
            {
                enemyPos = EnemyEyePosition();
                bTargettingPlayer = IsPlayerTransform(currentTarget);
            }
            else
            {
                enemyPos = m_vecAttackPosition;
                bTargettingPlayer = false;
            }

            Vector3 targetDir = enemyPos - m_vecAttackPosition;
            float lastSpeed = m_vecAttackVelocity.magnitude;
            Vector3 lastDir = lastSpeed > 0f ? m_vecAttackVelocity / lastSpeed : Vector3.zero;

            float chaseYaw = Yaw2D(targetDir);
            float lastChaseYaw = Yaw2D(lastDir);

            if (g_debug_gunship.GetInt() == GUNSHIP_DEBUG_STITCHING)
                VisualDebug.Instance.DrawSphere(m_vecAttackPosition, 2f * HU, Color.blue);

            float yawDiff = Mathf.DeltaAngle(chaseYaw, lastChaseYaw);
            float maxYaw = bTargettingPlayer ? 6f : 30f;
            yawDiff = Mathf.Clamp(yawDiff, -maxYaw, maxYaw);

            bool bMaxHits = m_iBurstHits >= GUNSHIP_MAX_HITS_PER_BURST || (HasEnemy && !IsEnemyAlive());
            if (bMaxHits)
            {
                chaseYaw = lastChaseYaw;
                lastSpeed = BASE_STITCH_VELOCITY * HU;
            }
            else
            {
                chaseYaw = lastChaseYaw - yawDiff;
            }

            if (bMaxHits || (m_vecAttackPosition - enemyPos).sqrMagnitude > (64f * HU) * (64f * HU))
            {
                m_vecAttackVelocity = YawToDir(chaseYaw) * lastSpeed;
                m_vecAttackPosition += m_vecAttackVelocity * 0.1f;
                m_vecAttackPosition.y = enemyPos.y;
            }
            else
            {
                m_vecAttackPosition = enemyPos;
            }
        }

        private Vector3 GetEnemyTarget()
        {
            if (!HasEnemy) return m_vecAttackPosition;
            if (IsTargettingMissile()) return currentTarget.position;
            return m_vecAttackPosition;
        }

        private static float Yaw2D(Vector3 v) => (v.x == 0f && v.z == 0f) ? 0f : Mathf.Atan2(v.z, v.x) * Mathf.Rad2Deg;
        private static Vector3 YawToDir(float yaw) => new Vector3(Mathf.Cos(yaw * Mathf.Deg2Rad), 0f, Mathf.Sin(yaw * Mathf.Deg2Rad));

        private Vector3 MuzzlePosition() => gunMounts != null && gunMounts.Length > 0 && gunMounts[0] ? gunMounts[0].position : transform.position;

        private Vector3 AimDirection() => transform.rotation * Quaternion.Euler(-m_flHeadPitch, -m_flHeadYaw, 0f) * Vector3.forward;

        private void MoveHead()
        {
            float flYaw = m_flHeadYaw;
            float flPitch = m_flHeadPitch;
            bool lookedAtEnemy = false;

            if (HasEnemy)
            {
                Vector3 vGunPosition = MuzzlePosition();
                Vector3 vTargetPos = GetEnemyTarget();
                Vector3 vecToEnemy = (vTargetPos - vGunPosition).normalized;

                if (Vector3.Dot(transform.forward, vecToEnemy) > 0.3f)
                {
                    Vector3 local = Quaternion.Inverse(transform.rotation) * (vTargetPos - vGunPosition);
                    float flDesiredYaw = -Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    float flDesiredPitch = Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;

                    float flDiff = Mathf.DeltaAngle(flYaw, flDesiredYaw) * 0.90f;
                    flYaw = UTIL_Approach(flYaw + flDiff, flYaw, 5.0f);
                    flDiff = Mathf.DeltaAngle(flPitch, flDesiredPitch) * 0.90f;
                    flPitch = UTIL_Approach(flPitch + flDiff, flPitch, 5.0f);
                    lookedAtEnemy = true;
                }
            }

            if (!lookedAtEnemy)
            {
                flYaw = UTIL_Approach(-m_localAngularVelocity.y, flYaw, 2.0f * 10f * m_flDeltaT);
                flPitch = UTIL_Approach(-m_localAngularVelocity.x, flPitch, 2.0f * 10f * m_flDeltaT);
            }

            m_flHeadYaw = Mathf.Clamp(flYaw, GUNSHIP_HEAD_MAX_RIGHT, GUNSHIP_HEAD_MAX_LEFT);
            m_flHeadPitch = Mathf.Clamp(flPitch, -GUNSHIP_HEAD_MAX_DOWN, -GUNSHIP_HEAD_MAX_UP);
        }

        private Vector3 GetGroundAttackHitPosition()
        {
            Vector3 vecShootPos = bellyCannon ? bellyCannon.position : transform.position;
            Vector3 endpos = Physics.Raycast(vecShootPos, Vector3.down, out RaycastHit tr, 4096f, groundLayer)
                ? tr.point
                : vecShootPos + Vector3.down * 4096f;

            if (m_hGroundAttackTarget != null)
                return new Vector3(endpos.x, m_hGroundAttackTarget.position.y, endpos.z);
            return endpos;
        }

        private bool CheckGroundAttack()
        {
            if (!m_bCanGroundAttack || m_bIsGroundAttacking || !HasEnemy)
                return false;

            if (m_flNextGroundAttack > Time.time)
                return false;

            Vector3 predPos = PredictedPosition(currentTarget, 1.0f);
            Vector3 predDest = transform.position + rb.linearVelocity * 1.0f;
            Vector3 predGap = predDest - predPos;
            predGap.y = 0f;

            if (predGap.magnitude > MIN_GROUND_ATTACK_DIST * HU)
                return false;

            if (IsTargettingMissile())
                return false;

            if (Mathf.Abs(GetGroundAttackHitPosition().y - EnemyWorldSpaceCenter().y) > MIN_GROUND_ATTACK_HEIGHT_DIFF * HU)
                return false;

            return true;
        }

        private void StartGroundAttack(bool super = false)
        {
            m_bIsGroundAttacking = true;
            m_bGroundAttackSuper = super;
            m_flGroundAttackTime = Time.time + (super ? 6f : GUNSHIP_GROUND_ATTACK_CHARGE);

            if (!super)
            {
                if (hl2fx != null)
                    (cannonFX ??= hl2fx.CreateGunshipCannon()).Start(bellyCannon, GetGroundAttackHitPosition());
                else if (bellyCannonEffect != null)
                    bellyCannonEffect.Play();
                PlaySound(new[] { chargeUp_belly });
            }
            else
            {
                Transform bone = findBone("supercharge");
                bone?.GetComponent<ParticleSystem>()?.Play();
                PlaySound("plasma_gunship_supercharge");
            }
            currentState = super ? State.BellyCannonAttack2 : State.BellyCannonAttack;
        }

        private void ManageWarningBeam()
        {
            if (Time.time < m_flNextWarningBeamDamage) return;
            m_flNextWarningBeamDamage = Time.time + HELICOPTER_THINK_INTERVAL;

            Vector3 vecSrc = bellyCannon ? bellyCannon.position : transform.position;
            Vector3 dir = m_vecHitPos - vecSrc;
            float len = dir.magnitude;
            if (len < 0.01f) return;
            dir /= len;

            var hits = Physics.RaycastAll(vecSrc, dir, len);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            int iPunch = 0;
            var damaged = new HashSet<Transform>();
            foreach (var hit in hits)
            {
                if (hit.transform.root == transform.root || (m_hGroundAttackTarget && hit.transform.root == m_hGroundAttackTarget.root))
                    continue;
                if (++iPunch > BELLY_BLAST_MAX_PUNCH)
                    break;
                if (!damaged.Add(hit.transform.root)) continue;

                var npc = hit.transform.GetComponentInParent<GNPC>();
                if (npc != null && npc != this) npc.TakeDamage(1f, GTHealth.DamageType.EnergyBeam, hit.point, hit.normal);
                else if (IsPlayerTransform(hit.transform)) GTHealth.Instance?.Damage(1f, GTHealth.DamageType.EnergyBeam, "GunShip");
            }

            if (hl2fx == null) return;

            float flTimeLeft = m_flGroundAttackTime - Time.time;
            var exits = Physics.RaycastAll(m_vecHitPos, -dir, len, groundLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(exits, (a, b) => b.distance.CompareTo(a.distance));
            int iExit = 0;
            foreach (var exit in exits)
            {
                if (exit.distance < 0.01f || exit.transform.root == transform.root || (m_hGroundAttackTarget && exit.transform.root == m_hGroundAttackTarget.root))
                    continue;
                if (++iExit > BELLY_BLAST_MAX_PUNCH)
                    break;
                if (flTimeLeft <= 2.0f)
                    hl2fx.EnergySplash(exit.point + dir * (8f * HU), exit.normal);
                hl2fx.Sparks(exit.point, (int)(3.0f - flTimeLeft), (int)(3.5f - flTimeLeft), exit.normal);
            }
        }

        private void StopGroundAttack(bool bDoAttack)
        {
            if (!m_bIsGroundAttacking)
                return;

            m_bIsGroundAttacking = false;
            m_flNextGroundAttack = Time.time + 4.0f;
            m_flTimeNextAttack = Time.time + 2.0f;

            cannonFX?.BigShot();

            if (bDoAttack)
            {
                if (!m_bGroundAttackSuper)
                    PlaySound(new[] { attack_belly });

                rb.linearVelocity += Vector3.up * (200.0f * HU);
                DoGroundAttackExplosion();
            }

            m_hGroundAttackTarget = null;
            m_bGroundAttackSuper = false;
        }

        private void DoGroundAttackExplosion()
        {
            Vector3 vecAttachmentOrigin = bellyCannon ? bellyCannon.position : transform.position;
            Vector3 vecSrc = m_hGroundAttackTarget != null ? m_hGroundAttackTarget.position : vecAttachmentOrigin;

            if (!Physics.Raycast(vecSrc, Vector3.down, out RaycastHit tr, 4096f, groundLayer))
                return;

            if (m_bGroundAttackSuper)
            {
                ExplosionLibrary.Instance.Explode("PlasmaBelly_Supersplode", tr.point);
                return;
            }

            var data = ExplosionLibrary.Instance.GetExplosionData(isPlasmaGunship ? "PlasmaBelly_Explode" : "GunshipBelly_Explode");
            if (data != null)
            {
                var visual = data.WithDamage(0f);
                visual.doWeDamageAtAllOrAreWeVisible = false;
                if (hl2fx != null)
                {
                    visual.ParticlePrefab = null;
                    visual.HL2Effect = ExplosionLibrary.HL2Visual.None;
                }
                ExplosionLibrary.Instance.Explode(visual, tr.point);
            }

            if (hl2fx != null)
                hl2fx.AR2Explosion(tr.point, tr.normal, GUNSHIP_BELLY_BLAST_RADIUS);

            float flZLength = vecAttachmentOrigin.y - tr.point.y;
            DoBellyBlastDamage(tr, new Vector3(16f * HU, 0f, 16f * HU), new Vector3(16f * HU, flZLength, 16f * HU));
            DoBellyBlastDamage(tr, new Vector3(GUNSHIP_BELLY_BLAST_RADIUS * HU, 0f, GUNSHIP_BELLY_BLAST_RADIUS * HU),
                new Vector3(GUNSHIP_BELLY_BLAST_RADIUS * HU, 96f * HU, GUNSHIP_BELLY_BLAST_RADIUS * HU));
        }

        public void OnBellyCannonHit(RaycastHit hit)
        {
            m_bGroundAttackSuper = false;
            DoBellyBlastDamage(hit, new Vector3(GUNSHIP_BELLY_BLAST_RADIUS * HU, 0f, GUNSHIP_BELLY_BLAST_RADIUS * HU),
                new Vector3(GUNSHIP_BELLY_BLAST_RADIUS * HU, 96f * HU, GUNSHIP_BELLY_BLAST_RADIUS * HU));
        }

        private void DoBellyBlastDamage(RaycastHit tr, Vector3 vMinsAbs, Vector3 vMaxs)
        {
            Vector3 center = tr.point + Vector3.up * (vMaxs.y * 0.5f);
            Vector3 half = new Vector3(vMaxs.x, Mathf.Max(vMaxs.y * 0.5f, 0.01f), vMaxs.z);

            if (g_debug_gunship.GetInt() == GUNSHIP_DEBUG_BELLYBLAST)
                VisualDebug.Instance.DrawSphere(center, half.x, Color.yellow);

            var done = new HashSet<Transform>();
            foreach (var col in Physics.OverlapBox(center, half))
            {
                Transform root = col.transform.root;
                if (root == transform.root || !done.Add(root)) continue;

                if (IsPlayerTransform(col.transform))
                {
                    float damageDist = (col.transform.position - tr.point).magnitude;
                    float damage = Mathf.Lerp(200f, 0f, Mathf.Clamp01(damageDist / (300f * HU)));
                    if (damage > 0f) GTHealth.Instance?.Damage(damage, GTHealth.DamageType.EnergyBeam, "GunShip");
                    BellyBlastFloorEffect(col.transform);
                    continue;
                }

                var npc = col.GetComponentInParent<GNPC>();
                if (npc != null && npc != this && !npc.IsDead)
                {
                    npc.TakeDamage(150f, GTHealth.DamageType.EnergyBeam, tr.point, tr.normal, "GunShip");
                    BellyBlastFloorEffect(npc.transform);
                    continue;
                }

                var body = col.attachedRigidbody;
                if (body != null && !body.isKinematic)
                {
                    Vector3 vTargetDir = (body.worldCenterOfMass - tr.point).normalized;
                    body.AddForce(vTargetDir * (25000f * HU), ForceMode.Impulse);
                }
            }
        }

        private void BellyBlastFloorEffect(Transform entity)
        {
            if (hl2fx == null || entity == null) return;
            Vector3 origin = entity.position;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit ground, 256f * HU, groundLayer, QueryTriggerInteraction.Ignore))
                hl2fx.AR2Explosion(ground.point, ground.normal, GUNSHIP_BELLY_BLAST_RADIUS * 0.5f);
            else
                hl2fx.AR2Explosion(origin + Vector3.down * (256f * HU), Vector3.zero, GUNSHIP_BELLY_BLAST_RADIUS * 0.5f);
        }

        public IEnumerator BellyCannonAttackRoutine(Vector3 targetPosition, bool isSupersplode = false)
        {
            if (m_bIsGroundAttacking || isDead) yield break;
            StartGroundAttack(isSupersplode);
            while (m_bIsGroundAttacking && !isDead)
            {
                m_vecHitPos = GetGroundAttackHitPosition();
                if (cannonFX != null) cannonFX.Target = m_vecHitPos;
                if (m_flGroundAttackTime < Time.time)
                    StopGroundAttack(true);
                yield return null;
            }
        }

        private IEnumerator BellyCannonAttackRoutine()
        {
            yield return BellyCannonAttackRoutine(currentTarget != null ? currentTarget.position : transform.position);
        }

        private void Update()
        {
            if (rotorWashFan != null)
                rotorWashFan.SetBasePosition((m_hRagdoll ? m_hRagdoll.transform.position : transform.position) + Vector3.down * 1.5f);

            if (HoldsNetworkedFlight(rb))
            {
                UpdateHeadAnimation();
                return;
            }

            if (isDead)
            {
                if (m_lifeState == LifeState.Dead) return;
                DyingUpdate();
                Flight();
                UpdateStabilization();
                UpdateHeadAnimation();
                return;
            }

            if (gunneryPossession != null && !gunneryPossession.CanContinuePrimaryAttack)
                StopPossessionBurst();
            if (isBeingMindControlled) return;
            UpdateSequences();

            if (mindControl)
            {
                HandleMindControlMovement();
                if (mindControlCamera != null && fallbackTarget != null)
                {
                    fallbackTarget.position = transform.position + transform.forward * 8f;
                    if (!mindControlAttacking) SetEnemy(fallbackTarget);
                }
            }

            if (!disableThinking)
            {
                Flight();
            }
            else
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            UpdateStabilization();
            UpdateHeadAnimation();
        }

        private void Flight()
        {
            if (rb == null) return;

            m_flFlightTickAccum += Time.deltaTime;
            int guard = 0;
            while (m_flFlightTickAccum >= HELICOPTER_THINK_INTERVAL && guard++ < 5)
            {
                m_flFlightTickAccum -= HELICOPTER_THINK_INTERVAL;
                FlightTick();
            }
        }

        private Vector3 ComputeActualTargetPosition(float flSpeed, float flTime, bool bApplyNoise)
        {
            if (bApplyNoise && m_flRandomOffsetTime <= Time.time)
            {
                m_vecRandomOffset = new Vector3(
                    UnityEngine.Random.Range(-25.0f, 25.0f),
                    UnityEngine.Random.Range(-25.0f, 25.0f),
                    UnityEngine.Random.Range(-25.0f, 25.0f));
                m_flRandomOffsetTime = Time.time + 1.0f;
            }

            Vector3 origin = transform.position / HU;
            Vector3 dest = m_vecDesiredPosition / HU - origin;
            float flDistToDesired = dest.magnitude;
            if (flDistToDesired > flSpeed * flTime)
                dest *= flSpeed * flTime / flDistToDesired;
            dest += origin;

            if (bApplyNoise)
                dest += m_vecRandomOffset;

            return dest;
        }

        private bool ClosestPointToCurrentPath(out Vector3 point)
        {
            if (OnMapTrack)
            {
                point = MapPath.ClosestPoint(transform.position);
                return true;
            }
            point = Vector3.zero;
            if (pathTrack == null || pathTrack.m_pprevious == null) return false;
            Vector3 a = pathTrack.m_pprevious.transform.position, b = pathTrack.transform.position;
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(transform.position - a, ab) / ab.sqrMagnitude) : 0f;
            point = a + ab * t;
            return true;
        }

        private void FlightTick()
        {
            EnsureAnglesInitialized();

            lastVel = rb.linearVelocity;

            bool dying = m_lifeState != LifeState.Alive;
            bool hasCrashTarget = m_hCrashTarget != null;

            float dt = 1.0f;
            float accelRate = GUNSHIP_ACCEL_RATE;
            float maxSpeed = GetMaxSpeed();
            if (dying && hasCrashTarget)
            {
                accelRate *= 2.0f;
                maxSpeed *= 4.0f;
            }

            Vector3 origin = transform.position / HU;
            Vector3 vel = rb.linearVelocity / HU;

            float flCurrentSpeed = vel.magnitude;
            float flDist = Mathf.Min(flCurrentSpeed + accelRate, maxSpeed);

            Vector3 deltaPos;
            if (OnMapTrack)
                deltaPos = MapPath.FlightTarget(flDist * dt * HU) / HU;
            else if (dying || m_hGroundAttackTarget != null || useOverrideTargetPosition)
                deltaPos = m_vecDesiredPosition / HU;
            else
                deltaPos = ComputeActualTargetPosition(flDist, dt, MapPath?.Steering != true);
            deltaPos -= origin;

            Vector3 accel;
            accel.x = 2.0f * (deltaPos.x - vel.x * dt) / (dt * dt);
            accel.z = 2.0f * (deltaPos.z - vel.z * dt) / (dt * dt);
            accel.y = 2.0f * (deltaPos.y - vel.y * dt + 0.5f * GUNSHIP_GRAVITY * dt * dt) / (dt * dt);

            float flDistFromPath = 0.0f;
            Vector3 vecDelta = Vector3.zero;
            if (!dying && ClosestPointToCurrentPath(out Vector3 vecPoint))
            {
                vecDelta = vecPoint / HU - origin;
                flDistFromPath = vecDelta.magnitude;
                if (flDistFromPath > 0f) vecDelta /= flDistFromPath;
                if (flDistFromPath > GUNSHIP_OUTER_NAV_DIST)
                {
                    float flAmount = Mathf.Clamp01((flDistFromPath - GUNSHIP_OUTER_NAV_DIST) / 200.0f);
                    accel += vecDelta * (flAmount * 200.0f);
                }
            }

            if (!dying || !hasCrashTarget)
            {
                accel.y = Mathf.Clamp(accel.y, GUNSHIP_GRAVITY * 0.2f, GUNSHIP_GRAVITY * 2.0f);
            }

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            Vector3 goalUp = accel.normalized;

            float goalPitch = Mathf.Rad2Deg * Mathf.Asin(Mathf.Clamp(Vector3.Dot(forward, goalUp), -1f, 1f));
            float goalYaw = Mathf.Atan2(m_vecDesiredFaceDir.x, m_vecDesiredFaceDir.z) * Mathf.Rad2Deg;
            float goalRoll = -Mathf.Rad2Deg * Mathf.Asin(Mathf.Clamp(Vector3.Dot(right, goalUp), -1f, 1f));

            goalPitch = Mathf.Clamp(goalPitch, -45f, 60f);
            goalRoll = Mathf.Clamp(goalRoll, -45f, 45f);

            dt = 0.6f;
            Vector3 goalAngAccel;
            goalAngAccel.x = 2.0f * (Mathf.DeltaAngle(AngleNormalize(m_localAngles.x), goalPitch) - m_localAngularVelocity.x * dt) / (dt * dt);
            goalAngAccel.y = 2.0f * (Mathf.DeltaAngle(AngleNormalize(m_localAngles.y), goalYaw) - m_localAngularVelocity.y * dt) / (dt * dt);
            goalAngAccel.z = 2.0f * (Mathf.DeltaAngle(AngleNormalize(m_localAngles.z), goalRoll) - m_localAngularVelocity.z * dt) / (dt * dt);

            goalAngAccel.x = Mathf.Clamp(goalAngAccel.x, -300f, 300f);
            goalAngAccel.y = Mathf.Clamp(goalAngAccel.y, -120f, 120f);
            goalAngAccel.z = Mathf.Clamp(goalAngAccel.z, -300f, 300f);

            dt = 0.1f;
            Vector3 angAccelAccel = (goalAngAccel - m_vecAngAcceleration) / dt;
            angAccelAccel.x = Mathf.Clamp(angAccelAccel.x, -1000f, 1000f);
            angAccelAccel.y = Mathf.Clamp(angAccelAccel.y, -1000f, 1000f);
            angAccelAccel.z = Mathf.Clamp(angAccelAccel.z, -1000f, 1000f);

            m_vecAngAcceleration += angAccelAccel * 0.1f;

            ApplySidewaysDrag(right);
            ApplyGeneralDrag();

            Vector3 angVel = m_localAngularVelocity + m_vecAngAcceleration * 0.1f;
            angVel.y = Mathf.Clamp(angVel.y, -120f, 120f);
            m_localAngularVelocity = angVel;

            m_flForce = m_flForce * 0.8f + (accel.y + Mathf.Abs(accel.x) * 0.1f + Mathf.Abs(accel.z) * 0.1f) * 0.1f * 0.2f;

            Vector3 vecImpulse = m_flForce * up;

            if (!hasCrashTarget && dying)
            {
                vecImpulse.y = -10f;
            }
            else
            {
                vecImpulse.y -= 38.4f;
            }

            Vector3 vecVelDir = rb.linearVelocity.normalized;

            if (flDistFromPath > GUNSHIP_INNER_NAV_DIST)
            {
                float flDot = Vector3.Dot(vecImpulse, vecDelta);
                if (flDot < 0.0f)
                    vecImpulse += vecDelta * (-flDot * 0.1f);

                flDot = Vector3.Dot(vecVelDir, vecDelta);
                if (flDot < 0.0f)
                    vecImpulse += vecDelta * (-flDot * 0.1f);
            }

            LastVecImpulse = vecImpulse;

            Vector3 vecAccelDir = vecImpulse.normalized;
            vecAccelDir.y = 0f;
            vecVelDir.y = 0f;
            right.y = 0f;

            float speed = m_flForce * Vector3.Dot(vecVelDir, vecAccelDir);
            m_finAccelTarget = SimpleSplineRemapVal(speed, -60f, 60f, -1f, 1f);

            speed = m_flForce * Vector3.Dot(vecVelDir, right);
            m_finSwayTarget = SimpleSplineRemapVal(speed, -60f, 60f, -1f, 1f);

            if (g_debug_gunship.GetInt() == GUNSHIP_DEBUG_PATH)
            {
                VisualDebug.Instance.DrawLine(transform.position, m_vecDesiredPosition, Color.blue);
                VisualDebug.Instance.DrawLine(transform.position, transform.position + vecImpulse * HU, Color.red);
            }

            rb.linearVelocity += vecImpulse * HU;
        }

        private void ApplySidewaysDrag(Vector3 vecRight)
        {
            Vector3 v = rb.linearVelocity;
            if (m_lifeState == LifeState.Alive)
            {
                v.x *= 1.0f - Mathf.Abs(vecRight.x) * 0.04f;
                v.y *= 1.0f - Mathf.Abs(vecRight.y) * 0.04f;
                v.z *= 1.0f - Mathf.Abs(vecRight.z) * 0.04f;
            }
            else
            {
                v.x *= 1.0f - Mathf.Abs(vecRight.x) * 0.03f;
                v.z *= 1.0f - Mathf.Abs(vecRight.z) * 0.03f;
                v.y *= 1.0f - Mathf.Abs(vecRight.y) * 0.09f;
            }
            rb.linearVelocity = v;
        }

        private void ApplyGeneralDrag()
        {
            rb.linearVelocity *= m_bIsGroundAttacking ? 0.95f : 0.995f;
        }

        private void EnsureAnglesInitialized()
        {
            if (m_bAnglesInitialized) return;
            Vector3 e = transform.eulerAngles;
            m_localAngles = new Vector3(AngleNormalize(e.x), AngleNormalize(e.y), AngleNormalize(e.z));
            m_localAngularVelocity = Vector3.zero;
            m_vecAngAcceleration = Vector3.zero;
            m_bAnglesInitialized = true;
        }

        private void UpdateStabilization()
        {
            if (rb == null) return;
            EnsureAnglesInitialized();

            m_localAngles += m_localAngularVelocity * Time.deltaTime;
            m_localAngles.x = AngleNormalize(m_localAngles.x);
            m_localAngles.y = AngleNormalize(m_localAngles.y);
            m_localAngles.z = AngleNormalize(m_localAngles.z);

            UpdateFins();

            transform.rotation = Quaternion.Euler(m_localAngles.x, m_localAngles.y, m_localAngles.z);
            rb.angularVelocity = Vector3.zero;

            if (g_debug_gunship.GetInt() == 1)
            {
                VisualDebug.Instance.DrawLine(transform.position, transform.position + LastVecImpulse * HU, Color.red);
                VisualDebug.Instance.DrawLine(transform.position, transform.position + transform.forward * 5f, Color.blue);
            }
        }

        private void UpdateFins()
        {
            if (Animator == null) return;
            const float responseTime = 0.18f;
            float accel = Mathf.SmoothDamp(Animator.GetFloat(m_poseFin_Accel), m_finAccelTarget, ref finAccelVelocity, responseTime);
            float sway = Mathf.SmoothDamp(Animator.GetFloat(m_poseFin_Sway), m_finSwayTarget, ref finSwayVelocity, responseTime);
            Animator.SetFloat(m_poseFin_Accel, accel);
            Animator.SetFloat(m_poseFin_Sway, sway);
        }

        private float finAccelVelocity;
        private float finSwayVelocity;

        private void UpdateHeadAnimation()
        {
            if (Animator == null) return;

            float yaw = m_flHeadYaw, pitch = m_flHeadPitch;
            if (isBeingMindControlled && NpcPossession.Active != null && !isDead)
            {
                var possession = NpcPossession.Active;
                Vector3 look = gunneryPossession == possession && isToggledWeaponLoop
                    ? currentInaccurateShootPoint
                    : transform.position + possession.PrimaryAimDirection * 50f;
                Vector3 local = Quaternion.Inverse(transform.rotation) * (look - MuzzlePosition());
                yaw = Mathf.Clamp(-Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, GUNSHIP_HEAD_MAX_RIGHT, GUNSHIP_HEAD_MAX_LEFT);
                pitch = Mathf.Clamp(Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -GUNSHIP_HEAD_MAX_DOWN, -GUNSHIP_HEAD_MAX_UP);
                m_flHeadYaw = yaw;
                m_flHeadPitch = pitch;
            }
            else if (mindControl && mindControlCamera != null)
            {
                Vector3 local = Quaternion.Inverse(transform.rotation) * mindControlCamera.transform.forward;
                yaw = Mathf.Clamp(-Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, GUNSHIP_HEAD_MAX_RIGHT, GUNSHIP_HEAD_MAX_LEFT);
                pitch = Mathf.Clamp(Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -GUNSHIP_HEAD_MAX_DOWN, -GUNSHIP_HEAD_MAX_UP);
                m_flHeadYaw = yaw;
                m_flHeadPitch = pitch;
            }

            float yawNorm = yaw / GUNSHIP_HEAD_MAX_LEFT;
            float pitchNorm = pitch >= 0f ? pitch / -GUNSHIP_HEAD_MAX_UP : pitch / GUNSHIP_HEAD_MAX_DOWN;
            Animator.SetFloat("Horz", yawNorm, 0.05f, Time.deltaTime);
            Animator.SetFloat("Vert", pitchNorm, 0.05f, Time.deltaTime);

            float rawYawDelta = Mathf.DeltaAngle(lastRotation.eulerAngles.y, transform.rotation.eulerAngles.y);
            float normalizedDelta = rawYawDelta / 120f;
            float targetTailSway = Mathf.Sign(normalizedDelta) * Mathf.Sqrt(Mathf.Abs(normalizedDelta)) * 1.8f;
            currentTailSway = Mathf.Clamp(Mathf.Lerp(currentTailSway, targetTailSway, 1f - Mathf.Exp(-12f * Time.deltaTime)), -1f, 1f);
            lastRotation = transform.rotation;
            Animator.SetFloat("TailSway", yawNorm, 0.05f, Time.deltaTime);
        }

        public void NewNeckTracking() => UpdateHeadAnimation();

        public Vector3 GetAbsVelocity() => rb == null ? Vector3.zero : rb.linearVelocity;

        public float GetPoseParameter(string name) => Animator == null ? 0f : Animator.GetFloat(name);

        public bool SetPoseParameter(string name, float value)
        {
            if (Animator == null) return false;
            Animator.SetFloat(name, value);
            return true;
        }

        public override void FixedUpdate()
        {
            if (isDead || isBeingMindControlled || HoldsNetworkedFlight(rb)) return;

            base.FixedUpdate();

            transform.GetChild(0).localPosition = Vector3.zero;
            transform.GetChild(0).localRotation = Quaternion.identity;
            if (!isInitialized || rb == null) return;

            if (mindControl && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
                return;
            }

            if (g_debug_gunship.GetInt() == 1)
            {
                VisualDebug.Instance.DrawText($"State: {currentState}\nTarget: {(currentTarget != null ? currentTarget.name : "None")}\nBurst: {m_iBurstSize} hits {m_iBurstHits}\nVel: {rb.linearVelocity.magnitude:F2}\nHealth: {currentHealth}", transform.position + Vector3.up * 2f);
            }
        }

        private static float AngleNormalize(float angle)
        {
            angle %= 360f;
            if (angle > 180f) angle -= 360f;
            if (angle < -180f) angle += 360f;
            return angle;
        }

        private static float UTIL_Approach(float target, float value, float speed)
        {
            float delta = target - value;
            if (delta > speed) value += speed;
            else if (delta < -speed) value -= speed;
            else value = target;
            return value;
        }

        private static float SimpleSplineRemapVal(float val, float A, float B, float C, float D)
        {
            if (A == B) return val >= B ? D : C;
            float cVal = Mathf.Clamp01((val - A) / (B - A));
            float sq = cVal * cVal;
            return C + (D - C) * (3f * sq - 2f * sq * cVal);
        }

        public override bool DeflectProjectiles() => true;

        public override bool CanBleed => false;

        public override void TakeDamage(float damage)
        {
        }

        public override bool CanTakeDamageOfType(GTHealth.DamageType type) => type == GTHealth.DamageType.Blast;

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (!CanTakeDamageOfType(type)) return;
            if (!OnTakeDamage_Alive(ref damage, transform.position + UnityEngine.Random.onUnitSphere)) return;
            base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (!CanTakeDamageOfType(type))
            {
                if ((type == GTHealth.DamageType.Bullet || type == GTHealth.DamageType.Normal) && UnityEngine.Random.Range(0, 3) == 0)
                    SpawnRic(hitPoint, normalHit.sqrMagnitude > 0f ? Quaternion.LookRotation(normalHit) : Quaternion.identity);
                return;
            }
            if (!OnTakeDamage_Alive(ref damage, hitPoint)) return;
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        private bool OnTakeDamage_Alive(ref float damage, Vector3 damageOrigin)
        {
            if (isDead) return false;

            if (damage < GUNSHIP_MIN_DAMAGE_THRESHOLD)
                return false;

            PlaySound("gunship_pain");

            Vector3 damageDir = (transform.position - damageOrigin).normalized;

            if (!m_bIsGroundAttacking)
                rb.linearVelocity += damageDir * (200.0f * HU);

            if (m_bInvulnerable)
            {
                damage = 0f;
                return false;
            }

            int iHealthIncrements = Mathf.Max(1, sk_gunship_health_increments.GetInt());
            float increment = maxHealth / iHealthIncrements;
            damage = increment + 1;

            int healthIncrement = iHealthIncrements - (int)(currentHealth / increment);
            SmokeEffect(true, healthIncrement < 2 ? 8f : 0f);

            return true;
        }

        public void SmokeEffect(bool on, float length = 0f)
        {
            if (hl2fx != null)
            {
                if (!on)
                {
                    smokeTrail?.SetLifetime(0.1f);
                    smokeTrail = null;
                    return;
                }
                var trail = CreateSmokeTrail();
                if (length > 0f)
                    trail.SetLifetime(length);
                trail.follow = exhaustAttachment;
                return;
            }

            if (smokeEffect == null) return;
            StopNamedCoroutine("TimedSmokeEffect");
            if (on)
            {
                smokeEffect.Play();
                if (length > 0f)
                    StartNamedCoroutine("TimedSmokeEffect", TimedSmokeEffect(length));
            }
            else
            {
                smokeEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private HL2FXLibrary.SmokeTrail CreateSmokeTrail()
        {
            if (smokeTrail != null && !smokeTrail.Removed)
                return smokeTrail;

            smokeTrail = hl2fx.CreateSmokeTrail();
            smokeTrail.spawnRate = 48;
            smokeTrail.particleLifetime = 2.5f;
            smokeTrail.startColor = new Color(0.25f, 0.25f, 0.25f);
            smokeTrail.startSize = 24;
            smokeTrail.endSize = 128;
            smokeTrail.spawnRadius = 4;
            smokeTrail.minSpeed = 8;
            smokeTrail.maxSpeed = 64;
            smokeTrail.opacity = 0.2f;
            smokeTrail.SetLifetime(-1);
            return smokeTrail;
        }

        private void SmokeTrailDying(Transform follow)
        {
            var trail = CreateSmokeTrail();
            trail.SetLifetime(-1f);
            if (follow != null) trail.follow = follow;
            else if (trail.follow == null) trail.follow = exhaustAttachment;
            trail.startSize = 64f;
            trail.endSize = 128f;
            trail.opacity = 0.5f;
        }

        public IEnumerator TimedSmokeEffect(float duration)
        {
            smokeEffect.Play();
            yield return new WaitForSeconds(duration);
            smokeEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (mindControlCamera != null)
                DestroyMindControlCamera();

            StopCannonBurst();
            StopPossessionBurst();

            if (rotor != null) rotor.Stop();
            PlaySound("gunship_crashing1");

            if (engineEffect != null) engineEffect.Stop();
            if (searchLight != null) searchLight.enabled = false;

            if (!dontPlayMusic)
                MusicPlayer.StopMusic();

            BeginCrash();
        }

        private void BeginCrash()
        {
            m_lifeState = LifeState.Dying;
            StopGroundAttack(false);
            SetEnemy(null);

            if (hl2fx != null)
                SmokeTrailDying(null);
            else
                SmokeEffect(true);

            if (!FindNearestGunshipCrash())
            {
                BeginDestruct();
            }
        }

        internal System.Action SourceCrashed;

        private bool FindNearestGunshipCrash()
        {
            bool bFoundAnyCrashTargets = false;
            float flNearest = float.MaxValue;
            Transform pNearest = null;
            Vector3 center = WorldSpaceCenter();
            var authored = SourceMapCanTarget != null ?
                Maps.Source.SourceEntityIO.GunshipCrashTarget(center, groundLayer, out bFoundAnyCrashTargets) : null;
            if (authored != null)
            {
                pNearest = authored.Actor.Object.transform;
                flNearest = (pNearest.position - center).sqrMagnitude;
            }

            foreach (var hint in Hint.activeHints)
            {
                if (hint == null || !hint.isActiveAndEnabled || hint.hintType != Hint.Hint_e.HINT_GUNSHIP_DEATH)
                    continue;

                bFoundAnyCrashTargets = true;

                float flDist = (hint.transform.position - center).sqrMagnitude;
                if (flDist < flNearest && !Physics.Linecast(center, hint.transform.position, groundLayer))
                {
                    pNearest = hint.transform;
                    authored = null;
                    flNearest = flDist;
                }
            }

            if (pNearest == null)
            {
                if (m_hCrashTarget == null && bFoundAnyCrashTargets)
                {
                    m_flNextGunshipCrashFind = Time.time + 0.5f;
                    m_flEndDestructTime = Time.time + GUNSHIP_DESTRUCT_DELAY;
                    return true;
                }
                return false;
            }

            m_hCrashTarget = pNearest;
            mapCrash = authored;
            m_flNextGunshipCrashFind = Time.time + 0.5f;
            m_flEndDestructTime = 0;
            bestDeathPos = pNearest.transform.position;
            isUsingDeathTarget = true;

            if (g_debug_gunship.GetInt() != 0)
                VisualDebug.Instance.DrawLine(transform.position, bestDeathPos, Color.green);

            return true;
        }

        public void TryFindDeathPosition(float radius, out Vector3 pos)
        {
            var hint = Hint.activeHints
                .Where(h => h != null && h.hintType == Hint.Hint_e.HINT_GUNSHIP_DEATH && Vector3.Distance(h.transform.position, transform.position) <= radius)
                .OrderBy(h => Vector3.Distance(h.transform.position, transform.position))
                .FirstOrDefault();
            isUsingDeathTarget = hint != null;
            pos = hint != null ? hint.transform.position : Vector3.zero;
        }

        private void DyingUpdate()
        {
            m_flDyingThinkAccum += Time.deltaTime;
            int guard = 0;
            while (m_flDyingThinkAccum >= HELICOPTER_THINK_INTERVAL && guard++ < 5 && m_lifeState == LifeState.Dying)
            {
                m_flDyingThinkAccum -= HELICOPTER_THINK_INTERVAL;
                DyingThink();
            }
        }

        private void DyingThink()
        {
            m_flDeltaT = HELICOPTER_THINK_INTERVAL;

            if (m_flEndDestructTime != 0 && Time.time > m_flEndDestructTime)
            {
                SelfDestruct();
                return;
            }

            float flTimeLeft = m_flEndDestructTime - Time.time;
            bool bCreateExplosion = flTimeLeft > 1.5f ? UnityEngine.Random.Range(0, 4) == 0 : UnityEngine.Random.Range(0, 3) == 0;

            if (bCreateExplosion)
            {
                Bounds bounds = m_hRagdoll ? RendererBounds(m_hRagdoll) : RendererBounds(gameObject);
                Vector3 explodePoint = bounds.min + Vector3.Scale(bounds.size, new Vector3(
                    UnityEngine.Random.Range(0.25f, 0.75f), UnityEngine.Random.Range(0.25f, 0.75f), UnityEngine.Random.Range(0.25f, 0.75f)));

                if (!m_hRagdoll && m_hCrashTarget == null)
                    rb.linearVelocity += (transform.position - explodePoint).normalized * (128f * HU);

                GunshipExplosion("VisualGunship", explodePoint);
            }

            if (m_flNextGunshipCrashFind != 0 && !m_hRagdoll)
            {
                if (m_flNextGunshipCrashFind < Time.time)
                    FindNearestGunshipCrash();

                if (m_hCrashTarget != null)
                {
                    UpdateDesiredPosition();

                    if ((m_vecDesiredPosition - transform.position).sqrMagnitude < (GUNSHIP_CRASH_ARRIVE_DIST * HU) * (GUNSHIP_CRASH_ARRIVE_DIST * HU))
                    {
                        BeginDestruct();
                        SourceCrashed?.Invoke();
                        mapCrash?.Crashed();
                        return;
                    }
                }
            }

            UpdateFacingDirection();
            MoveHead();
        }

        private static Bounds RendererBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one * 4f);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private void BeginDestruct()
        {
            m_flEndDestructTime = Time.time + GUNSHIP_DESTRUCT_DELAY;

            if (m_hCrashTarget == null)
                return;

            Transform ragdoll = findBone("ragdoll");
            if (ragdoll == null)
            {
                SelfDestruct();
                return;
            }

            ragdoll.gameObject.SetActive(true);
            ragdoll.AddComponent<Ragdoll>();
            var ragAnim = ragdoll.gameObject.GetComponent<Animator>();
            if (ragAnim != null && Animator != null)
            {
                foreach (var p in new[] { "Horz", "Vert", "TailSway", m_poseFin_Accel, m_poseFin_Sway })
                    ragAnim.SetFloat(p, Animator.GetFloat(p));
            }
            Vector3 inherit = lastVel;
            this.DelayedActionFrames(5, () =>
            {
                if (ragdoll == null) return;
                if (ragAnim != null) ragAnim.enabled = false;
                ragdoll.SetParent(null);
                foreach (var body in ragdoll.GetComponentsInChildren<Rigidbody>())
                {
                    body.isKinematic = false;
                    body.AddForce(inherit, ForceMode.VelocityChange);
                    body.includeLayers = groundLayer;
                }
            });
            Plugin.Instance.createdObjects.Add(ragdoll.gameObject);
            m_hRagdoll = ragdoll.gameObject;

            if (hl2fx != null)
            {
                SmokeTrailDying(ragdoll);
            }
            else if (smokeEffect != null)
            {
                smokeEffect.transform.SetParent(ragdoll, true);
                SmokeEffect(true);
            }

            HideSelf();
        }

        private void GunshipExplosion(string libraryName, Vector3 position, bool hl2Visual = true)
        {
            if (hl2fx == null)
            {
                ExplosionLibrary.Instance.Explode(libraryName, position);
                return;
            }

            var data = ExplosionLibrary.Instance.GetExplosionData(libraryName);
            if (data != null)
            {
                var sound = data.WithDamage(data.DamageAmount);
                sound.ParticlePrefab = null;
                sound.HL2Effect = ExplosionLibrary.HL2Visual.None;
                ExplosionLibrary.Instance.Explode(sound, position);
            }
            if (hl2Visual)
                hl2fx.Explosion(position, 10f);
        }

        private void HideSelf()
        {
            foreach (var col in GetComponents<Collider>())
                col.enabled = false;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
                if (m_hRagdoll == null || !r.transform.IsChildOf(m_hRagdoll.transform)) r.enabled = false;
            rb.isKinematic = true;
        }

        private void SelfDestruct()
        {
            m_lifeState = LifeState.Dead;

            StopLoopingSounds();
            StopCannonBurst();

            Vector3 v = rb.linearVelocity;
            v.y = 0f;
            if (!rb.isKinematic) rb.linearVelocity = v;

            Vector3 vecOrigin = m_hRagdoll ? RendererBounds(m_hRagdoll).center : transform.position;

            GunshipExplosion("VisualGunshipDeath", vecOrigin, false);

            for (int i = 0; i < 6; i++)
            {
                Vector3 vecDelta = new Vector3(UnityEngine.Random.Range(-200f, 200f), UnityEngine.Random.Range(-200f, 200f), UnityEngine.Random.Range(-200f, 200f));
                GunshipExplosion("VisualGunship", vecOrigin + vecDelta * HU);
            }

            if (hl2fx != null)
            {
                hl2fx.AR2DustCloud(vecOrigin);
                cannonFX?.Shutdown();

                smokeTrail?.SetLifetime(m_hRagdoll ? 3.0f : 0.1f);
                smokeTrail = null;
            }
            else if (smokeEffect != null)
            {
                var smoke = smokeEffect;
                smoke.transform.SetParent(m_hRagdoll ? m_hRagdoll.transform : null, true);
                if (m_hRagdoll) this.DelayedAction(3f, () => { if (smoke) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting); });
                else smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (m_hCrashTarget == null)
            {
                Transform gibs = findBone("gibs");
                if (gibs != null)
                {
                    gibs.gameObject.SetActive(true);
                    gibs.SetParent(null);
                    foreach (var body in gibs.GetComponentsInChildren<Rigidbody>())
                    {
                        body.isKinematic = false;
                        body.linearVelocity = lastVel + UnityEngine.Random.insideUnitSphere * (800f * HU);
                        body.AddExplosionForce(20000f, vecOrigin, 15f);
                        body.includeLayers = groundLayer;
                    }
                    foreach (var col in gibs.GetComponentsInChildren<Collider>())
                        col.includeLayers = groundLayer;
                    Plugin.Instance.createdObjects.Add(gibs.gameObject);
                }
            }

            if (RotorWash != null) Destroy(RotorWash);
            HideSelf();
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState() => currentState.ToString();

        public override void HandleForceChangeState(string newState)
        {
            if (!Enum.TryParse(newState, out State parsedState)) return;
            switch (parsedState)
            {
                case State.BellyCannonAttack: StartGroundAttack(false); break;
                case State.BellyCannonAttack2: StartGroundAttack(true); break;
                case State.Dead: ForceKill(); break;
                case State.Patrol: SetEnemy(null); StopCannonBurst(); break;
            }
        }

        public void AddSequence(GunShipSequence sequence) => sequences.Add(sequence);

        private void UpdateSequences()
        {
            if (activeSequence != null)
            {
                activeSequence.OnUpdate();
                return;
            }
            foreach (var seq in sequences)
            {
                if (seq.ShouldTrigger())
                {
                    activeSequence = seq;
                    seq.OnStart();
                    break;
                }
            }
        }

        protected override void OnDestroy()
        {
            if (fallbackTarget != null)
                Destroy(fallbackTarget.gameObject);
            if (RotorWash != null)
                Destroy(RotorWash);
            var deathAndPain = findBone("deathAndPain");
            if (deathAndPain != null) Destroy(deathAndPain.gameObject);
            base.OnDestroy();
        }

        protected internal override float PossessedCameraDistance => 15f;

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!rb || !isInitialized || isDead) return false;
            m_vecDesiredPosition = rb.position + input * (sprint ? 20f : 11f);
            m_vecDesiredFaceDir = forward;
            Flight();
            UpdateStabilization();
            UpdateHeadAnimation();
            return true;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !ShootLibrary.Instance || gunMounts == null || gunMounts.Length == 0 || !gunMounts[0])
                return false;

            var possession = NpcPossession.Active;
            if (!possession || gunneryPossession == possession || Time.time < m_flTimeNextAttack) return false;
            StopPossessionBurst();
            gunneryPossession = possession;
            StartNamedCoroutine("MachineGunBurst", PossessionBurst(possession));
            return true;
        }

        private IEnumerator PossessionBurst(NpcPossession possession)
        {
            PlayWeaponSound(machineGunSounds != null && machineGunSounds.Length > 0 ? machineGunSounds[0] : null);
            yield return new WaitForSeconds(0.5f);

            if (possession.CanContinuePrimaryAttack && !isDead)
                ToggleWeaponShootLoop(true);

            int rounds = sk_gunship_burst_size.GetInt();
            int fired = 0;
            while (fired < rounds && possession.CanContinuePrimaryAttack && !isDead)
            {
                Vector3 muzzle = MuzzlePosition();
                Vector3 target = possession.AimPoint(possession.PrimaryAimDirection, attackRange);
                FireShot(muzzle, (target - muzzle).normalized, sk_npc_dmg_gunship.GetFloat(), null);
                fired++;
                yield return new WaitForSeconds(HELICOPTER_THINK_INTERVAL);
            }

            if (isToggledWeaponLoop)
            {
                ToggleWeaponShootLoop(false);
                PlayWeaponSound(machineGunSounds != null && machineGunSounds.Length > 1 ? machineGunSounds[1] : null);
            }

            m_flTimeNextAttack = Time.time + GUNSHIP_BURST_DELAY * (fired / (float)Mathf.Max(1, rounds));
            gunneryPossession = null;
        }

        private void StopPossessionBurst()
        {
            if (gunneryPossession == null) return;
            StopNamedCoroutine("MachineGunBurst");
            ToggleWeaponShootLoop(false);
            gunneryPossession = null;
        }

        public override void HandleMindControlCameraInput()
        {
            if (!mindControl || mindControlCamera == null)
                return;

            var mouse = Mouse.current;
            if (mouse == null)
                return;

            Vector2 mouseDelta = mouse.delta.ReadValue();
            cameraYaw += mouseDelta.x * mouseSensitivity * Time.deltaTime * 10f;
            cameraPitch -= mouseDelta.y * mouseSensitivity * Time.deltaTime * 10f;
            cameraPitch = Mathf.Clamp(cameraPitch, -75f, 85f);

            CalculateTargetCameraPosition();

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 2f, 15f, 50f);
        }

        private void HandleMindControlInput()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            if (keyboard == null) return;

            Vector3 movementInput = Vector3.zero;
            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;
            if (keyboard.spaceKey.isPressed) movementInput.y += 1f;
            if (keyboard.leftCtrlKey.isPressed) movementInput.y -= 1f;
            mindControlMovementInput = movementInput.normalized;

            bool isShiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            mindControlSpeed = isShiftHeld ? mindControlMaxSpeed * mindControlBoostMultiplier : mindControlMaxSpeed;

            if (mindControlCamera != null && mindControlMovementInput.magnitude > 0.1f)
            {
                Vector3 camForward = mindControlCamera.transform.forward;
                camForward.y = 0;
                camForward.Normalize();
                Vector3 worldMovement = (camForward * mindControlMovementInput.z +
                                         mindControlCamera.transform.right * mindControlMovementInput.x +
                                         Vector3.up * mindControlMovementInput.y) * mindControlSpeed;
                mindControlTargetPosition = transform.position + worldMovement;
            }
            else
            {
                mindControlTargetPosition = transform.position;
            }

            if (mouse == null) return;

            isBellyControlMind = mouse.middleButton.wasPressedThisFrame;
            mindControlAttacking = mouse.leftButton.isPressed;

            if (mindControlAttacking && !mindControlAttackDebounce)
            {
                mindControlAttackDebounce = true;
                var victim = FindNearestGNPCForAttack();
                SetEnemy(victim != null ? victim : fallbackTarget);
                m_flTimeNextAttack = 0f;
                m_bPreFire = true;
                StartCannonBurst(sk_gunship_burst_size.GetInt());
            }
            else if (!mindControlAttacking)
            {
                mindControlAttackDebounce = false;
            }

            if (m_bIsFiring && m_iBurstSize > 0 && Time.time > m_flTimeNextAttack)
            {
                UpdateEnemyTarget();
                FireCannonRound();
            }
            else if (m_bIsFiring && m_iBurstSize < 1)
            {
                StopCannonBurst();
            }

            if (isBellyControlMind && !isBellyControlMindDebounce)
            {
                isBellyControlMindDebounce = true;
                StartCoroutine(BellyCannonAttackRoutine());
            }
            else if (!isBellyControlMind)
            {
                isBellyControlMindDebounce = false;
            }
        }

        private void HandleMindControlMovement()
        {
            if (mindControlCamera == null) return;

            Vector3 targetVelocity = Vector3.zero;
            if (mindControlMovementInput.magnitude > 0.1f)
            {
                Vector3 worldMovement = mindControlCamera.transform.forward * mindControlMovementInput.z +
                                        mindControlCamera.transform.right * mindControlMovementInput.x +
                                        mindControlCamera.transform.up * mindControlMovementInput.y;
                targetVelocity = worldMovement.normalized * mindControlSpeed;
                m_vecDesiredPosition = mindControlTargetPosition + (mindControlTargetPosition - transform.position).normalized * 12f;
            }
            else
            {
                m_vecDesiredPosition = transform.position;
            }

            m_vecDesiredFaceDir = mindControlCamera.transform.forward;

            mindControlVelocity = Vector3.MoveTowards(mindControlVelocity, targetVelocity,
                (targetVelocity.magnitude > 0.1f ? mindControlAcceleration : mindControlDeceleration) * Time.deltaTime);

            if (mindControlVelocity.magnitude > 0.01f)
                rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, mindControlVelocity, Time.deltaTime * 8f);
        }

        private Transform FindNearestGNPCForAttack()
        {
            Transform nearest = null;
            float minDistSqr = attackRange * attackRange;
            for (int i = 0; i < Plugin.SpawnedGNPCs_GNPCType.Count; i++)
            {
                var npc = Plugin.SpawnedGNPCs_GNPCType[i];
                if (npc == null || npc.IsDead || npc == this) continue;
                float distSqr = (npc.transform.position - transform.position).sqrMagnitude;
                if (distSqr < minDistSqr)
                {
                    minDistSqr = distSqr;
                    nearest = npc.transform;
                }
            }
            return nearest;
        }
    }
}
