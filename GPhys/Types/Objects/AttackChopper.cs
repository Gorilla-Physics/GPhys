// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
            public GameObject secondObjectPoint; // we bomb during this one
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
                // wait until the distance to the first point is less than 10, then set firstPointReached to true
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
                // stop it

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
                // try get collider
                Collider col = GetComponent<Collider>();
                // try get bounds
                if (col != null)
                {
                    Bounds = col.bounds;
                }
                else
                {
                    Bounds = new Bounds(transform.position, Vector3.one * 5f);
                }
                // we're allowed to remove the collider if not null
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
            public bool ignoreBomb = false; // does the opposite where the chopper cant bomb no matter what 
            public bool used = false; // if true, the chopper will ignore this area for bombing, but it will still try to go into it if it's the best position for attacking with guns
            public bool comeBackAfterSeconds = false; // if true, the chopper will try to come back to this area after leaving it for bombing, even if it has a better position for guns, for a certain amount of seconds
            public float comeBackTime = 10f; // how many seconds the chopper will try to come back to this area after leaving it for bombing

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

        public const float CHOPPER_MAX_SPEED = 50f;
        public const float CHOPPER_MAX_FIRING_SPEED = 30f;
        public const float CHOPPER_ACCEL_RATE = 30f;
        public const float HELICOPTER_GRAVITY = 20f;
        public const float HELICOPTER_DT = 0.1f;
        public const float HELICOPTER_FORCE_BLEND = 0.8f;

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

        // Path following variables
        public List<PathFinder.PathNode> currentPath;
        public int currentPathIndex = 0;
        public Vector3 currentPathTarget;
        public float pathPointSmoothingDistance = 8f;
        public float pathPointMinDistance = 3f;
        public bool isFollowingPath = false;
        public float lastPathUpdateTime = -100f;
        public float pathUpdateInterval = 2f;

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
            rb.mass = 3f;
            rb.drag = 0.3f;
            rb.angularDrag = 2f;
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
                //Vector3 force = direction * mindControlSpeed * rb.mass;
                //rb.AddForce(force, ForceMode.Force);
                m_vecTargetPosition = mindControlTargetPosition + direction * 12f;
                //VisualDebug.Instance.DrawSphere("gay", m_vecTargetPosition, 1f, Color.cyan, 0.1f);
            }
            else
            {
                m_vecTargetPosition = transform.position;
            }

            float accelRate = acceleration * 0.7f;
            Vector3 accel;

            ComputeVelocity(m_vecTargetPosition, out accel);
            ComputeAngularVelocity(accel, m_vecDesiredFaceDir);

            // Make chopper face AWAY from camera (180 degrees opposite)
            if (mindControlCamera != null)
            {
                float targetYaw = cameraYaw + 180f; // Add 180 degrees to face away from camera
                float currentYaw = transform.eulerAngles.y;
                float angleDifference = Mathf.DeltaAngle(currentYaw, targetYaw);

                float rotationSpeed = Mathf.Clamp(angleDifference * 2f, -turnSpeed, turnSpeed);
                Vector3 currentAngularVelocity = rb.angularVelocity;
                currentAngularVelocity.y = rotationSpeed * Mathf.Deg2Rad;
                rb.angularVelocity = currentAngularVelocity;

                UpdateFacingDirection(this.transform.position + mindControlCamera.transform.forward * 6f, true);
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
                // ui where you can set the target position, play with the pitch and bank stuff, etc.
                // this is NOT a debbugger but rather an inspector
                // 2 pages, 1 for values, and one for debug visualizations (like showing the target position, desired face dir, etc.)
                // ai is normally disabled when this is open, so you can freely move the target position around and see how the chopper reacts to it without the ai trying to change it back
                int w = 300;
                int h = 25;
                // make a gui window
                GUILayout.BeginArea(new Rect(10, 10, w + 20, (h + 5) * 10 + 30));
                switch(currentPage)
                {
                    case 0:
                        GUILayout.Label("Debug Movement - Values");
                        hoverHeight = GUILayout.HorizontalSlider(hoverHeight, 0f, 50f);
                        GUILayout.Label($"Hover Height: {hoverHeight:F1}");
                        GUILayout.Space(10);
                        // stablization 
                        allowUpdateStabilization = GUILayout.Toggle(allowUpdateStabilization, "Allow Stabilization");
                        if (!allowUpdateStabilization)
                        {
                            overrideTargetBankAngle = GUILayout.HorizontalSlider(overrideTargetBankAngle, -maxBankAngle, maxBankAngle);
                            overrideTargetPitchAngle = GUILayout.HorizontalSlider(overrideTargetPitchAngle, -maxPitchAngle, maxPitchAngle);
                            GUILayout.Label($"Override Bank Angle: {overrideTargetBankAngle:F1}");
                            GUILayout.Label($"Override Pitch Angle: {overrideTargetPitchAngle:F1}");
                        }
                        // m_vecTargetPosition
                        // not implemented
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

            if (!debugMovement && !overrideTargetPosition)
            {
                if (isBombing)
                {
                    m_vecTargetPosition = bombingDestination;
                }
                else
                {
                    if (currentTarget != null)
                    {
                        m_vecTargetPosition = GetDesiredHoverPosition();
                    }
                    else
                    {
                        m_vecTargetPosition = patrolTarget;
                    }
                }
            }
            else
            {
                if (overrideTargetPosition)
                {
                    m_vecTargetPosition = overridePosition;
                }
            }
            float MaxSpeed = maxSpeed;
            float accelRate = acceleration * 0.7f;

            Vector3 vecTargetPosition = ComputeActualTargetPosition(MaxSpeed, 1.2f, true);
            Vector3 desiredFaceDir = !overrideFaceDirection ? isBombing ? ComputeActualTargetPosition(bombingDestination, MaxSpeed, 1.2f, true) : currentTarget != null
                ? isCloseTo
                    ? ComputeActualTargetPosition(currentTarget.transform.position, MaxSpeed, 1.2f, true)
                    : vecTargetPosition
                : vecTargetPosition : overrideFaceDir;

            Vector3 accel;
            UpdateFacingDirection(desiredFaceDir, isCloseTo);
            ComputeVelocity(vecTargetPosition, out accel);
            ComputeAngularVelocity(accel, m_vecDesiredFaceDir);
            Flight();
        }

        public virtual void FixedUpdate()
        {
            if (isDead || rb == null) return;

            // Update camera position with smoothing in FixedUpdate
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
            Vector3 currentPosition = transform.position;
            Vector3 movementVector = currentPosition - previousPosition;

            float targetBankAngle = allowUpdateStabilization ? 0f : overrideTargetBankAngle;
            float targetPitchAngle = allowUpdateStabilization ? 0f : overrideTargetPitchAngle;

            if (allowUpdateStabilization)
            {
                if (movementVector.magnitude > 0.01f)
                {
                    Vector3 movementDirection = movementVector.normalized;
                    Vector3 rightDirection = transform.right;
                    Vector3 forwardDirection = transform.forward;

                    float sidewaysMovement = Vector3.Dot(movementDirection, rightDirection);
                    float forwardMovement = Vector3.Dot(movementDirection, forwardDirection);
                    Vector3 toTarget = m_vecTargetPosition - transform.position;
                    toTarget.y = 0f;
                    float flatDistToTarget = toTarget.magnitude;

                    float forwardSpeed = Vector3.Dot(rb.velocity, forwardDirection);

                    // Check if target is behind us and we're moving too fast
                    bool targetBehind = false;
                    if (currentTarget != null)
                    {
                        Vector3 toTargetNormalized = toTarget.normalized;
                        float dotProduct = Vector3.Dot(forwardDirection, toTargetNormalized);
                        targetBehind = dotProduct < -0.3f && forwardSpeed > cruiseSpeed * 1.5f;
                    }

                    if (!isBraking && !targetBehind)
                    {
                        if (forwardMovement > 0.1f)
                            referencePitchAngle = maxPitchAngle * forwardMovement;
                        else if (forwardMovement < -0.1f)
                            referencePitchAngle = -maxPitchAngle * 2.5f * Mathf.Abs(forwardMovement);
                        else
                            referencePitchAngle = 0f;

                        referenceBankAngle = sidewaysMovement * maxBankAngle * bankSensitivity;
                    }

                    if (useBraking)
                    {
                        float distanceFactor = Mathf.Clamp01(1f - (flatDistToTarget / breakThreshold));
                        float velocityFactor = Mathf.Clamp01(forwardSpeed / cruiseSpeed);
                        float brakeStrength = distanceFactor * velocityFactor * brakePower;

                        // Add braking when target is behind and going too fast
                        if (targetBehind)
                        {
                            brakeStrength = Mathf.Max(brakeStrength, 0.8f);
                        }

                        bool canBrake = true;

                        if (forwardSpeed < 5f && !isBraking && !targetBehind)
                        {
                            canBrake = false;
                        }
                        else if (forwardSpeed > 5f || isBraking || targetBehind)
                        {
                            canBrake = true;
                        }

                        if ((brakeStrength > 0.05f || targetBehind) && canBrake)
                        {
                            targetPitchAngle = -maxPitchAngle * 5.5f * brakeStrength;
                            // Fixed banking calculation - use referenceBankAngle instead of targetBankAngle
                            targetBankAngle = referenceBankAngle * (1f - brakeStrength * 0.7f);

                            isBraking = true;
                        }
                        else
                        {
                            isBraking = false;
                            targetPitchAngle = referencePitchAngle;
                            targetBankAngle = referenceBankAngle;
                        }
                    }
                    else
                    {
                        targetPitchAngle = referencePitchAngle;
                        targetBankAngle = referenceBankAngle;
                    }
                }
            }

            targetBankAngle = Mathf.Clamp(targetBankAngle, -maxBankAngle, maxBankAngle);
            targetPitchAngle = Mathf.Clamp(targetPitchAngle, -maxPitchAngle * 5.5f, maxPitchAngle);

            currentBankAngle = Mathf.Lerp(currentBankAngle, targetBankAngle, Time.deltaTime * stabilizationSpeed);
            currentPitchAngle = Mathf.Lerp(currentPitchAngle, targetPitchAngle, Time.deltaTime * stabilizationSpeed);

            Vector3 targetEulerAngles = new Vector3(currentPitchAngle, transform.eulerAngles.y, currentBankAngle);
            Quaternion targetRotation = Quaternion.Euler(targetEulerAngles);

            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * stabilizationSpeed);

            Vector3 dampedAngularVelocity = rb.angularVelocity / (1f + rotationDamping * Time.deltaTime);

            rb.angularVelocity = dampedAngularVelocity;

            previousPosition = currentPosition;
        }

        public float GetMaxSpeed()
        {
            return maxSpeed;
        }

        public float GetMaxSpeedFiring()
        {
            return maxSpeedFiring;
        }

        public Vector3 ComputeActualTargetPosition(float flSpeed, float dt, bool bApplyNoise)
        {
            if (bApplyNoise && Time.time >= m_flRandomOffsetTime)
            {
                m_vecRandomOffset = new Vector3(
                    UnityEngine.Random.Range(-8f, 8f),
                    UnityEngine.Random.Range(-5f, 5f),
                    UnityEngine.Random.Range(-8f, 8f)
                );
                m_flRandomOffsetTime = Time.time + 1.0f;
            }

            Vector3 dest = m_vecTargetPosition - transform.position;
            float flDistToDesired = dest.magnitude;
            if (flDistToDesired > flSpeed * dt)
            {
                float scale = (flSpeed * dt) / flDistToDesired;
                dest *= scale;
            }
            dest += transform.position;

            if (bApplyNoise)
                dest += m_vecRandomOffset;

            return dest;
        }

        public Vector3 ComputeActualTargetPosition(Vector3 targetBase, float flSpeed, float dt, bool bApplyNoise)
        {
            if (bApplyNoise && Time.time >= m_flRandomOffsetTime)
            {
                m_vecRandomOffset = new Vector3(
                    UnityEngine.Random.Range(-8f, 8f),
                    UnityEngine.Random.Range(-5f, 5f),
                    UnityEngine.Random.Range(-8f, 8f)
                );
                m_flRandomOffsetTime = Time.time + 1.0f;
            }
            Vector3 dest = targetBase - transform.position;
            float flDistToDesired = dest.magnitude;
            if (flDistToDesired > flSpeed * dt)
            {
                float scale = (flSpeed * dt) / flDistToDesired;
                dest *= scale;
            }
            dest += transform.position;
            if (bApplyNoise)
                dest += m_vecRandomOffset;
            return dest;
        }


        public virtual void UpdateFacingDirection(Vector3 vecActualDesiredPosition, bool forceDesiredDir = false)
        {
            Vector3 targetDir = m_vecTargetPosition - transform.position;
            Vector3 desiredDir = vecActualDesiredPosition - transform.position;

            targetDir.Normalize();
            desiredDir.Normalize();
            if (forceDesiredDir)
            {
                m_vecDesiredFaceDir = desiredDir;
                return;
            }

            if (currentTarget != null)
            {
                m_vecDesiredFaceDir = targetDir;
            }
            else
            {
                m_vecDesiredFaceDir = desiredDir;
            }
        }

        public virtual void Flight()
        {
            if (rb == null) return;

            if (m_flGoalSpeed < maxSpeed)
                m_flGoalSpeed += acceleration * Time.fixedDeltaTime * 0.6f;

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            Vector3 angVel = rb.angularVelocity * Mathf.Rad2Deg;
            float flSide = Vector3.Dot(m_vecDesiredFaceDir, right);

            float yawForce = flSide * 35f;
            angVel.y = Mathf.Lerp(angVel.y, yawForce, Time.fixedDeltaTime * 3f);
            angVel.y *= 0.94f;

            float altitudeCorrection = 0f;
            float desiredY = m_vecTargetPosition.y;
            float altitudeError = desiredY - transform.position.y;
            altitudeCorrection = Mathf.Clamp(altitudeError * 2f, -uprightForce, uprightForce);

            float requiredUpwardForce = 0f; 
            float totalUpwardForce = (uprightForce * 0.4f) + altitudeCorrection + requiredUpwardForce * 0.8f;

            Vector3 vecImpulse = up * totalUpwardForce;
            rb.AddForce(vecImpulse, ForceMode.Force);

            rb.angularVelocity = angVel * Mathf.Deg2Rad;
        }

        public virtual void ComputeVelocity(Vector3 vecTargetPosition, out Vector3 pVecAccel)
        {
            Vector3 deltaPos = vecTargetPosition - transform.position;
            float dt = 1.5f;
            pVecAccel = new Vector3();
            pVecAccel.x = (deltaPos.x - rb.velocity.x * dt) / (dt * dt);
            pVecAccel.y = (deltaPos.y - rb.velocity.y * dt) / (dt * dt);
            pVecAccel.z = (deltaPos.z - rb.velocity.z * dt) / (dt * dt);

            pVecAccel.x = Mathf.Clamp(pVecAccel.x, -8f, 8f);
            pVecAccel.y = Mathf.Clamp(pVecAccel.y, -8f, 8f);
            pVecAccel.z = Mathf.Clamp(pVecAccel.z, -12f, 18f);

            Vector3 force = pVecAccel * rb.mass * 1.0f;
            rb.AddForce(force, ForceMode.Force);
        }

        public virtual void ComputeAngularVelocity(Vector3 vecGoalUp, Vector3 vecFacingDirection)
        {
            if (isDead) return;

            if (m_vecDesiredFaceDir.magnitude > 0.1f)
            {
                Vector3 targetDirection = m_vecDesiredFaceDir;
                targetDirection.y = 0;

                if (targetDirection.magnitude > 0.1f)
                {
                    float currentYaw = transform.eulerAngles.y;
                    float targetYaw = Quaternion.LookRotation(targetDirection).eulerAngles.y;

                    float angleDifference = Mathf.DeltaAngle(currentYaw, targetYaw);

                    float rotationSpeed = Mathf.Clamp(angleDifference * 0.5f, -turnSpeed, turnSpeed);

                    Vector3 currentAngularVelocity = rb.angularVelocity;
                    currentAngularVelocity.y = rotationSpeed * Mathf.Deg2Rad;
                    rb.angularVelocity = currentAngularVelocity;
                }
            }
        }

        public virtual void ApplySidewaysDrag(Vector3 right)
        {
            Vector3 vecNewVelocity = rb.velocity;
            vecNewVelocity.x *= 1.0f - Mathf.Abs(right.x) * 0.008f;
            vecNewVelocity.y *= 1.0f - Mathf.Abs(right.y) * 0.008f;
            vecNewVelocity.z *= 1.0f - Mathf.Abs(right.z) * 0.008f;
            rb.velocity = vecNewVelocity;
        }

        public virtual void ApplyGeneralDrag()
        {
            rb.velocity *= 0.997f;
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

            if(lastBombRunTime + 30f > Time.time) // we don't want to cosntatly start bombing runs if the player is just outside of range, so we add a cooldown to it. This also prevents us from starting multiple runs at once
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

            // Lock direction once. No corrections mid-run.
            Vector3 chargeDirection = (currentBombAreaTarget != null ? currentBombAreaTarget.pointInWorld : currentTarget.position - startPosition).normalized;

            // WAIT! before we do anything, we need to make sure there are no AttackChopper_BombArea's that have ignoreBomb true
            for (int i = 0; AttackChopper_TargetArea.allTargetAreas.Count > 0; i++)
            {
                AttackChopper_TargetArea area = AttackChopper_TargetArea.allTargetAreas[i % AttackChopper_TargetArea.allTargetAreas.Count];
                if(area.GetType() == typeof(AttackChopper_BombArea))
                {
                    AttackChopper_BombArea bombArea = (AttackChopper_BombArea)area;
                    if (bombArea.ignoreBomb)
                    {
                        // now lets calculate and check if inside from bombArea.IsPositionInside, check every 4 unity units, times the max distance we can travel during the charge (chargeDirection * maxSpeed * chargeDuration)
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
                                // if we are inside, we need to abort the bombing run
                                isBombing = false;
                                yield break;
                            }
                        }
                    }
                }
            }

            while (isBombing)
            {
                // Stop after duration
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

                m_vecTargetPosition = transform.position + chargeDirection * 100f;

                if (Time.time - lastBombTime >= bombInterval)
                {
                    FireBomb();
                    lastBombTime = Time.time;
                }

                yield return null;
            }

            isBombing = false;

            // After charge, transition cleanly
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
                // Use path following for patrol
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
                // currentBombAreaTarget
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
                if (distance > detectionRange) continue;

                if (CanSeeTarget(target) && distance < closestDistance)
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
                        PlaySound(alertSounds);
                    }
                }

                lastKnownTargetPosition = bestTarget.position;
                canSeeTarget = true;
            }
            else if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance > loseTargetRange)
                {
                    currentTarget = null;
                    canSeeTarget = false;
                    ChangeState(State.Patrol);
                }
                else
                {
                    canSeeTarget = false;
                }
            }

            if (currentState != State.Bombing) // if we are already bombing, we dont want to change our target area until we are done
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
            // Prevent state changes while bombing
            if (currentState == State.Bombing)
                return;

            if(currentBombAreaTarget != null)
            {
                // we have a target!
                if (currentState != State.Bombing && isAllowedToFireBomb && !currentBombAreaTarget.used) // we dont have a timer limit
                {
                    ChangeState(State.Bombing);
                    currentBombAreaTarget.Used();
                    return;
                }
            }

            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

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
                        // Update path following during patrol
                        UpdatePathFollowing();
                        
                        // Check if we need to set a new patrol target (for non-path following)
                        if (!isFollowingPath && Vector3.Distance(transform.position, patrolTarget) < 10f)
                            SetRandomPatrolTarget();
                    }
                    break;

                case State.Hunt:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else if (Vector3.Distance(transform.position, currentTarget.position) <= attackRange && UnityEngine.Random.RandomRange(0, ChopperChanceBomb) != UnityEngine.Random.RandomRange(0, ChopperChanceBomb))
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
                    else if (Vector3.Distance(transform.position, currentTarget.position) > attackRange + 20f)
                        newState = State.Hunt;
                    else if (!isAttacking)
                    {
                        if (UnityEngine.Random.RandomRange(0, ChopperChanceBomb) < UnityEngine.Random.RandomRange(0, ChopperChanceBomb - ((int)(UnityEngine.Random.RandomRange(0, ChopperChanceBomb) * 0.5f))) && !(lastBombRunTime + 50f > Time.time)) // 30% chance to go into bombing mode after firing
                        {
                            newState = State.Bombing;
                        }
                        else
                        {
                            newState = State.Hunt;
                        }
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
            // Only allow leaving Bombing state if explicitly requested
            if (currentState == State.Bombing && newState != State.Hunt && newState != State.Evade)
                return;

            StopNamedCoroutine("AttackSequence");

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

        public IEnumerator AttackSequence()
        {
            isAttacking = true;

            if (chargeUp != null && weaponAudioSource != null)
            {
                weaponAudioSource.PlayOneShot(chargeUp);
            }

            yield return new WaitForSeconds(1.59f);

            if (gunSound != null && weaponAudioSource != null)
            {
                weaponAudioSource.PlayOneShot(gunSound);
            }

            float fireDuration = 1.94f;
            float fireEndTime = Time.time + fireDuration;

            while (Time.time < fireEndTime && ((currentState == State.Firing && currentTarget != null) || mindControl))
            {
                float distanceToTarget = !mindControl ? Vector3.Distance(transform.position, currentTarget.position) : 0f;

                if ((canSeeTarget || mindControl))
                {
                    FireGun();
                }

                /*if (distanceToTarget <= bombRange && Time.time - lastBombTime >= bombCooldown)
                {
                    FireBomb();
                }*/

                yield return new WaitForSeconds(gunFireRate);
            }

            isAttacking = false;
        }

        public BulletType ammoType = BulletType.HunterChopper;

        public virtual void FireGun()
        {
            lastGunTime = Time.time;

            Vector3 targetPos =  (currentTarget != null && !mindControl) ? currentTarget.position : transform.position + transform.forward * 50f;

            if (gunMounts.Length > 0 && gunMounts[0] != null)
            {
                Vector3 gunPosition = gunMounts[0].position;
                Vector3 toTarget = (targetPos - gunPosition).normalized;

                int bulletsPerShot = 5;
                float coneAngle = 18f;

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
            var startNode = PathFinder.GetClosestNode(transform.position, PathFinder.PathNode.NodeType.Air);
            var endNode = PathFinder.GetRandomAirNode(transform.position.y);
            
            if (startNode != null && endNode != null)
            {
                var pathResult = PathFinder.FindBestPath(
                    startNode.Position, 
                    endNode.Position, 
                    PathFinder.PathNode.NodeType.Air, 
                    false
                );
                
                if (pathResult != null && pathResult.Path.Count > 1)
                {
                    currentPath = pathResult.Path;
                    currentPathIndex = 0;
                    isFollowingPath = true;
                    lastPathUpdateTime = Time.time;
                    
                    // Set initial target to first path point
                    UpdateCurrentPathTarget();
                    patrolTarget = endNode.Position; // Keep final destination for reference
                }
                else
                {
                    // Fallback to old behavior if pathfinding fails
                    FallbackToSimplePatrol(endNode);
                }
            }
            else
            {
                // Fallback to old behavior if nodes not found
                Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 80f;
                float randomHeight = UnityEngine.Random.Range(20f, 40f);
                patrolTarget = transform.position + new Vector3(randomOffset.x, randomHeight - transform.position.y, randomOffset.y);
                isFollowingPath = false;
            }
        }

        public virtual void FallbackToSimplePatrol(PathFinder.PathNode endNode)
        {
            patrolTarget = endNode.Position;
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
            if (!isFollowingPath || currentPath == null)
                return;
                
            // Check if we're close enough to current path point to move to next
            float distanceToCurrentTarget = Vector3.Distance(transform.position, currentPathTarget);
            
            if (distanceToCurrentTarget <= pathPointMinDistance)
            {
                // Move to next path point
                currentPathIndex++;
                
                if (currentPathIndex >= currentPath.Count)
                {
                    // Reached end of path, generate new one
                    SetRandomPatrolTarget();
                    return;
                }
                
                UpdateCurrentPathTarget();
            }
            else if (distanceToCurrentTarget <= pathPointSmoothingDistance && currentPathIndex < currentPath.Count - 1)
            {
                // Start smoothing towards next point when close enough
                Vector3 nextPathTarget = currentPath[currentPathIndex + 1].Position;
                float smoothFactor = (pathPointSmoothingDistance - distanceToCurrentTarget) / (pathPointSmoothingDistance - pathPointMinDistance);
                smoothFactor = Mathf.Clamp01(smoothFactor);
                
                // Smooth interpolation between current and next path point
                currentPathTarget = Vector3.Lerp(currentPath[currentPathIndex].Position, nextPathTarget, smoothFactor);
            }
            
            // Regenerate path if too old
            if (Time.time - lastPathUpdateTime > pathUpdateInterval)
            {
                SetRandomPatrolTarget();
            }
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
            // check if the health is below certain thresholds and spawn explosions on the body if so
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
            public const float BOMB_RAMP_SOUND_TIME = 2.5f;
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
