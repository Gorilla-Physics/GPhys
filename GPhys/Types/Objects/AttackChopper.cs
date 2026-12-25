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
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Animations.Rigging;

namespace GPhys.Types.Objects
{
    public class AttackChopper : GNPC
    {
        public abstract class AttackChopperSequence
        {
            protected AttackChopper chopper;

            public AttackChopperSequence(AttackChopper chopper)
            {
                this.chopper = chopper;
            }

            public virtual void OnStart() { }
            public virtual void OnUpdate() { }
            public virtual void OnEnd() { }
            public virtual bool ShouldTrigger() => false;
        }

        public class AttackChopper_TechDemoSequence : AttackChopperSequence
        {
            public GameObject firstTargetPoint;
            public GameObject secondObjectPoint;      
            public bool firstPointReached = false;
            public bool secondPointReached = false;
            public bool sequenceCompleted = false;
            public Transform currentTarget;
            public float lastBombShoottime = -100f;
            public AttackChopper_TechDemoSequence(AttackChopper chopper) : base(chopper)
            {
            }

            public override void OnStart()
            {
                firstTargetPoint = GameObject.Find("AttackChopperFirstTarget");
                secondObjectPoint = GameObject.Find("AttackChopperSecondTarget");
                if (!firstTargetPoint)
                {
                    Log.Warn("[AttackChopper] tech demo sequence has no AttackChopperFirstTarget in this map, so it's just gonna hunt you normally");
                    sequenceCompleted = true;
                    return;
                }
                _ = ManageThis();
            }

            public async Task ManageThis()
            {
                currentTarget = firstTargetPoint.transform;
                while (!firstPointReached)
                {
                    if (Vector3.Distance(chopper.transform.position, firstTargetPoint.transform.position) < 5f)
                    {
                        firstPointReached = true;
                    }
                    await Task.Yield();
                }
                sequenceCompleted = true;
            }

            public override void OnUpdate()
            {
                if (sequenceCompleted || !firstTargetPoint)
                {
                    chopper.overrideTargetPosition = false;
                    chopper.overrideFaceDirection = false;
                    chopper.currentTarget = GlobalGorillaTransform;
                    return;
                }
                chopper.overrideTargetPosition = true;
                chopper.overrideFaceDirection = true;
                chopper.overridePosition = firstTargetPoint.transform.position;
                chopper.currentTarget = GlobalGorillaTransform;
            }

            public override bool ShouldTrigger()
            {
                return !sequenceCompleted;
            }
        }

        public abstract class AttackChopper_TargetArea : MonoBehaviour
        {
            public static List<AttackChopper_TargetArea> allTargetAreas = new List<AttackChopper_TargetArea>();

            public virtual void Awake()
            {
                allTargetAreas.Add(this);
            }

            public virtual void OnDestroy()
            {
                allTargetAreas.Remove(this);
            }

            public virtual bool IsPositionInside(Vector3 position)
            {
                return false;
            }
            public virtual Vector3 GetClosestPoint(Vector3 position)
            {
                return transform.position;
            }
        }
        public abstract class AttackChopper_IgnoreArea : AttackChopper_TargetArea
        {
        }

        public class AttackChopper_IgnoreBox : AttackChopper_IgnoreArea
        {
            public Bounds Bounds;

            public void Start()
            {
                Collider col = GetComponent<Collider>();
                if (col != null)
                {
                    Bounds = col.bounds;
                }
                else
                {
                    Bounds = new Bounds(transform.position, Vector3.one * 5f);
                }
                if (col != null)
                {
                    Destroy(col);
                }
            }
            public override bool IsPositionInside(Vector3 position)
            {
                return Bounds.Contains(position);
            }
            public override Vector3 GetClosestPoint(Vector3 position)
            {
                return Bounds.ClosestPoint(position);
            }
        }

        public class AttackChopper_IgnoreSphere : AttackChopper_IgnoreArea
        {
            public float Radius = 5f;

            public void Start()
            {
                SphereCollider col = GetComponent<SphereCollider>();
                if (col != null)
                {
                    Radius = col.radius * Mathf.Max(transform.localScale.x, transform.localScale.y, transform.localScale.z);
                    Destroy(col);
                }
            }

            public override bool IsPositionInside(Vector3 position)
            {
                return Vector3.Distance(transform.position, position) <= Radius;
            }
            public override Vector3 GetClosestPoint(Vector3 position)
            {
                Vector3 dir = (position - transform.position).normalized;
                return transform.position + dir * Radius;
            }
        }

        public class AttackChopper_BombArea : AttackChopper_TargetArea
        {
            public Vector3 pointInWorld;
            public float radius = 1f;
            public bool ignoreBomb = false;             
            public bool used = false;                             
            public bool comeBackAfterSeconds = false;                                 
            public float comeBackTime = 10f;                   

            public void Start()
            {
                pointInWorld = transform.position;
                radius = transform.localScale.y * radius; 
            }

            public void Used()
            {
                used = true;
                if (comeBackAfterSeconds)
                {
                    this.DelayedAction(comeBackTime, () => used = false);
                }
            }

            public override bool IsPositionInside(Vector3 position)
            {
                return Vector3.Distance(pointInWorld, position) <= radius;
            }
            public override Vector3 GetClosestPoint(Vector3 position)
            {
                Vector3 dir = (position - pointInWorld).normalized;
                return pointInWorld + dir * radius;
            }
        }

        public override string NpcClass => "Combine";

        public enum State
        {
            Idle,
            Patrol,
            Hunt,
            Attack,
            Evade,
            Charging,
            Firing,
            Dead,
            Bombing,
            MindControlled
        }

        public State currentState = State.Patrol;

        public const float UNIT = HL2Props.HU;
        public const float CHOPPER_MAX_SPEED = 60f * 17.6f;       
        public const float CHOPPER_MAX_FIRING_SPEED = 250f;           
        public const float CHOPPER_ACCEL_RATE = 500f;
        public const float HELICOPTER_GRAVITY = 384f;                
        public const float HELICOPTER_DT = 0.1f;                    
        public const float HELICOPTER_FORCE_BLEND = 0.8f;

        public Vector3 m_localAngularVelocity = Vector3.zero;
        public Vector3 m_localAngles = Vector3.zero;
        public bool m_bAnglesInitialized = false;
        public float m_flFlightTickAccum = 0f;

        public float cruiseSpeed = 25f;
        public float maxSpeed = CHOPPER_MAX_SPEED;
        public float maxSpeedFiring = CHOPPER_MAX_FIRING_SPEED;
        public float acceleration = CHOPPER_ACCEL_RATE;
        public float turnSpeed = 60f;
        public float uprightForce = 20f;
        public float stabilizationForce = 15f;
        public float hoverHeight = 15f;

        public float maxBankAngle = 25f;
        public float maxPitchAngle = 32.18004f;
        public float bankSensitivity = -1.5f;
        public float stabilizationSpeed = 3f;
        public float rotationDamping = 3f;

        public float detectionRange = 80f;
        public float loseTargetRange = 120f;
        public float attackRange = 120f;
        public float gunRange = 320f;
        public float bombRange = 320f;

        public float m_flForce = 40f;
        public Vector3 m_vecDesiredFaceDir = Vector3.forward;
        public Vector3 m_vecTargetPosition;
        public float m_flGoalSpeed = 0f;
        public float m_flInitialSpeed = 0f;
        public float m_flRandomOffsetTime = -100f;
        public Vector3 m_vecRandomOffset = Vector3.zero;
        public Vector3 m_vecAngAcceleration = Vector3.zero;
        public float m_flGoalRollDmg = 0f;

        public Vector3 previousPosition;
        public float currentBankAngle = 0f;
        public float currentPitchAngle = 0f;

        public float gunDamage = 8f;
        public float gunFireRate = 0.08f;
        public float bombDamage = 100f;
        public float bombCooldown = 3f;
        public float chargeTime = 2f;

        private List<AttackChopperSequence> sequences = new List<AttackChopperSequence>();
        private AttackChopperSequence activeSequence;

        public Rigidbody rb;
        public Animator animator;
        public AudioSource rotorAudioSource;
        public AudioSource weaponAudioSource;
        public ParticleSystem muzzleFlashEffect;
        public ParticleSystem[] smokeEffects;

        public AudioClip chargeUp;
        public AudioClip gunSound;
        public AudioClip[] bombSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] deathSounds;

        public Transform[] gunMounts;
        public Transform[] bombMounts;
        public Transform searchLightMount;

        public MultiAimConstraint Left;
        public MultiAimConstraint Right;
        public float aimBlendSpeed = 5f;

        public Transform currentTarget;
        public Vector3 lastKnownTargetPosition;
        public Vector3 patrolTarget;
        public Vector3 desiredPosition;
        public Vector3 desiredVelocity;

        public AttackChopper_BombArea currentBombAreaTarget;

        public List<PathFinder.PathNode> currentPath;
        public int currentPathIndex = 0;
        public Vector3 currentPathTarget;
        public float pathPointSmoothingDistance = 15f;
        public float pathNodeAdvanceRadius = 20f;
        public float pathStaleTimeout = 15f;
        public bool isFollowingPath = false;
        public float lastPathUpdateTime = -100f;

        public float lastGunTime;
        public float lastBombTime;
        public float lastStateChangeTime;
        public float chargeStartTime;

        public bool isAttacking = false;
        public bool canSeeTarget = false;
        public int smokeLevel = 0;

        public bool mindControlShooting = false;
        public bool mindControlBombing = false;

        public Vector3 mindControlMovementInput = Vector3.zero;

        public float mindControlSpeed = 40f;
        public Vector3 mindControlTargetPosition = Vector3.zero;

        public bool debugMovement = false;

        public bool chargeUpDebounce = false;

        public Vector3 bombingDestination;
        public Coroutine bombingCoroutine;
        public bool isBombing = false;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        public static float lastGlobalTargetScanTime = -100f;
        public static readonly float globalTargetScanInterval = 0.3f;
        public static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        public static float lastNPCCacheTime = -100f;
        public static readonly float npcCacheInterval = 0.5f;

        public float individualTargetCheckTime;
        public readonly float individualTargetCheckInterval = 0.4f;

        public List<BoxCollider> boxColliders = new List<BoxCollider>();
        public int scheduledExplosionCount = 0;

        public GameObject RotorWash;
        public FanManager.ParticleFan rotorWashFan;

        public static GConsole.ConVar sk_helicopter_health = new GConsole.ConVar("sk_helicopter_health", "5600", "Attack chopper health.");
        public static GConsole.ConVar sk_helicopter_firingcone = new GConsole.ConVar("sk_helicopter_firingcone", "20.0", "The angle in degrees of the cone in which the chopper's shots will be fired");
        public static GConsole.ConVar sk_helicopter_burstcount = new GConsole.ConVar("sk_helicopter_burstcount", "12", "How many shot bursts to fire after charging up. The bigger the number, the longer the firing is");
        public static GConsole.ConVar sk_helicopter_roundsperburst = new GConsole.ConVar("sk_helicopter_roundsperburst", "5", "How many shots to fire in a single burst");
        public static GConsole.ConVar sk_helicopter_num_bombs2 = new GConsole.ConVar("sk_helicopter_num_bombs2", "5", "Explosive hits it takes to bring the chopper down (HL2: its own bombs punted back at it).");
        public static GConsole.ConVar sk_npc_dmg_helicopter_to_plr = new GConsole.ConVar("sk_npc_dmg_helicopter_to_plr", "3", "Damage helicopter shots deal to the player");
        public static GConsole.ConVar sk_npc_dmg_helicopter = new GConsole.ConVar("sk_npc_dmg_helicopter", "6", "Damage helicopter shots deal to everything but the player");
        public static GConsole.ConVar g_helicopter_chargetime = new GConsole.ConVar("g_helicopter_chargetime", "2.0", "How much time we have to wait (on average) between the time we start hearing the charging sound + the chopper fires");
        public static GConsole.ConVar g_helicopter_idletime = new GConsole.ConVar("g_helicopter_idletime", "3.0", "How much time we have to wait (on average) after we fire before we can charge up again");
        public static GConsole.ConVar g_helicopter_maxfiringdist = new GConsole.ConVar("g_helicopter_maxfiringdist", "2500.0", "The maximum distance (HL2 units) the enemy can be from the chopper before it stops firing");

        public const int CHOPPER_BOMB_DROP_COUNT = 6;
        private const int MAX_SMOKE_TRAILS = 5;
        private const int MAX_EXPLOSIONS = 13;
        private const float BASECHOPPER_WASH_ALTITUDE = 1024f;
        private const float BASECHOPPER_WASH_RADIUS = 256f;

        public enum GunState { Idle, Charging, Firing }
        public GunState m_nGunState = GunState.Idle;
        private float m_flNextAttack;
        private float m_flChargeTime;
        private int m_nRemainingBursts;
        private float m_flIdleTimeDelay;
        private int m_nMaxBurstHits;
        private int m_nBurstHits;
        private Vector2 m_angGun;
        private float m_flLastSeen = -100f;
        private float m_flPrevSeen = -100f;
        private Transform m_lastEnemy;
        public float m_flGracePeriod = 2.0f;
        private int m_nSmokeTrailCount;
        private Vector3 m_vecLastDamagePos;
        private int m_lastBlastFrame = -1;
        private readonly List<GameObject> m_ownBombs = new List<GameObject>();

        public AudioSource m_pRotorBlast;
        public AudioSource m_pGunFiringSound;
        private float m_flGunLoopTarget;
        private float m_flRotorBlastTarget;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = Mathf.Max(1f, sk_helicopter_health.GetFloat());
            isDangerous = true;
            isMachineryOrPowerful = true;

            base.Start();

            InitializeComponents();
            SetupWeaponMounts();
            SetupGunPose();
            SetupEffects();

            SetRandomPatrolTarget();
            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            previousPosition = transform.position;

            boxColliders.AddRange(GetComponents<BoxCollider>());

            Left = FindBone("Left")?.GetComponent<MultiAimConstraint>();
            Right = FindBone("Right")?.GetComponent<MultiAimConstraint>();

            RotorWash = Instantiate(Plugin.Instance.RotorWash);
            rotorWashFan = RotorWash.AddComponent<FanManager.ParticleFan>();
            rotorWashFan.Spawn(
                FanManager.ParticleFan.ParticleFanType_t.PARTICLE_FAN_TYPE_ROTOR_WASH,
                transform.position,
                Vector3.down,
                new List<ParticleSystem>() { RotorWash.transform.GetChild(0).GetComponent<ParticleSystem>() },
                                new List<ParticleSystem>() { RotorWash.transform.GetChild(1).GetComponent<ParticleSystem>() },
                true
            );
        }

        public virtual void InitializeComponents()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            animator = GetComponentInChildren<Animator>();

            gameObject.SplitEmitters();
            var seenClips = new HashSet<AudioClip>();
            foreach (var src in GetComponentsInChildren<AudioSource>(true))
            {
                if (src.clip == null || !src.loop) continue;
                if (!seenClips.Add(src.clip)) { src.Stop(); src.enabled = false; continue; }
                string clipName = src.clip.name;
                if (rotorAudioSource == null && clipName.Contains("rotor")) rotorAudioSource = src;
                else if (m_pRotorBlast == null && clipName.Contains("wash")) m_pRotorBlast = src;
            }
            if (rotorAudioSource == null)
                rotorAudioSource = GetComponent<AudioSource>();
            if (rotorAudioSource == null)
                rotorAudioSource = gameObject.AddComponent<AudioSource>();
            rotorAudioSource.dopplerLevel = 0f;
            if (m_pRotorBlast != null)
            {
                m_pRotorBlast.dopplerLevel = 0f;
                m_pRotorBlast.volume = 0f;
            }
            if (weaponAudioSource == null)
            {
                var weaponAudio = new GameObject("WeaponAudio");
                weaponAudio.transform.SetParent(transform, false);
                weaponAudio.transform.localPosition = Vector3.zero;
                weaponAudioSource = weaponAudio.AddComponent<AudioSource>();
                weaponAudioSource.spatialBlend = rotorAudioSource.spatialBlend;
                weaponAudioSource.minDistance = rotorAudioSource.minDistance;
                weaponAudioSource.maxDistance = rotorAudioSource.maxDistance;
                weaponAudioSource.rolloffMode = rotorAudioSource.rolloffMode;
                weaponAudioSource.volume = rotorAudioSource.volume;
            }
            if (m_pGunFiringSound == null)
            {
                var gunLoop = new GameObject("GunFiringLoop");
                gunLoop.transform.SetParent(weaponAudioSource.transform, false);
                m_pGunFiringSound = gunLoop.AddComponent<AudioSource>();
                m_pGunFiringSound.spatialBlend = rotorAudioSource.spatialBlend;
                m_pGunFiringSound.minDistance = rotorAudioSource.minDistance;
                m_pGunFiringSound.maxDistance = rotorAudioSource.maxDistance;
                m_pGunFiringSound.rolloffMode = rotorAudioSource.rolloffMode;
                m_pGunFiringSound.outputAudioMixerGroup = rotorAudioSource.outputAudioMixerGroup;
                m_pGunFiringSound.loop = true;
                m_pGunFiringSound.playOnAwake = false;
                m_pGunFiringSound.volume = 0f;
            }

            SetupRigidbody();
        }

        public virtual void UpdateTailAimConstraints()
        {
            if (Left == null || Right == null)
                return;

            Vector3 localVel = transform.InverseTransformDirection(rb.velocity);

            float rightWeight = Mathf.Clamp01(localVel.x);
            float leftWeight = Mathf.Clamp01(-localVel.x);

            float total = rightWeight + leftWeight;
            if (total > 1f)
            {
                rightWeight /= total;
                leftWeight /= total;
            }

            Right.weight = Mathf.Lerp(Right.weight, rightWeight, Time.deltaTime * aimBlendSpeed);
            Left.weight = Mathf.Lerp(Left.weight, leftWeight, Time.deltaTime * aimBlendSpeed);
        }

        public virtual void SetupRigidbody()
        {
            rb.useGravity = false;
            rb.mass = 2.5f;
            rb.drag = 0.1f;
            rb.angularDrag = 1.5f;
            rb.freezeRotation = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        public virtual void SetupWeaponMounts()
        {
            gunMounts = new Transform[] { FindBone("Shot") };
            if (gunMounts == null || gunMounts.Length == 0)
            {
                gunMounts = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    var mount = this.FindBone($"GunMount_{i}") ?? new GameObject($"GunMount_{i}").transform;
                    mount.SetParent(transform);
                    gunMounts[i] = mount;
                }
            }

            bombMounts = new Transform[] { FindBone("Chopper.Deploy_Mech_Forward") };
            if (bombMounts == null || bombMounts.Length == 0)
            {
                bombMounts = new Transform[2];
                for (int i = 0; i < 2; i++)
                {
                    var mount = this.FindBone($"BombMount_{i}") ?? new GameObject($"BombMount_{i}").transform;
                    mount.SetParent(transform);
                    bombMounts[i] = mount;
                }
            }
        }

        public virtual void SetupEffects()
        {
            muzzleFlashEffect = FindBone("vfx_MuzzleFlash_01").GetComponent<ParticleSystem>();
            smokeEffects = new ParticleSystem[] { FindBone("SmokeEffect (L0)").GetComponent<ParticleSystem>(), FindBone("SmokeEffect (L1)").GetComponent<ParticleSystem>(), FindBone("SmokeEffect (L2)").GetComponent<ParticleSystem>() };
            if (muzzleFlashEffect == null)
            {
                var effectObj = new GameObject("MuzzleFlash");
                effectObj.transform.SetParent(gunMounts[0]);
                muzzleFlashEffect = effectObj.AddComponent<ParticleSystem>();
            }
        }

        public virtual void HandleMindControlInput()
        {
            if (!mindControl) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;

            Vector3 movementInput = Vector3.zero;

            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;
            if (keyboard.eKey.isPressed) movementInput.y += 1f;
            if (keyboard.qKey.isPressed) movementInput.y -= 1f;

            mindControlMovementInput = movementInput.normalized;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlShooting = mouse.rightButton.isPressed;
                mindControlBombing = mouse.leftButton.wasPressedThisFrame;
            }

            if (mindControlCamera != null && mindControlMovementInput.magnitude > 0.1f)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;
                Vector3 cameraUp = Vector3.up;

                cameraForward.y = 0;
                cameraForward.Normalize();

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x +
                                       cameraUp * mindControlMovementInput.y) * mindControlSpeed;

                mindControlTargetPosition = transform.position + worldMovement;

                m_vecDesiredFaceDir = cameraForward;
            }
            else
            {
                mindControlTargetPosition = transform.position;
            }
        }

        public virtual void HandleMindControlMovement()
        {
            if (!mindControl || currentState != State.MindControlled) return;

            if (mindControlMovementInput.magnitude > 0.1f)
            {
                Vector3 direction = (mindControlTargetPosition - transform.position).normalized;
                m_vecTargetPosition = mindControlTargetPosition + direction * 12f;
            }
            else
            {
                m_vecTargetPosition = transform.position;
            }

            if (mindControlCamera != null)
            {
                UpdateFacingDirection(this.transform.position + mindControlCamera.transform.forward * 20f, true);
            }

            if (mindControlShooting && !chargeUpDebounce)
            {
                chargeUpDebounce = true;
                StartNamedCoroutine("AttackCoroutine", AttackSequence());
            }
            else if (!mindControlShooting)
            {
                chargeUpDebounce = false;
            }

            if (mindControlBombing && Time.time - lastBombTime >= bombCooldown)
            {
                FireBomb();
            }
        }

        protected override void Think()
        {
            if (isDead) return;

            if (mindControl && currentState != State.MindControlled)
            {
                ChangeState(State.MindControlled);
                mindControl = true;
                CreateMindControlCamera();
            }
            else if (!mindControl && currentState == State.MindControlled)
            {
                ChangeState(State.Patrol);
                mindControl = false;
                DestroyMindControlCamera();
            }

            if (mindControl && currentState == State.MindControlled)
            {
                HandleMindControlCameraInput();
                HandleMindControlInput();
                UpdateSmokeEffects();
                return;
            }

            if (m_flGoalRollDmg != 0f)
                m_flGoalRollDmg = UTIL_Approach(0f, m_flGoalRollDmg, 2.0f);

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateSeenTimes();
            if (MapPath?.Steering != true)
            {
                UpdateState();
                HandleCurrentState();
            }
            FireWeapons();
            UpdateRotorWashSound();
            UpdateSmokeEffects();
        }
        public void AddSequence(AttackChopperSequence sequence)
        {
            sequences.Add(sequence);
        }

        private void UpdateSequences()
        {
            if (activeSequence != null)
            {
                activeSequence.OnUpdate();
            }
            else
            {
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
        }

        public virtual void Update()
        {
            if(RotorWash != null)
            {
                if(rotorWashFan != null)
                {
                    rotorWashFan.SetBasePosition(transform.position + Vector3.down * 1.5f);
                }
            }
            if (isDead) return;

            if (HoldsNetworkedFlight(rb))
            {
                UpdateGunPose();
                UpdateLoopVolumes();
                return;
            }

            base.Update();
            UpdateGunPose();
            UpdateLoopVolumes();
            if (gunneryPossession != null && !gunneryPossession.CanContinuePrimaryAttack)
                StopAttackSequence();
            if (isBeingMindControlled) return;

            UpdateSequences();

            if (mindControl && currentState == State.MindControlled)
            {
                HandleMindControlMovement();
            }
            else
            {
                Hunt();
            }

            GunShipHuntMovement();

            UpdateStabilization();
            UpdateTailAimConstraints();
        }

        public override bool DeflectProjectiles() => true;

        public int currentPage = 0;

        public virtual void OnGUI()
        {
            if(debugMovement)
            {
                int w = 300;
                int h = 25;
                GUILayout.BeginArea(new Rect(10, 10, w + 20, (h + 5) * 10 + 30));
                switch(currentPage)
                {
                    case 0:
                        GUILayout.Label("Debug Movement - Values");
                        hoverHeight = GUILayout.HorizontalSlider(hoverHeight, 0f, 50f);
                        GUILayout.Label($"Hover Height: {hoverHeight:F1}");
                        GUILayout.Space(10);
                        allowUpdateStabilization = GUILayout.Toggle(allowUpdateStabilization, "Allow Stabilization");
                        if (!allowUpdateStabilization)
                        {
                            overrideTargetBankAngle = GUILayout.HorizontalSlider(overrideTargetBankAngle, -maxBankAngle, maxBankAngle);
                            overrideTargetPitchAngle = GUILayout.HorizontalSlider(overrideTargetPitchAngle, -maxPitchAngle, maxPitchAngle);
                            GUILayout.Label($"Override Bank Angle: {overrideTargetBankAngle:F1}");
                            GUILayout.Label($"Override Pitch Angle: {overrideTargetPitchAngle:F1}");
                        }
                        break;
                }
            }
        }
        public bool overrideTargetPosition = false;
        public Vector3 overridePosition = Vector3.zero;
        public bool overrideFaceDirection = false;
        public Vector3 overrideFaceDir = Vector3.forward;

        public virtual void GunShipHuntMovement()
        {
            if(mindControl)
            {
                Flight();
                return;
            }

            if (MapPath?.Steering != true) AdvancePatrol();

            if (MapPath is { Steering: true })
                m_vecTargetPosition = MapPath.Goal;
            else if (!debugMovement && !overrideTargetPosition)
            {
                if (isBombing)
                    m_vecTargetPosition = ClearOfTerrain(bombingDestination);
                else
                    m_vecTargetPosition = ClearOfTerrain(GetPatrolPosition());
            }
            else if (overrideTargetPosition)
            {
                m_vecTargetPosition = overridePosition;
            }

            if (overrideFaceDirection)
                UpdateFacingDirection(overrideFaceDir, true);
            else if (isBombing)
                UpdateFacingDirection(bombingDestination, true);
            else if (currentTarget != null)
            {
                if (m_flLastSeen + 5f > Time.time)
                    UpdateFacingDirection(currentTarget.position, true);
            }
            else
            {
                Vector2 flat = new Vector2(m_vecTargetPosition.x - transform.position.x, m_vecTargetPosition.z - transform.position.z);
                if (flat.sqrMagnitude > (50f * UNIT) * (50f * UNIT))
                    UpdateFacingDirection(m_vecTargetPosition, true);
            }

            Flight();
        }

        public Vector3 GetPatrolPosition()
        {
            return patrolTarget;
        }

        public virtual void AdvancePatrol()
        {
            float dist = Vector3.Distance(transform.position, patrolTarget);
            if (dist < pathNodeAdvanceRadius || patrolProgress.Stalled(patrolTarget, transform.position, 8f))
                SetRandomPatrolTarget();
        }

        private readonly AirPatrol.Progress patrolProgress = new AirPatrol.Progress();
        public float patrolHeightRange = 30f;
        public float patrolMaxDistance = 80f;

        public Vector3 ClearOfTerrain(Vector3 target) =>
            AirPatrol.AvoidTerrain(transform, rb != null ? rb.velocity : Vector3.zero, target, hoverHeight * 0.66f, 4f, AirPatrol.DefaultMask);

        public virtual void FixedUpdate()
        {
            if (isDead || rb == null || HoldsNetworkedFlight(rb)) return;

            if (mindControl && currentState == State.MindControlled && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
            }
        }

        public bool allowUpdateStabilization = true;
        public float overrideTargetBankAngle = 0f;
        public float overrideTargetPitchAngle = 0f;

        public float breakThreshold = 12f;
        public float brakePower = 0.88f;
        public bool isBraking = false;

        public bool useBraking = true;

        public float referencePitchAngle = 0f;
        public float referenceBankAngle = 0f;

        public float timerSinceLastTargetSight = 0f;

        public virtual void UpdateStabilization()
        {
            if (rb == null)
                return;

            EnsureAnglesInitialized();

            m_localAngles += m_localAngularVelocity * Time.deltaTime;
            m_localAngles.x = AngleNormalize(m_localAngles.x);
            m_localAngles.y = AngleNormalize(m_localAngles.y);
            m_localAngles.z = AngleNormalize(m_localAngles.z);

            currentPitchAngle = m_localAngles.x;
            currentBankAngle = m_localAngles.z;

            transform.rotation = Quaternion.Euler(m_localAngles.x, m_localAngles.y, m_localAngles.z);

            rb.angularVelocity = Vector3.zero;

            previousPosition = transform.position;
        }

        public float GetMaxSpeed()
        {
            return maxSpeed;
        }

        public float GetMaxSpeedFiring()
        {
            return maxSpeedFiring;
        }

        public Vector3 ComputeActualTargetPosition_Source(Vector3 desired_src, Vector3 origin_src, float flSpeed, float flTime, bool bApplyNoise)
        {
            if (bApplyNoise && Time.time >= m_flRandomOffsetTime)
            {
                m_vecRandomOffset = new Vector3(
                    UnityEngine.Random.Range(-25.0f, 25.0f),
                    UnityEngine.Random.Range(-25.0f, 25.0f),
                    UnityEngine.Random.Range(-25.0f, 25.0f)
                );
                m_flRandomOffsetTime = Time.time + 1.0f;
            }

            Vector3 dest = desired_src - origin_src;
            float flDistToDesired = dest.magnitude;
            if (flDistToDesired > flSpeed * flTime)
            {
                float scale = (flSpeed * flTime) / flDistToDesired;
                dest *= scale;
            }
            dest += origin_src;

            if (bApplyNoise)
                dest += m_vecRandomOffset;

            return dest;
        }

        public virtual void UpdateFacingDirection(Vector3 vecActualDesiredPosition, bool forceDesiredDir = false)
        {
            Vector3 desiredDir = vecActualDesiredPosition - transform.position;
            desiredDir.Normalize();

            if (forceDesiredDir)
            {
                m_vecDesiredFaceDir = desiredDir;
            }
            else if (currentTarget != null && !isDead)
            {
                m_vecDesiredFaceDir = (currentTarget.position - transform.position).normalized;
            }
            else
            {
                m_vecDesiredFaceDir = desiredDir;
            }

            if (m_vecDesiredFaceDir.sqrMagnitude < 1e-6f)
                m_vecDesiredFaceDir = transform.forward;
        }

        public virtual void Flight()
        {
            if (rb == null) return;

            m_flFlightTickAccum += Time.deltaTime;
            int guard = 0;
            while (m_flFlightTickAccum >= HELICOPTER_DT && guard++ < 5)
            {
                m_flFlightTickAccum -= HELICOPTER_DT;
                FlightTick();
            }
        }

        public virtual void FlightTick()
        {
            if (rb == null) return;

            EnsureAnglesInitialized();

            bool onTrack = !mindControl && !isBeingMindControlled && MapPath is { Steering: true };
            float unit = onTrack ? Maps.Source.SourceBsp.Units : UNIT;
            float maxSpeed = onTrack && MapPath.Speed > 0 ? MapPath.Speed / unit : CHOPPER_MAX_SPEED;
            Vector3 origin_src = transform.position / unit;
            Vector3 vel_src = rb.velocity / unit;
            float flDist = Mathf.Min(vel_src.magnitude + CHOPPER_ACCEL_RATE, maxSpeed);
            Vector3 deltaPos = onTrack ? MapPath.FlightTarget(flDist * unit) / unit :
                ComputeActualTargetPosition_Source(m_vecTargetPosition / unit, origin_src, flDist, 1.0f, true);
            deltaPos -= origin_src;

            Vector3 accel;
            accel.x = 2.0f * (deltaPos.x - vel_src.x);
            accel.z = 2.0f * (deltaPos.z - vel_src.z);
            accel.y = 2.0f * (deltaPos.y - vel_src.y) + HELICOPTER_GRAVITY;
            if (SourceMapCanTarget != null && !mindControl && !isBeingMindControlled && ((ulong)SpawnFlags & 0x80000ul) == 0)
                accel += Maps.Source.SourceEntityIO.HelicopterAvoidance(WorldSpaceCenter(), rb.velocity) / unit;

            accel.y = Mathf.Clamp(accel.y, HELICOPTER_GRAVITY * 0.2f, HELICOPTER_GRAVITY * 2.0f);

            float flHorizLiftFactor = Mathf.Abs(accel.x) * 0.1f + Mathf.Abs(accel.z) * 0.1f;

            const float MIN_DZ_DAMP = -500f;
            const float MAX_DZ_DAMP = -1000f;
            float flNewHorizLiftFactor = Mathf.Clamp(deltaPos.y, MAX_DZ_DAMP, MIN_DZ_DAMP);
            flNewHorizLiftFactor = SimpleSplineRemapVal(flNewHorizLiftFactor, MIN_DZ_DAMP, MAX_DZ_DAMP, flHorizLiftFactor, 2.5f * (HELICOPTER_GRAVITY * 0.2f));
            float flDampening = (flHorizLiftFactor != 0.0f) ? (flNewHorizLiftFactor / flHorizLiftFactor) : 1.0f;
            if (flDampening < 1.0f)
            {
                accel.x *= flDampening;
                accel.z *= flDampening;
                flHorizLiftFactor = flNewHorizLiftFactor;
            }

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            m_flForce *= HELICOPTER_FORCE_BLEND;
            m_flForce += (accel.y + flHorizLiftFactor) * HELICOPTER_DT * (1.0f - HELICOPTER_FORCE_BLEND);

            Vector3 vecImpulse = up * m_flForce;

            ApplySidewaysDrag(right);
            ApplyGeneralDrag();

            vecImpulse.y += -HELICOPTER_GRAVITY * HELICOPTER_DT;

            rb.velocity += vecImpulse * unit;

            Vector3 goalUp = accel.normalized;

            float goalPitch = Mathf.Rad2Deg * Mathf.Asin(Mathf.Clamp(Vector3.Dot(forward, goalUp), -1f, 1f)) * 0.75f;
            float goalYaw = Mathf.Atan2(m_vecDesiredFaceDir.x, m_vecDesiredFaceDir.z) * Mathf.Rad2Deg;
            float goalRoll = -(Mathf.Rad2Deg * Mathf.Asin(Mathf.Clamp(Vector3.Dot(right, goalUp), -1f, 1f)) + m_flGoalRollDmg);

            goalPitch = Mathf.Clamp(goalPitch, -30f, 45f);
            goalRoll = Mathf.Clamp(goalRoll, -45f, 45f);

            float dt = 0.6f;
            Vector3 goalAngAccel;
            goalAngAccel.x = 2.0f * (Mathf.DeltaAngle(AngleNormalize(m_localAngles.x), goalPitch) - m_localAngularVelocity.x * dt) / (dt * dt);
            goalAngAccel.y = 2.0f * (Mathf.DeltaAngle(AngleNormalize(m_localAngles.y), goalYaw) - m_localAngularVelocity.y * dt) / (dt * dt);
            goalAngAccel.z = 2.0f * (Mathf.DeltaAngle(AngleNormalize(m_localAngles.z), goalRoll) - m_localAngularVelocity.z * dt) / (dt * dt);

            goalAngAccel.x = Mathf.Clamp(goalAngAccel.x, -300f, 300f);
            goalAngAccel.y = Mathf.Clamp(goalAngAccel.y, -120f, 120f);
            goalAngAccel.z = Mathf.Clamp(goalAngAccel.z, -300f, 300f);

            dt = 0.1f;
            Vector3 angAccelAccel;
            angAccelAccel.x = (goalAngAccel.x - m_vecAngAcceleration.x) / dt;
            angAccelAccel.y = (goalAngAccel.y - m_vecAngAcceleration.y) / dt;
            angAccelAccel.z = (goalAngAccel.z - m_vecAngAcceleration.z) / dt;

            angAccelAccel.x = Mathf.Clamp(angAccelAccel.x, -1000f, 1000f);
            angAccelAccel.y = Mathf.Clamp(angAccelAccel.y, -1000f, 1000f);
            angAccelAccel.z = Mathf.Clamp(angAccelAccel.z, -1000f, 1000f);

            m_vecAngAcceleration += angAccelAccel * 0.1f;

            Vector3 angVel = m_localAngularVelocity;
            angVel += m_vecAngAcceleration * 0.1f;
            angVel.y = Mathf.Clamp(angVel.y, -120f, 120f);
            m_localAngularVelocity = angVel;
        }

        public void EnsureAnglesInitialized()
        {
            if (m_bAnglesInitialized) return;
            Vector3 e = transform.eulerAngles;
            m_localAngles = new Vector3(AngleNormalize(e.x), AngleNormalize(e.y), AngleNormalize(e.z));
            m_localAngularVelocity = Vector3.zero;
            m_vecAngAcceleration = Vector3.zero;
            m_bAnglesInitialized = true;
        }

        public virtual void ApplySidewaysDrag(Vector3 right)
        {
            Vector3 v = rb.velocity;
            v.x *= 1.0f - Mathf.Abs(right.x) * 0.1f;
            v.y *= 1.0f - Mathf.Abs(right.y) * 0.1f;
            v.z *= 1.0f - Mathf.Abs(right.z) * 0.1f;
            rb.velocity = v;
        }

        public virtual void ApplyGeneralDrag()
        {
            rb.velocity *= 0.995f;
        }

        public static float AngleNormalize(float angle)
        {
            angle = angle % 360f;
            if (angle > 180f) angle -= 360f;
            if (angle < -180f) angle += 360f;
            return angle;
        }

        public static float UTIL_Approach(float target, float value, float speed)
        {
            float delta = target - value;
            if (delta > speed) value += speed;
            else if (delta < -speed) value -= speed;
            else value = target;
            return value;
        }

        public static float SimpleSpline(float value)
        {
            float valueSquared = value * value;
            return (3f * valueSquared - 2f * valueSquared * value);
        }

        public static float SimpleSplineRemapVal(float val, float A, float B, float C, float D)
        {
            if (A == B) return val >= B ? D : C;
            float cVal = (val - A) / (B - A);
            return C + (D - C) * SimpleSpline(cVal);
        }

        public Vector3 GetDesiredPosition()
        {
            switch (currentState)
            {
                case State.Patrol:
                    return patrolTarget;
                case State.Hunt:
                case State.Charging:
                case State.Firing:
                    GetDesiredHoverPosition();
                    break;
                case State.Evade:
                    Vector3 evasionDirection = Vector3.zero;
                    if (currentTarget != null)
                    {
                        Vector3 awayFromTarget = (transform.position - currentTarget.position).normalized;
                        evasionDirection = awayFromTarget + Vector3.Cross(awayFromTarget, Vector3.up) * UnityEngine.Random.Range(-1f, 1f);
                    }
                    else
                    {
                        evasionDirection = UnityEngine.Random.insideUnitSphere;
                    }
                    evasionDirection.y = Mathf.Abs(evasionDirection.y) * 0.5f;
                    return transform.position + evasionDirection * 30f;
                case State.MindControlled:
                    return mindControlTargetPosition;
            }
            return transform.position + Vector3.up * hoverHeight;
        }

        public float lastBombRunTime = -100f;

        public virtual void StartBombingRun()
        {
            if (currentTarget == null)
                return;

            if(lastBombRunTime + 30f > Time.time)                                  
                return;

            lastBombRunTime = Time.time;

            isBombing = true;

            bombingCoroutine = StartNamedCoroutine("BombingRun", BombingRun());
        }

        public IEnumerator BombingRun()
        {
            const float chargeDuration = 8f;
            const float sphereRadius = 8f;
            const float forwardCheckDistance = 12f;
            float startTime = Time.time;
            float flNextBomb = Time.time;
            int nGrenadeCount = CHOPPER_BOMB_DROP_COUNT;

            Vector3 startPosition = transform.position;

            Vector3 playerPosition = currentTarget.position;
            Vector3 chargeDirection = Vector3.ProjectOnPlane(playerPosition - startPosition, Vector3.up).normalized;
            if (chargeDirection == Vector3.zero)
                chargeDirection = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

            Vector3 crossEnd = new Vector3(playerPosition.x, playerPosition.y + bombAltitudeAboveTarget, playerPosition.z) + chargeDirection * bombCrossOverDistance;
            bombingDestination = crossEnd;

            for (int i = 0; i < AttackChopper_TargetArea.allTargetAreas.Count; i++)
            {
                AttackChopper_TargetArea area = AttackChopper_TargetArea.allTargetAreas[i];
                if(area.GetType() == typeof(AttackChopper_BombArea))
                {
                    AttackChopper_BombArea bombArea = (AttackChopper_BombArea)area;
                    if (bombArea.ignoreBomb)
                    {
                        float checkDistance = 4f;
                        float maxTravelDistance = maxSpeed * chargeDuration;
                        if (checkDistance > maxTravelDistance)
                        {
                            checkDistance = maxTravelDistance;
                        }
                        for (float d = 0; d < maxTravelDistance; d += checkDistance)
                        {
                            Vector3 checkPos = startPosition + chargeDirection * d;
                            if (bombArea.IsPositionInside(checkPos))
                            {
                                isBombing = false;
                                yield break;
                            }
                        }
                    }
                }
            }

            while (isBombing && MapPath?.Steering != true)
            {
                if (Time.time - startTime >= chargeDuration)
                {
                    break;
                }

                if (Physics.SphereCast(
                        transform.position,
                        sphereRadius,
                        chargeDirection,
                        out RaycastHit hit,
                        forwardCheckDistance,
                        groundLayer))
                {
                    break;
                }

                if (Vector3.Dot(transform.position - crossEnd, chargeDirection) > 0f)
                    break;

                bombingDestination = crossEnd;
                m_vecTargetPosition = crossEnd;

                if (Time.time >= flNextBomb)
                {
                    FireBomb();
                    flNextBomb = Time.time + 0.5f + UnityEngine.Random.Range(0.3f, 0.6f);
                    if (--nGrenadeCount <= 0)
                    {
                        nGrenadeCount = CHOPPER_BOMB_DROP_COUNT;
                        flNextBomb += UnityEngine.Random.Range(1.5f, 3.0f);
                    }
                }

                yield return null;
            }

            isBombing = false;

            ChangeState(State.Evade);
        }

        public float distToStop = 34f;
        public bool isCloseTo = false;

        public Vector3 GetDesiredHoverPosition()
        {
            if (currentTarget != null)
            {
                isCloseTo = currentTarget.position.isCloseTo(this.transform.position, distToStop);
                if (!isCloseTo)
                    return currentTarget.position + Vector3.up * hoverHeight;
                else
                    return transform.position;
            }
            else
            {
                if (isFollowingPath && currentPath != null)
                {
                    return currentPathTarget;
                }
                else
                {
                    return new Vector3(patrolTarget.x, hoverHeight, patrolTarget.z);
                }
            }
        }

        public virtual void Hunt()
        {
            if (isDead) return;
        }

        public static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
                sharedPotentialTargets.Add(GlobalGorillaTransform);

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = Plugin.SpawnedGNPCs_GNPCType;
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc && !npc.IsDead) sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        public virtual void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime) return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            AttackChopper_BombArea bestBombTarget = null;
            float closestBombDistance = float.MaxValue;
            float closestDistance = float.MaxValue;

            for(int i = 0; i < AttackChopper_TargetArea.allTargetAreas.Count; i++)
            {
                AttackChopper_TargetArea area = AttackChopper_TargetArea.allTargetAreas[i];
                if(area == null) continue;
                if (area.GetType() == typeof(AttackChopper_BombArea))
                {
                    AttackChopper_BombArea bombArea = (AttackChopper_BombArea)area;
                    if (bombArea.ignoreBomb) continue;
                    Vector3 closestPoint = bombArea.GetClosestPoint(transform.position);
                    float distance = Vector3.Distance(transform.position, closestPoint);
                    if (distance < detectionRange)
                    {
                        if (distance < closestBombDistance)
                        {
                            closestBombDistance = distance;
                            bestBombTarget = bombArea;
                        }
                    }
                }
            }

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (!IsCombineEnemy(target, true)) continue;
                float distance = Vector3.Distance(transform.position, target.position);
                if (CanSee(target) && distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;

                    if (currentState == State.Idle || currentState == State.Patrol)
                    {
                        ChangeState(State.Hunt);
                    }
                }

                lastKnownTargetPosition = bestTarget.position;
                canSeeTarget = true;
            }
            else if (currentTarget != null)
            {
                if (SourceMapCanTarget?.Invoke(currentTarget) == false) currentTarget = null;
                canSeeTarget = false;
            }

            if (currentState != State.Bombing)                  
            {
                if (bestBombTarget != null)
                {
                    currentBombAreaTarget = bestBombTarget;
                }
                else
                {
                    currentBombAreaTarget = null;
                }
            }
        }

        public bool CanSeeTarget(Transform target)
        {
            if (target == null) return false;

            return true;
        }

        public int ChopperChanceBomb = 8;

        public virtual void UpdateState()
        {
            if (currentState == State.Bombing)
                return;

            if(currentBombAreaTarget != null)
            {
                if (currentState != State.Bombing && isAllowedToFireBomb && !currentBombAreaTarget.used)       
                {
                    ChangeState(State.Bombing);
                    currentBombAreaTarget.Used();
                    return;
                }
            }

            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            if (!isFollowingPath && Vector3.Distance(transform.position, patrolTarget) < 10f)
                SetRandomPatrolTarget();

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    else if (timeSinceStateChange > 3f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Hunt;
                    else 
                    {
                        UpdatePathFollowing();
                    }
                    break;

                case State.Hunt:
                case State.Charging:
                case State.Firing:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    break;

                case State.Evade:
                    if (timeSinceStateChange > 3f)
                        newState = currentTarget != null ? State.Hunt : State.Patrol;
                    break;

                case State.MindControlled:
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        public virtual void ChangeState(State newState)
        {
            if (currentState == State.Bombing && newState != State.Hunt && newState != State.Evade)
                return;

            StopAttackSequence();

            currentState = newState;
            lastStateChangeTime = Time.time;

            switch (newState)
            {
                case State.Patrol:
                    SetRandomPatrolTarget();
                    break;

                case State.Charging:
                    chargeStartTime = Time.time;
                    if (currentTarget != null) BeginGunCharge();
                    currentState = currentTarget != null ? State.Hunt : State.Patrol;
                    break;

                case State.Firing:
                    if (currentTarget != null) { BeginGunCharge(); m_flChargeTime = Time.time; }
                    currentState = currentTarget != null ? State.Hunt : State.Patrol;
                    break;

                case State.Evade:
                    break;

                case State.MindControlled:
                    mindControlTargetPosition = transform.position;
                    break;

                case State.Bombing:
                    StartBombingRun();
                    break;
            }
        }

        protected override void HandleStateChange()
        {
        }

        public virtual void HandleCurrentState()
        {
        }

        public float burstCooldownMin = 2.7f;
        public float burstCooldownMax = 3.3f;
        public float bombCrossChance = 0.5f;
        public float bombCrossOverDistance = 60f;
        public float bombAltitudeAboveTarget = 9f;

        float cooldownUntil = -100f;
        private NpcPossession gunneryPossession;

        private void StartBurstCooldown(float idleTimeDelay = 0f) =>
            cooldownUntil = Time.time + idleTimeDelay + UnityEngine.Random.Range(burstCooldownMin, burstCooldownMax);

        private float SinCone => Mathf.Sin(sk_helicopter_firingcone.GetFloat() * 0.5f * Mathf.Deg2Rad);
        private float MaxFiringDistance => g_helicopter_maxfiringdist.GetFloat() * UNIT;
        private bool EnemyIsPlayer => currentTarget != null && currentTarget == GlobalGorillaTransform;

        private void UpdateSeenTimes()
        {
            if (currentTarget != m_lastEnemy)
            {
                m_lastEnemy = currentTarget;
                m_flLastSeen = m_flPrevSeen = Time.time;
            }
            if (currentTarget != null && canSeeTarget)
            {
                if (m_flLastSeen < Time.time - 2f)
                    m_flPrevSeen = Time.time;
                m_flLastSeen = Time.time;
            }
        }

        private static Vector3 WorldSpaceCenter(Transform t)
        {
            if (t == null) return Vector3.zero;
            if (t == GlobalGorillaTransform) return t.position;
            var col = t.GetComponentInChildren<Collider>();
            return col != null && col.enabled ? col.bounds.center : t.position;
        }

        private void FireWeapons()
        {
            bool canUseGun = currentTarget != null && !mindControl && gunneryPossession == null && !isBombing
                && currentState != State.Bombing && currentState != State.MindControlled;
            if (canUseGun)
                FireGunHL2();
            else if (m_nGunState != GunState.Idle && gunneryPossession == null && !mindControl)
                ShutdownGun();
        }

        private bool FireGunHL2()
        {
            if (gunMounts == null || gunMounts.Length == 0 || gunMounts[0] == null) return false;

            if (m_nGunState == GunState.Idle)
            {
                if ((m_flLastSeen + 1f <= Time.time) || (m_flPrevSeen + m_flGracePeriod > Time.time))
                    return false;
            }

            Vector3 vBasePos = GunBasePosition;
            Vector3 vecFireAtPosition = WorldSpaceCenter(currentTarget);
            Vector3 vTargetDir = (vecFireAtPosition - vBasePos).normalized;
            PoseGunTowardTargetDirection(vTargetDir);

            if (m_nGunState == GunState.Charging)
            {
                if (!DoGunCharging())
                    return false;
            }

            Vector3 vTipPos = gunMounts[0].position;
            Vector3 vGunDir = GunDirection();
            if (m_nGunState == GunState.Firing)
                return DoGunFiring(vTipPos, vGunDir);

            return DoGunIdle(vGunDir, vTargetDir, vecFireAtPosition);
        }

        private void PoseGunTowardTargetDirection(Vector3 vTargetDir)
        {
            Vector3 local = transform.InverseTransformDirection(vTargetDir);
            float yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg;
            m_angGun.x = Mathf.MoveTowards(m_angGun.x, pitch, 12f);
            m_angGun.y = Mathf.MoveTowards(m_angGun.y, yaw, 12f);
        }

        private const float GUN_POSE_PITCH_UP = 20f, GUN_POSE_PITCH_DOWN = 90f, GUN_POSE_YAW = 40f;
        private Vector2 PosedGunAngles => new(Mathf.Clamp(m_angGun.x, -GUN_POSE_PITCH_UP, GUN_POSE_PITCH_DOWN),
                                              Mathf.Clamp(m_angGun.y, -GUN_POSE_YAW, GUN_POSE_YAW));

        private Transform m_gunBase;
        private Transform m_gunAimTarget;
        private Vector2 m_angGunShown;

        private void SetupGunPose()
        {
            m_gunBase = FindBone("Chopper.Gun");
            var aim = FindBone("Gun");
            m_gunAimTarget = aim && aim.GetComponent<MultiAimConstraint>() ? aim : null;
        }

        private static Vector3 GunAngleDirection(Transform body, Vector2 angles) =>
            body.rotation * Quaternion.Euler(angles.x, angles.y, 0f) * Vector3.forward;

        private Vector3 GunDirection()
        {
            if (m_gunAimTarget && m_gunBase && gunMounts != null && gunMounts.Length > 0 && gunMounts[0])
            {
                Vector3 barrel = gunMounts[0].position - m_gunBase.position;
                if (barrel.sqrMagnitude > 1e-6f) return barrel.normalized;
            }
            return GunAngleDirection(transform, PosedGunAngles);
        }

        private Vector3 GunBasePosition => m_gunBase ? m_gunBase.position : gunMounts[0].position;

        private void UpdateGunPose()
        {
            if (!m_gunAimTarget || !m_gunBase) return;
            m_angGunShown = Vector2.MoveTowards(m_angGunShown, PosedGunAngles, 120f * Time.deltaTime);
            m_gunAimTarget.position = m_gunBase.position + GunAngleDirection(transform, m_angGunShown) * 20f;
        }

        private void BeginGunCharge()
        {
            if (weaponAudioSource != null && chargeUp != null)
            {
                weaponAudioSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                weaponAudioSource.PlayOneShot(chargeUp);
            }
            float flChargeTime = g_helicopter_chargetime.GetFloat();
            float flVariance = flChargeTime * 0.1f;
            m_flChargeTime = Time.time + UnityEngine.Random.Range(flChargeTime - flVariance, flChargeTime + flVariance);
            m_nGunState = GunState.Charging;
        }

        private bool DoGunIdle(Vector3 vGunDir, Vector3 vTargetDir, Vector3 vecFireAtPosition)
        {
            if (m_flNextAttack > Time.time)
                return false;

            if ((vecFireAtPosition - transform.position).sqrMagnitude > MaxFiringDistance * MaxFiringDistance)
                return false;

            float flChargeCone = Mathf.Max(sk_helicopter_firingcone.GetFloat() * 0.5f, 15.0f);
            if (Vector3.Dot(vGunDir, vTargetDir) < Mathf.Cos(flChargeCone * Mathf.Deg2Rad))
                return false;

            BeginGunCharge();
            return true;
        }

        private bool DoGunCharging()
        {
            if (m_flChargeTime > Time.time)
                return false;

            m_nGunState = GunState.Firing;

            int nBurstCount = sk_helicopter_burstcount.GetInt();
            m_nRemainingBursts = UnityEngine.Random.Range(nBurstCount, 2 * nBurstCount + 1);
            m_flIdleTimeDelay = 0.1f * (m_nRemainingBursts - nBurstCount);
            m_nMaxBurstHits = UnityEngine.Random.Range(6, 10);
            m_nBurstHits = 0;
            return true;
        }

        private bool DoGunFiring(Vector3 vBasePos, Vector3 vGunDir)
        {
            m_flGunLoopTarget = 1f;

            if (EnemyIsPlayer)
                ShootAtPlayer(vBasePos, vGunDir);
            else
                ShootAtFacingDirection(vBasePos, vGunDir);

            --m_nRemainingBursts;
            if (m_nRemainingBursts > 0)
                return true;

            m_flGunLoopTarget = 0f;
            float flIdleTime = g_helicopter_idletime.GetFloat();
            float flVariance = flIdleTime * 0.1f;
            m_flNextAttack = Time.time + m_flIdleTimeDelay + UnityEngine.Random.Range(flIdleTime - flVariance, flIdleTime + flVariance);
            m_nGunState = GunState.Idle;
            lastGunTime = Time.time;

            if (MapPath?.Steering != true && currentTarget != null && isAllowedToFireBomb && lastBombRunTime + 30f <= Time.time
                && Vector3.Distance(transform.position, currentTarget.position) <= bombRange
                && UnityEngine.Random.value < bombCrossChance)
                ChangeState(State.Bombing);
            return true;
        }

        private void ShutdownGun()
        {
            m_flGunLoopTarget = 0f;
            if (m_nGunState == GunState.Firing)
                m_flNextAttack = Time.time + UnityEngine.Random.Range(burstCooldownMin, burstCooldownMax);
            m_nGunState = GunState.Idle;
        }

        private Vector3 Spread(Vector3 dir, float sinCone)
        {
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            if (right.sqrMagnitude < 1e-4f) right = transform.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(dir, right);
            float x, y;
            do
            {
                x = UnityEngine.Random.Range(-0.5f, 0.5f) + UnityEngine.Random.Range(-0.5f, 0.5f);
                y = UnityEngine.Random.Range(-0.5f, 0.5f) + UnityEngine.Random.Range(-0.5f, 0.5f);
            } while (x * x + y * y > 1f);
            return (dir + right * (x * sinCone) + up * (y * sinCone)).normalized;
        }

        private void DoMuzzleFlash(Vector3 dir)
        {
            var fx = hl2fx;
            if (fx != null && gunMounts != null && gunMounts.Length > 0 && gunMounts[0] != null)
            {
                fx.ChopperMuzzleFlash(gunMounts[0], dir);
                GPhys.PhysNetwork.NpcParticleRelay.Publish(this, GPhys.PhysNetwork.NpcParticleRelay.ChopperMuzzleKind, gunMounts[0], dir);
            }
            else if (muzzleFlashEffect != null)
                GPhys.PhysNetwork.NpcParticleRelay.Play(this, muzzleFlashEffect);
        }

        private void FireRound(Vector3 vBasePos, Vector3 dir)
        {
            if (!ShootLibrary.Instance || gunMounts == null || gunMounts.Length == 0 || gunMounts[0] == null) return;

            bool bIsPlayer = EnemyIsPlayer;
            float damage = bIsPlayer ? sk_npc_dmg_helicopter_to_plr.GetFloat() : sk_npc_dmg_helicopter.GetFloat();
            var ignore = new List<Transform> { transform };
            if (bIsPlayer && m_nBurstHits >= m_nMaxBurstHits && GorillaTagger.Instance != null)
                ignore.Add(GorillaTagger.Instance.transform);

            float range = Mathf.Max(gunRange, MaxFiringDistance);
            ShootLibrary.Instance.FireShot(ammoType, vBasePos, vBasePos + dir * range, gunMounts[0],
                (t, f, p) =>
                {
                    if (bIsPlayer && t != null && GorillaTagger.Instance != null && t.root == GorillaTagger.Instance.transform.root)
                        ++m_nBurstHits;
                },
                ShootLibrary.Instance.ShotDamageMultiplier(ammoType, damage), ignore);
        }

        private void ShootAtFacingDirection(Vector3 vBasePos, Vector3 vGunDir)
        {
            DoMuzzleFlash(vGunDir);
            float sinCone = SinCone;
            int nShotCount = sk_helicopter_roundsperburst.GetInt();
            for (int i = 0; i < nShotCount; i++)
                FireRound(vBasePos, Spread(vGunDir, sinCone));
        }

        private Vector3 AimCloseToTargetButMiss(Vector3 vecCenter, float flMinDist, float flMaxDist, Vector3 shootOrigin)
        {
            Vector3 vecDirection = vecCenter - shootOrigin;
            float flDist = vecDirection.magnitude;
            if (flDist < 0.001f) return transform.forward;
            vecDirection /= flDist;
            float flRadius = 0.5f + UnityEngine.Random.Range(flMinDist, flMaxDist);
            float flMinRadius = flDist > flRadius ? flDist * flRadius / Mathf.Sqrt(flDist * flDist - flRadius * flRadius) : flRadius;
            Vector3 vecRandomDir = Vector3.ProjectOnPlane(UnityEngine.Random.insideUnitSphere, vecDirection).normalized * flMinRadius;
            return (vecCenter + vecRandomDir - shootOrigin).normalized;
        }

        private void ShootAtPlayer(Vector3 vBasePos, Vector3 vGunDir)
        {
            DoMuzzleFlash(vGunDir);
            Vector3 vecCenter = WorldSpaceCenter(currentTarget);
            FireRound(vBasePos, AimCloseToTargetButMiss(vecCenter, 20f * UNIT, 60f * UNIT, vBasePos));

            float sinCone = SinCone;
            int nDesiredHitCount = (int)(((float)(m_nMaxBurstHits - m_nBurstHits) / Mathf.Max(1, m_nRemainingBursts)) + 0.5f);
            int nPlayerShotCount = 0;
            for (int i = sk_helicopter_roundsperburst.GetInt() - 1; --i >= 0;)
            {
                if (nPlayerShotCount < nDesiredHitCount)
                {
                    Vector3 point = vecCenter + new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), UnityEngine.Random.Range(-0.6f, 0.2f), UnityEngine.Random.Range(-0.25f, 0.25f));
                    FireRound(vBasePos, (point - vBasePos).normalized);
                    ++nPlayerShotCount;
                    continue;
                }
                FireRound(vBasePos, Spread(vGunDir, sinCone));
            }
        }

        private void UpdateLoopVolumes()
        {
            if (m_pGunFiringSound != null)
            {
                if (m_pGunFiringSound.clip != gunSound) m_pGunFiringSound.clip = gunSound;
                m_pGunFiringSound.volume = Mathf.MoveTowards(m_pGunFiringSound.volume, m_flGunLoopTarget, Time.deltaTime / 0.01f);
                if (m_pGunFiringSound.volume > 0f) { if (!m_pGunFiringSound.isPlaying && m_pGunFiringSound.clip != null) m_pGunFiringSound.Play(); }
                else if (m_pGunFiringSound.isPlaying) m_pGunFiringSound.Stop();
            }

            if (m_pRotorBlast != null)
            {
                m_pRotorBlast.volume = Mathf.MoveTowards(m_pRotorBlast.volume, m_flRotorBlastTarget * 0.4f, Time.deltaTime * 0.4f);
                if (m_pRotorBlast.volume > 0f) { if (!m_pRotorBlast.isPlaying && m_pRotorBlast.enabled) m_pRotorBlast.Play(); }
                else if (m_pRotorBlast.isPlaying) m_pRotorBlast.Stop();
            }

            Camera cam = Camera.main;
            if (cam != null && rb != null && rotorAudioSource != null)
            {
                Vector3 dir = (cam.transform.position - transform.position).normalized;
                Vector3 playerVel = GTPlayer.Instance != null && GTPlayer.Instance.playerRigidBody != null ? GTPlayer.Instance.playerRigidBody.velocity : Vector3.zero;
                const float SPEED_OF_SOUND = 13049f * UNIT;
                float velReceiver = Vector3.Dot(playerVel, dir);
                float velTransmitter = -Vector3.Dot(rb.velocity, dir);
                int iPitch = Mathf.Clamp(Mathf.RoundToInt(100f * ((1f - velReceiver / SPEED_OF_SOUND) / (1f + velTransmitter / SPEED_OF_SOUND))), 50, 250);
                rotorAudioSource.pitch = Mathf.Lerp(rotorAudioSource.pitch, iPitch / 100f, 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
        }

        private void UpdateRotorWashSound()
        {
            m_flRotorBlastTarget = 0f;
            if (!Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, BASECHOPPER_WASH_ALTITUDE * UNIT, groundLayer, QueryTriggerInteraction.Ignore))
                return;
            float radius = BASECHOPPER_WASH_RADIUS * UNIT;
            Transform player = GlobalGorillaTransform;
            if (player != null && (player.position - hit.point).sqrMagnitude < radius * radius)
            {
                m_flRotorBlastTarget = 1f;
                return;
            }
            foreach (var col in Physics.OverlapSphere(hit.point, radius, ~0, QueryTriggerInteraction.Ignore))
            {
                var body = col.attachedRigidbody;
                if (body != null && !body.isKinematic && !body.transform.IsChildOf(transform))
                {
                    m_flRotorBlastTarget = 1f;
                    return;
                }
            }
        }

        private void StopLoopingSounds()
        {
            m_flGunLoopTarget = 0f;
            foreach (var src in new[] { rotorAudioSource, m_pRotorBlast, m_pGunFiringSound })
                if (src != null) src.Stop();
        }

        public IEnumerator AttackSequence() => AttackSequence(null);

        private IEnumerator AttackSequence(NpcPossession possession)
        {
            isAttacking = true;
            BeginGunCharge();
            yield return new WaitForSeconds(Mathf.Max(0f, m_flChargeTime - Time.time));
            m_nGunState = GunState.Firing;

            int nBurstCount = sk_helicopter_burstcount.GetInt();
            int bursts = UnityEngine.Random.Range(nBurstCount, 2 * nBurstCount + 1);
            float idleDelay = 0.1f * (bursts - nBurstCount);

            while (!IsDead && bursts-- > 0 && (possession != null
                ? possession.CanContinuePrimaryAttack
                : !isBeingMindControlled && mindControl))
            {
                m_flGunLoopTarget = 1f;
                FireGun();
                yield return new WaitForSeconds(0.1f);
            }

            StartBurstCooldown(idleDelay);
            EndGunFire();
        }

        private void StopAttackSequence()
        {
            StopNamedCoroutine("AttackSequence");
            if (gunneryPossession != null && !IsDead) StartBurstCooldown();
            if (isAttacking || m_flGunLoopTarget > 0f) EndGunFire();
        }

        private void EndGunFire()
        {
            m_flGunLoopTarget = 0f;
            if (m_nGunState != GunState.Idle && (gunneryPossession != null || mindControl || isAttacking))
                m_nGunState = GunState.Idle;
            gunneryPossession = null;
            isAttacking = false;
        }

        public BulletType ammoType = BulletType.AR2;

        protected internal override float PossessedCameraDistance => 16f;

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!rb) return false;
            m_vecTargetPosition = rb.position + input * (sprint ? 22f : 12f);
            m_vecDesiredFaceDir = forward;
            Flight();
            UpdateStabilization();
            UpdateTailAimConstraints();
            return true;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || Time.time < cooldownUntil || !ShootLibrary.Instance ||
                gunMounts == null || gunMounts.Length == 0 || !gunMounts[0]) return false;

            var possession = NpcPossession.Active;
            if (!possession || gunneryPossession == possession) return false;
            if (isAttacking) StopAttackSequence();
            gunneryPossession = possession;
            StartNamedCoroutine("AttackSequence", AttackSequence(possession));
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            FireBomb();
            return true;
        }

        public virtual void FireGun()
        {
            if (gunMounts == null || gunMounts.Length == 0 || gunMounts[0] == null) return;
            Vector3 target = gunneryPossession != null
                ? gunneryPossession.AimPoint(gunneryPossession.PrimaryAimDirection, gunRange)
                : currentTarget && !mindControl ? WorldSpaceCenter(currentTarget) : transform.position + transform.forward * 50f;
            lastGunTime = Time.time;
            Vector3 vBasePos = gunMounts[0].position;
            PoseGunTowardTargetDirection((target - GunBasePosition).normalized);
            ShootAtFacingDirection(vBasePos, (target - vBasePos).normalized);
        }

        public bool isAllowedToFireBomb = true;

        public virtual void FireBomb()
        {
            lastBombTime = Time.time;

            if (bombMounts != null && bombMounts.Length > 0 && bombMounts[0] != null)
            {
                Vector3 bombPosition = bombMounts[0].position;
                if (SourceMapCanTarget != null && !Maps.Source.SourceEntityIO.HelicopterCanBomb(bombPosition)) return;
                Vector3 vecActualVelocity = rb != null ? rb.velocity : Vector3.zero;
                Vector3 vecAcross = Vector3.Cross(vecActualVelocity, Vector3.up);
                vecAcross = vecAcross.sqrMagnitude > 1e-6f ? vecAcross.normalized : transform.right;
                vecAcross *= UnityEngine.Random.Range(10f, 30f) * UNIT;
                vecAcross *= UnityEngine.Random.value < 0.5f ? 1f : -1f;
                if (vecActualVelocity.y > 0f) vecActualVelocity.y = 0f;
                vecActualVelocity += vecAcross;

                GameObject bomb = Plugin.Instance.SpawnHelicopterBomb(bombPosition, Quaternion.identity);
                if (bomb != null)
                {
                    if (bomb.TryGetComponent<ExplosiveObject>(out var bombExplosive)) bombExplosive.ownerNpc = this;
                    if (bomb.TryGetComponent<Rigidbody>(out var bombBody)) bombBody.velocity = vecActualVelocity;
                    m_ownBombs.RemoveAll(b => b == null);
                    m_ownBombs.Add(bomb);
                }

                var drop = PrecacheAsset<AudioClip>("aheli_mine_drop1");
                if (drop != null && weaponAudioSource != null)
                {
                    weaponAudioSource.pitch = UnityEngine.Random.Range(0.9f, 1.15f);
                    weaponAudioSource.PlayOneShot(drop, 0.75f);
                }
            }
        }

        public virtual void UpdateSmokeEffects()
        {
            if (hl2fx != null)
            {
                UpdateHL2SmokeTrails();
                return;
            }
            if (smokeEffects == null) return;

            int newSmokeLevel = Mathf.Min(m_nSmokeTrailCount, smokeEffects.Length);
            if (newSmokeLevel == smokeLevel) return;
            smokeLevel = newSmokeLevel;

            for (int i = 0; i < smokeEffects.Length; i++)
            {
                var effect = smokeEffects[i];
                if (effect == null) continue;
                if (i < smokeLevel) { if (!effect.isPlaying) effect.Play(); }
                else if (effect.isPlaying) effect.Stop();
            }
        }

        private HL2FXLibrary hl2fx => GetType() == typeof(AttackChopper) && HL2FXLibrary.Ready ? HL2FXLibrary.Instance : null;
        private readonly List<HL2FXLibrary.FireTrail> hl2FireTrails = new List<HL2FXLibrary.FireTrail>();
        private readonly List<HL2FXLibrary.SmokeTrail> hl2SmokeTrails = new List<HL2FXLibrary.SmokeTrail>();
        private int hl2TrailCount;

        private void UpdateHL2SmokeTrails()
        {
            if (smokeEffects != null)
                foreach (var effect in smokeEffects)
                    if (effect != null && effect.isPlaying) effect.Stop();

            if (m_nSmokeTrailCount < hl2TrailCount)
                DestroyHL2SmokeTrails();

            var fx = hl2fx;
            while (hl2TrailCount < m_nSmokeTrailCount)
            {
                int n = hl2TrailCount++;
                Transform attachment = smokeEffects != null && smokeEffects.Length > 0 && smokeEffects[n % smokeEffects.Length] != null
                    ? smokeEffects[n % smokeEffects.Length].transform : transform;
                if (n == 0 || n % 2 != 0)
                {
                    var fire = fx.CreateFireTrail(attachment);
                    fire.SetLifetime(-1);
                    hl2FireTrails.Add(fire);
                }
                else
                {
                    var smoke = fx.CreateSmokeTrail(attachment);
                    smoke.spawnRate = 48;
                    smoke.particleLifetime = 0.5f;
                    smoke.startColor = new Color(0.15f, 0.15f, 0.15f);
                    smoke.startSize = 24;
                    smoke.endSize = 80;
                    smoke.spawnRadius = 8;
                    smoke.opacity = 0.2f;
                    smoke.minSpeed = 16;
                    smoke.maxSpeed = 64;
                    smoke.SetLifetime(-1);
                    hl2SmokeTrails.Add(smoke);
                }
            }
        }

        private void DestroyHL2SmokeTrails()
        {
            foreach (var t in hl2FireTrails) t.Remove();
            foreach (var t in hl2SmokeTrails) t.Remove();
            hl2FireTrails.Clear();
            hl2SmokeTrails.Clear();
            hl2TrailCount = 0;
        }

        public virtual void SetRandomPatrolTarget()
        {
            lastPathUpdateTime = Time.time;

            patrolTarget = AirPatrol.PickPoint(transform.position, 2f * pathNodeAdvanceRadius, patrolMaxDistance, hoverHeight, hoverHeight + patrolHeightRange, AirPatrol.DefaultMask, transform, 4f);

            isFollowingPath = false;
            currentPath = null;
            currentPathIndex = 0;
        }

        public virtual void FallbackToSimplePatrol(PathFinder.PathNode endNode)
        {
            if (endNode != null)
                patrolTarget = AirPatrol.ClampToBand(endNode.Position, hoverHeight, hoverHeight + patrolHeightRange, AirPatrol.DefaultMask);
            else
                SetRandomPatrolTarget();

            isFollowingPath = false;
            currentPath = null;
            currentPathIndex = 0;
        }

        public virtual void UpdateCurrentPathTarget()
        {
            if (currentPath == null || currentPathIndex >= currentPath.Count)
            {
                isFollowingPath = false;
                return;
            }
            currentPathTarget = currentPath[currentPathIndex].Position;
        }

        public virtual void UpdatePathFollowing()
        {
            AdvancePatrol();
        }

        public virtual void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || weaponAudioSource == null) return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                weaponAudioSource.PlayOneShot(clip);
        }

        public override string GetCurrentState()
        {
            if (currentState == State.Hunt && m_nGunState != GunState.Idle)
                return m_nGunState == GunState.Charging ? State.Charging.ToString() : State.Firing.ToString();
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        public override bool CanBleed => false;

        public override bool CanTakeDamageOfType(GTHealth.DamageType type) => type == GTHealth.DamageType.Blast;

        public override void TakeDamage(float damage)
        {
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (!PrepareBlastDamage(ref damage, transform.position + UnityEngine.Random.onUnitSphere, type)) return;
            base.TakeDamage(damage, type);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (!PrepareBlastDamage(ref damage, hitPoint, type)) return;
            base.TakeDamage(damage, type, hitPoint, normalHit);
        }

        private bool PrepareBlastDamage(ref float damage, Vector3 damagePos, GTHealth.DamageType type)
        {
            if (isDead || type != GTHealth.DamageType.Blast) return false;

            foreach (var bomb in m_ownBombs)
                if (bomb != null && bomb.TryGetComponent<ExplosiveObject>(out var ex) && ex.hasExploded)
                    return false;

            if (Time.frameCount == m_lastBlastFrame) return false;
            m_lastBlastFrame = Time.frameCount;

            damage = Mathf.Ceil(maxHealth / Mathf.Max(1f, sk_helicopter_num_bombs2.GetFloat()));

            Vector3 damageDir = transform.position - damagePos;
            damageDir = damageDir.sqrMagnitude > 1e-6f ? damageDir.normalized : Vector3.up;
            if (rb != null) rb.velocity += damageDir * (500f * UNIT);
            float flDot = Vector3.Dot(damageDir, transform.right);
            m_flGoalRollDmg = UnityEngine.Random.Range(10f, 30f);
            if (flDot <= 0f) m_flGoalRollDmg *= -1f;

            m_vecLastDamagePos = damagePos;
            return true;
        }

        private bool ShouldTriggerDamageEffect(float prevHealth, int nEffectCount)
        {
            int nPrevRange = (int)((prevHealth / maxHealth) * nEffectCount);
            int nRange = (int)((Mathf.Max(0f, currentHealth) / maxHealth) * nEffectCount);
            return nRange != nPrevRange;
        }

        protected override void OnTakeDamage(float damage)
        {
            base.OnTakeDamage(damage);
            float prevHealth = currentHealth + damage;

            if (ShouldTriggerDamageEffect(prevHealth, MAX_SMOKE_TRAILS) && m_nSmokeTrailCount < MAX_SMOKE_TRAILS)
            {
                m_nSmokeTrailCount++;
                UpdateSmokeEffects();
            }

            if (ShouldTriggerDamageEffect(prevHealth, MAX_EXPLOSIONS))
                MegaBomb(m_vecLastDamagePos);
        }

        public IEnumerator ScheduleDamageExplosion(float delay)
        {
            yield return new WaitForSeconds(delay);

            if (isDead || boxColliders == null || boxColliders.Count == 0)
                yield break;

            var box = boxColliders[UnityEngine.Random.Range(0, boxColliders.Count)];
            if (box == null) yield break;

            Vector3 center = box.transform.TransformPoint(box.center);
            Vector3 offset = UnityEngine.Random.insideUnitSphere * 2f;
            Vector3 explosionPos = center + offset;

            if (ExplosionLibrary.Instance != null)
                ExplosionLibrary.Instance.Explode("VisualDefault", explosionPos);
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            StopNamedCoroutine("RotorSounds");
            StopAttackSequence();
            m_nGunState = GunState.Idle;
            StopLoopingSounds();

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 0.8f;
                rb.angularDrag = 0.5f;
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * 100f, ForceMode.Impulse);
            }

            SourceShotDown?.Invoke();
            var crash = SourceMapCanTarget != null ? Maps.Source.SourceEntityIO.HelicopterCrashTarget() : null;
            if (crash != null && rb != null)
            {
                rb.useGravity = false;
                StartNamedCoroutine("DeathSequence", FlyToCrash(crash));
                return;
            }
            FinishDeath();
        }

        internal System.Action SourceShotDown;

        private IEnumerator FlyToCrash(Maps.Source.SourceEntityIO.CrashTarget crash)
        {
            float until = Time.time + 30f, nextThink = 0f;
            while (rb != null && Time.time < until && crash.Usable)
            {
                m_vecTargetPosition = desiredPosition = crash.Position;
                UpdateFacingDirection(crash.Position, true);
                Flight();
                UpdateStabilization();
                transform.Rotate(Vector3.up, 200f * Time.deltaTime, Space.World);
                m_localAngles.y = AngleNormalize(transform.eulerAngles.y);
                if (Time.time >= nextThink)
                {
                    nextThink = Time.time + .1f;
                    if (UnityEngine.Random.Range(0, 5) == 0)
                    {
                        Vector3 at = WorldSpaceCenter() + UnityEngine.Random.insideUnitSphere * (90f * HU);
                        MegaBomb(at);
                        CreateChunk(at, rb.linearVelocity);
                    }
                }
                if ((crash.Position - WorldSpaceCenter()).sqrMagnitude < 200f * HU * (200f * HU)) break;
                yield return null;
            }
            crash.Crashed();
            FinishDeath();
        }

        // the bang from CNPC_AttackHelicopter::ExplodeAndThrowChunk
        private static void MegaBomb(Vector3 at)
        {
            if (ExplosionLibrary.Instance != null) ExplosionLibrary.Instance.Explode("VisualMegaBomb", at);
            GlobalEffects.ScreenEffects.Instance?.INTERN_SCREENSHAKE(at, 25f, 150f, 1f, 750f * HU, false);
        }

        private void FinishDeath()
        {
            if (rb != null) rb.useGravity = true;
            if (ExplosionLibrary.Instance != null)
                ExplosionLibrary.Instance.Explode("VisualGunship", transform);

            if (GetType() == typeof(AttackChopper) && HL2Props.Has(HL2Props.ChopperBody))
            {
                BecomeChunks();
                var explode = PrecacheAsset<AudioClip>("gunship_explode2");
                if (explode) AudioSource.PlayClipAtPoint(explode, transform.position);
                DestroyHL2SmokeTrails();
                foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
                foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
                if (rb) rb.isKinematic = true;
                Destroy(gameObject, 0.1f);
                return;
            }

            StartNamedCoroutine("DeathSequence", DeathSequence());
        }

        private const float HU = HL2Props.HU;

        private void BecomeChunks()
        {
            Quaternion angles = transform.rotation;
            Vector3 forward = transform.forward, up = transform.up, right = transform.right;
            Vector3 velocity = Vector3.ClampMagnitude(rb ? rb.linearVelocity : Vector3.zero, CHOPPER_MAX_SPEED * HU);
            Vector3 origin = transform.position;

            var pieces = new List<GameObject>();
            var body = HelicopterChunk.Create(HL2Props.ChopperBody, origin, angles, velocity, 450f, null);
            if (body) pieces.Add(body.gameObject);
            pieces.Add(CreateChunk(origin, velocity));
            Vector3 pos = origin + forward * (100f * HU) + up * (-38f * HU);
            pieces.Add(HelicopterChunk.Create(HL2Props.ChopperCockpit, pos, angles, velocity + right * (-800f * HU), 150f, body)?.gameObject);
            pieces.Add(CreateChunk(pos, velocity));
            pos = origin + forward * (-175f * HU);
            pieces.Add(HelicopterChunk.Create(HL2Props.ChopperTail, pos, angles, velocity + right * (800f * HU), 100f, body)?.gameObject);
            pieces.Add(CreateChunk(pos, velocity));

            var colliders = new List<Collider>();
            foreach (var piece in pieces) if (piece) colliders.AddRange(piece.GetComponentsInChildren<Collider>());
            for (int i = 0; i < colliders.Count; i++)
                for (int j = i + 1; j < colliders.Count; j++)
                    if (colliders[i].attachedRigidbody != colliders[j].attachedRigidbody)
                        Physics.IgnoreCollision(colliders[i], colliders[j]);
        }

        private GameObject CreateChunk(Vector3 position, Vector3 chopperVelocity)
        {
            string model = HL2Props.ChopperChunks[UnityEngine.Random.Range(0, HL2Props.ChopperChunks.Length)];
            var chunk = HL2Props.Spawn(model, position, UnityEngine.Random.rotation, 20f, debris: true);
            if (!chunk) return null;
            HL2Props.MakeDebris(chunk);
            Vector3 dir = Quaternion.Euler(UnityEngine.Random.Range(-70f, 20f), UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward;
            var body = chunk.GetComponent<Rigidbody>();
            body.linearVelocity = dir * (UnityEngine.Random.Range(550f, 800f) * HU) + chopperVelocity;
            body.angularVelocity = UnityEngine.Random.insideUnitSphere * (180f * Mathf.Deg2Rad);
            chunk.AddComponent<HL2Props.HL2Gib>().lifetime = 5f;
            if (HL2FXLibrary.Ready)
            {
                var fire = HL2FXLibrary.Instance.CreateFireTrail(chunk.transform);
                fire.SetLifetime(5f);
            }
            return chunk;
        }

        public sealed class HelicopterChunk : MonoBehaviour
        {
            public HelicopterChunk master;
            private HL2FXLibrary.SmokeTrail smoke;
            private bool landed;

            public static HelicopterChunk Create(string model, Vector3 position, Quaternion angles, Vector3 velocity, float mass, HelicopterChunk master)
            {
                var obj = HL2Props.Spawn(model, position, angles, mass, debris: true);
                if (!obj) return null;
                var body = obj.GetComponent<Rigidbody>();
                body.linearVelocity = velocity;
                body.angularVelocity = Vector3.zero;
                var chunk = obj.AddComponent<HelicopterChunk>();
                chunk.master = master;
                if (HL2FXLibrary.Ready)
                {
                    var smoke = chunk.smoke = HL2FXLibrary.Instance.CreateSmokeTrail(obj.transform);
                    smoke.spawnRate = 4;
                    smoke.particleLifetime = 2f;
                    smoke.startColor = new Color(0.7f, 0.7f, 0.7f);
                    smoke.startSize = 32;
                    smoke.endSize = 64;
                    smoke.spawnRadius = 8;
                    smoke.minSpeed = 0;
                    smoke.maxSpeed = 8;
                    smoke.opacity = 0.35f;
                    smoke.SetLifetime(-1);
                }
                chunk.StartCoroutine(chunk.FallThink());
                return chunk;
            }

            private IEnumerator FallThink()
            {
                yield return new WaitForSeconds(0.1f);
                while (!landed)
                {
                    if (UnityEngine.Random.Range(0, 9) == 0 && ExplosionLibrary.Instance != null)
                        ExplosionLibrary.Instance.Explode("VisualMegaBomb",
                            transform.position + new Vector3(UnityEngine.Random.Range(-64f, 64f), UnityEngine.Random.Range(-64f, 64f), UnityEngine.Random.Range(-64f, 64f)) * HU);
                    yield return new WaitForSeconds(0.1f);
                }
                yield return new WaitForSeconds(60f);
                yield return HL2Props.FadeOut(this, gameObject);
            }

            private void OnCollisionEnter(Collision collision)
            {
                if (landed) return;
                var other = collision.collider;
                if (other.attachedRigidbody && !other.attachedRigidbody.isKinematic) return;
                if (other.GetComponentInParent<GNPC>() || other.transform.root == GorillaTagger.Instance?.transform.root) return;
                CollisionCallback();
                landed = true;
            }

            private void CollisionCallback()
            {
                if (landed) return;
                landed = true;
                if (master) return;
                if (ExplosionLibrary.Instance != null) ExplosionLibrary.Instance.Explode("VisualDefault", transform.position);
            }

            private void OnDestroy() => smoke?.Remove();
        }

        public virtual void OnDestroy()
        {
            Destroy(RotorWash);
            DestroyHL2SmokeTrails();
        }

        public IEnumerator DeathSequence()
        {
            float deathTime = 0f;
            bool landed = false;

            while (deathTime < 10f)
            {
                if (!landed && Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 3f, groundLayer, QueryTriggerInteraction.Ignore)
                    && !hit.collider.transform.IsChildOf(transform))
                {
                    landed = true;
                    if (ExplosionLibrary.Instance != null)
                        ExplosionLibrary.Instance.Explode("VisualDefault", hit.point);
                }

                deathTime += Time.deltaTime;
                yield return null;
            }

            Destroy(gameObject, 0.1f);
        }

        public Transform FindBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name == name)
                    return current;

                for (int i = 0; i < current.childCount; i++)
                {
                    stack.Push(current.GetChild(i));
                }
            }
            return null;
        }

        public class CBaseHeliBomb : MonoBehaviour
        {
            public const float BOMB_RAMP_SOUND_TIME = 1.0f;
            public AudioSource audioSource;
            public float BOMB_SPAWN_TIME = 0f;
            public float BOMB_LIFETIME = 2.5f;
            public bool isActive = false;
            public Renderer bombRenderer;

            public Coroutine bombFlicker;

            public virtual void Start()
            {
                bombRenderer = GetComponentInChildren<Renderer>();
                BOMB_SPAWN_TIME = Time.time;
                audioSource = getFirstLoopingSourceOnMe();
            }

            public virtual void BecomeActive()
            {
                if (isActive) return;
                isActive = true;
                BOMB_SPAWN_TIME = Time.time;
                StartCoroutine(BombLifecycle());
            }

            public AudioSource getFirstLoopingSourceOnMe()
            {
                var sources = gameObject.SplitEmitters();
                for (int i = 0; i < sources.Length; i++)
                {
                    if (sources[i].isPlaying && sources[i].loop)
                        return sources[i];
                }
                return null;
            }

            public virtual void OnTriggerEnter(Collider other)
            {
                if (other.GetComponent<AttackChopper>() != null)
                {
                    return;
                }
                if (other.GetComponent<GNPC>() != null || other.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GetComponent<ExplosiveObject>()?.Explode();
                    Destroy(gameObject);
                }
            }

            public virtual void OnCollisionEnter(Collision collision)
            {
                if(collision.gameObject.GetComponent<AttackChopper>() != null)
                {
                    return;
                }
                BecomeActive();
                if (collision.gameObject.GetComponent<GNPC>() != null || collision.gameObject.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GetComponent<ExplosiveObject>()?.Explode();
                    Destroy(gameObject);
                }
            }

            public IEnumerator BombLifecycle()
            {
                yield return new WaitForSeconds(BOMB_LIFETIME - BOMB_RAMP_SOUND_TIME);

                float rampEnd = Time.time + BOMB_RAMP_SOUND_TIME;
                float startPitch = audioSource != null ? audioSource.pitch : 1f;
                while (Time.time < rampEnd)
                {
                    if (audioSource != null)
                        audioSource.pitch = Mathf.Lerp(startPitch, 1.4f, 1f - (rampEnd - Time.time) / BOMB_RAMP_SOUND_TIME);
                    yield return null;
                }

                var explosive = GetComponent<ExplosiveObject>();
                if (explosive != null && !explosive.hasExploded)
                    explosive.Explode();
                Destroy(gameObject);
            }

            public virtual void Update()
            {
                if (isActive) FlickerMaterial();
            }

            public virtual void FlickerMaterial()
            {
                if (bombFlicker != null) return;
                bombFlicker = StartCoroutine(FlickerMaterial_IE());
            }

            public IEnumerator FlickerMaterial_IE()
            {
                float endTime = BOMB_SPAWN_TIME + Mathf.Max(0.0f, BOMB_LIFETIME);
                float blinkStart = endTime - 2.0f;
                float fastBlinkStart = endTime - 1.0f;

                if (blinkStart < Time.time)
                    blinkStart = Time.time;

                float timeToSlowStart = blinkStart - Time.time;
                if (timeToSlowStart > 0f)
                    yield return new WaitForSeconds(timeToSlowStart);

                bool isOn = false;

                while (Time.time < endTime && this != null)
                {
                    isOn = !isOn;
                    bombRenderer.material.mainTexture = isOn ? Plugin.Instance.BombOn : Plugin.Instance.BombOff;

                    float interval = (Time.time >= fastBlinkStart) ? 0.1f : 0.2f;

                    float remaining = endTime - Time.time;
                    if (remaining <= 0f) break;
                    if (remaining < interval)
                        interval = remaining;

                    yield return new WaitForSeconds(interval);
                }

                if (bombRenderer != null)
                    bombRenderer.material.mainTexture = Plugin.Instance.BombOff;

                bombFlicker = null;
            }
        }
    }
}
