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
using System.Linq;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class DropShip : GNPC
    {
        public override string NpcClass => "Combine";

        public class DropshipOverrideDropPoint : MonoBehaviour
        {
            public DropShip dropshipThatSawUs;
            public bool openContainer = false;

        }

        private enum State
        {
            Idle,
            Patrol,
            Hunt,
            Approaching,
            Deploying,
            SpawningUnits,
            Retreating,
            PickingUpContainer,
            DroppingContainer,
            Dead
        }

        private State currentState = State.Patrol;

        private const float UNIT = 0.019f;                           
        private const float DROPSHIP_MAX_SPEED = 1056.0f;           
        private const float DROPSHIP_ACCEL_RATE = 300f;          
        private const float DROPSHIP_GRAVITY = 384f;                
        private const float HELICOPTER_THINK_INTERVAL = 0.1f;      
        private const float DROPSHIP_MAX_LAND_TILT = 2.5f;         

        private Vector3 m_vecAngAcceleration = Vector3.zero;      
        private Vector3 m_localAngularVelocity = Vector3.zero;    
        private Vector3 m_localAngles = Vector3.zero;             
        private bool m_bAnglesInitialized = false;
        private float m_flFlightTickAccum = 0f;
        private float m_flForce = 0f;

        private enum LandingState { None, LevelOut, Descend, Touchdown, Unloading, Liftoff }
        private LandingState m_landState = LandingState.None;
        private float m_flLandingSpeed = 0f;
        private float m_existPitch = 0f;
        private float m_existRoll = 0f;
        private float m_flTimeTakeOff = 0f;
        private bool m_bDropReleased = false;
        private bool m_deployingStrider = false;
        private Strider m_droppedStrider;
        private Vector3 m_striderDropPoint;

        public float dropApproachHeight = 12f;
        public float dropTouchdownAltitude = 2.0f;
        public float dropStriderHoverHeight = 9f;          // hold this far above the strider's drop point while it deploys
        private const float STRIDER_DEPLOY_TIME = 6.05f;      // matches Strider's "Deploy" animation length
        private const float STRIDER_LOOK_DISTANCE = 40f;      // face the strider's forward * this while holding
        public float dropLiftoffHeight = 10f;
        public float dropLandYawSpeed = 60f;

        public float cruiseSpeed = DROPSHIP_MAX_SPEED;
        public float maxSpeed = 900f;
        public float acceleration = DROPSHIP_ACCEL_RATE;
        public float turnSpeed = 45f;
        public float uprightForce = 20f;
        public float stabilizationForce = 15f;
        public float hoverHeight = 35f;

        public float maxBankAngle = 15f;
        public float maxPitchAngleUp = 95f;
        public float maxPitchAngleDown = 25f;
        public float bankSensitivity = 1.2f;
        public float stabilizationSpeed = 2f;
        public float rotationDamping = 4f;

        public float detectionRange = 100f;
        public float deploymentRange = 80f;
        public float retreatRange = 150f;
        public int maxUnitsToSpawn = 7;
        public float unitSpawnInterval = 2f;
        public float deploymentTime = 15f;

        public Rigidbody rb;
        public Animator animator;
        public AudioSource engineAudioSource;
        public AudioSource alarmAudioSource;
        public ParticleSystem[] engineEffects;
        public ParticleSystem deploymentEffect;
        public Transform containerAttachment;
        public GameObject containerPrefab;

        public AudioClip[] engineSounds;
        public AudioClip[] alarmSounds;
        public AudioClip[] deploymentSounds;

        private Vector3 m_vecDesiredFaceDir = Vector3.forward;
        private Vector3 m_vecTargetPosition;
        private float m_flGoalSpeed = 0f;
        private Vector3 m_vecRandomOffset = Vector3.zero;
        private float m_flRandomOffsetTime = -100f;

        private Vector3 previousPosition;
        private float currentBankAngle = 0f;
        private float currentPitchAngle = 0f;

        private Transform currentTarget;
        private Vector3 deploymentPosition;
        private Vector3 patrolTarget;
        private GameObject activeContainer;
        private int unitsSpawned = 0;
        private float lastUnitSpawnTime = 0f;
        private float deploymentStartTime = 0f;
        private bool isDeploying = false;

        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 25f;
        private bool mindControlDeploying = false;
        private bool mindControlDeployDebounce = false;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.6f;

        private float moveXAnimPID_Integral = 0f;
        private float moveXAnimPID_LastError = 0f;
        private float moveZAnimPID_Integral = 0f;
        private float moveZAnimPID_LastError = 0f;

        private const float animPID_Kp = 2.0f;
        private const float animPID_Ki = 0.5f;
        private const float animPID_Kd = 0.2f;

        public bool startWithContainer = true;
        private Container activeDropShipContainer;
        private float lastShootTime = 0f;
        private float shootInterval = 0.11f;

        private const float DROP_HOVER_HEIGHT = 1f;
        private const float ENEMY_NEAR_DIST = 40f;
        private const float PLAYER_NEAR_DIST = 40f;
        private const float CLEAN_SPOT_RADIUS = 8f;
        private const float FLATNESS_THRESHOLD = 0.95f;

        private const float CONTAINER_PICKUP_Y_OFFSET = -0.6750818f;
        private const float PICKUP_VERTICAL_THRESHOLD = 0.15f;
        private const float PICKUP_HORIZONTAL_THRESHOLD = 2.0f;

        private Container cachedNearestContainer = null;

        private Vector3 cachedPickupSpot = Vector3.zero;
        private Vector3 cachedDropSpot = Vector3.zero;
        private bool hasCalculatedPickupSpot = false;
        private bool hasCalculatedDropSpot = false;

        private Vector3 m_vecOptimalPickupPosition = Vector3.zero;
        private Quaternion m_quatOptimalPickupRotation = Quaternion.identity;
        private bool m_bRecalculatePickupTransform = true;
        private float m_flPickupPrecisionThreshold = 0.5f;
        private float m_flRotationPrecisionThreshold = 5f;

        private Vector3 m_vecAvoidanceForce = Vector3.zero;
        private float m_flAvoidanceUpdateTime = -100f;
        private const float AVOIDANCE_UPDATE_INTERVAL = 0.05f;
        private const float AVOIDANCE_LOOKAHEAD_DIST = 30f;
        private const float AVOIDANCE_SPHERE_RADIUS = 4.5f;
        private const float AVOIDANCE_SIDE_ANGLE = 35f;
        private const int AVOIDANCE_SIDE_RAYS = 5;
        private const float AVOIDANCE_FORCE_SCALE = 18f;
        private const float AVOIDANCE_PREDICT_TIME = 1.8f;
        private const float PATHTRACK_REACH_DISTANCE = 22f;

        public bool canBeSpawnedWithStrider = true; // ~1 in 5 dropships carry a strider container
        public bool forceStriderSpawn = false;
        public bool isCarriedStrider = false;

        private float containerPickupLerpSpeed = 6f;
        private bool isContainerBeingPulled = false;


        public bool isFriendly = false;

        #region Oral Dropship Settings
        public bool OralDropship = false;
        private const string Oral_DeployIdle = "oral_deploy_idle";
        private const string Oral_FlyingIdle = "oral_flying_idle";
        private const string Oral_LiftOff = "oral_liftoff";
        private const string Oral_AboutToLand = "oral_about_to_land";
        public string currentOralAnim = "";
        private float oralLandedTimer = 0f;
        private bool oralHasDeployed = false;
        private Coroutine oralDeployCoroutine = null;
        #endregion

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 700f;
            isDangerous = true;
            isMachineryOrPowerful = true;

            containerPrefab = Plugin.Instance.DropshipContainerPrefab;

            base.Start();

            InitializeComponents();
            SetupAudio();
            SetRandomPatrolTarget();

            previousPosition = transform.position;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            cameraDistance = 40f;
            cameraHeight = 8f;
        }

        private void InitializeComponents()
        {
            if (OralDropship)
            {
                oralDeployTransform = transform.FindBone("Deploy") ?? this.transform;
                cruiseSpeed *= 1.6f;    
                maxSpeed *= 1.6f;
                turnSpeed *= 1.3f;
            }

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            rb.useGravity = false;

            animator = GetComponentInChildren<Animator>();

            engineAudioSource = GetComponent<AudioSource>();
            if (engineAudioSource == null)
                engineAudioSource = gameObject.AddComponent<AudioSource>();

            var audioSources = GetComponents<AudioSource>();
            if (audioSources.Length > 1)
                alarmAudioSource = audioSources[1];
            else
            {
                var alarmAudio = new GameObject("AlarmAudio");
                alarmAudio.transform.SetParent(transform, false);
                alarmAudioSource = alarmAudio.AddComponent<AudioSource>();
            }

            if (containerAttachment == null)
                containerAttachment = FindBone("D_ship.cargo_attachment") ?? transform;

            if (!OralDropship && (forceStriderSpawn || (canBeSpawnedWithStrider && Random.Range(0, 5) == 0)))
            {
                Strider stri = Plugin.Instance.SpawnStrider(transform.position, transform.rotation) as Strider;
                if (stri != null)
                {
                    stri.StartCarried = true;
                    stri.ourDropship = this;

                    Strider.DropShipStriderContainer container = stri.gameObject.AddComponent<Strider.DropShipStriderContainer>();
                    container.strider = stri; // required so the container can deploy the strider on drop

                    isCarriedStrider = true;
                    // GrabContainer parents it under us; Strider.FixedUpdate applies the hang offset.
                    GrabContainer(container);
                }
            }
            if (startWithContainer)
            {
                GrabContainer();
            }
        }

        public void GrabContainer(Container container = null)
        {
            if (activeDropShipContainer == null)
            {
                // Strider cargo is special: the Strider itself is the container. Parent it under the
                // dropship root (Strider.FixedUpdate keeps it at the correct hang offset) and skip the
                // normal container setup, which would strip the Strider's own body and colliders.
                if (container is Strider.DropShipStriderContainer striderContainer)
                {
                    GameObject striderObj = striderContainer.gameObject;
                    striderObj.transform.SetParent(transform, true);
                    activeDropShipContainer = striderContainer;
                    activeContainer = striderObj;
                    isCarriedStrider = true;
                    return;
                }

                GameObject containerObj = null;

                if (OralDropship)
                {
                    containerObj = new GameObject("OralDropshipContainer");
                    containerObj.transform.SetParent(containerAttachment, true);
                    containerObj.transform.localPosition = Vector3.zero;
                    containerObj.transform.localRotation = Quaternion.identity;
                    activeDropShipContainer = containerObj.AddComponent<OralDropshipContainer>();
                }
                else if (containerPrefab != null)
                {
                    if (container == null)
                    {
                        containerObj = Instantiate(containerPrefab, containerAttachment.position, containerAttachment.rotation);
                    }
                    else
                    {
                        containerObj = container.gameObject;
                    }

                    Destroy(containerObj.GetComponent<Rigidbody>());
                    containerObj.transform.SetParent(containerAttachment, true);
                    containerObj.transform.localPosition = Vector3.zero;
                    containerObj.transform.localRotation = Quaternion.identity;

                    if (containerObj.GetComponent<Container>() == null)
                    {
                        if (!isFriendly)
                        {
                            activeDropShipContainer = containerObj.AddComponent<DropShipContainer>();
                        }
                        else
                        {
                            activeDropShipContainer = containerObj.AddComponent<RideableContainer>();
                        }
                    }
                    else
                    {
                        activeDropShipContainer = containerObj.GetComponent<Container>();
                    }

                    if (activeDropShipContainer.GetType() == typeof(DropShipContainer) || activeDropShipContainer.GetType() == typeof(RideableContainer))
                    {
                        DropShipContainer cont = activeDropShipContainer as DropShipContainer;
                        cont.spawnPoint = activeDropShipContainer.transform.FindBone("DS_Container.Base");
                        cont.shooterAttachment = activeDropShipContainer.transform.FindBone("GunRot");
                        cont.animator = containerObj.GetComponentInChildren<Animator>();
                        activeDropShipContainer.FindBone("Colliders").gameObject.SetActive(false);
                    }
                    activeDropShipContainer.OnPickup();
                }

                activeContainer = containerObj;
            }
        }

        private void SetupAudio()
        {
            engineAudioSource.spatialBlend = 1f;
            engineAudioSource.rolloffMode = AudioRolloffMode.Linear;
            engineAudioSource.maxDistance = 200f;
            engineAudioSource.loop = true;

            alarmAudioSource.spatialBlend = 1f;
            alarmAudioSource.rolloffMode = AudioRolloffMode.Linear;
            alarmAudioSource.maxDistance = 150f;

            if (engineSounds != null && engineSounds.Length > 0)
            {
                engineAudioSource.clip = engineSounds[0];
                engineAudioSource.Play();
            }
        }

        private void HandleMindControlInput()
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
                mindControlDeploying = mouse.leftButton.wasPressedThisFrame;

                if (mindControlDeploying && !mindControlDeployDebounce)
                {
                    mindControlDeployDebounce = true;
                    if (currentState != State.Deploying && currentState != State.SpawningUnits)
                    {
                        StartDeployment();
                    }
                }
                else if (!mindControlDeploying)
                {
                    mindControlDeployDebounce = false;
                }
            }

            if (mindControlMovementInput.magnitude > 0.1f && mindControlCamera != null)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;
                Vector3 cameraUp = Vector3.up;

                cameraForward.y = 0;
                cameraForward.Normalize();

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x +
                                       cameraUp * mindControlMovementInput.y) * mindControlSpeed;

                m_vecTargetPosition = transform.position + worldMovement;
                m_vecDesiredFaceDir = cameraForward;
            }
            else
            {
                m_vecTargetPosition = transform.position;
            }
        }

        public bool hasContainerAnim = false;
        public override void FixedUpdate()
        {
            if (isDead) return;

            base.FixedUpdate();

            if (mindControl && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
            }
        }

        protected override void Think()
        {
            if (isDead) return;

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

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
        }

        private void Update()
        {
            if (isDead) return;

            base.Update();

            if (mindControl)
            {
                HandleMindControlMovement();
            }
            else
            {
                HandleFlightMovement();
            }

            if (currentState == State.PickingUpContainer)
            {
                SmoothPullContainerToAttachment();
            }

            stabilizationStrength = Mathf.Lerp(stabilizationStrength, targetStabilizationStrength, Time.deltaTime * stabilizationLerpSpeed);

            UpdateFlightPhysics();
            UpdateStabilization();
            UpdateAudio();

            AnimationUpdate();

            HandleContainerShooting();

            if (OralDropship)
            {
                if (currentState == State.DroppingContainer)
                {

                    if (!oralHasDeployed)
                    {
                        bool ShouldDeploy = transform.position.isCloseTo(cachedDropSpot, 4f);
                        float vel = ShouldDeploy ? rb != null ? rb.velocity.magnitude : 0f : 0f;
                        if (ShouldDeploy)
                        {
                            if (vel < 2f)
                            {
                                oralLandedTimer += Time.deltaTime;
                                if (oralLandedTimer >= 2f)
                                {
                                    oralHasDeployed = true;
                                    if (oralDeployCoroutine == null && oralDeployTransform != null)
                                    {
                                        oralDeployCoroutine = StartCoroutine(Oral_DeployHeadcrabs(oralDeployTransform));
                                    }
                                }
                            }
                            else
                            {
                                oralLandedTimer = 0f;
                            }
                        }
                        else
                        {
                            oralLandedTimer = 0f;
                        }
                    }
                    else
                    {
                        float vel = rb != null ? rb.velocity.magnitude : 0f;
                        if (vel > 4f)
                        {
                            oralHasDeployed = false;
                            oralLandedTimer = 0f;
                            if (oralDeployCoroutine != null)
                            {
                                StopCoroutine(oralDeployCoroutine);
                                oralDeployCoroutine = null;
                            }
                        }
                    }
                }
            }
        }

        private Vector3 FindOptimalDropOrPickupSpot(bool forPickup)
        {
            List<Transform> targets = new List<Transform>();
            if (!forPickup)
            {
                targets.AddRange(sharedPotentialTargets.Where(t => t != null && t != GlobalGorillaTransform));
                if (GlobalGorillaTransform != null)
                    targets.Add(GlobalGorillaTransform);
            }
            else
            {
                var containers = FindObjectsOfType<Container>();
                targets.AddRange(containers.Select(c => c.transform));
            }

            PathFinder.PathNode bestNode = null;
            float bestScore = float.MaxValue;

            foreach (var node in PathFinder.Nodes)
            {
                if (node.Type != PathFinder.PathNode.NodeType.Ground)
                    continue;

                float minDist = targets.Count > 0 ? targets.Min(t => Vector3.Distance(node.Position, t.position)) : float.MaxValue;
                bool isNearTarget = minDist < (forPickup ? PLAYER_NEAR_DIST : ENEMY_NEAR_DIST);

                if (Physics.Raycast(node.Position + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 5f, groundLayer))
                {
                    float flatness = Vector3.Dot(hit.normal, Vector3.up);
                    if (flatness < FLATNESS_THRESHOLD)
                        continue;
                }
                else
                {
                    continue;
                }

                float score = isNearTarget ? minDist : 1000f + UnityEngine.Random.value * 100f;
                if (score < bestScore)
                {
                    bestScore = score;
                    bestNode = node;
                }
            }

            if (bestNode == null)
                bestNode = PathFinder.GetRandomGroundNode();

            float additive = !OralDropship ? isCarriedStrider ? 13.5f : 0f : 0.5f;
            return bestNode != null ? bestNode.Position + Vector3.up * (additive) : transform.position;
        }

        private void HandleContainerShooting()
        {
            if (activeDropShipContainer == null)
                return;

            if (activeDropShipContainer.GetType() != typeof(DropShipContainer))
            {
                Debug.LogWarning("Active container is not a DropShipContainer! Cannot shoot.");
                return;
            }
            DropShipContainer cont = activeDropShipContainer as DropShipContainer;

            Transform target = FindTargetWithinDistance(50f);
            if (target != null)
            {
                cont.shooterAttachment.position = target.position;

                if (Time.time - lastShootTime > shootInterval)
                {
                    ShootLibrary.Instance.FireAtTarget(
                        BulletType.AR2,
                        activeDropShipContainer.FindBone("ShootEnd"),
                        target, 5f
                    );
                    activeDropShipContainer.FindBone("vfx_Muzzle_LaserBlue").GetComponent<ParticleSystem>().Play();
                    activeDropShipContainer.FindBone("vfx_Muzzle_LaserBlue").GetComponent<AudioSource>().PlayOneShot(activeDropShipContainer.FindBone("vfx_Muzzle_LaserBlue").GetComponent<AudioSource>().clip);
                    lastShootTime = Time.time;
                }
            }
        }
        private void TryPickupContainer()
        {
            if (activeDropShipContainer != null) return;
            if (cachedNearestContainer == null) return;
            if (OralDropship) return;

            float dist = Vector3.Distance(transform.position, cachedNearestContainer.transform.position);
            if (dist < 3f)
            {
                GrabContainer(cachedNearestContainer);
                cachedNearestContainer = null;
            }
        }

        private bool isWaitingToDrop = false;

        private void TryDropContainer()
        {
            if (activeDropShipContainer == null || isWaitingToDrop) return;
            if (OralDropship) return;

            float distToDrop = Vector3.Distance(transform.position, m_vecTargetPosition);
            if (distToDrop < 6f)
            {
                if (activeDropShipContainer.usePreDropDelay)
                {
                    isWaitingToDrop = true;
                    rb.constraints = RigidbodyConstraints.FreezeRotation;
                    activeDropShipContainer.OnAboutToDrop(
                        activeDropShipContainer.preDropDelay,
                        () => {
                            isWaitingToDrop = false;
                            rb.constraints = RigidbodyConstraints.None;
                            ActuallyDropContainer();
                        }
                    );
                }
                else
                {
                    ActuallyDropContainer();
                }
            }
        }

        private void ActuallyDropContainer()
        {
            if (OralDropship) return; // the container is a part of us

            // Strider cargo: detach it, set it down on the ground at the drop spot, and let it
            // deploy itself. Handled before the generic rigidbody/collider setup below so we never
            // bolt a stray Rigidbody onto the Strider.
            if (activeDropShipContainer is Strider.DropShipStriderContainer striderCont)
            {
                Transform striderTransform = striderCont.transform;
                striderTransform.SetParent(null, true);

                // Find the floor under the strider, ignoring the strider itself and this ship.
                Vector3 groundPos = striderTransform.position;
                Vector3 probe = new Vector3(striderTransform.position.x, transform.position.y, striderTransform.position.z);
                if (TryGetGroundBelow(probe, 400f, striderTransform, out Vector3 floor))
                    groundPos = floor;

                striderTransform.rotation = Quaternion.Euler(0f, striderTransform.eulerAngles.y, 0f);

                m_droppedStrider = striderCont.strider;
                m_striderDropPoint = groundPos;
                m_deployingStrider = m_droppedStrider != null;
                m_flTimeTakeOff = Time.time + STRIDER_DEPLOY_TIME; // leave once the Deploy animation finishes

                striderCont.OnDrop(); // plays the Strider's deploy, then hands it back to its AI
                Destroy(striderCont, 0.01f);

                activeDropShipContainer = null;
                activeContainer = null;
                isCarriedStrider = false;
                return;
            }

            var containerTransform = activeDropShipContainer.transform;
            var containerRigidbody = activeDropShipContainer.AddComponent<Rigidbody>();
            var collidersBone = activeDropShipContainer.transform.FindBone("Colliders");
            Container cont = activeDropShipContainer;

            containerTransform.SetParent(null, true);

            if (containerRigidbody != null)
            {
                containerRigidbody.isKinematic = false;
                containerRigidbody.mass = 12f;
                containerRigidbody.angularDamping = 1.5f;
                containerRigidbody.velocity = Vector3.zero;
            }

            if (collidersBone != null && collidersBone.gameObject != null)
                collidersBone.gameObject.SetActive(true);

            activeDropShipContainer.OnDrop();
            activeDropShipContainer = null;
            activeContainer = null;
        }

        private Transform FindTargetWithinDistance(float maxDistance)
        {
            Transform bestTarget = null;
            float closest = float.MaxValue;
            foreach (var t in sharedPotentialTargets)
            {
                if (t == null) continue;
                float dist = Vector3.Distance(transform.position, t.position);
                if (dist < maxDistance && dist < closest)
                {
                    closest = dist;
                    bestTarget = t;
                }
            }
            return bestTarget;
        }
        private float animSmoothTime = 0.15f;

        private float currentMoveX;
        private float currentMoveZ;
        private float moveXVelocity;
        private float moveZVelocity;

        private float smoothedVelX;
        private float smoothedVelZ;
        private float smoothedVelXVelocity;
        private float smoothedVelZVelocity;
        public bool wasHover = false;
        private void Oral_OpenDoorAnim()
        {
        }
        private void Oral_CloseDoorAnim()
        {

        }
        private void PlayOralAnim(string anim)
        {
            if (currentOralAnim != anim && animator != null)
            {
                currentOralAnim = anim;
                animator.CrossFade(anim, 0.2f);
            }
        }

        public void AnimationUpdate()
        {
            const string moveXParam = "MoveX";
            const string moveZParam = "MoveZ";
            const string hoverParam = "isHover";
            if (OralDropship)
            {
                bool isDescending = rb != null && rb.velocity.y < -2f;
                bool isAscending = rb != null && rb.velocity.y > 2f;

                switch (currentState)
                {
                    case State.DroppingContainer:
                        if (transform.position.isCloseTo(cachedDropSpot, 12))
                        {
                            if (isDescending || (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit4, 10f, groundLayer) && hit4.distance < 12f))
                                PlayOralAnim(Oral_AboutToLand);
                            else if (rb.linearVelocity.magnitude < 2f)
                            {
                                PlayOralAnim(Oral_DeployIdle);
                            }
                        }
                        else
                        {
                            PlayOralAnim(Oral_FlyingIdle);
                        }
                        break;
                    case State.Approaching:
                        if (isDescending || (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit3, 10f, groundLayer) && hit3.distance < 12f))
                            PlayOralAnim(Oral_AboutToLand);
                        else
                            PlayOralAnim(Oral_FlyingIdle);
                        break;

                    case State.Deploying:
                    case State.SpawningUnits:
                        PlayOralAnim(Oral_DeployIdle);
                        break;

                    case State.PickingUpContainer:
                    case State.Patrol:
                        PlayOralAnim(Oral_FlyingIdle);
                        break;
                    case State.Retreating:
                        if (isAscending || (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit2, 10f, groundLayer) && hit2.distance > 12f))
                            PlayOralAnim(Oral_LiftOff);
                        break;

                    default:
                        PlayOralAnim(Oral_FlyingIdle);
                        break;
                }
                return;
            }
            if (animator == null) { Debug.LogWarning("Animator not assigned!"); return; }
            if (rb == null) { Debug.LogWarning("Rigidbody not assigned!"); return; }

            Vector3 localVelocity = transform.InverseTransformDirection(rb.velocity);

            bool isNearTarget = Vector3.Distance(transform.position, m_vecTargetPosition) < 8f;
            bool isBarelyMoving = rb.velocity.magnitude < 2f;

            bool isNearGroundPosition = false;
            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 15f, groundLayer))
            {
                isNearGroundPosition = hit.distance < 10f;
            }

            bool shouldHover = isNearTarget && isBarelyMoving && isNearGroundPosition && currentState == State.DroppingContainer && activeContainer != null;
            if (!wasHover && shouldHover)
            {
                wasHover = true;
            }

            if (shouldHover)
            {
                currentMoveX = Mathf.SmoothDamp(currentMoveX, 0f, ref moveXVelocity, animSmoothTime);
                currentMoveZ = Mathf.SmoothDamp(currentMoveZ, 0f, ref moveZVelocity, animSmoothTime);

                animator.SetFloat(hoverParam, 1f);
            }
            else
            {
                float horizontalSpeed = new Vector2(localVelocity.x, localVelocity.z).magnitude;
                Vector3 normalizedVelocity = horizontalSpeed > 0.001f
                    ? new Vector3(localVelocity.x / horizontalSpeed, 0f, localVelocity.z / horizontalSpeed)
                    : Vector3.zero;

                smoothedVelX = Mathf.SmoothDamp(smoothedVelX, normalizedVelocity.x, ref smoothedVelXVelocity, animSmoothTime);
                smoothedVelZ = Mathf.SmoothDamp(smoothedVelZ, normalizedVelocity.z, ref smoothedVelZVelocity, animSmoothTime);

                currentMoveX = Mathf.SmoothDamp(currentMoveX, smoothedVelX, ref moveXVelocity, animSmoothTime);
                currentMoveZ = Mathf.SmoothDamp(currentMoveZ, smoothedVelZ, ref moveZVelocity, animSmoothTime);

                animator.SetFloat(hoverParam, 0f);
            }

            if (wasHover && !shouldHover)
            {
                animator.CrossFade("Movement Blend Tree", 0.2f);
            }

            animator.SetFloat(moveXParam, currentMoveX);
            animator.SetFloat(moveZParam, currentMoveZ);

            if (activeContainer != null)
            {
                animator.SetFloat("hasContainer", 1f);
                hasContainerAnim = true;
            }
            else
            {
                animator.SetFloat("hasContainer", 0f);
                hasContainerAnim = false;
            }
        }
        public bool isAboutToGrabOrDropContainer()
        {
            if (currentState == State.PickingUpContainer)
            {
                if (activeDropShipContainer == null && hasCalculatedPickupSpot)
                {
                    Vector3 flatSelf = new Vector3(transform.position.x, 0, transform.position.z);
                    Vector3 flatTarget = new Vector3(cachedPickupSpot.x, 0, cachedPickupSpot.z);
                    float horizontalDist = Vector3.Distance(flatSelf, flatTarget);
                    float verticalDist = Mathf.Abs(transform.position.y - cachedPickupSpot.y);

                    if (horizontalDist < 6f && verticalDist < 2f)
                        return true;
                }
            }
            else if (currentState == State.DroppingContainer)
            {
                if (activeDropShipContainer != null && hasCalculatedDropSpot)
                {
                    Vector3 flatSelf = new Vector3(transform.position.x, 0, transform.position.z);
                    Vector3 flatTarget = new Vector3(cachedDropSpot.x, 0, cachedDropSpot.z);
                    float horizontalDist = Vector3.Distance(flatSelf, flatTarget);
                    float verticalDist = Mathf.Abs(transform.position.y - cachedDropSpot.y);

                    if (horizontalDist < 6f && verticalDist < 2f)
                        return true;
                }
            }
            return false;
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl) return;

            UpdateFacingDirection(m_vecTargetPosition, true);
            Flight();
        }
        private void PrepareContainerForPickup(Container container)
        {
            foreach (var col in container.GetComponentsInChildren<Collider>())
                col.enabled = false;

            var rb = container.GetComponent<Rigidbody>();
            if (rb != null)
                rb.isKinematic = true;
        }

        private void SmoothPullContainerToAttachment()
        {
            if (!isContainerBeingPulled || cachedNearestContainer == null)
                return;

            Transform contTransform = cachedNearestContainer.transform;
            contTransform.position = Vector3.Lerp(
                contTransform.position,
                containerAttachment.position,
                Time.deltaTime * containerPickupLerpSpeed
            );
            contTransform.rotation = Quaternion.Slerp(
                contTransform.rotation,
                containerAttachment.rotation,
                Time.deltaTime * containerPickupLerpSpeed
            );
        }
        private void SetOralDropshipFarthestAirNode()
        {
            var airNodes = PathFinder.Nodes
                .Where(n => n.Type == PathFinder.PathNode.NodeType.Air && n.Position.y > transform.position.y - 10f)
                .ToList();

            if (airNodes.Count == 0)
            {
                SetRetreatTarget();
                return;
            }

            Vector3 forward = transform.forward;
            Vector3 currentPos = transform.position;
            PathFinder.PathNode farthestNode = null;
            float maxDist = 0f;

            foreach (var node in airNodes)
            {
                Vector3 toNode = node.Position - currentPos;
                float dot = Vector3.Dot(forward.normalized, toNode.normalized);
                if (dot > 0.7f)
                {
                    float dist = toNode.magnitude;
                    if (dist > maxDist)
                    {
                        maxDist = dist;
                        farthestNode = node;
                    }
                }
            }

            if (farthestNode != null)
            {
                patrolTarget = farthestNode.Position;
            }
            else
            {
                SetRetreatTarget();
            }
        }

        private bool oralRetreatAscending = false;
        private float oralRetreatAscendStartTime = 0f;
        private const float ORAL_RETREAT_ASCEND_DURATION = 3f;

        private Vector3 GetPathTrackOrPatrolPosition()
        {
            if (pathTrack != null)
            {
                var nextTrack = pathTrack.GetNext();
                if (nextTrack != null)
                {
                    if (nextTrack.transform.position.isCloseTo(transform.position, PATHTRACK_REACH_DISTANCE))
                    {
                        pathTrack.InputPass();
                        SetPathTrack(nextTrack);
                    }
                    return nextTrack.transform.position;
                }
            }

            return patrolTarget;
        }

        private void HandleFlightMovement()
        {
            Vector3 targetPos = m_vecTargetPosition;

            switch (currentState)
            {
                case State.PickingUpContainer:
                    if (cachedNearestContainer != null)
                    {
                        Vector3 toContainer = (cachedNearestContainer.transform.position - transform.position).normalized;
                        m_vecDesiredFaceDir = toContainer;

                        Vector3 offset = containerAttachment.position - transform.position;
                        Vector3 desiredPickupPos = cachedNearestContainer.transform.position - offset;
                        desiredPickupPos.y = cachedNearestContainer.transform.position.y + DROP_HOVER_HEIGHT;

                        m_vecTargetPosition = desiredPickupPos;

                        float dist = Vector3.Distance(transform.position, cachedNearestContainer.transform.position);
                        if (dist < 11f)
                        {
                            PrepareContainerForPickup(cachedNearestContainer);
                            isContainerBeingPulled = true;
                        }
                        else
                        {
                            isContainerBeingPulled = false;
                        }
                    }
                    else
                    {
                        m_vecTargetPosition = cachedPickupSpot;
                    }
                    MoveAboveThenDescend(m_vecTargetPosition, true);
                    break;

                case State.DroppingContainer:
                    targetPos = cachedDropSpot;
                    m_vecTargetPosition = targetPos;
                    if (!OralDropship)
                    {
                        UpdateDropLanding();
                        return;
                    }
                    MoveAboveThenDescend(targetPos, false);
                    break;

                case State.Deploying:
                case State.SpawningUnits:
                    targetPos = patrolTarget;
                    m_vecTargetPosition = targetPos;
                    m_vecDesiredFaceDir = (m_vecTargetPosition - transform.position).normalized * 500f;
                    break;

                case State.Approaching:
                    if (currentTarget != null)
                        targetPos = GetOptimalDeploymentPosition();
                    m_vecTargetPosition = targetPos;
                    m_vecDesiredFaceDir = Vector3.Lerp(m_vecDesiredFaceDir, (m_vecTargetPosition - transform.position).normalized * 500f, Vector3.Distance(transform.position, m_vecTargetPosition) / 100f);
                    break;

                case State.Retreating:
                    if (OralDropship && oralRetreatAscending)
                    {
                        m_vecTargetPosition = transform.position + Vector3.up * 15f;
                        if (Time.time - oralRetreatAscendStartTime >= ORAL_RETREAT_ASCEND_DURATION)
                        {
                            oralRetreatAscending = false;
                            SetOralDropshipFarthestAirNode();
                        }
                    }
                    else
                    {
                        targetPos = patrolTarget;
                        m_vecTargetPosition = targetPos;
                    }
                    break;

                default:
                    targetPos = GetPathTrackOrPatrolPosition();
                    if (Vector3.Distance(transform.position, targetPos) < 20f && pathTrack == null)
                        SetRandomPatrolTarget();
                    m_vecTargetPosition = targetPos;
                    break;
            }

            UpdateFacingDirection(m_vecTargetPosition, currentTarget == null);
            Flight();
        }

        private void MoveAboveThenDescend(Vector3 target, bool forPickup)
        {
            Vector3 aboveTarget = new Vector3(target.x, transform.position.y, target.z);
            float horizontalDist = Vector3.Distance(aboveTarget, transform.position);

            if (horizontalDist > 6f)
            {
                m_vecTargetPosition = aboveTarget;
            }
            else
            {
                m_vecTargetPosition = target;
                float verticalDist = Mathf.Abs(transform.position.y - target.y);
                if (verticalDist < 1.5f)
                {
                    if (forPickup)
                        TryPickupContainer();
                    else
                        TryDropContainer();
                }
            }
        }

        private Vector3 ComputeActualTargetPosition_Source(Vector3 desired_src, Vector3 origin_src, float flSpeed, float flTime, bool bApplyNoise)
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

        private void UpdateFacingDirection(Vector3 vecActualDesiredPosition, bool forceDesiredDir = false)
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

        private void FlightTick()
        {
            if (rb == null) return;

            EnsureAnglesInitialized();

            bool dying = isDead;

            float accelRate = DROPSHIP_ACCEL_RATE;
            float maxSpeed = DROPSHIP_MAX_SPEED;
            if (dying)
            {
                accelRate *= 5.0f;
                maxSpeed *= 5.0f;
            }

            Vector3 origin_src = transform.position / UNIT;
            Vector3 vel_src = rb.velocity / UNIT;
            Vector3 desired_src = m_vecTargetPosition / UNIT;

            float flCurrentSpeed = vel_src.magnitude;
            float flDist = Mathf.Min(flCurrentSpeed + accelRate, maxSpeed);

            Vector3 deltaPos = ComputeActualTargetPosition_Source(desired_src, origin_src, flDist, 1.0f, true);
            deltaPos -= origin_src;

            float dt = 1.0f;
            Vector3 accel;
            accel.x = 2.0f * (deltaPos.x - vel_src.x * dt) / (dt * dt);
            accel.z = 2.0f * (deltaPos.z - vel_src.z * dt) / (dt * dt);
            accel.y = 2.0f * (deltaPos.y - vel_src.y * dt + 0.5f * DROPSHIP_GRAVITY * dt * dt) / (dt * dt);

            accel.y = Mathf.Clamp(accel.y, DROPSHIP_GRAVITY * 0.2f, DROPSHIP_GRAVITY * 2.0f);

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
            Vector3 angAccelAccel;
            angAccelAccel.x = (goalAngAccel.x - m_vecAngAcceleration.x) / dt;
            angAccelAccel.y = (goalAngAccel.y - m_vecAngAcceleration.y) / dt;
            angAccelAccel.z = (goalAngAccel.z - m_vecAngAcceleration.z) / dt;

            angAccelAccel.x = Mathf.Clamp(angAccelAccel.x, -1000f, 1000f);
            angAccelAccel.y = Mathf.Clamp(angAccelAccel.y, -1000f, 1000f);
            angAccelAccel.z = Mathf.Clamp(angAccelAccel.z, -1000f, 1000f);

            m_vecAngAcceleration += angAccelAccel * 0.1f;

            ApplySidewaysDrag(right);
            ApplyGeneralDrag();

            Vector3 angVel = m_localAngularVelocity;
            angVel += m_vecAngAcceleration * 0.1f;
            angVel.y = Mathf.Clamp(angVel.y, -120f, 120f);
            m_localAngularVelocity = angVel;

            m_flForce = m_flForce * 0.8f + (accel.y + Mathf.Abs(accel.x) * 0.1f + Mathf.Abs(accel.z) * 0.1f) * 0.1f * 0.2f;

            Vector3 vecImpulse = m_flForce * up;
            if (dying)
                vecImpulse.y = -38.4f;     
            else
                vecImpulse.y -= 38.4f;            

            rb.velocity += vecImpulse * UNIT;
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

        private void ResetAngularState()
        {
            m_localAngularVelocity = Vector3.zero;
            m_vecAngAcceleration = Vector3.zero;
        }

        private void ApplySidewaysDrag(Vector3 vecRight)
        {
            Vector3 v = rb.velocity;
            v.x *= (1.0f - Mathf.Abs(vecRight.x) * 0.1f);
            v.y *= (1.0f - Mathf.Abs(vecRight.y) * 0.1f);
            v.z *= (1.0f - Mathf.Abs(vecRight.z) * 0.1f);
            rb.velocity = v;
        }

        private void ApplyGeneralDrag()
        {
            rb.velocity *= 0.995f;
        }

        private static float AngleNormalize(float angle)
        {
            angle = angle % 360f;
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

        // First ground surface below 'origin', ignoring this dropship's own colliders and
        // (optionally) 'exclude', e.g. a strider that is hanging from us or was just set down.
        private bool TryGetGroundBelow(Vector3 origin, float maxDistance, Transform exclude, out Vector3 point)
        {
            point = Vector3.zero;
            RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, maxDistance, groundLayer, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (var hit in hits)
            {
                Transform t = hit.collider.transform;
                if (t.IsChildOf(transform)) continue;
                if (exclude != null && t.IsChildOf(exclude)) continue;

                point = hit.point;
                return true;
            }
            return false;
        }

        private float GetAltitudeMeters()
        {
            if (TryGetGroundBelow(transform.position, 4096f * UNIT, null, out Vector3 ground))
                return transform.position.y - ground.y;
            return 4096f * UNIT;
        }

        private void SetLandState(LandingState s)
        {
            m_landState = s;
            if (s == LandingState.LevelOut || s == LandingState.Touchdown || s == LandingState.Liftoff)
                ResetAngularState();
            if (s == LandingState.LevelOut || s == LandingState.Liftoff)
                m_deployingStrider = false;
        }

        private void UpdateDropLanding()
        {
            EnsureAnglesInitialized();

            float altitude = GetAltitudeMeters();

            switch (m_landState)
            {
                case LandingState.None:
                    if (!m_bDropReleased)
                    {
                        SetLandState(LandingState.LevelOut);
                    }
                    else
                    {
                        Vector3 holdTarget = new Vector3(transform.position.x, cachedDropSpot.y + hoverHeight, transform.position.z);
                        m_vecTargetPosition = holdTarget;
                        UpdateFacingDirection(holdTarget, true);
                        Flight();
                    }
                    break;

                case LandingState.LevelOut:
                    {
                        Vector3 abovePoint = new Vector3(cachedDropSpot.x, cachedDropSpot.y + dropApproachHeight, cachedDropSpot.z);
                        m_vecTargetPosition = abovePoint;
                        UpdateFacingDirection(abovePoint, true);
                        Flight();

                        float dist = (abovePoint - transform.position).magnitude;
                        float speed = rb.velocity.magnitude;
                        if (dist < 70f * UNIT + dropApproachHeight * 0.5f && speed < 100f * UNIT * 4f)
                        {
                            m_flLandingSpeed = speed;
                            m_existPitch = m_localAngles.x;
                            m_existRoll = m_localAngles.z;
                            SetLandState(LandingState.Descend);
                        }
                        break;
                    }

                case LandingState.Descend:
                    {
                        Vector3 targetDir = cachedDropSpot - transform.position;
                        targetDir.y = 0f;
                        bool stillOrienting = false;
                        float goalYaw = m_localAngles.y;
                        if (targetDir.sqrMagnitude > 0.001f)
                        {
                            goalYaw = Mathf.Atan2(targetDir.x, targetDir.z) * Mathf.Rad2Deg;
                            if (Mathf.Abs(Mathf.DeltaAngle(m_localAngles.y, goalYaw)) > 5f)
                                stillOrienting = true;
                        }

                        Vector3 settlePoint = new Vector3(cachedDropSpot.x, transform.position.y, cachedDropSpot.z);
                        Vector3 vecToTarget = settlePoint - transform.position;
                        float flDistance = vecToTarget.magnitude;
                        Vector3 vecVelocity;
                        if (flDistance > 0.001f)
                        {
                            float flRampedSpeed = m_flLandingSpeed * Mathf.Clamp01(flDistance / (70f * UNIT + 1f));
                            vecVelocity = (flRampedSpeed / flDistance) * vecToTarget;
                        }
                        else
                        {
                            vecVelocity = Vector3.zero;
                        }

                        const float MAX_LAND_VEL = -300f * UNIT;
                        const float MIN_LAND_VEL = -75f * UNIT;
                        const float ALTITUDE_CAP = 512f * UNIT;
                        float flFactor = Mathf.Min(1.0f, altitude / ALTITUDE_CAP);
                        float flDescendVelocity = Mathf.Min(MIN_LAND_VEL, MAX_LAND_VEL * flFactor);
                        vecVelocity.y = flDescendVelocity;

                        rb.velocity = vecVelocity;

                        if (altitude < 72f * UNIT + 1f)
                        {
                            m_localAngles.x = UTIL_Approach(0f, m_localAngles.x, 12f * Time.deltaTime);
                            m_localAngles.z = UTIL_Approach(0f, m_localAngles.z, 12f * Time.deltaTime);
                        }
                        else
                        {
                            m_existPitch = UTIL_Approach(0f, m_existPitch, 60f * Time.deltaTime);
                            m_existRoll = UTIL_Approach(0f, m_existRoll, 60f * Time.deltaTime);
                            m_localAngles.x = m_existPitch + Mathf.Sin(Time.time * 3.5f) * DROPSHIP_MAX_LAND_TILT;
                            m_localAngles.z = m_existRoll + Mathf.Sin(Time.time * 3.75f) * DROPSHIP_MAX_LAND_TILT;
                        }
                        m_localAngles.y = Mathf.MoveTowardsAngle(m_localAngles.y, goalYaw, dropLandYawSpeed * Time.deltaTime);
                        ApplyLocalAngles();

                        float releaseAltitude = isCarriedStrider ? dropStriderHoverHeight : dropTouchdownAltitude;
                        if (!stillOrienting && altitude <= releaseAltitude)
                        {
                            if (isCarriedStrider)
                            {
                                // Land exactly dropStriderHoverHeight above the ground, no matter how the last frame stepped.
                                Vector3 snapped = transform.position;
                                snapped.y = transform.position.y - altitude + dropStriderHoverHeight;
                                transform.position = snapped;
                            }

                            rb.velocity = Vector3.zero;
                            m_localAngles.x = 0f;
                            m_localAngles.z = 0f;
                            ApplyLocalAngles();
                            m_flTimeTakeOff = 0f;
                            m_bDropReleased = false;
                            SetLandState(LandingState.Touchdown);
                        }
                        break;
                    }

                case LandingState.Touchdown:
                    {
                        rb.velocity = Vector3.zero;
                        BeginDrop();
                        SetLandState(LandingState.Unloading);
                        break;
                    }

                case LandingState.Unloading:
                    {
                        if (m_deployingStrider && m_droppedStrider != null)
                        {
                            // Hold 14.5 above where the strider was set down, looking down its nose.
                            m_vecTargetPosition = m_striderDropPoint + Vector3.up * dropStriderHoverHeight;
                            Vector3 lookPoint = m_droppedStrider.transform.position + m_droppedStrider.transform.forward * STRIDER_LOOK_DISTANCE;
                            UpdateFacingDirection(lookPoint, true);
                            Flight();
                        }
                        else
                        {
                            rb.velocity = Vector3.Lerp(rb.velocity, Vector3.zero, Time.deltaTime * 5f);
                        }

                        if (m_bDropReleased && m_flTimeTakeOff == 0f)
                            m_flTimeTakeOff = Time.time + 1.0f;

                        if (m_flTimeTakeOff != 0f && Time.time >= m_flTimeTakeOff)
                            SetLandState(LandingState.Liftoff);
                        break;
                    }

                case LandingState.Liftoff:
                    {
                        Vector3 liftTarget = new Vector3(transform.position.x, cachedDropSpot.y + hoverHeight, transform.position.z);
                        m_vecTargetPosition = liftTarget;
                        UpdateFacingDirection(liftTarget, true);
                        Flight();

                        if (transform.position.y - cachedDropSpot.y > dropLiftoffHeight)
                        {
                            m_landState = LandingState.None;
                        }
                        break;
                    }
            }
        }

        private void ApplyLocalAngles()
        {
            m_localAngles.x = AngleNormalize(m_localAngles.x);
            m_localAngles.y = AngleNormalize(m_localAngles.y);
            m_localAngles.z = AngleNormalize(m_localAngles.z);
            transform.rotation = Quaternion.Euler(m_localAngles.x, m_localAngles.y, m_localAngles.z);
            if (rb != null)
                rb.angularVelocity = Vector3.zero;
            currentPitchAngle = m_localAngles.x;
            currentBankAngle = m_localAngles.z;
        }

        private void BeginDrop()
        {
            if (activeDropShipContainer == null)
            {
                m_bDropReleased = true;
                return;
            }

            // A carried strider deploys itself on the ground, so it never waits on the pre-drop delay.
            bool isStrider = activeDropShipContainer is Strider.DropShipStriderContainer;
            if (activeDropShipContainer.usePreDropDelay && !isStrider)
            {
                rb.constraints = RigidbodyConstraints.FreezeRotation;
                activeDropShipContainer.OnAboutToDrop(
                    activeDropShipContainer.preDropDelay,
                    () =>
                    {
                        rb.constraints = RigidbodyConstraints.None;
                        ActuallyDropContainer();
                        m_bDropReleased = true;
                    });
            }
            else
            {
                ActuallyDropContainer();
                m_bDropReleased = true;
            }
        }
        private void UpdateFlightPhysics()
        {
            if (rb == null) return;
        }

        private void UpdateObstacleAvoidance()
        {
            if (Time.time - m_flAvoidanceUpdateTime < AVOIDANCE_UPDATE_INTERVAL) return;
            m_flAvoidanceUpdateTime = Time.time;

            Vector3 velocity = rb.velocity;
            float speed = velocity.magnitude;
            if (speed < 0.5f)
            {
                m_vecAvoidanceForce = Vector3.zero;
                return;
            }

            Vector3 forward = velocity.normalized;
            Vector3 predictedPos = transform.position + forward * (AVOIDANCE_LOOKAHEAD_DIST + speed * AVOIDANCE_PREDICT_TIME);

            Vector3 totalAvoidance = Vector3.zero;
            int hits = 0;

            if (Physics.SphereCast(transform.position, AVOIDANCE_SPHERE_RADIUS, forward,
                out RaycastHit hit, AVOIDANCE_LOOKAHEAD_DIST + speed * AVOIDANCE_PREDICT_TIME, groundLayer))
            {
                float urgency = 1f - Mathf.Clamp01(hit.distance / (AVOIDANCE_LOOKAHEAD_DIST * 1.5f));
                urgency = urgency * urgency;
                Vector3 avoid = Vector3.Reflect(forward, hit.normal);
                avoid.y = Mathf.Max(avoid.y, 0.3f);
                totalAvoidance += avoid * urgency * 2f;
                hits++;
            }

            for (int i = 0; i < AVOIDANCE_SIDE_RAYS; i++)
            {
                float t = (float)i / (AVOIDANCE_SIDE_RAYS - 1);
                float angle = Mathf.Lerp(-AVOIDANCE_SIDE_ANGLE, AVOIDANCE_SIDE_ANGLE, t);
                float vertAngle = Mathf.Lerp(-15f, 15f, t % 2 == 0 ? 0.25f : 0.75f);

                Vector3 sideDir = Quaternion.Euler(vertAngle, angle, 0f) * forward;
                float sideDist = AVOIDANCE_LOOKAHEAD_DIST * 0.75f + speed * AVOIDANCE_PREDICT_TIME * 0.6f;

                if (Physics.SphereCast(transform.position, AVOIDANCE_SPHERE_RADIUS * 0.6f, sideDir,
                    out RaycastHit sideHit, sideDist, groundLayer))
                {
                    float urgency = 1f - Mathf.Clamp01(sideHit.distance / sideDist);
                    urgency = urgency * urgency;
                    Vector3 avoid = Vector3.Reflect(sideDir, sideHit.normal);
                    avoid.y = Mathf.Max(avoid.y, 0.2f);
                    totalAvoidance += avoid * urgency;
                    hits++;
                }
            }

            if (Physics.SphereCast(transform.position, AVOIDANCE_SPHERE_RADIUS, Vector3.down,
                out RaycastHit groundHit, 12f, groundLayer))
            {
                float urgency = 1f - Mathf.Clamp01(groundHit.distance / 12f);
                urgency = urgency * urgency * 3f;
                totalAvoidance += Vector3.up * urgency;
                hits++;
            }

            if (hits > 0)
            {
                m_vecAvoidanceForce = totalAvoidance.normalized * AVOIDANCE_FORCE_SCALE;
            }
            else
            {
                m_vecAvoidanceForce = Vector3.Lerp(m_vecAvoidanceForce, Vector3.zero, Time.deltaTime * 4f);
            }
        }
        public bool allowUpdateStabilization = true;
        public float overrideTargetBankAngle = 0f;
        public float overrideTargetPitchAngle = 0f;

        public float breakThreshold = 12f;
        public float brakePower = 2f;
        public bool isBraking = false;

        public bool useBraking = true;

        public float referencePitchAngle = 0f;

        private float stabilizationStrength = 1f;
        private float targetStabilizationStrength = 1f;
        private float stabilizationLerpSpeed = 2f;

        public virtual void UpdateStabilization()
        {
            if (rb == null)
                return;

            if (m_landState == LandingState.Descend || m_landState == LandingState.Touchdown)
            {
                return;
            }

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

        private void UpdateAudio()
        {
            if (engineAudioSource != null)
            {
                float velocityFactor = Mathf.Clamp01(rb.velocity.magnitude / maxSpeed);
                engineAudioSource.pitch = Mathf.Lerp(0.8f, 1.2f, velocityFactor);
                engineAudioSource.volume = Mathf.Lerp(0.7f, 1f, velocityFactor);
            }

            if (alarmAudioSource != null && (currentState == State.Deploying || currentState == State.SpawningUnits))
            {
                if (!alarmAudioSource.isPlaying && alarmSounds != null && alarmSounds.Length > 0)
                {
                    alarmAudioSource.clip = alarmSounds[UnityEngine.Random.Range(0, alarmSounds.Length)];
                    alarmAudioSource.Play();
                }
            }
            else if (alarmAudioSource != null && alarmAudioSource.isPlaying)
            {
                alarmAudioSource.Stop();
            }
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
            {
                sharedPotentialTargets.Add(GlobalGorillaTransform);
            }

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

                if (npc is GNPC && npc.NpcClass != "Combine")
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime) return;
            if (currentState == State.PickingUpContainer)
            {
                currentTarget = null;
                return;
            }
            if ((currentState != State.Patrol || currentState != State.Idle) && didJustDeploy)
            {
                currentTarget = null;
                return;
            }
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;
                if (!CanSee(target)) continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance < detectionRange && distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != currentTarget)
            {
                currentTarget = bestTarget;
            }
        }

        public bool pickUpContainerAfterDeploy = false;
        public bool didJustDeploy = false;

        private void UpdateState()
        {
            State newState = currentState;

            switch (currentState)
            {
                case State.Patrol:
                    if (activeDropShipContainer == null && ((didJustDeploy && pickUpContainerAfterDeploy) || !didJustDeploy))
                        newState = State.PickingUpContainer;
                    else if (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= deploymentRange && activeDropShipContainer != null)
                        newState = State.Approaching;
                    else if (pathTrack == null && Vector3.Distance(transform.position, patrolTarget) < 20f)
                        SetRandomPatrolTarget();
                    break;

                case State.PickingUpContainer:
                    if (activeDropShipContainer != null)
                        newState = State.Patrol;
                    break;

                case State.Approaching:
                    if (activeDropShipContainer != null && currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= 80f)
                    {
                        newState = State.DroppingContainer;
                    }
                    else if (currentTarget == null || Vector3.Distance(transform.position, currentTarget.position) > retreatRange)
                    {
                        newState = State.Patrol;
                    }
                    break;

                case State.DroppingContainer:
                    if (activeDropShipContainer == null && m_landState == LandingState.None)
                        newState = State.Deploying;
                    break;

                case State.Deploying:
                    if (Time.time - deploymentStartTime > 10f && !isDeploying)
                    {
                        StartUnitSpawning();
                        didJustDeploy = true;
                        newState = State.Patrol;
                        this.DelayedAction(10f, () => didJustDeploy = false);
                    }
                    break;

                case State.SpawningUnits:
                    if (unitsSpawned >= maxUnitsToSpawn || (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) > retreatRange))
                    {
                        FinishDeployment();
                        newState = State.Retreating;
                    }
                    break;

                case State.Retreating:
                    if (Vector3.Distance(transform.position, patrolTarget) < 30f)
                    {
                        newState = State.Patrol;
                        SetRandomPatrolTarget();
                    }
                    break;
            }

            switch (currentState)
            {
                case State.SpawningUnits:
                    targetStabilizationStrength = 0f;
                    break;
                default:
                    targetStabilizationStrength = 1f;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            currentState = newState;

            switch (newState)
            {
                case State.Patrol:
                    if (pathTrack == null)
                        SetRandomPatrolTarget();
                    hasCalculatedPickupSpot = false;
                    hasCalculatedDropSpot = false;
                    cachedNearestContainer = null;
                    m_landState = LandingState.None;
                    break;

                case State.PickingUpContainer:
                    if (!hasCalculatedPickupSpot)
                    {
                        cachedNearestContainer = FindNearestLooseContainer();
                        cachedPickupSpot = cachedNearestContainer != null
                            ? cachedNearestContainer.transform.position + Vector3.up * DROP_HOVER_HEIGHT
                            : FindOptimalDropOrPickupSpot(true);
                        hasCalculatedPickupSpot = true;
                    }
                    break;
                case State.DroppingContainer:
                    if (!hasCalculatedDropSpot)
                    {
                        cachedDropSpot = FindOptimalDropOrPickupSpot(false);
                        hasCalculatedDropSpot = true;
                    }
                    if (!OralDropship)
                    {
                        m_bDropReleased = false;
                        m_flTimeTakeOff = 0f;
                        SetLandState(LandingState.LevelOut);
                    }
                    break;
                case State.Retreating:
                    if (OralDropship)
                    {
                        oralRetreatAscending = true;
                        oralRetreatAscendStartTime = Time.time;
                        m_vecTargetPosition = transform.position + Vector3.up * 15f;
                    }
                    else
                    {
                        SetRetreatTarget();
                    }
                    break;
            }
        }


        private Container FindNearestLooseContainer()
        {
            var containers = FindObjectsOfType<Container>();
            Container nearest = null;
            float bestDist = float.MaxValue;
            foreach (var c in containers)
            {
                float dist = Vector3.Distance(transform.position, c.transform.position);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    nearest = c;
                }
            }
            return nearest;
        }
        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.SpawningUnits:
                    HandleUnitSpawning();
                    break;
            }
        }

        private Transform oralDeployTransform;

        private void StartDeployment()
        {
            deploymentPosition = GetOptimalDeploymentPosition();
            deploymentStartTime = Time.time;
            isDeploying = true;

            if (OralDropship)
            {
                Oral_OpenDoorAnim();
                if (oralDeployTransform != null)
                {
                    Debug.Log("[OralDropship] Starting headcrab deploy coroutine.");
                    StartCoroutine(Oral_DeployHeadcrabs(oralDeployTransform));
                }
                else
                {
                    Debug.LogWarning("[OralDropship] No deploy transform found!");
                }
            }

            if (deploymentSounds != null && deploymentSounds.Length > 0)
            {
                engineAudioSource.PlayOneShot(deploymentSounds[UnityEngine.Random.Range(0, deploymentSounds.Length)]);
            }
        }

        private void StartUnitSpawning()
        {
            unitsSpawned = 0;
            lastUnitSpawnTime = Time.time;
        }

        private void HandleUnitSpawning()
        {
            if (Time.time - lastUnitSpawnTime >= unitSpawnInterval && unitsSpawned < maxUnitsToSpawn)
            {
                SpawnUnit();
                unitsSpawned++;
                lastUnitSpawnTime = Time.time;
            }
        }

        private void SpawnUnit()
        {
            if (activeContainer == null) return;

        }
        private IEnumerator Oral_DeployHeadcrabs(Transform deployTransform)
        {
            int count = 20;
            float interval = 10f / count;
            Vector3 basePos = deployTransform.position;

            for (int i = 0; i < count; i++)
            {
                Plugin.Instance.SpawnHeadcrab(basePos, deployTransform.rotation);
                yield return new WaitForSeconds(interval);
            }
            oralDeployCoroutine = null;

            if (OralDropship)
            {
                ChangeState(State.Retreating);
            }
        }

        private void FinishDeployment()
        {
            isDeploying = false;
            animator.CrossFade("Movement Blend Tree", 0.2f);

            if (OralDropship)
                Oral_CloseDoorAnim();

            if (activeContainer != null)
            {
                Destroy(activeContainer);
                activeContainer = null;
            }
        }

        private Vector3 GetOptimalDeploymentPosition()
        {
            if (currentTarget == null)
                return transform.position + Vector3.up * hoverHeight;

            Vector3 raycastedPos = currentTarget.position - Vector3.up * 100f;
            if (Physics.Raycast(currentTarget.position + Vector3.up * 50f, Vector3.down, out RaycastHit hitInfo, 200f, groundLayer))
            {
                raycastedPos = hitInfo.point;
            }

            var groundNode = PathFinder.GetClosestNode(raycastedPos, PathFinder.PathNode.NodeType.Ground);
            if (groundNode != null)
            {
                return groundNode.Position + Vector3.up * hoverHeight;
            }

            return currentTarget.position + Vector3.up * hoverHeight;
        }

        private void SetRandomPatrolTarget()
        {
            var airNode = PathFinder.GetRandomAirNode(transform.position.y);
            if (airNode != null)
            {
                patrolTarget = airNode.Position;
            }
            else
            {
                Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 100f;
                float randomHeight = UnityEngine.Random.Range(30f, 60f);
                patrolTarget = transform.position + new Vector3(randomOffset.x, randomHeight - transform.position.y, randomOffset.y);
            }
        }

        private void SetRetreatTarget()
        {
            Vector2 randomDirection = UnityEngine.Random.insideUnitCircle * 200f;
            patrolTarget = transform.position + new Vector3(randomDirection.x, 50f, randomDirection.y);
        }

        private Transform FindBone(string name)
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

        protected override void HandleStateChange()
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            if (engineAudioSource != null)
                engineAudioSource.Stop();
            if (alarmAudioSource != null)
                alarmAudioSource.Stop();

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 0.8f;
                rb.angularDrag = 0.5f;
                rb.AddTorque(UnityEngine.Random.insideUnitSphere * 50f, ForceMode.Impulse);
            }

            if (activeContainer != null)
            {
                Destroy(activeContainer);
            }

            StartNamedCoroutine("DeathSequence", DeathSequence());
        }

        private IEnumerator DeathSequence()
        {
            float deathTime = 0f;

            while (deathTime < 8f)
            {
                if (UnityEngine.Random.value < 0.15f)
                {
                    Vector3 explosionPos = transform.position + UnityEngine.Random.insideUnitSphere * 8f;
                    ExplosionLibrary.Instance.Explode("VisualGunship", explosionPos);
                }

                deathTime += Time.deltaTime;
                yield return null;
            }

            Vector3 finalExplosionPos = transform.position;
            ExplosionLibrary.Instance.Explode("VisualGunship", finalExplosionPos);

            Destroy(gameObject, 0.1f);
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
            base.TakeDamage(damage);

            if (UnityEngine.Random.value < 0.2f && currentState != State.Retreating)
            {
                ChangeState(State.Retreating);
            }
        }

        public abstract class Container : MonoBehaviour
        {
            public Collider[] disableMeWhenGrabbed = new Collider[0];

            private Rigidbody originalBody;
            private GameObject bodyHolder;

            public float preDropDelay = 10f;
            public bool usePreDropDelay = true;

            public virtual void Start()
            {
                for (int i = 0; i < this.gameObject.GetComponentInChildren<Collider>().transform.childCount; i++)
                {
                    var col = this.gameObject.GetComponentInChildren<Collider>().transform.GetChild(i).GetComponent<Collider>();
                    if (col != null)
                    {
                        Array.Resize(ref disableMeWhenGrabbed, disableMeWhenGrabbed.Length + 1);
                        disableMeWhenGrabbed[disableMeWhenGrabbed.Length - 1] = col;
                    }
                }
                for (int i = 0; i < this.GetComponentsInChildren<Collider>().Length; i++)
                {
                    var col = this.GetComponentsInChildren<Collider>()[i];
                    if (col != null && !disableMeWhenGrabbed.Contains(col))
                    {
                        Array.Resize(ref disableMeWhenGrabbed, disableMeWhenGrabbed.Length + 1);
                        disableMeWhenGrabbed[disableMeWhenGrabbed.Length - 1] = col;
                    }
                }
                originalBody = GetComponent<Rigidbody>();
                Start_Drop();
            }

            public virtual void Start_Drop()        
            {

            }

            public virtual void OnAboutToDrop(float delay, Action onComplete)
            {
                StartCoroutine(AboutToDropCoroutine(delay, onComplete));
            }

            private IEnumerator AboutToDropCoroutine(float delay, Action onComplete)
            {
                yield return new WaitForSeconds(delay);
                onComplete?.Invoke();
            }
            public virtual void OnPickup()
            {
                disableMeWhenGrabbed.ToList().ForEach(c => c.enabled = false);

                if (originalBody != null)
                {
                    bodyHolder = new GameObject(name + "_RigidbodyHolder");
                    bodyHolder.transform.position = transform.position;
                    bodyHolder.transform.rotation = transform.rotation;

                    var newBody = bodyHolder.AddComponent<Rigidbody>();
                    newBody.mass = originalBody.mass;
                    newBody.drag = originalBody.drag;
                    newBody.angularDrag = originalBody.angularDrag;
                    newBody.useGravity = originalBody.useGravity;
                    newBody.isKinematic = originalBody.isKinematic;

                    Destroy(originalBody);
                }

                Debug.Log("Container picked up!");
            }

            public virtual void OnDrop()
            {
                disableMeWhenGrabbed.ToList().ForEach(c => { if (c != null) c.enabled = true; });

                if (bodyHolder != null)
                {
                    var holderBody = bodyHolder.GetComponent<Rigidbody>();
                    Rigidbody newBody;

                    if (gameObject.GetComponent<Rigidbody>() == null)
                        newBody = gameObject.AddComponent<Rigidbody>();
                    else
                        newBody = gameObject.GetComponent<Rigidbody>();

                    if (holderBody != null)
                    {
                        newBody.mass = holderBody.mass;
                        newBody.drag = holderBody.drag;
                        newBody.angularDrag = holderBody.angularDrag;
                        newBody.useGravity = holderBody.useGravity;
                        newBody.isKinematic = holderBody.isKinematic;
                    }

                    Destroy(bodyHolder);
                }

                Debug.Log("Container dropped!");
            }
        }

        public class DefaultContainer : Container
        {
        }
        public class OralDropshipContainer : Container
        {
            public override void Start() { }
            public override void Start_Drop() { }
            public override void OnPickup() { }
            public override void OnAboutToDrop(float delay, Action onComplete)
            {
                onComplete?.Invoke();
            }
            public override void OnDrop() { }
        }

        public class RideableContainer : Container
        {
            public Seat seat;
            public Transform spawnPoint;
            public Transform shooterAttachment;
            public Animator animator;

            public override void Start_Drop()
            {
                base.Start_Drop();
                preDropDelay = 5f;
                seat = gameObject.AddComponent<Seat>();
                seat.seatTransform = spawnPoint;
            }

            public void Open()
            {
                if (animator != null)
                {
                    animator.Play("container_open");
                    animator.SetBool("isOpen", true);
                }
            }

            public void Close()
            {
                if (animator != null)
                {
                    animator.Play("container_close");
                    animator.SetBool("isOpen", false);
                }
            }

            public override void OnPickup()
            {
                base.OnPickup();
                Debug.Log("Container picked up!");
                Close();
            }

            public override void OnAboutToDrop(float delay, Action onComplete)
            {
                base.OnAboutToDrop(delay, onComplete);
                Open();
            }

            public override void OnDrop()
            {
                base.OnDrop();
                Debug.Log("Container dropped!");
                Close();
                GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeRotation;
            }
        }

        public class DropShipContainer : Container
        {
            public Transform spawnPoint;
            public Transform shooterAttachment;
            public Animator animator;

            public override void Start_Drop()
            {
                base.Start_Drop();
                preDropDelay = 3f;
            }

            public void Open()
            {
                if (animator != null)
                {
                    animator.Play("container_open");
                    animator.SetBool("isOpen", true);
                }
            }

            public void Close()
            {
                if (animator != null)
                {
                    animator.Play("container_close");
                    animator.SetBool("isOpen", false);
                }
            }

            private IEnumerator SpawnNPCs()
            {
                int intervalFromPreDropDelay = preDropDelay > 0 ? Mathf.RoundToInt(preDropDelay / 3f) : 1;
                int spawns = 0;
                while (spawns < 3)
                {
                    SpawnUnit();
                    spawns++;
                    yield return new WaitForSeconds(intervalFromPreDropDelay);
                }
            }

            public override void OnPickup()
            {
                base.OnPickup();
                Debug.Log("Container picked up!");
                Close();
            }

            public override void OnAboutToDrop(float delay, Action onComplete)
            {
                base.OnAboutToDrop(delay, onComplete);
                Open();
                StartCoroutine(SpawnNPCs());
            }

            public override void OnDrop()
            {
                base.OnDrop();
                Debug.Log("Container dropped!");
                Close();
                GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeRotation;
            }

            public void SpawnUnit()
            {
                if (spawnPoint == null) return;
                Debug.Log("Spawning unit at " + spawnPoint.position);
                Plugin.Instance.SpawnRollerMine(spawnPoint.position, spawnPoint.rotation);
            }
        }
    }
}