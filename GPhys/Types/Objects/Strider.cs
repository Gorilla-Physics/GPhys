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
using GPhys.Types.Objects.FlyingNPCs;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations.Rigging;
using Random = UnityEngine.Random;
using Vector3 = UnityEngine.Vector3;

namespace GPhys.Types.Objects
{
    public class Strider : GNPC, ILegIKHost
    {
        private static AudioClip[] _FootstepSoundClips;
        internal static AudioClip[] FootstepSound => _FootstepSoundClips ??= new[]
            {
                GSounds.Get("strider_step1"),
                GSounds.Get("strider_step2"),
                GSounds.Get("strider_step3"),
                GSounds.Get("strider_step4"),
                GSounds.Get("strider_step5"),
                GSounds.Get("strider_step6"),
            };
        private static AudioClip[] _MinigunClips;
        internal static AudioClip[] Minigun => _MinigunClips ??= new[]
            {
                GSounds.Get("strider_minigun"),
                GSounds.Get("strider_minigun2"),
            };
        private static AudioClip[] _SkewerSoundClips;
        internal static AudioClip[] SkewerSound => _SkewerSoundClips ??= new[]
            {
                GSounds.Get("strider_skewer1"),
            };
        private static AudioClip[] _AlertClips;
        internal static AudioClip[] Alert => _AlertClips ??= new[]
            {
                GSounds.Get("striderx_alert2"),
                GSounds.Get("striderx_alert4"),
                GSounds.Get("striderx_alert5"),
                GSounds.Get("striderx_alert6"),
            };
        internal static AudioClip Death => GSounds.Get("striderx_die1");
        private static AudioClip[] _PainClips;
        internal static AudioClip[] Pain => _PainClips ??= new[]
            {
                GSounds.Get("striderx_pain2"),
                GSounds.Get("striderx_pain5"),
                GSounds.Get("striderx_pain7"),
                GSounds.Get("striderx_pain8"),
            };
        private static AudioClip[] _HuntClips;
        internal static AudioClip[] Hunt => _HuntClips ??= new[]
            {
                GSounds.Get("strider_hunt1"),
                GSounds.Get("strider_hunt2"),
                GSounds.Get("strider_hunt3"),
            };

        public class DropShipStriderContainer : DropShip.Container
        {
            public Strider strider;

            public override void Start()
            {
                usePreDropDelay = false;
            }

            public override void Start_Drop() { }

            public override void OnPickup() { }

            public override void OnDrop()
            {
                if (strider != null)
                    strider.DroppedByShip();
            }
        }

        public override string NpcClass => "Combine";

        public const float HU = HL2Props.HU;

        public const float MaxYawSpeed = 100f;

        public const float STRIDER_STOMP_RANGE = 260f * HU;
        public const float STRIDER_STOMP_LATERAL = 72f * HU;
        public const float STRIDER_STOMP_GROUND_DELTA = 64f * HU;
        public const float STRIDER_STOMP_INTERVAL = 5f;
        public const float STRIDER_RAGDOLL_TIME = 10f;
        public const float STRIDER_HEIGHT_DELTA = 290f * HU;

        public const float MINIGUN_YAW_LIMIT = 90f;
        public const float MINIGUN_PITCH_LIMIT = 45f;
        public const float MINIGUN_YAW_RATE = 360f;
        public const float MINIGUN_PITCH_RATE = 180f;
        public const float MINIGUN_ON_TARGET_TIME = 0.5f;
        public const float MINIGUN_DOWNTIME = 1.0f;

        public const float CANNON_AIM_TIME = 1.25f;
        public const float CANNON_NEXT_SHOT = 5f;

        public const float FREEPASS_TIME_TO_TRIGGER = 3f;
        public const float FREEPASS_DURATION = 2f;
        public const float FREEPASS_REFILL = 0.5f;
        public const float FREEPASS_MOVE_TOLERANCE = 320f * HU;

        public const float TIME_CARE_ENEMY = 7f;
        public const float TIME_STOP_FACING_ENEMY = 3f;

        public StriderFootIK leftFootIK;
        public StriderFootIK rightFootIK;
        public StriderFootIK hindFootIK;
        public NavMeshAgent agent;

        public const string StriderAnimMoveX = "MoveX";
        public const string StriderAnimMoveZ = "MoveZ";

        public Transform headMinigun;
        public Quaternion miniGunLocalRotationTarget = Quaternion.identity;
        public float miniGunRotationSpeed = 3f;
        public ParticleSystem minigunMuzzleFlash;

        public Transform bigCannon;
        public ParticleSystem bigCannonMuzzleFlash;

        public Animator animator;

        public const float StandingStriderHeight = 490f * HU;
        public const float CrouchingStriderHeight = StandingStriderHeight;
        public const float DefaultSpeed = 1.8f;
        public const float CrouchingSpeed = 8.66f;
        public const float RunningSpeed = 3.15f;

        public bool canMove = true;
        public bool isCrouching = false;
        public bool isRunning = false;

        public AudioSource striderAudioSource;
        public NearFarSourceManager nearFarSourceManager;
        public AudioClip[] striderFootstepSound;
        public AudioClip[] striderSkewerSound;
        public AudioClip[] striderMinigun;
        public AudioClip[] striderAlert;
        public AudioClip striderDeath;
        public AudioClip[] striderPain;
        public AudioClip gunship_belly_chargeUp;
        public AudioClip gunship_belly_attack;

        public Vector3 savedNavAgentTarget;

        public Vector3 centreOfBounds;

        public enum FollowPathType
        {
            Default,
            LookAtTarget,
            LookAtDestination,
            HandledElsewhere,
            UseBaseAgentRotation
        }
        public FollowPathType followPathType = FollowPathType.Default;

        private enum State
        {
            Idle,
            Patrol,
            Hunt,
            ChasingTargetToCannon,
            StompAttack,
            Dead,
            CarriedByDropship,
            MindControlled
        }
        private State currentState = State.Idle;
        internal bool CarriedByDropship => carriedByDropShip;

        public const int maxRounds = 25;

        public float turnSpeed = 1f;

        public float detectionRange = 120f;
        public float loseTargetRange = 120f;
        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        public bool NPCShouldCrouch = false;

        public float lastStateChangeTime;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        private float detectionRangeSqr;
        private float loseTargetRangeSqr;

        private readonly float patrolRange = 120f;
        private Vector3 spawnPosition;

        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = DefaultSpeed;
        private bool mindControlMinigunAttacking = false;
        private bool mindControlBigGunAttacking = false;
        private Transform fallbackTarget;
        private bool mindControlMinigunDebounce = false;
        private bool mindControlBigGunDebounce = false;
        private bool mindControlCrouchToggle = false;
        private bool mindControlCrouchDebounce = false;
        private bool mindControlRunToggle = false;
        private bool mindControlRunDebounce = false;
        public bool StartCarried;
        public DropShip ourDropship;

        public bool didForceNotice = false;
        public Transform forcedNoticeTarget;
        public Vector3 forcedNoticePosition;

        public Transform skeweredNPCRagdoll;
        private float ragdollTime = -1f;

        public bool isAgressive = false;

        public VisualDisplacement ChargeDisplacement;

        private float lastBigGunFireTime = -100f;
        private float bigGunCooldown = 0f;

        private float lastSeenEnemyTime = -100f;
        private bool enemyVisible;
        private float lastAlertSoundTime = -100f;
        private float nextHuntSoundTime;

        private enum MinigunState { Idle, Shooting, Downtime }
        private MinigunState minigunState = MinigunState.Idle;
        private float minigunHoldUntil;
        private float minigunNextBurstTime;
        private float minigunBurstEnd;
        private float minigunBurstDuration;
        private float minigunNextShotTime;
        private Transform minigunTarget;
        private Vector3 minigunAnchorOffset;
        private Vector3 minigunAimPoint;
        private Vector3 minigunAimSmoothed;
        private bool minigunAimValid;
        private float minigunYaw;
        private float minigunPitch;
        private float minigunNextTwitch;
        private bool minigunScriptedAim;

        private float freePassTime = FREEPASS_DURATION;
        private float freePassUnseenTime;
        private bool freePassActive;
        private Vector3 freePassHidePosition;

        private float nextPostureChangeTime;

        private float nextStompTime;
        private GNPC stompVictim;
        private bool stomping;

        private bool cannonBusy;
        private float nextCannonTime;
        private Coroutine cannonRoutine;

        private float nextRepositionTime;

        private float legGroundHeight;
        private float nextLegGroundTime;
        private static readonly RaycastHit[] groundHits = new RaycastHit[16];

        protected override void Start()
        {
            maxHealth = 350f;
            currentHealth = maxHealth;
            isCombine = true;
            isMachineryOrPowerful = true;

            GetComponent<CapsuleCollider>().enabled = true;

            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;

            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + Random.Range(0f, individualTargetCheckInterval);
            spawnPosition = transform.position;

            animator = GetComponentInChildren<Animator>();

            leftFootIK = transform.FindBone("LTarget").gameObject.AddComponent<StriderFootIK>();
            rightFootIK = transform.FindBone("RTarget").gameObject.AddComponent<StriderFootIK>();
            hindFootIK = transform.FindBone("HTarget").gameObject.AddComponent<StriderFootIK>();
            if (leftFootIK == null || rightFootIK == null || hindFootIK == null)
                Log.Error("Strider foot IK setup failed! One or more foot targets not found.");
            LegIK[] legs = { leftFootIK, rightFootIK, hindFootIK };
            leftFootIK.Setup(this, "LF", "LW", legs);
            rightFootIK.Setup(this, "RF", "RW", legs);
            hindFootIK.Setup(this, "HF", "HW", legs);

            cameraDistance = 25f;
            cameraHeight = 2f;

            fallbackTarget = new GameObject("StriderFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            headMinigun = transform.FindBone("HeadCannon");
            bigCannon = transform.FindBone("BigGun");
            minigunMuzzleFlash = transform.FindBone("vfx_MuzzleFlash_01").GetComponent<ParticleSystem>();
            bigCannonMuzzleFlash = transform.FindBone("cannonparticle").GetComponent<ParticleSystem>();

            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = false;
            agent.updateUpAxis = false;
            agent.angularSpeed = MaxYawSpeed;
            SetAgentHeight(StandingStriderHeight);
            if (MapDriven) agent.enabled = false;
            else if (!StartCarried) PlaceNavMeshAgent();
            savedNavAgentTarget = transform.position;
            legGroundHeight = transform.position.y - StandingStriderHeight;

            striderAudioSource = GetComponent<AudioSource>();
            nearFarSourceManager = striderAudioSource.AddComponent<NearFarSourceManager>();
            nearFarSourceManager.farDistance = 40f;
            nearFarSourceManager.farVolumeDistance = 190f;
            RagdollCounterpart = Plugin.Instance.StriderCounterpart;
            CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = transform.FindBone("Combine_Strider.Body_Bone", obj.transform)?.GetComponent<Rigidbody>();
                if (baseRB) baseRB.AddForce(agent.velocity, ForceMode.VelocityChange);

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) => renderer.updateWhenOffscreen = true);
                gameObject.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) => renderer.enabled = false);
                Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
                float speed = Mathf.Max(0.01f, agent.speed);
                Animator ragdollAnimator = obj.GetComponentInChildren<Animator>();
                ragdollAnimator.SetFloat("MoveX", localVelocity.x / speed);
                ragdollAnimator.SetFloat("MoveZ", localVelocity.z / speed);
                ragdollAnimator.Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
                ragdollAnimator.playbackTime = animator.playbackTime;
                Destroy(ragdollAnimator, 0.01f);
                this.DelayedAction(0.01f, () =>
                {
                    Animator a = obj.GetComponentInChildren<Animator>();
                    if (a) a.enabled = false;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());
                Destroy(obj.GetComponent<NavMeshAgent>());
            };

            nextHuntSoundTime = Time.time + Random.Range(8f, 12f);
            nextPostureChangeTime = Time.time + Random.Range(8f, 16f);
            minigunNextTwitch = Time.time + Random.Range(0.3f, 2f);

            if (StartCarried)
            {
                agent.enabled = false;
                carriedByDropShip = true;
                animator.Play("Carried");
                ChangeState(State.CarriedByDropship);
            }
            else
            {
                ChangeState(State.Patrol);
            }
            base.Start();
        }

        public Transform LegRoot => transform;
        public Animator LegAnimator => animator;
        public bool LegIKSuspended => carriedByDropShip || isDead;
        public bool UseContactCurves => !canMove || pathVelocity.sqrMagnitude > .04f || (agent && agent.enabled && agent.velocity.sqrMagnitude > 0.04f);
        public float LegGroundHeight => legGroundHeight;
        public float LegProbeCeiling => centreOfBounds.y;
        public LayerMask LegGroundMask => groundLayer;

        public bool IgnoreLegHit(Collider c)
        {
            if (c.transform.IsChildOf(transform))
                return true;
            if (c.attachedRigidbody && !c.attachedRigidbody.isKinematic)
                return true;
            if (c.GetComponentInParent<Ragdoll>())
                return true;
            return c.GetComponentInParent<GNPC>() != null;
        }

        // CNPC_Strider::FootFX
        private static void FootDust(Vector3 point)
        {
            if (WaterEffects.Inside(point, out float surface))
            {
                WaterEffects.Splash(new Vector3(point.x, surface, point.z), Random.Range(10f, 14f));
                return;
            }
            if (!HL2FXLibrary.Ready) return;
            float yaw = Random.Range(0f, 120f);
            for (int i = 0; i < 3; i++)
                HL2FXLibrary.Instance.Dust(point, (Quaternion.Euler(0f, yaw + i * 120f, 0f) * Vector3.forward + Vector3.up * .25f).normalized, 12f, 50f);
        }

        public void OnLegPlant(LegIK leg, Vector3 point, bool procedural)
        {
            if (leg is StriderFootIK foot)
                foot.PlayFootstep();
            FootDust(point);
            try
            {
                GlobalEffects.ScreenEffects.Instance.INTERN_SCREENSHAKE(point, 4f, 1f, 0.5f, 1000f * HU, false);
            }
            catch (Exception e) { Log.Chatty($"Strider screenshake shrugged off {e.GetType().Name}: {e.Message}"); }
        }

        public void OnLegLift(LegIK leg) { }

        private void UpdateLegGround()
        {
            if (Time.time < nextLegGroundTime)
                return;
            nextLegGroundTime = Time.time + 0.1f;
            int count = Physics.RaycastNonAlloc(transform.position, Vector3.down, groundHits, StandingStriderHeight * 2f, groundLayer, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (IgnoreLegHit(groundHits[i].collider) || groundHits[i].distance >= best)
                    continue;
                best = groundHits[i].distance;
                legGroundHeight = groundHits[i].point.y;
            }
        }

        public IEnumerable<StriderFootIK> Feet()
        {
            yield return leftFootIK;
            yield return rightFootIK;
            yield return hindFootIK;
        }

        private bool mapCrouchLocked, fastCrouch, mapNoCrouch, mapNoCrouchWalk;
        private Vector3 pathVelocity;
        private float mapHeight = 490f;
        private bool MapDriven => MapPath != null && !carriedByDropShip;
        private bool OnMapPath => MapPath is { Active: true } && !carriedByDropShip;
        private float mapSpeedScale = 1f, mapTargetSpeedScale = 1f;
        private float MapWalkSpeed => mapSpeedScale * DefaultSpeed;

        internal void ScaleGroundSpeed(float scale) => mapTargetSpeedScale = scale > .01f ? scale : 1f;

        internal void SetMapHeight(float height) => mapHeight = Mathf.Clamp(height, 200f, 490f);

        internal void MapPosture(string command)
        {
            switch (command)
            {
                case "disablecrouchwalk": mapNoCrouchWalk = true; break;
                case "enablecrouchwalk": mapNoCrouchWalk = false; break;
                case "disablecrouch": mapNoCrouch = true; goto case "stand";
                case "stand":
                    mapCrouchLocked = false;
                    SetMapHeight(490f);
                    if (isCrouching && canMove) Stand();
                    break;
                case "crouch": case "crouchinstantly":
                    if (mapNoCrouch) break;
                    mapCrouchLocked = true;
                    if (!isCrouching && canMove)
                    {
                        fastCrouch = command == "crouchinstantly";
                        Crouch();
                    }
                    break;
            }
        }

        private void StepMapPath()
        {
            pathVelocity = Vector3.zero;
            if (!MapDriven) return;
            if (agent.enabled) agent.enabled = false;
            if (!canThink || !canMove || stomping || cannonBusy) return;
            var corner = MapPath.Corner;
            if (corner && corner.GetParam("ForceCrouch") && !isCrouching && !mapNoCrouch)
            {
                Crouch();
                return;
            }
            if (isCrouching && (corner && corner.GetParam("NoCrouch") || mapNoCrouchWalk && !mapCrouchLocked))
            {
                Stand();
                return;
            }
            float rootHeight = StandingStriderHeight - (490f - mapHeight) * Maps.Source.SourceBsp.Units;
            pathVelocity = MapPath.StepStrider(MapWalkSpeed, legGroundHeight + rootHeight, Time.fixedDeltaTime);
        }

        public override void FixedUpdate()
        {
            if (isDead || isBeingMindControlled) return;

            base.FixedUpdate();

            if (MapPath != null && !IsNetworkReplica && !mindControl) StepMapPath();
            if (carriedByDropShip)
            {
                transform.localPosition = new Vector3(0, -1, 0);
                transform.localRotation = Quaternion.identity;
            }

            if (mindControl && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
            }

            if ((!MapDriven || !MapPath.Moving || cannonBusy) && currentTargetLookAt != Vector3.zero && !carriedByDropShip)
            {
                Vector3 targetDirection = new Vector3(currentTargetLookAt.x, 0f, currentTargetLookAt.z).normalized;
                if (targetDirection != Vector3.zero)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(targetDirection);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * MaxYawSpeed * Time.deltaTime);
                }
            }
        }

        public void InputSetCannonTarget(string targetName)
        {
            Transform target = GameObject.Find(targetName)?.transform;
            if (target != null)
                SetCannonShootTarget(target);
            else
                Log.Warn($"Strider {name} could not find target '{targetName}' for big gun attack.");
        }

        public Vector3 crouchStartPos;
        public float lastBoundCheck = 0f;
        public float boundCheckInterval = 0.012f;

        protected override void Update()
        {
            if (isCharging)
                transform.FindBone("cannonaim").LookAt(targetPos);

            if (isBeingMindControlled) return;

            if (MapPath == null && pathCorner != null && agent.enabled && agent.isOnNavMesh)
            {
                if (agent.remainingDistance <= agent.stoppingDistance + 0.5f)
                {
                    PathCorner nextCorner = pathCorner.GetNextPathCorner();
                    if (nextCorner != null)
                    {
                        nextCorner.InputPass();
                        this.DelayedAction(nextCorner.GetDelay(), () =>
                        {
                            SetPathCorner(nextCorner);
                            lastStateChangeTime = Time.time;
                        });
                    }
                }
            }

            UpdateLegGround();
            UpdateAnimation();
            UpdateStompTarget();

            if (Time.time - lastBoundCheck >= boundCheckInterval)
            {
                CapsuleCollider collider = GetComponent<CapsuleCollider>();
                collider.center = new Vector3(collider.center.x, isCrouching ? -12.53f : -0.55f, collider.center.z);
                centreOfBounds = collider.bounds.center;
                lastBoundCheck = Time.time;
            }

            if (mindControl)
            {
                if (mindControlCamera == null)
                    CreateMindControlCamera();
                HandleMindControlCameraInput();
                HandleMindControlInput();
                HandleMindControlMovement();

                if (mindControlCamera != null && fallbackTarget != null)
                {
                    fallbackTarget.position = transform.position + transform.forward * 8f;
                    currentTarget = fallbackTarget;
                }

                base.Update();
                return;
            }
            else if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            UpdateMinigun(Time.deltaTime);

            if (!canMove && isCrouching && agent.enabled)
            {
                agent.velocity = Vector3.zero;
                agent.Warp(crouchStartPos);
            }

            if (agent.enabled && agent.isOnNavMesh)
            {
                if ((!canMove || cannonBusy || stomping) && agent.destination != transform.position)
                    agent.SetDestination(transform.position);
                else if (canMove && !cannonBusy && !stomping && agent.destination != savedNavAgentTarget)
                    agent.SetDestination(savedNavAgentTarget);
            }

            if (didForceNotice && forcedNoticeTarget != null && currentState != State.Hunt)
                ChangeState(State.Hunt);

            if (currentState != State.Idle && !cannonBusy && !stomping && agent.enabled && agent.hasPath)
            {
                if (currentTarget != null && (enemyVisible || Time.time - lastSeenEnemyTime < TIME_STOP_FACING_ENEMY || IsPlayerTarget(currentTarget)))
                {
                    LookAt(currentTarget.position, 1);
                }
                else
                {
                    switch (followPathType)
                    {
                        case FollowPathType.Default:
                        case FollowPathType.LookAtTarget:
                            if (agent.path.corners.Length > 1)
                                LookAt(agent.path.corners[1], 1);
                            else
                                LookAt(agent.destination, 1);
                            break;
                        case FollowPathType.LookAtDestination:
                            LookAt(agent.destination, 1);
                            break;
                        case FollowPathType.HandledElsewhere:
                        case FollowPathType.UseBaseAgentRotation:
                            if (agent.velocity.sqrMagnitude > 0.04f)
                                LookAt(transform.position + agent.velocity, 1);
                            break;
                    }
                }
            }
            base.Update();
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

            cameraPitch = Mathf.Clamp(cameraPitch, minPitch, maxPitch);

            CalculateTargetCameraPosition();
            LookAt(mindControlCamera.transform.position + mindControlCamera.transform.forward * 100f, 2, 0f);

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 2f, 15f, 50f);
        }

        private void HandleMindControlInput()
        {
            if (!mindControl) return;
            if (!canMove) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;

            Vector3 movementInput = Vector3.zero;

            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;

            mindControlMovementInput = movementInput.normalized;

            bool isCtrlPressed = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            if (isCtrlPressed && !mindControlCrouchDebounce)
            {
                mindControlCrouchDebounce = true;
                mindControlCrouchToggle = !mindControlCrouchToggle;

                if (mindControlCrouchToggle && !isCrouching)
                    Crouch();
                else if (!mindControlCrouchToggle && isCrouching)
                    Stand();
            }
            else if (!isCtrlPressed)
            {
                mindControlCrouchDebounce = false;
            }

            bool isShiftPressed = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            if (isShiftPressed && !mindControlRunDebounce)
            {
                mindControlRunDebounce = true;
                mindControlRunToggle = !mindControlRunToggle;

                if (mindControlRunToggle && !isRunning && !isCrouching)
                    Run();
                else if (!mindControlRunToggle && isRunning && !isCrouching)
                    Walk();
            }
            else if (!isShiftPressed)
            {
                mindControlRunDebounce = false;
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlMinigunAttacking = mouse.leftButton.isPressed;
                mindControlBigGunAttacking = mouse.rightButton.isPressed;

                if (mindControlMinigunAttacking && !mindControlMinigunDebounce)
                {
                    mindControlMinigunDebounce = true;
                    StartMindControlMinigunAttack(GetMindControlTargetPosition());
                }
                else if (!mindControlMinigunAttacking)
                {
                    mindControlMinigunDebounce = false;
                }

                if (mindControlBigGunAttacking && !mindControlBigGunDebounce)
                {
                    mindControlBigGunDebounce = true;
                    ChargeBigGun(GetMindControlTargetPosition());
                }
                else if (!mindControlBigGunAttacking)
                {
                    mindControlBigGunDebounce = false;
                }
            }
        }

        private void StartMindControlMinigunAttack(Vector3 targetPos)
        {
            StartCoroutine(MindControlMinigunShoot(12, targetPos));
        }

        private IEnumerator MindControlMinigunShoot(int rounds, Vector3 targetPos)
        {
            while (rounds > 0 && mindControlMinigunAttacking)
            {
                MinigunAttack(targetPos);
                rounds--;
                yield return new WaitForSeconds(1f / MinigunRate);
            }
        }

        public override bool DeflectProjectiles() => true;
        public override bool CanBleed => false;

        private void HandleMindControlMovement()
        {
            if (!mindControl) return;
            if (!canMove) return;

            if (mindControlMovementInput.magnitude > 0.1f && mindControlCamera != null)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;

                cameraForward.y = 0;
                cameraForward.Normalize();
                cameraRight.y = 0;
                cameraRight.Normalize();

                Vector3 worldMovement = cameraForward * mindControlMovementInput.z + cameraRight * mindControlMovementInput.x;

                if (worldMovement.magnitude > 0.1f)
                {
                    agent.SetDestination(transform.position + worldMovement * 5f);
                    agent.velocity = worldMovement.normalized * mindControlSpeed;
                }
            }
            else
            {
                agent.SetDestination(transform.position);
                savedNavAgentTarget = transform.position;
            }
        }

        private Vector3 GetMindControlTargetPosition()
        {
            if (mindControlCamera == null) return transform.position + transform.forward * 50f;

            Vector3 rayOrigin = mindControlCamera.transform.position;
            Vector3 rayDirection = mindControlCamera.transform.forward;

            if (Physics.Raycast(rayOrigin, rayDirection, out RaycastHit hit, 500f, groundLayer))
                return hit.point;

            return rayOrigin + rayDirection * 500f;
        }

        public void UpdateAnimation()
        {
            if (!agent.enabled && !MapDriven) return;
            Vector3 localVelocity = transform.InverseTransformDirection(MapDriven ? pathVelocity : agent.velocity);
            float speed = Mathf.Max(0.01f, MapDriven ? MapWalkSpeed : agent.speed);
            animator.SetFloat(StriderAnimMoveX, localVelocity.x / speed, 0.1f, Time.deltaTime);
            animator.SetFloat(StriderAnimMoveZ, localVelocity.z / speed, 0.1f, Time.deltaTime);
        }

        private void SetAgentHeight(float height) => agent.baseOffset = height / Mathf.Max(.01f, transform.lossyScale.y);

        public void Crouch()
        {
            SetAgentHeight(CrouchingStriderHeight);
            animator.CrossFade("Crouch", 0.2f);
            canMove = false;
            crouchStartPos = transform.position;
            isCrouching = true;
            agent.speed = CrouchingSpeed;
            agent.acceleration = 100f;
            agent.enabled = false;
            nextPostureChangeTime = Time.time + Random.Range(8f, 16f);
            if (fastCrouch) animator.speed = 10f;
            this.DelayedAction(fastCrouch ? .611f : 6.11f, () =>
            {
                if (fastCrouch) animator.speed = 1f;
                fastCrouch = false;
                canMove = true;
                if (!MapDriven && !carriedByDropShip) agent.enabled = true;
            });
        }

        public void Stand()
        {
            SetAgentHeight(StandingStriderHeight);
            animator.CrossFade("Stand", 0.2f);
            canMove = false;
            isCrouching = false;
            agent.acceleration = 8f;
            agent.speed = DefaultSpeed;
            agent.enabled = false;
            nextPostureChangeTime = Time.time + Random.Range(8f, 16f);
            this.DelayedAction(5.46f, () => { canMove = true; if (!MapDriven && !carriedByDropShip) agent.enabled = true; });
        }

        public void Run()
        {
            if (isCrouching || isRunning)
                return;
            agent.speed = RunningSpeed;
            isRunning = true;
            animator.CrossFade("RunMovement", 0.2f);
        }

        public void Walk()
        {
            if (isCrouching)
                return;
            agent.speed = DefaultSpeed;
            if (!isRunning && animator.GetCurrentAnimatorStateInfo(0).IsName("DefaultMovement"))
                return;
            isRunning = false;
            animator.CrossFade("DefaultMovement", 0.2f);
        }

        public void DamageAnimation()
        {
            animator.Play("OuchSoft", 1);
            foreach (StriderFootIK foot in Feet())
                foot.Freeze();
            Rig rig = transform.FindBone("Rig 1")?.GetComponent<Rig>();
            if (rig) rig.weight = 0;
            this.DelayedAction(1.12f, () =>
            {
                foreach (StriderFootIK foot in Feet())
                    foot.Unfreeze();
                if (rig) rig.weight = 1;
            });
        }

        public Vector3 currentTargetLookAt;

        public void LookAt(Vector3 position, int type, float turnSpeed = 0f)
        {
            agent.updateRotation = false;
            agent.updateUpAxis = false;

            switch (type)
            {
                case 0:
                    AimMinigun(position);
                    break;
                case 1:
                case 2:
                    currentTargetLookAt = position - transform.position;
                    break;
            }
        }

        protected internal override float PossessedAttackInterval => .14f;
        protected internal override float PossessedCameraDistance => 19f;

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) =>
            isCrouching ? CrouchingSpeed : sprint ? RunningSpeed : DefaultSpeed;

        protected internal override void UpdatePossessedMotion(Vector3 localVelocity)
        {
            if (!animator) return;
            bool sprint = agent && agent.speed == RunningSpeed;
            if (!isCrouching && isRunning != sprint)
            {
                isRunning = sprint;
                animator.CrossFade(sprint ? "RunMovement" : "DefaultMovement", .2f);
            }
            animator.SetFloat(StriderAnimMoveX, localVelocity.x, .1f, Time.fixedDeltaTime);
            animator.SetFloat(StriderAnimMoveZ, localVelocity.z, .1f, Time.fixedDeltaTime);
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !minigunMuzzleFlash || !ShootLibrary.Instance) return false;
            MinigunAttack(minigunMuzzleFlash.transform.position + aim * 100f);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (!isCharging && bigCannonMuzzleFlash && gunship_belly_chargeUp && Time.time >= lastBigGunFireTime + bigGunCooldown)
                ChargeBigGun(bigCannonMuzzleFlash.transform.position + aim * 100f);
            return true;
        }

        private float MinigunRate => isAgressive ? 10f : 5f;

        public void MinigunAttack(Vector3 targetPos)
        {
            AimMinigun(targetPos);
            SnapMinigunTo(targetPos);
            FireMinigunRound(targetPos);
        }

        private void AimMinigun(Vector3 position)
        {
            minigunAimPoint = position;
            if (!minigunAimValid)
                minigunAimSmoothed = position;
            minigunAimValid = true;
            minigunScriptedAim = true;
        }

        private void SnapMinigunTo(Vector3 position)
        {
            minigunAimSmoothed = position;
            ComputeMinigunAngles(position, out minigunYaw, out minigunPitch);
            ApplyMinigunRotation();
        }

        private void FireMinigunRound(Vector3 aimPoint)
        {
            if (!minigunMuzzleFlash || !ShootLibrary.Instance)
                return;
            Vector3 muzzle = minigunMuzzleFlash.transform.position;
            Vector3 barrel = headMinigun ? headMinigun.forward : (aimPoint - muzzle).normalized;
            float distance = Mathf.Max(5f, Vector3.Distance(muzzle, aimPoint));
            Vector3 spread = Random.insideUnitSphere * Mathf.Tan(Mathf.Deg2Rad * 1f) * distance;
            if (HL2FXLibrary.Ready)
            {
                HL2FXLibrary.Instance.StriderMuzzleFlash(minigunMuzzleFlash.transform, barrel);
                GPhys.PhysNetwork.NpcParticleRelay.Publish(this, GPhys.PhysNetwork.NpcParticleRelay.StriderMuzzleKind, minigunMuzzleFlash.transform, barrel);
            }
            else
                GPhys.PhysNetwork.NpcParticleRelay.Play(this, minigunMuzzleFlash);
            PlayClips(striderMinigun);
            ShootLibrary.Instance.FireShot(BulletType.AR2, muzzle, muzzle + barrel * distance + spread, transform,
                damageMultiplier: ShootLibrary.Instance.ShotDamageMultiplier(BulletType.AR2, currentTarget && RetroPlayerTargets.IsPlayer(currentTarget) ? 5f : 15f));
        }

        private void ComputeMinigunAngles(Vector3 point, out float yaw, out float pitch)
        {
            Vector3 origin = headMinigun ? headMinigun.position : transform.position;
            Vector3 local = transform.InverseTransformDirection(point - origin);
            yaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            pitch = Mathf.Atan2(-local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
            yaw = Mathf.Clamp(yaw, -MINIGUN_YAW_LIMIT, MINIGUN_YAW_LIMIT);
            pitch = Mathf.Clamp(pitch, -MINIGUN_PITCH_LIMIT, MINIGUN_PITCH_LIMIT);
        }

        private void ApplyMinigunRotation()
        {
            if (!headMinigun)
                return;
            Quaternion world = transform.rotation * Quaternion.Euler(minigunPitch, minigunYaw, 0f);
            miniGunLocalRotationTarget = headMinigun.parent ? Quaternion.Inverse(headMinigun.parent.rotation) * world : world;
            headMinigun.localRotation = miniGunLocalRotationTarget;
        }

        private bool MinigunOnTarget(Vector3 point)
        {
            ComputeMinigunAngles(point, out float yaw, out float pitch);
            return Mathf.Abs(Mathf.DeltaAngle(yaw, minigunYaw)) < 4f && Mathf.Abs(Mathf.DeltaAngle(pitch, minigunPitch)) < 4f;
        }

        private bool CanStartShooting(Transform target)
        {
            if (target == null || !enemyVisible || cannonBusy || Time.time < minigunHoldUntil)
                return false;
            Vector3 to = target.position - transform.position;
            to.y = 0f;
            Vector3 forward = transform.forward;
            forward.y = 0f;
            if (Vector3.Dot(forward.normalized, to.normalized) < 0.707f)
                return false;
            if (IsPlayerTarget(target) && PlayerHasFreePass())
                return false;
            return true;
        }

        private Vector3 TargetAimPoint(Transform target)
        {
            if (IsPlayerTarget(target))
                return target.position - Vector3.up * 0.25f;
            GNPC npc = target.GetComponent<GNPC>();
            return npc ? npc.WorldSpaceCenter() : target.position;
        }

        private Vector3 ComputeStitchAnchor(Transform target)
        {
            if (IsPlayerTarget(target))
            {
                Transform view = target;
                Vector3 toStrider = (EyePosition() - view.position).normalized;
                if (Vector3.Dot(view.forward, toStrider) < 0.5f)
                    return view.forward * (320f * HU);
                Vector3 side = Vector3.Cross(Vector3.up, toStrider).normalized;
                return Vector3.up * (Random.Range(160f, 240f) * HU) + side * (Random.Range(-100f, 100f) * HU);
            }
            Vector3 dir = (target.position - transform.position);
            dir.y = 0f;
            Vector3 lateral = Vector3.Cross(Vector3.up, dir.normalized);
            return lateral * (Random.Range(60f, 120f) * HU * (Random.value < 0.5f ? -1f : 1f)) - Vector3.up * (Random.Range(80f, 200f) * HU);
        }

        private void StartBurst(Transform target)
        {
            if (minigunTarget != target && minigunTarget != null)
            {
                minigunTarget = target;
                minigunNextBurstTime = Time.time + 1.5f + Random.Range(0f, 0.5f);
                return;
            }
            minigunTarget = target;
            minigunBurstDuration = 2.5f + Random.Range(0f, 1f);
            minigunBurstEnd = Time.time + minigunBurstDuration;
            minigunAnchorOffset = ComputeStitchAnchor(target);
            minigunState = MinigunState.Shooting;
        }

        private void StopBurst(float downtime)
        {
            if (minigunState == MinigunState.Shooting)
            {
                minigunState = MinigunState.Downtime;
                minigunNextBurstTime = Time.time + downtime;
            }
        }

        public void StopShootingForSeconds(float seconds)
        {
            minigunHoldUntil = Mathf.Max(minigunHoldUntil, Time.time + seconds);
            StopBurst(seconds);
        }

        private void UpdateMinigun(float dt)
        {
            if (minigunState == MinigunState.Downtime && Time.time >= minigunNextBurstTime)
                minigunState = MinigunState.Idle;

            Transform target = currentTarget;
            bool validTarget = target != null && IsTargetValid(target) && target != fallbackTarget;

            if (minigunState == MinigunState.Shooting)
            {
                if (!validTarget || target != minigunTarget || Time.time < minigunHoldUntil || (!enemyVisible && Time.time - lastSeenEnemyTime > 0.5f))
                {
                    StopBurst(MINIGUN_DOWNTIME);
                }
                else
                {
                    float remaining = minigunBurstEnd - Time.time;
                    float factor = Mathf.Clamp01((remaining - MINIGUN_ON_TARGET_TIME) / minigunBurstDuration);
                    Vector3 aim = TargetAimPoint(target);
                    minigunAimPoint = aim + minigunAnchorOffset * factor;
                    minigunAimValid = true;

                    if (Time.time >= minigunNextShotTime)
                    {
                        minigunNextShotTime = Time.time + 1f / MinigunRate;
                        FireMinigunRound(minigunAimSmoothed);
                    }

                    if (remaining <= 0f)
                        StopBurst(MINIGUN_DOWNTIME);
                }
            }
            else if (validTarget && enemyVisible)
            {
                minigunAimPoint = TargetAimPoint(target);
                minigunAimValid = true;
                if (minigunState == MinigunState.Idle && Time.time >= minigunNextBurstTime && CanStartShooting(target))
                    StartBurst(target);
            }
            else if (!minigunScriptedAim && Time.time >= minigunNextTwitch)
            {
                minigunNextTwitch = Time.time + Random.Range(0.3f, 2f);
                Vector3 dir = Quaternion.Euler(Random.Range(-15f, 30f), Random.Range(-60f, 60f), 0f) * Vector3.forward;
                minigunAimPoint = EyePosition() + transform.TransformDirection(dir) * 30f;
                minigunAimValid = true;
            }

            if (!minigunAimValid)
                return;

            minigunAimSmoothed = Vector3.Lerp(minigunAimSmoothed, minigunAimPoint, 1f - Mathf.Pow(0.5f, dt / 0.1f));
            ComputeMinigunAngles(minigunAimSmoothed, out float yaw, out float pitch);
            minigunYaw = Mathf.MoveTowardsAngle(minigunYaw, yaw, MINIGUN_YAW_RATE * dt);
            minigunPitch = Mathf.MoveTowardsAngle(minigunPitch, pitch, MINIGUN_PITCH_RATE * dt);
            ApplyMinigunRotation();
            minigunScriptedAim = false;
        }

        public void StartMiniGunAttack(int rounds)
        {
            if (currentTarget != null)
            {
                minigunNextBurstTime = 0f;
                minigunHoldUntil = 0f;
                minigunState = MinigunState.Idle;
                StartBurst(currentTarget);
            }
        }

        public float CalculateLengthOfAttack(int rounds)
        {
            return rounds / MinigunRate;
        }

        public bool CanSeeDotProduct(Vector3 targetPos, float requiredDot)
        {
            Vector3 directionToTarget = (targetPos - headMinigun.position).normalized;
            return Vector3.Dot(headMinigun.forward, directionToTarget) >= requiredDot;
        }

        private bool PlayerHasFreePass() => freePassActive && freePassTime > 0f;

        private void UpdateFreePass(float dt)
        {
            Transform player = GlobalGorillaTransform;
            if (player == null || currentTarget != player)
            {
                freePassTime = Mathf.Min(FREEPASS_DURATION, freePassTime + FREEPASS_REFILL * dt);
                return;
            }

            if (!enemyVisible)
            {
                if (freePassUnseenTime == 0f)
                    freePassHidePosition = player.position;
                freePassUnseenTime += dt;
                freePassTime = Mathf.Min(FREEPASS_DURATION, freePassTime + FREEPASS_REFILL * dt);
                freePassActive = false;
                return;
            }

            if (freePassUnseenTime >= FREEPASS_TIME_TO_TRIGGER && (player.position - freePassHidePosition).magnitude < FREEPASS_MOVE_TOLERANCE)
                freePassActive = true;
            freePassUnseenTime = 0f;

            if (freePassActive)
            {
                freePassTime -= dt;
                if (freePassTime <= 0f)
                {
                    freePassTime = 0f;
                    freePassActive = false;
                }
            }
        }

        public bool isCharging = false;
        public Vector3 targetPos = Vector3.zero;

        public void ChargeBigGun(Vector3 targetPos)
        {
            if (cannonBusy)
                return;
            if (cannonRoutine != null)
                StopCoroutine(cannonRoutine);
            cannonRoutine = StartCoroutine(CannonSchedule(null, targetPos, false));
        }

        private IEnumerator CannonSchedule(Transform target, Vector3 fallback, bool face)
        {
            cannonBusy = true;
            savedNavAgentTarget = transform.position;
            StopShootingForSeconds(5f);

            if (face)
            {
                float faceUntil = Time.time + 3f;
                while (Time.time < faceUntil)
                {
                    Vector3 p = target ? target.position : fallback;
                    LookAt(p, 1);
                    Vector3 to = p - transform.position;
                    to.y = 0f;
                    if (to.sqrMagnitude < 0.01f || Vector3.Angle(transform.forward, to) < 5f)
                        break;
                    yield return null;
                }
                yield return new WaitForSeconds(1f);
            }

            isCharging = true;
            targetPos = target ? target.position : fallback;
            PlayClip(gunship_belly_chargeUp);
            ChargeCannonEffect();
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, StriderChargeEffect, transform.position, targetPos, Vector3.zero);
            Transform distort = transform.FindBone("FlashDistort");
            if (distort)
            {
                ChargeDisplacement = distort.gameObject.AddComponent<VisualDisplacement>();
                ChargeDisplacement.overrideNormalStrength = true;
                StartCoroutine(ChargeBigGunDistortIncrease(CANNON_AIM_TIME, 1f, 0f));
            }

            float aimUntil = Time.time + CANNON_AIM_TIME;
            while (Time.time < aimUntil)
            {
                if (target)
                    targetPos = target.position;
                yield return null;
            }

            FireBigGun(targetPos, target);
            lastBigGunFireTime = Time.time;
            nextCannonTime = Time.time + CANNON_NEXT_SHOT;
            yield return new WaitForSeconds(1f);

            minigunHoldUntil = Time.time + 1f;
            cannonBusy = false;
            cannonRoutine = null;
        }

        public void FireBigGun(Vector3 targetPos) => FireBigGun(targetPos, null);

        private const string StriderChargeEffect = "striderchg";
        private const string StriderFireEffect = "striderfire";

        internal override void ReplayNpcEffect(string effect, Vector3 point, Vector3 direction, Vector3 extra)
        {
            switch (effect)
            {
                case StriderChargeEffect:
                    PlayClip(gunship_belly_chargeUp);
                    ChargeCannonEffect();
                    break;
                case StriderFireEffect:
                    PlayClip(gunship_belly_attack);
                    Vector3 blast = direction;
                    FireCannonEffect(blast);
                    this.DelayedAction(0.2f, () =>
                    {
                        if (ExplosionLibrary.Instance)
                            ExplosionLibrary.Instance.ExplodeVisualOnly("StriderCannon_Explode", blast);
                    });
                    break;
                default:
                    base.ReplayNpcEffect(effect, point, direction, extra);
                    break;
            }
        }

        private Maps.Source.SourceParticleEffect cannonIntake;

        private void ChargeCannonEffect()
        {
            if (!bigCannonMuzzleFlash) return;
            cannonIntake?.Stop();
            cannonIntake = SourceEffects.Attach("Weapon_Combine_Ion_Cannon_Intake", bigCannonMuzzleFlash.transform);
            if (cannonIntake == null) bigCannonMuzzleFlash.Play();
            else this.DelayedAction(CANNON_AIM_TIME, cannonIntake.Stop);
        }

        private void FireCannonEffect(Vector3 blast)
        {
            if (!bigCannonMuzzleFlash) return;
            Vector3 muzzle = bigCannonMuzzleFlash.transform.position;
            Vector3 way = blast - muzzle;
            Quaternion facing = Quaternion.LookRotation(way.sqrMagnitude > 0.0001f ? way : Vector3.down);
            SourceEffects.Play("Weapon_Combine_Ion_Cannon", muzzle, facing)?.Pin(1, blast, facing);
        }

        private void FireBigGun(Vector3 targetPos, Transform target)
        {
            Transform aim = transform.FindBone("cannonaim");
            if (aim) aim.LookAt(targetPos);
            PlayClip(gunship_belly_attack);
            Vector3 muzzle = bigCannonMuzzleFlash ? bigCannonMuzzleFlash.transform.position : transform.position;
            Vector3 direction = (targetPos - muzzle).normalized;
            Vector3 blast = targetPos;
            if (Physics.Raycast(muzzle, direction, out RaycastHit hit, 8192f * HU, groundLayer, QueryTriggerInteraction.Ignore))
                blast = hit.point + hit.normal * (16f * HU);
            isCharging = false;
            FireCannonEffect(blast);
            GPhys.PhysNetwork.PhysNetworking.PublishNpcEffect(this, StriderFireEffect, transform.position, blast, Vector3.zero);

            this.DelayedAction(0.2f, () =>
            {
                if (ExplosionLibrary.Instance)
                    ExplosionLibrary.Instance.Explode("StriderCannon_Explode", blast);
                if (target != null && target.TryGetComponent(out GNPC victim) && !victim.IsDead && victim != this)
                    victim.ForceKill("Strider");
                if (targetCannonShoot != null)
                {
                    onCannonShoot?.Invoke();
                    targetCannonShoot = null;
                    onCannonShoot = null;
                    NPCShouldCrouch = false;
                    if (currentState == State.ChasingTargetToCannon)
                        ChangeState(State.Patrol);
                }
            });
        }

        public IEnumerator ChargeBigGunDistortIncrease(float duration, float targetWhenShooting, float targetWhenFinishedShot)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                if (ChargeDisplacement != null)
                {
                    float goal = elapsed >= duration * 0.5f ? targetWhenFinishedShot : targetWhenShooting;
                    ChargeDisplacement.normalStrength = Mathf.Lerp(ChargeDisplacement.normalStrength, goal, Time.deltaTime * 5f);
                }
                yield return null;
            }
            if (ChargeDisplacement) Destroy(ChargeDisplacement);
        }

        public void OnBellyCannonHit(RaycastHit hit)
        {
            ExplosionLibrary.Instance.Explode("StriderCannon_Explode", hit.point);
            onCannonShoot?.Invoke();
        }

        Vector3 CalculateStompHitPosition(GNPC pEnemy)
        {
            return (pEnemy.WorldSpaceCenter() + pEnemy.EyePosition()) * 0.5f;
        }

        Vector3 CalculateStompHitPosition()
        {
            return GlobalGorillaTransform ? GlobalGorillaTransform.position - Vector3.up * 0.3f : leftFootIK.footTarget.position;
        }

        private float StriderEnemyDistance(Transform enemy)
        {
            Vector3 delta = enemy.position - transform.position;
            float bottom = legGroundHeight;
            float top = transform.position.y;
            float ey = enemy.position.y;
            float dz = ey < bottom ? bottom - ey : ey > top ? ey - top : 0f;
            return new Vector3(delta.x, dz, delta.z).magnitude;
        }

        private bool CanStomp(Transform enemy)
        {
            if (enemy == null || stomping || cannonBusy || !canMove || isCrouching || Time.time < nextStompTime)
                return false;
            if (IsPlayerTarget(enemy))
                return false;
            GNPC npc = enemy.GetComponent<GNPC>();
            if (!npc || npc.IsDead || !enemyVisible)
                return false;
            if (StriderEnemyDistance(enemy) > STRIDER_STOMP_RANGE)
                return false;
            Vector3 delta = enemy.position - transform.position;
            if (Mathf.Abs(Vector3.Dot(transform.right, delta)) > STRIDER_STOMP_LATERAL)
                return false;
            if (Vector3.Dot(transform.forward, delta) < 0f)
                return false;
            if (Mathf.Abs(npc.GetAbsOrigin().y - legGroundHeight) > STRIDER_STOMP_GROUND_DELTA)
                return false;
            return true;
        }

        public void StompAttack(Transform target)
        {
            if (isCrouching || stomping || target == null)
                return;

            LookAt(target.position, 2);
            animator.CrossFade("strider_melee", 0.2f);
            canMove = false;
            stomping = true;
            stompVictim = target.GetComponent<GNPC>();
            nextStompTime = Time.time + STRIDER_STOMP_INTERVAL;
            Transform stompTarget = target;

            this.DelayedAction(0.45f, () =>
            {
                if (stomping) leftFootIK.SetOverride(StompPoint(stompTarget), 1f, 1f / 0.7f);
            });
            this.DelayedAction(1.15f, () =>
            {
                if (stomping) StompHit(StompPoint(stompTarget));
            });
            this.DelayedAction(1.9f, () => leftFootIK.ClearOverride(1f));
            this.DelayedAction(3.10f, () =>
            {
                canMove = true;
                stomping = false;
                stompVictim = null;
                leftFootIK.ClearOverride(4f);
            });
        }

        private Vector3 StompPoint(Transform target)
        {
            if (target == null)
                return leftFootIK.footTarget.position;
            GNPC npc = target.GetComponent<GNPC>();
            return npc && !npc.IsDead ? CalculateStompHitPosition(npc) : IsPlayerTarget(target) ? CalculateStompHitPosition() : target.position;
        }

        private void UpdateStompTarget()
        {
            if (stomping && stompVictim != null && !stompVictim.IsDead && leftFootIK.OverrideActive)
                leftFootIK.SetOverride(CalculateStompHitPosition(stompVictim), 1f, 1f / 0.7f);
        }

        public void ThrowAway()
        {
            if (isCrouching)
                return;
            animator.SetTrigger("Flick");
            canMove = false;
            this.DelayedAction(0.9f, () =>
            {
                ReleaseSkewer(transform.right * -6f + Vector3.up * 4f);
                skeweredNPCRagdoll = null;
            });
            this.DelayedAction(2f, () => canMove = true);
        }

        public void StompHit(Vector3 hitPosition)
        {
            PlayClips(striderSkewerSound);

            float stompRange = 0.6f;
            bool didHit = false;

            if (GlobalGorillaTransform != null && GTHealth.Instance.currentHealth > 0)
            {
                if (Vector3.Distance(GlobalGorillaTransform.position, hitPosition) <= stompRange * 1.5f)
                {
                    GTHealth.Instance.Damage(500f, GTHealth.DamageType.Crush, "Strider");
                    didHit = true;
                }
            }

            foreach (GNPC npc in Plugin.SpawnedGNPCs_GNPCType.ToArray())
            {
                if (npc == null || npc == this || npc.IsDead)
                    continue;

                Vector3 stab = CalculateStompHitPosition(npc);
                if (Vector3.Distance(stab, hitPosition) <= Mathf.Max(stompRange, npc.WorldAlignSize().y * 0.5f) || npc == stompVictim && Vector3.Distance(stab, leftFootIK.footTarget.position) < 2.5f)
                {
                    skeweredNPCRagdoll = npc.SkewerNPC(leftFootIK.footTarget);
                    if (skeweredNPCRagdoll)
                        ragdollTime = Time.time + STRIDER_RAGDOLL_TIME;
                    didHit = true;
                    break;
                }
            }

            if (!didHit)
                PlayClips(striderFootstepSound);
        }

        public void PlayClips(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
                return;
            AudioClip clipToPlay = clips[Random.Range(0, clips.Length)];
            if (clipToPlay) striderAudioSource.PlayOneShot(clipToPlay);
        }

        public void PlayClip(AudioClip clip)
        {
            if (clip == null)
                return;
            striderAudioSource.PlayOneShot(clip);
        }

        public FollowPathType guiPathType;

        public void GoToDestination(Vector3 destination, bool estimate = false, bool run = false, bool crouch = false, FollowPathType type = FollowPathType.Default)
        {
            if (agent == null)
            {
                Log.Error("NavMeshAgent is null!");
                return;
            }

            if (MapDriven)
            {
                MapPath.Roam(destination);
                return;
            }

            Vector3 final = pathCorner != null ? pathCorner.transform.position : destination;
            if (estimate)
            {
                if (NavMesh.SamplePosition(final, out NavMeshHit hit, 30f, NavMesh.AllAreas))
                {
                    final = hit.position;
                }
                else
                {
                    Log.Warn($"Could not find valid NavMesh position near {destination}");
                    return;
                }
            }

            if (crouch && !isCrouching && canMove)
                Crouch();
            else if (!crouch && isCrouching && canMove)
                Stand();

            if (!isCrouching)
            {
                if (run) Run();
                else Walk();
            }

            savedNavAgentTarget = final;
            followPathType = type;

            if (canMove && agent.enabled && agent.isOnNavMesh)
                agent.SetDestination(final);
        }

        private void Hold()
        {
            savedNavAgentTarget = transform.position;
            MapPath?.Halt();
            if (agent.enabled && agent.isOnNavMesh)
                agent.SetDestination(transform.position);
        }

        public float lastLookAtChangeTime;

        private void ChangeState(State newState)
        {
            if (currentState == newState) return;

            currentState = newState;
            lastStateChangeTime = Time.time;

            switch (newState)
            {
                case State.Idle:
                    savedNavAgentTarget = transform.position;
                    followPathType = FollowPathType.Default;
                    break;
                case State.Patrol:
                    followPathType = FollowPathType.Default;
                    if (isCrouching && canMove && !NPCShouldCrouch)
                        Stand();
                    else
                        Walk();
                    break;
                case State.Hunt:
                    followPathType = FollowPathType.LookAtTarget;
                    nextRepositionTime = Time.time + Random.Range(6f, 12f);
                    break;
                case State.ChasingTargetToCannon:
                    followPathType = FollowPathType.LookAtTarget;
                    break;
            }
        }

        private Vector3 GetRandomPatrolPoint()
        {
            PathFinder.PathNode randomNode = PathFinder.GetRandomGroundNode();
            Vector3 randomPoint = randomNode != null ? randomNode.Position : spawnPosition + Random.insideUnitSphere * patrolRange;

            if (NavMesh.SamplePosition(randomPoint, out NavMeshHit hit, patrolRange, NavMesh.AllAreas))
                return hit.position;

            return transform.position;
        }

        private void HandlePatrol()
        {
            if (!agent.enabled || !agent.isOnNavMesh)
                return;
            if (!agent.hasPath || agent.remainingDistance < 2f)
                GoToDestination(GetRandomPatrolPoint(), true, false, false, FollowPathType.UseBaseAgentRotation);
        }

        private static bool IsPlayerTarget(Transform target)
        {
            if (target == null) return false;
            if (target == GlobalGorillaTransform) return true;
            return GTPlayer.Instance && target.root == GTPlayer.Instance.transform.root;
        }

        private bool IsTargetValid(Transform target)
        {
            if (target == null) return false;
            if (IsPlayerTarget(target)) return true;
            var npc = target.GetComponent<GNPC>();
            if (npc == null) return target == targetCannonShoot;
            return !npc.IsDead;
        }

        public float lastCanSeeCheckForNoticedTarget = 0f;

        private void HandleHunt()
        {
            if (didForceNotice && forcedNoticeTarget != null)
            {
                if (Time.time - lastCanSeeCheckForNoticedTarget > 0.2f)
                {
                    lastCanSeeCheckForNoticedTarget = Time.time;
                    if (CanSee(forcedNoticeTarget) != SeeResult.DidNotSee)
                    {
                        currentTarget = forcedNoticeTarget;
                        didForceNotice = false;
                        forcedNoticeTarget = null;
                        Hold();
                    }
                    else
                    {
                        GoToDestination(forcedNoticeTarget.position, true, false, false, FollowPathType.LookAtTarget);
                        return;
                    }
                }
                else
                {
                    return;
                }
            }

            if (!IsTargetValid(currentTarget))
            {
                currentTarget = null;
                ChangeState(State.Patrol);
                return;
            }

            if (enemyVisible)
            {
                lastKnownTargetPosition = currentTarget.position;
            }
            else if (Time.time - lastSeenEnemyTime > TIME_CARE_ENEMY && (transform.position - lastKnownTargetPosition).sqrMagnitude < 15f * 15f)
            {
                currentTarget = null;
                ChangeState(State.Patrol);
                return;
            }

            if (skeweredNPCRagdoll != null && ragdollTime > 0f && Time.time > ragdollTime && canMove && !stomping)
            {
                ragdollTime = -1f;
                ThrowAway();
                return;
            }

            if (UpdatePosture())
                return;

            if (CanStomp(currentTarget))
            {
                StompAttack(currentTarget);
                return;
            }

            if (!cannonBusy && Time.time >= nextCannonTime && enemyVisible && ShouldCannonEnemy(currentTarget))
            {
                cannonRoutine = StartCoroutine(CannonSchedule(currentTarget, currentTarget.position, true));
                return;
            }

            if (IsPlayerTarget(currentTarget) && PlayerHasFreePass() && Time.time >= nextHuntSoundTime)
            {
                nextHuntSoundTime = Time.time + Random.Range(8f, 12f);
                PlayClips(Hunt);
            }

            if (enemyVisible)
            {
                if (Time.time >= nextRepositionTime && canMove)
                {
                    nextRepositionTime = Time.time + Random.Range(8f, 16f);
                    if (FindLosPosition(currentTarget, 12f, out Vector3 spot))
                        GoToDestination(spot, true, false, false, FollowPathType.LookAtTarget);
                }
                else if (MapDriven || agent.enabled && agent.isOnNavMesh && (!agent.hasPath || agent.remainingDistance < 1f))
                {
                    Hold();
                }
                LookAt(currentTarget.position, 1);
            }
            else
            {
                bool far = (transform.position - lastKnownTargetPosition).sqrMagnitude > 30f * 30f;
                if (!agent.hasPath || (agent.destination - lastKnownTargetPosition).sqrMagnitude > 4f)
                    GoToDestination(lastKnownTargetPosition, true, far, false, FollowPathType.LookAtTarget);
            }
        }

        private bool ShouldCannonEnemy(Transform enemy)
        {
            if (enemy == null || IsPlayerTarget(enemy) || !enemy.TryGetComponent(out GNPC npc) || npc.IsDead)
                return false;
            float dist = Vector3.Distance(transform.position, enemy.position);
            if (dist < 20f)
                return false;
            if (npc.isMachineryOrPowerful || npc.maxHealth >= 300f)
                return true;
            int near = 0;
            foreach (GNPC other in cachedNPCs)
            {
                if (other && !other.IsDead && other.NpcClass != NpcClass && (other.transform.position - enemy.position).sqrMagnitude < 6f * 6f)
                    near++;
            }
            return near >= 3;
        }

        private bool FindLosPosition(Transform enemy, float radius, out Vector3 spot)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 r = Random.insideUnitCircle * radius;
                Vector3 p = transform.position + new Vector3(r.x, 0f, r.y);
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, radius, NavMesh.AllAreas))
                    continue;
                Vector3 eye = hit.position + Vector3.up * (StandingStriderHeight * 0.95f);
                if (!Physics.Linecast(eye, enemy.position, out RaycastHit block, groundLayer, QueryTriggerInteraction.Ignore) || block.transform.root == enemy.root)
                {
                    spot = hit.position;
                    return true;
                }
            }
            spot = transform.position;
            return false;
        }

        private bool UpdatePosture()
        {
            if (mapCrouchLocked || mapNoCrouch || !canMove || stomping || cannonBusy || Time.time < nextPostureChangeTime)
                return false;

            bool wantCrouch = NPCShouldCrouch;
            if (pathCorner != null)
            {
                if (pathCorner.GetParam("NoCrouch")) wantCrouch = false;
                else if (pathCorner.GetParam("ForceCrouch")) wantCrouch = true;
            }

            if (currentTarget != null && !NPCShouldCrouch)
            {
                SeeResult see = CanSee(currentTarget);
                if (!isCrouching && see == SeeResult.SawAtCrouchPrediction)
                    wantCrouch = true;
                else if (isCrouching && (see == SeeResult.SawNormally || Time.time - lastSeenEnemyTime > TIME_CARE_ENEMY))
                    wantCrouch = false;
                else
                    wantCrouch = isCrouching;
            }

            if (wantCrouch && !isCrouching)
            {
                Crouch();
                return true;
            }
            if (!wantCrouch && isCrouching && CanStandUp())
            {
                Stand();
                return true;
            }
            return false;
        }

        private bool CanStandUp()
        {
            return !Physics.Raycast(centreOfBounds, Vector3.up, STRIDER_HEIGHT_DELTA, groundLayer, QueryTriggerInteraction.Ignore);
        }

        public StriderBuster attachedBuster;

        public override void Gib()
        {
            // CWeaponStriderBuster::CreateDestroyedEffect
            if (attachedBuster != null && HL2FXLibrary.Ready)
                foreach (var way in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                    HL2FXLibrary.Instance.StriderBlood(attachedBuster.transform.position + Random.insideUnitSphere * (32f * HU), way, Random.Range(1, 3));
            transform.FindBone("gibbies").gameObject.AddComponent<Ragdoll>().isStrider = true;
            transform.FindBone("gibbies").gameObject.SetActive(true);
            Plugin.Instance.createdObjects.Add(transform.FindBone("gibbies").gameObject);
            Rigidbody[] rbs = transform.FindBone("gibbies").GetComponentsInChildren<Rigidbody>();
            for (int i = 0; i < rbs.Length; i++)
            {
                rbs[i].isKinematic = false;
                rbs[i].AddExplosionForce(attachedBuster == null ? 500f : 6500f, transform.FindBone("Combine_Strider.Body_Bone").position, 10f);
            }
            Collider[] cols = transform.FindBone("gibbies").GetComponentsInChildren<Collider>();
            for (int i = 0; i < cols.Length; i++)
            {
                Physics.IgnoreCollision(cols[i], GetComponent<Collider>());
                if (attachedBuster != null)
                    Physics.IgnoreCollision(cols[i], attachedBuster.GetComponentInChildren<Collider>());
            }
            transform.FindBone("Strider_Reference").gameObject.SetActive(false);
            transform.FindBone("gibbies").SetParent(null);
            GetComponent<Collider>().enabled = false;
            isDead = true;
            currentState = State.Dead;
            currentHealth = 0;

            Destroy(GetComponent<CapsuleCollider>());
            Destroy(GetComponent<NavMeshAgent>());
            Destroy(gameObject, 0.001f);
        }

        public bool carriedByDropShip = false;
        private void DroppedByShip()
        {
            carriedByDropShip = false;
            if (agent != null)
                agent.enabled = false;

            animator.Play("Deploy");
            canMove = false;
            nextLegGroundTime = 0f;
            UpdateLegGround();
            transform.position = new Vector3(transform.position.x, legGroundHeight + StandingStriderHeight, transform.position.z);
            this.DelayedAction(6.05f, () =>
            {
                if (agent != null && !MapDriven)
                    agent.enabled = true;
                canMove = true;
                savedNavAgentTarget = transform.position;
                ChangeState(State.Patrol);
                animator.CrossFade("DefaultMovement", 0.2f);
                ourDropship = null;
            });
        }

        public Transform targetCannonShoot;
        public Action onCannonShoot;

        public void SetCannonShootTarget(Transform target, Action onShootEvent = null)
        {
            Log.Info("Strider is now targeting cannon at " + target.position);
            targetCannonShoot = target;
            onCannonShoot = onShootEvent;
            ChangeState(State.ChasingTargetToCannon);
        }

        public enum SeeResult
        {
            SawNormally,
            SawAtCrouchPrediction,
            DidNotSee
        }

        public override Vector3 EyePosition()
        {
            return headMinigun ? headMinigun.position : transform.position;
        }

        public SeeResult CanSee(Transform target)
        {
            if (target == null)
                return SeeResult.DidNotSee;
            Vector3 origin = EyePosition();
            if (LineOfSight(origin, target))
                return SeeResult.SawNormally;
            if (!isCrouching && LineOfSight(origin - Vector3.up * STRIDER_HEIGHT_DELTA, target))
                return SeeResult.SawAtCrouchPrediction;
            return SeeResult.DidNotSee;
        }

        private bool LineOfSight(Vector3 origin, Transform target)
        {
            Vector3 end = target.position;
            if (!Physics.Linecast(origin, end, out RaycastHit hit, groundLayer, QueryTriggerInteraction.Ignore))
                return true;
            if (hit.transform.root == target.root || hit.transform.IsChildOf(transform))
                return true;
            return (hit.point - end).sqrMagnitude < 0.25f;
        }

        public float howLongWereWeAbleToSeeOurCannonTarget = 0f;
        public bool didShootCannon = false;

        public virtual void HandleCurrentState()
        {
            if (didForceNotice && forcedNoticeTarget != null && currentState != State.Hunt && currentState != State.ChasingTargetToCannon)
                ChangeState(State.Hunt);
            if (mindControl && currentState != State.MindControlled)
            {
                ChangeState(State.MindControlled);
                return;
            }
            switch (currentState)
            {
                case State.Idle:
                    Hold();
                    break;

                case State.Patrol:
                    if (NPCShouldCrouch && !isCrouching && canMove)
                        Crouch();
                    HandlePatrol();
                    if (currentTarget != null)
                        ChangeState(State.Hunt);
                    break;

                case State.Hunt:
                    HandleHunt();
                    if (currentTarget == null)
                        ChangeState(State.Patrol);
                    break;

                case State.ChasingTargetToCannon:
                    HandleCannonTarget();
                    break;
            }
        }

        private void HandleCannonTarget()
        {
            if (targetCannonShoot == null)
            {
                ChangeState(State.Patrol);
                return;
            }
            if (cannonBusy)
                return;

            SeeResult see = CanSee(targetCannonShoot);
            bool inRange = transform.position.isCloseTo(targetCannonShoot.position, 120f);
            if (see == SeeResult.SawAtCrouchPrediction && !isCrouching && canMove)
            {
                Crouch();
                return;
            }
            if (see != SeeResult.DidNotSee && inRange && canMove)
            {
                howLongWereWeAbleToSeeOurCannonTarget += 0.1f;
                Hold();
                LookAt(targetCannonShoot.position, 1);
                if (Time.time >= nextCannonTime)
                {
                    didShootCannon = true;
                    cannonRoutine = StartCoroutine(CannonSchedule(targetCannonShoot, targetCannonShoot.position, true));
                }
                return;
            }

            howLongWereWeAbleToSeeOurCannonTarget = 0f;
            if (!OnMapPath && (MapDriven || agent.enabled && agent.isOnNavMesh) && (Time.time - lastStateChangeTime > 5f || !agent.hasPath))
            {
                lastStateChangeTime = Time.time;
                GoToDestination(targetCannonShoot.position, true, false, false, FollowPathType.LookAtTarget);
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
                ChangeState(parsedState);
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    savedNavAgentTarget = transform.position;
                    followPathType = FollowPathType.Default;
                    break;
                case State.Patrol:
                    followPathType = FollowPathType.Default;
                    break;
                case State.Hunt:
                    followPathType = FollowPathType.LookAtTarget;
                    break;
            }
        }

        protected override void OnDie()
        {
            PlayClip(striderDeath);
            ChangeState(State.Dead);
            if (mindControlCamera != null)
            {
                Destroy(mindControlCamera.gameObject);
                mindControlCamera = null;
            }
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
                sharedPotentialTargets.Add(GlobalGorillaTransform);

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                cachedNPCs.AddRange(GNPC.FindTargets());
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc && !npc.IsDead) sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        public void ForceNotice(Transform target)
        {
            if (target == null) return;
            didForceNotice = true;
            currentTarget = target;
            forcedNoticeTarget = target;
            lastKnownTargetPosition = target.position;
            lastSeenEnemyTime = Time.time;
            ChangeState(State.Hunt);
        }

        public override int GetTargetScore(Collider target)
        {
            if (target == null)
                return 0;

            if (SourceMapCanTarget?.Invoke(target.transform) == false) return 0;
            if (currentTarget == null || target.transform != currentTarget)
            {
                if (CanSee(target.transform) != SeeResult.SawNormally)
                    return 0;
            }

            if (target == GorillaTagger.Instance.headCollider || target == GorillaTagger.Instance.bodyCollider)
                return 1000;

            if (target.gameObject.TryGetComponent<Headcrab>(out _))
                return 300;
            if (target.gameObject.TryGetComponent<Houndeye>(out _))
                return 400;
            if (target.gameObject.TryGetComponent<ClassicBullSquid>(out _))
                return 500;
            if (target.gameObject.TryGetComponent<Barnacle>(out _))
                return 200;

            if (target.gameObject.TryGetComponent<GNPC>(out GNPC npc))
            {
                if (!(SourceMapCanTarget?.Invoke(npc.transform) ?? (npc.NpcClass != NpcClass && !npc.isNPCTypeThis(npc.NpcClass))))
                    return 0;
                return 250;
            }

            var rb = target.attachedRigidbody;
            if (rb != null && !rb.isKinematic && rb.gameObject.activeInHierarchy)
                return 100;

            return 0;
        }

        public List<Transform> allLastTargets = new List<Transform>();

        private void UpdateTargetDetection()
        {
            if (mindControl) return;
            if (currentTarget && SourceMapCanTarget?.Invoke(currentTarget) == false) currentTarget = null;

            if (currentTarget != null && currentTarget != fallbackTarget)
            {
                enemyVisible = currentState != State.ChasingTargetToCannon && CanSee(currentTarget) == SeeResult.SawNormally;
                if (enemyVisible)
                {
                    lastSeenEnemyTime = Time.time;
                    lastKnownTargetPosition = currentTarget.position;
                }
            }
            else
            {
                enemyVisible = false;
            }

            if (currentState == State.ChasingTargetToCannon) return;

            if (Time.time < individualTargetCheckTime) return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;
            int bestScore = int.MinValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (!IsCombineEnemy(target)) continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr > detectionRangeSqr) continue;

                if (CanSee(target) != SeeResult.SawNormally) continue;

                int score = GetTargetScore(target.GetComponent<Collider>());
                if (score <= 0 && !IsPlayerTarget(target)) continue;
                if (score > bestScore || (score == bestScore && distSqr < closestDistance))
                {
                    bestScore = score;
                    closestDistance = distSqr;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;
                    lastSeenEnemyTime = Time.time;
                    enemyVisible = true;

                    if (Time.time - lastAlertSoundTime > 2f && !allLastTargets.Contains(currentTarget))
                    {
                        lastAlertSoundTime = Time.time;
                        PlayClips(striderAlert);
                        allLastTargets.Add(currentTarget);
                    }

                    if (currentState == State.Patrol || currentState == State.Idle)
                        ChangeState(State.Hunt);
                }
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                    if (currentState == State.Hunt)
                        ChangeState(State.Patrol);
                }
            }
        }

        protected override void OnDestroy()
        {
            if (fallbackTarget != null)
                Destroy(fallbackTarget.gameObject);
            base.OnDestroy();
        }

        protected override void Think()
        {
            if (isDead) return;
            if (mindControl) return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateFreePass(0.1f);
            if (MapPath != null) mapSpeedScale = Mathf.MoveTowards(mapSpeedScale, mapTargetSpeedScale, .0067f);
            if (OnMapPath)
            {
                if (targetCannonShoot) HandleCannonTarget();
                return;
            }
            if (SourceMapCanTarget != null && !currentTarget && !didForceNotice && !targetCannonShoot)
            {
                if (currentState != State.Idle) ChangeState(State.Idle);
                Hold();
                return;
            }
            if (SourceMapCanTarget != null && currentState == State.Idle && currentTarget) ChangeState(State.Hunt);
            HandleCurrentState();
        }

        public override void TakeDamage(float damage)
        {
            Log.Info("Strider wouldve taken damage: " + damage);
        }

        public override bool CanTakeDamageOfType(GTHealth.DamageType type)
        {
            return type == GTHealth.DamageType.Blast;
        }

        private float ScaleBlastDamage(float damage)
        {
            if (damage <= 50f)
                return 0f;
            return maxHealth / 7f;
        }

        private void OnPain()
        {
            PlayClips(striderPain);
            DamageAnimation();
            StopShootingForSeconds(1.1f);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (!CanTakeDamageOfType(type))
                return;
            float scaled = ScaleBlastDamage(damage);
            if (scaled <= 0f)
                return;
            base.TakeDamage(scaled, type);
            if (!isDead)
                OnPain();
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (type == GTHealth.DamageType.Bullet)
            {
                SpawnRic(hitPoint, Quaternion.LookRotation(normalHit));
                return;
            }
            if (!CanTakeDamageOfType(type))
                return;
            if ((hitPoint - centreOfBounds).sqrMagnitude > (200f * HU) * (200f * HU) * 4f)
                return;
            float scaled = ScaleBlastDamage(damage);
            if (scaled <= 0f)
                return;
            base.TakeDamage(scaled, type, hitPoint, normalHit);
            if (!isDead)
                OnPain();
        }

        public static void ForceAllStridersToNoticeTarget(Transform target)
        {
            foreach (Strider strider in Plugin.SpawnedGNPCs_GNPCType.OfType<Strider>().ToArray())
                strider.ForceNotice(target);
        }
    }
}
