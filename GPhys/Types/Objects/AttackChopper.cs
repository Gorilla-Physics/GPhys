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
                if (sequenceCompleted)
                {
                    chopper.overrideTargetPosition = false;
                    chopper.overrideFaceDirection = false;
                    chopper.currentTarget = GlobalGorillaTransform;
                } return;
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

        public const float UNIT = 0.048f;  // ~2.5x the original 0.019; scales Source velocity into Unity space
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
        public float pathNodeAdvanceRadius = 20f;   // how close to a node before we skip to the next
        public float pathStaleTimeout = 15f;        // force a new path after this many seconds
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

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 5600f;
            isDangerous = true;
            isMachineryOrPowerful = true;

            base.Start();

            InitializeComponents();
            SetupWeaponMounts();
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

            rotorAudioSource = GetComponent<AudioSource>();
            if (rotorAudioSource == null)
                rotorAudioSource = gameObject.AddComponent<AudioSource>();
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

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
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

            base.Update();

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

            // Advance the patrol every frame, in every state — the chopper never stops moving.
            AdvancePatrol();

            if (!debugMovement && !overrideTargetPosition)
            {
                if (isBombing)
                    m_vecTargetPosition = bombingDestination;
                else
                    m_vecTargetPosition = GetPatrolPosition();
            }
            else if (overrideTargetPosition)
            {
                m_vecTargetPosition = overridePosition;
            }

            if (overrideFaceDirection)
                UpdateFacingDirection(overrideFaceDir, true);
            else if (isBombing)
                UpdateFacingDirection(bombingDestination, true);
            else if (currentTarget == null)
                UpdateFacingDirection(m_vecTargetPosition, true);
            else
                UpdateFacingDirection(currentTarget.position, true);

            Flight();
        }

        /// Returns the world position the chopper should fly toward right now.
        public Vector3 GetPatrolPosition()
        {
            return patrolTarget;
        }

        /// Fly toward the current random air node. When close, pick a new one.
        public virtual void AdvancePatrol()
        {
            float dist = Vector3.Distance(transform.position, patrolTarget);
            if (dist < pathNodeAdvanceRadius)
                SetRandomPatrolTarget();
        }

        public virtual void FixedUpdate()
        {
            if (isDead || rb == null) return;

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

            // Always fly at the no-target speed, even while charging/firing/hunting.
            float maxSpeed = CHOPPER_MAX_SPEED;
            float accelRate = CHOPPER_ACCEL_RATE;

            Vector3 origin_src = transform.position / UNIT;
            Vector3 vel_src = rb.velocity / UNIT;
            Vector3 desired_src = m_vecTargetPosition / UNIT;

            float flCurrentSpeed = vel_src.magnitude;
            float flDist = Mathf.Min(flCurrentSpeed + accelRate, maxSpeed);

            Vector3 deltaPos = ComputeActualTargetPosition_Source(desired_src, origin_src, flDist, 1.0f, true);
            deltaPos -= origin_src;

            Vector3 accel;
            accel.x = 2.0f * (deltaPos.x - vel_src.x);
            accel.z = 2.0f * (deltaPos.z - vel_src.z);
            accel.y = 2.0f * (deltaPos.y - vel_src.y) + HELICOPTER_GRAVITY;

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

            rb.velocity += vecImpulse * UNIT;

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
            const float bombInterval = 0.7f;

            float startTime = Time.time;
            float lastBombTime = Time.time - bombInterval;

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

            while (isBombing)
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

                if (Time.time - lastBombTime >= bombInterval)
                {
                    FireBomb();
                    lastBombTime = Time.time;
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
                if (npc == null || npc.IsDead || npc.IsCombine) continue;

                 if (npc.NpcClass != "Combine")
                    sharedPotentialTargets.Add(npc.transform);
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
                if (target == null) continue;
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
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else if (Time.time >= cooldownUntil && Vector3.Distance(transform.position, currentTarget.position) <= attackRange && UnityEngine.Random.RandomRange(0, ChopperChanceBomb) != UnityEngine.Random.RandomRange(0, ChopperChanceBomb))
                        newState = State.Charging;
                    else if (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= bombRange && isAllowedToFireBomb && !(lastBombRunTime + 30f > Time.time))
                        newState = State.Bombing;
                    break;

                case State.Charging:
                    if (currentTarget == null)
                        newState = State.Hunt;
                    else if (timeSinceStateChange > chargeTime)
                        newState = State.Firing;
                    break;

                case State.Firing:
                    if (currentTarget == null)
                        newState = State.Hunt;
                    else if (!isAttacking)
                    {
                        cooldownUntil = Time.time + UnityEngine.Random.Range(burstCooldownMin, burstCooldownMax);
                        bool canBomb = isAllowedToFireBomb && lastBombRunTime + 30f <= Time.time;
                        newState = canBomb && UnityEngine.Random.value < bombCrossChance ? State.Bombing : State.Hunt;
                    }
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

            StopNamedCoroutine("AttackSequence");

            if (weaponAudioSource != null && weaponAudioSource.isPlaying && weaponAudioSource.loop)
            {
                weaponAudioSource.loop = false;
                weaponAudioSource.Stop();
            }
            isAttacking = false;

            currentState = newState;
            lastStateChangeTime = Time.time;

            switch (newState)
            {
                case State.Patrol:
                    SetRandomPatrolTarget();
                    break;

                case State.Charging:
                    chargeStartTime = Time.time;
                    break;

                case State.Firing:
                    StartNamedCoroutine("AttackSequence", AttackSequence());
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

        public float burstCooldownMin = 2f;
        public float burstCooldownMax = 4f;
        public float bombCrossChance = 0.5f;
        public float bombCrossOverDistance = 60f;
        public float bombAltitudeAboveTarget = 9f;

        float cooldownUntil = -100f;

        float GetFireDuration() => gunSound != null ? gunSound.length : 1.94f;

        public IEnumerator AttackSequence()
        {
            isAttacking = true;

            if (chargeUp != null && weaponAudioSource != null)
            {
                weaponAudioSource.PlayOneShot(chargeUp);
            }

            yield return new WaitForSeconds(1.59f);

            float burstEndTime = Time.time + GetFireDuration() * 4f;

            while (mindControl || (currentState == State.Firing && currentTarget != null && Time.time < burstEndTime))
            {
                if (gunSound != null && weaponAudioSource != null && !weaponAudioSource.isPlaying)
                {
                    weaponAudioSource.clip = gunSound;
                    weaponAudioSource.loop = true;
                    weaponAudioSource.Play();
                }
                FireGun();

                yield return new WaitForSeconds(gunFireRate);
            }

            if (weaponAudioSource != null)
            {
                weaponAudioSource.loop = false;
                weaponAudioSource.Stop();
            }

            isAttacking = false;
        }

        public BulletType ammoType = BulletType.AR2;

        public virtual void FireGun()
        {
            lastGunTime = Time.time;

            Vector3 targetPos =  (currentTarget != null && !mindControl) ? currentTarget.position : transform.position + transform.forward * 50f;

            if (gunMounts.Length > 0 && gunMounts[0] != null)
            {
                Vector3 gunPosition = gunMounts[0].position;
                Vector3 toTarget = (targetPos - gunPosition).normalized;

                int bulletsPerShot = 6;
                float coneAngle = 4f;

                for (int i = 0; i < bulletsPerShot; i++)
                {
                    float angle = UnityEngine.Random.Range(-coneAngle * 0.5f, coneAngle * 0.5f);
                    Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);
                    Vector3 coneDir = rot * toTarget;

                    float vAngle = UnityEngine.Random.Range(-coneAngle * 0.25f, coneAngle * 0.25f);
                    rot = Quaternion.AngleAxis(vAngle, Vector3.right);
                    coneDir = rot * coneDir;

                    coneDir.Normalize();
                    Vector3 endPosition = gunPosition + coneDir * gunRange;

                    ShootLibrary.Instance.FireShot(
                        ammoType,
                        gunPosition,
                        endPosition,
                        gunMounts[0],
                        null,
                        1,
                        new List<Transform>() { this.transform }
                    );
                }

                if (muzzleFlashEffect != null)
                    muzzleFlashEffect.Play();
            }
        }

        public bool isAllowedToFireBomb = true;

        public virtual void FireBomb()
        {
            lastBombTime = Time.time;

            if (bombMounts.Length > 0 && bombMounts[0] != null)
            {
                Vector3 bombPosition = bombMounts[0].position;

                GameObject bomb = Plugin.Instance.SpawnHelicopterBomb(bombPosition, Quaternion.identity);
            }
        }

        public virtual void UpdateSmokeEffects()
        {
            if (smokeEffects == null) return;

            float healthPercentage = GetHealthPercentage();
            int newSmokeLevel = 0;

            if (healthPercentage < 0.25f)
                newSmokeLevel = 2;
            else if (healthPercentage < 0.5f)
                newSmokeLevel = 1;

            if (newSmokeLevel != smokeLevel)
            {
                smokeLevel = newSmokeLevel;

                for (int i = 0; i < smokeEffects.Length; i++)
                {
                    var effect = smokeEffects[i];
                    if (effect == null) continue;

                    if (i < smokeLevel)
                    {
                        if (!effect.isPlaying)
                        {
                            int explosionCount = 2;
                            for (int s = 0; s < explosionCount; s++)
                            {
                                float delay = UnityEngine.Random.Range(1f, 8f);
                                StartCoroutine(ScheduleDamageExplosion(delay));
                            }
                            effect.Play();
                        }
                    }
                    else
                    {
                        if (effect.isPlaying)
                            effect.Stop();
                    }
                }
            }
        }

        public virtual void SetRandomPatrolTarget()
        {
            lastPathUpdateTime = Time.time;

            // Just pick a random air node and fly straight to it. No pathfinding needed.
            var node = PathFinder.GetRandomAirNode(transform.position.y);
            if (node != null)
                patrolTarget = node.Position;
            else
                patrolTarget = transform.position + new Vector3(0f, hoverHeight, 60f);

            isFollowingPath = false;
            currentPath = null;
            currentPathIndex = 0;
        }

        public virtual void FallbackToSimplePatrol(PathFinder.PathNode endNode)
        {
            if (endNode != null)
                patrolTarget = endNode.Position;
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

        // Legacy — kept so nothing breaks, but AdvancePatrol() is the real driver now.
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
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        public override void TakeDamage(float damage)
        {
            if (UnityEngine.Random.value < 0.3f && currentState != State.Evade && currentState != State.MindControlled)
            {
                ChangeState(State.Evade);
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            base.OnTakeDamage(damage);

            if (UnityEngine.Random.value < 0.2f)
            {
                PlaySound(alertSounds);
            }
            if (GetHealthPercentage() < 0.75f)
            {
                int explosionCount = Mathf.Clamp(Mathf.CeilToInt((1f - GetHealthPercentage()) * 3f), 1, 3);
                for (int i = 0; i < explosionCount; i++)
                {
                    float delay = UnityEngine.Random.Range(1f, 8f);
                    StartCoroutine(ScheduleDamageExplosion(delay));
                }
            }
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
            StopNamedCoroutine("AttackSequence");

            if (rotorAudioSource != null)
                rotorAudioSource.Stop();

            if (smokeEffects != null)
            {
                foreach (var smoke in smokeEffects)
                {
                    if (smoke != null)
                        smoke.Stop();
                }
            }

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 0.8f;
                rb.angularDrag = 0.5f;
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * 100f, ForceMode.Impulse);
            }

            PlaySound(deathSounds);

            StartNamedCoroutine("DeathSequence", DeathSequence());
        }

        public virtual void OnDestroy()
        {
            Destroy(RotorWash);
        }

        public IEnumerator DeathSequence()
        {
            float deathTime = 0f;

            while (deathTime < 10f)
            {
                if (UnityEngine.Random.value < 0.1f)
                {
                    Vector3 explosionPos = transform.position + UnityEngine.Random.insideUnitSphere * 5f;
                    ExplosionLibrary.Instance.Explode("VisualGunship", this.transform);
                }

                deathTime += Time.deltaTime;
                yield return null;
            }

            Vector3 finalExplosionPos = transform.position;
            Collider[] nearby = Physics.OverlapSphere(finalExplosionPos, 15f);
            foreach (var collider in nearby)
            {
                if (collider.GetComponent<GNPC>() != null)
                {
                    collider.GetComponent<GNPC>().TakeDamage(200f, "Exploded");
                }
                else if (collider.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(100f, GTHealth.DamageType.Blast, "Exploded");
                }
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
            public const float BOMB_RAMP_SOUND_TIME = 5.5f;
            public AudioSource audioSource;
            public float BOMB_SPAWN_TIME = 0f;
            public float BOMB_LIFETIME = 3f;
            public Renderer bombRenderer;

            public Coroutine bombFlicker;

            public virtual void Start()
            {
                bombRenderer = GetComponentInChildren<Renderer>();
                BOMB_SPAWN_TIME = Time.time;
                audioSource = getFirstLoopingSourceOnMe();
                StartCoroutine(BombLifecycle());
            }

            public AudioSource getFirstLoopingSourceOnMe()
            {
                List<AudioSource> sources = new List<AudioSource>(GetComponents<AudioSource>());
                for (int i = 0; i < sources.Count; i++)
                {
                    if (sources[i].isPlaying && sources[i].loop)
                        return sources[i];
                }
                return null;
            }

            // if we touch the player or an NPC just blow up instantly
            public virtual void OnTriggerEnter(Collider other)
            {
                // lets make sure we arent a chopper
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
                // lets make sure we arent a chopper
                if(collision.gameObject.GetComponent<AttackChopper>() != null)
                {
                    return;
                }
                if (collision.gameObject.GetComponent<GNPC>() != null || collision.gameObject.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GetComponent<ExplosiveObject>()?.Explode();
                    Destroy(gameObject);
                }
            }

            public IEnumerator BombLifecycle()
            {
                yield return new WaitForSeconds(BOMB_RAMP_SOUND_TIME);

                while (this.gameObject != null)
                {
                    if (audioSource != null)
                    {
                        audioSource.SoundChangePitch(140f, Time.deltaTime);
                    }

                    yield return null;
                }

                Destroy(gameObject);
            }

            public virtual void Update()
            {
                FlickerMaterial();
            }

            public virtual void FlickerMaterial()
            {
                if (bombFlicker != null) return;
                bombFlicker = StartCoroutine(FlickerMaterial_IE());
            }

            public IEnumerator FlickerMaterial_IE()
            {
                yield return new WaitForSeconds(BOMB_RAMP_SOUND_TIME);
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
