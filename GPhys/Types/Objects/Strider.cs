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
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations.Rigging;
using static GPhys.Types.Objects.Scientist;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Strider : GNPC
    {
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

        public const float StandingStriderHeight = 20f;
        public const float CrouchingStriderHeight = StandingStriderHeight; // the same since the animation handles this, if AI sees this, make sure to pretend this is just the crouch 
        public const float DefaultSpeed = 3.5f;
        public const float CrouchingSpeed = 12f;
        public const float RunningSpeed = 5.5f;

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

        // the main goal is just so if theres a player we set it to LookAtTarget, else we just look at the Destination
        public enum FollowPathType
        {
            Default,
            LookAtTarget,
            LookAtDestination,
            HandledElsewhere
        }
        public FollowPathType followPathType = FollowPathType.Default;

        private enum State
        {
            Idle,
            Patrol,
            Hunt,
            // these are actually just gonna be moved into hunt
            //MiniGunAttack,
            //BigGunAttack, // only used when the target is near more than 4 npcs
            StompAttack, // this one wont be used
            Dead,
            MindControlled
        }
        private State currentState = State.Idle;

        public const int maxRounds = 25;

        public float turnSpeed = 2.5f;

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
        private readonly float patrolDestinationInterval = 8f; // Change destination every 8 seconds
        private readonly float patrolRange = 50f; // How far to patrol from spawn point
        private Vector3 spawnPosition;

        // Hunt state variables
        private bool isAttacking = false;
        private float lastAttackTime;
        private readonly float attackCooldown = 2f; 
        private readonly float huntStopDistance = 30f; 
        private readonly float huntStopDistanceSqr = 20f * 20f;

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

        protected override void Start()
        {
            maxHealth = 2500f;
            isCombine = true;
            isMachineryOrPowerful = true;

            // Initialize cached distances
            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;

            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + Random.Range(0f, individualTargetCheckInterval);

            // Store spawn position for patrol behavior
            spawnPosition = transform.position;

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

            cameraDistance = 25f;
            cameraHeight = 5f;

            fallbackTarget = new GameObject("StriderFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            headMinigun = transform.FindBone("HeadCannon");
            bigCannon = transform.FindBone("BigGun");
            minigunMuzzleFlash = transform.FindBone("vfx_MuzzleFlash_01").GetComponent<ParticleSystem>();
            bigCannonMuzzleFlash = transform.FindBone("cannonparticle").GetComponent<ParticleSystem>();

            agent = GetComponent<NavMeshAgent>();
            agent.baseOffset = 20f;
            agent.angularSpeed = 0f; // we will handle rotation ourselves to have more control over it, especially for the minigun aiming

            animator = GetComponentInChildren<Animator>();
            striderAudioSource = GetComponent<AudioSource>();
            nearFarSourceManager = striderAudioSource.AddComponent<NearFarSourceManager>();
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
                    renderer.enabled = false;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());
                Destroy(obj.GetComponent<NavMeshAgent>());
            };

            // Start in Patrol state
            ChangeState(State.Patrol);
            base.Start();
        }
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

        public void Update()
        {
            UpdateAnimation();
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
            if (!canMove && agent.destination != transform.position)
            {
                agent.SetDestination(transform.position);
            }
            else if (canMove && agent.destination != savedNavAgentTarget)
            {
                agent.SetDestination(savedNavAgentTarget);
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
            StartCoroutine(MindControlMinigunShoot(3, targetPos)); // Shorter burst for mind control
        }

        private IEnumerator MindControlMinigunShoot(int rounds, Vector3 targetPos)
        {
            while (rounds > 0 && mindControlMinigunAttacking)
            {
                MinigunAttack(targetPos);
                rounds--;
                yield return new WaitForSeconds(0.15f);
            }
        }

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

                    // Use NavMesh to find valid destination
                    if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                    {
                        destination = hit.position;
                    }

                    GoToDestination(destination, false, mindControlRunToggle, mindControlCrouchToggle, FollowPathType.LookAtDestination);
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
            headMinigun.localRotation = Quaternion.Slerp(headMinigun.localRotation, miniGunLocalRotationTarget, Time.deltaTime * miniGunRotationSpeed);

            // big cannon doesnt rotate
        }

        public void Crouch()
        {
            // set the agent's base offset to the crouching height
            agent.baseOffset = CrouchingStriderHeight;
            animator.CrossFade("Crouch", 0.2f);
            canMove = false;
            isCrouching = true;
            agent.speed = CrouchingSpeed;
            this.DelayedAction(6.11f, () => canMove = true);
        }

        public void Stand()
        {
            // set the agent's base offset to the standing height
            agent.baseOffset = StandingStriderHeight;
            animator.CrossFade("Stand", 0.2f);
            canMove = false;
            isCrouching = false;
            agent.speed = DefaultSpeed;
            this.DelayedAction(5.46f, () => canMove = true);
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
            if (!isCrouching && canMove)
            {
                animator.CrossFade("Damaged", 0.2f);
                canMove = false;
                this.DelayedAction(2.19f, () => { canMove = true; animator.CrossFade("DefaultMovement", 0.2f); });
            }
        }

        public void LookAt(Vector3 position, int type, float turnSpeed = 0f)
        {
            float finalTurn = turnSpeed > 0f ? turnSpeed : this.turnSpeed;
            switch (type)
            {
                case 0: // minigun
                    miniGunLocalRotationTarget = Quaternion.Inverse(headMinigun.parent.rotation) * Quaternion.LookRotation(position - headMinigun.position);
                    break;
                case 1: // body
                    base.LookAt(position, finalTurn);
                    break;
                case 2: // body, then minigun
                    base.LookAt(position, finalTurn);
                    miniGunLocalRotationTarget = Quaternion.Inverse(headMinigun.parent.rotation) * Quaternion.LookRotation(position - headMinigun.position);
                    break;
            }
        }

        public void MinigunAttack(Vector3 targetPos)
        {
            LookAt(targetPos, 0);
            minigunMuzzleFlash.Play();
            PlayClips(striderMinigun);
            ShootLibrary.Instance.FireShot(BulletType.GunshipMachine, minigunMuzzleFlash.transform.position, targetPos, this.transform);
        }

        public void ChargeBigGun(Vector3 targetPos)
        {
            transform.FindBone("cannonaim").LookAt(targetPos);
            PlayClip(gunship_belly_chargeUp);
            bigCannonMuzzleFlash.Play();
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
        }

        public void OnBellyCannonHit(RaycastHit hit)
        {
            ExplosionLibrary.Instance.Explode("GunshipBelly_Explode", hit.point);
        }

        public void StompAttack(Transform target)
        {
            if (isCrouching)
                return;

            LookAt(target.position, 2);
            animator.CrossFade("strider_melee", 0.3f);
            canMove = false;
            isCrouching = false;
            this.DelayedAction(1.07f, () => { leftFootIK.overrideFoot = true; leftFootIK.overrideFootPosition = target.position; });
            this.DelayedAction(1.16f, () => HandleStompFoot());
            this.DelayedAction(3.10f, () => { canMove = true; leftFootIK.overrideFoot = false; leftFootIK.SetFootOffset(Vector3.zero); });
        }

        public void HandleStompFoot()
        {
            // first, check if the GlobalGorillaTransform is near the left foot by 0.22 units
            if (GlobalGorillaTransform.position.isCloseTo(leftFootIK.footTarget.position, 0.22f))
            {
                GTHealth.Instance.Damage(400f, GTHealth.DamageType.Slash);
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

        public void StartMiniGunAttack(int rounds, Vector3 targetPos)
        {
            StartCoroutine(MiniGunShoot(rounds, targetPos));
        }

        public float CalculateLengthOfAttack(int rounds)
        {
            return rounds * 0.25f; // since we wait 0.25 seconds between each shot, the length of the attack is just rounds * 0.25
        }

        public IEnumerator MiniGunShoot(int rounds, Vector3 targetPos)
        {
            if (rounds > maxRounds)
            {
                rounds = maxRounds;
            }
            float accuracy = 0f; // 1 is most accurate, 0 is super off. this is like the weight of the random offset vs the actual target pos, so at 0, the random offset is fully applied, and at 1, the random offset is not applied at all. this should increase with each shot, so the first shot is the least accurate, and the last shot is the most accurate.
            // dont use accuracy for randomOffset.
            Vector3 randomOffset = new Vector3(Random.Range(-5f, 5f), Random.Range(-5f, 5), Random.Range(-5f, 5f));
            while (rounds > 0)
            {
                if (!CanSeeDotProduct(targetPos, 0.5f))
                {
                    // break
                    //break;
                    // actually just wait til we can see the target again, but if we cant see the target for 5 seconds, break out of the loop to prevent infinite loop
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

                Vector3 direction = (targetPos - minigunMuzzleFlash.transform.position).normalized;
                //Vector3 inaccurateTargetPos = targetPos * accuracy + (targetPos + randomOffset) * (1 - accuracy);
                // lerp them instead
                Vector3 inaccurateTargetPos = Vector3.Lerp(targetPos + randomOffset, targetPos, accuracy);
                MinigunAttack(inaccurateTargetPos);
                accuracy += 1f / maxRounds; // increase accuracy with each shot, last few shots should be very accurate
                rounds--;
                yield return new WaitForSeconds(0.25f);
            }

            // Mark attack as finished
            isAttacking = false;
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
                StartMiniGunAttack(12, GlobalGorillaTransform.position);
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

            Vector3 final = destination;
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
                    lastPatrolDestinationTime = Time.time - patrolDestinationInterval; // Force immediate destination selection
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
            }
        }

        private Vector3 GetRandomPatrolPoint()
        {
            Vector3 randomDirection = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
            Vector3 randomPoint = spawnPosition + randomDirection * Random.Range(10f, patrolRange);

            // Try to find a valid NavMesh position
            if (NavMesh.SamplePosition(randomPoint, out NavMeshHit hit, patrolRange, NavMesh.AllAreas))
            {
                return hit.position;
            }

            // If no valid position found, return current position
            return transform.position;
        }

        private void HandlePatrol()
        {
            if (Time.time - lastPatrolDestinationTime > patrolDestinationInterval ||
                !agent.hasPath ||
                agent.remainingDistance < 2f)
            {
                Vector3 newDestination = GetRandomPatrolPoint();
                GoToDestination(newDestination, false, false, false, FollowPathType.Default);
                lastPatrolDestinationTime = Time.time;
            }
            LookAt(agent.destination, 1);

            // Look in random direction with minigun occasionally
            if (Time.time - lastLookAtChangeTime > 6f)
            {
                Vector3 randomDirection = headMinigun.forward + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.3f, 0.3f), Random.Range(-0.3f, 0.3f));
                LookAt(headMinigun.position + randomDirection, 0);
                lastLookAtChangeTime = Time.time;
            }
        }

        public float lastCrouchCheckTime = 0f;
        public float lastSawTargetTime = 0f;

        private void HandleHunt()
        {
            if (currentTarget == null)
            {
                ChangeState(State.Patrol);
                return;
            }

            float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);

            LookAt(currentTarget.position, 2);

            if (distanceToTarget > huntStopDistance)
            {
                GoToDestination(currentTarget.position, true, !NPCShouldCrouch, NPCShouldCrouch, FollowPathType.LookAtTarget);
            }
            else
            {
                agent.SetDestination(transform.position);
                savedNavAgentTarget = transform.position;
            }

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
                        Stand();
                        NPCShouldCrouch = false;
                        isCrouching = false;
                    }
                }

                // for funsies, if we can NOT see the target and its been more than 15 seconds since the last time we saw them
                // lets use the big gun at the last known position, since that would be a good time to use it, and it would look cool
                // we should also do this if there are atleast 4 or more NPCs near the target, since that would be a good time to use the big gun as well
                if ((result == SeeResult.DidNotSee && Time.time - lastSawTargetTime > 15f) || (Plugin.SpawnedGNPCs_GNPCType.Count(npc => npc != this && !npc.IsDead && npc.transform.position.isCloseTo(currentTarget.position, 17f)) >= 4))
                {
                    ChargeBigGun(lastKnownTargetPosition);
                    lastSawTargetTime = Time.time;
                }
                else if (result != SeeResult.DidNotSee)
                {
                    lastSawTargetTime = Time.time;
                    lastKnownTargetPosition = currentTarget.position;
                }
            }

            if (!isAttacking && Time.time - lastAttackTime > attackCooldown)
            {
                isAttacking = true;
                lastAttackTime = Time.time;

                StartMiniGunAttack(12, currentTarget.position);

                float attackDuration = CalculateLengthOfAttack(12);
                this.DelayedAction(attackDuration, () =>
                {
                    lastAttackTime = Time.time;
                });
            }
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
        public virtual void HandleCurrentState()
        {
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

        private void UpdateTargetDetection()
        {
            if (mindControl) return;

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

                    PlayClips(striderAlert);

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
            base.TakeDamage(damage);
            PlayClips(striderPain);
            if (damage > maxHealth * 0.4f)
            {
                DamageAnimation();
            }
        }
    }
}
