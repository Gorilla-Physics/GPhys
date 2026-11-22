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

using Bhaptics.Tact;
using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Types.Objects.FlyingNPCs;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations.Rigging;
using UnityEngine.Events;
using static GPhys.Types.Objects.ClassicScientist;
using Random = UnityEngine.Random;
using Vector3 = UnityEngine.Vector3;

namespace GPhys.Types.Objects
{
    public class Strider : GNPC
    {
        public class DropShipStriderContainer : DropShip.Container
        {
            public Strider strider;

            public override void Start()
            {
                // The strider manages its own body and colliders, so skip the generic container
                // setup (which captures a Rigidbody and disables crate colliders). The strider
                // plays its own deploy animation once set down, so no pre-drop hover delay either.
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
        public StriderFootIK leftFootIK;
        public StriderFootIK rightFootIK;
        public StriderFootIK hindFootIK;
        public NavMeshAgent agent;

        public const string StriderAnimMoveX = "MoveX";
        public const string StriderAnimMoveZ = "MoveZ";

        public Transform headMinigun;
        public Quaternion miniGunLocalRotationTarget;
        public float miniGunRotationSpeed = 3f; // less is faster.
        public ParticleSystem minigunMuzzleFlash;

        public Transform bigCannon; // aka "bigGun"
        public ParticleSystem bigCannonMuzzleFlash;

        public Animator animator;

        public const float StandingStriderHeight = 14.5f;
        public const float CrouchingStriderHeight = StandingStriderHeight; // the same since the animation handles this, if AI sees this, make sure to pretend this is just the crouch 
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

        // the main goal is just so if theres a player we set it to LookAtTarget, else we just look at the Destination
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
            // these are actually just gonna be moved into hunt
            //MiniGunAttack,
            //BigGunAttack, // only used when the target is near more than 4 npcs
            StompAttack, // this one wont be used
            Dead,
            CarriedByDropship,
            MindControlled
        }
        private State currentState = State.Idle;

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

        // Patrol state variables
        private float lastPatrolDestinationTime;
        private readonly float patrolRange = 120f;
        private Vector3 spawnPosition;

        // Hunt state variables
        private bool isAttacking = false;
        private float lastAttackTime;
        private float attackCooldown = 2f;
        private readonly float huntStopDistance = 35f;
        private readonly float huntStopDistanceSqr = 2.2360679775f;

        public class AnimationFootHitTimes
        {
            public float[] leftFootHitTimes;
            public float[] rightFootHitTimes;
            public float[] hindFootHitTimes;
            public float[] leftFootReleaseTimes;
            public float[] rightFootReleaseTimes;
            public float[] hindFootReleaseTimes;
        }

        public AnimationFootHitTimes currentAnimationFootHitTimes;
        public float currentAnimationPosition; // 0 to the length of the current animation.
        public float lastLeftFootHitTime;
        public float lastRightFootHitTime;
        public float lastHindFootHitTime;
        public float lastLeftFootReleaseTime;
        public float lastRightFootReleaseTime;
        public float lastHindReleaseTime;

        public Dictionary<string, AnimationFootHitTimes> keyValuePairs = new Dictionary<string, AnimationFootHitTimes>()
        {
            { "DefaultMovement", new AnimationFootHitTimes()
                {
                    leftFootHitTimes = new float[] { 3.18f },
                    rightFootHitTimes = new float[] { 2.10f },
                    hindFootHitTimes = new float[] { 1.05f },
                    leftFootReleaseTimes = new float[] { 2.14f },
                    rightFootReleaseTimes = new float[] { 1.06f },
                    hindFootReleaseTimes = new float[] { 0.06f },
                }
            },
        };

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

        public bool isAgressive = false;

        /* public InputFunc SetCannonTarget = new InputFunc(
             typeof(Strider), FIELD_STRING, "SetCannonTarget", InputSetCannonTarget
         );*/

        public VisualDisplacement ChargeDisplacement;

        private List<Vector3> patrolPoints = new List<Vector3>();
        private int currentPatrolIndex = 0;

        private float lastBigGunFireTime = -100f;
        private float bigGunCooldown = 0f;

        protected override void Start()
        {
            maxHealth = !isAgressive ? 450f : 900f;
            isCombine = true;
            isMachineryOrPowerful = true;

            attackCooldown = !isAgressive ? attackCooldown : attackCooldown / 4f;

            this.GetComponent<CapsuleCollider>().enabled = true; // im too lazy to build the bundle lol

            // Initialize cached distances
            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;

            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + Random.Range(0f, individualTargetCheckInterval);

            // Store spawn position for patrol behavior
            spawnPosition = transform.position;

            patrolPoints.Clear();
            Vector3[] directions = { transform.forward, -transform.forward, transform.right, -transform.right };
            float maxDistance = patrolRange;

            foreach (var dir in directions)
            {
                Vector3 farPoint = spawnPosition + dir * maxDistance;
                if (NavMesh.SamplePosition(farPoint, out NavMeshHit hit3, maxDistance, NavMesh.AllAreas))
                {
                    patrolPoints.Add(hit3.position);
                }
                else
                {
                    if (NavMesh.SamplePosition(spawnPosition + dir * (maxDistance * 0.5f), out hit3, maxDistance * 0.5f, NavMesh.AllAreas))
                        patrolPoints.Add(hit3.position);
                    else
                        patrolPoints.Add(spawnPosition);
                }
            }
            currentPatrolIndex = 0;

            leftFootIK = transform.FindBone("LTarget").gameObject.AddComponent<StriderFootIK>();
            rightFootIK = transform.FindBone("RTarget").gameObject.AddComponent<StriderFootIK>();
            hindFootIK = transform.FindBone("HTarget").gameObject.AddComponent<StriderFootIK>();
            Transform rayTargetLeft = transform.FindBone("LRaycastTarget");
            Transform rayTargetRight = transform.FindBone("RRaycastTarget");
            Transform rayTargetHind = transform.FindBone("HRaycastTarget");

            if (leftFootIK == null || rightFootIK == null || hindFootIK == null)
            {
                Debug.LogError("Strider foot IK setup failed! One or more foot targets not found.");
            }
            leftFootIK.Setup(leftFootIK.footConstraint, rayTargetLeft, groundLayer, this, transform.FindBone("Combine_Strider.Foot_Left"));
            rightFootIK.Setup(rightFootIK.footConstraint, rayTargetRight, groundLayer, this, transform.FindBone("Combine_Strider.Foot_Right"));
            hindFootIK.Setup(hindFootIK.footConstraint, rayTargetHind, groundLayer, this, transform.FindBone("Combine_Strider.Foot_Hind"));
            leftFootIK.animatorParameterName = "LF";
            rightFootIK.animatorParameterName = "RF";
            hindFootIK.animatorParameterName = "HF";

            cameraDistance = 25f;
            cameraHeight = 2f;

            fallbackTarget = new GameObject("StriderFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            headMinigun = transform.FindBone("HeadCannon");
            bigCannon = transform.FindBone("BigGun");
            minigunMuzzleFlash = transform.FindBone("vfx_MuzzleFlash_01").GetComponent<ParticleSystem>();
            bigCannonMuzzleFlash = transform.FindBone("cannonparticle").GetComponent<ParticleSystem>();

            agent = GetComponent<NavMeshAgent>();
            // agent.baseOffset = 20f;
            // make sure we're on a navmesh
            Vector3 closestPoint = NavMesh.SamplePosition(transform.position, out NavMeshHit hit, int.MaxValue, NavMesh.AllAreas) ? hit.position : transform.position;
            closestPoint = new Vector3(closestPoint.x, closestPoint.y + agent.baseOffset, closestPoint.z);
            agent.Warp(closestPoint);

            animator = GetComponentInChildren<Animator>();
            striderAudioSource = GetComponent<AudioSource>();
            nearFarSourceManager = striderAudioSource.AddComponent<NearFarSourceManager>();
            nearFarSourceManager.farDistance = 40f;
            nearFarSourceManager.farVolumeDistance = 190f;
            this.RagdollCounterpart = Plugin.Instance.StriderCounterpart;
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = transform.FindBone("Combine_Strider.Body_Bone", obj.transform)?.GetComponent<Rigidbody>();
                baseRB.AddForce(agent.velocity, ForceMode.VelocityChange);

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });
                this.gameObject.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.enabled =
                    false;
                });
                Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
                float moveX = localVelocity.x / agent.speed;
                float moveZ = localVelocity.z / agent.speed;
                obj.GetComponentInChildren<Animator>().SetFloat("MoveX", moveX);
                obj.GetComponentInChildren<Animator>().SetFloat("MoveZ", moveZ);
                // play the clip at the same time as our animator
                obj.GetComponentInChildren<Animator>().Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
                // set the time to our animator
                obj.GetComponentInChildren<Animator>().playbackTime = animator.playbackTime;
                Destroy(obj.GetComponentInChildren<Animator>(), 0.01f);
                this.DelayedAction(0.01f, () =>
                {
                    obj.GetComponentInChildren<Animator>().enabled = false;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());
                Destroy(obj.GetComponent<NavMeshAgent>());
            };

            if (StartCarried)
            {
                agent.enabled = false;
                carriedByDropShip = true;
                animator.Play("Carried");
                ChangeState(State.CarriedByDropship);
            }
            else
            {
                // Start in Patrol state
                ChangeState(State.Patrol);
            }
            base.Start();
        }
        public override void FixedUpdate()
        {
            if (isDead) return;

            base.FixedUpdate();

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

            // we'll just rotatetowards the currentTargetLookAt vector, which is set by LookAt :O
            // only have y so left right stuff ye yes >:3
            if (currentTargetLookAt != Vector3.zero) // only rotate if we have a target to look at
            {
                Vector3 targetDirection = new Vector3(currentTargetLookAt.x, 0f, currentTargetLookAt.z).normalized;
                if (targetDirection != Vector3.zero) // it would never be zero but just incase small optimization
                {
                    Quaternion targetRotation = Quaternion.LookRotation(targetDirection);
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime * 100f);

                    // mwah :3
                    // kissies :3333
                }
            }
        }

        public void InputSetCannonTarget(string targetName)
        {
            Transform target = GameObject.Find(targetName)?.transform;
            if (target != null)
            {
                Vector3 targetPos = target.position;
                ChargeBigGun(targetPos);
            }
            else
            {
                Debug.LogWarning($"Strider {name} could not find target '{targetName}' for big gun attack.");
            }
        }

        public Vector3 crouchStartPos;
        public float lastBoundCheck = 0f;
        public float boundCheckInterval = 0.012f;

        public void Update()
        {
            if (isCharging)
            {
                transform.FindBone("cannonaim").LookAt(targetPos);
            }

            // path corner update
            if (pathCorner != null)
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

            UpdateAnimation();

            if (Time.time - lastBoundCheck >= boundCheckInterval)
            {
                CapsuleCollider collider = GetComponent<CapsuleCollider>();
                collider.center = new Vector3(collider.center.x, isCrouching ? -12.53f : -0.55f, collider.center.z);
                //centreOfBounds = skinnedMeshRenderers[0].bounds.center;
                centreOfBounds = collider.bounds.center; // we want the head, not the body.
                lastBoundCheck = Time.time;
            }

            if (mindControl)
            {
                if (mindControlCamera == null)
                {
                    CreateMindControlCamera();
                }
                HandleMindControlCameraInput();
                HandleMindControlInput();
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

                base.Update();
                return;
            }
            else
            {
                if (mindControlCamera != null)
                {
                    DestroyMindControlCamera();
                }
            }

            if (!canMove && isCrouching)
            {
                agent.velocity = Vector3.zero;
                agent.nextPosition = crouchStartPos;
                transform.position = crouchStartPos;
                agent.Warp(crouchStartPos);
                agent.SetDestination(crouchStartPos);
            }

            if (!canMove && agent.destination != transform.position)
            {
                agent.SetDestination(transform.position);
            }
            else if (canMove && agent.destination != savedNavAgentTarget)
            {
                agent.SetDestination(savedNavAgentTarget);
            }

            if (didForceNotice && forcedNoticeTarget != null && currentState != State.Hunt)
            {
                ChangeState(State.Hunt);
            }

            if (currentState != State.Idle)
            {
                if (agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathComplete)
                {
                    if (currentTarget != null) // lazy way
                    {
                        LookAt(currentTarget.position, 1);
                    }
                    else
                    {
                        switch (followPathType)
                        {
                            case FollowPathType.Default:
                                // look at the next path corner if we have a path, otherwise look at the destination
                                if (agent.hasPath && agent.path.corners.Length > 1)
                                {
                                    LookAt(agent.path.corners[1], 1);
                                }
                                else
                                {
                                    LookAt(agent.destination, 1);
                                }
                                break;
                            case FollowPathType.LookAtDestination:
                                LookAt(agent.destination, 1);
                                break;
                            case FollowPathType.LookAtTarget:
                                LookAt(currentTarget.position, 1);
                                break;
                            case FollowPathType.HandledElsewhere:
                                break;
                            case FollowPathType.UseBaseAgentRotation:
                                break;
                        }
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
            // look forward to the camera relative to the strider
            LookAt(mindControlCamera.transform.position + mindControlCamera.transform.forward * 100f, 2, 0f);

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 2f, 15f, 50f);
            }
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

            // Handle crouch toggle
            bool isCtrlPressed = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            if (isCtrlPressed && !mindControlCrouchDebounce)
            {
                mindControlCrouchDebounce = true;
                mindControlCrouchToggle = !mindControlCrouchToggle;

                if (mindControlCrouchToggle && !isCrouching)
                {
                    Crouch();
                }
                else if (!mindControlCrouchToggle && isCrouching)
                {
                    Stand();
                }
            }
            else if (!isCtrlPressed)
            {
                mindControlCrouchDebounce = false;
            }

            // Handle run toggle
            bool isShiftPressed = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            if (isShiftPressed && !mindControlRunDebounce)
            {
                mindControlRunDebounce = true;
                mindControlRunToggle = !mindControlRunToggle;

                if (mindControlRunToggle && !isRunning && !isCrouching)
                {
                    Run();
                }
                else if (!mindControlRunToggle && isRunning && !isCrouching)
                {
                    Walk();
                }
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

                // Handle minigun attack
                if (mindControlMinigunAttacking && !mindControlMinigunDebounce)
                {
                    mindControlMinigunDebounce = true;
                    Vector3 targetPos = GetMindControlTargetPosition();
                    StartMindControlMinigunAttack(targetPos);
                }
                else if (!mindControlMinigunAttacking)
                {
                    mindControlMinigunDebounce = false;
                }

                // Handle big gun attack
                if (mindControlBigGunAttacking && !mindControlBigGunDebounce)
                {
                    mindControlBigGunDebounce = true;
                    Vector3 targetPos = GetMindControlTargetPosition();
                    ChargeBigGun(targetPos);
                }
                else if (!mindControlBigGunAttacking)
                {
                    mindControlBigGunDebounce = false;
                }
            }
        }
        private void StartMindControlMinigunAttack(Vector3 targetPos)
        {
            StartCoroutine(MindControlMinigunShoot(12, targetPos)); // Shorter burst for mind control
        }

        private IEnumerator MindControlMinigunShoot(int rounds, Vector3 targetPos)
        {
            while (rounds > 0 && mindControlMinigunAttacking)
            {
                MinigunAttack(targetPos);
                rounds--;
                yield return new WaitForSeconds(!isAgressive ? 0.15f : 0.01f);
            }
        }

        public override bool DeflectProjectiles() => true;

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

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x);

                if (worldMovement.magnitude > 0.1f)
                {
                    Vector3 destination = transform.position + worldMovement * 5f;

                    // lets just move in that direction, navmeshagents stick to the navmesh anyway.
                    agent.SetDestination(destination);
                    agent.velocity = worldMovement.normalized * mindControlSpeed;
                }
            }
            else
            {
                // Stop movement when no input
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
            {
                return hit.point;
            }

            return rayOrigin + rayDirection * 500f;
        }

        public void UpdateAnimation()
        {
            // update animation based off of agent velocity, max speed velocity is value 1 for the animator parameters
            Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
            float moveX = localVelocity.x / agent.speed;
            float moveZ = localVelocity.z / agent.speed;
            animator.SetFloat(StriderAnimMoveX, moveX, 0.1f, Time.deltaTime);
            animator.SetFloat(StriderAnimMoveZ, moveZ, 0.1f, Time.deltaTime);

            // rotate minigun towards miniGunLocalRotationTarget (default is 0, 0, 0)
            // headMinigun.localRotation = Quaternion.Slerp(headMinigun.localRotation, miniGunLocalRotationTarget, Time.deltaTime * miniGunRotationSpeed);
            // use movetowards instead
            headMinigun.localRotation = Quaternion.RotateTowards(headMinigun.localRotation, miniGunLocalRotationTarget, Time.deltaTime * miniGunRotationSpeed * 100f);

            // big cannon doesnt rotate
        }

        public void Crouch()
        {
            // set the agent's base offset to the crouching height
            agent.baseOffset = CrouchingStriderHeight;
            animator.CrossFade("Crouch", 0.2f);
            canMove = false;
            crouchStartPos = transform.position;
            isCrouching = true;
            agent.speed = CrouchingSpeed;
            agent.acceleration = 100f; // make sure we can move fast enough to not get stuck in the crouch animation
            agent.enabled = false;
            this.DelayedAction(6.11f, () => { canMove = true; agent.enabled = true; });
        }

        public void Stand()
        {
            // set the agent's base offset to the standing height
            agent.baseOffset = StandingStriderHeight;
            animator.CrossFade("Stand", 0.2f);
            canMove = false;
            isCrouching = false;
            agent.acceleration = 8f;
            agent.speed = DefaultSpeed;
            agent.enabled = false;
            this.DelayedAction(5.46f, () => { canMove = true; agent.enabled = true; });
        }

        public void Run()
        {
            if (isCrouching)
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
            isRunning = false;
            animator.CrossFade("DefaultMovement", 0.2f);
        }

        public void DamageAnimation()
        {
            animator.Play("OuchSoft", 1);
            hindFootIK.stopConstraintMovement = true;
            leftFootIK.stopConstraintMovement = true;
            rightFootIK.stopConstraintMovement = true;
            hindFootIK.freezeFoot = true;
            hindFootIK.posFroe = hindFootIK.transform.position;
            leftFootIK.freezeFoot = true;
            leftFootIK.posFroe = leftFootIK.transform.position;
            rightFootIK.freezeFoot = true;
            rightFootIK.posFroe = rightFootIK.transform.position;
            transform.FindBone("Rig 1").GetComponent<Rig>().weight = 0;
            this.DelayedAction(1.12f, () =>
            {
                hindFootIK.stopConstraintMovement = false;
                leftFootIK.stopConstraintMovement = false;
                rightFootIK.stopConstraintMovement = false;
                hindFootIK.freezeFoot = false;
                leftFootIK.freezeFoot = false;
                rightFootIK.freezeFoot = false;
                transform.FindBone("Rig 1").GetComponent<Rig>().weight = 1;
            });
        }

        public Vector3 currentTargetLookAt;

        public void LookAt(Vector3 position, int type, float turnSpeed = 0f)
        {
            agent.updateRotation = false;
            agent.updateUpAxis = false;

            float finalTurn = turnSpeed > 0f ? turnSpeed : this.turnSpeed;
            Quaternion targetRotation = Quaternion.LookRotation(position - transform.position);
            Vector3 direction = (position - transform.position).normalized;
            switch (type)
            {
                case 0: // minigun
                    miniGunLocalRotationTarget = Quaternion.Inverse(headMinigun.parent.rotation) * Quaternion.LookRotation(position - headMinigun.position);
                    break;
                case 1: // body
                    currentTargetLookAt = position - transform.position;
                    break;
                case 2: // body, then minigun
                    currentTargetLookAt = position - transform.position;
                    break;
            }
        }

        public void MinigunAttack(Vector3 targetPos)
        {
            LookAt(targetPos, 0);
            minigunMuzzleFlash.Play();
            PlayClips(striderMinigun);
            ShootLibrary.Instance.FireShot(BulletType.AR2, minigunMuzzleFlash.transform.position, targetPos, this.transform);
        }

        public bool isCharging = false;
        public Vector3 targetPos = Vector3.zero;

        public void ChargeBigGun(Vector3 targetPos)
        {
            isCharging = true;
            PlayClip(gunship_belly_chargeUp);
            StartCoroutine(ChargeBigGunDistortIncrease(gunship_belly_chargeUp.length, 1f, 0f));
            bigCannonMuzzleFlash.Play();
            ChargeDisplacement = transform.FindBone("FlashDistort").AddComponent<VisualDisplacement>();
            ChargeDisplacement.overrideNormalStrength = true;
            this.targetPos = targetPos;
            this.DelayedAction(gunship_belly_chargeUp.length, () => FireBigGun(targetPos));
        }

        public void FireBigGun(Vector3 targetPos)
        {
            transform.FindBone("cannonaim").LookAt(targetPos);
            PlayClip(gunship_belly_attack);
            Vector3 direction = (targetPos - bigCannonMuzzleFlash.transform.position).normalized;
            if (Physics.Raycast(bigCannonMuzzleFlash.transform.position, direction, out RaycastHit hit, int.MaxValue, groundLayer))
            {
                OnBellyCannonHit(hit);
            }
            isCharging = false;
            this.DelayedAction(5f, () =>
            {
                if (targetCannonShoot != null)
                {
                    targetCannonShoot = null;
                    currentState = State.Idle;
                    NPCShouldCrouch = false;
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
                    if (elapsed >= duration * 0.5f)
                    {
                        ChargeDisplacement.normalStrength = Mathf.Lerp(ChargeDisplacement.normalStrength, targetWhenFinishedShot, Time.deltaTime * 5f);
                    }
                    else
                    {
                        ChargeDisplacement.normalStrength = Mathf.Lerp(ChargeDisplacement.normalStrength, targetWhenShooting, Time.deltaTime * 5f);
                    }
                }
                yield return null;
            }
            Destroy(ChargeDisplacement);
        }

        public void OnBellyCannonHit(RaycastHit hit)
        {
            ExplosionLibrary.Instance.Explode("GunshipBelly_Explode", hit.point);
            if (targetCannonShoot != null)
            {
                if (onCannonShoot != null)
                {
                    onCannonShoot.Invoke();
                }
            }
        }

        Vector3 CalculateStompHitPosition(GNPC pEnemy)
        {
            Vector3 skewerPosition, footPosition;
            skewerPosition = transform.FindBone("Combine_Strider.Leg_Left_Bone1").position + new Vector3(4.572f, 0.09525f, -0.09525f);
            footPosition = transform.FindBone("Combine_Strider.Foot_Left").position;
            Vector3 vecStabPos = (pEnemy.WorldSpaceCenter() + pEnemy.EyePosition()) * 0.5f;

            return vecStabPos - skewerPosition + footPosition;
        }
        Vector3 CalculateStompHitPosition()
        {
            Vector3 skewerPosition, footPosition;
            skewerPosition = transform.FindBone("Combine_Strider.Leg_Left_Bone1").position + new Vector3(4.572f, 0.09525f, -0.09525f);
            footPosition = transform.FindBone("Combine_Strider.Foot_Left").position;
            Vector3 vecStabPos = GlobalGorillaTransform.position * 0.5f;

            return vecStabPos - skewerPosition + footPosition;
        }

        public void StompAttack(Transform target)
        {
            if (isCrouching)
                return;

            LookAt(target.position, 2);
            animator.CrossFade("strider_melee", 0.2f);
            canMove = false;
            isCrouching = false;
            GNPC pEnemy = target.GetComponent<GNPC>();
            leftFootIK.stopConstraintMovement = true;
            this.DelayedAction(1.15f, () =>
            {
                leftFootIK.overrideFoot = true;
                leftFootIK.overrideFootPosition = target.position;
                StompHit(target.position);
            });
            this.DelayedAction(3.10f, () => { canMove = true; leftFootIK.overrideFoot = false; leftFootIK.SetFootOffset(Vector3.zero); leftFootIK.stopConstraintMovement = false; });
        }

        public void ThrowAway()
        {
            if (isCrouching)
                return;
            animator.SetTrigger("Flick");
        }

        /*void CNPC_Strider::StompHit( int followerBoneIndex )
{
	CStudioHdr *pStudioHdr = GetModelPtr();
	physfollower_t *bone = m_BoneFollowerManager.GetBoneFollower( followerBoneIndex );
	if ( !bone )
		return;

	const char *pBoneNames[] = {"left skewer", "right skewer" };
	int nameIndex = followerBoneIndex == STRIDER_LEFT_LEG_FOLLOWER_INDEX ? 0 : 1;
	Vector localHit = GetAttachmentPositionInSpaceOfBone( pStudioHdr, pBoneNames[nameIndex], bone->boneIndex );
	IPhysicsObject *pLegPhys = bone->hFollower->VPhysicsGetObject();

	// now transform into the worldspace of the current position of the leg's physics
	matrix3x4_t legToWorld;
	pLegPhys->GetPositionMatrix( &legToWorld );
	Vector hitPosition;
	VectorTransform( localHit, legToWorld, hitPosition );

	//NDebugOverlay::Box( hitPosition, Vector(-16,-16,-16), Vector(16,16,16), 0, 255, 0, 255, 1.0 );
	CBaseEntity *pEnemy = GetEnemy();
	CAI_BaseNPC *pNPC = pEnemy ? pEnemy->MyNPCPointer() : NULL;
	bool bIsValidTarget = pNPC && pNPC->GetModelPtr();
	if ( HasSpawnFlags( SF_CAN_STOMP_PLAYER ) )
	{
		bIsValidTarget = bIsValidTarget || ( pEnemy && pEnemy->IsPlayer() );
	}

	if ( !bIsValidTarget )
		return;

	Vector delta;
	VectorSubtract( pEnemy->GetAbsOrigin(), hitPosition, delta );
	if ( delta.LengthSqr() > (STRIDER_STOMP_RANGE * STRIDER_STOMP_RANGE) )
		return;

	// DVS E3 HACK: Assume we stab our victim midway between their eyes and their center.
	Vector vecStabPos = ( pEnemy->WorldSpaceCenter() + pEnemy->EyePosition() ) * 0.5f;
	hitPosition = pEnemy->GetAbsOrigin();

	Vector footPosition;
	GetAttachment( "left foot", footPosition );

	CPASAttenuationFilter filter( this, "NPC_Strider.Skewer" );
	EmitSound( filter, 0, "NPC_Strider.Skewer", &hitPosition );

	CTakeDamageInfo damageInfo( this, this, 500, DMG_CRUSH );
	Vector forward;
	pEnemy->GetVectors( &forward, NULL, NULL );
	damageInfo.SetDamagePosition( hitPosition );
	damageInfo.SetDamageForce( -50 * 300 * forward );
	pEnemy->TakeDamage( damageInfo );

	if ( !pNPC || pNPC->IsAlive() )
		return;

	Vector vecBloodDelta = footPosition - vecStabPos;
	vecBloodDelta.z = 0; // effect looks better 
	VectorNormalize( vecBloodDelta );
	UTIL_BloodSpray( vecStabPos + vecBloodDelta * 4, vecBloodDelta, BLOOD_COLOR_RED, 8, FX_BLOODSPRAY_ALL );
	UTIL_BloodSpray( vecStabPos + vecBloodDelta * 4, vecBloodDelta, BLOOD_COLOR_RED, 11, FX_BLOODSPRAY_DROPS );
	CBaseEntity *pRagdoll = CreateServerRagdollAttached( pNPC, vec3_origin, -1, COLLISION_GROUP_DEBRIS, pLegPhys, this, bone->boneIndex, vecStabPos, -1, localHit );
	if ( pRagdoll )
	{
		// the strider might drag this through the world
		pRagdoll->AddSolidFlags( FSOLID_NOT_SOLID );

		m_hRagdoll = pRagdoll;
		m_ragdollTime = gpGlobals->curtime + 10;
		UTIL_Remove( pNPC );
	}
}*/
        public void StompHit(Vector3 hitPosition)
        {
            PlayClips(striderSkewerSound);

            float stompRange = 0.5f;
            bool didHit = false;

            if (GlobalGorillaTransform != null && GTHealth.Instance.currentHealth > 0)
            {
                float dist = Vector3.Distance(GlobalGorillaTransform.position, hitPosition);
                if (dist <= stompRange)
                {
                    // damage player
                    GTHealth.Instance.Damage(500f, GTHealth.DamageType.Crush, "Strider");
                    didHit = true;
                }
            }

            foreach (GNPC npc in Plugin.SpawnedGNPCs_GNPCType)
            {
                if (npc == this || npc.IsDead)
                    continue;

                float dist = Vector3.Distance(npc.transform.position, hitPosition);
                if (dist <= stompRange)
                {
                    // Calculate blood spray direction
                    Vector3 vecStabPos = (npc.WorldSpaceCenter() + npc.EyePosition()) * 0.5f;
                    Vector3 footPosition = leftFootIK.footTarget.position;
                    Vector3 vecBloodDelta = footPosition - vecStabPos;
                    vecBloodDelta.y = 0;
                    vecBloodDelta.Normalize();

                    // BloodSystem.SplashBlood(vecStabPos + vecBloodDelta * 4, 2f);
                    skeweredNPCRagdoll = npc.SkewerNPC(leftFootIK.footTarget);

                    didHit = true;
                }
            }

            if (!didHit)
            {
                PlayClips(striderFootstepSound);
            }
        }

        [ExtremelyDeprecated]
        public void HandleStompFoot()
        {
            // first, check if the GlobalGorillaTransform is near the left foot by 0.22 units
            if (GlobalGorillaTransform.position.isCloseTo(leftFootIK.footTarget.position, 0.22f))
            {
                GTHealth.Instance.Damage(400f, GTHealth.DamageType.Slash, "Strider");
            }

            // then, check for any npcs, if any, are near the left foot by 0.22 units, damage them as well
            GNPC[] gnpcs = Plugin.SpawnedGNPCs_GNPCType.ToArray();
            for (int i = 0; i < gnpcs.Length; i++)
            {
                if (gnpcs[i] != this && gnpcs[i].transform.position.isCloseTo(leftFootIK.footTarget.position, 0.22f) && !gnpcs[i].IsDead)
                {
                    gnpcs[i].SkewerNPC(leftFootIK.footTarget);
                }
            }
        }

        public void StartMiniGunAttack(int rounds)
        {
            StartCoroutine(MiniGunShoot(rounds));
        }

        public float CalculateLengthOfAttack(int rounds)
        {
            return rounds * (!isAgressive ? 0.25f : 0.05f); // since we wait 0.25 seconds between each shot, the length of the attack is just rounds * 0.25
        }

        public IEnumerator MiniGunShoot(int rounds)
        {
            if (rounds > maxRounds)
            {
                rounds = maxRounds;
            }
            float accuracy = 0f;
            int totalRounds = rounds;
            Vector3 randomOffset = new Vector3(Random.Range(-5f, 5f), Random.Range(-5f, 5), Random.Range(-5f, 5f));
            try
            {
                while (rounds > 0)
                {
                    Vector3 targetPos = lastKnownTargetPosition;
                    if (!CanSeeDotProduct(targetPos, 0.5f))
                    {
                        float timer = 0f;
                        while (!CanSeeDotProduct(targetPos, 0.5f))
                        {
                            timer += Time.deltaTime;
                            if (timer >= 5f)
                            {
                                yield break;
                            }
                            yield return null;
                        }
                    }

                    accuracy = (rounds <= 3) ? 1f : 1f - ((float)(rounds - 3) / (totalRounds - 3));
                    Vector3 inaccurateTargetPos = Vector3.Lerp(targetPos + randomOffset, targetPos, accuracy);
                    MinigunAttack(inaccurateTargetPos);
                    rounds--;
                    yield return new WaitForSeconds(!isAgressive ? 0.25f : 0.15f);
                }
            }
            finally
            {
                isAttacking = false;
            }
        }


        public bool CanSeeDotProduct(Vector3 targetPos, float requiredDot)
        {
            Vector3 directionToTarget = (targetPos - headMinigun.position).normalized;
            float dot = Vector3.Dot(headMinigun.forward, directionToTarget);
            return dot >= requiredDot;
        }

        public void PlayClips(AudioClip[] clips)
        {
            if (clips.Length == 0)
                return;
            AudioClip clipToPlay = clips[Random.Range(0, clips.Length)];
            striderAudioSource.PlayOneShot(clipToPlay);
        }
        public void PlayClip(AudioClip clip)
        {
            if (clip == null)
                return;
            striderAudioSource.PlayOneShot(clip);
        }

        public FollowPathType guiPathType;
        private Rect guiWindowRect = new Rect(20, 20, 600, 220);

        public void OnGUI()
        {
            // guiWindowRect = GUI.Window(123456, guiWindowRect, DrawStriderWindow, "Strider Debug Controls");
            //if (GUILayout.Button("Stomp Attack")) StompAttack(currentTarget);
        }

        private void DrawStriderWindow(int windowID)
        {
            GUILayout.BeginVertical();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Crouch")) Crouch();
            if (GUILayout.Button("Stand")) Stand();
            if (GUILayout.Button("Run")) Run();
            if (GUILayout.Button("Walk")) Walk();
            if (GUILayout.Button("Damage Animation")) DamageAnimation();
            if (GUILayout.Button("Stomp Attack")) StompAttack(GlobalGorillaTransform);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Minigun Attack"))
            {
                MinigunAttack(GlobalGorillaTransform.position);
                LookAt(GlobalGorillaTransform.position, 2);
            }
            if (GUILayout.Button("Charge Big Gun"))
            {
                ChargeBigGun(GlobalGorillaTransform.position);
                LookAt(GlobalGorillaTransform.position, 2);
            }
            if (GUILayout.Button("Start MiniGun Attack"))
            {
                StartMiniGunAttack(12);
                LookAt(GlobalGorillaTransform.position, 2);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Set FollowPathType: Default")) guiPathType = FollowPathType.Default;
            if (GUILayout.Button("Set FollowPathType: HandledElsewhere")) guiPathType = FollowPathType.HandledElsewhere;
            if (GUILayout.Button("Set FollowPathType: LookAtDestination")) guiPathType = FollowPathType.LookAtDestination;
            if (GUILayout.Button("Set FollowPathType: LookAtTarget")) guiPathType = FollowPathType.LookAtTarget;
            GUILayout.Label("Current: " + guiPathType);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Go To Random Destination (Default)"))
            {
                Vector3 randomDestination = transform.position + new Vector3(Random.Range(-30f, 30f), 0f, Random.Range(-30f, 30f));
                Vector3 closestPoint = NavMesh.SamplePosition(randomDestination, out NavMeshHit hit, 30f, NavMesh.AllAreas) ? hit.position : transform.position;
                GoToDestination(closestPoint, true, false, false, guiPathType);
            }
            if (GUILayout.Button("Go To Random Destination (Run)"))
            {
                Vector3 randomDestination = transform.position + new Vector3(Random.Range(-30f, 30f), 0f, Random.Range(-30f, 30f));
                Vector3 closestPoint = NavMesh.SamplePosition(randomDestination, out NavMeshHit hit, 30f, NavMesh.AllAreas) ? hit.position : transform.position;
                GoToDestination(closestPoint, true, true, false, guiPathType);
            }
            if (GUILayout.Button("Go To Random Destination (Crouch)"))
            {
                Vector3 randomDestination = transform.position + new Vector3(Random.Range(-30f, 30f), 0f, Random.Range(-30f, 30f));
                Vector3 closestPoint = NavMesh.SamplePosition(randomDestination, out NavMeshHit hit, 30f, NavMesh.AllAreas) ? hit.position : transform.position;
                GoToDestination(closestPoint, true, false, true, guiPathType);
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Go To Monke (Default)"))
                GoToDestination(GlobalGorillaTransform.position, true, false, false, guiPathType);
            if (GUILayout.Button("Go To Monke (Run)"))
                GoToDestination(GlobalGorillaTransform.position, true, true, false, guiPathType);
            if (GUILayout.Button("Go To Monke (Crouch)"))
                GoToDestination(GlobalGorillaTransform.position, true, false, true, guiPathType);
            GUILayout.EndHorizontal();

            GUILayout.EndVertical();
            GUI.DragWindow(new Rect(0, 0, 10000, 20));
        }

        public void GoToDestination(Vector3 destination, bool estimate = false, bool run = false, bool crouch = false, FollowPathType type = FollowPathType.Default)
        {
            if (agent == null)
            {
                Debug.LogError("NavMeshAgent is null!");
                return;
            }

            Vector3 final = pathCorner != null ? pathCorner.transform.position : destination;
            if (estimate)
            {
                if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 30f, NavMesh.AllAreas))
                {
                    final = hit.position;
                }
                else
                {
                    Debug.LogWarning($"Could not find valid NavMesh position near {destination}");
                    return;
                }
            }

            bool needsStateChange = false;

            if (crouch && !isCrouching)
            {
                Crouch();
                needsStateChange = true;
            }
            else if (!crouch && isCrouching)
            {
                Stand();
                needsStateChange = true;
            }

            if (!isCrouching)
            {
                if (run && !isRunning)
                {
                    Run();
                    needsStateChange = true;
                }
                else if (!run && isRunning)
                {
                    Walk();
                    needsStateChange = true;
                }
                else if (!isRunning && !run)
                {
                    Walk();
                    needsStateChange = true;
                }
            }

            savedNavAgentTarget = final;
            followPathType = type;

            if (canMove)
            {
                agent.SetDestination(final);
            }
        }

        public float lastLookAtChangeTime;

        private void ChangeState(State newState)
        {
            if (currentState == newState) return;

            State previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            // Handle state exit logic
            switch (previousState)
            {
                case State.Hunt:
                    isAttacking = false;
                    break;
            }

            // Handle state enter logic
            switch (newState)
            {
                case State.Idle:
                    savedNavAgentTarget = transform.position;
                    followPathType = FollowPathType.Default;
                    break;
                case State.Patrol:
                    followPathType = FollowPathType.Default;
                    if (!NPCShouldCrouch)
                    {
                        Walk();
                    }
                    else if (!isCrouching)
                    {
                        Crouch();
                    }
                    break;
                case State.Hunt:
                    followPathType = FollowPathType.LookAtTarget;
                    if (!NPCShouldCrouch)
                    {
                        Run();
                    }
                    else if (!isCrouching)
                    {
                        Crouch();
                    }
                    isAttacking = false;
                    lastAttackTime = Time.time;
                    break;
                case State.ChasingTargetToCannon:
                    // force crouch
                    NPCShouldCrouch = true;
                    if (!isCrouching)
                    {
                        Crouch();
                    }
                    break;
            }
        }

        private Vector3 lastPatrolDirection = Vector3.zero;

        private Vector3 GetRandomPatrolPoint()
        {
            /* Vector3 randomDirection = lastPatrolDirection * 0.7f + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized * 0.3f;
             randomDirection.Normalize();
             lastPatrolDirection = randomDirection;

             Vector3 randomPoint = spawnPosition + randomDirection * Random.Range(10f, patrolRange);*/

            PathFinder.PathNode randomNode = PathFinder.GetRandomGroundNode();
            Vector3 randomPoint = randomNode.Position;

            if (NavMesh.SamplePosition(randomPoint, out NavMeshHit hit, patrolRange, NavMesh.AllAreas))
                return hit.position;

            return transform.position;
        }

        private void HandlePatrol()
        {
            if (!agent.hasPath ||
                agent.remainingDistance < 2f)
            {
                Vector3 newDestination = GetRandomPatrolPoint();
                if (currentTarget == null)
                {
                    GoToDestination(newDestination, true, false, false, FollowPathType.UseBaseAgentRotation);
                }
                else
                {
                    GoToDestination(newDestination, true, !NPCShouldCrouch, NPCShouldCrouch, FollowPathType.LookAtTarget);
                }
                lastPatrolDestinationTime = Time.time;
            }
            else
            {
                if (currentTarget != null && followPathType == FollowPathType.UseBaseAgentRotation)
                {
                    GoToDestination(agent.destination, true, !NPCShouldCrouch, NPCShouldCrouch, FollowPathType.LookAtTarget);
                }
                else if (currentTarget == null && followPathType == FollowPathType.LookAtTarget)
                {
                    GoToDestination(agent.destination, true, false, NPCShouldCrouch, FollowPathType.UseBaseAgentRotation);
                }
            }

            if (currentTarget == null)
            {
                LookAt(agent.destination, 1);
            }

            // Look in random direction with minigun occasionally
            if (Time.time - lastLookAtChangeTime > 1.5f)
            {
                Vector3 randomDirection = headMinigun.forward + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.3f, 0.3f), Random.Range(-0.3f, 0.3f));
                LookAt(headMinigun.position + randomDirection, 0);
                lastLookAtChangeTime = Time.time;
            }
        }

        public float lastCrouchCheckTime = 0f;
        public float lastSawTargetTime = 0f;

        private bool IsTargetValid(Transform target)
        {
            if (target == null) return false;
            if (target.transform.root == GTPlayer.Instance.transform.root) return true;
            if (target == GlobalGorillaTransform) return true;
            var npc = target.GetComponent<GNPC>();
            if (npc == null) return false;
            if (npc != null && npc.IsDead) return false;
            return true;
        }

        public float lastCanSeeCheckForNoticedTarget = 0f;

        public bool isWalkingToRandomPointDuringHunt = false;
        public Vector3 randomPoint;

        private void HandleHunt()
        {
            if (didForceNotice)
            {
                if (forcedNoticeTarget != null)
                {
                    bool canSee = false;
                    if (Time.time - lastCanSeeCheckForNoticedTarget > 0.2f)
                    {
                        canSee = CanSee(forcedNoticeTarget) != SeeResult.DidNotSee;
                        lastCanSeeCheckForNoticedTarget = Time.time;
                    }
                    if (canSee)
                    {
                        currentTarget = forcedNoticeTarget;
                        didForceNotice = false;
                        forcedNoticeTarget = null;
                        agent.SetDestination(transform.position);
                        savedNavAgentTarget = transform.position;
                        ChangeState(State.Hunt);
                    }
                    else
                    {
                        GoToDestination(forcedNoticeTarget.position, true, false, false, FollowPathType.LookAtTarget);
                        return;
                    }
                }
            }

            if (!IsTargetValid(currentTarget) || CanSee(currentTarget) == SeeResult.DidNotSee)
            {
                currentTarget = null;
                ChangeState(State.Patrol);
                return;
            }

            // if our currentTarget's dot product to us (vector3.down) is where its below us somewhat (huge product) and the distance is less than 10.35407, we stomp attack them, since that means they are close enough and below us, which is where the stomp attack would hit
            Vector3 toTarget = (currentTarget.position - (transform.position + new Vector3(0, -11.475f, 0))).normalized;
            float verticalDot = Vector3.Dot(toTarget, Vector3.down);
            float stompRange = 42.88088f;
            Bounds meshBounds = GetComponentInChildren<SkinnedMeshRenderer>().bounds;
            if (verticalDot > -0.7f && currentTarget != GlobalGorillaTransform && (currentTarget.position - transform.position).sqrMagnitude < stompRange * stompRange && meshBounds.Contains(currentTarget.position))
            {
                StompAttack(currentTarget);
                return;
            }

            float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);

            LookAt(currentTarget.position, 1);
            followPathType = FollowPathType.LookAtTarget;

            HandlePatrol();
            /*if (distanceToTarget > huntStopDistance)
            {
                GoToDestination(currentTarget.position, true, !NPCShouldCrouch, NPCShouldCrouch, FollowPathType.LookAtTarget);
            }
            else
            {
                if (!isWalkingToRandomPointDuringHunt)
                {
                    agent.SetDestination(transform.position);
                    savedNavAgentTarget = transform.position;
                    if(RandomInt(0, 100) == RandomInt(0, 100))
                    {
                        isWalkingToRandomPointDuringHunt = true;
                        randomPoint = PathFinder.GetRandomGroundNode().Position;
                    }
                }
                else
                {
                    if (Vector3.Distance(transform.position, randomPoint) < 2f)
                    {
                        isWalkingToRandomPointDuringHunt = false;
                    }
                    else
                    {
                        GoToDestination(randomPoint, true, !NPCShouldCrouch, NPCShouldCrouch, FollowPathType.LookAtTarget);
                    }
                }
            }*/

            // TODO: Merge vars
            bool doesParamWannaCrouch = false;
            bool doesParamNotWannaCrouch = false;

            if (pathCorner != null)
            {
                // dont crouch if the pathcorner doesnt want us to
                if (!pathCorner.GetParam("NoCrouch"))
                {
                    // crouch if the pathcorner wants us to
                    if (pathCorner.GetParam("ForceCrouch"))
                    {
                        if (!isCrouching)
                        {
                            NPCShouldCrouch = true;
                            doesParamWannaCrouch = true;
                        }
                    }
                }
                else
                {
                    doesParamNotWannaCrouch = true;
                }
            }

            if (!doesParamWannaCrouch && !doesParamNotWannaCrouch)
            {
                // should we crouch?
                // check every 5 seconds
                if (Time.time - lastCrouchCheckTime > 5f)
                {
                    lastCrouchCheckTime = Time.time;
                    SeeResult result = CanSee(currentTarget);
                    if (result == SeeResult.SawAtCrouchPrediction)
                    {
                        if (!isCrouching)
                        {
                            NPCShouldCrouch = true;
                        }
                    }
                    else
                    {
                        if (isCrouching)
                        {
                            bool canStand = true;
                            // do a raycast up from the centre, if we hit anything that isnt above 5 units, we're probably under something and should stay crouched, otherwise we can safely stand
                            if (Physics.Raycast(centreOfBounds, Vector3.up, out RaycastHit hit, 5f, groundLayer))
                            {
                                if (hit.point.y - centreOfBounds.y < 5f)
                                {
                                    canStand = false;
                                }
                            }
                            if (canStand)
                            {
                                Stand();
                                NPCShouldCrouch = false;
                                isCrouching = false;
                            }
                        }
                    }
                }
            }

            if (distanceToTarget >= 20f)
            {
                if (Time.time - lastBigGunFireTime > bigGunCooldown && lastBigGunFireTime > 0f)
                {
                    if (CanSee(currentTarget) == SeeResult.SawNormally)
                    {
                        ChargeBigGun(currentTarget.position);
                        lastBigGunFireTime = Time.time;
                        bigGunCooldown = RandomFloat(10, 45);
                        lastSawTargetTime = Time.time;
                        return;
                    }
                }
                else if (lastBigGunFireTime < 0f)
                {
                    lastBigGunFireTime = Time.time;
                    bigGunCooldown = RandomFloat(10, 45);
                }
            }

            if (!isAttacking && Time.time - lastAttackTime > attackCooldown)
            {
                isAttacking = true;
                lastAttackTime = Time.time;

                StartMiniGunAttack(!isAgressive ? 12 : 48);

                float attackDuration = CalculateLengthOfAttack(!isAgressive ? 12 : 48);
                this.DelayedAction(attackDuration, () =>
                {
                    lastAttackTime = Time.time;
                });
            }
        }

        public StriderBuster attachedBuster;

        public override void Gib()
        {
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
                {
                    Physics.IgnoreCollision(cols[i], attachedBuster.GetComponentInChildren<Collider>());
                }
            }
            transform.FindBone("Strider_Reference").gameObject.SetActive(false);
            transform.FindBone("gibbies").SetParent(null);
            GetComponent<Collider>().enabled = false;
            isDead = true;
            currentState = State.Dead;
            currentHealth = 0;

            Destroy(GetComponent<CapsuleCollider>());
            Destroy(GetComponent<NavMeshAgent>());
            Destroy(this.gameObject, 0.001f);
        }

        public bool carriedByDropShip = false;
        private void DroppedByShip()
        {
            // We've been un-parented and set on the ground, so stop the carried-offset clamp
            // right away; otherwise FixedUpdate would teleport us back to the hang offset.
            carriedByDropShip = false;
            if (agent != null)
                agent.enabled = false;

            animator.Play("Deploy");
            transform.position = new Vector3(transform.position.x, transform.position.y + 1f, transform.position.z);
            this.DelayedAction(6.05f, () =>
            {
                if (agent != null)
                    agent.enabled = true;
                ChangeState(State.Patrol);
                animator.CrossFade("DefaultMovement", 0.2f);
                ourDropship = null;
            });
        }

        public Transform targetCannonShoot;
        public Action onCannonShoot; // we can script gibs for buildings

        public void SetCannonShootTarget(Transform target, Action onShootEvent = null)
        {
            Debug.Log("Strider is now targeting cannon at " + target.position);
            targetCannonShoot = target;
            currentTarget = target;
            onCannonShoot = onShootEvent;
            ChangeState(State.ChasingTargetToCannon);
        }

        public enum SeeResult
        {
            SawNormally,
            SawAtCrouchPrediction,
            DidNotSee
        }
        public SeeResult CanSee(Transform target)
        {
            Vector3 origin = transform.position;
            float dist = Vector3.Distance(origin, target.position);
            Vector3 direction = (target.position - origin).normalized;
            SeeResult finalResult;

            if (!Physics.Raycast(origin, direction, out RaycastHit hit, dist, groundLayer))
                return SeeResult.SawNormally;

            if (hit.transform.root == target.root)
                return SeeResult.SawNormally;

            // if (hit.transform.gameObject.layer != groundLayer)
            //finalResult = SeeResult.DidNotSee;

            Vector3 crouchOrigin = origin;
            crouchOrigin.y = target.position.y;
            Vector3 crouchDir = (target.position - crouchOrigin).normalized;

            if (!Physics.Raycast(crouchOrigin, crouchDir, out RaycastHit crouchHit, dist, groundLayer))
            {
                Debug.Log("Strider sees target at crouch prediction (no hit from crouch ray)");
                return SeeResult.SawAtCrouchPrediction;
            }

            Debug.Log("Strider sees target at crouch prediction: " + (crouchHit.transform.root == target.root));
            return crouchHit.transform.root == target.root
                ? SeeResult.SawAtCrouchPrediction
                : SeeResult.DidNotSee;
        }

        public float howLongWereWeAbleToSeeOurCannonTarget = 0f;

        public bool didShootCannon = false;

        public virtual void HandleCurrentState()
        {
            if (didForceNotice && forcedNoticeTarget != null && currentState != State.Hunt)
            {
                ChangeState(State.Hunt);
            }
            if (mindControl && currentState != State.MindControlled)
            {
                ChangeState(State.MindControlled);
                return;
            }
            switch (currentState)
            {
                case State.Idle:
                    if (Time.time - lastLookAtChangeTime > 4f)
                    {
                        Vector3 randomDirection = headMinigun.forward + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f));
                        LookAt(headMinigun.position + randomDirection, 0);
                        lastLookAtChangeTime = Time.time;
                    }
                    agent.SetDestination(transform.position);
                    break;

                case State.Patrol:
                    HandlePatrol();

                    if (currentTarget != null)
                    {
                        ChangeState(State.Hunt);
                    }
                    break;

                case State.Hunt:
                    HandleHunt();

                    if (currentTarget == null)
                    {
                        ChangeState(State.Patrol);
                    }
                    break;
                case State.ChasingTargetToCannon:
                    if (!isCrouching)
                    {
                        Crouch();
                    }
                    NPCShouldCrouch = true;
                    // now lets run towards the target cannon
                    if (targetCannonShoot != null)
                    {
                        GoToDestination(targetCannonShoot.position, true, false, true, FollowPathType.LookAtTarget);
                        LookAt(targetCannonShoot.position, 1);
                        if (CanSee(targetCannonShoot) != SeeResult.DidNotSee && transform.position.isCloseTo(targetCannonShoot.position, 120f))
                        {
                            howLongWereWeAbleToSeeOurCannonTarget += Time.deltaTime;
                            if (howLongWereWeAbleToSeeOurCannonTarget > 1.5f)
                            {
                                if (!didShootCannon)
                                {
                                    // we can see the cannon for seconds, lets shoot it
                                    ChargeBigGun(targetCannonShoot.position);
                                    didShootCannon = true;
                                }
                            }
                        }
                        else
                        {
                            howLongWereWeAbleToSeeOurCannonTarget = 0f;
                        }
                    }
                    break;
            }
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

        protected override void HandleStateChange()
        {
            // This method is called from the base class, but we handle state changes in ChangeState method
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
            // destroy mind control camera 
            if (mindControlCamera != null)
            {
                Destroy(mindControlCamera.gameObject);
                mindControlCamera = null;
            }
        }
        #region Target Detection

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
                var npcs = Plugin.EmulateFindGNPC();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead) continue;

                // Don't target other Combine units
                if (npc.NpcClass != "Combine")
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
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
            ChangeState(State.Hunt);
        }

        public override int GetTargetScore(Collider target)
        {
            // check if we can actually, well, see the target
            if (target == null)
                return 0;

            // if we dont have a target or if the target is different than our target, we check this.
            if (currentTarget == null || target.transform != currentTarget)
            {
                SeeResult result = CanSee(target.transform);
                if (result == SeeResult.DidNotSee || result == SeeResult.SawAtCrouchPrediction)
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
            if (target.gameObject.TryGetComponent<ClassicBarnacle>(out _))
                return 200;

            if (target.gameObject.TryGetComponent<GNPC>(out GNPC npc))
            {
                if (npc.NpcClass == this.NpcClass)
                {
                    return 0;
                }
                if (npc.isNPCTypeThis(npc.NpcClass))
                {
                    return 0;
                }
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
            if (currentState == State.ChasingTargetToCannon) return;

            if (Time.time < individualTargetCheckTime) return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;
            int bestScore = int.MinValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr > detectionRangeSqr) continue;

                if (CanSee(target) == SeeResult.DidNotSee) continue;

                int score = GetTargetScore(target.GetComponent<Collider>());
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

                    if (allLastTargets != null && !allLastTargets.Contains(currentTarget))
                    {
                        PlayClips(striderAlert);
                        allLastTargets.Add(currentTarget);
                    }

                    // Transition to Hunt state when target detected
                    if (currentState == State.Patrol || currentState == State.Idle)
                    {
                        ChangeState(State.Hunt);
                    }
                }

                lastKnownTargetPosition = bestTarget.position;
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;

                    // Transition back to Patrol when target lost
                    if (currentState == State.Hunt)
                    {
                        ChangeState(State.Patrol);
                    }
                }
            }
        }
        protected override void OnDestroy()
        {
            if (fallbackTarget != null)
            {
                Destroy(fallbackTarget.gameObject);
            }
            base.OnDestroy();
        }
        #endregion

        protected override void Think()
        {
            if (isDead) return;

            if (mindControl) return; // Skip AI when mind controlled

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            HandleCurrentState();
        }

        public override void TakeDamage(float damage)
        {
            Debug.Log("Strider wouldve taken damage: " + damage);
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
                PlayClips(striderPain);
                if (damage > 40f)
                {
                    DamageAnimation();
                }
            }
            else
            {
                Debug.Log("Strider ignored damage of type: " + type);
            }
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (CanTakeDamageOfType(type))
            {
                base.TakeDamage(damage, type, hitPoint, normalHit);
                PlayClips(striderPain);
                if (damage > 40f)
                {
                    DamageAnimation();
                }
                Quaternion ricRotation = Quaternion.LookRotation(normalHit); // make the ricochet face away from the hit surface
                // spawn ric
                SpawnRic(hitPoint, ricRotation);
            }
            else
            {
                Debug.Log("Strider ignored damage of type: " + type);
            }
        }

        public static void ForceAllStridersToNoticeTarget(Transform target)
        {
            // Tell all the striders this person is here!
            var striders = Plugin.SpawnedGNPCs_GNPCType.Where(npc => npc is Strider).Cast<Strider>();
            for (int i = 0; i < striders.Count(); i++)
            {
                Strider strider = striders.ElementAt(i);
                strider.ForceNotice(target);
            }
        }
    }
}
