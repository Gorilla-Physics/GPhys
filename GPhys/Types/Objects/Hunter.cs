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

using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Objects.Extensions;
using GPhys.Types.Objects;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using static GPhys.Types.Objects.Strider;
using Debug = UnityEngine.Debug;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Hunter : GNPC
    {
        public override string NpcClass => "Combine";

        public Animator animator;
        public NavMeshAgent agent;
        public AudioSource audioSource;
        public Transform eyeBottom;
        public Transform eyeTop;

        public Transform flechetteBottom;
        public Transform flechetteTop;

        public ParticleSystem flechetteMuzzleBottom;
        public ParticleSystem flechetteMuzzleTop;

        public HunterFootIK leftFootIK;
        public HunterFootIK rightFootIK;
        public HunterFootIK hindFootIK;

        public enum MoveType
        {
            Default,
            Prowl,
            Canter,
            DontChange
        }

        public MoveType moveType;

        // the main goal is just so if theres a player we set it to LookAtTarget, else we just look at the Destination
        public enum FollowPathType
        {
            Default,
            LookAtTarget,
            LookAtDestination,
            HandledElsewhere
        }

        public FollowPathType followPathType = FollowPathType.Default;

        public Transform currentTarget;
        public Vector3 targetLookat;

        public float turnSpeed = 3.2f;

        public float WalkSpeed = 1.4f;
        public float CanterSpeed = 2.5f;
        public float ProwlSpeed = 1.5f;

        public Vector3 centreOfBoundries;

        public float chargeSpeed = 2.5f;
        public float chargeTurnSpeed = 0.1f; // slow turning because we're charging
        public bool isCharging = false;

        public bool canMove = true;
        public bool isPlanted = false;
        public bool isShooting = false;
        public float plantedShootLength = 0.7f;

        public float shootDelay = 0.16f;
        public int lastShootEye = 0; // 0 = top, 1 = bottom, we alternate between them for each shot
        public float lastShootTime = 0f;

        private float hunterCurrentYaw;
        private float hunterTargetYaw;
        private float hunterTurnVelocity;
        public AnimationCurve turnSpeedCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        private bool isFlanking = false;
        private Vector3 flankTargetPosition;
        private float flankStartTime = 0f;
        private float flankDuration = 2.5f;
        private float lastAttemptedFlankTime = -100f;
        private static readonly float FlankCooldown = 6f;

        private enum State
        {
            Idle,
            Patrol,
            Hunt,
            Dead
        }

        private State currentState = State.Idle;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        public float detectionRange = 35f;
        public float loseTargetRange = 45f;
        private float detectionRangeSqr;
        private float loseTargetRangeSqr;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        private Vector3 lastKnownTargetPosition;

        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 4f;
        private bool mindControlShooting = false;
        private bool mindControlMeleeAttacking = false;
        private bool mindControlMeleeDebounce = false;
        private Transform fallbackTarget;

        public AudioClip[] Alert;
        public AudioClip[] Angry;
        public AudioClip[] PreCharge;
        public AudioClip[] Idle;
        public AudioClip[] Gloat; // doing something cruel
        public AudioClip[] FoundEnemy;
        public AudioClip[] FoundEnemyAck;
        public AudioClip[] Scan; // play when hunters have been alerted, but can't see player
        public AudioClip[] FlankAnnounce;
        public AudioClip[] MeleeAnnounce;
        public AudioClip[] MeleeHit;
        public AudioClip[] TackleAnnounce;
        public AudioClip[] TackleHit;
        public AudioClip[] ChargeHitEnemy;
        public AudioClip[] ChargeHitWorld;
        public AudioClip[] Pain;
        public AudioClip[] Death;
        public AudioClip[] DefendStrider;
        public AudioClip[] HitByVehicle;
        public AudioClip FireMinigun;

        private bool isWarning = false;
        private Coroutine warningCoroutine;

        public NearFarSourceManager nearFarSourceManager;

        public ParticleSystem BleedingParticle;
        public bool shouldBleed = false;

        public Strider EscortTarget;
        private float EscortReturnTime = 0f;
        private bool IsEscorting => EscortTarget != null;
        private const float EscortDistance = 20f;
        private const float EscortReturnDelay = 15f;

        public Transform ChestTransform;

        protected override void Start()
        {
            maxHealth = 1720f; // hunter is TANKY. and a ton of the weapons in the mod do a lot mroe damage than they should
            isCombine = true;
            isMachineryOrPowerful = true;
            base.Start();

            Alert = new[]
{
        PrecacheAsset<AudioClip>("hunter_alert1"),
        PrecacheAsset<AudioClip>("hunter_alert2"),
        PrecacheAsset<AudioClip>("hunter_alert3"),
    };
            Angry = new[]
            {
        PrecacheAsset<AudioClip>("hunter_angry2"),
        PrecacheAsset<AudioClip>("hunter_angry3"),
    };
            PreCharge = new[]
            {
        PrecacheAsset<AudioClip>("hunter_charge3"),
        PrecacheAsset<AudioClip>("hunter_charge4"),
    };
            Idle = new[]
            {
        PrecacheAsset<AudioClip>("hunter_idle1"),
        PrecacheAsset<AudioClip>("hunter_idle2"),
        PrecacheAsset<AudioClip>("hunter_idle3"),
    };
            Gloat = new[]
            {
        PrecacheAsset<AudioClip>("hunter_laugh1"),
        PrecacheAsset<AudioClip>("hunter_laugh2"),
        PrecacheAsset<AudioClip>("hunter_laugh4"),
        PrecacheAsset<AudioClip>("hunter_laugh5"),
    };
            FoundEnemy = new[]
            {
        PrecacheAsset<AudioClip>("hunter_foundenemy1"),
        PrecacheAsset<AudioClip>("hunter_foundenemy2"),
    };
            FoundEnemyAck = new[]
            {
        PrecacheAsset<AudioClip>("hunter_foundenemy_ack1"),
        PrecacheAsset<AudioClip>("hunter_foundenemy_ack2"),
        PrecacheAsset<AudioClip>("hunter_foundenemy_ack3"),
    };
            Scan = new[]
            {
        PrecacheAsset<AudioClip>("hunter_scan1"),
        PrecacheAsset<AudioClip>("hunter_scan3"),
        PrecacheAsset<AudioClip>("hunter_scan4"),
    };
            FlankAnnounce = new[]
            {
        PrecacheAsset<AudioClip>("hunter_flank_announce1"),
        PrecacheAsset<AudioClip>("hunter_flank_announce2"),
    };
            MeleeAnnounce = new[]
            {
        PrecacheAsset<AudioClip>("hunter_prestrike1"),
    };
            MeleeHit = new[]
            {
        PrecacheAsset<AudioClip>("ministrider_skewer1"),
    };
            TackleAnnounce = new[]
            {
        PrecacheAsset<AudioClip>("hunter_charge3"),
        PrecacheAsset<AudioClip>("hunter_charge4"),
    };
            TackleHit = new[]
            {
        PrecacheAsset<AudioClip>("body_medium_impact_hard1"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard2"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard3"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard4"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard5"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard6"),
    };
            ChargeHitEnemy = new[]
            {
        PrecacheAsset<AudioClip>("body_medium_impact_hard1"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard2"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard3"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard4"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard5"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard6"),
    };
            ChargeHitWorld = new[]
            {
        PrecacheAsset<AudioClip>("body_medium_impact_hard1"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard2"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard3"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard4"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard5"),
        PrecacheAsset<AudioClip>("body_medium_impact_hard6"),
    };
            Pain = new[]
            {
        PrecacheAsset<AudioClip>("hunter_pain2"),
        PrecacheAsset<AudioClip>("hunter_pain4"),
    };
            Death = new[]
            {
        PrecacheAsset<AudioClip>("hunter_die2"),
        PrecacheAsset<AudioClip>("hunter_die3"),
    };
            DefendStrider = new[]
            {
        PrecacheAsset<AudioClip>("hunter_defendstrider1"),
        PrecacheAsset<AudioClip>("hunter_defendstrider2"),
        PrecacheAsset<AudioClip>("hunter_defendstrider3"),
    };
            HitByVehicle = new[]
            {
        PrecacheAsset<AudioClip>("body_medium_break2"),
        PrecacheAsset<AudioClip>("body_medium_break3"),
    };
            FireMinigun = PrecacheAsset<AudioClip>("ministrider_fire1");

            animator = GetComponentInChildren<Animator>();
            agent = GetComponent<NavMeshAgent>();
            audioSource = GetComponent<AudioSource>();
            //nearFarSourceManager = gameObject.AddComponent<NearFarSourceManager>();
          //  nearFarSourceManager.farDistance = 35f;

            agent.speed = 3.5f;
            agent.acceleration = 8f;
            agent.angularSpeed = 0f;
            agent.stoppingDistance = 1.5f;
            agent.updateRotation = false;

            eyeTop = transform.FindBone("eye1targ");
            eyeBottom = transform.FindBone("eye2targ");

            flechetteBottom = transform.FindBone("BottomFlechette");
            flechetteTop = transform.FindBone("TopFlechette");

            flechetteMuzzleBottom = flechetteBottom.GetComponentInChildren<ParticleSystem>();
            flechetteMuzzleTop = flechetteTop.GetComponentInChildren<ParticleSystem>();

            leftFootIK = transform.FindBone("LTarget").gameObject.AddComponent<HunterFootIK>();
            rightFootIK = transform.FindBone("RTarget").gameObject.AddComponent<HunterFootIK>();
            hindFootIK = transform.FindBone("HTarget").gameObject.AddComponent<HunterFootIK>();
            // dont instantly charge
            lastChargeTime = Time.time + UnityEngine.Random.Range(0f, 3f);

            if (leftFootIK == null || rightFootIK == null || hindFootIK == null)
            {
                Debug.LogError("Strider foot IK setup failed! One or more foot targets not found.");
            }
            leftFootIK.Setup(leftFootIK.footConstraint, groundLayer, this, transform.FindBone("MiniStrider.l_foot_bone"), new Vector3(0, 0.028f, 0));
            rightFootIK.Setup(rightFootIK.footConstraint, groundLayer, this, transform.FindBone("MiniStrider.r_toe"), new Vector3(0, 0.028f, 0));
            hindFootIK.Setup(hindFootIK.footConstraint, groundLayer, this, transform.FindBone("MiniStrider.bck_foot_bone"), new Vector3(0, 0.0288f, 0));

            ChestTransform = transform.FindBone("ChestTarget").GetChild(0);

            // snap to a navmesh point (closest)
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, int.MaxValue, NavMesh.AllAreas))
            {
                transform.position = hit.position;
                // get the agent on it so it doesnt whine about "the agent is not on a navmesh" and then just do nothing
                agent.Warp(hit.position);
            }

            Transform bleedTransform = transform.FindBone("BloodDripLoop");
            if (bleedTransform != null)
            {
                BleedingParticle = bleedTransform.GetComponent<ParticleSystem>();
            }

            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            StartThinking();

            cameraDistance = 12f;
            cameraHeight = 3f;

            fallbackTarget = new GameObject("HunterFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            this.RagdollCounterpart = Plugin.Instance.HunterCounterpart;
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = transform.FindBone("MiniStrider.body_joint", obj.transform)?.GetComponent<Rigidbody>();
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
        }

        private void HandleMindControlInput()
        {
            if (!mindControl) return;
            if (isDead) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;

            Vector3 movementInput = Vector3.zero;
            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;

            mindControlMovementInput = movementInput.normalized;

            bool isShiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            mindControlSpeed = isShiftHeld ? CanterSpeed : WalkSpeed;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlShooting = mouse.leftButton.isPressed;
                mindControlMeleeAttacking = mouse.rightButton.isPressed;

                if (mindControlMeleeAttacking && !mindControlMeleeDebounce)
                {
                    mindControlMeleeDebounce = true;
                    MeleeTarget(false);
                }
                else if (!mindControlMeleeAttacking)
                {
                    mindControlMeleeDebounce = false;
                }
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl) return;
            if (isDead) return;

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

                Vector3 movement = worldMovement * mindControlSpeed * Time.deltaTime;
                transform.position += movement;

                if (worldMovement.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(worldMovement, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }
            }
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
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 0.5f, 4f, 18f);
            }
        }


        public float lastBoundCheck = 0f;
        public float boundCheckInterval = 0.012f;
        public Vector3 currentFlechetteTarget;
        public float flechetteMoveSpeed = 0.5f; // when shooting we typically rotate slower because our focus is, well, shooting.

        public void Update()
        {
            if (!isPlanted && isShooting)
            {
                isShooting = false;
            }

            if (currentTarget != null)
            {
                targetLookat = currentTarget.position + new Vector3(0, currentTarget.GetComponent<GNPC>() != null ? 0f : -1.15f, 0);
            }

            if (!canMove)
            {
                agent.SetDestination(transform.position);
            }

            if (followPathType == FollowPathType.LookAtTarget && currentTarget != null)
            {
                Vector3 toTarget = targetLookat - transform.position;
                toTarget.y = 0;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    hunterTargetYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
                    float currentYaw = transform.eulerAngles.y;
                    float delta = Mathf.DeltaAngle(currentYaw, hunterTargetYaw);

                    float t = Mathf.Clamp01(Mathf.Abs(delta) / 180f);
                    float curveValue = turnSpeedCurve.Evaluate(t);

                    float maxStep = turnSpeed * curveValue * Time.deltaTime * 100f;
                    float step = Mathf.Clamp(delta, -maxStep, maxStep);

                    transform.rotation = Quaternion.Euler(0, currentYaw + step, 0);
                }
            }

            if (Time.time - lastBoundCheck >= boundCheckInterval)
            {
                centreOfBoundries = skinnedMeshRenderers[0].bounds.center;
                lastBoundCheck = Time.time;
            }

            if((!isCharging) && currentTarget != null)
            {
                LookAt(targetLookat, 3);
            }
            else
            {
                // slerp ChestTransform rotation to local 0, 0, 0 of chest rotation
                ChestTransform.localRotation = Quaternion.Slerp(ChestTransform.localRotation, Quaternion.identity, eyeLookAtSmoothing);
            }

            if (!isShooting)
            {
                switch (followPathType)
                {
                    case FollowPathType.LookAtTarget:
                        if (currentTarget != null)
                            LookAt(targetLookat, 1);
                        break;

                    case FollowPathType.LookAtDestination:
                        LookAt(agent.destination, 1);
                        break;

                    case FollowPathType.HandledElsewhere:
                        break;
                }
            }
            else
            {
                LookAt(currentFlechetteTarget, 1, turnSpeed * 0.8f);
            }
            if (isShooting)
            {
                Transform target = currentTarget;
                if (currentStriderThreat != null)
                {
                    target = currentStriderThreat.transform;
                    if (target != null)
                        targetLookat = target.position + new Vector3(0, -1.15f, 0);
                }

                // alternate between and shoot allat stuff
                if (Time.time - lastShootTime >= shootDelay)
                {
                    lastShootTime = Time.time;
                    lastShootEye = 1 - lastShootEye; // alternate between 0 and 1
                    Transform eye = lastShootEye == 0 ? eyeTop : eyeBottom;
                    Vector3 directionVector = (currentFlechetteTarget - eye.position).normalized;
                    Quaternion direction = Quaternion.LookRotation(directionVector);
                    // just a random offset so it never actually hits the target but hits around it
                    Quaternion offset = Quaternion.Euler(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), 0);
                    Quaternion finalDirection = direction * offset;
                    ShootFlechette(lastShootEye == 0, finalDirection);
                    LookAt(currentFlechetteTarget, 2, turnSpeed * 2f);
                }

                // move currentFlechetteTarget closer to the targetLookat but slower
                Vector3 toLookat = targetLookat - currentFlechetteTarget;
                if (toLookat.sqrMagnitude > 0.01f)
                {
                    currentFlechetteTarget += toLookat.normalized * flechetteMoveSpeed * Time.deltaTime;
                }

                if ((!CanSee(target) || !CanConeSee(target) && isPlanted))
                {
                    UnPlant();
                }
            }
            else
            {
                currentFlechetteTarget = targetLookat;
            }
            AnimationUpdate();
        }

        public void AnimationUpdate()
        {
            Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
            float moveX = localVelocity.x / agent.speed;
            float moveZ = localVelocity.z / agent.speed;
            animator.SetFloat("MoveX", moveX, 0.1f, Time.deltaTime);
            animator.SetFloat("MoveZ", moveZ, 0.1f, Time.deltaTime);

            if (currentTarget != null && CanSee(currentTarget) && !isJumping)
            {
                // lookat with eyers
                LookAt(targetLookat, 0);
            }
        }

        public void Plant()
        {
            if (!CanPlantHere(transform.position)) return;
            if (isPlanted) return;
            canMove = false;
            agent.SetDestination(transform.position);
            animator.CrossFade("Plant", 0.2f);
            animator.SetBool("Minigun", true);
            animator.Play("RangeAttackStart", 2);
            followPathType = FollowPathType.LookAtTarget;
            lastPlantShootTime = Time.time;

            this.DelayedAction(1.05f, () =>
            {
                hindFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = true;
                hindFootIK.initialRotation = transform.forward;
                hindFootIK.initalFootPositionGlobal = hindFootIK.footTarget.position;
                leftFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = true;
                leftFootIK.initialRotation = transform.forward;
                leftFootIK.initalFootPositionGlobal = leftFootIK.footTarget.position;
                rightFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = true;
                rightFootIK.initalFootPositionGlobal = rightFootIK.footTarget.position;
                rightFootIK.initialRotation = transform.forward;
            });

            this.DelayedAction(1f, () =>
            {
                if (CanSee(currentTarget) && CanConeSee(currentTarget))
                {
                    isPlanted = true;
                    isShooting = true;
                    followPathType = FollowPathType.LookAtTarget;
                    this.DelayedAction(plantedShootLength, () =>
                    {
                        if (isPlanted && !unPlanting)
                        {
                            UnPlant();
                        }
                    });
                }
                else
                {
                    UnPlant();
                }
            });
        }

        public bool unPlanting = false;

        public void UnPlant()
        {
            if (unPlanting) return;

            animator.CrossFade("UnPlant", 0.2f);
            isShooting = false;
            unPlanting = true;
            this.DelayedAction(1.05f, () =>
            {
                hindFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = false;
                leftFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = false;
                rightFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = false;

                canMove = true;
                isPlanted = false;
                unPlanting = false;
                followPathType = FollowPathType.LookAtTarget;
                ResetAnimationsMovement();
                animator.SetBool("Minigun", false);
            });
        }

        public bool CanPlantHere(Vector3 pos)
        {
            return true;
        }

        public void ResetAnimationsMovement()
        {
            switch (moveType)
            {
                case MoveType.Default:
                    SetDefaultWalk();
                    break;

                case MoveType.Prowl:
                    SetProwl();
                    break;

                case MoveType.Canter:
                    SetCanter();
                    break;

                default:
                    break;
            }
        }

        public int lastMeleeAnim = 0;
        private bool isMelee = false;

        public void MeleeTarget(bool stingers)
        {
            if (isMelee) return;
            isMelee = true;
            canMove = false;
            agent.SetDestination(transform.position);
            string randomAnimName = lastMeleeAnim == 0 ? "MeleeRight" : "MeleeLeft";
            string animName = stingers ? "MeleeStings" : randomAnimName;
            lastMeleeAnim = 1 - lastMeleeAnim; // alternate between 0 and 1
            animator.CrossFade(animName, 0.1f);
            audioSource.clip = MeleeAnnounce[0];
            audioSource.Play();

            if (!stingers)
            {
                if (lastMeleeAnim == 1)
                {
                    rightFootIK.stopHandMovement = true;
                }
                else if (lastMeleeAnim == 0)
                {
                    leftFootIK.stopHandMovement = true;
                }
            }

            // when we actually hit
            this.DelayedAction(0.56f, () =>
            {
                HunterFootIK StoppedIK = lastMeleeAnim == 1 ? rightFootIK : leftFootIK;
                if (currentTarget.position.isCloseTo(transform.position, 1.4f))
                {
                    audioSource.clip = null;
                    audioSource.Stop();
                    DamageTarget(stingers ? 400f : Random.Range(45, 85));
                    PlayClips(MeleeHit);
                    PlayClips(TackleHit);
                    // add force, if they have a navmeshagent add velocity to them, same with rb, if we're the globalgorillatransform then use a special thing
                    if (currentTarget.root == GlobalGorillaTransform.root)
                    {
                        Vector3 forceDirection = (currentTarget.position - transform.position).normalized;
                        GTHealth.Instance.Knockback(transform.position, 3f, Vector3.Distance(transform.position, GlobalGorillaTransform.position));
                        BloodSystem.SplashBlood(StoppedIK.footTarget.position, 2.5f);
                    }
                }
            });

            this.DelayedAction(stingers ? 2f : 1.10f, () =>
            {
                isMelee = false;
                canMove = true;
                if (!stingers)
                {
                    if (lastMeleeAnim == 1)
                    {
                        rightFootIK.stopHandMovement = false;
                    }
                    else if (lastMeleeAnim == 0)
                    {
                        leftFootIK.stopHandMovement = false;
                    }
                }
                ResetAnimationsMovement();
            });
        }

        public void DamageTarget(float damage)
        {
            if (currentTarget != null)
            {
                if (currentTarget.TryGetComponent(out GNPC targetNpc))
                {
                    targetNpc.TakeDamage(damage, "Hunter");
                }
                else if (currentTarget.root == GlobalGorillaTransform.root)
                {
                    GTHealth.Instance.Damage(damage, GTHealth.DamageType.Slash, "Hunter");
                }
            }
        }

        /*bool CNPC_Hunter::ShouldCharge( const Vector &startPos, const Vector &endPos, bool useTime, bool bCheckForCancel )
{
	// Must have a target
	if ( !GetEnemy() )
		return false;

	// Don't check the distance once we start charging
	if ( !bCheckForCancel && !hunter_charge_test.GetBool() )
	{
		float distance = ( startPos.AsVector2D() - endPos.AsVector2D() ).LengthSqr();

		// Must be within our tolerance range
		if ( ( distance < Square(HUNTER_CHARGE_MIN) ) || ( distance > Square(HUNTER_CHARGE_MAX) ) )
			return false;
	}

	// FIXME: We'd like to exclude small physics objects from this check!

	// We only need to hit the endpos with the edge of our bounding box
	Vector vecDir = endPos - startPos;
	VectorNormalize( vecDir );
	float flWidth = WorldAlignSize().x * 0.5;
	Vector vecTargetPos = endPos - (vecDir * flWidth);

	// See if we can directly move there
	AIMoveTrace_t moveTrace;
	GetMoveProbe()->MoveLimit( NAV_GROUND, startPos, vecTargetPos, MASK_NPCSOLID_BRUSHONLY, GetEnemy(), &moveTrace );
	
	// Draw the probe
	if ( g_debug_hunter_charge.GetInt() == 1 )
	{
		Vector	enemyDir	= (vecTargetPos - startPos);
		float	enemyDist	= VectorNormalize( enemyDir );

		NDebugOverlay::BoxDirection( startPos, GetHullMins(), GetHullMaxs() + Vector(enemyDist,0,0), enemyDir, 0, 255, 0, 8, 1.0f );
	}

	// If we're not blocked, charge
	if ( IsMoveBlocked( moveTrace ) )
	{
		// Don't allow it if it's too close to us
		if ( UTIL_DistApprox( WorldSpaceCenter(), moveTrace.vEndPosition ) < HUNTER_CHARGE_MIN )
			return false;

		// Allow some special cases to not block us
		if ( moveTrace.pObstruction != NULL )
		{
			// If we've hit the world, see if it's a cliff
			if ( moveTrace.pObstruction == GetContainingEntity( INDEXENT(0) ) )
			{	
				// Can't be too far above/below the target
				if ( fabs( moveTrace.vEndPosition.z - vecTargetPos.z ) > StepHeight() )
					return false;

				// Allow it if we got pretty close
				if ( UTIL_DistApprox( moveTrace.vEndPosition, vecTargetPos ) < 64 )
					return true;
			}

			// Hit things that will take damage
			if ( moveTrace.pObstruction->m_takedamage != DAMAGE_NO )
				return true;

			// Hit things that will move
			if ( moveTrace.pObstruction->GetMoveType() == MOVETYPE_VPHYSICS )
				return true;
		}

		return false;
	}

	float zDelta = endPos.z - moveTrace.vEndPosition.z;
	if ( fabsf(zDelta) > GetHullHeight() * 0.7)
	{
		return false;
	}

	return true;
}

        */

        public bool ShouldCharge(Vector3 startPos, Vector3 endPos, bool useTime, bool checkForCancel)
        {
            if (currentTarget == null) return false;
            if(!canMove) return false;
            if (useTime && Time.time - lastChargeTime < 6f) return false; // cooldown between charges
            if (useTime && Time.time - lastAttemptedFlankTime < FlankCooldown) return false; // cooldown between flank attempts
            if (isFlanking) return false; // if we're already flanking, dont charge, we want to finish the flank first
            if(isPlanted) return false; // if we're planted, dont charge, we want to finish the plant first
            if (checkForCancel && isCharging)
            {
                float distanceSqr = (startPos - endPos).sqrMagnitude;
                if (distanceSqr < 2.25f || distanceSqr > 400f) // 1.5^2 and 20^2
                    return false;
            }
            Vector3 dir = (endPos - startPos).normalized;
            float width = 0.75f; // half of our width
            Vector3 targetPos = endPos - dir * width;
            Vector3 halfExtents = new Vector3(0.75f, 0.75f, 0.75f); // Approximate Hunter hull
            if (Physics.BoxCast(startPos, halfExtents, (targetPos - startPos).normalized, out RaycastHit hit2, Quaternion.identity, Vector3.Distance(startPos, targetPos), groundLayer))
            {
                if (hit2.transform != currentTarget && hit2.transform.GetComponent<Rigidbody>() == null && hit2.transform.root != currentTarget.root)
                {
                    return false; 
                }
            }
            // raycast to see if we can move directly there
            if (Physics.Raycast(startPos, (targetPos - startPos).normalized, out RaycastHit hit, Vector3.Distance(startPos, targetPos), groundLayer))
            {
                // If we hit something, check if it's close enough to the target position to still allow charging
                if ((hit.point - targetPos).sqrMagnitude < 4f) // within 2 units
                    return true;
                // Otherwise, if we hit something that can take damage or is physics, allow charging
                if (hit.transform.TryGetComponent(out GNPC npc))
                    return true;
                if (hit.transform.GetComponent<Rigidbody>() != null)
                    return true;
                return false;
            }
            return true; // no obstruction, can charge
        }

        public bool chargeIntro = false;
        public Vector3 chargeTargetPosition;
        public void ChargeAtTarget()
        {
            if (currentTarget == null) return;
            canMove = true;
            isCharging = true;
            chargeIntro = true;
            chargeTargetPosition = transform.position;
            LookAt(targetLookat, 1);
            animator.CrossFade("ChargeStart", 0.2f);
            agent.SetDestination(transform.position);
            agent.velocity = Vector3.zero;
            PlayClips(PreCharge);

            this.DelayedAction(2.01f, () =>
            {
                StartCoroutine(HandleCharge());
            });
        }

        public IEnumerator HandleCharge()
        {
            float chargeDuration = 8f;
            float chargeSpeed = 8f;
            float chargeRange = 20f;
            float startTime = Time.time;
            bool hitSomething = false;
            bool hitTarget = false;
            bool exceededRange = false;
            chargeIntro = false;

            Vector3 startPos = transform.position;
            Vector3 dir = (currentTarget.position - transform.position).normalized;
            dir.y = 0;

            animator.CrossFade("Charging", 0.2f);
            followPathType = FollowPathType.HandledElsewhere;
            while (Time.time - startTime < chargeDuration && !hitSomething)
            {
                if (currentTarget == null)
                    break;
                followPathType = FollowPathType.HandledElsewhere;
                // Move forward
                //transform.position += dir * chargeSpeed * Time.deltaTime;
                // lets use our agent's velocity stuff
                agent.Move(dir * chargeSpeed * Time.deltaTime);

                // look at the target and make the dir go with
                Vector3 toTarget = targetLookat - transform.position;
                toTarget.y = 0;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    //dir = toTarget.normalized;
                    // smooth the dir 0.8 times the turnSpeed
                    float targetDir = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
                    float currentDir = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                    float delta = Mathf.DeltaAngle(currentDir, targetDir);
                    float maxStep = turnSpeed * 0.65f * Time.deltaTime * 100f;
                    float step = Mathf.Clamp(delta, -maxStep, maxStep);
                    float newDir = currentDir + step;
                    dir = new Vector3(Mathf.Sin(newDir * Mathf.Deg2Rad), 0, Mathf.Cos(newDir * Mathf.Deg2Rad)).normalized;
                    LookAt(targetLookat, 1, turnSpeed * 0.65f);
                }

                // Check for direct collision with target
                if (Vector3.Distance(transform.position, currentTarget.position) < 1.2f)
                {
                    DamageTarget(75f);
                    if(currentTarget.root == GlobalGorillaTransform.root)
                    {
                        GTHealth.Instance.Knockback(transform.position, 5f, Vector3.Distance(transform.position, GlobalGorillaTransform.position));
                    }
                    hitSomething = true;
                    hitTarget = true;
                    break;
                }

                // If passed the target, slide
                if (Vector3.Dot(transform.forward, toTarget) < 0.2f) 
                {
                    exceededRange = true;
                    break;
                }

                // Raycast ahead for obstacles
                Vector3 rayOrigin = transform.position + new Vector3(0, 1.5f, 0);
                float rayDistance = 1.5f;
                if (Physics.Raycast(rayOrigin, dir, out RaycastHit hit, rayDistance, groundLayer))
                {
                    if (hit.transform != currentTarget && hit.transform.root != currentTarget.root)
                    {
                        if (hit.transform.TryGetComponent(out GNPC npc))
                        {
                            npc.TakeDamage(75f, "Hunter");
                        }
                        hitSomething = true;
                        break;
                    }
                }

                // TraceHull(Vector3 start, Vector3 end, Vector3 halfExtents, out RaycastHit hitInfo, LayerMask layerMask)
               /* if (TraceHull(startPos, transform.position, new Vector3(0.75f, 0.75f, 0.75f), out RaycastHit hullHit, groundLayer))
                {
                    if (hullHit.transform != currentTarget && hullHit.transform.root != currentTarget.root)
                    {
                        if (hullHit.transform.TryGetComponent(out GNPC npc))
                        {
                            npc.TakeDamage(75f);
                        }
                        hitSomething = true;
                        break;
                    }
                }*/

                yield return null;
            }

            float startChargeEndTime = Time.time;
            float timeToWaitTilReset = 0f;
            Vector3 theYeah;
            if (hitTarget)
            {
                PlayClips(ChargeHitEnemy);
            }
            else if (hitSomething)
            {
                PlayClips(ChargeHitWorld);
                animator.CrossFade("ChargeCrash", 0.1f);
                agent.velocity = Vector3.zero;
                transform.position = transform.position;
                timeToWaitTilReset = 2.22f;
                theYeah = transform.position;
                while(Time.time - startChargeEndTime < timeToWaitTilReset)
                {
                    agent.Warp(theYeah);    
                    yield return null;
                }
            }
            else if (exceededRange)
            {
                animator.CrossFade("ChargeMissSlide", 0.1f);
                Vector3 slideDir = dir;
                float slideTime = 1.05f;
                float slideSpeed = chargeSpeed;
                float slideStart = Time.time;
                timeToWaitTilReset = slideTime;
                while (Time.time - slideStart < slideTime)
                {
                    transform.position += slideDir * slideSpeed * Time.deltaTime;
                    // get slower, calculate the percentage of slide completed and use that to set speed
                    float t = (Time.time - slideStart) / slideTime;
                    slideSpeed = Mathf.Lerp(chargeSpeed, 0, t);
                    yield return null;
                }
                isCharging = false;
                followPathType = FollowPathType.LookAtTarget;
                ResetAnimationsMovement();
            }

            if(!exceededRange)
            {
                this.DelayedAction(timeToWaitTilReset, () =>
                {
                    if (hitSomething)
                    {
                        transform.FindBone("MiniStrider.body_joint").transform.position = Vector3.zero;
                    }
                    isCharging = false;
                    followPathType = FollowPathType.LookAtTarget;
                    ResetAnimationsMovement();
                });
            }
        }

        public void OnGUI()
        {
            return;
            if (GUILayout.Button("Set Target To GlobalGorillaTransform"))
            {
                currentTarget = GlobalGorillaTransform;
            }
            if (GUILayout.Button("Go To Player"))
            {
                if (currentTarget != null)
                    SetDestination(currentTarget.position, MoveType.Default, FollowPathType.LookAtTarget);
            }
            if (GUILayout.Button("Go To Player Canter"))
            {
                if (currentTarget != null)
                    SetDestination(currentTarget.position, MoveType.Canter, FollowPathType.LookAtTarget);
            }
            if (GUILayout.Button("Go To Player Prowl"))
            {
                if (currentTarget != null)
                    SetDestination(currentTarget.position, MoveType.Prowl, FollowPathType.LookAtTarget);
            }
            if (GUILayout.Button("Plant And Shoot At Player"))
            {
                if (currentTarget != null)
                {
                    targetLookat = currentTarget.position + new Vector3(0, -1.15f, 0);
                    Plant();
                }
            }
            if (GUILayout.Button("Shoot At Player"))
            {
                if (currentTarget != null)
                {
                    Quaternion direction = Quaternion.LookRotation((targetLookat - transform.position).normalized);
                    ShootBothFlechettes(direction);
                }
            }
            if (GUILayout.Button("Melee Player"))
            {
                if (currentTarget != null)
                {
                    MeleeTarget(false);
                }
            }
            if (GUILayout.Button("Melee Stinger Player"))
            {
                if (currentTarget != null)
                {
                    MeleeTarget(true);
                }
            }
            if (GUILayout.Button("Charge At Player"))
            {
                if (currentTarget != null)
                {
                    ChargeAtTarget();
                }
            }
            if (GUILayout.Button("Clear Target"))
            {
                currentTarget = null;
            }
            WalkSpeed = GUILayout.HorizontalSlider(WalkSpeed, 0f, 10f);
            ProwlSpeed = GUILayout.HorizontalSlider(ProwlSpeed, 0f, 10f);
            CanterSpeed = GUILayout.HorizontalSlider(CanterSpeed, 0f, 10f);
            isShooting = GUILayout.Toggle(isShooting, "Is Shooting");
            GUILayout.Label($"Walk Speed: {WalkSpeed}");
            GUILayout.Label($"Prowl Speed: {ProwlSpeed}");
            GUILayout.Label($"Canter Speed: {CanterSpeed}");
            GUILayout.Label($"Current Target: {(currentTarget != null ? currentTarget.name : "None")}");
        }

        public void PlayClips(params AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return;
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null) return;
            if (audioSource == null) return;
            audioSource.PlayOneShot(clip);
        }

        public void PlayClip(AudioClip clip)
        {
            if (clip == null) return;
            if (audioSource == null) return;
            audioSource.PlayOneShot(clip);
        }

        public float lastPathCheck = 0f;
        public float pathCheckInterval = 0.15f;

        public void SetDestination(Vector3 destination, MoveType moveType = MoveType.Default, FollowPathType followPathType = FollowPathType.LookAtTarget)
        {
            if (!canMove)
                return;

            Vector3 targe = destination;
            // use a navmesh thingy so we get the closest point instead of just setting it and having them get stuck on walls and stuff
            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, int.MaxValue, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                targe = hit.position;
            }
            else
            {
                agent.SetDestination(destination);
                targe = destination;
            }

            if (this.moveType == moveType && this.followPathType == followPathType)
            {
                return;
            }

            if (moveType != this.moveType)
            {
                switch (moveType)
                {
                    case MoveType.Default:
                        SetDefaultWalk();
                        break;

                    case MoveType.Prowl:
                        SetProwl();
                        break;

                    case MoveType.Canter:
                        SetCanter();
                        break;

                    default:
                        break;
                }
            }

            if (moveType != this.moveType)
            {
                this.moveType = moveType;
            }
            if (followPathType != this.followPathType)
            {
                this.followPathType = followPathType;
            }
        }

        public void SetDefaultWalk()
        { animator.CrossFade("Locomotion", 0.2f); agent.speed = WalkSpeed; }

        public void SetProwl()
        { animator.CrossFade("Prowl", 0.2f); agent.speed = ProwlSpeed; }

        public void SetCanter()
        { animator.CrossFade("Canter", 0.2f); agent.speed = CanterSpeed; }

        public void ShootBothFlechettes(Quaternion direction)
        {
            ShootFlechette(true, direction);
            this.DelayedAction(shootDelay, () => ShootFlechette(false, direction));
        }

        public void ShootFlechette(bool top, Quaternion direction)
        {
            ParticleSystem muzzle = top ? flechetteMuzzleTop : flechetteMuzzleBottom;
            Transform flechette = top ? flechetteTop : flechetteBottom;
            Vector3 basePos = flechette.position;

            Vector3 directionVector = direction * Vector3.forward;
            ShootLibrary.Instance.FireShot(BulletType.HunterFlechette, basePos, basePos + directionVector * 100f, this.transform, (v, h, s) => { }, 1f, new() { this.transform });
            muzzle.Play();

            PlayClip(FireMinigun);
        }

        public bool CanConeSee(Transform target)
        {
            if (target == null) return false;
            Vector3 toTarget = (target.position - centreOfBoundries).normalized;
            float forwardDot = Vector3.Dot(transform.forward, toTarget);
            float angleToTarget = Mathf.Acos(forwardDot) * Mathf.Rad2Deg;
            return angleToTarget <= 30f; // 60 degree cone (30 degrees on either side)
        }

        public bool CanSee(Transform target)
        {
            if (target == null) return false;

            Vector3 targetPos = target.position;
            Vector3[] origins = new Vector3[]
            {
        centreOfBoundries,
        flechetteTop != null ? flechetteTop.position : centreOfBoundries,
        flechetteBottom != null ? flechetteBottom.position : centreOfBoundries
            };

            bool didHit = false;

            for (int i = 1; i < origins.Length; i++)
            {
                Vector3 origin = origins[i];
                Vector3 dir = (targetPos - origin).normalized;
                float rayDist = Vector3.Distance(origin, targetPos);

                if (Physics.Raycast(origin, dir, out RaycastHit hit, rayDist, groundLayer))
                {
                    if (hit.transform.root == target.root)
                    {
                        didHit = true;
                        break;
                    }
                }
                else
                {
                    didHit = true;
                    break;
                }
            }

            return didHit;
        }

        public float eyeLookAtSmoothing = 5f;

        public void LookAt(Vector3 position, int type, float turnSpeed = 0f)
        {
            float finalTurn = turnSpeed > 0f ? turnSpeed : this.turnSpeed;
            switch (type)
            {
                case 0: // eyes
                    // forsome reason it likes to have an offset 90 to the left of the transform, so lets add an offset
                    Quaternion offset = Quaternion.Euler(0, 90f, 0);
                    eyeTop.rotation = Quaternion.Slerp(eyeTop.rotation, Quaternion.LookRotation(position - eyeTop.position) * offset, Time.deltaTime * eyeLookAtSmoothing);
                    eyeBottom.rotation = Quaternion.Slerp(eyeBottom.rotation, Quaternion.LookRotation(position - eyeBottom.position) * offset, Time.deltaTime * eyeLookAtSmoothing);
                    break;

                case 1: // body
                    base.LookAt(position, finalTurn);
                    break;

                case 2: // both
                    LookAt(position, 0, finalTurn);
                    LookAt(position, 1, finalTurn);
                    break;

                case 3: // chest
                    // same smoothing as eyes, but limits up and down to -27 - 27 X (flipped, up is negative), Y and Z dont need to be limited
                    // calculate toTarget from the body instead of the chest.
                    Vector3 toTarget = position - transform.position;
                    float distance = toTarget.magnitude;
                    Vector3 dir = toTarget.normalized;
                    float forwardDot = Vector3.Dot(transform.forward, dir);
                    float angleToTarget = Mathf.Acos(forwardDot) * Mathf.Rad2Deg;
                    float clampedAngle = Mathf.Clamp(angleToTarget, -27f, 27f);
                    Quaternion targetRotation = Quaternion.LookRotation(dir) * Quaternion.Euler(clampedAngle, 0, 0);
                    ChestTransform.rotation = Quaternion.Slerp(ChestTransform.rotation, targetRotation, Time.deltaTime * eyeLookAtSmoothing);
                    break;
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
                var npcs = Plugin.EmulateFindGNPC();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead) continue;
                if (npc.NpcClass != "Combine")
                    sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        public Vector3 that;
        private IEnumerator PlayWarningAndSetTarget(Transform target)
        {
            isWarning = true;
            currentTarget = target;
            lastKnownTargetPosition = target.position;
            currentState = State.Hunt;
            that = transform.position;
            animator.CrossFade("Angry", 0.1f);
            PlayClips(FoundEnemyAck);
            yield return new WaitForSeconds(0.07f);
            hindFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = true;
            hindFootIK.initialRotation = transform.forward;
            hindFootIK.initalFootPositionGlobal = hindFootIK.footTarget.position;
            leftFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = true;
            leftFootIK.initialRotation = transform.forward;
            leftFootIK.initalFootPositionGlobal = leftFootIK.footTarget.position;
            rightFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = true;
            rightFootIK.initalFootPositionGlobal = rightFootIK.footTarget.position;
            rightFootIK.initialRotation = transform.forward;

            yield return new WaitForSeconds(2.08f - 0.07f);

            SetCanter();          

            hindFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = false;
            leftFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = false;
            rightFootIK.FreezeUnlessBaseHuntersHeadsForwardDotIsTooFarFromWhenWeStartedFreezing = false;

            isWarning = false;
        }

        public void LateUpdate()
        {
            if(isWarning)
            {
                agent.Warp(that);
                // look at target
                LookAt(targetLookat, 2);
            }
            if(chargeIntro)
            {
                agent.Warp(chargeTargetPosition);
            }

            if(!shouldBleed && currentHealth == maxHealth / 2 && BleedingParticle != null)
            {
                shouldBleed = true;
                BleedingParticle.Play();
            }
        }


        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime) return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistanceSqr = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr > detectionRangeSqr) continue;
                if (!CanSee(target)) continue;

                if (distSqr < closestDistanceSqr)
                {
                    closestDistanceSqr = distSqr;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget == null)
                {
                    if (warningCoroutine != null)
                        StopCoroutine(warningCoroutine);
                    warningCoroutine = StartCoroutine(PlayWarningAndSetTarget(bestTarget));
                }
                else if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;
                    currentState = State.Hunt;
                }
                lastKnownTargetPosition = bestTarget.position;
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                }
            }
        }

        public float lastIdleSound = 0f;
        public float randomIdleInterval = 5f;
        private List<Hunter> currentPack = new List<Hunter>();
        private float packDetectionRadius = 12f;
        private void UpdatePack()
        {
            if (IsEscorting)
            {
                currentPack.Clear();
                return;
            }
            var allHunters = cachedNPCs
                .Where(npc => npc is Hunter && !npc.IsDead)
                .Cast<Hunter>()
                .Where(h => h != null && h.transform != null);

            currentPack = allHunters
                .Where(h => h.EscortTarget == null && (h.transform.position - transform.position).sqrMagnitude < packDetectionRadius * packDetectionRadius)
                .ToList();

            if (!currentPack.Contains(this))
                currentPack.Add(this);
        }

        protected override void Think()
        {
            if (isDead) return;

            UpdatePack();
            if (everSawTarget && currentTarget == null)
            {
                everSawTarget = false;
            }

            UpdateGlobalTargetCache();
            UpdateTargetDetection();

            if(currentState != State.Hunt && currentState != State.Dead)
            {
                if (Time.time - lastIdleSound > randomIdleInterval)
                {
                    PlayClips(Idle);
                    randomIdleInterval = UnityEngine.Random.Range(4f, 7f);
                    lastIdleSound = Time.time;
                }
            }

            switch(moveType)
            {
                case MoveType.Default:
                    agent.speed = WalkSpeed;
                    break;
                case MoveType.Prowl:
                    agent.speed = ProwlSpeed;
                    break;
                case MoveType.Canter:
                    agent.speed = CanterSpeed;
                    break;
                default:
                    break;
            }

            switch (currentState)
            {
                case State.Idle:
                    if (agent != null)
                    {
                        // if we're 2 units away from our destination, get a new one, otherwise we might get stuck on walls and stuff
                        if (agent.remainingDistance < 2f)
                            // get random navmesh position
                            if (NavMesh.SamplePosition(transform.position + UnityEngine.Random.insideUnitSphere * 10f, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                            {
                                SetDestination(hit.position, MoveType.Default, FollowPathType.LookAtDestination);
                            }
                    }
                    break;

                case State.Patrol:
                    if (agent != null)
                    {
                        // if we're 2 units away from our destination, get a new one, otherwise we might get stuck on walls and stuff
                        if (agent.remainingDistance < 2f)
                            // get random navmesh position
                            if (NavMesh.SamplePosition(transform.position + UnityEngine.Random.insideUnitSphere * 10f, out NavMeshHit hit, 10f, NavMesh.AllAreas))
                            {
                                SetDestination(hit.position, MoveType.Prowl, FollowPathType.LookAtDestination);
                            }
                    }
                    break;

                case State.Hunt:
                    HandleHunt();
                    break;
            }
            HunterSquad.DistributeFreeHunters();
            HandleEscort();
            CheckBreakEscort();
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                currentState = parsedState;
            }
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    agent.SetDestination(transform.position);
                    break;
            }
        }

        public bool everSawTarget = false;
        public float lastSawTarget = 0f;
        public float timeToStartScanning = 25;
        public float lastScanSound = 0f;
        public float randomScanInterval = 5f;
        public float lastCheckedForStrider = 0f;
        public bool isDefendingStrider = false;
        public SomethingThatsAgainstStriders currentStriderThreat = null;
        private float lastPlantShootTime = -100f;
        private float plantShootCooldown = 6.7f; // 67 mangoes boii
        public int maxPlantShots = 4;
        public int currentPlantShots = 0;
        public float burstCooldown = 1.5f;
        private float lastBurstTime = 0f;
        private int shotsInBurst = 0;
        public int maxShotsPerBurst = 3;

        public float lastChargeTime = -100f;
        public float chargeCooldown = 10f;

        public void HandleHunt()
        {
            if (currentTarget == null) return;

            // priority is currentStriderThreat if we can see it
            if (currentStriderThreat != null)
            {
                if (CanSee(currentStriderThreat.transform))
                {
                    // lets shoot it, no warning.
                    targetLookat = currentStriderThreat.transform.position;
                    Plant();
                }
                else
                {
                    currentStriderThreat = null;
                    isDefendingStrider = false;
                }
                return;
            }

            if (!everSawTarget && !CanSee(currentTarget))
            {
                if (Time.time - lastScanSound > randomScanInterval)
                {
                    PlayClips(Scan);
                    randomScanInterval = UnityEngine.Random.Range(4f, 7f);
                    lastScanSound = Time.time;
                }
                // patrol
                if (agent != null)
                {
                    // actually, lets prowl walk towards the target, we know where our prey are, we're just teasing them.
                    SetDestination(currentTarget.position, MoveType.Prowl, FollowPathType.LookAtTarget);
                }
            }

            if (!everSawTarget && CanSee(currentTarget))
            {
                everSawTarget = true;
                lastSawTarget = Time.time;
            }
            else
            {
                if (everSawTarget && Time.time - lastSawTarget > timeToStartScanning)
                {
                    everSawTarget = false; // reset so we can play the scan clip again if we lose and then find the target again
                }
            }


            if (everSawTarget && !CanSee(currentTarget) && !isPlanted && !isMelee && !isFlanking && !isCharging)
            {
                // canter towards target
                if (agent != null)
                {
                    SetDestination(currentTarget.position, MoveType.Canter, FollowPathType.LookAtTarget);
                }
                return;
            }

            float distance = Vector3.Distance(transform.position, currentTarget.position);

            // if they have a SomethingThatsAgainstStriders component near them (any gameobject with it in a 4 unit radius) lets try to defend our striders
            if(Time.time - lastCheckedForStrider > 3f)
            {
                lastCheckedForStrider = Time.time;
                Collider[] colliders = Physics.OverlapSphere(transform.position, 8f, groundLayer);
                foreach (var col in colliders)
                {
                    if (col.GetComponent<SomethingThatsAgainstStriders>() != null && col.GetComponent<SomethingThatsAgainstStriders>().inUse)
                    {
                        PlayClips(DefendStrider);
                        isDefendingStrider = true;
                        currentStriderThreat = col.GetComponent<SomethingThatsAgainstStriders>();
                        break;
                    }
                }
            }

            if(isTargetingADoor)
            {
                if(currentTargetDoor != null)
                {
                    if (currentTargetDoor.isOpen)
                    {
                        isTargetingADoor = false;
                        currentTargetDoor = null;
                    }
                    else
                    {
                        SetDestination(currentTargetDoor.transform.position, MoveType.DontChange, FollowPathType.LookAtTarget);
                        return;
                    }
                }
                else
                {
                    isTargetingADoor = false;
                }
            }

            if (isPlanted)
                return;

            if (isMelee)
                return;

            if (isFlanking)
            {
                if (Time.time - flankStartTime < flankDuration && (transform.position - flankTargetPosition).sqrMagnitude > 0.4f)
                {
                    SetDestination(flankTargetPosition, MoveType.Canter, FollowPathType.LookAtTarget);
                    if ((transform.position - flankTargetPosition).magnitude < 1.2f)
                    {
                        isFlanking = false;
                        lastAttemptedFlankTime = Time.time;
                    }
                    return;
                }
                else
                {
                    isFlanking = false;
                    lastAttemptedFlankTime = Time.time;
                }
            }

            // if (isCharging)
            // return;

            ///  if (CanChargeEnemy(distance))
            /// {
            ///     ChargeAtTarget();
            ///    currentPlantShots = maxPlantShots; // set plant shots to max so they dont start planting immediately after charging
            //    return;
            ///}
            if (isWarning) return;

            bool canMelee = distance < 1.4f && canMove && !isMelee;
            if (canMelee)
            {
                MeleeTarget(currentTarget.GetComponent<GNPC>() != null);
                return;
            }

            if(ShouldCharge(centreOfBoundries, currentTarget.position, false, false) && Time.time - lastChargeTime > chargeCooldown && CanSee(currentTarget))
            {
                ChargeAtTarget();
                lastChargeTime = Time.time;
                chargeCooldown = UnityEngine.Random.Range(8f, 60f);
                return;
            }

            if (distance < loseTargetRange && distance < 30f && distance > 1.6f && CanSee(currentTarget) && !isCharging)
            {
                // Only allow plant shooting if under the max allowed shots
                if (currentPlantShots < maxPlantShots)
                {
                    if (!isPlanted && !isShooting)
                    {
                        Plant();
                        currentPlantShots++;
                        if (currentPlantShots == 1)
                        {
                            maxPlantShots = Random.Range(2, 7); 
                        }
                    }
                    return;
                }
                else
                {
                    if (canMove)
                    {
                        if (ShouldFlank())
                        {
                            if (!isFlanking)
                            {
                                TryStartFlank();
                                return;
                            }
                        }

                        SetDestination(currentTarget.position, MoveType.Canter, FollowPathType.LookAtTarget);
                    }

                    // Reset plant shots after a cooldown
                    if (Time.time - lastPlantShootTime > plantShootCooldown)
                    {
                        currentPlantShots = 0;
                    }
                    return;
                }
            }
        }


        private bool ShouldFlank()
        {
            if (Time.time - lastAttemptedFlankTime < FlankCooldown)
                return false;

            int hunterCount = 0;
            var allNPCs = cachedNPCs.Where(npc => npc is Hunter && !npc.IsDead).ToList();
            foreach (var npc in allNPCs)
            {
                if ((npc.transform.position - transform.position).sqrMagnitude < 40f * 40f)
                    hunterCount++;
            }
            return hunterCount > 1 && CanSee(currentTarget) && !isFlanking;
        }

        public override Color GetBloodColor()
        {
            return Color.white; // we look like sperm
        }

        private void TryStartFlank()
        {
            Vector3 enemyPos = currentTarget.position;
            Vector3 toHunter = (transform.position - enemyPos).normalized;
            Vector3 sideDir = Vector3.Cross(Vector3.up, toHunter);

            float side = (Random.value > 0.5f) ? 1f : -1f;
            float desiredRange = Mathf.Clamp(Vector3.Distance(transform.position, enemyPos), 10f, 18f);

            Vector3 bestFlank = Vector3.zero;
            float bestDist = -1f;
            for (int i = 0; i < 4; i++)
            {
                float angle = side * Random.Range(60f, 120f) + i * 30f;
                Vector3 flankDir = Quaternion.AngleAxis(angle, Vector3.up) * toHunter;
                Vector3 candidate = enemyPos + flankDir.normalized * desiredRange;

                float minDist = float.MaxValue;
                foreach (var h in currentPack)
                {
                    if (h == this) continue;
                    float d = (candidate - h.transform.position).sqrMagnitude;
                    if (d < minDist) minDist = d;
                }
                if (minDist > bestDist)
                {
                    bestDist = minDist;
                    bestFlank = candidate;
                }
            }

            NavMeshHit navHit;
            if (NavMesh.SamplePosition(bestFlank, out navHit, 3.5f, NavMesh.AllAreas))
                flankTargetPosition = navHit.position;
            else
                flankTargetPosition = bestFlank;

            isFlanking = true;
            flankStartTime = Time.time;
            lastAttemptedFlankTime = Time.time;

            SetDestination(flankTargetPosition, MoveType.Prowl, FollowPathType.LookAtTarget);

            PlayClips(FlankAnnounce);
        }


        private bool ShouldDodge()
        {
            return false;
        }

        private IEnumerator PerformDodge()
        {
            yield return null;
        }

        private bool CanChargeEnemy(float distance)
        {
            return !isCharging && distance > 5f && distance < 20f;
        }

        protected override void OnDie()
        {
            PlayClips(Death);
        }
        public enum StaggerDirection
        {
            E,
            S,
            N,
            W
        }
        public AnimationCurve staggerCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        public float staggerDistance = 0.8f;
        public float staggerDuration = 0.5f;

        public void Stagger(StaggerDirection dir)
        {
            if (isDead) return;
            Vector3 staggerDir = Vector3.zero;
            string name = dir.ToString();
            switch (dir)
            {
                case StaggerDirection.E:
                    staggerDir = transform.right;
                    break;
                case StaggerDirection.S:
                    staggerDir = -transform.forward;
                    break;
                case StaggerDirection.N:
                    staggerDir = transform.forward;
                    break;
                case StaggerDirection.W:
                    staggerDir = -transform.right;
                    break;
            }
            agent.velocity = Vector3.zero;
            animator.CrossFade("Stagger" + name, 0.1f);
            StartCoroutine(StaggerSplineRoutine(staggerDir));
        }

        private IEnumerator StaggerSplineRoutine(Vector3 direction)
        {
            float elapsed = 0f;
            Vector3 start = transform.position;
            Vector3 end = start + direction.normalized * staggerDistance;
            while (elapsed < staggerDuration)
            {
                float t = elapsed / staggerDuration;
                float curveT = staggerCurve.Evaluate(t);
                Vector3 newPos = Vector3.Lerp(start, end, curveT);
                agent.Warp(newPos);
                elapsed += Time.deltaTime;
                yield return null;
            }
            agent.Warp(end);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (damage > 30)
            {
                PlayClips(Pain);
            }
            animator.SetTrigger("Flinch");
            base.OnTakeDamage(damage);
        }
        public AnimationCurve jumpCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
        public float jumpDurationMultiplier = 1.4f; 
        public float jumpHeightMultiplier = 1.5f;

        public void JumpTo(Vector3 targetPosition, float maxUp = 2.5f, float maxDown = 3.0f, float maxDist = 8.0f)
        {
            if (!canMove || isCharging || isPlanted) return;

            var moveTrace = agent.JumpMoveLimit(transform.position, targetPosition, groundLayer, null, maxUp, maxDown, maxDist);
            if (moveTrace.fStatus != 0)
            {
                return;
            }

            StartCoroutine(JumpCurveRoutine(transform.position, targetPosition, moveTrace.vJumpVelocity));
        }
        public bool isJumping;
        private IEnumerator JumpCurveRoutine(Vector3 start, Vector3 end, Vector3 initialVelocity)
        {
            float gravity = Mathf.Abs(Physics.gravity.y);
            float time = 0f;
            float duration = GetJumpDuration(start, end, initialVelocity, gravity);

            // Make the jump slower and higher
            duration *= jumpDurationMultiplier;
            initialVelocity.y *= jumpHeightMultiplier;

            agent.enabled = false;
            isJumping = true;
            bool didHalfway = false;
            animator.CrossFade("Jump", 0.1f);

            while (time < duration)
            {
                float t = time / duration;
                Vector3 horizontal = Vector3.Lerp(start, end, t);

                float curveValue = jumpCurve.Evaluate(t);
                float vertical = Mathf.Lerp(start.y, end.y, t) + curveValue * initialVelocity.y;

                transform.position = new Vector3(horizontal.x, vertical, horizontal.z);
                LookAt(end, 2, 10f);

                if (t > 0.5f && !didHalfway)
                {
                    animator.CrossFade("JumpLand", 0.1f);
                    animator.speed = 0f;
                    didHalfway = true;
                }

                time += Time.deltaTime;
                yield return null;
            }

            animator.speed = 1f;
            transform.position = end;
            agent.enabled = true;
            agent.Warp(end);
            isJumping = false;

            animator.CrossFade("JumpLand", 0.1f);
        }
        private float GetJumpDuration(Vector3 start, Vector3 end, Vector3 velocity, float gravity)
        {
            Vector3 horizontal = new Vector3(velocity.x, 0, velocity.z);
            float distance = new Vector2(end.x - start.x, end.z - start.z).magnitude;
            float speed = new Vector2(horizontal.x, horizontal.z).magnitude;
            float tHorz = speed > 0.01f ? distance / speed : 0f;

            float y0 = start.y;
            float vy = velocity.y;
            float y1 = end.y;
            float a = -0.5f * gravity;
            float b = vy;
            float c = y0 - y1;
            float discriminant = b * b - 4 * a * c;
            float tVert = 0f;
            if (discriminant >= 0)
            {
                float sqrtDisc = Mathf.Sqrt(discriminant);
                float t1 = (-b + sqrtDisc) / (2 * a);
                float t2 = (-b - sqrtDisc) / (2 * a);
                tVert = Mathf.Max(t1, t2, 0f);
            }

            return Mathf.Max(tHorz, tVert, 0.1f);
        }

        public override void HandleHint(Hint hint)
        {
            base.HandleHint(hint);
            switch(hint.hintType)
            {
                case Hint.Hint_e.HINT_HUNTER_DESTROYDOOR:
                    // we wont use this anymore, but this wouldve been used for telling the hunter to destroy a door at a specific location.
                    // this will be replaced with just a check when setting a destination for every corner, and if a door intercepts, target it.
                    break;
            }
        }

        public bool isTargetingADoor = false;
        public Door currentTargetDoor = null;

        public void TargetDoor(Door door)
        {
            if (door != null)
            {
                if(door.isOpen) return;
                isTargetingADoor = true;
                currentTargetDoor = door;
                SetDestination(door.transform.position, MoveType.DontChange, FollowPathType.LookAtDestination);
            }
        }

        public void DestroyDoor(Door door)
        {
            if (door != null)
            {
                canMove = false;
                animator.CrossFade("MeleeStings", 0.2f);
                agent.SetDestination(transform.position);
                bool stingers = Random.value > 0.5f;
                string randomAnimName = lastMeleeAnim == 0 ? "MeleeRight" : "MeleeLeft";
                string animName = stingers ? "MeleeStings" : randomAnimName;
                lastMeleeAnim = 1 - lastMeleeAnim; // alternate between 0 and 1
                animator.CrossFade(animName, 0.1f);
                PlayClips(MeleeAnnounce);

                if (!stingers)
                {
                    if (lastMeleeAnim == 1)
                    {
                        rightFootIK.stopHandMovement = true;
                    }
                    else if (lastMeleeAnim == 0)
                    {
                        leftFootIK.stopHandMovement = true;
                    }
                }

                // when we actually hit
                this.DelayedAction(0.56f, () =>
                {
                    HunterFootIK StoppedIK = lastMeleeAnim == 1 ? rightFootIK : leftFootIK;
                    if (door.DoorBounds.ClosestPoint(transform.position).isCloseTo(transform.position, 1.4f))
                    {
                        PlayClips(MeleeHit);
                        PlayClips(TackleHit);
                        Vector3 hitVel = transform.forward;
                        Vector3 hitPoint = stingers ? door.DoorBounds.center : door.DoorBounds.ClosestPoint(lastMeleeAnim == 1 ? rightFootIK.transform.position : leftFootIK.transform.position);
                        door.DestroyDoor(hitVel, hitPoint);
                    }
                });

                this.DelayedAction(stingers ? 2f : 1.10f, () =>
                {
                    isMelee = false;
                    if (!stingers)
                    {
                        if (lastMeleeAnim == 1)
                        {
                            rightFootIK.stopHandMovement = false;
                        }
                        else if (lastMeleeAnim == 0)
                        {
                            leftFootIK.stopHandMovement = false;
                        }
                    }
                    ResetAnimationsMovement();
                });
            }
        }

        public void SetEscortTarget(Strider strider)
        {
            if (strider != null)
            {
                EscortTarget = strider;
                HunterSquad.AddToSquad(this, strider);
                EscortReturnTime = 0f;
            }
            else
            {
                if (EscortTarget != null)
                    HunterSquad.RemoveFromSquad(this);
                EscortTarget = null;
            }
        }
        private void HandleEscort()
        {
            if (!IsEscorting) return;
            // if we have a current target, ignore the escort for now, we have bigger problems
            if (currentTarget != null)
            {
                currentState = State.Hunt;
                return;
            }

            float dist = Vector3.Distance(transform.position, EscortTarget.transform.position);
            if (dist > EscortDistance * 2)
            {
                EscortReturnTime = Time.time + EscortReturnDelay;
                SetEscortTarget(null);
                return;
            }

            Vector3 offset = Quaternion.Euler(0, (SquadIndex() * 120f) % 360, 0) * Vector3.forward * (EscortDistance * 0.8f);
            Vector3 targetPos = EscortTarget.transform.position + offset;
            SetDestination(targetPos, MoveType.Prowl, FollowPathType.LookAtDestination); // prowl more scary

            Collider[] threats = Physics.OverlapSphere(EscortTarget.transform.position, 10f); 
            foreach (var col in threats)
            {
                if (col.GetComponent<SomethingThatsAgainstStriders>() != null && col.GetComponent<SomethingThatsAgainstStriders>().inUse)
                {
                    currentStriderThreat = col.GetComponent<SomethingThatsAgainstStriders>();
                    currentState = State.Hunt;
                    PlayClips(DefendStrider);
                    return;
                }
            }
        }

        private int SquadIndex()
        {
            if (EscortTarget == null || !HunterSquad.Squads.ContainsKey(EscortTarget)) return 0;
            return HunterSquad.Squads[EscortTarget].IndexOf(this);
        }

        private void CheckBreakEscort()
        {
            if (EscortReturnTime > 0 && Time.time >= EscortReturnTime)
            {
                if (EscortTarget != null && EscortTarget.agent != null) 
                {
                    SetEscortTarget(EscortTarget);
                }
            }
        }

        public class HunterSquad
        {
            public static Dictionary<Strider, List<Hunter>> Squads = new Dictionary<Strider, List<Hunter>>();
            public static float LastDistributeTime = -100f;
            public static readonly float DistributeInterval = 2f;

            public static void AddToSquad(Hunter hunter, Strider strider)
            {
                if (!Squads.ContainsKey(strider))
                    Squads[strider] = new List<Hunter>();
                Squads[strider].Add(hunter);
            }

            public static void RemoveFromSquad(Hunter hunter)
            {
                foreach (var kvp in Squads)
                {
                    kvp.Value.Remove(hunter);
                    if (kvp.Value.Count == 0)
                        Squads.Remove(kvp.Key);
                }
            }

            public static List<Hunter> GetFreeHunters()
            {
                var allHunters = Plugin.EmulateFindGNPC().Where(npc => npc is Hunter).Cast<Hunter>().ToList();
                var free = new List<Hunter>();
                foreach (var h in allHunters)
                {
                    if (h.EscortTarget == null && !h.isDead)
                        free.Add(h);
                }
                return free;
            }

            public static void DistributeFreeHunters()
            {
                if (Time.time - LastDistributeTime < DistributeInterval) return;
                LastDistributeTime = Time.time;

                var freeHunters = GetFreeHunters();
                var availableStriders = Plugin.SpawnedGNPCs_GNPCType.Where(g => g is Strider).Cast<Strider>().Where(s => !s.IsDead).ToList();

                foreach (var strider in availableStriders)
                {
                    int needed = 3 - (Squads.ContainsKey(strider) ? Squads[strider].Count : 0);
                    for (int i = 0; i < Mathf.Min(needed, freeHunters.Count); i++)
                    {
                        freeHunters[i].SetEscortTarget(strider);
                        freeHunters.RemoveAt(i);
                    }
                }

                foreach (var h in freeHunters)
                {
                    h.SetEscortTarget(null); 
                }
            }
        }
    }
}