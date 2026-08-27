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

using GPhys.Abstracts;
using GPhys.PhysNetwork;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class GunShip : GNPC
    {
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

        public float maxSpeed = 25f;
        public float acceleration = 6f;
        public float turnSpeed = 550f;
        public float stabilizationForce = 9f;
        public float uprightForce = 23f;

        public float detectionRange = 300f;
        public float loseTargetRange = 9999f;
        public float attackRange = float.MaxValue;

        public float machineGunDamage = 8f;
        public static GConsole.ConVar sk_gunship_burst_rate_min = new GConsole.ConVar("sk_gunship_burst_rate", "0.01", "Minimum time before attacking again");
        public static GConsole.ConVar sk_gunship_burst_rate_max = new GConsole.ConVar("sk_gunship_burst_rate_max", "0.03", "Maximum time before attacking again");
        public static GConsole.ConVar sk_gunship_burst_size = new GConsole.ConVar("sk_gunship_burst_size", "35", "How many bullets can the gunship shoot when attacking?");
        public static GConsole.ConVar g_debug_gunship = new GConsole.ConVar("g_debug_gunship", "0", "Debugging information for the GunShip");
        public static GConsole.ConVar Omniscient = new GConsole.ConVar("gunship_omniscient", "0", "If enabled, the gunship can see through walls and will always know where the player is.");
        public static GConsole.ConVar Blindfire = new GConsole.ConVar("gunship_blindfire", "0", "If enabled, the gunship will shoot at the player's last known position for a short time after losing sight of them.");

        public ParticleSystem muzzleFlashParticleSystem;
        public Transform[] gunMounts;
        public LineRenderer gunLineRenderer;
        public float lineDisplayTime = 0.07f;

        public AudioClip[] engineSounds;
        public AudioClip[] machineGunSounds;
        public AudioClip[] alertSounds;
        public AudioClip chargeUp_belly;
        public AudioClip attack_belly;
        public AudioSource audioSource;
        public AudioSource weaponAudioSource;

        public Rigidbody rb;
        public ParticleSystem engineEffect;
        public Light searchLight;

        [ExtremelyDeprecated] public Transform leftArmBone;
        [ExtremelyDeprecated] public Transform rightArmBone;
        [ExtremelyDeprecated] public Transform middleBodyTransform;
        [ExtremelyDeprecated] public Transform propellerRotator;

        private Vector3 previousLookAtPosition;
        private bool hasValidLookAtTarget = false;
        public float lookAtSmoothSpeed = 15f;
        public float minForwardDot = -0.6f;

        //        public Transform LookAtTransform;

        public float propellerSpeed = 720f;
        public float armTrackingSpeed = 6f;
        public float middleBodyTrackingSpeed = 3f;

        public float maxArmRotationAngle = 60f;
        public float maxBodyRotationAngle = 45f;

        public float targetDetectionInterval = 0.3f;

        public bool isLiveEventShip = false;

        private enum State
        { Patrol, Hunt, Attack, Dead, BellyCannonAttack, BellyCannonAttack2 }

        private State currentState = State.Patrol;

        private Transform currentTarget;
        private Vector3 patrolTarget;
        private Vector3 lastKnownTargetPosition;

        private float lastMachineGunTime;
        private float evasionTimer;
        private float searchTimer;
        private int currentBurstCount;
        private bool isAttacking;
        private bool hasLostTarget;

        private Vector3 targetVelocity;
        private float engineSoundInterval = 2f;

        private Quaternion initialLeftArmRotation;
        private Quaternion initialRightArmRotation;
        private Quaternion initialMiddleBodyRotation;

        private Quaternion targetRotation;
        private float detectionRangeSqr;
        private float loseTargetRangeSqr;

        public List<GameObject> ActiveTargets;

        private float lastTargetDetectionTime;
        private Vector3 cachedPosition;
        private bool isInitialized = false;

        private float desiredAttackY = 0f;
        public float attackAltitudeTolerance = 6f;
        public float obstacleAvoidanceRange = 12f;
        public float obstacleAvoidanceForce = 18f;
        public LayerMask obstacleLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        public Vector3 boundaryMin = new Vector3(-9000f, -9000f, -9000f);
        public Vector3 boundaryMax = new Vector3(9000f, 9000f, 9000f);
        public float boundaryForce = 10f;

        private float patrolWaitTime = 2.5f;
        private float patrolWaitTimer = 0f;
        private bool waitingAtPatrol = false;
        private Vector3 patrolDriftOffset;

        private Vector2 _visualTilt;

        public float minFlightHeight = 30f;
        public float maxFlightHeight = 250f;
        public float flightVerticalOscillation = 20f;

        // these move the tail (the back rotor), for aesthetic purposes
        public MultiRotationConstraint Forward;
        public MultiRotationConstraint Backward;
        public MultiRotationConstraint Left;
        public MultiRotationConstraint Right;
        public Transform rotationConstraintObj;

        private float desiredPitch = 0f;
        private float desiredRoll = 0f;
        private float tiltResponse = 6f; // How quickly the ship tilts
        private float maxPitch = 4f;     // Maximum up/down tilt in degrees
        private float maxRoll = 8f;      // Maximum roll in degrees

        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 20f;
        private bool mindControlAttacking = false;
        private Transform fallbackTarget;
        private bool mindControlAttackDebounce = false;
        private Vector3 mindControlVelocity = Vector3.zero;
        private float mindControlAcceleration = 25f;
        private float mindControlDeceleration = 15f;
        private float mindControlMaxSpeed = 30f;
        private float mindControlBoostMultiplier = 1.8f;

        private bool isIn2DMode = false;
        private float lockedYPosition = 0f;

        private float aimBlendSpeed = 5f;

        public bool dontPlayMusic = false;

        public Animator Animator;

        private int shotsFired = 0;
        private bool isReloading = false;
        public float reloadDuration = 2.12f;

        private Vector3 previousPosition;
        private float currentBankAngle = 0f;
        private float currentPitchAngle = 0f;

        public float hoverHeight = 30f;

        private const float GUNSHIP_MAX_SPEED = 50f;
        private const float GUNSHIP_ACCEL_RATE = 30f;
        private const float GUNSHIP_GRAVITY = 0f;
        private const float GUNSHIP_FORCE = 40f;
        private const float GUNSHIP_TURN_SPEED = 220f;
        private const float GUNSHIP_UPRIGHT_FORCE = 20f;
        private const float GUNSHIP_STABILIZATION_FORCE = 15f;

        public float maxBankAngle = 21f;
        public float maxPitchAngle = 60.18f;
        public float bankSensitivity = -1.8f;
        public float stabilizationSpeed = 2f;
        public float rotationDamping = 5f;

        private Vector3 m_vecDesiredFaceDir = Vector3.forward;
        private Vector3 m_vecTargetPosition;
        private float m_flGoalSpeed = 0f;
        private Vector3 m_vecRandomOffset = Vector3.zero;
        private float m_flRandomOffsetTime = -100f;

        private Vector3 storedPos = Vector3.zero;
        private Vector3 storedVel = Vector3.zero;
        private float storedPitch = 0f;
        private float storedYaw = 0f;

        public const string m_poseFin_Sway = "Sway";
        // public const string m_poseFin_TailSway = "TailSway";
        public const string m_poseFin_Accel = "Accel";
        public const string m_poseNeck_Up = "Up";
        public const string m_poseNeck_Right = "Right";

        private Transform lastNonRocketTarget;
        private Rocket currentRocketTarget;
        private float rocketAvoidanceRange = 30f;
        private float rocketAvoidanceSpeed = 7f;

        public GameObject RotorWash;
        public FanManager.ParticleFan rotorWashFan;

        private List<GunShipSequence> sequences = new List<GunShipSequence>();
        private GunShipSequence activeSequence;

        public Transform bellyCannon;
        public ParticleSystem bellyCannonEffect;

        private float lastBellyCannonTime = -100f;
        private List<Transform> bellyCannonTargets = new List<Transform>();
        private float bellyCannonCooldown = 30f;
        private float bellyCannonChargeTime = 1.254444f;
        private float bellyCannonPatrolChanceInterval = 25f;
        private float lastBellyCannonPatrolCheck = 0f;
        private System.Random bellyCannonRandom = new System.Random();

        private float desperacyToKill = 0f;
        private float bellyAttackDesperacyThreshold = 8f;
        private float lastDesperacyUpdateTime = 0f;

        public float velocityOvershootStrength = 1.2f;
        public float velocityCorrectionStrength = 0.7f;

        public float angularOvershootStrength = 1.1f;
        public float angularCorrectionStrength = 0.6f;

        private Vector3 velocityIntegral = Vector3.zero;
        private Vector3 angularIntegral = Vector3.zero;

        private Vector3[] patrolAirNodes = new Vector3[3];
        private int currentPatrolNodeIndex = 0;
        private float airNodeSwitchDistance = 24f;

        public ParticleSystem smokeEffect;

        private const float MIN_GROUND_ATTACK_DIST = 500f * 0.0254f;
        private const float MIN_GROUND_ATTACK_HEIGHT_DIFF = 350f;
        private bool m_bCanGroundAttack = true;
        private float m_flNextGroundAttack = 0f;
        private float groundAttackCooldown = 10f;

        public bool noTargeting = false;

        public bool isPlasmaGunship = false;
        protected override void Start()
        {
            isCombine = true;
            maxHealth = 750f;
            base.Start();

            InitializeGunShip();
        }

        public AudioSource rotor;
        public AudioSource exhaust;

        private void InitializeGunShip()
        {
            if (isLiveEventShip)
            {
                PhysNetworking.SendNetwEvent("GunShipSpawned", PhysNetworking.SpawnedObjectAndIDs[this.gameObject]);
            }

            if (onlyOneGunShipInstance != null)
            {
                Debug.LogWarning("Multiple GunShip instances detected, only one will be used.");
                Destroy(gameObject);
                return;
            }

            if (!dontPlayMusic)
            {
                // MusicPlayer.PlayMusic(121, true);
            }

            rotor = findBone("Whine").GetComponent<AudioSource>();
            exhaust = findBone("RotorLoop").GetComponent<AudioSource>();
            rotor.dopplerLevel = 0f;
            exhaust.dopplerLevel = 0f;
            rotor.AddComponent<NearFarSourceManager>();
            rotor.GetComponent<NearFarSourceManager>().nearDistance = 0f;
            rotor.GetComponent<NearFarSourceManager>().farDistance = 25f;
            rotor.GetComponent<NearFarSourceManager>().farVolumeDistance = 200f;

            findBone("gunship.qc_skeleton").localRotation = Quaternion.Euler(270f, 270f, 0f);

            isMachineryOrPowerful = true;

            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            rb.angularDamping = 0.2f;
            rb.mass = 100;

            bellyCannon = findBone("Ilovevore123"); // yo who the FUCK named this (hint: its ME)
            bellyCannonEffect = bellyCannon.GetComponentInChildren<ParticleSystem>();

            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.includeLayers = groundLayer;
            GetComponent<Collider>().includeLayers = groundLayer;

            audioSource = GetComponents<AudioSource>()[0];
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            ExplosiveObject.ignoreColliders_Global.Add(this.GetComponent<Collider>());

            weaponAudioSource = GetComponents<AudioSource>().Length > 1 ? GetComponents<AudioSource>()[1] : null;
            if (weaponAudioSource == null)
            {
                GameObject weaponAudio = new GameObject("WeaponAudio");
                weaponAudio.transform.SetParent(transform);
                weaponAudioSource = weaponAudio.AddComponent<AudioSource>();
            }

            previousPosition = transform.position;

            SetupGunMounts();
            SetupBones();

            SetRandomPatrolTarget();
            targetRotation = transform.rotation;
            cachedPosition = transform.position;

            // find MultiAimConstraints (Normally named "Forward", "Backward", "Left", "Right")
            // Forward = findBone("Forward")?.GetComponent<MultiRotationConstraint>();
            // Backward = findBone("Down")?.GetComponent<MultiRotationConstraint>();
            //Left = findBone("Left")?.GetComponent<MultiRotationConstraint>();
            // Right = findBone("Right")?.GetComponent<MultiRotationConstraint>();
            // rotationConstraintObj = findBone("gunship.qc_skeleton");

            Animator = GetComponentInChildren<Animator>();

            if (searchLight != null)
                searchLight.enabled = true;

            InitializeLineRenderer();

            if (ActiveTargets == null)
                ActiveTargets = new List<GameObject>();

            // Set mind control camera parameters
            cameraDistance = 25f;
            cameraHeight = 3f;

            // Create fallback target for mind control
            fallbackTarget = new GameObject("GunShipFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            //StartNamedCoroutine("EngineSound", PlayEngineSounds());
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

            isInitialized = true;

            rb.linearDamping = 0f;
            rb.angularDamping = 0.05f;
            rb.maxAngularVelocity = 999f;
            maxSpeed = 900;

            Animator.SetLayerWeight(2, 1);

            /*NearFarSourceManager whineNS = findBone("Whine").AddComponent<NearFarSourceManager>();
            whineNS.autoSetupSource = true;
            whineNS.nearDistance = 0f;
            whineNS.farDistance = 40f;*/

            Transform smokeOwner = findBone("Steam");
            if (smokeOwner != null)
            {
                smokeEffect = smokeOwner.GetComponent<ParticleSystem>();
            }
        }

        public void UpdateRotor(int iPitch)
        {
            if(rotor == null || exhaust == null) return;
            exhaust.pitch = Mathf.Lerp(exhaust.pitch, iPitch / 100, 1f - Mathf.Exp(-10f * Time.deltaTime));

            if (Camera.main.transform != null)
            {
                // recalculate doppler effect based on distance to camera, but only if the camera is not null
                // basic version though
                Vector3 velocity = rb?.linearVelocity ?? Vector3.zero;
                float dopplerFactor = 1f + Vector3.Dot(velocity, (Camera.main.transform.position - transform.position).normalized) / 343f;
                float pitch = Mathf.Clamp(iPitch / 100f * dopplerFactor, 0.5f, 2.5f);
                rotor.pitch = Mathf.Lerp(rotor.pitch, pitch, 1f - Mathf.Exp(-10f * Time.deltaTime));

                Transform cam = Camera.main.transform;
                float dist = Vector3.Distance(cam.position, transform.position);

                float flVolume = Mathf.Clamp01(Mathf.InverseLerp(900f * 0.019f, 1800f * 0.019f, dist));
                exhaust.volume = Mathf.Lerp(exhaust.volume, flVolume * 0.8f, 1f - Mathf.Exp(-10f * Time.deltaTime));

                // Fade in the blast when it's close to the player (in 2D)
                flVolume = Mathf.Clamp01(Mathf.InverseLerp(600f * 0.019f, 700f * 0.019f, dist));
                rotor.volume = Mathf.Lerp(rotor.volume, flVolume * 0.8f, 1f - Mathf.Exp(-10f * Time.deltaTime));
            }
        }

        public void LateUpdate()
        {
            if (isDead) return;
            if (bellyCannon != null)
            {
                // set rotation to down 359.993, 0.002732762, -0.001194001 (not local)
                bellyCannon.rotation = Quaternion.Euler(359.993f, 0.002732762f, -0.001194001f);
                // this is so it points straight down.
            }

            Transform cam = Camera.main.transform;
            if (cam == null) return;
            Vector3 dir = (cam.position - transform.position).normalized;
            Vector3 playerVelocity = GTPlayer.Instance.playerRigidBody?.linearVelocity ?? Vector3.zero;
            Vector3 myVelocity = rb?.linearVelocity ?? Vector3.zero;
            float velReceiver = Vector3.Dot(playerVelocity, dir);
            float velTransmitter = -Vector3.Dot(myVelocity, dir);
            const float SPEED_OF_SOUND = 13049f * 0.019f;
            float pitchFraction = (1f - velReceiver / SPEED_OF_SOUND) / (1f + velTransmitter / SPEED_OF_SOUND);
            int iPitch = Mathf.RoundToInt(100f * pitchFraction);
            iPitch = Mathf.Clamp(iPitch, 50, 250);
            UpdateRotor(iPitch);
        }

        public override void HandleMindControlCameraInput()
        {
            if (!mindControl || mindControlCamera == null)
                return;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null)
                return;

            Vector2 mouseDelta = mouse.delta.ReadValue();

            cameraYaw += mouseDelta.x * mouseSensitivity * Time.deltaTime * 10f;
            cameraPitch -= mouseDelta.y * mouseSensitivity * Time.deltaTime * 10f;

            cameraPitch = Mathf.Clamp(cameraPitch, -75f, 85f);

            CalculateTargetCameraPosition();

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 2f, 15f, 50f);
            }
        }

        public bool isBellyControlMind = false;
        public bool isBellyControlMindDebounce = false;

        private void HandleMindControlInput()
        {
            if (!mindControl) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;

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
            }
            else
            {
                mindControlTargetPosition = transform.position;
            }

            Vector3 movementInput = Vector3.zero;

            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;
            if (keyboard.spaceKey.isPressed) movementInput.y += 1f;
            if (keyboard.leftCtrlKey.isPressed) movementInput.y -= 1f;

            mindControlMovementInput = movementInput.normalized;

            // Handle speed boost
            bool isShiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            float currentMaxSpeed = isShiftHeld ? mindControlMaxSpeed * mindControlBoostMultiplier : mindControlMaxSpeed;

            isBellyControlMind = Mouse.current.middleButton.wasPressedThisFrame;

            // Update speed based on input
            if (mindControlMovementInput.magnitude > 0.1f)
            {
                mindControlSpeed = currentMaxSpeed;
                if (isShiftHeld)
                {
                    currentState = State.Hunt;
                }
                else
                {
                    currentState = State.Patrol;
                }
            }
            else if (!isAttacking)
            {
                currentState = State.Patrol;
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlAttacking = mouse.leftButton.isPressed;

                if (mindControlAttacking && !mindControlAttackDebounce)
                {
                    mindControlAttackDebounce = true;
                    currentState = State.Attack;
                    StartNamedCoroutine("MachineGunBurst", FireMachineGunBurst());
                }
                else if (!mindControlAttacking)
                {
                    mindControlAttackDebounce = false;
                }

                if (isBellyControlMind && !isBellyControlMindDebounce)
                {
                    StartCoroutine(BellyCannonAttackRoutine());
                }
                else if (!isBellyControlMind)
                {
                    isBellyControlMindDebounce = false;
                }
            }
        }
        private Vector3 mindControlTargetPosition = Vector3.zero;
        private void HandleMindControlMovement()
        {
            if (!mindControl) return;
            if (mindControlCamera == null) return;

            Vector3 cameraForward = mindControlCamera.transform.forward;
            Vector3 cameraRight = mindControlCamera.transform.right;
            Vector3 cameraUp = mindControlCamera.transform.up;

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

            Vector3 targetVelocity = Vector3.zero;

            if (mindControlMovementInput.magnitude > 0.1f)
            {
                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x +
                                       cameraUp * mindControlMovementInput.y);

                targetVelocity = worldMovement.normalized * mindControlSpeed;
            }

            if (mindControlCamera != null)
            {
                float CameraYaw = mindControlCamera.transform.eulerAngles.y;
                float targetYaw = CameraYaw;
                float currentYaw = transform.eulerAngles.y;
                float angleDifference = Mathf.DeltaAngle(currentYaw, targetYaw);

                float rotationSpeed = Mathf.Clamp(angleDifference * 2f, -60, 60);
                Vector3 currentAngularVelocity = rb.angularVelocity;
                currentAngularVelocity.y = rotationSpeed * Mathf.Deg2Rad;
                rb.angularVelocity = currentAngularVelocity;

                UpdateFacingDirection(this.transform.position + mindControlCamera.transform.forward * 6f, true);

                //    VisualDebug.Instance.DrawLine("key_sixseven", transform.position, transform.position + mindControlCamera.transform.forward * 6f, Color.magenta, 0.1f);
            }

            // Velocity logic unchanged
            if (targetVelocity.magnitude > 0.1f)
            {
                mindControlVelocity = Vector3.MoveTowards(mindControlVelocity, targetVelocity,
                                                         mindControlAcceleration * Time.deltaTime);
            }
            else
            {
                mindControlVelocity = Vector3.MoveTowards(mindControlVelocity, Vector3.zero,
                                                         mindControlDeceleration * Time.deltaTime);
            }

            if (mindControlVelocity.magnitude > 0.01f)
            {
                rb.velocity = Vector3.Lerp(rb.velocity, mindControlVelocity, Time.deltaTime * 8f);
            }
        }

        private Transform FindNearestGNPCForAttack()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;
            float attackRangeSqr = attackRange * attackRange;

            for (int i = 0; i < Plugin.SpawnedGNPCs_GNPCType.Count; i++)
            {
                var npc = Plugin.SpawnedGNPCs_GNPCType[i];
                if (npc == null || npc.IsDead || npc == this) continue;

                float distSqr = (npc.transform.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < attackRangeSqr)
                {
                    minDistSqr = distSqr;
                    nearest = npc.transform;
                }
            }

            return nearest;
        }

        protected override void OnDestroy()
        {
            if (fallbackTarget != null)
            {
                Destroy(fallbackTarget.gameObject);
            }
            Destroy(RotorWash);
            if (!dontPlayMusic)
            {
                //   MusicPlayer.StopMusic();
            }
            GameObject.Destroy(findBone("deathAndPain"));
            base.OnDestroy();
        }

        public Quaternion lastRotation;
        public float currentTailSway = 0f;
        private float tailSwayVelocity;

        private void UpdateTailAimConstraints()
        {
            if (Animator != null)
            {
                float rawYawDelta = Mathf.DeltaAngle(lastRotation.eulerAngles.y, transform.rotation.eulerAngles.y);

                float normalizedDelta = rawYawDelta / 120f;

                float splineMappedDelta = Mathf.Sign(normalizedDelta) * Mathf.Pow(Mathf.Abs(normalizedDelta), 0.5f);

                float targetTailSway = splineMappedDelta * 1.8f;
                if (Mathf.Abs(rawYawDelta) < 0.1f)
                {
                    targetTailSway = Mathf.Lerp(targetTailSway, 0f, Time.deltaTime * 1.5f);
                }

                currentTailSway = Mathf.SmoothDamp(currentTailSway, targetTailSway, ref tailSwayVelocity, 0.08f, 4f, Time.deltaTime);

                currentTailSway = Mathf.Clamp(currentTailSway, -1f, 1f);

                // Debug.Log("Raw Yaw Delta: " + rawYawDelta + ", Spline Mapped: " + splineMappedDelta + ", Current Tail Sway: " + currentTailSway);
                //   VisualDebug.Instance.DrawLine("tailsway", transform.position, transform.position + Quaternion.Euler(0, transform.eulerAngles.y, 0) * Vector3.right * currentTailSway * 2f, Color.yellow, 0.1f);

                // SetPoseParameter(m_poseFin_TailSway, currentTailSway);
                lastRotation = transform.rotation;
            }
        }

        private void UpdateDesiredTilt()
        {
            if (rb == null) return;

            Vector3 localVel = transform.InverseTransformDirection(rb.velocity);

            float forwardPitch = Mathf.Clamp(localVel.z, 0f, 1f) * -maxPitch;
            float backwardPitch = Mathf.Clamp(-localVel.z, 0f, 1f) * maxPitch;
            desiredPitch = forwardPitch + backwardPitch;

            float rightRoll = Mathf.Clamp(localVel.x, 0f, 1f) * -maxRoll;
            float leftRoll = Mathf.Clamp(-localVel.x, 0f, 1f) * maxRoll;
            desiredRoll = rightRoll + leftRoll;
        }

        public float distToStop = huntAirNodeRadius;
        public bool isCloseTo = false;

        private Vector3 GetDesiredHoverPosition(Transform overrideTarget = null)
        {
            if (pathTrack != null)
            {
                var nextTrack = pathTrack.GetNext();
                if (nextTrack != null)
                {
                    if (nextTrack.transform.position.isCloseTo(transform.position, 22f))
                    {
                        pathTrack.InputPass();
                        SetPathTrack(nextTrack);
                    }
                    huntAirNodeTarget = nextTrack.transform.position;
                    return nextTrack.transform.position;
                }
                else
                {
                    return pathTrack.transform.position;
                }
            }
            Transform currentTarget = overrideTarget ?? this.currentTarget;
            if (currentState == State.BellyCannonAttack || currentState == State.BellyCannonAttack2)
            {
                // Hover above target position if available, else stay in place
                if (currentTarget != null)
                    return currentTarget.position + Vector3.up * hoverHeight;
                else if (bellyCannonTargets.Count > 0)
                    return bellyCannonTargets[0].position + Vector3.up * hoverHeight;
                else
                    return transform.position;
            }
            else
            {
                if (currentTarget != null)
                {
                    if (!huntAirNodeTarget.HasValue || Vector3.Distance(transform.position, huntAirNodeTarget.Value) < huntAirNodeSwitchDistance)
                    {
                        var airNodes = new List<GPhys.Types.PathFinder.PathNode>();
                        foreach (var node in GPhys.Types.PathFinder.GetNodesOfType(GPhys.Types.PathFinder.PathNode.NodeType.Air))
                        {
                            if (Vector3.Distance(currentTarget.position, node.Position) <= huntAirNodeRadius)
                                airNodes.Add(node);
                        }
                        if (airNodes.Count > 0)
                        {
                            var chosen = airNodes[UnityEngine.Random.Range(0, airNodes.Count)];
                            huntAirNodeTarget = chosen.Position;
                        }
                        else
                        {
                            Vector3 randomOffset = UnityEngine.Random.insideUnitSphere * hoverHeight;
                            if (randomOffset.y < 0f)
                                randomOffset.y = -randomOffset.y;

                            huntAirNodeTarget = currentTarget.position + Vector3.up * hoverHeight + randomOffset;
                        }
                        if (huntAirNodeTarget.HasValue)
                        {
                            Debug.Log("Chosen air node target at position: " + huntAirNodeTarget.Value);
                            return huntAirNodeTarget.Value;
                        }
                    }
                    else
                    {
                        return huntAirNodeTarget.Value;
                    }
                    isCloseTo = currentTarget.position.isCloseTo(this.transform.position, distToStop);
                    if (!isCloseTo)
                        return currentTarget.position + Vector3.up * hoverHeight;
                    else
                        return transform.position;
                }
                else
                {
                    return new Vector3(patrolTarget.x, hoverHeight, patrolTarget.z);
                }
            }
        }

        public IEnumerator BellyCannonAttackRoutine(Vector3 targetPosition, bool isSupersplode = false)
        {
            currentState = isSupersplode ? State.BellyCannonAttack2 : State.BellyCannonAttack;
            if (!isSupersplode)
            {
                if (bellyCannonEffect != null)
                    bellyCannonEffect.Play();
            }
            else
            {
                Transform bone = findBone("supercharge");
                if (bone != null)
                {
                    ParticleSystem superchargeEffect = bone.GetComponent<ParticleSystem>();
                    if (superchargeEffect != null)
                    {
                        superchargeEffect.Play();
                    }
                }
            }
            PlaySound(new[] { isSupersplode ? PrecacheAsset<AudioClip>("plasma_gunship_supercharge") : chargeUp_belly });

            yield return new WaitForSeconds(isSupersplode ? 6f : bellyCannonChargeTime);

            if (!isSupersplode)
            {
                PlaySound(new[] { attack_belly });
            }

            // Raycast down from bellyCannon
            if (bellyCannon != null)
            {
                if (Physics.Raycast(bellyCannon.position, Vector3.down, out RaycastHit hit, int.MaxValue, groundLayer))
                {
                    if (!isSupersplode)
                    {
                        OnBellyCannonHit(hit);
                    }
                    else
                    {
                        // Supersplode effect
                        ExplosionLibrary.Instance.Explode("PlasmaBelly_Supersplode", hit.point);
                    }
                    rb.AddForce(Vector3.up * (isSupersplode ? 1200f : 900f), ForceMode.Impulse); // recoil
                }
            }

            lastBellyCannonTime = Time.time;
            currentState = State.Hunt;
        }

        private IEnumerator BellyCannonAttackRoutine()
        {
            StartCoroutine(BellyCannonAttackRoutine(currentTarget != null ? currentTarget.position : transform.position));
            yield return null;
        }

        public void OnBellyCannonHit(RaycastHit hit)
        {
            ExplosionLibrary.Instance.Explode(isPlasmaGunship ? "PlasmaBelly_Explode" : "GunshipBelly_Explode", hit.point);
        }

        private void SetupGunMounts()
        {
            if (gunMounts == null || gunMounts.Length == 0)
            {
                gunMounts = new Transform[1];
            }

            Transform pewpewpart = findBone("pewpewpart");
            if (pewpewpart != null)
            {
                gunMounts[0] = pewpewpart;
            }
            else
            {
                Debug.LogWarning("Could not find 'pewpewpart' bone, creating placeholder gun mount");
                GameObject gunMount = new GameObject("GunMount");
                gunMount.transform.SetParent(transform);
                gunMounts[0] = gunMount.transform;
            }

            if (gunMounts[0] != null)
                muzzleFlashParticleSystem = gunMounts[0].GetChild(0).gameObject.GetComponent<ParticleSystem>();
        }

        private void SetupBones()
        {
            /*leftArmBone = findBone("Gunship.humerus_L");
            rightArmBone = findBone("Gunship.humerus_R");
            middleBodyTransform = findBone("Gunship.Spine");

            if (leftArmBone != null)
                initialLeftArmRotation = leftArmBone.localRotation;

            if (rightArmBone != null)
                initialRightArmRotation = rightArmBone.localRotation;

            if (middleBodyTransform != null)
                initialMiddleBodyRotation = middleBodyTransform.localRotation;*/
            }

        private void InitializeLineRenderer()
        {
            if (gunLineRenderer == null)
            {
                gunLineRenderer = GetComponentInChildren<LineRenderer>();

                if (gunLineRenderer == null)
                {
                    GameObject lineObj = new GameObject("GunLineRenderer");
                    lineObj.transform.SetParent(gunMounts[0]);
                    gunLineRenderer = lineObj.AddComponent<LineRenderer>();
                }
            }

            if (gunLineRenderer != null)
            {
                gunLineRenderer.enabled = false;
                gunLineRenderer.positionCount = 2;
                gunLineRenderer.startWidth = 0.05f;
                gunLineRenderer.endWidth = 0.02f;

                gunLineRenderer.material = new Material(Shader.Find("GUI/Text Shader"));

                Gradient gradient = new Gradient();
                gradient.SetKeys(
                    new GradientColorKey[]
                    {
                       new GradientColorKey(Color.cyan, 0f),
                       new GradientColorKey(Color.blue, 1f)
                    },
                    new GradientAlphaKey[]
                    {
                       new GradientAlphaKey(1f, 0f),
                       new GradientAlphaKey(1f, 1f)
                    }
                );
                gunLineRenderer.colorGradient = gradient;
            }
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
                {
                    stack.Push(current.GetChild(i));
                }
            }
            return null;
        }

        private Transform[] findBones(string[] names)
        {
            List<Transform> foundBones = new List<Transform>();
            foreach (var name in names)
            {
                var bone = findBone(name);
                if (bone != null)
                    foundBones.Add(bone);
            }
            if (foundBones.Count > 0)
                return foundBones.ToArray();
            else
                return null;
        }

        protected override void Think()
        {
            if (isDead || !isInitialized) return;

            if (mindControl)
            {
                if (mindControlCamera == null)
                {
                    CreateMindControlCamera();
                }
                HandleMindControlCameraInput();
                HandleMindControlInput();
                return;
            }
            else
            {
                if (mindControlCamera != null)
                {
                    DestroyMindControlCamera();
                }
            }

            if(currentTarget == null && allLastTargets.Count > 0)
            {
                UpdatePing(); // search ping
            }

            if (CanDoGroundAttack())
            {
                m_flNextGroundAttack = Time.time + groundAttackCooldown + RandomInt(10, 45);
                StartCoroutine(BellyCannonAttackRoutine(currentTarget.position, (isPlasmaGunship && RandomFloat(1, 100) >= RandomFloat(1, 100))));
            }

            cachedPosition = transform.position;
            UpdateTargetDetectionThrottled();

            switch (currentState)
            {
                case State.Patrol:
                    HandlePatrol();
                    break;

                case State.Hunt:
                    HandleHunt();
                    break;

                case State.Attack:
                    HandleAttack();
                    break;
            }
        }

        public float lastPing = 0f;
        public float pingDelay = 3f;

        public void UpdatePing()
        {
            if (Time.time - lastPing >= pingDelay)
            {
                lastPing = Time.time;
                if (currentTarget == null)
                {
                    PlaySound(new[] { PrecacheAsset<AudioClip>(isPlasmaGunship ? "plasmaship_ping_search" : "ping_search") });
                }
            }
        }

        public bool overrideHasSpeed = false;

        private void Update()
        {
            if (RotorWash != null)
            {
                if (rotorWashFan != null)
                {
                    rotorWashFan.SetBasePosition(transform.position + Vector3.down * 1.5f);
                }
            }

            if (isDead)
            {
                GunShipHuntMovement();
                UpdateStabilization();
                UpdateTailAimConstraints();
                NewNeckTracking();
                return;
            }
            UpdateSequences();

            if (mindControl)
            {
                HandleMindControlMovement();

                // Set fallback target for mind control
                if (mindControlCamera != null)
                {
                    Vector3 forwardPosition = transform.position + transform.forward * 8f;
                    if (fallbackTarget != null)
                    {
                        fallbackTarget.position = forwardPosition;
                        currentTarget = fallbackTarget;
                    }
                }

                // Handle mind control attack targeting
                if (mindControlAttacking)
                {
                    var nearestGNPC = FindNearestGNPCForAttack();
                    if (nearestGNPC != null)
                    {
                        currentTarget = nearestGNPC;
                    }
                }
            }

            /*UpdateArmTracking();
            UpdatePropeller();*/
            if (!disableThinking)
            {
                GunShipHuntMovement();
            }
            else
            {
                // set all velocity to zero and stuff
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero; 
            }

            // Rocket avoidance logic
            if (currentRocketTarget != null && currentRocketTarget.isActiveAndEnabled)
            {
                if (currentRocketTarget.isAuger)
                {
                    if (lastNonRocketTarget != null)
                    {
                        currentTarget = lastNonRocketTarget;
                        currentRocketTarget = null;
                    }
                }
                else
                {
                    // MAKE SURE THE STATE IS ATTACK!!!
                    if (currentState != State.Attack)
                    {
                        // change the state
                        currentState = State.Attack;
                        HandleStateChange();
                    }
                }
            }

            if(currentState == State.Hunt && currentTarget == null)
            {
                currentState = State.Patrol;
                HandleStateChange();
            }

            UpdateStabilization();
            UpdateTailAimConstraints();
            NewNeckTracking();
            //UpdateVisualRotation();
        }

        public Vector3 overrideTargetPosition = Vector3.zero;
        public bool useOverrideTargetPosition = false;
        public Vector3 overrideTargetRotation = Vector3.zero;
        public bool useOverrideTargetRotation = false;

        public void SetTargetPosition(Vector3 targetPosition, float speed)
        {
            overrideTargetPosition = targetPosition;
            useOverrideTargetPosition = true;
            m_flGoalSpeed = speed;
        }
        private Vector3? huntAirNodeTarget = null;
        private const float huntAirNodeRadius = 30f;
        private const float huntAirNodeSwitchDistance = 5f;
        public Vector3 bestDeathPos = Vector3.zero;
        public bool isUsingDeathTarget;

        public void TryFindDeathPosition(float radius, out Vector3 pos)
        {
            Hint[] hints = Hint.activeHints.Where(h => h.hintType == Hint.Hint_e.HINT_GUNSHIP_DEATH).ToArray();
            List<Vector3> positions = new List<Vector3>();
            for(int i = 0; i < hints.Length; i++)
            {
                if (Vector3.Distance(hints[i].transform.position, transform.position) <= radius)
                {
                    positions.Add(hints[i].transform.position);
                    isUsingDeathTarget = true;
                }
            }
            if (positions.Count == 0)
            {
                // get the closest ground node, no matter how far away it is. and if we still dont find one, return 0, 0, 0
                var groundNode = GPhys.Types.PathFinder.GetClosestNode(transform.position, PathFinder.PathNode.NodeType.Ground);
                if (groundNode != null)
                {
                    pos = groundNode.Position;
                }
                else
                {
                    pos = Vector3.zero;
                }
                return;
            }
            else
            {
                pos = positions.OrderBy(p => Vector3.Distance(p, transform.position)).First();
                return;
            }
        }

        public bool didSetTrack = false;

        private void GunShipHuntMovement()
        {
            if (IsDead)
            {
                if (bestDeathPos == Vector3.zero)
                {
                    TryFindDeathPosition(100f, out bestDeathPos);
                }
                m_vecTargetPosition = bestDeathPos;

                float deathSpeed = GUNSHIP_MAX_SPEED * 2.5f; 
                float deathAccel = GUNSHIP_ACCEL_RATE * 2.5f;
                m_flGoalSpeed = deathSpeed;

                ComputeVelocity(bestDeathPos, out Vector3 accel2);
                ComputeAngularVelocity(accel2, m_vecDesiredFaceDir);
                UpdateFacingDirection(bestDeathPos, true);

                Flight();
                return;
            }

            if (mindControl)
            {
                Flight();
                return;
            }

            if (currentState == State.Patrol && bellyCannonTargets.Count > 0)
            {
                if (Time.time - lastBellyCannonPatrolCheck > bellyCannonPatrolChanceInterval)
                {
                    lastBellyCannonPatrolCheck = Time.time;
                    if (bellyCannonRandom.NextDouble() < 0.005)
                    {
                        var target = bellyCannonTargets[bellyCannonRandom.Next(bellyCannonTargets.Count)];
                        StartCoroutine(BellyCannonAttackRoutine(target.position));
                        return;
                    }
                }
            }

            if (!useOverrideTargetPosition)
            {
                if (currentRocketTarget == null)
                {
                    if (currentTarget != null)
                    {
                        m_vecTargetPosition = GetDesiredHoverPosition();
                        if (Plugin.Instance.gayTrack != null && !didSetTrack)
                        {
                            this.DelayedAction(5f, () => SetPathTrack(Plugin.Instance.gayTrack));
                            didSetTrack = true;
                        }
                    }
                    else
                    {
                        m_vecTargetPosition = patrolTarget;
                    }
                }
                else
                {
                    Vector3 awayFromRocket = (cachedPosition - currentRocketTarget.transform.position).normalized;
                    Vector3 avoidPosition = cachedPosition + awayFromRocket * rocketAvoidanceRange;
                    m_vecTargetPosition = Vector3.Lerp(m_vecTargetPosition, avoidPosition, Time.deltaTime * rocketAvoidanceSpeed);
                }
            }
            else
            {
                m_vecTargetPosition = overrideTargetPosition;
            }

            if (g_debug_gunship.GetInt() == 1)
            {
                VisualDebug.Instance.DrawLine(transform.position, m_vecTargetPosition, Color.blue);
                VisualDebug.Instance.DrawSphere(m_vecTargetPosition, 0.5f, Color.blue);
            }

            float maxSpeed = GUNSHIP_MAX_SPEED;
            float accelRate = GUNSHIP_ACCEL_RATE * 0.7f;

            Vector3 vecTargetPosition = ComputeActualTargetPosition(maxSpeed, 1.2f, true);

            if (currentState != State.Patrol)
            {
                if ((huntAirNodeTarget.HasValue || pathTrack != null) && currentTarget != null)
                {
                    // Always face the current target
                    UpdateFacingDirection(currentTarget.position, true);
                }
                else
                {
                    Vector3 desiredFaceDir = !useOverrideTargetRotation
                                   ? (currentTarget != null
                                       ? (!huntAirNodeTarget.HasValue
                                           ? (isCloseTo
                                               ? ComputeActualTargetPosition(currentTarget.transform.position, maxSpeed, 1.2f, true)
                                               : ComputeActualTargetPosition(currentTarget.transform.position, maxSpeed, 1.2f, false))
                                           : vecTargetPosition)
                                       : ComputeActualTargetPosition(overrideTargetRotation, maxSpeed, 1.2f, true))
                                   : ComputeActualTargetPosition(currentTarget.transform.position, maxSpeed, 1.2f, false);

                    UpdateFacingDirection(desiredFaceDir, isCloseTo);
                }
            }
            else
            {
                UpdateFacingDirection(patrolTarget, true);
            }

            Vector3 accel;
            ComputeVelocity(vecTargetPosition, out accel);
            ComputeAngularVelocity(accel, m_vecDesiredFaceDir);
            Flight();
        }

        private bool CanDoGroundAttack()
        {
            if (!m_bCanGroundAttack) return false;
            if (Time.time < m_flNextGroundAttack) return false;
            if (currentRocketTarget != null) return false;
            if (currentTarget == null) return false;
            if(RandomInt(0, 5) != RandomInt(0, 5)) return false; // 5 to 1 chance to attack
            if (Physics.Raycast(bellyCannon.position, Vector3.down, out RaycastHit hit, int.MaxValue, groundLayer))
            {
                float distToGround = hit.distance;
                if(distToGround < 20) return false; // we wouldn't wanna blow ourselves up, would we?
            }
            else
            {
                return false; // we have no reason to attack if we can't find the ground below us
            }

            return true;
        }

        private Vector3 ComputeActualTargetPosition(float flSpeed, float dt, bool bApplyNoise)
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

        private void UpdateFacingDirection(Vector3 vecActualDesiredPosition, bool forceDesiredDir = false)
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

        public Vector3 lastVel = Vector3.zero;

        private void ComputeVelocity(Vector3 vecTargetPosition, out Vector3 pVecAccel)
        {
            Vector3 deltaPos = vecTargetPosition - transform.position;
            float dt = 1.5f;
            pVecAccel = new Vector3();
            pVecAccel.x = (deltaPos.x - rb.velocity.x * dt) / (dt * dt);
            pVecAccel.y = (deltaPos.y - rb.velocity.y * dt) / (dt * dt);
            pVecAccel.z = (deltaPos.z - rb.velocity.z * dt) / (dt * dt) + GUNSHIP_GRAVITY;

            pVecAccel.x = Mathf.Clamp(pVecAccel.x, -8f, 8f);
            pVecAccel.y = Mathf.Clamp(pVecAccel.y, -8f, 8f);
            pVecAccel.z = Mathf.Clamp(pVecAccel.z, -12f, 18f);

            if(currentState == State.BellyCannonAttack || currentState == State.BellyCannonAttack2)
            {
                // slow down by 0.2f
                pVecAccel *= 0.2f;
            }

            Vector3 force = pVecAccel * rb.mass * 1.0f;
            if (isDead)
            {
                force *= 8f;
            }
            lastVel = rb.velocity;
            rb.AddForce(force, ForceMode.Force);
        }

        private void ComputeAngularVelocity(Vector3 vecGoalUp, Vector3 vecFacingDirection)
        {
            if (m_vecDesiredFaceDir.magnitude > 0.1f)
            {
                Vector3 targetDirection = m_vecDesiredFaceDir;
                targetDirection.y = 0;

                if (targetDirection.magnitude > 0.1f && currentTarget == null)
                {
                    float currentYaw = transform.eulerAngles.y;
                    float targetYaw = Quaternion.LookRotation(targetDirection).eulerAngles.y;

                    float angleDifference = Mathf.DeltaAngle(currentYaw, targetYaw);

                    float rotationIntensity = Mathf.Abs(angleDifference) / 180f;
                    float baseRotationSpeed = angleDifference * 0.8f;

                    float smoothedSpeed = baseRotationSpeed * (1f + rotationIntensity * 0.5f);

                    float maxRotationSpeed = 9999 * (1f + rotationIntensity);
                    float rotationSpeed = Mathf.Clamp(smoothedSpeed, -maxRotationSpeed, maxRotationSpeed);

                    // get from angle difference
                    float lerpFactorMultiplier = Mathf.Lerp(5f, 8f, rotationIntensity);

                    Vector3 currentAngularVelocity = rb.angularVelocity;
                    float targetAngularVelocity = rotationSpeed * Mathf.Deg2Rad;

                    float lerpFactor = Mathf.Clamp01(Time.fixedDeltaTime * lerpFactorMultiplier);
                    currentAngularVelocity.y = Mathf.Lerp(currentAngularVelocity.y, targetAngularVelocity, lerpFactor);

                    rb.angularVelocity = currentAngularVelocity;
                }
                else if (targetDirection.magnitude > 0.1f)
                {
                    float currentYaw = transform.eulerAngles.y;
                    float targetYaw = Quaternion.LookRotation(targetDirection).eulerAngles.y;

                    float angleDifference = Mathf.DeltaAngle(currentYaw, targetYaw);

                    float rotationSpeed = Mathf.Clamp(angleDifference * 0.5f, -GUNSHIP_TURN_SPEED, GUNSHIP_TURN_SPEED);

                    Vector3 currentAngularVelocity = rb.angularVelocity;
                    currentAngularVelocity.y = rotationSpeed * Mathf.Deg2Rad;
                    rb.angularVelocity = currentAngularVelocity;
                }
            }
            else
            {
                Vector3 currentAngularVelocity = rb.angularVelocity;
                currentAngularVelocity.y = Mathf.Lerp(currentAngularVelocity.y, 0f, Time.fixedDeltaTime * 4f);
                rb.angularVelocity = currentAngularVelocity;
            }
        }

        public Vector3 LastVecImpulse;

        private void Flight()
        {
            if (rb == null) return;
            float MaxSpeed = isDead ? GUNSHIP_MAX_SPEED * 2.5f : GUNSHIP_MAX_SPEED;
            float AccelRate = isDead ? GUNSHIP_ACCEL_RATE * 2.5f : GUNSHIP_ACCEL_RATE;

            if (m_flGoalSpeed < MaxSpeed)
                m_flGoalSpeed += AccelRate * Time.fixedDeltaTime * 0.6f;

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;
            Vector3 angVel = rb.angularVelocity * Mathf.Rad2Deg;

            float flSide = Vector3.Dot(m_vecDesiredFaceDir, right);

            float absSide = Mathf.Abs(flSide);
            float sign = Mathf.Sign(flSide);
            float sharpened = Mathf.Pow(absSide, 1.6f) * sign;
            float yawForce = sharpened * 180f; 

            float overshootAmount = Mathf.Clamp01(absSide);
            float overshootCurve = SplineOvershoot(overshootAmount); 
            float overshootTarget = yawForce * overshootCurve;

            angVel.y = Mathf.Lerp(angVel.y, overshootTarget, Time.fixedDeltaTime * 8f);
            angVel.y *= 1.05f;

            float altitudeCorrection = 0f;
            float desiredY = m_vecTargetPosition.y;
            float altitudeError = desiredY - transform.position.y;
            altitudeCorrection = Mathf.Clamp(altitudeError * 2f, -GUNSHIP_FORCE, GUNSHIP_FORCE);

            float requiredUpwardForce = GUNSHIP_GRAVITY * rb.mass;
            float totalUpwardForce = (GUNSHIP_FORCE * 0.4f) + altitudeCorrection + requiredUpwardForce * 0.8f;
            Vector3 vecImpulse = up * totalUpwardForce;

            if (isDead)
            {
                vecImpulse *= 3.5f; 
            }

            LastVecImpulse = vecImpulse;

            if (exp != null)
            {
                // if we're 5 units away from the death target, explode
                if (bestDeathPos != Vector3.zero && Vector3.Distance(transform.position, bestDeathPos) < 5f)
                {
                    exp.Explode();
                }
            }

            rb.AddForce(vecImpulse, ForceMode.Force);

            rb.angularVelocity = angVel * Mathf.Deg2Rad;
        }

        private float SplineOvershoot(float t)
        {
            t = Mathf.Clamp01(t);
            float smooth = t * t * (3f - 2f * t); 
            float bump = Mathf.Sin(t * Mathf.PI) * 0.35f; 
            return smooth + bump;
        }

        public AnimationCurve m_poseFin_Accel_Curve = new AnimationCurve(
            new Keyframe(-60f, -1f, 0f, 0f),
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(60f, 1f, 0f, 0f)
        );

        public AnimationCurve m_poseFin_Sway_Curve = new AnimationCurve(
            new Keyframe(-60f, -1f, 0f, 0f),
            new Keyframe(0f, 0f, 0f, 0f),
            new Keyframe(60f, 1f, 0f, 0f)
        );
        public AnimationCurve yawSmoothCurve = new AnimationCurve(
    new Keyframe(0f, 0f),
    new Keyframe(0.5f, 1.1f),
    new Keyframe(1f, 1.2f)    
);

        private void UpdateStabilization()
        {
            if (rb == null)
                return;

            float dt = 1.0f;
            Vector3 currentPosition = transform.position;
            Vector3 currentVelocity = rb.velocity;

            Vector3 deltaPos = m_vecTargetPosition - currentPosition;

            Vector3 accel;
            accel.x = 2.0f * (deltaPos.x - currentVelocity.x * dt) / (dt * dt);
            accel.z = 2.0f * (deltaPos.z - currentVelocity.z * dt) / (dt * dt);
            accel.y = 2.0f * (deltaPos.y - currentVelocity.y * dt + 0.5f * (-Physics.gravity.y) * dt * dt) / (dt * dt);
            accel.y = Mathf.Clamp(accel.y, (-Physics.gravity.y) * 0.2f, (-Physics.gravity.y) * 2.0f);

            Vector3 goalUp = accel.normalized;

            Vector3 forward = transform.forward;
            Vector3 right = transform.right;

            float goalPitch = Mathf.Rad2Deg * Mathf.Asin(Mathf.Clamp(Vector3.Dot(forward, goalUp), -1f, 1f));
            float goalRoll = Mathf.Rad2Deg * Mathf.Asin(Mathf.Clamp(Vector3.Dot(right, goalUp * 7f), -1f, 1f));
            goalRoll = -goalRoll;

            goalRoll *= 3f;
            goalRoll = Mathf.Clamp(goalRoll, -maxBankAngle * 2.5f, maxBankAngle * 2.5f);

            goalPitch = Mathf.Clamp(goalPitch, -maxPitchAngle, maxPitchAngle);

            float currentYaw = transform.eulerAngles.y;
            float goalYaw = Mathf.Atan2(m_vecDesiredFaceDir.x, m_vecDesiredFaceDir.z) * Mathf.Rad2Deg;

            currentPitchAngle = Mathf.Lerp(currentPitchAngle, goalPitch, Time.deltaTime * stabilizationSpeed);
            currentBankAngle = Mathf.Lerp(currentBankAngle, goalRoll, Time.deltaTime * stabilizationSpeed);

            Quaternion yawRotation = Quaternion.Euler(0f, goalYaw, 0f);
            Quaternion targetRotation = yawRotation * Quaternion.Euler(currentPitchAngle, 0f, currentBankAngle);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * stabilizationSpeed);

            Vector3 dampedAngularVelocity = rb.angularVelocity / (1f + rotationDamping * Time.deltaTime);
            rb.angularVelocity = dampedAngularVelocity;

            previousPosition = currentPosition;

            if (Animator != null)
            {
                /*Vector3 vecAccelDir = LastVecImpulse;
                Vector3 vecVelDir = GetAbsVelocity();
                Vector3 Nforward = transform.forward;
                Vector3 Nright = transform.right;
                VectorNormalize(ref vecAccelDir);
                VectorNormalize(ref vecVelDir);
                vecAccelDir.z = 0f;
                vecVelDir.z = 0f;
                Nforward.z = 0f;
                Nright.z = 0f;

                float speed = m_flForce * Vector3.Dot(vecVelDir, accel.normalized);
                float finAccelBlend = m_poseFin_Accel_Curve.Evaluate(speed);
                float curFinAccel = GetPoseParameter(m_poseFin_Accel);
                curFinAccel = Mathf.Lerp(curFinAccel, finAccelBlend, Time.deltaTime * 0.5f);

                speed = m_flForce * Vector3.Dot(vecVelDir, right);

                float finSwayBlend = m_poseFin_Sway_Curve.Evaluate(speed);
                float curFinSway = GetPoseParameter(m_poseFin_Sway);
                curFinSway = Mathf.Lerp(curFinSway, finSwayBlend, Time.deltaTime * 0.5f);

                SetPoseParameter(m_poseFin_Accel, curFinAccel);
                SetPoseParameter(m_poseFin_Sway, curFinSway);*/

                float a = Vector3.Dot(rb.velocity, transform.forward) * 2.5f;
                float s = Vector3.Dot(rb.velocity, transform.right) * 2.5f;
                Animator.SetFloat(m_poseFin_Accel, a);
                Animator.SetFloat(m_poseFin_Sway, s);
            }

            if (g_debug_gunship.GetInt() == 1)
            {
                VisualDebug.Instance.DrawLine(currentPosition, currentPosition + accel, Color.red);
                VisualDebug.Instance.DrawLine(currentPosition, currentPosition + forward * 5f, Color.blue);
                VisualDebug.Instance.DrawLine(currentPosition, currentPosition + right * 5f, Color.yellow);
            }
        }

        public Vector3 GetAbsVelocity()
        {
            if (rb == null)
                return Vector3.zero;
            return rb.linearVelocity;
        }

        public override void FixedUpdate()
        {
            if (isDead) return;

            base.FixedUpdate();

            transform.GetChild(0).localPosition = Vector3.zero;
            transform.GetChild(0).localRotation = Quaternion.identity;
            if (!isInitialized || rb == null) return;

            //  FinMovement();

            if (mindControl && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
                return;
            }

            if (isIn2DMode)
            {
                Vector3 pos = transform.position;
                pos.y = lockedYPosition;
                transform.position = pos;

                Vector3 vel = rb.velocity;
                vel.y = 0f;
                rb.velocity = vel;
            }

            if (g_debug_gunship.GetInt() == 1)
            {
                VisualDebug.Instance.DrawText($"State: {currentState}\nTarget: {(currentTarget != null ? currentTarget.name : "None")}\nVel: {rb.velocity.magnitude:F2}\nAccel: {LastVecImpulse.magnitude:F2}\nPitch: {currentPitchAngle:F2}\nBank: {currentBankAngle:F2}", transform.position + Vector3.up * 2f);
            }

            //ApplyMovementForces();
            // ApplyStabilizationForces();
        }

        Quaternion startRotation = Quaternion.identity;

        private bool rotationInitialized;

        private void UpdateVisualRotation()
        {
            if (rotationConstraintObj == null)
                return;

            if (!rotationInitialized)
            {
                startRotation = rotationConstraintObj.localRotation;
                rotationInitialized = true;
            }


            Vector3 localVel = transform.InverseTransformDirection(rb.velocity);

            float pitch = -localVel.z * 4f;
            float roll = -localVel.x * 4f;

            Quaternion targetRot = Quaternion.Euler(pitch, 0f, roll);
            rotationConstraintObj.localRotation = Quaternion.Slerp(
                rotationConstraintObj.localRotation,
                targetRot,
                Time.deltaTime * 5f
            );
        }

        public float m_flForce = 0;
        public float speed;
        public float speed_right;
        public Vector3 previousVelocity = Vector3.zero;
        private float accelResponsiveness = 5f;
        private float swayResponsiveness = 5f;

        private void FinMovement()
        {
            if (!rb || !Animator)
                return;

            float thing = UnityEngine.Vector3.Dot(rb.velocity, transform.forward);
            float thing2 = UnityEngine.Vector3.Dot(rb.velocity, transform.right);
            SetPoseParameter(GPhys.Types.Objects.FlyingNPCs.GunShip.m_poseFin_Accel, thing);
            SetPoseParameter(GPhys.Types.Objects.FlyingNPCs.GunShip.m_poseFin_Sway, thing2);
        }

        public float GetPoseParameter(string name)
        {
            if (Animator == null)
                return 0f;

            return Animator.GetFloat(name);
        }

        public bool SetPoseParameter(string name, float value)
        {
            Animator.SetFloat(name, value);
            return true;
        }

        public void NewNeckTracking()
        {
            if (Animator == null) return;
            Vector3 targetLookAtPosition;
            bool shouldTrack = false;


            if (!isDead)
            {
                if (currentTarget != null)
                {
                    if(isAttacking)
                    {
                        targetLookAtPosition = currentInaccurateShootPoint;
                        shouldTrack = true;
                    }
                    else if (mindControl && mindControlCamera != null)
                    {
                        targetLookAtPosition = transform.position + mindControlCamera.transform.forward * 50f;
                        shouldTrack = true;
                    }
                    else if (mindControl && currentTarget == fallbackTarget)
                    {
                        targetLookAtPosition = transform.position + mindControlCamera.transform.forward * 8f;
                        shouldTrack = true;
                    }
                    else
                    {
                        Vector3 localTargetPos = transform.InverseTransformPoint(currentTarget.position);

                        if (localTargetPos.z > 7.36f)
                        {
                            targetLookAtPosition = currentTarget.position;
                            shouldTrack = true;
                        }
                        else
                        {
                            targetLookAtPosition = hasValidLookAtTarget ? previousLookAtPosition : transform.position + transform.forward * 50f;
                        }
                    }
                }
                else
                {
                    if (mindControl && mindControlCamera != null)
                    {
                        targetLookAtPosition = transform.position + mindControlCamera.transform.forward * 50f;
                    }
                    else
                    {
                        Vector3 localTargetPos = transform.InverseTransformPoint(transform.position + m_vecDesiredFaceDir * 50f);

                        if (localTargetPos.z > 7.36f && localTargetPos.y > -6.67f)
                        {
                            targetLookAtPosition = transform.position + m_vecDesiredFaceDir * 50f;
                        }
                        else
                        {
                            // clamp in local space, then project back out to a 50-unit look direction
                            Vector3 cappedLocal = new Vector3(
                                localTargetPos.x,
                                Mathf.Clamp(localTargetPos.y, -6.67f, 6.67f),
                                Mathf.Max(localTargetPos.z, 7.36f)
                            );

                            targetLookAtPosition = transform.TransformPoint(cappedLocal.normalized * 50f);
                        }
                    }
                    shouldTrack = true;
                }
            }
            else
            {
                if (bestDeathPos != Vector3.zero)
                {
                    targetLookAtPosition = bestDeathPos;
                }
                else
                {
                    targetLookAtPosition = transform.position + rb.linearVelocity * 50f;
                }
            }

            float smoothSpeed = mindControl ? lookAtSmoothSpeed * 1.5f : lookAtSmoothSpeed;

            // Update tracking state
            if (shouldTrack)
            {
                previousLookAtPosition = targetLookAtPosition;
                hasValidLookAtTarget = true;
            }

            /*			
            if ( flDot > 0.3f )
			{
				float flDiff;

				float flDesiredYaw = VecToYaw(vTargetPos - vGunPosition);
				flDiff = UTIL_AngleDiff( flDesiredYaw, vGunAngles.y ) * 0.90;
				flYaw = UTIL_Approach( flYaw + flDiff, flYaw, 5.0 );	

				float flDesiredPitch = UTIL_VecToPitch(vTargetPos - vGunPosition);
				flDiff = UTIL_AngleDiff( flDesiredPitch, vGunAngles.x ) * 0.90;
				flPitch = UTIL_Approach( flPitch + flDiff, flPitch, 5.0 );	

				break;
			}*/

                // we use 2 animator floats, Vert and Horz to control the nose / neck.
                float maxYaw = 90f;
            float maxPitch = 90f;

            float yawNorm = 0f;
            float pitchNorm = 0f;
            Vector3 direction = targetLookAtPosition - transform.position;
            direction = Quaternion.Inverse(transform.rotation) * direction;

            if (direction.sqrMagnitude > 0.001f)
            {
                float yaw = -Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                float pitch = Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;

                yawNorm = Mathf.Clamp(yaw / maxYaw, -1f, 1f);
                pitchNorm = Mathf.Clamp(pitch / maxPitch, -1f, 1f);
            }
            Animator.SetFloat("Horz", yawNorm, 0.1f, Time.deltaTime);
            Animator.SetFloat("Vert", pitchNorm, 0.1f, Time.deltaTime);
            Animator.SetFloat("TailSway", yawNorm, 0.1f, Time.deltaTime);
        }

        private void UpdateTargetDetectionThrottled()
        {
            if (mindControl) return; // Skip target detection during mind control

            if (Time.time - lastTargetDetectionTime < targetDetectionInterval)
                return;

            lastTargetDetectionTime = Time.time;
            UpdateTargetDetection();
        }

        public ExplosiveObject exp;

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            StopNamedCoroutine("EngineSound");
            StopNamedCoroutine("MachineGunBurst");

            if (rb != null)
            {
                rb.useGravity = false;
                rb.drag = 0.5f;
                rb.AddForce(rb.velocity * 2f, ForceMode.VelocityChange);
            }

            if (engineEffect != null)
                engineEffect.Stop();

            if (searchLight != null)
                searchLight.enabled = false;

            PlaySound(new AudioClip[] { PrecacheAsset<AudioClip>("gunship_crashing1") });

            SmokeEffect(true, 999f);

            if (!dontPlayMusic)
            {
                MusicPlayer.StopMusic();
            }

            /*Transform fallBone = findBone("Falling");
            if (fallBone != null)
            {
                fallBone.gameObject.GetComponent<ParticleSystem>()?.Play();
            }*/

            StartCoroutine(DeathStuff());

            this.DelayedAction(0.02f, () => {
                var explosive = gameObject.AddComponent<ExplosiveObject>();
                exp = explosive;
                explosive.manualDetonation = isUsingDeathTarget;
                explosive.destructOnTouch = !isUsingDeathTarget;
                explosive.explosionData = ExplosionLibrary.Instance.GetExplosionData("VisualGunshipDeath");
                explosive.explosionDelay = !isUsingDeathTarget ? 8f : int.MaxValue;
                explosive.dontDestroy = true;
                explosive.ignoreColliders.Add(this.gameObject.GetComponent<Collider>());
                explosive.onExplode += () =>
                {
                    isDeadFully = true;

                    smokeEffect.transform.SetParent(null);
                    // dont stop it immediately but dont allow any new particles
                    smokeEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);

                    // stop the timed smoke effect if its running so that it doesnt try to play more smoke after we stop the main smoke effect
                    if (IsCoroutineRunning("TimedSmokeEffect"))
                    {
                        StopCoroutine("TimedSmokeEffect");
                    }

                    // destroy all colliders in this gameobject (not children)
                    foreach (var col in this.GetComponents<Collider>())
                    {
                        Destroy(col);
                    }

                    if (isUsingDeathTarget)
                    {
                        Transform ragdoll = this.FindBone("ragdoll");
                        ragdoll.gameObject.SetActive(true);
                        ragdoll.AddComponent<Ragdoll>();
                        // copy floats from our animator to the ragdoll animator so that the death pose is the same as the pose we died in
                        ragdoll.gameObject.GetComponent<Animator>().SetFloat("Horz", Animator.GetFloat("Horz"));
                        ragdoll.gameObject.GetComponent<Animator>().SetFloat("Vert", Animator.GetFloat("Vert"));
                        ragdoll.gameObject.GetComponent<Animator>().SetFloat("TailSway", Animator.GetFloat("TailSway"));
                        ragdoll.gameObject.GetComponent<Animator>().SetFloat("Accel", Animator.GetFloat("Accel"));
                        ragdoll.gameObject.GetComponent<Animator>().SetFloat("Sway", Animator.GetFloat("Sway"));
                        this.DelayedActionFrames(5, () =>
                        {
                            ragdoll.gameObject.GetComponent<Animator>().enabled = false;
                            ragdoll.SetParent(null);
                            foreach (var rb in ragdoll.GetComponentsInChildren<Rigidbody>())
                            {
                                rb.isKinematic = false;
                                // add a bit of direction force so it explodes where the gunship is moving towards instead of just exploding in place
                                rb.AddForce(lastVel, ForceMode.VelocityChange);
                                rb.includeLayers = groundLayer;
                            }
                        }); // 5 frames before disabling animator and doing physics
                        Plugin.Instance.createdObjects.Add(ragdoll.gameObject);
                    }
                    else
                    {
                        this.findBone("gibs").gameObject.SetActive(true);
                        // get all gib rigidbodies and add explosion force to them
                        foreach (var rb in this.findBone("gibs").GetComponentsInChildren<Rigidbody>())
                        {
                            rb.AddExplosionForce(20000f, explosive.transform.position, 15f);
                            // add a bit of direction force so it explodes where the gunship is moving towards instead of just exploding in place
                            rb.AddForce(rb.velocity.normalized * 500f, ForceMode.Force);
                            rb.includeLayers = groundLayer;
                        }
                        // get all colliders in gibs and set them to be on the ground layer so they interact with the environment
                        foreach (var col in this.findBone("gibs").GetComponentsInChildren<Collider>())
                        {
                            col.includeLayers = groundLayer;
                        }
                        Plugin.Instance.createdObjects.Add(this.findBone("gibs").gameObject);
                        this.findBone("gibs").SetParent(null);
                    }

                    Destroy(RotorWash);
                    Destroy(this.gameObject.transform.GetChild(0));
                    gameObject.GetComponentInChildren<SkinnedMeshRenderer>().enabled = false;
                };
                if (audioSource != null) explosive.source = audioSource;
                if (engineEffect != null) explosive.effect = engineEffect;
            });
        }

        bool isDeadFully = false;

        public IEnumerator DeathStuff()
        {
            // explode every 0.05f-0.12f seconds til the ship has fully fallen
            float timer = 0f;
            while (true)
            {
                if (isDeadFully)
                {
                    yield break;
                }
                ExplosionLibrary.Instance.Explode("VisualGunship", transform.position + new Vector3(UnityEngine.Random.Range(-3f, 3f), UnityEngine.Random.Range(-2f, 2f), UnityEngine.Random.Range(-3f, 3f)));
                yield return new WaitForSeconds(RandomFloat(0.1f, 0.3f));
            }
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        private void PlayAnimation(string animName, float crossFadeTime = 0.15f, int layer = 0)
        {
            if (Animator != null)
            {
                Animator.CrossFadeInFixedTime(animName, crossFadeTime, layer);
            }
        }

        public void AddSequence(GunShipSequence sequence)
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

        public override bool DeflectProjectiles()
        {
            return true;
        }

        public override void TakeDamage(float damage)
        {
            Debug.Log("GunShip took damage: " + damage);
        }


        public override bool CanTakeDamageOfType(GTHealth.DamageType type)
        {
            bool canWe = false;
            switch (type)
            {
                case GTHealth.DamageType.Blast:
                    canWe = true;
                    break;
            }
            return canWe;
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (CanTakeDamageOfType(type))
            {
                base.TakeDamage(damage, type);
                if (damage > 50)
                {
                    PlaySound(new AudioClip[] { PrecacheAsset<AudioClip>("gunship_pain") });
                    // lets play the smoke effect for a little bit
                    SmokeEffect(true, 5f * damage / 70f); // so if the damage was 130, the multiplier would be 1.85
                }
            }
            else
            {
                Debug.Log("Gunship ignored damage of type: " + type);
            }
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (CanTakeDamageOfType(type))
            {
                base.TakeDamage(damage, type, hitPoint, normalHit);
                if (damage > 50)
                {
                    PlaySound(new AudioClip[] { PrecacheAsset<AudioClip>("gunship_pain") });
                    // lets play the smoke effect for a little bit
                    SmokeEffect(true, 5f * damage / 70f); // so if the damage was 130, the multiplier would be 1.85
                }
                Quaternion ricRotation = Quaternion.LookRotation(normalHit); // make the ricochet face away from the hit surface
                // spawn ric
                SpawnRic(hitPoint, ricRotation);
            }
            else
            {
                Debug.Log("Gunship ignored damage of type: " + type);
            }
        }


        public void SmokeEffect(bool on, float length = 0f) // length only applies if on and if above zero
        {
            if (smokeEffect == null) return;
            if (on)
            {
                // if the timedsmokeeffect is running then stop it so that the new smoke effect can play for the full length
                if (IsCoroutineRunning("TimedSmokeEffect"))
                {
                    StopCoroutine("TimedSmokeEffect");
                }
                smokeEffect.Play();
                if (length > 0f)
                {
                    StartCoroutine(TimedSmokeEffect(length));
                }
            }
            else
            {
                smokeEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        public IEnumerator TimedSmokeEffect(float duration) // ienumerator so it can be canceled if needed
        {
            smokeEffect.Play();
            yield return new WaitForSeconds(duration);
            smokeEffect.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        public enum SeeResult
        {
            SawNormally,
            DidNotSee
        }
        public SeeResult CanSee(Transform target)
        {
            if (Omniscient.GetInt() == 1)
                return SeeResult.SawNormally;

            Vector3 baseOrigin;
            if (skinnedMeshRenderers != null && skinnedMeshRenderers.Length > 0 && skinnedMeshRenderers[0] != null)
            {
                baseOrigin = skinnedMeshRenderers[0].bounds.ClosestPoint(target.position);
            }
            else
            {
                Debug.LogWarning("GunShip has no skinned mesh renderer for line of sight checks! Defaulting to transform position.");
                baseOrigin = transform.position;
            }

            float gridSize = 0.5f; 
            int gridRows = 3, gridCols = 3;
            float halfGrid = gridSize * (gridRows - 1) / 2f;

            for (int row = 0; row < gridRows; row++)
            {
                for (int col = 0; col < gridCols; col++)
                {
                    Vector3 offset = new Vector3(
                        (col - 1) * gridSize,
                        (row - 1) * gridSize,
                        0f 
                    );
                    Vector3 origin = baseOrigin + transform.TransformDirection(offset);

                    float dist = Vector3.Distance(origin, target.position);
                    Vector3 direction = (target.position - origin).normalized;

                    if (!Physics.Raycast(origin, direction, out RaycastHit hit, dist, groundLayer))
                        return SeeResult.SawNormally;

                    if (hit.transform.root == target.root)
                        return SeeResult.SawNormally;
                }
            }

            return SeeResult.DidNotSee;
        }

        public List<Transform> allLastTargets = new List<Transform>();
        public List<Vector3> allLastTargetPositions = new List<Vector3>();

        private void UpdateTargetDetection()
        {
            if (mindControl) return; // Skip during mind control
            if (noTargeting) return; // Skip if targeting is disabled

            Transform bestTarget = null;
            float closestDistanceSqr = float.MaxValue;
            Rocket nearestRocket = null;
            float nearestRocketDistSqr = float.MaxValue;

            if (ActiveTargets != null && ActiveTargets.Count > 0)
            {
                for (int i = ActiveTargets.Count - 1; i >= 0; i--)
                {
                    var npc = ActiveTargets[i];
                    if (npc == null || !npc.activeInHierarchy)
                    {
                        ActiveTargets.RemoveAt(i);
                        continue;
                    }

                    if (npc.gameObject == this.gameObject) continue;

                    var npcTransform = npc.transform;
                    if (npcTransform == null) continue;

                    // Check for Rocket
                    if (npc.TryGetComponent<Rocket>(out Rocket rocket))
                    {
                        float rocketDistSqr = (cachedPosition - npcTransform.position).sqrMagnitude;
                        if (rocketDistSqr < rocketAvoidanceRange * rocketAvoidanceRange && rocketDistSqr < nearestRocketDistSqr)
                        {
                            nearestRocket = rocket;
                            nearestRocketDistSqr = rocketDistSqr;
                        }
                        continue; // Don't treat Rocket as a normal target
                    }

                    float distanceSqr = (cachedPosition - npcTransform.position).sqrMagnitude;
                    if (distanceSqr < detectionRangeSqr && distanceSqr < closestDistanceSqr)
                    {
                        var collider = npc.GetComponent<Collider>();
                        if (collider != null)
                        {
                            int targetScore = GetTargetScore(collider);
                            if (targetScore > 0 && CanSee(npcTransform) == SeeResult.SawNormally)
                            {
                                closestDistanceSqr = distanceSqr;
                                bestTarget = npcTransform;
                            }
                        }
                    }
                }
            }

            // If a Rocket is close, target it for avoidance
            if (nearestRocket != null)
            {
                Debug.Log("GunShip detected rocket for avoidance!");
                currentRocketTarget = nearestRocket;
                currentTarget = nearestRocket.transform;
                // Save last non-rocket target
                if (lastNonRocketTarget == null || lastNonRocketTarget != currentTarget)
                    lastNonRocketTarget = bestTarget;
                lastKnownTargetPosition = currentTarget.position;
                hasLostTarget = false;
                return;
            }
            else
            {
                currentRocketTarget = null;
            }

            // Normal target selection
            if (bestTarget == null)
            {
                var npcs = Plugin.SpawnedGNPCs_GNPCType;
                for (int i = 0; i < npcs.Count; i++)
                {
                    var npc = npcs[i];
                    if (npc == null || !npc.gameObject.activeInHierarchy || npc.IsDead || npc == this || npc.NpcClass == "Combine")
                        continue;

                    float distSqr = (cachedPosition - npc.transform.position).sqrMagnitude;
                    if (distSqr <= detectionRangeSqr && CanSee(npc.transform) == SeeResult.SawNormally)
                    {
                        bestTarget = npc.transform;
                        closestDistanceSqr = distSqr;
                    }
                }

                var player = GlobalGorillaTransform;
                if (player != null)
                {
                    float distSqr = (cachedPosition - player.transform.position).sqrMagnitude;
                    if (distSqr <= detectionRangeSqr && CanSee(player.transform) == SeeResult.SawNormally)
                    {
                        bestTarget = player.transform;
                        closestDistanceSqr = distSqr;
                    }
                }
            }

            if (bestTarget != null)
            {
                currentTarget = bestTarget;
                lastNonRocketTarget = bestTarget;
                lastKnownTargetPosition = bestTarget.position;
                hasLostTarget = false;

                if (currentState == State.Patrol)
                {
                    currentState = State.Hunt;
                    isIn2DMode = false;
                    if (allLastTargets != null && !allLastTargets.Contains(currentTarget))
                    {
                        AudioClip[] potentialClips = new AudioClip[]
                        {
                            PrecacheAsset<AudioClip>("see_enemy"),
                            PrecacheAsset<AudioClip>("gunship_moan"),
                            PrecacheAsset<AudioClip>("ping_patrol")
                        };
                        PlaySound(potentialClips, new float[] { 0.8f, 1.2f });
                    }
                }
            }
            else if (currentTarget != null)
            {
                lastKnownTargetPosition = currentTarget.position;
                if (CanSee(currentTarget) == SeeResult.DidNotSee && Blindfire.GetInt() != 1)
                {
                    allLastTargets?.Add(currentTarget);
                    allLastTargetPositions?.Add(lastKnownTargetPosition);
                    currentTarget = null;
                    hasLostTarget = true;
                    searchTimer = 5f;
                }
            }
        }

        private bool CanSeeTarget(Transform target)
        {
            return true;
        }

        private void HandlePatrol()
        {
            if (mindControl)
                return;

            float distanceToNode = Vector3.Distance(cachedPosition, patrolTarget);

            if (distanceToNode < airNodeSwitchDistance)
            {
                currentPatrolNodeIndex = (currentPatrolNodeIndex + 1) % 3;

                var newAirNode = GPhys.Types.PathFinder.GetRandomAirNode(transform.position.y);
                if (newAirNode != null)
                    patrolAirNodes[(currentPatrolNodeIndex + 2) % 3] = newAirNode.Position;
                else
                    patrolAirNodes[(currentPatrolNodeIndex + 2) % 3] = transform.position + UnityEngine.Random.insideUnitSphere * 120f;
            }

            Vector3 nextNode = patrolAirNodes[currentPatrolNodeIndex];
            patrolTarget = Vector3.Lerp(patrolTarget, nextNode, Time.deltaTime * 0.7f);

            m_vecTargetPosition = patrolTarget;
            UpdateFacingDirection(patrolTarget, false);
        }

        private void HandleHunt()
        {
            if (mindControl)
            {
                // Movement handled by HandleMindControlMovement
                return;
            }

            desiredAttackY = 0f;
            if (currentTarget == null)
            {
                if (hasLostTarget)
                {
                    searchTimer -= Time.deltaTime;
                    SetTargetMovement(lastKnownTargetPosition, maxSpeed * 0.8f);

                    if (searchTimer <= 0f)
                    {
                        currentState = State.Patrol;
                        hasLostTarget = false;
                        isIn2DMode = true;
                        lockedYPosition = transform.position.y;
                        SetRandomPatrolTarget();
                    }
                }
                else
                {
                    currentState = State.Patrol;
                    isIn2DMode = true;
                    lockedYPosition = transform.position.y;
                    SetRandomPatrolTarget();
                }
                return;
            }

            isIn2DMode = true;
            lockedYPosition = transform.position.y;

            float distanceToTarget = Vector3.Distance(cachedPosition, currentTarget.position);

            if (distanceToTarget <= attackRange)
            {
                currentState = State.Attack;
                isIn2DMode = false;
            }
            else
            {
                SetTargetMovement(currentTarget.position, maxSpeed);
            }
        }

        private void SetTargetRotationYawOnly(Vector3 lookPosition)
        {
            Vector3 direction = (lookPosition - cachedPosition);
            direction.x = 0f;
            direction.z = 0f;
            if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion desiredRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
                float rotationSpeed = 1f;
                targetRotation = Quaternion.Slerp(targetRotation, desiredRotation, rotationSpeed * Time.deltaTime);
            }
        }

        private void HandleAttack()
        {
            if (currentTarget == null)
            {
                currentState = State.Hunt;
                return;
            }

            // During mind control, don't move automatically during attack
            if (mindControl)
            {
                // Let mind control movement handle positioning
                float min2 = sk_gunship_burst_rate_min.GetInt();
                float max2 = sk_gunship_burst_rate_max.GetInt();
                float rate2 = UnityEngine.Random.Range(min2, max2);
                if (Time.time - lastMachineGunTime >= rate2 && !isAttacking)
                {
                    if (currentBurstCount <= 0)
                    {
                        StartNamedCoroutine("MachineGunBurst", FireMachineGunBurst());
                    }
                }
                return;
            }

            // Set desiredAttackY when entering Attack state
            if (desiredAttackY == 0f)
                desiredAttackY = transform.position.y;

            float distanceToTarget = Vector3.Distance(cachedPosition, currentTarget.position);

            if (distanceToTarget > attackRange + 15f)
            {
                currentState = State.Hunt;
                desiredAttackY = 0f; // Reset when leaving attack
                return;
            }

            Vector3 toTarget = currentTarget.position - cachedPosition;
            Vector3 strafeDirection = Vector3.Cross(toTarget.normalized, Vector3.up).normalized;

            float circleRadius = attackRange * 0.8f;
            float strafeOffset = Mathf.Sin(Time.time * 0.7f) * 15f;
            float targetY = transform.position.y;

            Vector3 idealPosition = currentTarget.position +
                                   (cachedPosition - currentTarget.position).normalized * circleRadius +
                                   strafeDirection * strafeOffset;
            idealPosition.y = targetY;
            // Obstacle avoidance
            Vector3 avoidance = AvoidObstacles();
            if (avoidance != Vector3.zero)
                idealPosition += avoidance;

            SetTargetMovement(idealPosition, maxSpeed * 0.7f);

            // Set target direction: left/right = player, up/down = velocity
            Vector3 lookDirection = new Vector3(
                currentTarget.position.x - cachedPosition.x,
                rb != null ? rb.velocity.y : 0f,
                currentTarget.position.z - cachedPosition.z
            );
            if (lookDirection.sqrMagnitude > 0.001f)
            {
                SetTargetRotation(cachedPosition + lookDirection);
            }
            float min = sk_gunship_burst_rate_min.GetInt();
            float max = sk_gunship_burst_rate_max.GetInt();
            float rate = UnityEngine.Random.Range(min, max);
            if (Time.time - lastMachineGunTime >= rate && !isAttacking)
            {
                if (currentBurstCount <= 0)
                {
                    StartNamedCoroutine("MachineGunBurst", FireMachineGunBurst());
                }
            }
        }
        private Vector3 AvoidObstacles()
        {
            Vector3 avoidance = Vector3.zero;
            Vector3[] directions = {
        transform.forward,
        transform.forward + transform.right * 0.5f,
        transform.forward - transform.right * 0.5f,
        transform.forward + transform.up * 0.3f,
        transform.forward - transform.up * 0.3f
    };

            foreach (Vector3 dir in directions)
            {
                if (Physics.Raycast(transform.position, dir, out RaycastHit hit, obstacleAvoidanceRange, obstacleLayer))
                {
                    Vector3 avoidDir = Vector3.Reflect(dir, hit.normal);
                    float strength = (obstacleAvoidanceRange - hit.distance) / obstacleAvoidanceRange;
                    avoidance += avoidDir * strength * obstacleAvoidanceForce;
                }
            }
            return avoidance;
        }

        private void HandleEvade()
        {
            desiredAttackY = 0f;
            evasionTimer -= Time.deltaTime;

            Vector3 evasionDirection = Vector3.zero;
            if (currentTarget != null)
            {
                Vector3 toTarget = (cachedPosition - currentTarget.position).normalized;
                Vector3 lateralDirection = Vector3.Cross(toTarget, Vector3.up);

                evasionDirection = toTarget * 0.6f +
                                  lateralDirection * UnityEngine.Random.Range(-1f, 1f) * 0.8f +
                                  Vector3.up * UnityEngine.Random.Range(-0.3f, 0.7f);
            }
            else
            {
                evasionDirection = UnityEngine.Random.insideUnitSphere;
                evasionDirection.y = Mathf.Abs(evasionDirection.y) * 0.5f;
            }

            Vector3 evasionTarget = cachedPosition + evasionDirection * 25f;
            SetTargetMovement(evasionTarget, maxSpeed * 1.2f);

            if (evasionTimer <= 0f)
            {
                currentState = currentTarget != null ? State.Attack : State.Patrol;
            }
        }

        private void SetTargetMovement(Vector3 targetPosition, float speed)
        {
            Vector3 direction = (targetPosition - cachedPosition).normalized;

            if (isIn2DMode)
            {
                targetPosition.y = lockedYPosition;
                direction = (targetPosition - cachedPosition);
                direction.y = 0f;
                direction.Normalize();
            }

            targetVelocity = direction * Mathf.Min(speed, maxSpeed);
        }

        private void SetTargetRotation(Vector3 lookPosition)
        {
            Vector3 direction = (lookPosition - cachedPosition).normalized;
            if (direction != Vector3.zero)
            {
                targetRotation = Quaternion.LookRotation(direction);
            }
        }

        private void OnCollisionEnter()
        {
            if (IsDead)
            {
                this.gameObject.GetComponent<ExplosiveObject>()?.Explode();

                var audioSources = this.gameObject.GetComponents<AudioSource>();
                var aSChildren = this.gameObject.GetComponentsInChildren<AudioSource>();
                var animators = this.gameObject.GetComponentsInChildren<Animator>();

                StartNamedCoroutine("SlowAndDestroyAudioAnim", SlowAndDestroyAudioAnim(audioSources, aSChildren, animators));
            }
        }

        private IEnumerator SlowAndDestroyAudioAnim(AudioSource[] audioSources, AudioSource[] aSChildren, Animator[] animators)
        {
            float duration = 10f;
            float elapsed = 0f;

            float[] origPitches = new float[audioSources.Length];
            for (int i = 0; i < audioSources.Length; i++)
                origPitches[i] = audioSources[i] != null ? audioSources[i].pitch : 1f;

            float[] origChildPitches = new float[aSChildren.Length];
            for (int i = 0; i < aSChildren.Length; i++)
                origChildPitches[i] = aSChildren[i] != null ? aSChildren[i].pitch : 1f;

            float[] origAnimSpeeds = new float[animators.Length];
            for (int i = 0; i < animators.Length; i++)
                origAnimSpeeds[i] = animators[i] != null ? animators[i].speed : 1f;

            while (elapsed < duration)
            {
                float t = 1f - (elapsed / duration);
                for (int i = 0; i < audioSources.Length; i++)
                {
                    if (audioSources[i] != null)
                        audioSources[i].pitch = Mathf.Lerp(0f, origPitches[i], t);
                }
                for (int i = 0; i < aSChildren.Length; i++)
                {
                    if (aSChildren[i] != null)
                        aSChildren[i].pitch = Mathf.Lerp(0f, origChildPitches[i], t);
                }
                for (int i = 0; i < animators.Length; i++)
                {
                    if (animators[i] != null)
                        animators[i].speed = Mathf.Lerp(0f, origAnimSpeeds[i], t);
                }
                elapsed += Time.deltaTime;
                yield return null;
            }

            for (int i = 0; i < audioSources.Length; i++)
            {
                if (audioSources[i] != null)
                    audioSources[i].pitch = 0f;
            }
            for (int i = 0; i < aSChildren.Length; i++)
            {
                if (aSChildren[i] != null)
                    aSChildren[i].pitch = 0f;
            }
            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i] != null)
                    animators[i].speed = 0f;
            }

            for (int i = 0; i < audioSources.Length; i++)
            {
                if (audioSources[i] != null)
                {
                    Destroy(audioSources[i]);
                }
            }

            for (int i = 0; i < aSChildren.Length; i++)
            {
                if (aSChildren[i] != null)
                {
                    Destroy(aSChildren[i]);
                }
            }

            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i] != null)
                {
                    Destroy(animators[i]);
                }
            }
        }

        private void ApplyMovementForces()
        {
            if (rb == null || targetVelocity.magnitude < 0.001f)
                return;

            Vector3 currentVelocity = rb.velocity;
            Vector3 velocityDifference = targetVelocity - currentVelocity;

            Vector3 thrustForce = velocityDifference * acceleration;

            float maxThrustForce = acceleration * rb.mass;
            if (thrustForce.magnitude > maxThrustForce)
            {
                thrustForce = thrustForce.normalized * maxThrustForce;
            }

            if (isIn2DMode)
            {
                targetVelocity.y = 0f;
            }

            rb.AddForce(thrustForce, ForceMode.Force);

            Vector3 horizontalVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);
            if (horizontalVelocity.magnitude > 1f)
            {
                Vector3 bankDirection = Vector3.Cross(horizontalVelocity.normalized, Vector3.up);
                float bankAmount = Vector3.Dot(velocityDifference, bankDirection) * 0.5f;

                Vector3 bankTorque = transform.forward * bankAmount * turnSpeed;
                rb.AddTorque(bankTorque, ForceMode.Force);
            }

            if (targetRotation != Quaternion.identity)
            {
                Vector3 targetForward = targetRotation * Vector3.forward;
                Vector3 currentForward = transform.forward;

                Vector3 rotationAxis = Vector3.Cross(currentForward, targetForward);
                float rotationAngle = Vector3.Angle(currentForward, targetForward);

                if (rotationAngle > 0.1f)
                {
                    Vector3 torque = rotationAxis.normalized * rotationAngle * turnSpeed * rb.mass;
                    rb.AddTorque(torque, ForceMode.Force);
                }
            }

            Debug.Log($"GunShip Thrust: {thrustForce.magnitude:F2}, Velocity: {currentVelocity.magnitude:F2}");
        }

        private void ApplyStabilizationForces()
        {
            Vector3 angularVel = rb.angularVelocity;

            Vector3 currentUp = transform.up;
            Vector3 targetUp = Vector3.up;
            Vector3 uprightTorque = Vector3.Cross(currentUp, targetUp) * uprightForce;
            rb.AddTorque(uprightTorque, ForceMode.Force);

            if (angularVel.magnitude > 0.1f)
            {
                Vector3 dampingTorque = -angularVel * stabilizationForce;
                rb.AddTorque(dampingTorque, ForceMode.Force);
            }

            Vector3 linearVel = rb.velocity;
            if (linearVel.magnitude > 0.1f)
            {
                Vector3 dragForce = -linearVel * rb.drag * linearVel.magnitude;
                rb.AddForce(dragForce, ForceMode.Force);
            }

            if (currentState == State.Attack || currentState == State.Patrol)
            {
                Vector3 stabilityForce = -rb.velocity * 0.5f;

                if (isIn2DMode)
                    stabilityForce.y = 0f;
                else
                    stabilityForce.y *= 0.1f;

                rb.AddForce(stabilityForce, ForceMode.Force);
            }
        }

        [ExtremelyDeprecated]
        private void UpdateArmTracking()
        {
            /*Vector3 forwardDirection = transform.forward;
            Vector3 upDirection = transform.up;

            Vector3 aimDirection = currentTarget != null
                ? (currentTarget.position - cachedPosition).normalized
                : forwardDirection;

            if (middleBodyTransform != null)
            {
                Vector3 localAimDir = transform.InverseTransformDirection(aimDirection);
                float yaw = Mathf.Clamp(Mathf.Atan2(localAimDir.x, localAimDir.z) * Mathf.Rad2Deg, -maxBodyRotationAngle, maxBodyRotationAngle);
                float pitch = Mathf.Clamp(Mathf.Asin(-localAimDir.y) * Mathf.Rad2Deg, -maxBodyRotationAngle * 0.5f, maxBodyRotationAngle * 0.5f);

                Quaternion targetRot = initialMiddleBodyRotation * Quaternion.Euler(pitch, yaw, 0);
                middleBodyTransform.localRotation = Quaternion.Slerp(middleBodyTransform.localRotation, targetRot, middleBodyTrackingSpeed * Time.deltaTime);
            }

            if (leftArmBone != null && rightArmBone != null && gunMounts != null)
            {
                foreach (var mount in gunMounts)
                {
                    if (mount == null) continue;

                    Vector3 mountForward = mount.forward;
                    Vector3 mountAimDir = currentTarget != null
                        ? (currentTarget.position - mount.position).normalized
                        : mountForward;

                    Vector3 localMountDir = mount.InverseTransformDirection(mountAimDir).normalized;

                    float yaw = Mathf.Clamp(Mathf.Atan2(localMountDir.x, localMountDir.z) * Mathf.Rad2Deg, -maxArmRotationAngle, maxArmRotationAngle);
                    float pitch = Mathf.Clamp(Mathf.Asin(-localMountDir.y) * Mathf.Rad2Deg, -maxArmRotationAngle, maxArmRotationAngle);

                    Quaternion leftTargetRot = initialLeftArmRotation * Quaternion.Euler(pitch * 0.8f, yaw, 0);
                    leftArmBone.localRotation = Quaternion.Slerp(leftArmBone.localRotation, leftTargetRot, armTrackingSpeed * Time.deltaTime);

                    Quaternion rightTargetRot = initialRightArmRotation * Quaternion.Euler(pitch * 0.8f, -yaw, 0);
                    rightArmBone.localRotation = Quaternion.Slerp(rightArmBone.localRotation, rightTargetRot, armTrackingSpeed * Time.deltaTime);

                    break;
                }
            }*/
        }

        [ExtremelyDeprecated]
        private void UpdatePropeller()
        {
            /*if (propellerRotator != null)
            {
                float spinSpeedScaled = propellerSpeed * (1f + rb.velocity.magnitude / maxSpeed);
                propellerRotator.Rotate(Vector3.forward, spinSpeedScaled * Time.deltaTime);
            }*/
        }

        private void ResetBoneRotations()
        {
            /*if (middleBodyTransform != null)
            {
                middleBodyTransform.localRotation = Quaternion.Slerp(
                    middleBodyTransform.localRotation,
                    initialMiddleBodyRotation,
                    middleBodyTrackingSpeed * 0.5f * Time.deltaTime);
            }

            if (leftArmBone != null)
            {
                leftArmBone.localRotation = Quaternion.Slerp(
                    leftArmBone.localRotation,
                    initialLeftArmRotation,
                    armTrackingSpeed * 0.5f * Time.deltaTime);
            }

            if (rightArmBone != null)
            {
                rightArmBone.localRotation = Quaternion.Slerp(
                    rightArmBone.localRotation,
                    initialRightArmRotation,
                    armTrackingSpeed * 0.5f * Time.deltaTime);
            }*/
        }

        private void SetRandomPatrolTarget()
        {
            for (int i = 0; i < 3; i++)
            {
                var airNode = GPhys.Types.PathFinder.GetRandomAirNode(transform.position.y);
                if (airNode != null)
                    patrolAirNodes[i] = airNode.Position;
                else
                    patrolAirNodes[i] = transform.position + UnityEngine.Random.insideUnitSphere * 120f;
            }
            currentPatrolNodeIndex = 0;
            patrolTarget = patrolAirNodes[currentPatrolNodeIndex];
        }

        protected override void OnTakeDamage(float damage)
        {
            base.OnTakeDamage(damage);
            // PlayAnimation("hurt", 0.1f, 0);
        }

        public Vector3 currentInaccurateShootPoint;

        private IEnumerator FireMachineGunBurst()
        {
            isAttacking = true;
            int max = sk_gunship_burst_size.GetInt();
            int min = sk_gunship_burst_size.GetInt() / 2;
            int burstRounds = UnityEngine.Random.Range(min, max + 1);
            int totalRounds = burstRounds;
            Vector3 randomOffset = new Vector3(
                UnityEngine.Random.Range(-8f, 8f),
                UnityEngine.Random.Range(-5f, 5f),
                UnityEngine.Random.Range(-8f, 8f)
            );

            PlayWeaponSound(new AudioClip[] { machineGunSounds[0] });
            yield return new WaitForSeconds(machineGunSounds[0].length);

            ToggleWeaponShootLoop(true);

            while (burstRounds > 0 && currentTarget != null && (currentState == State.Attack || mindControl))
            {
                float accuracy = (burstRounds <= 3) ? 1f : 1f - ((float)(burstRounds - 3) / (totalRounds - 3));
                Vector3 targetPos = currentTarget.position;
                Vector3 inaccurateTargetPos = Vector3.Lerp(targetPos + randomOffset, targetPos, accuracy);
                FireMachineGun(inaccurateTargetPos);
                burstRounds--;
                yield return new WaitForSeconds(0.1f);
            }

            ToggleWeaponShootLoop(false);

            PlayWeaponSound(new AudioClip[] { machineGunSounds[1] });
            yield return new WaitForSeconds(machineGunSounds[1].length);

            isAttacking = false;
            currentBurstCount = 0;
        }

        public bool isToggledWeaponLoop = false;

        public void ToggleWeaponShootLoop(bool on)
        {
            if (on)
            {
                weaponAudioSource.clip = PrecacheAsset<AudioClip>(isPlasmaGunship ? "plasmaship_gunship_fire_loop1" : "gunship_weapon_fire_loop6");
                weaponAudioSource.loop = true;
                weaponAudioSource.Play();
                isToggledWeaponLoop = true;
            }
            else
            {
                weaponAudioSource.loop = false;
                weaponAudioSource.Stop();
                isToggledWeaponLoop = false;
            }
        }

        private void FireMachineGun(Vector3 targetPosition)
        {
            if (gunMounts == null || gunMounts.Length == 0) return;

            Transform gunMountTransform = gunMounts[0];
            if (gunMountTransform == null) return;

            Vector3 shootDirection = (targetPosition - gunMountTransform.position).normalized;
            lastMachineGunTime = Time.time;

            if (muzzleFlashParticleSystem != null)
            {
                muzzleFlashParticleSystem.transform.rotation = Quaternion.LookRotation(shootDirection);
                muzzleFlashParticleSystem.Play();
            }

            Vector3 finalPos;
            if (Physics.Raycast(gunMountTransform.position, shootDirection, out RaycastHit hitInfo, attackRange))
            {
                finalPos = hitInfo.point;
            }
            else
            {
                finalPos = gunMountTransform.position + shootDirection * attackRange;
            }

            List<Transform> ignoredTransforms = new List<Transform>() { this.transform };

            ShootLibrary.Instance.FireShot(isPlasmaGunship ? BulletType.PlasmaGunshipFlechette : BulletType.AR2,
                gunMountTransform.position,
                finalPos,
                gunMountTransform,
                (t, f, r) => { if (currentRocketTarget != null) { if (t == currentRocketTarget.transform) { currentRocketTarget.ShotDown(); } } },
                1,
                ignoredTransforms);
            currentInaccurateShootPoint = finalPos;
        }

        private IEnumerator ShowLineRenderer(LineRenderer lineRenderer, Vector3 startPos, Vector3 endPos)
        {
            if (lineRenderer == null) yield break;

            lineRenderer.enabled = true;
            lineRenderer.SetPosition(0, startPos);
            lineRenderer.SetPosition(1, endPos);

            yield return new WaitForSeconds(lineDisplayTime);

            lineRenderer.enabled = false;
        }

        private void DealDamageToTarget(float damage)
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.bodyCollider.transform.root)
            {
                GTHealth.Instance.Damage(damage);
            }
            else if (currentTarget.TryGetComponent(out Headcrab headcrab))
            {
                headcrab.TakeDamage(damage);
            }
            else if (currentTarget.TryGetComponent(out Houndeye houndeye))
            {
                houndeye.TakeDamage(damage);
            }
            else if (currentTarget.TryGetComponent(out ClassicBullSquid bullSquid))
            {
                bullSquid.TakeDamage(damage);
            }
        }

        private IEnumerator PlayEngineSounds()
        {
            while (!isDead)
            {
                if (rb.velocity.magnitude > 1f)
                {
                    PlaySound(engineSounds);
                }
                yield return new WaitForSeconds(engineSoundInterval);
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                currentState = parsedState;
                HandleStateChange();
            }
        }

        private IEnumerator UpdateActiveTargets()
        {
            while (!isDead)
            {
                ActiveTargets.Clear();
                var allNPCs = Plugin.EmulateFindGNPC();
                int count = allNPCs.Length;
                for (int i = 0; i < count; i++)
                {
                    var npc = allNPCs[i];
                    if (npc != null && npc.gameObject.activeInHierarchy && npc != this)
                    {
                        ActiveTargets.Add(npc.gameObject);
                    }
                }
                Rocket.activeRockets.ForEach(r =>
                {
                    if (r != null && r.gameObject.activeInHierarchy)
                        ActiveTargets.Add(r.gameObject);
                });
                yield return new WaitForSeconds(10f);
            }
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

        private void PlayWeaponSound(AudioClip[] clips)
        {
            if (clips != null && clips.Length > 0 && weaponAudioSource != null)
            {
                AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
                if (clip != null)
                    weaponAudioSource.PlayOneShot(clip);
            }
        }
    }
}
