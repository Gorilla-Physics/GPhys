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
using static UnityEngine.GraphicsBuffer;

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

        public float WalkSpeed = 2f;
        public float CanterSpeed = 3.5f;
        public float ProwlSpeed = 1.7f;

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
            ProtectStrider,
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

        public bool isJumping = false;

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

        private Coroutine ledgeCheckCoroutine;

        public int volleySize = 8;
        public float firstFlechetteDelay = 0.5f;
        public float flechetteDelay = 0.1f;
        private int flechettesQueued = 0;
        private int clampedShotsInARow = 0;
        private float nextFlechetteTime = 0f;
        private bool missLeft = false;
        private Vector3 escortOffset = Vector3.zero;

        private bool mindControlPlanting = false;
        private bool mindControlPlantDebounce = false;
        private bool mindControlChargeDebounce = false;
        private bool mindControlJumpDebounce = false;
        private bool mindControlJumping = false;

        public bool isMiniStrider = false;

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

            if(isMiniStrider)
            {
                eyeTop = flechetteTop;
                eyeBottom = flechetteBottom;
            }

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
            leftFootIK.Setup(leftFootIK.footConstraint, groundLayer, this, transform.FindBone("MiniStrider.l_foot_bone"), new Vector3(0, isMiniStrider ? 0 : 0.028f, 0));
            rightFootIK.Setup(rightFootIK.footConstraint, groundLayer, this, transform.FindBone("MiniStrider.r_toe"), new Vector3(0, isMiniStrider ? 0 : 0.028f, 0));
            hindFootIK.Setup(hindFootIK.footConstraint, groundLayer, this, transform.FindBone("MiniStrider.bck_foot_bone"), new Vector3(0, isMiniStrider ? 0 : 0.0288f, 0));
            leftFootIK.animatorParameterName = "LeftFootDown";
            rightFootIK.animatorParameterName = "RightFootDown";
            hindFootIK.animatorParameterName = "HindFootDown";

            if (!isMiniStrider)
            {
                ChestTransform = transform.FindBone("ChestTarget").GetChild(0);
            }

            // snap to a navmesh point (closest)
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, int.MaxValue, NavMesh.AllAreas))
            {
                transform.position = hit.position;
                // get the agent on it so it doesnt whine about "the agent is not on a navmesh" and then just do nothing
                agent.Warp(hit.position);
            }

            if (!isMiniStrider)
            {
                Transform bleedTransform = transform.FindBone("BloodDripLoop");
                if (bleedTransform != null)
                {
                    BleedingParticle = bleedTransform.GetComponent<ParticleSystem>();
                }
            }

            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            StartThinking();

            cameraDistance = 12f;
            cameraHeight = 3f;

            fallbackTarget = new GameObject("HunterFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            this.RagdollCounterpart = !isMiniStrider ? Plugin.Instance.HunterCounterpart : PrecacheAsset<GameObject>("MiniStriderRagdoll_P");
            this.deathCreatesRagdoll = isMiniStrider ? true : false; // we handle the ragdoll ourselves so we can set the velocity and stuff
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
                Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
                float moveX = localVelocity.x / agent.speed;
                float moveZ = localVelocity.z / agent.speed;
                obj.GetComponentInChildren<Animator>().SetFloat("MoveX", moveX);
                obj.GetComponentInChildren<Animator>().SetFloat("MoveZ", moveZ);
                // play the clip at the same time as our animator
                obj.GetComponentInChildren<Animator>().Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, 0, animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
                // set the time to our animator
                obj.GetComponentInChildren<Animator>().playbackTime = animator.playbackTime;
                this.DelayedAction(0.01f, () =>
                {
                    obj.GetComponentInChildren<Animator>().enabled = false;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());
                Destroy(obj.GetComponent<NavMeshAgent>());
            };
            if (!isMiniStrider)
            {
                ledgeCheckCoroutine = StartCoroutine(LedgeCheckRoutine());
            }
        }

        public IEnumerator DeathAnim()
        {
            // stagger in any left or right direction, ragdoll.
            // S, SE, E, SW, W
            string[] randomDirs = new string[] { "S", "SE", "E", "SW", "W" };
            string randomDir = randomDirs[Random.Range(0, randomDirs.Length)];
            string animName = "DeathStagger" + randomDir;
            animator.CrossFade(animName, 0.1f);

            //yield return new WaitForSeconds(staggerDistance * 0.7f);
            // do the stagger dir but with its own thing

            Vector3 direction = Vector3.zero;
            switch (randomDir)
            {
                case "S":
                    direction = -transform.forward;
                    break;
                case "SE":
                    direction = (-transform.forward + transform.right).normalized;
                    break;
                case "E":
                    direction = transform.right;
                    break;
                case "SW":
                    direction = (-transform.forward - transform.right).normalized;
                    break;
                case "W":
                    direction = -transform.right;
                    break;
            }
            float elapsed = 0f;
            Vector3 start = transform.position;
            Vector3 end = start + direction.normalized * staggerDistance;
            while (elapsed < staggerDuration)
            {
                float t = elapsed / staggerDuration;
                float curveT = staggerCurve.Evaluate(t);
                Vector3 newPos = Vector3.Lerp(start, end, curveT);
                agent.Warp(newPos);
                canMove = false;
                elapsed += Time.deltaTime;
                yield return null;
            }
            // use the dir + the stagger distance to get a velocity vector, then pass it to the ragdoll
            Vector3 velocity = direction * staggerDistance;
            CreateRagdoll(velocity);
        }

        private IEnumerator LedgeCheckRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(0.5f);

                if (!canMove || isJumping || isCharging || isDead || isMelee || isPlanted || isWarning) continue;
                if (currentTarget == null) continue;

                if (transform.position.y < currentTarget.position.y) continue; 

                if (isShooting) continue;

                // make sure it isnt too close onto a plane for us and has to be a ledge jump
                // if the path is partial or invalid, we can try to jump over a ledge
                if (agent.path.status != NavMeshPathStatus.PathPartial || agent.path.status != NavMeshPathStatus.PathInvalid) continue;

                float distance = Random.Range(2f, 5f);
                Vector3 direction = Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward;

                TryLedgeJumpCheck(direction, distance);
            }
        }

        private void TryLedgeJumpCheck(Vector3 direction, float distance)
        {
            Vector3 startPos = transform.position + Vector3.up * 1f;
            Vector3 forwardEnd = startPos + direction * distance;

            // Check for wall in the way
            if (Physics.BoxCast(startPos, new Vector3(0.18f, 0.18f, 1f), direction, out RaycastHit hit, Quaternion.identity, distance, groundLayer))
                return;

            // Find ground below the forward end, allow a large drop
            if (Physics.Raycast(forwardEnd, Vector3.down, out RaycastHit groundHit, 64f, groundLayer))
            {
                float dropDist = startPos.y - groundHit.point.y;
                if (dropDist < -0.1f) return; 

                if (Physics.CheckBox(groundHit.point + Vector3.up * 0.5f, new Vector3(0.25f, 0.25f, 1f), Quaternion.identity, groundLayer))
                    return;

                if (dropDist > 1f)
                    JumpTo(groundHit.point);
            }
        }


        private void HandleMindControlInput()
        {
            if (!mindControl) return;
            if (isDead) return;
            if(!canMove) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (keyboard == null || mouse == null) return;

            // Movement input
            Vector3 movementInput = Vector3.zero;
            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;
            mindControlMovementInput = movementInput.normalized;

            bool isShiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            bool isCrouchHeld = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            mindControlSpeed = isCrouchHeld ? isShiftHeld ? CanterSpeed : WalkSpeed : ProwlSpeed;

            // switch case to check if our movement type is Prowl, Canter, or Default. if it isnt and we're doing that action, set it. and also set the walk canter prowl thingymajig
            MoveType newMoveType = MoveType.Default;
            // find movetype
            if (isCrouchHeld)
            {
                newMoveType = MoveType.Prowl;
            }
            else if (isShiftHeld)
            {
                newMoveType = MoveType.Canter;
            }
            else
            {
                newMoveType = MoveType.Default;
            }

            // now, compare to our last thing, and check if we can move to change it
            if (newMoveType != moveType && canMove)
            {
                moveType = newMoveType;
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
                }
            }

            bool meleePressed = mouse.leftButton.isPressed;
            if (meleePressed && !mindControlMeleeDebounce)
            {
                mindControlMeleeDebounce = true;
                MeleeTarget(false);
            }
            else if (!meleePressed)
            {
                mindControlMeleeDebounce = false;
            }

            bool plantPressed = mouse.rightButton.isPressed;
            if (plantPressed && !mindControlPlantDebounce)
            {
                mindControlPlantDebounce = true;
                if (!isPlanted && !isShooting)
                {
                    Plant();
                }
            }
            else if (!plantPressed && mindControlPlantDebounce)
            {
                mindControlPlantDebounce = false;
                if (isPlanted || isShooting)
                {
                    UnPlant();
                }
            }

            // Space: Charge
            bool spacePressed = keyboard.spaceKey.isPressed;
            if (spacePressed && !mindControlChargeDebounce)
            {
                mindControlChargeDebounce = true;
                if (!isCharging && currentTarget != null && CanSee(currentTarget))
                {
                    ChargeAtTarget();
                }
            }
            else if (!spacePressed)
            {
                mindControlChargeDebounce = false;
            }

            bool middlePressed = mouse.middleButton.isPressed;
            if (middlePressed && !mindControlJumpDebounce)
            {
                mindControlJumpDebounce = true;
                if (!isJumping && canMove && mindControlCamera != null)
                {
                    Vector3 jumpDir = mindControlCamera.transform.forward;
                    jumpDir.y = 0;
                    jumpDir.Normalize();
                    float jumpDist = 8f;
                    Vector3 jumpTarget = transform.position + jumpDir * jumpDist;
                    if (NavMesh.SamplePosition(jumpTarget, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                    {
                        JumpTo(hit.position);
                    }
                    else
                    {
                        JumpTo(jumpTarget);
                    }
                }
            }
            else if (!middlePressed)
            {
                mindControlJumpDebounce = false;
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl) return;
            if (isDead) return;
            switch (moveType)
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

            if (mindControlMovementInput.magnitude > 0.1f && mindControlCamera != null)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;
                cameraForward.y = 0;
                cameraRight.y = 0;
                cameraForward.Normalize();
                cameraRight.Normalize();

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                        cameraRight * mindControlMovementInput.x).normalized;
                Vector3 movement = worldMovement * agent.speed;

                agent.velocity = movement;

                // make it so so it looks like its looking in the same direction you are (using cameraForward and transform.position)
                LookAt(transform.position + cameraForward, 2);
            }
            else
            {
                agent.velocity = Vector3.zero;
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
            if (mindControl)
            {
                HandleMindControlCameraInput();
                HandleMindControlInput();
                HandleMindControlMovement();
            }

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

            if (!mindControl)
            {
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
            }

            if (Time.time - lastBoundCheck >= boundCheckInterval)
            {
                centreOfBoundries = skinnedMeshRenderers[0].bounds.center;
                lastBoundCheck = Time.time;
            }

            if (!isMiniStrider)
            {
                if ((!isCharging && !isWarning) && currentTarget != null)
                {
                    LookAt(targetLookat, 3);
                }
                else
                {
                    // slerp ChestTransform rotation to local 0, 0, 0 of chest rotation
                    ChestTransform.localRotation = Quaternion.Slerp(ChestTransform.localRotation, Quaternion.identity, eyeLookAtSmoothing);
                }
            }

            if (!mindControl)
            {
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
            }
            if (!isMiniStrider)
            {
                if (isShooting && currentTarget != null)
                {
                    Transform target = currentTarget;
                    if (currentStriderThreat != null)
                    {
                        target = currentStriderThreat.transform;
                        if (target != null)
                            targetLookat = target.position + new Vector3(0, -1.15f, 0);
                    }

                    RunVolley(target);

                    Vector3 toLookat = targetLookat - currentFlechetteTarget;
                    if (toLookat.sqrMagnitude > 0.01f)
                        currentFlechetteTarget += toLookat.normalized * flechetteMoveSpeed * Time.deltaTime;

                    if ((!CanSee(target) || !CanConeSee(target)) && isPlanted)
                        UnPlant();
                }
                else
                {
                    currentFlechetteTarget = targetLookat;
                }
            }
            else if (isShooting && currentTarget != null)
            {
                Transform target = currentTarget;
                if (currentStriderThreat != null)
                {
                    target = currentStriderThreat.transform;
                    if (target != null)
                        targetLookat = target.position + new Vector3(0, -1.15f, 0);
                }
                float dist = Vector3.Distance(target.position, transform.position);
                if (!CanSee(target) || dist > 30f || dist <= 1.4f)
                {
                    UnPlant();
                }
                else
                {
                    MiniStriderShoot(target);
                    currentFlechetteTarget = target.position + new Vector3(0, -1.15f, 0);
                }
            }

            AnimationUpdate();
        }

        public void MiniStriderShoot(Transform target)
        {
            // no volley, just shoot every 0.1 seconds, and shoot where the target is
            if (target == null) return;
            if (Time.time < nextFlechetteTime) return;
            // fire from back and forth
            lastShootEye = 1 - lastShootEye;
            Transform eye = lastShootEye == 0 ? eyeTop : eyeBottom;
            ShootFlechette(lastShootEye == 0, Quaternion.LookRotation((target.position - eye.position).normalized));
            nextFlechetteTime = Time.time + 0.1f;
        }

        private void RunVolley(Transform target)
        {
            if (target == null) return;
            if (Time.time < nextFlechetteTime) return;

            bool done = false;
            if (flechettesQueued > 0)
            {
                bool wasClamped = FireVolleyShot(target);
                clampedShotsInARow = wasClamped ? clampedShotsInARow + 1 : 0;
                flechettesQueued--;

                if (clampedShotsInARow >= 3 || flechettesQueued == 0)
                    done = true;
                else
                    nextFlechetteTime = Time.time + flechetteDelay;
            }
            else
            {
                done = true;
            }

            if (done)
            {
                DelayRangedAttackers(1f, 2f); 
                UnPlant();
            }
        }

        private bool FireVolleyShot(Transform target)
        {
            int shotNum = volleySize - flechettesQueued;
            lastShootEye = 1 - lastShootEye;
            Transform eye = lastShootEye == 0 ? eyeTop : eyeBottom;

            Vector3 vecTarget = targetLookat;
            float dist = Vector3.Distance(transform.position, target.position);
            bool isStrider = currentStriderThreat != null;

            if (!isStrider && shotNum < 3 && dist > 200f * 0.75f) 
            {
                Vector3 targetForward = target.forward;
                float dot = Vector3.Dot(targetForward, transform.forward);

                if (dot < -0.8f)
                {
                    float pct = 0.7f + 0.1f * shotNum;
                    vecTarget = transform.position + pct * (target.position - transform.position);
                }
                else if (dot > 0.8f)
                {
                    Vector3 missDir = target.right * (missLeft ? -1f : 1f);
                    vecTarget = target.position + (36f * 0.03f) * (3 - shotNum) * missDir; 
                }
                else
                {
                    vecTarget = target.position + (36f * 0.03f) * (3 - shotNum) * targetForward;
                }
            }

            Vector3 dir = (vecTarget - eye.position).normalized;
            bool clamped = ClampShootDir(ref dir);

            ShootFlechette(lastShootEye == 0, Quaternion.LookRotation(dir));
            return clamped;
        }

        private bool ClampShootDir(ref Vector3 dir)
        {
            Vector3 fwd2D = new Vector3(transform.forward.x, 0, transform.forward.z);
            Vector3 dir2D = new Vector3(dir.x, 0, dir.z);
            float dot = Vector3.Dot(fwd2D.normalized, dir2D.normalized);
            if (dot >= 0.5f) return false; 

            Vector3 axis = Vector3.Cross(dir, transform.forward).normalized;
            dir = (Quaternion.AngleAxis(-60f, axis) * transform.forward).normalized;
            return true;
        }

        private bool TryGlideToDestination(Vector3 destination)
        {
            return JumpTo(destination);
        }

        public bool JumpTo(Vector3 targetPosition, float maxUp = 2.5f, float maxDown = 14f, float maxDist = 14f)
        {
            if (!canMove || isCharging || isPlanted) return false;

            if (targetPosition.y > transform.position.y + 0.2f)
                return false;

            float dist = Vector3.Distance(transform.position, targetPosition);
            if (dist > maxDist)
                return false;

            Vector3 glideMid = CalculateGlide(targetPosition);
            StartCoroutine(GlideJumpRoutine(targetPosition, glideMid));
            return true;
        }

        private Vector3 CalculateGlide(Vector3 targ)
        {
            Vector3 start = transform.position;
            Vector3 end = targ;
            float distance = Vector3.Distance(start, end);
            float height = Mathf.Max(3f, distance / 2f); 
            Vector3 midPoint = (start + end) / 2f + Vector3.up * height;
            return midPoint;
        }

        private IEnumerator GlideJumpRoutine(Vector3 target, Vector3 glide)
        {
            agent.enabled = false;
            canMove = false;
            isJumping = true;

            animator.CrossFade("Jump", 0.1f);

            Vector3 start = transform.position;
            Vector3 end = target;

            Vector3 horizontal = new Vector3(end.x - start.x, 0, end.z - start.z);
            float horizontalDistance = horizontal.magnitude;
            float verticalDistance = end.y - start.y;

            float gravity = 18f;
            float horizontalSpeed = 6f; 

            float time = Mathf.Sqrt(Mathf.Abs(2 * (start.y - end.y) / gravity));
            if (time < 0.1f) time = 0.1f; 

            Vector3 velocity = horizontal / time;
            float verticalVelocity = (end.y - start.y + 0.5f * gravity * time * time) / time;

            float elapsed = 0f;
            while (elapsed < time)
            {
                float dt = Time.deltaTime;
                elapsed += dt;
                float t = Mathf.Min(elapsed, time);

                Vector3 pos = start + velocity * t + Vector3.up * (verticalVelocity * t - 0.5f * gravity * t * t);
                transform.position = pos;
                LookAt(end, 2, 10f);

                yield return null;
            }

            transform.position = end;

            animator.CrossFade("JumpLand", 0.1f);

            yield return new WaitForSeconds(0.65f);

            isJumping = false;
            canMove = true;
            agent.enabled = true;
            agent.Warp(target);

            ResetAnimationsMovement();
        }


        public void AnimationUpdate()
        {
            Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity);
            float moveX = localVelocity.x / agent.speed;
            float moveZ = localVelocity.z / agent.speed;
            animator.SetFloat("MoveX", moveX, 0.1f, Time.deltaTime);
            animator.SetFloat("MoveZ", moveZ, 0.1f, Time.deltaTime);

            if (isMiniStrider)
                return;
            if (currentTarget != null && CanSee(currentTarget))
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
            animator.CrossFade("Plant", isMiniStrider ? 0.07f : 0.1f);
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

            this.DelayedAction(isMiniStrider ? 1.14f : 0.55f, () =>
            {
                if (CanSee(currentTarget) && CanConeSee(currentTarget))
                {
                    isPlanted = true;
                    isShooting = true;
                    followPathType = FollowPathType.LookAtTarget;

                    volleySize = 8;
                    float initialDelay = (currentStriderThreat != null) ? 0f : firstFlechetteDelay;
                    flechettesQueued = volleySize;
                    clampedShotsInARow = 0;
                    nextFlechetteTime = Time.time + initialDelay;
                    missLeft = Random.value > 0.5f;

                    if(isMiniStrider)
                    {
                        nextFlechetteTime = Time.time + 0.05f;
                    }
                }
                else
                {
                    UnPlant();
                }
            });
        }

        public void DelayRangedAttackers(float minDelay, float maxDelay)
        {
            foreach (var h in currentPack)
            {
                if (h == null || h.currentTarget != currentTarget) continue;
                float next = Time.time + Random.Range(minDelay, maxDelay);
                if (next > h.nextFlechetteTime)
                    h.nextFlechetteTime = next;
            }
        }

        public int CountRangedAttackers()
        {
            int n = 0;
            foreach (var h in currentPack)
                if (h != null && h.isShooting) n++;
            return n;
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

        public float meleeCooldown = 2f;
        private float lastMeleeTime = -100f;
        public int lastMeleeAnim = 0;
        private bool isMelee = false;

        public void MeleeTarget(bool stingers)
        {
            if (isMelee) return;
            isMelee = true;
            canMove = false;
            agent.SetDestination(transform.position);

            string animName;
            if (isMiniStrider)
            {
                animName = "MeleeLeft";
                lastMeleeAnim = 0; 
            }
            else
            {
                string randomAnimName = lastMeleeAnim == 0 ? "MeleeRight" : "MeleeLeft";
                animName = stingers ? "MeleeStings" : randomAnimName;
                lastMeleeAnim = 1 - lastMeleeAnim; 
            }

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
                    if (Random.value < 0.25f) PlayClips(Gloat);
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
        public void Tackle()
        {
            if(currentTarget == null) return;
            // can only tackle npcs
            if (!currentTarget.TryGetComponent(out GNPC targetNpc)) return;
            StartCoroutine(TackleCorutinue(targetNpc)); 
        }

        public float forwardDistance = 0.20f;

        public IEnumerator TackleCorutinue(GNPC npc) // i missed the spelling of coroutine in the name, but i dont care enough to change it
        {
            canMove = false;
            animator.CrossFade("FangTackle", 0.1f);
            PlayClips(Gloat);
            // move forward and after 0.18 seconds create a ragdoll for the npc
            float tackleDuration = 0.20f;
            float elapsed = 0f;
            Transform fangParent = transform.FindBone("ragdollParent");
            GameObject ragdoll;
            while (elapsed < tackleDuration)
            {
                float step = forwardDistance / tackleDuration * Time.deltaTime;
                transform.position += transform.forward * step;
                elapsed += Time.deltaTime;
                yield return null;
            }
            PlayClips(TackleHit);
            ragdoll = npc.CreateRagdoll(Vector3.zero, fangParent, false);
            this.DelayedAction(0.01f, () => { Destroy(npc.gameObject); });
            // throw down after 1.19 seconds - 0.20 seconds
            yield return new WaitForSeconds(0.99f);
            Rigidbody[] rigidbodies = ragdoll.GetComponentsInChildren<Rigidbody>();
            ragdoll.transform.SetParent(null);
            for(int i = 0; i < rigidbodies.Length; i++)
            {
                Rigidbody rb = rigidbodies[i];
                rb.isKinematic = false;
                rb.AddForce(transform.forward * 2f, ForceMode.VelocityChange);
            }
            // 3.250 - 1.19 - 0.20 = 1.86 seconds
            yield return new WaitForSeconds(1.86f);
            canMove = true;
            ResetAnimationsMovement();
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
            if (isMiniStrider) return false;
            if (currentTarget == null) return false;
            if(!canMove) return false;
            if (useTime) 
            {
                float distSqr = (startPos - endPos).sqrMagnitude;
                const float chargeMin = 6f;  
                const float chargeMax = 24f;  
                if (distSqr < chargeMin * chargeMin || distSqr > chargeMax * chargeMax)
                    return false;
            }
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
            if (isMiniStrider) return;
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
                    float maxStep = turnSpeed * 0.35f * Time.deltaTime * 100f;
                    float step = Mathf.Clamp(delta, -maxStep, maxStep);
                    float newDir = currentDir + step;
                    dir = new Vector3(Mathf.Sin(newDir * Mathf.Deg2Rad), 0, Mathf.Cos(newDir * Mathf.Deg2Rad)).normalized;
                    LookAt(targetLookat, 1, turnSpeed * 0.35f);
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
                foreach (var h in currentPack)
                {
                    if (h == this) continue;
                    float groupDelay = Time.time + Random.Range(2f, 4f);
                    if (h.lastChargeTime < groupDelay) h.lastChargeTime = groupDelay;
                }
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
                    foreach (var h in currentPack)
                    {
                        if (h == this) continue;
                        float groupDelay = Time.time + Random.Range(2f, 4f);
                        if (h.lastChargeTime < groupDelay) h.lastChargeTime = groupDelay;
                    }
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
                        if (!isMiniStrider)
                        {
                            SetProwl();
                        }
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
        {
            if (isMiniStrider) return;
            animator.CrossFade("Prowl", 0.2f);
            agent.speed = ProwlSpeed;
        }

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
            ShootLibrary.Instance.FireShot(isMiniStrider ? BulletType.AR2 : BulletType.HunterFlechette, basePos, basePos + directionVector * 100f, this.transform, (v, h, s) => { }, isMiniStrider ? 0.7f : 1f, new() { this.transform });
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
                if (isMiniStrider)
                {
                    // flipped logic sorta, if the raycast hits something that is not the target, then we cannot see it
                    Vector3 origin = origins[i];
                    Vector3 dir = (targetPos - origin).normalized;
                    float rayDist = Vector3.Distance(origin, targetPos);

                    if (Physics.Raycast(origin, dir, out RaycastHit hit, rayDist, groundLayer))
                    {
                        // ignore if the hit object has a shootlibrary.ShootLibraryProjectile
                        if (hit.transform.GetComponent<ShootLibraryProjectile>() != null)
                        {
                            didHit = true;
                            continue;
                        }
                        if (hit.transform.root == target.root)
                        {
                            didHit = true;
                            break;
                        }
                        else
                        {
                            didHit = false;
                            break;
                        }
                    }
                    else
                    {
                        didHit = true;
                        break;
                    }
                }
                else
                {
                    Vector3 origin = origins[i];
                    Vector3 dir = (targetPos - origin).normalized;
                    float rayDist = Vector3.Distance(origin, targetPos);

                    if (Physics.Raycast(origin, dir, out RaycastHit hit, rayDist, groundLayer))
                    {
                        // ignore if the hit object has a shootlibrary.ShootLibraryProjectile
                        if (hit.transform.GetComponent<ShootLibraryProjectile>() != null)
                        {
                            continue;
                        }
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
                    if (!isMiniStrider)
                    {
                        // forsome reason it likes to have an offset 90 to the left of the transform, so lets add an offset
                        Quaternion offset = Quaternion.Euler(0, 90f, 0);
                        eyeTop.rotation = Quaternion.Slerp(eyeTop.rotation, Quaternion.LookRotation(position - eyeTop.position) * offset, Time.deltaTime * eyeLookAtSmoothing);
                        eyeBottom.rotation = Quaternion.Slerp(eyeBottom.rotation, Quaternion.LookRotation(position - eyeBottom.position) * offset, Time.deltaTime * eyeLookAtSmoothing);
                    }
                        break;

                case 1: // body
                    base.LookAt(position, finalTurn);
                    break;

                case 2: // both
                    if (!isMiniStrider)
                    {
                        LookAt(position, 0, finalTurn);
                    }
                    LookAt(position, 1, finalTurn);
                    break;

                case 3: // chest
                    if (!isMiniStrider)
                    {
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
                    }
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
        private IEnumerator PlayWarningAndSetTarget(Transform target, bool isFirstContact)
        {
            if (!isMiniStrider)
            {
                isWarning = true;
                currentTarget = target;
                lastKnownTargetPosition = target.position;
                currentState = State.Hunt;
                that = transform.position;
                animator.CrossFade("Angry", 0.1f);
                PlayClips(isFirstContact ? FoundEnemyAck : FoundEnemy);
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
            else
            {
                currentTarget = target;
                lastKnownTargetPosition = target.position;
                currentState = State.Hunt;
                PlayClips(isFirstContact ? FoundEnemyAck : FoundEnemy);
                SetCanter();
            }
        }

        public void LateUpdate()
        {
            if (mindControl && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
            }

            if (isWarning)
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
                    bool packAlreadyKnows = currentPack.Any(h => h != this && h.currentTarget == bestTarget);
                    if (warningCoroutine != null)
                        StopCoroutine(warningCoroutine);
                    warningCoroutine = StartCoroutine(PlayWarningAndSetTarget(bestTarget, !packAlreadyKnows));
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


            if (currentStriderThreat == null)
            {
                // check for currentStriderThreat
                SomethingThatsAgainstStriders[] allThreats = StriderBuster.AllStriderBusters.ToArray();
                SomethingThatsAgainstStriders closestThreat = null;
                float closestThreatDistanceSqr = float.MaxValue;
                for (int i = 0; i < allThreats.Length; i++)
                {
                    var threat = allThreats[i];
                    if (threat == null) continue;
                    if (!CanSee(threat.transform)) continue;
                    float distSqr = (transform.position - threat.transform.position).sqrMagnitude;
                    if (distSqr < closestThreatDistanceSqr)
                    {
                        closestThreatDistanceSqr = distSqr;
                        closestThreat = threat;
                    }
                }
                if (closestThreat != null)
                {
                    currentStriderThreat = closestThreat;
                    isDefendingStrider = true;
                    // play warning sound
                    PlayClips(DefendStrider);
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
            if (mindControl) return;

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
            if (IsEscorting && EscortTarget != null)
            {
                if (currentTarget == null)
                {
                    // Follow the strider's agent destination
                    var striderAgent = EscortTarget.agent;
                    if (striderAgent != null)
                    {
                        SetDestination(striderAgent.destination + escortOffset, MoveType.Canter, FollowPathType.LookAtDestination);
                    }
                    currentState = State.ProtectStrider;
                    return;
                }
                else
                {
                    currentState = State.Hunt;
                }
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
        public float minFlechetteRange = 2.2f;   
        public float maxFlechetteRange = 26f;    
        public int maxConcurrentVolleys = 2;     
        private float nextRangeAttack2Time = 0f; 
        private const float HUNTER_FACING_DOT = 0.8f;

        public void HandleHunt()
        {
            if (isJumping) return;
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

            bool canMelee = distance < 1.4f && canMove && !isMelee && Time.time - lastMeleeTime > meleeCooldown;
            if (canMelee)
            {
                MeleeTarget(currentTarget.GetComponent<GNPC>() != null);
                return;
            }

            if (ShouldCharge(centreOfBoundries, currentTarget.position, false, false) && Time.time - lastChargeTime > chargeCooldown && CanSee(currentTarget))
            {
                if (Random.Range(1, 101) < 25) 
                {
                    ChargeAtTarget();
                    lastChargeTime = Time.time;

                    chargeCooldown = 10f + Random.Range(0f, 2.5f) + Random.Range(0f, 2.5f);
                    return;
                }
            }

            if (distance < loseTargetRange && distance < 30f && distance > 1.6f && CanSee(currentTarget) && !isCharging)
            {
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

        public override void Gib()
        {
            wasGibbed = true;
            Die();
        }

        private IEnumerator PerformDodge()
        {
            yield return null;
        }

        private bool CanChargeEnemy(float distance)
        {
            return !isCharging && distance > 5f && distance < 20f;
        }

        public bool wasGibbed = false;

        protected override void OnDie()
        {
            PlayClips(Death);
            if (!isMiniStrider)
            {
                if (!wasGibbed)
                {
                    StartCoroutine(DeathAnim());
                }
            }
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
            if (isMiniStrider)
                return;
            Vector3 staggerDir = Vector3.zero;
            canMove = false;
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
                canMove = false;
                elapsed += Time.deltaTime;
                yield return null;
            }
            canMove = true;
            agent.Warp(end);
            ResetAnimationsMovement();
        }

        private float lastPainSoundTime = -100f;

        public void TakeDamagey(float damage)
        {
            if (Time.time - lastPainSoundTime > Random.Range(0.5f, 1.2f))
            {
                PlayClips(Pain);
                lastPainSoundTime = Time.time;
            }
            if (isMiniStrider)
            {
                animator.SetTrigger("Flinch");
            }
            else
            {
                if (damage < 50f)
                    animator.SetTrigger("Flinch");
                else
                    Stagger((StaggerDirection)Random.Range(0, 4));
            }
        }

        protected override void OnTakeDamage(float damage)
        {
            TakeDamagey(damage);
            base.OnTakeDamage(damage);
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (CanTakeDamageOfType(type))
            {
                TakeDamagey(damage);
                base.TakeDamage(damage, type);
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
                TakeDamagey(damage);
            }
            else
            {
                Debug.Log("Strider ignored damage of type: " + type);
                Quaternion ricRotation = Quaternion.LookRotation(normalHit); // make the ricochet face away from the hit surface
                // spawn ric
                SpawnRic(hitPoint, ricRotation);
            }
        }

        public override bool DeflectProjectiles()
        {
            if (isMiniStrider)
                return true;
            return false;
        }

        public override bool CanTakeDamageOfType(GTHealth.DamageType type)
        {
            if(isMiniStrider && type != GTHealth.DamageType.Blast)
            {
                return false;
            }
            return true;
        }

        public override void HandleHint(Hint hint)
        {
            base.HandleHint(hint);
            if (isMiniStrider)
                return;
            switch (hint.hintType)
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
            if (isMiniStrider)
                return;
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

                int idx = SquadIndex();
                float angle = (idx * 120f) % 360;
                escortOffset = Quaternion.Euler(0, angle, 0) * Vector3.forward * (EscortDistance * 0.8f);
            }
            else
            {
                if (EscortTarget != null)
                    HunterSquad.RemoveFromSquad(this);
                EscortTarget = null;
                escortOffset = Vector3.zero;
            }
        }


        private int SquadIndex()
        {
            if (EscortTarget == null || !HunterSquad.Squads.ContainsKey(EscortTarget)) return 0;
            return HunterSquad.Squads[EscortTarget].IndexOf(this);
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