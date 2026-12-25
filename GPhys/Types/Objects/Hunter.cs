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
using GPhys.Types.Objects.Extensions;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Hunter : GNPC, ILegIKHost
    {
        public override string NpcClass => "Combine";

        public const float HU = HL2Props.HU;

        public const float HUNTER_FLECHETTE_MIN = 100f * HU;
        public const float HUNTER_FLECHETTE_MAX = 1200f * HU;
        public const float HUNTER_CHARGE_MIN = 256f * HU;
        public const float HUNTER_CHARGE_MAX = 1024f * HU;
        public const float HUNTER_MELEE_REACH = 80f * HU;
        public const float HUNTER_MELEE_DELAY = 2.0f;
        public const float HUNTER_FACING_DOT = 0.8f;
        public const float HUNTER_FACE_ENEMY_DIST = 512f * HU;
        public const int HUNTER_MAX_RANGED_ATTACKERS = 2;
        public const float HUNTER_SIDESTEP_MIN = 120f * HU;
        public const float HUNTER_SIDESTEP_MAX = 200f * HU;
        public const float HUNTER_JUMP_RISE = 220f * HU;
        public const float HUNTER_JUMP_DROP = 384f * HU;
        public const float HUNTER_JUMP_DIST = 512f * HU;
        public const float HUNTER_CHARGE_HIT_DIST = 156f * HU;
        public const float HUNTER_BLEED_FRACTION = 0.3f;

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

        public float WalkSpeed = 2.5f;
        public float CanterSpeed = 4.4f;
        public float ProwlSpeed = 2.1f;

        public Vector3 centreOfBoundries;

        public float chargeSpeed = 8f;
        public bool isCharging = false;

        public bool canMove = true;
        public bool isPlanted = false;
        public bool isShooting = false;

        public float shootDelay = 0.16f;
        public int lastShootEye = 0;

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
        private float lastSeenEnemyTime = -100f;
        private bool enemyVisible;

        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 4f;
        private bool mindControlMeleeDebounce = false;
        private Transform fallbackTarget;

        public bool isJumping = false;

        public AudioClip[] Alert;
        public AudioClip[] Angry;
        public AudioClip[] PreCharge;
        public AudioClip[] Idle;
        public AudioClip[] Gloat;
        public AudioClip[] FoundEnemy;
        public AudioClip[] FoundEnemyAck;
        public AudioClip[] Scan;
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

        private bool mindControlPlantDebounce = false;
        private bool mindControlChargeDebounce = false;
        private bool mindControlJumpDebounce = false;

        public bool isMiniStrider = false;

        private Vector3 desiredFacing;
        private bool hasDesiredFacing;
        private bool runAndShoot;

        private float nextRangeAttackTime;
        private float nextMeleeTime;
        private float nextSidestepTime;
        private float nextHeavyDamageTime;
        private bool heavyDamage;
        private float nextFlinchTime;
        private float changePositionWaitUntil;
        private bool changingPosition;
        private float nextPatrolTime;
        private float nextEyeDartTime;
        private Vector3 eyeDartOffset;
        private float nextRunAndShootTime;
        private int runAndShootQueued;

        private Vector3 resumeDestination;
        private bool hasResumeDestination;

        protected override void Start()
        {
            maxHealth = 210f;
            currentHealth = maxHealth;
            isCombine = true;
            isMachineryOrPowerful = true;

            Alert = Clips("hunter_alert1", "hunter_alert2", "hunter_alert3");
            Angry = Clips("hunter_angry2", "hunter_angry3");
            PreCharge = Clips("hunter_charge3", "hunter_charge4");
            Idle = Clips("hunter_idle1", "hunter_idle2", "hunter_idle3");
            Gloat = Clips("hunter_laugh1", "hunter_laugh2", "hunter_laugh4", "hunter_laugh5");
            FoundEnemy = Clips("hunter_foundenemy1", "hunter_foundenemy2", "hunter_foundenemy3");
            FoundEnemyAck = Clips("hunter_foundenemy_ack1", "hunter_foundenemy_ack2", "hunter_foundenemy_ack3");
            Scan = Clips("hunter_scan1", "hunter_scan2", "hunter_scan3", "hunter_scan4");
            FlankAnnounce = Clips("hunter_flank_announce1", "hunter_flank_announce2");
            MeleeAnnounce = Clips("hunter_prestrike1");
            MeleeHit = Clips("ministrider_skewer1");
            TackleAnnounce = Clips("hunter_charge3", "hunter_charge4");
            TackleHit = Clips("body_medium_impact_hard1", "body_medium_impact_hard2", "body_medium_impact_hard3", "body_medium_impact_hard4", "body_medium_impact_hard5", "body_medium_impact_hard6");
            ChargeHitEnemy = TackleHit;
            ChargeHitWorld = TackleHit;
            Pain = Clips("hunter_pain2", "hunter_pain4");
            Death = Clips("hunter_die2", "hunter_die3");
            DefendStrider = Clips("hunter_defendstrider1", "hunter_defendstrider2", "hunter_defendstrider3");
            HitByVehicle = Clips("body_medium_break2", "body_medium_break3");
            FireMinigun = PrecacheAsset<AudioClip>("ministrider_fire1");

            animator = GetComponentInChildren<Animator>();
            agent = GetComponent<NavMeshAgent>();
            audioSource = GetComponent<AudioSource>();
            nearFarSourceManager = GetComponent<NearFarSourceManager>() ?? gameObject.AddComponent<NearFarSourceManager>();
            nearFarSourceManager.farDistance = 35f;

            agent.speed = WalkSpeed;
            agent.acceleration = 8f;
            agent.angularSpeed = 0f;
            agent.stoppingDistance = 0.5f;
            agent.updateRotation = false;
            agent.autoTraverseOffMeshLink = false;

            eyeTop = transform.FindBone("eye1targ");
            eyeBottom = transform.FindBone("eye2targ");

            flechetteBottom = transform.FindBone("BottomFlechette");
            flechetteTop = transform.FindBone("TopFlechette");

            if (isMiniStrider)
            {
                eyeTop = flechetteTop;
                eyeBottom = flechetteBottom;
            }

            flechetteMuzzleBottom = flechetteBottom.GetComponentInChildren<ParticleSystem>();
            flechetteMuzzleTop = flechetteTop.GetComponentInChildren<ParticleSystem>();

            if (!isMiniStrider)
            {
                SourceEffects.Cast(flechetteMuzzleBottom, "hunter_muzzle_flash");
                SourceEffects.Cast(flechetteMuzzleTop, "hunter_muzzle_flash");
            }

            leftFootIK = transform.FindBone("LTarget").gameObject.AddComponent<HunterFootIK>();
            rightFootIK = transform.FindBone("RTarget").gameObject.AddComponent<HunterFootIK>();
            hindFootIK = transform.FindBone("HTarget").gameObject.AddComponent<HunterFootIK>();
            if (leftFootIK == null || rightFootIK == null || hindFootIK == null)
                Log.Error("Hunter foot IK setup failed! One or more foot targets not found.");
            LegIK[] legs = { leftFootIK, rightFootIK, hindFootIK };
            leftFootIK.Setup(this, "LeftFootDown", isMiniStrider ? 0f : 0.028f, legs);
            rightFootIK.Setup(this, "RightFootDown", isMiniStrider ? 0f : 0.028f, legs);
            hindFootIK.Setup(this, "HindFootDown", isMiniStrider ? 0f : 0.0288f, legs);

            lastChargeTime = Time.time + Random.Range(0f, 3f);

            if (!isMiniStrider)
                ChestTransform = transform.FindBone("ChestTarget").GetChild(0);

            if (!isMiniStrider)
            {
                Transform bleedTransform = transform.FindBone("BloodDripLoop");
                if (bleedTransform != null)
                    BleedingParticle = bleedTransform.GetComponent<ParticleSystem>();
            }

            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            individualTargetCheckTime = Time.time + Random.Range(0f, individualTargetCheckInterval);

            cameraDistance = 12f;
            cameraHeight = 3f;

            fallbackTarget = new GameObject("HunterFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            RagdollCounterpart = !isMiniStrider ? Plugin.Instance.HunterCounterpart : PrecacheAsset<GameObject>("MiniStriderRagdoll_P");
            deathCreatesRagdoll = isMiniStrider;
            CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = transform.FindBone("MiniStrider.body_joint", obj.transform)?.GetComponent<Rigidbody>();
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
                this.DelayedAction(0.01f, () =>
                {
                    Animator a = obj.GetComponentInChildren<Animator>();
                    if (a) a.enabled = false;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());
                Destroy(obj.GetComponent<NavMeshAgent>());
            };
            if (!isMiniStrider)
                ledgeCheckCoroutine = StartCoroutine(LedgeCheckRoutine());

            base.Start();
            ChangeState(State.Patrol);
        }

        private static AudioClip[] Clips(params string[] names) => names.Select(n => PrecacheAsset<AudioClip>(n)).Where(c => c != null).ToArray();

        public Transform LegRoot => transform;
        public Animator LegAnimator => animator;
        public bool LegIKSuspended => isJumping || isDead;
        public bool UseContactCurves => !canMove || isCharging || (agent && agent.enabled && agent.velocity.sqrMagnitude > 0.01f);
        public float LegGroundHeight => transform.position.y;
        public float LegProbeCeiling => centreOfBoundries.y;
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

        public void OnLegPlant(LegIK leg, Vector3 point, bool procedural)
        {
            if (leg is HunterFootIK foot)
                foot.PlayFootstep();
        }

        public void OnLegLift(LegIK leg) { }

        private IEnumerable<HunterFootIK> Feet()
        {
            yield return leftFootIK;
            yield return rightFootIK;
            yield return hindFootIK;
        }

        private void FreezeFeet(bool freeze)
        {
            foreach (HunterFootIK foot in Feet())
            {
                if (!foot) continue;
                if (freeze) foot.Freeze();
                else foot.Unfreeze();
            }
        }

        private float MaxYawSpeed()
        {
            if (isWarning || isPlanted || unPlanting)
                return 0f;
            if (isCharging)
                return chargeIntro ? 350f : 50f;
            if (runAndShoot)
                return 1800f;
            if (currentStriderThreat != null)
                return 600f;
            if (agent && agent.velocity.sqrMagnitude > 0.04f && agent.speed <= WalkSpeed + 0.01f)
                return 250f;
            return 350f;
        }

        private void FaceTowards(Vector3 position)
        {
            Vector3 dir = position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                return;
            desiredFacing = dir.normalized;
            hasDesiredFacing = true;
        }

        private void UpdateYaw(float dt)
        {
            if (!hasDesiredFacing)
                return;
            float rate = MaxYawSpeed();
            if (rate <= 0f)
                return;
            Quaternion goal = Quaternion.LookRotation(desiredFacing);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, goal, rate * dt);
        }

        private void UpdateMoveFacing()
        {
            if (mindControl || isCharging || isJumping)
                return;

            if (isShooting || isPlanted)
            {
                if (currentTarget != null)
                    FaceTowards(targetLookat);
                return;
            }

            bool moving = agent && agent.enabled && agent.velocity.sqrMagnitude > 0.04f;
            if (currentTarget != null && (lastKnownTargetPosition - transform.position).sqrMagnitude < HUNTER_FACE_ENEMY_DIST * HUNTER_FACE_ENEMY_DIST)
            {
                FaceTowards(enemyVisible ? targetLookat : lastKnownTargetPosition);
            }
            else if (moving)
            {
                if (agent.hasPath && agent.path.corners.Length > 1)
                    FaceTowards(agent.path.corners[1]);
                else
                    FaceTowards(transform.position + agent.velocity);
            }
            else if (currentTarget != null && followPathType == FollowPathType.LookAtTarget)
            {
                FaceTowards(targetLookat);
            }
        }

        private bool IsFacing(Vector3 position, float dot)
        {
            Vector3 to = position - transform.position;
            to.y = 0f;
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            return to.sqrMagnitude < 0.0001f || Vector3.Dot(fwd.normalized, to.normalized) >= dot;
        }

        public IEnumerator DeathAnim()
        {
            string[] randomDirs = { "S", "SE", "E", "SW", "W" };
            string randomDir = randomDirs[Random.Range(0, randomDirs.Length)];
            animator.CrossFade("DeathStagger" + randomDir, 0.1f);

            Vector3 direction = Vector3.zero;
            switch (randomDir)
            {
                case "S": direction = -transform.forward; break;
                case "SE": direction = (-transform.forward + transform.right).normalized; break;
                case "E": direction = transform.right; break;
                case "SW": direction = (-transform.forward - transform.right).normalized; break;
                case "W": direction = -transform.right; break;
            }
            float elapsed = 0f;
            Vector3 start = transform.position;
            Vector3 end = start + direction.normalized * staggerDistance;
            while (elapsed < staggerDuration)
            {
                float t = elapsed / staggerDuration;
                Vector3 newPos = Vector3.Lerp(start, end, staggerCurve.Evaluate(t));
                if (agent.enabled) agent.Warp(newPos);
                canMove = false;
                elapsed += Time.deltaTime;
                yield return null;
            }
            CreateRagdoll(direction * staggerDistance);
        }

        private IEnumerator LedgeCheckRoutine()
        {
            while (true)
            {
                yield return new WaitForSeconds(0.5f);

                if (isBeingMindControlled || !canMove || isJumping || isCharging || isDead || isMelee || isPlanted || isWarning || isShooting) continue;
                if (currentTarget == null || !agent.enabled || !agent.hasPath) continue;
                if (transform.position.y < currentTarget.position.y) continue;
                if (agent.pathStatus == NavMeshPathStatus.PathComplete) continue;

                Vector3 toEnemy = currentTarget.position - transform.position;
                toEnemy.y = 0f;
                Vector3 direction = Quaternion.Euler(0, Random.Range(-40f, 40f), 0) * toEnemy.normalized;
                TryLedgeJumpCheck(direction, Random.Range(2f, 5f));
            }
        }

        private void TryLedgeJumpCheck(Vector3 direction, float distance)
        {
            Vector3 startPos = transform.position + Vector3.up * 1f;
            Vector3 forwardEnd = startPos + direction * distance;

            if (Physics.BoxCast(startPos, new Vector3(0.18f, 0.18f, 0.5f), direction, out _, Quaternion.LookRotation(direction), distance, groundLayer))
                return;

            if (Physics.Raycast(forwardEnd, Vector3.down, out RaycastHit groundHit, HUNTER_JUMP_DROP + 1f, groundLayer))
            {
                float dropDist = startPos.y - groundHit.point.y;
                if (dropDist < -0.1f) return;
                if (Physics.CheckBox(groundHit.point + Vector3.up * 0.6f, new Vector3(0.4f, 0.4f, 0.6f), Quaternion.LookRotation(direction), groundLayer))
                    return;
                if (dropDist > 1f)
                    JumpTo(groundHit.point);
            }
        }

        private void HandleMindControlInput()
        {
            if (!mindControl) return;
            if (isDead) return;
            if (!canMove) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (keyboard == null || mouse == null) return;

            Vector3 movementInput = Vector3.zero;
            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;
            mindControlMovementInput = movementInput.normalized;

            bool isShiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            bool isCrouchHeld = keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed;
            mindControlSpeed = isCrouchHeld ? isShiftHeld ? CanterSpeed : WalkSpeed : ProwlSpeed;

            MoveType newMoveType = isCrouchHeld ? MoveType.Prowl : isShiftHeld ? MoveType.Canter : MoveType.Default;
            if (newMoveType != moveType && canMove)
            {
                moveType = newMoveType;
                ResetAnimationsMovement();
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
                    Plant();
            }
            else if (!plantPressed && mindControlPlantDebounce)
            {
                mindControlPlantDebounce = false;
                if (isPlanted || isShooting)
                    UnPlant();
            }

            bool spacePressed = keyboard.spaceKey.isPressed;
            if (spacePressed && !mindControlChargeDebounce)
            {
                mindControlChargeDebounce = true;
                if (!isCharging && currentTarget != null && CanSee(currentTarget))
                    ChargeAtTarget();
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
                    Vector3 jumpTarget = transform.position + jumpDir * 8f;
                    JumpTo(NavMesh.SamplePosition(jumpTarget, out NavMeshHit hit, 3f, NavMesh.AllAreas) ? hit.position : jumpTarget);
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
                case MoveType.Default: agent.speed = WalkSpeed; break;
                case MoveType.Prowl: agent.speed = ProwlSpeed; break;
                case MoveType.Canter: agent.speed = CanterSpeed; break;
            }

            if (mindControlMovementInput.magnitude > 0.1f && mindControlCamera != null)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;
                cameraForward.y = 0;
                cameraRight.y = 0;
                cameraForward.Normalize();
                cameraRight.Normalize();

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z + cameraRight * mindControlMovementInput.x).normalized;
                agent.velocity = worldMovement * agent.speed;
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
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 0.5f, 4f, 18f);
        }

        public float lastBoundCheck = 0f;
        public float boundCheckInterval = 0.012f;
        public Vector3 currentFlechetteTarget;

        protected override void Update()
        {
            if (isBeingMindControlled)
            {
                if (agent && agent.isOnNavMesh)
                {
                    if (canMove && !isJumping)
                    {
                        var gait = agent.speed == CanterSpeed ? MoveType.Canter : MoveType.Default;
                        if (!possessedGaitStarted || moveType != gait)
                        {
                            possessedGaitStarted = true;
                            moveType = gait;
                            ResetAnimationsMovement();
                        }
                    }
                    UpdateMovementAnimation();
                }
                if (!IsDead && possessedVolley && isShooting)
                {
                    if (isMiniStrider && flechettesQueued < volleySize && Time.time >= possessedTriggerTimeout)
                        UnPlant();
                    else
                        RunVolley(null, possessedFlechetteAim);
                }
                return;
            }
            if (possessedVolley) UnPlant();
            possessedGaitStarted = false;
            if (mindControl)
            {
                HandleMindControlCameraInput();
                HandleMindControlInput();
                HandleMindControlMovement();
            }

            if (!isPlanted && isShooting)
                isShooting = false;

            if (currentTarget != null)
            {
                Vector3 aim = currentTarget.position + new Vector3(0, currentTarget.GetComponent<GNPC>() != null ? 0f : -1.15f, 0);
                targetLookat = enemyVisible || mindControl ? aim : lastKnownTargetPosition;
            }

            if (!canMove && agent.enabled && agent.isOnNavMesh && !isCharging)
                agent.SetDestination(transform.position);

            HandleOffMeshLink();

            if (Time.time - lastBoundCheck >= boundCheckInterval)
            {
                centreOfBoundries = skinnedMeshRenderers[0].bounds.center;
                lastBoundCheck = Time.time;
            }

            UpdateMoveFacing();
            UpdateYaw(Time.deltaTime);

            if (!isMiniStrider)
            {
                if (!isCharging && !isWarning && currentTarget != null)
                    LookAt(targetLookat, 3);
                else if (ChestTransform)
                    ChestTransform.localRotation = Quaternion.Slerp(ChestTransform.localRotation, Quaternion.identity, Time.deltaTime * eyeLookAtSmoothing * 0.6f);
            }

            Transform volleyTarget = currentStriderThreat != null ? currentStriderThreat.transform : currentTarget;
            if (currentStriderThreat != null && volleyTarget != null)
                targetLookat = volleyTarget.position + new Vector3(0, -1.15f, 0);

            if (!isMiniStrider)
            {
                if (isShooting && volleyTarget != null)
                {
                    RunVolley(volleyTarget);
                    currentFlechetteTarget = Vector3.MoveTowards(currentFlechetteTarget, targetLookat, 6f * Time.deltaTime);
                    if (isPlanted && !CanSee(volleyTarget) && Time.time - lastSeenEnemyTime > 0.5f)
                        UnPlant();
                }
                else
                {
                    currentFlechetteTarget = targetLookat;
                }
                UpdateRunAndShoot();
            }
            else if (isShooting && volleyTarget != null)
            {
                float dist = Vector3.Distance(volleyTarget.position, transform.position);
                if (!CanSee(volleyTarget) || dist > HUNTER_FLECHETTE_MAX || dist <= HUNTER_MELEE_REACH)
                {
                    UnPlant();
                }
                else
                {
                    MiniStriderShoot(volleyTarget);
                    currentFlechetteTarget = volleyTarget.position + new Vector3(0, -1.15f, 0);
                }
            }

            AnimationUpdate();
        }

        public void MiniStriderShoot(Transform target)
        {
            if (target == null) return;
            if (Time.time < nextFlechetteTime) return;
            lastShootEye = 1 - lastShootEye;
            Transform eye = lastShootEye == 0 ? eyeTop : eyeBottom;
            ShootFlechette(lastShootEye == 0, Quaternion.LookRotation((target.position - eye.position).normalized));
            nextFlechetteTime = Time.time + 0.1f;
        }

        private void RunVolley(Transform target, Vector3? possessedAim = null)
        {
            if (!target && !possessedAim.HasValue) return;
            if (Time.time < nextFlechetteTime) return;

            bool done = false;
            if (flechettesQueued > 0)
            {
                bool wasClamped = FireVolleyShot(target, possessedAim);
                if (isMiniStrider && possessedAim.HasValue)
                {
                    flechettesQueued = volleySize - 1;
                    nextFlechetteTime = Time.time + .1f;
                    return;
                }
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
                if (!possessedAim.HasValue)
                {
                    DelayRangedAttackers(1f, 2f);
                    nextRangeAttackTime = Time.time + Random.Range(1f, 2f);
                }
                UnPlant();
            }
        }

        private bool FireVolleyShot(Transform target, Vector3? possessedAim)
        {
            int shotNum = volleySize - flechettesQueued;
            lastShootEye = 1 - lastShootEye;
            Transform eye = lastShootEye == 0 ? eyeTop : eyeBottom;

            Vector3 vecTarget = possessedAim ?? (enemyVisible ? targetLookat : lastKnownTargetPosition);
            bool isStrider = currentStriderThreat != null;

            if (isStrider && target != null && target.TryGetComponent(out Rigidbody busterBody))
            {
                float time = Vector3.Distance(eye.position, target.position) / (2000f * HU);
                vecTarget = target.position + busterBody.velocity * time * 1.5f;
            }
            else if (!possessedAim.HasValue && target != null && shotNum < 3 && Vector3.Distance(transform.position, target.position) > 200f * HU)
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
                    vecTarget = target.position + (36f * HU) * (3 - shotNum) * missDir;
                }
                else
                {
                    vecTarget = target.position + (36f * HU) * (3 - shotNum) * targetForward;
                }
            }

            Vector3 dir = (vecTarget - eye.position).normalized;
            dir = Quaternion.Euler(Random.Range(-2f, 2f), Random.Range(-2f, 2f), 0f) * dir;
            bool clamped = !isMiniStrider && ClampShootDir(ref dir);

            ShootFlechette(lastShootEye == 0, Quaternion.LookRotation(dir));
            return clamped;
        }

        private bool ClampShootDir(ref Vector3 dir)
        {
            Vector3 fwd2D = new Vector3(transform.forward.x, 0, transform.forward.z);
            Vector3 dir2D = new Vector3(dir.x, 0, dir.z);
            float dot = Vector3.Dot(fwd2D.normalized, dir2D.normalized);
            if (dot >= 0.5f) return false;

            float pitch = Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            float side = Mathf.Sign(Vector3.Cross(fwd2D, dir2D).y);
            dir = Quaternion.AngleAxis(60f * side, Vector3.up) * fwd2D.normalized;
            dir = Quaternion.AngleAxis(-pitch, Vector3.Cross(Vector3.up, dir)) * dir;
            dir.Normalize();
            return true;
        }

        private void UpdateRunAndShoot()
        {
            runAndShoot = false;
            if (!IsEscorting || isPlanted || isShooting || isCharging || isMelee || isJumping || currentTarget == null || !enemyVisible)
            {
                runAndShootQueued = 0;
                return;
            }
            if (!agent.enabled || agent.velocity.sqrMagnitude < 0.25f)
                return;
            float dist = Vector3.Distance(transform.position, currentTarget.position);
            if (dist > HUNTER_FLECHETTE_MAX || dist < HUNTER_FLECHETTE_MIN)
                return;

            runAndShoot = true;
            FaceTowards(targetLookat);
            if (Time.time < nextRunAndShootTime)
                return;
            if (runAndShootQueued <= 0)
                runAndShootQueued = 4;

            lastShootEye = 1 - lastShootEye;
            Vector3 dir = (targetLookat - (lastShootEye == 0 ? eyeTop : eyeBottom).position).normalized;
            ClampShootDir(ref dir);
            ShootFlechette(lastShootEye == 0, Quaternion.LookRotation(dir));
            runAndShootQueued--;
            nextRunAndShootTime = runAndShootQueued > 0 ? Time.time + flechetteDelay : Time.time + 1f + 2f * Random.Range(0f, 0.25f);
        }

        private bool TryGlideToDestination(Vector3 destination) => JumpTo(destination);

        public bool JumpTo(Vector3 targetPosition, float maxUp = HUNTER_JUMP_RISE, float maxDown = HUNTER_JUMP_DROP, float maxDist = HUNTER_JUMP_DIST)
        {
            if (!canMove || isCharging || isPlanted || isJumping) return false;

            float rise = targetPosition.y - transform.position.y;
            if (rise > maxUp || -rise > maxDown)
                return false;

            Vector3 flat = targetPosition - transform.position;
            flat.y = 0f;
            if (flat.magnitude > maxDist)
                return false;

            StartCoroutine(GlideJumpRoutine(targetPosition, CalculateGlide(targetPosition)));
            return true;
        }

        private Vector3 CalculateGlide(Vector3 targ)
        {
            Vector3 start = transform.position;
            float distance = Vector3.Distance(start, targ);
            float apex = Mathf.Max(start.y, targ.y) + Mathf.Max(0.6f, distance * 0.15f);
            Vector3 mid = (start + targ) * 0.5f;
            mid.y = apex;
            return mid;
        }

        private IEnumerator GlideJumpRoutine(Vector3 target, Vector3 glide)
        {
            agent.enabled = false;
            canMove = false;
            isJumping = true;

            animator.CrossFade("Jump", 0.1f);

            Vector3 start = transform.position;
            const float gravity = 18f;
            float tUp = Mathf.Sqrt(2f * Mathf.Max(0.01f, glide.y - start.y) / gravity);
            float tDown = Mathf.Sqrt(2f * Mathf.Max(0.01f, glide.y - target.y) / gravity);
            float time = Mathf.Max(0.2f, tUp + tDown);
            Vector3 horizontal = new Vector3(target.x - start.x, 0f, target.z - start.z);
            float vy = gravity * tUp;
            FaceTowards(target);

            float elapsed = 0f;
            bool landingPlayed = false;
            while (elapsed < time)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Min(elapsed, time);
                transform.position = start + horizontal * (t / time) + Vector3.up * (vy * t - 0.5f * gravity * t * t);
                UpdateYaw(Time.deltaTime);
                if (!landingPlayed && time - elapsed < 0.25f)
                {
                    landingPlayed = true;
                    animator.CrossFade("AboutToLand", 0.1f);
                }
                yield return null;
            }

            transform.position = target;
            animator.CrossFade("JumpLand", 0.1f);

            yield return new WaitForSeconds(0.65f);

            isJumping = false;
            canMove = true;
            agent.enabled = true;
            agent.Warp(target);
            if (hasResumeDestination)
            {
                hasResumeDestination = false;
                agent.SetDestination(resumeDestination);
            }

            ResetAnimationsMovement();
        }

        private void HandleOffMeshLink()
        {
            if (!agent.enabled || !agent.isOnOffMeshLink || isJumping)
                return;
            OffMeshLinkData link = agent.currentOffMeshLinkData;
            Vector3 end = link.endPos;
            resumeDestination = agent.destination;
            hasResumeDestination = true;
            agent.CompleteOffMeshLink();
            if (!JumpTo(end, HUNTER_JUMP_RISE * 2f, HUNTER_JUMP_DROP * 2f, HUNTER_JUMP_DIST * 2f))
            {
                hasResumeDestination = false;
                agent.Warp(end);
                agent.SetDestination(resumeDestination);
            }
        }

        private void UpdateMovementAnimation()
        {
            Vector3 localVelocity = transform.InverseTransformDirection(agent.velocity) / Mathf.Max(.01f, agent.speed);
            animator.SetFloat("MoveX", localVelocity.x, 0.1f, Time.deltaTime);
            animator.SetFloat("MoveZ", localVelocity.z, 0.1f, Time.deltaTime);
        }

        public void AnimationUpdate()
        {
            UpdateMovementAnimation();

            if (isMiniStrider)
                return;

            if (currentTarget != null && enemyVisible)
            {
                LookAt(targetLookat, 0);
            }
            else
            {
                if (Time.time >= nextEyeDartTime)
                {
                    nextEyeDartTime = Time.time + Random.Range(1f, 3f);
                    eyeDartOffset = transform.right * Random.Range(-3f, 3f) + Vector3.up * Random.Range(-1.5f, 1f);
                }
                LookAt(transform.position + transform.forward * 8f + Vector3.up * 1.5f + eyeDartOffset, 0);
            }
        }

        public void Plant() => Plant(false);

        private void Plant(bool possessed)
        {
            if (!CanPlantHere(transform.position)) return;
            if (isPlanted || unPlanting) return;
            possessedVolley = possessed;
            canMove = false;
            if (agent.enabled && agent.isOnNavMesh) agent.SetDestination(transform.position);
            animator.CrossFade("Plant", isMiniStrider ? 0.07f : 0.1f);
            followPathType = FollowPathType.LookAtTarget;
            lastPlantShootTime = Time.time;

            this.DelayedAction(1.05f, () =>
            {
                if (IsDead || unPlanting || !isPlanted || (possessed && !possessedVolley)) return;
                FreezeFeet(true);
            });

            this.DelayedAction(isMiniStrider ? 1.14f : 0.55f, () =>
            {
                if (IsDead || (possessed && !possessedVolley)) return;
                Transform target = currentStriderThreat != null ? currentStriderThreat.transform : currentTarget;
                if (possessed || (target != null && CanSee(target) && CanConeSee(target)))
                {
                    isPlanted = true;
                    isShooting = true;
                    followPathType = FollowPathType.LookAtTarget;

                    volleySize = 8;
                    float initialDelay = currentStriderThreat != null ? 0f : firstFlechetteDelay;
                    flechettesQueued = volleySize;
                    clampedShotsInARow = 0;
                    nextFlechetteTime = Mathf.Max(nextFlechetteTime, Time.time + initialDelay);
                    missLeft = Random.value > 0.5f;

                    if (isMiniStrider)
                        nextFlechetteTime = Time.time + 0.05f;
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
                if (h == null || h == this || h.currentTarget != currentTarget) continue;
                float next = Time.time + Random.Range(minDelay, maxDelay);
                if (next > h.nextRangeAttackTime)
                    h.nextRangeAttackTime = next;
            }
        }

        public int CountRangedAttackers()
        {
            int n = 0;
            foreach (var h in currentPack)
                if (h != null && (h.isShooting || h.isPlanted) && h.currentTarget == currentTarget) n++;
            return n;
        }

        public bool unPlanting = false;

        public void UnPlant()
        {
            if (unPlanting) return;

            animator.CrossFade("UnPlant", 0.2f);
            isShooting = false;
            possessedVolley = false;
            unPlanting = true;
            FreezeFeet(false);
            this.DelayedAction(1.05f, () =>
            {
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
            if (isMiniStrider)
                return true;
            Vector3 centre = pos + Vector3.up * 0.7f + transform.forward * 0.2f;
            Collider[] hits = Physics.OverlapBox(centre, new Vector3(0.45f, 0.45f, 0.9f), transform.rotation, groundLayer, QueryTriggerInteraction.Ignore);
            foreach (Collider c in hits)
            {
                if (c.transform.IsChildOf(transform) || c.attachedRigidbody && !c.attachedRigidbody.isKinematic)
                    continue;
                if (c.GetComponentInParent<GNPC>())
                    continue;
                return false;
            }
            return true;
        }

        public void ResetAnimationsMovement()
        {
            switch (moveType)
            {
                case MoveType.Default: SetDefaultWalk(); break;
                case MoveType.Prowl: SetProwl(); break;
                case MoveType.Canter: SetCanter(); break;
            }
        }

        public float meleeCooldown = HUNTER_MELEE_DELAY;
        private float lastMeleeTime = -100f;
        public int lastMeleeAnim = 0;
        private bool isMelee = false;

        public void MeleeTarget(bool stingers) => MeleeTarget(stingers, null);

        private void MeleeTarget(bool stingers, Vector3? possessedAim)
        {
            if (isMelee) return;
            isMelee = true;
            canMove = false;
            lastMeleeTime = Time.time;
            nextMeleeTime = Time.time + HUNTER_MELEE_DELAY;
            if (agent.enabled && agent.isOnNavMesh) agent.SetDestination(transform.position);

            string animName;
            HunterFootIK arm = null;
            if (isMiniStrider)
            {
                animName = "MeleeLeft";
                lastMeleeAnim = 0;
            }
            else
            {
                animName = stingers ? "MeleeStings" : lastMeleeAnim == 0 ? "MeleeRight" : "MeleeLeft";
                lastMeleeAnim = 1 - lastMeleeAnim;
            }
            if (!stingers)
                arm = lastMeleeAnim == 1 ? rightFootIK : leftFootIK;
            if (arm) arm.SetAnimated(true);

            animator.CrossFade(animName, 0.1f);
            if (MeleeAnnounce.Length > 0)
            {
                audioSource.clip = MeleeAnnounce[0];
                audioSource.Play();
            }

            HunterFootIK strikingArm = arm;
            this.DelayedAction(0.56f, () =>
            {
                Transform victim = possessedAim.HasValue
                    ? isBeingMindControlled ? PossessionAimVictim(possessedAim.Value, HUNTER_MELEE_REACH) : null
                    : currentTarget;
                if (!IsDead && victim && victim.position.isCloseTo(transform.position, HUNTER_MELEE_REACH) && IsFacing(victim.position, 0.5f))
                {
                    audioSource.clip = null;
                    audioSource.Stop();
                    bool npc = victim.GetComponent<GNPC>() != null;
                    DamageTarget(victim, stingers && npc ? 400f : 20f);
                    PlayClips(MeleeHit);
                    PlayClips(TackleHit);
                    if (Random.value < 0.25f) PlayClips(Gloat);
                    if (GlobalGorillaTransform && victim.root == GlobalGorillaTransform.root)
                    {
                        GTHealth.Instance.Knockback(transform.position, 3f, Vector3.Distance(transform.position, GlobalGorillaTransform.position));
                        BloodSystem.SplashBlood(strikingArm ? strikingArm.footTarget.position : victim.position, 2.5f);
                    }
                }
            });

            this.DelayedAction(stingers ? 2f : 1.10f, () =>
            {
                isMelee = false;
                canMove = true;
                if (strikingArm) strikingArm.SetAnimated(false);
                ResetAnimationsMovement();
            });
        }

        public void Tackle()
        {
            if (currentTarget == null) return;
            if (!currentTarget.TryGetComponent(out GNPC targetNpc)) return;
            StartCoroutine(TackleCorutinue(targetNpc));
        }

        public float forwardDistance = 0.20f;

        public IEnumerator TackleCorutinue(GNPC npc)
        {
            canMove = false;
            animator.CrossFade("FangTackle", 0.1f);
            PlayClips(Gloat);
            float tackleDuration = 0.20f;
            float elapsed = 0f;
            Transform fangParent = transform.FindBone("ragdollParent");
            while (elapsed < tackleDuration)
            {
                transform.position += transform.forward * (forwardDistance / tackleDuration * Time.deltaTime);
                elapsed += Time.deltaTime;
                yield return null;
            }
            PlayClips(TackleHit);
            GameObject ragdoll = npc.CreateRagdoll(Vector3.zero, fangParent, false);
            this.DelayedAction(0.01f, () => { Destroy(npc.gameObject); });
            yield return new WaitForSeconds(0.99f);
            ragdoll.transform.SetParent(null);
            foreach (Rigidbody rb in ragdoll.GetComponentsInChildren<Rigidbody>())
            {
                rb.isKinematic = false;
                rb.AddForce(transform.forward * 2f, ForceMode.VelocityChange);
            }
            yield return new WaitForSeconds(1.86f);
            canMove = true;
            ResetAnimationsMovement();
        }

        public void DamageTarget(float damage) => DamageTarget(currentTarget, damage);

        private void DamageTarget(Transform victim, float damage)
        {
            if (!victim) return;
            if (GPhys.PhysNetwork.PhysNetworking.DamageFromPossession(this, victim.GetComponentInParent<VRRig>(), damage, GTHealth.DamageType.Slash)) return;
            if (victim.TryGetComponent(out GNPC targetNpc))
                targetNpc.TakeDamage(damage, "Hunter");
            else if (GlobalGorillaTransform && victim.root == GlobalGorillaTransform.root)
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Slash, "Hunter");
        }

        public bool ShouldCharge(Vector3 startPos, Vector3 endPos, bool useTime, bool checkForCancel)
        {
            if (isMiniStrider) return false;
            if (currentTarget == null) return false;
            if (!checkForCancel)
            {
                Vector2 flat = new Vector2(endPos.x - startPos.x, endPos.z - startPos.z);
                if (flat.sqrMagnitude < HUNTER_CHARGE_MIN * HUNTER_CHARGE_MIN || flat.sqrMagnitude > HUNTER_CHARGE_MAX * HUNTER_CHARGE_MAX)
                    return false;
            }
            if (useTime && Time.time < lastChargeTime) return false;

            Vector3 from = new Vector3(startPos.x, transform.position.y + 0.6f, startPos.z);
            Vector3 to = new Vector3(endPos.x, endPos.y, endPos.z);
            Vector3 dir = to - from;
            dir.y = 0f;
            float length = dir.magnitude;
            if (length < 0.01f) return false;
            dir /= length;
            float width = 0.45f;
            Vector3 targetPos = new Vector3(to.x, from.y, to.z) - dir * width;
            float probe = Vector3.Distance(from, targetPos);

            if (Physics.BoxCast(from, new Vector3(width, 0.5f, width), dir, out RaycastHit hit, Quaternion.LookRotation(dir), probe, groundLayer, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.root == currentTarget.root)
                    return true;
                if (Vector3.Distance(centreOfBoundries, hit.point) < HUNTER_CHARGE_MIN)
                    return false;
                if ((hit.point - targetPos).sqrMagnitude < (64f * HU) * (64f * HU))
                    return Mathf.Abs(hit.point.y - targetPos.y) < StepHeight() + 0.3f;
                if (hit.transform.GetComponentInParent<GNPC>())
                    return true;
                if (hit.rigidbody && !hit.rigidbody.isKinematic)
                    return true;
                return false;
            }

            if (NavMesh.Raycast(transform.position, new Vector3(endPos.x, transform.position.y, endPos.z), out NavMeshHit navHit, NavMesh.AllAreas))
            {
                if ((navHit.position - endPos).sqrMagnitude > (64f * HU) * (64f * HU) * 4f)
                    return false;
            }

            float hullHeight = 2.2f;
            return Mathf.Abs(endPos.y - transform.position.y) <= hullHeight * 0.7f;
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
            FaceTowards(targetLookat);
            animator.CrossFade("ChargeStart", 0.2f);
            if (agent.enabled && agent.isOnNavMesh) agent.SetDestination(transform.position);
            agent.velocity = Vector3.zero;
            PlayClips(PreCharge);

            this.DelayedAction(2.01f, () =>
            {
                if (!IsDead && isCharging)
                    StartCoroutine(HandleCharge());
            });
        }

        public IEnumerator HandleCharge()
        {
            float chargeDuration = 8f;
            float startTime = Time.time;
            bool hitSomething = false;
            bool hitTarget = false;
            bool exceededRange = false;
            chargeIntro = false;
            Transform chargeTarget = currentTarget;

            Vector3 dir = transform.forward;
            dir.y = 0f;
            dir.Normalize();

            animator.CrossFade("Charging", 0.2f);
            followPathType = FollowPathType.HandledElsewhere;
            while (Time.time - startTime < chargeDuration && !hitSomething)
            {
                if (chargeTarget == null || currentTarget != chargeTarget || IsDead)
                    break;
                if (chargeTarget.TryGetComponent(out GNPC targetNpc) && targetNpc.IsDead)
                    break;
                followPathType = FollowPathType.HandledElsewhere;

                Vector3 toTarget = chargeTarget.position - transform.position;
                toTarget.y = 0;

                if (toTarget.sqrMagnitude > 0.01f)
                    dir = Vector3.RotateTowards(dir, toTarget.normalized, 50f * Mathf.Deg2Rad * Time.deltaTime, 0f);
                dir = ChargeSteer(dir);
                desiredFacing = dir;
                hasDesiredFacing = true;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 50f * Time.deltaTime);

                if (agent.enabled) agent.Move(dir * chargeSpeed * Time.deltaTime);

                if (EnemyIsRightInFrontOfMe(chargeTarget))
                {
                    ChargeDamage(chargeTarget);
                    hitSomething = true;
                    hitTarget = true;
                    break;
                }

                if (Vector3.Dot(transform.forward, toTarget.normalized) < 0.25f)
                {
                    exceededRange = true;
                    break;
                }

                Vector3 rayOrigin = transform.position + new Vector3(0, 1.0f, 0);
                if (Physics.SphereCast(rayOrigin, 0.35f, dir, out RaycastHit hit, 0.9f, groundLayer, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
                {
                    if (hit.transform.root != chargeTarget.root)
                    {
                        GNPC npc = hit.transform.GetComponentInParent<GNPC>();
                        if (npc is Hunter)
                        {
                            break;
                        }
                        if (npc)
                            npc.TakeDamage(250f, "Hunter");
                        if (hit.rigidbody && !hit.rigidbody.isKinematic)
                        {
                            hit.rigidbody.AddForceAtPosition(dir * 12f, hit.point, ForceMode.VelocityChange);
                            yield return null;
                            continue;
                        }
                        hitSomething = true;
                        break;
                    }
                }

                yield return null;
            }

            float startChargeEndTime = Time.time;
            float timeToWaitTilReset = 0f;
            if (hitTarget)
            {
                PlayClips(ChargeHitEnemy);
            }
            else if (hitSomething)
            {
                PlayClips(ChargeHitWorld);
                try
                {
                    GlobalEffects.ScreenEffects.Instance.INTERN_SCREENSHAKE(transform.position, 16f, 4f, 1f, 400f * HU, false);
                }
                catch (Exception e) { Log.Chatty($"Hunter screenshake shrugged off {e.GetType().Name}: {e.Message}"); }
                animator.CrossFade("ChargeCrash", 0.1f);
                agent.velocity = Vector3.zero;
                timeToWaitTilReset = 2.22f;
                Vector3 hold = transform.position;
                while (Time.time - startChargeEndTime < timeToWaitTilReset)
                {
                    if (agent.enabled) agent.Warp(hold);
                    yield return null;
                }
                timeToWaitTilReset = 0f;
            }
            else if (exceededRange)
            {
                animator.CrossFade("ChargeMissSlide", 0.1f);
                float slideTime = 1.05f;
                float slideStart = Time.time;
                while (Time.time - slideStart < slideTime)
                {
                    float t = (Time.time - slideStart) / slideTime;
                    if (agent.enabled) agent.Move(dir * Mathf.Lerp(chargeSpeed, 0f, t) * Time.deltaTime);
                    yield return null;
                }
            }

            this.DelayedAction(timeToWaitTilReset, () =>
            {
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

        private Vector3 ChargeSteer(Vector3 dir)
        {
            float probe = chargeSpeed * 0.15f * 4f;
            Vector3 origin = transform.position + Vector3.up * 0.8f;
            Vector3 left = Quaternion.Euler(0f, -45f, 0f) * dir;
            Vector3 right = Quaternion.Euler(0f, 45f, 0f) * dir;
            float leftFrac = ProbeFraction(origin, left, probe);
            float rightFrac = ProbeFraction(origin, right, probe);
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 steer = Vector3.zero;
            if (leftFrac < 1f) steer += side * 0.5f * (1f - leftFrac);
            if (rightFrac < 1f) steer -= side * 0.5f * (1f - rightFrac);
            Vector3 result = (dir + steer);
            result.y = 0f;
            return result.sqrMagnitude > 0.0001f ? result.normalized : dir;
        }

        private float ProbeFraction(Vector3 origin, Vector3 dir, float length)
        {
            if (Physics.Raycast(origin, dir, out RaycastHit hit, length, groundLayer, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform) && (currentTarget == null || hit.transform.root != currentTarget.root))
                return hit.distance / length;
            return 1f;
        }

        private bool EnemyIsRightInFrontOfMe(Transform enemy)
        {
            Vector3 to = enemy.position - transform.position;
            if (to.sqrMagnitude > HUNTER_CHARGE_HIT_DIST * HUNTER_CHARGE_HIT_DIST * 0.35f)
                return false;
            to.y = 0f;
            return Vector3.Dot(transform.forward, to.normalized) >= 0.8f;
        }

        private void ChargeDamage(Transform target)
        {
            if (target.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(250f, "Hunter");
                return;
            }
            DamageTarget(target, 20f);
            if (GlobalGorillaTransform && target.root == GlobalGorillaTransform.root)
                GTHealth.Instance.Knockback(transform.position, 5f, Vector3.Distance(transform.position, GlobalGorillaTransform.position));
        }

        public void PlayClips(params AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return;
            AudioClip clip = clips[Random.Range(0, clips.Length)];
            if (clip == null || audioSource == null) return;
            audioSource.PlayOneShot(clip);
        }

        public void PlayClip(AudioClip clip)
        {
            if (clip == null || audioSource == null) return;
            audioSource.PlayOneShot(clip);
        }

        public void SetDestination(Vector3 destination, MoveType moveType = MoveType.Default, FollowPathType followPathType = FollowPathType.LookAtTarget)
        {
            if (!canMove || !agent.enabled || !agent.isOnNavMesh)
                return;

            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 6f, NavMesh.AllAreas))
                agent.SetDestination(hit.position);
            else
                agent.SetDestination(destination);

            if (moveType != MoveType.DontChange && moveType != this.moveType)
            {
                if (moveType == MoveType.Prowl && isMiniStrider)
                    moveType = MoveType.Default;
                this.moveType = moveType;
                ResetAnimationsMovement();
            }
            this.followPathType = followPathType;
        }

        private void Stop()
        {
            if (agent.enabled && agent.isOnNavMesh)
                agent.SetDestination(transform.position);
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

        private bool possessedVolley, possessedGaitStarted;
        private float possessedTriggerTimeout;
        private Vector3 possessedFlechetteAim;

        protected internal override bool UsesNativePossessedGait => true;
        protected internal override bool PossessedMovementLocked => isMelee || possessedVolley || unPlanting;
        protected internal override float PossessedGroundSpeed(float speed, bool sprint) => sprint ? CanterSpeed : WalkSpeed;
        protected internal override float PossessedAttackInterval => .08f;
        protected internal override bool PossessedMoveExternally => isJumping;

        protected internal override bool TryPossessedJump(Vector3 direction)
        {
            if (isJumping || !agent || !agent.isOnNavMesh) return false;
            return NavMesh.SamplePosition(transform.position + direction * 2.8f, out var landing, 1f,
                       new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask }) && JumpTo(landing.position);
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            possessedFlechetteAim = PossessionAimPoint(aim, 100f);
            possessedTriggerTimeout = Time.time + .18f;
            if (canMove && !possessedVolley && !isJumping) Plant(true);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (!canMove || isJumping || PossessedMovementLocked) return true;
            MeleeTarget(!isMiniStrider && PossessionAimVictim(aim, HUNTER_MELEE_REACH), aim);
            return true;
        }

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
            ShootLibrary.Instance.FireShot(isMiniStrider ? BulletType.AR2 : BulletType.HunterFlechette, basePos, basePos + directionVector * 100f, transform, (v, h, s) => { }, isMiniStrider ? ShootLibrary.Instance.ShotDamageMultiplier(BulletType.AR2, 3f) : 1f, new() { transform });
            if (muzzle) GPhys.PhysNetwork.NpcParticleRelay.Play(this, muzzle);

            PlayClip(FireMinigun);
        }

        public bool CanConeSee(Transform target)
        {
            if (target == null) return false;
            Vector3 toTarget = target.position - transform.position;
            toTarget.y = 0f;
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            return Vector3.Angle(fwd, toTarget) <= 30f;
        }

        public bool CanSee(Transform target)
        {
            if (target == null) return false;

            Vector3 targetPos = target.position;
            Vector3 a = flechetteTop != null ? flechetteTop.position : centreOfBoundries;
            Vector3 b = flechetteBottom != null ? flechetteBottom.position : centreOfBoundries;
            return LineOfSight(a, target, targetPos) || LineOfSight(b, target, targetPos);
        }

        private bool LineOfSight(Vector3 origin, Transform target, Vector3 targetPos)
        {
            Vector3 dir = targetPos - origin;
            float dist = dir.magnitude;
            if (dist < 0.001f) return true;
            RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist, groundLayer, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            Transform blocker = null;
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(transform) || hit.transform.GetComponent<ShootLibraryProjectile>() != null)
                    continue;
                if (hit.distance < best)
                {
                    best = hit.distance;
                    blocker = hit.transform;
                }
            }
            return blocker == null || blocker.root == target.root;
        }

        public float eyeLookAtSmoothing = 5f;

        public void LookAt(Vector3 position, int type, float turnSpeed = 0f)
        {
            switch (type)
            {
                case 0:
                    if (!isMiniStrider && eyeTop && eyeBottom)
                    {
                        Quaternion offset = Quaternion.Euler(0, 90f, 0);
                        eyeTop.rotation = Quaternion.Slerp(eyeTop.rotation, Quaternion.LookRotation(position - eyeTop.position) * offset, Time.deltaTime * eyeLookAtSmoothing);
                        eyeBottom.rotation = Quaternion.Slerp(eyeBottom.rotation, Quaternion.LookRotation(position - eyeBottom.position) * offset, Time.deltaTime * eyeLookAtSmoothing);
                    }
                    break;

                case 1:
                    FaceTowards(position);
                    break;

                case 2:
                    if (!isMiniStrider)
                        LookAt(position, 0, turnSpeed);
                    LookAt(position, 1, turnSpeed);
                    break;

                case 3:
                    if (!isMiniStrider && ChestTransform)
                    {
                        Vector3 local = transform.InverseTransformDirection(position - ChestTransform.position);
                        float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -45f, 45f);
                        float pitch = Mathf.Clamp(Mathf.Atan2(-local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -45f, 45f);
                        Quaternion targetRotation = transform.rotation * Quaternion.Euler(pitch, yaw, 0f);
                        float damping = currentTarget != null ? 0.8f : 0.6f;
                        ChestTransform.rotation = Quaternion.Slerp(ChestTransform.rotation, targetRotation, Time.deltaTime * eyeLookAtSmoothing * damping);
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

        public Vector3 that;

        private IEnumerator PlayWarningAndSetTarget(Transform target, bool isFirstContact, float delay = 0f)
        {
            currentTarget = target;
            lastKnownTargetPosition = target.position;
            lastSeenEnemyTime = Time.time;
            ChangeState(State.Hunt);
            if (delay > 0f)
                yield return new WaitForSeconds(delay);

            if (!isMiniStrider && canMove && !isCharging && !isPlanted)
            {
                isWarning = true;
                that = transform.position;
                FaceTowards(target.position);
                float turnUntil = Time.time + 0.6f;
                while (Time.time < turnUntil && !IsFacing(target.position, 0.9f))
                {
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(desiredFacing), 350f * Time.deltaTime);
                    yield return null;
                }
                animator.CrossFade("Angry", 0.1f);
                PlayClips(isFirstContact ? FoundEnemy : FoundEnemyAck);
                yield return new WaitForSeconds(0.07f);
                FreezeFeet(true);
                yield return new WaitForSeconds(2.08f - 0.07f);
                FreezeFeet(false);
                isWarning = false;
                moveType = MoveType.Canter;
                SetCanter();
            }
            else
            {
                PlayClips(isFirstContact ? FoundEnemy : FoundEnemyAck);
                moveType = MoveType.Canter;
                SetCanter();
            }
            warningCoroutine = null;
        }

        public void LateUpdate()
        {
            if (isBeingMindControlled)
            {
                if (!isMiniStrider && !IsDead)
                {
                    Vector3 aim = transform.position + PossessionViewDirection * 25f;
                    LookAt(aim, 0);
                    LookAt(aim, 3);
                }
                return;
            }
            if (mindControl && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
            }

            if (isWarning && agent.enabled)
                agent.Warp(that);
            if (chargeIntro && agent.enabled)
            {
                agent.Warp(chargeTargetPosition);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(FlatDir(targetLookat)), 350f * Time.deltaTime);
            }

            if (!shouldBleed && currentHealth <= maxHealth * HUNTER_BLEED_FRACTION && BleedingParticle != null && !IsDead)
            {
                shouldBleed = true;
                bloodDrip = SourceEffects.Attach("blood_drip_synth_01", BleedingParticle.transform);
                if (bloodDrip == null) BleedingParticle.Play();
                else nextBloodSpurt = Time.time + 0.1f;
            }
            if (bloodDrip == null) return;
            if (IsDead)
            {
                bloodDrip.Stop();
                bloodDrip = null;
            }
            else if (Time.time >= nextBloodSpurt)
            {
                nextBloodSpurt = Time.time + Random.Range(0.6f, 1.5f);
                Vector3 direction = Random.onUnitSphere;
                SourceEffects.Play("blood_spurt_synth_01", EyePosition() + direction * (HUNTER_HEAD_RADIUS * HU), Quaternion.LookRotation(direction));
            }
        }

        private const float HUNTER_HEAD_RADIUS = 16f;
        private Maps.Source.SourceParticleEffect bloodDrip;
        private float nextBloodSpurt;

        public override void OnBleedEffect(Vector3 hit, float size = 1f)
        {
            Vector3 away = hit - centreOfBoundries;
            if (isMiniStrider || SourceEffects.Play("blood_impact_synth_01", hit, Quaternion.LookRotation(away.sqrMagnitude > 0.0001f ? away : Vector3.up)) == null)
            {
                base.OnBleedEffect(hit, size);
                return;
            }
            SourceEffects.Attach("blood_impact_synth_01_arc_parent", eyeTop ? eyeTop : transform);
        }

        private Vector3 FlatDir(Vector3 to)
        {
            Vector3 d = to - transform.position;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward;
        }

        private void UpdateTargetDetection()
        {
            if (currentTarget != null)
            {
                enemyVisible = CanSee(currentTarget);
                if (enemyVisible)
                {
                    lastSeenEnemyTime = Time.time;
                    lastKnownTargetPosition = currentTarget.position;
                }
                if (SourceMapCanTarget?.Invoke(currentTarget) == false || currentTarget.TryGetComponent(out GNPC deadNpc) && deadNpc.IsDead)
                {
                    currentTarget = null;
                    enemyVisible = false;
                }
            }
            else
            {
                enemyVisible = false;
            }

            if (Time.time < individualTargetCheckTime) return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistanceSqr = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (!IsCombineEnemy(target)) continue;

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
                if (currentTarget == null && warningCoroutine == null)
                {
                    bool packAlreadyKnows = currentPack.Any(h => h != this && h.currentTarget == bestTarget);
                    warningCoroutine = StartCoroutine(PlayWarningAndSetTarget(bestTarget, !packAlreadyKnows));
                    if (!packAlreadyKnows)
                    {
                        foreach (Hunter h in currentPack)
                        {
                            if (h == this || h.currentTarget != null || h.warningCoroutine != null || h.IsDead) continue;
                            h.warningCoroutine = h.StartCoroutine(h.PlayWarningAndSetTarget(bestTarget, false, Random.Range(0f, 0.75f)));
                        }
                    }
                }
                else if (currentTarget != bestTarget && currentTarget != null && !enemyVisible)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;
                    lastSeenEnemyTime = Time.time;
                    ChangeState(State.Hunt);
                }
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr && Time.time - lastSeenEnemyTime > 5f)
                    currentTarget = null;
            }

            if (currentStriderThreat == null && !isMiniStrider)
            {
                SomethingThatsAgainstStriders closestThreat = null;
                float closestThreatDistanceSqr = float.MaxValue;
                foreach (var threat in StriderBuster.AllStriderBusters.ToArray())
                {
                    if (threat == null || !threat.inUse) continue;
                    float distSqr = (transform.position - threat.transform.position).sqrMagnitude;
                    if (distSqr > HUNTER_FLECHETTE_MAX * HUNTER_FLECHETTE_MAX) continue;
                    if (!CanSee(threat.transform)) continue;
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
            var allHunters = cachedNPCs.OfType<Hunter>().Where(h => h != null && !h.IsDead);
            currentPack = allHunters
                .Where(h => (h.EscortTarget == EscortTarget) && (h.transform.position - transform.position).sqrMagnitude < packDetectionRadius * packDetectionRadius * (IsEscorting ? 9f : 1f))
                .ToList();

            if (!currentPack.Contains(this))
                currentPack.Add(this);
        }

        private void ChangeState(State state)
        {
            if (currentState == state) return;
            currentState = state;
            changingPosition = false;
            if (state == State.Patrol || state == State.Idle)
            {
                everSawTarget = false;
                nextPatrolTime = Time.time;
            }
        }

        protected override void Think()
        {
            if (isDead) return;
            if (mindControl) return;

            UpdatePack();
            UpdateGlobalTargetCache();
            UpdateTargetDetection();

            if (currentState != State.Hunt && Random.value < 0.01f)
                PlayClips(Idle);

            if (IsEscorting && EscortTarget != null && EscortTarget.IsDead)
                SetEscortTarget(null);

            if (currentTarget == null && currentState == State.Hunt)
                ChangeState(IsEscorting ? State.ProtectStrider : State.Patrol);

            if (IsEscorting && currentTarget == null)
                ChangeState(State.ProtectStrider);

            switch (currentState)
            {
                case State.Idle:
                    Stop();
                    break;

                case State.Patrol:
                    HandlePatrol();
                    break;

                case State.ProtectStrider:
                    HandleEscort();
                    break;

                case State.Hunt:
                    if (!isWarning)
                        HandleHunt();
                    break;
            }
            HunterSquad.DistributeFreeHunters();
        }

        private void HandlePatrol()
        {
            if (!canMove || isJumping)
                return;
            if (agent.hasPath && agent.remainingDistance > 0.6f)
                return;
            if (Time.time < nextPatrolTime)
                return;
            if (FindWanderPoint(72f * HU, 432f * HU, out Vector3 point))
                SetDestination(point, MoveType.Default, FollowPathType.LookAtDestination);
            nextPatrolTime = Time.time + Random.Range(0f, 3f) + 1f;
        }

        private void HandleEscort()
        {
            if (EscortTarget == null || !canMove || isJumping)
                return;
            NavMeshAgent striderAgent = EscortTarget.agent;
            Vector3 goal = (striderAgent != null && striderAgent.enabled ? striderAgent.destination : EscortTarget.transform.position) + escortOffset;
            Vector3 striderGround = new Vector3(EscortTarget.transform.position.x, transform.position.y, EscortTarget.transform.position.z);
            bool far = (transform.position - striderGround).sqrMagnitude > EscortDistance * EscortDistance;
            if (!agent.hasPath || (agent.destination - goal).sqrMagnitude > 4f)
                SetDestination(goal, far ? MoveType.Canter : MoveType.Default, FollowPathType.LookAtDestination);
        }

        private bool FindWanderPoint(float min, float max, out Vector3 point)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 r = Random.insideUnitCircle.normalized * Random.Range(min, max);
                Vector3 p = transform.position + new Vector3(r.x, 0f, r.y);
                if (NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas) &&
                    !NavMesh.Raycast(transform.position, hit.position, out _, NavMesh.AllAreas))
                {
                    point = hit.position;
                    return true;
                }
            }
            point = transform.position;
            return false;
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
            if (currentState == State.Idle)
                Stop();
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

        public float lastChargeTime = -100f;
        public float chargeCooldown = 10f;
        public float minFlechetteRange = HUNTER_FLECHETTE_MIN;
        public float maxFlechetteRange = HUNTER_FLECHETTE_MAX;
        public int maxConcurrentVolleys = HUNTER_MAX_RANGED_ATTACKERS;

        public void HandleHunt()
        {
            if (isJumping || currentTarget == null) return;
            if (isPlanted || unPlanting || isMelee || isCharging || !canMove) return;

            if (IsEscorting && Time.time > EscortReturnTime)
            {
                Vector3 striderGround = new Vector3(EscortTarget.transform.position.x, transform.position.y, EscortTarget.transform.position.z);
                if ((transform.position - striderGround).sqrMagnitude > (HUNTER_FLECHETTE_MAX * 3f) * (HUNTER_FLECHETTE_MAX * 3f) * 0.25f)
                {
                    HandleEscort();
                    return;
                }
            }

            if (currentStriderThreat != null)
            {
                if (currentStriderThreat && currentStriderThreat.inUse && CanSee(currentStriderThreat.transform))
                {
                    targetLookat = currentStriderThreat.transform.position;
                    FaceTowards(targetLookat);
                    if (IsFacing(targetLookat, HUNTER_FACING_DOT))
                        Plant();
                }
                else
                {
                    currentStriderThreat = null;
                    isDefendingStrider = false;
                }
                return;
            }

            if (isTargetingADoor)
            {
                if (currentTargetDoor != null && !currentTargetDoor.isOpen)
                {
                    SetDestination(currentTargetDoor.transform.position, MoveType.DontChange, FollowPathType.LookAtTarget);
                    return;
                }
                isTargetingADoor = false;
                currentTargetDoor = null;
            }

            float distance = Vector3.Distance(transform.position, currentTarget.position);

            if (enemyVisible)
            {
                everSawTarget = true;
                lastSawTarget = Time.time;
            }

            if (enemyVisible && distance < HUNTER_MELEE_REACH && Time.time >= nextMeleeTime && IsFacing(currentTarget.position, 0.5f))
            {
                MeleeTarget(currentTarget.GetComponent<GNPC>() != null);
                return;
            }

            if (enemyVisible && Time.time >= lastChargeTime && !currentPack.Any(h => h != this && h.isCharging) && ShouldCharge(transform.position, currentTarget.position, true, false))
            {
                lastChargeTime = Time.time + 1f;
                if (Random.value < 0.25f)
                {
                    lastChargeTime = Time.time + 10f + Random.Range(0f, 2.5f) + Random.Range(0f, 2.5f);
                    ChargeAtTarget();
                    return;
                }
            }

            if (CanRangeAttack(distance))
            {
                if (!IsFacing(targetLookat, HUNTER_FACING_DOT))
                {
                    Stop();
                    FaceTowards(targetLookat);
                    return;
                }
                if (CountRangedAttackers() < maxConcurrentVolleys)
                {
                    DelayRangedAttackers(0.25f, 0.95f);
                    changingPosition = false;
                    Plant();
                    return;
                }
            }

            if (enemyVisible && distance < HUNTER_FLECHETTE_MIN && Time.time < nextMeleeTime)
            {
                Vector3 away = transform.position - currentTarget.position;
                away.y = 0f;
                SetDestination(transform.position + away.normalized * (HUNTER_FLECHETTE_MIN * 1.5f), MoveType.Canter, FollowPathType.LookAtTarget);
                return;
            }

            if (heavyDamage && Time.time >= nextSidestepTime)
            {
                heavyDamage = false;
                nextSidestepTime = Time.time + Random.Range(1f, 3f);
                if (TrySidestep())
                    return;
            }

            if (enemyVisible && ShouldFlank())
            {
                TryStartFlank();
                return;
            }
            if (isFlanking)
            {
                if (Time.time - flankStartTime < flankDuration && (transform.position - flankTargetPosition).sqrMagnitude > 1f)
                    return;
                isFlanking = false;
            }

            if (!enemyVisible || distance > HUNTER_FLECHETTE_MAX)
            {
                changingPosition = false;
                if (!everSawTarget || Time.time - lastSeenEnemyTime > 5f)
                {
                    if (Time.time - lastScanSound > randomScanInterval)
                    {
                        PlayClips(Scan);
                        randomScanInterval = Random.Range(4f, 7f);
                        lastScanSound = Time.time;
                    }
                }
                if (Time.time - lastSeenEnemyTime > timeToStartScanning)
                {
                    currentTarget = null;
                    return;
                }
                Vector3 chaseGoal = enemyVisible ? currentTarget.position : lastKnownTargetPosition;
                if (!agent.hasPath || (agent.destination - chaseGoal).sqrMagnitude > 1f)
                    SetDestination(chaseGoal, everSawTarget ? MoveType.Canter : MoveType.Prowl, FollowPathType.LookAtTarget);
                return;
            }

            if (!CanPlantHere(transform.position))
            {
                if (FindWanderPoint(1.5f, 4f, out Vector3 spot))
                    SetDestination(spot, MoveType.Canter, FollowPathType.LookAtTarget);
                return;
            }

            if (!changingPosition)
            {
                changingPosition = true;
                changePositionWaitUntil = -1f;
                if (FindWanderPoint(72f * HU, 432f * HU, out Vector3 point))
                    SetDestination(point, MoveType.Canter, FollowPathType.LookAtTarget);
            }
            else if (changePositionWaitUntil < 0f && (!agent.hasPath || agent.remainingDistance < 0.6f))
            {
                changePositionWaitUntil = Time.time + 5f;
                FaceTowards(targetLookat);
            }
            else if (changePositionWaitUntil > 0f)
            {
                FaceTowards(targetLookat);
                if (Time.time > changePositionWaitUntil)
                    changingPosition = false;
            }
        }

        private bool CanRangeAttack(float distance)
        {
            if (isMiniStrider)
                return enemyVisible && distance <= HUNTER_FLECHETTE_MAX && distance > HUNTER_MELEE_REACH && Time.time >= nextRangeAttackTime;
            return enemyVisible && Time.time >= nextRangeAttackTime && distance >= HUNTER_FLECHETTE_MIN && distance <= HUNTER_FLECHETTE_MAX && CanPlantHere(transform.position);
        }

        private bool TrySidestep()
        {
            float side = Random.value < 0.5f ? -1f : 1f;
            for (int i = 0; i < 2; i++, side = -side)
            {
                Vector3 p = transform.position + transform.right * side * Random.Range(HUNTER_SIDESTEP_MIN, HUNTER_SIDESTEP_MAX);
                if (NavMesh.SamplePosition(p, out NavMeshHit hit, 1f, NavMesh.AllAreas) && !NavMesh.Raycast(transform.position, hit.position, out _, NavMesh.AllAreas))
                {
                    SetDestination(hit.position, MoveType.Canter, FollowPathType.LookAtTarget);
                    return true;
                }
            }
            return false;
        }

        private bool isFlanking = false;
        private Vector3 flankTargetPosition;
        private float flankStartTime = 0f;
        private float flankDuration = 4f;
        private float lastAttemptedFlankTime = -100f;
        private static readonly float FlankCooldown = 6f;

        private bool ShouldFlank()
        {
            if (isFlanking || Time.time - lastAttemptedFlankTime < FlankCooldown)
                return false;
            if (currentPack.Count < 2)
                return false;
            return !currentPack.Any(h => h != this && h.isFlanking) && Random.value < 0.3f;
        }

        public override Color GetBloodColor()
        {
            return Color.white;
        }

        private void TryStartFlank()
        {
            Vector3 enemyPos = currentTarget.position;
            Vector3 toHunter = transform.position - enemyPos;
            toHunter.y = 0f;
            toHunter.Normalize();

            float side = Random.value > 0.5f ? 1f : -1f;
            float desiredRange = Mathf.Clamp(Vector3.Distance(transform.position, enemyPos), HUNTER_FLECHETTE_MIN * 2f, HUNTER_FLECHETTE_MAX * 0.6f);

            Vector3 bestFlank = Vector3.zero;
            float bestScore = -1f;
            for (int i = 0; i < 5; i++)
            {
                float angle = side * (30f + i * 20f);
                Vector3 candidate = enemyPos + Quaternion.AngleAxis(angle, Vector3.up) * toHunter * desiredRange;
                if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 3f, NavMesh.AllAreas))
                    continue;
                if (Physics.Linecast(hit.position + Vector3.up * 1.6f, enemyPos, out RaycastHit block, groundLayer, QueryTriggerInteraction.Ignore) && block.transform.root != currentTarget.root)
                    continue;

                float minDist = float.MaxValue;
                foreach (var h in currentPack)
                {
                    if (h == this) continue;
                    minDist = Mathf.Min(minDist, (hit.position - h.transform.position).sqrMagnitude);
                }
                if (minDist > bestScore)
                {
                    bestScore = minDist;
                    bestFlank = hit.position;
                }
            }

            lastAttemptedFlankTime = Time.time;
            if (bestScore < 0f)
                return;

            flankTargetPosition = bestFlank;
            isFlanking = true;
            flankStartTime = Time.time;
            SetDestination(flankTargetPosition, MoveType.Canter, FollowPathType.LookAtTarget);
            PlayClips(FlankAnnounce);
        }

        public override void Gib()
        {
            wasGibbed = true;
            Die();
        }

        public bool wasGibbed = false;

        protected override void OnDie()
        {
            PlayClips(Death);
            FreezeFeet(false);
            if (!isMiniStrider && !wasGibbed)
                StartCoroutine(DeathAnim());
            // CNPC_Hunter::Explode
            else if (!isMiniStrider && HL2FXLibrary.Ready)
                HL2FXLibrary.Instance.StriderBlood(EyePosition(), Vector3.up, 4f);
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
            if (isMiniStrider || isJumping || isCharging)
                return;
            if (isPlanted || isShooting)
                UnPlant();
            Vector3 staggerDir = Vector3.zero;
            canMove = false;
            switch (dir)
            {
                case StaggerDirection.E: staggerDir = transform.right; break;
                case StaggerDirection.S: staggerDir = -transform.forward; break;
                case StaggerDirection.N: staggerDir = transform.forward; break;
                case StaggerDirection.W: staggerDir = -transform.right; break;
            }
            agent.velocity = Vector3.zero;
            animator.CrossFade("Stagger" + dir, 0.1f);
            StartCoroutine(StaggerSplineRoutine(staggerDir));
        }

        public void StaggerFrom(Vector3 force)
        {
            force.y = 0f;
            if (force.sqrMagnitude < 0.0001f)
            {
                Stagger((StaggerDirection)Random.Range(0, 4));
                return;
            }
            force.Normalize();
            float f = Vector3.Dot(transform.forward, force);
            float r = Vector3.Dot(transform.right, force);
            if (Mathf.Abs(f) >= Mathf.Abs(r))
                Stagger(f > 0f ? StaggerDirection.N : StaggerDirection.S);
            else
                Stagger(r > 0f ? StaggerDirection.E : StaggerDirection.W);
        }

        private IEnumerator StaggerSplineRoutine(Vector3 direction)
        {
            float elapsed = 0f;
            Vector3 start = transform.position;
            Vector3 end = start + direction.normalized * staggerDistance;
            if (NavMesh.Raycast(start, end, out NavMeshHit edge, NavMesh.AllAreas))
                end = edge.position;
            while (elapsed < staggerDuration)
            {
                float t = elapsed / staggerDuration;
                if (agent.enabled) agent.Warp(Vector3.Lerp(start, end, staggerCurve.Evaluate(t)));
                canMove = false;
                elapsed += Time.deltaTime;
                yield return null;
            }
            canMove = true;
            if (agent.enabled) agent.Warp(end);
            ResetAnimationsMovement();
        }

        private float lastPainSoundTime = -100f;
        private float nextPainSoundDelay = 0.5f;
        private Vector3 lastDamageForce;

        public void TakeDamagey(float damage)
        {
            if (Time.time - lastPainSoundTime > nextPainSoundDelay)
            {
                PlayClips(Pain);
                lastPainSoundTime = Time.time;
                nextPainSoundDelay = Random.Range(0.5f, 1.2f);
            }

            float fraction = damage / Mathf.Max(1f, maxHealth);
            if (fraction >= 180f / 210f || (fraction >= 45f / 210f && Time.time >= nextHeavyDamageTime))
            {
                heavyDamage = true;
                nextHeavyDamageTime = Time.time + Random.Range(15f, 25f);
            }

            if (Time.time >= nextFlinchTime && !isWarning)
            {
                nextFlinchTime = Time.time + Random.Range(0.3f, 1.0f);
                animator.SetTrigger("Flinch");
            }

            if (IsEscorting && lastAttacker != null && lastAttacker.Length > 0 && !lastAttacker.Contains("Hunter"))
                EscortReturnTime = Time.time + Random.Range(15f, 25f);
        }

        private float ScaleDamage(float damage, GTHealth.DamageType type)
        {
            if (type == GTHealth.DamageType.Bullet)
                damage *= 0.6f;
            if (isCharging)
                damage *= 2f;
            return damage;
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type)
        {
            if (!CanTakeDamageOfType(type))
                return;
            damage = ScaleDamage(damage, type);
            base.TakeDamage(damage, type);
            if (isDead) return;
            TakeDamagey(damage);
            if (type == GTHealth.DamageType.Blast || type == GTHealth.DamageType.Crush)
                Stagger((StaggerDirection)Random.Range(0, 4));
        }

        public override void TakeDamage(float damage, GTHealth.DamageType type, Vector3 hitPoint, Vector3 normalHit)
        {
            if (!CanTakeDamageOfType(type))
            {
                SpawnRic(hitPoint, Quaternion.LookRotation(normalHit));
                return;
            }
            damage = ScaleDamage(damage, type);
            base.TakeDamage(damage, type, hitPoint, normalHit);
            if (isDead) return;
            lastDamageForce = transform.position - hitPoint;
            TakeDamagey(damage);
            if (type == GTHealth.DamageType.Blast || type == GTHealth.DamageType.Crush)
                StaggerFrom(lastDamageForce);
        }

        public override bool DeflectProjectiles() => isMiniStrider;

        public override bool CanTakeDamageOfType(GTHealth.DamageType type)
        {
            return !isMiniStrider || type == GTHealth.DamageType.Blast;
        }

        public override void HandleHint(Hint hint)
        {
            base.HandleHint(hint);
        }

        public bool isTargetingADoor = false;
        public Door currentTargetDoor = null;

        public void TargetDoor(Door door)
        {
            if (door != null && !door.isOpen)
            {
                isTargetingADoor = true;
                currentTargetDoor = door;
                SetDestination(door.transform.position, MoveType.DontChange, FollowPathType.LookAtDestination);
            }
        }

        public void DestroyDoor(Door door)
        {
            if (isMiniStrider || door == null)
                return;

            canMove = false;
            isMelee = true;
            if (agent.enabled && agent.isOnNavMesh) agent.SetDestination(transform.position);
            bool stingers = Random.value > 0.5f;
            string animName = stingers ? "MeleeStings" : lastMeleeAnim == 0 ? "MeleeRight" : "MeleeLeft";
            lastMeleeAnim = 1 - lastMeleeAnim;
            animator.CrossFade(animName, 0.1f);
            PlayClips(MeleeAnnounce);

            HunterFootIK arm = stingers ? null : lastMeleeAnim == 1 ? rightFootIK : leftFootIK;
            if (arm) arm.SetAnimated(true);

            this.DelayedAction(0.56f, () =>
            {
                if (door.DoorBounds.ClosestPoint(transform.position).isCloseTo(transform.position, HUNTER_MELEE_REACH))
                {
                    PlayClips(MeleeHit);
                    PlayClips(TackleHit);
                    Vector3 hitPoint = stingers ? door.DoorBounds.center : door.DoorBounds.ClosestPoint(arm ? arm.transform.position : transform.position);
                    door.DestroyDoor(transform.forward, hitPoint);
                }
            });

            this.DelayedAction(stingers ? 2f : 1.10f, () =>
            {
                isMelee = false;
                canMove = true;
                if (arm) arm.SetAnimated(false);
                ResetAnimationsMovement();
            });
        }

        public void SetEscortTarget(Strider strider)
        {
            if (strider != null)
            {
                if (EscortTarget == strider)
                    return;
                if (EscortTarget != null)
                    HunterSquad.RemoveFromSquad(this);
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
                if (currentState == State.ProtectStrider)
                    ChangeState(State.Patrol);
            }
        }

        private int SquadIndex()
        {
            if (EscortTarget == null || !HunterSquad.Squads.ContainsKey(EscortTarget)) return 0;
            return HunterSquad.Squads[EscortTarget].IndexOf(this);
        }

        protected override void OnDestroy()
        {
            HunterSquad.RemoveFromSquad(this);
            if (fallbackTarget != null)
                Destroy(fallbackTarget.gameObject);
            base.OnDestroy();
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
                if (!Squads[strider].Contains(hunter))
                    Squads[strider].Add(hunter);
            }

            public static void RemoveFromSquad(Hunter hunter)
            {
                foreach (var key in Squads.Keys.ToList())
                {
                    Squads[key].Remove(hunter);
                    if (Squads[key].Count == 0)
                        Squads.Remove(key);
                }
            }

            public static List<Hunter> GetFreeHunters()
            {
                return Plugin.EmulateFindGNPC().OfType<Hunter>().Where(h => h.EscortTarget == null && !h.isDead && !h.isMiniStrider).ToList();
            }

            public static void DistributeFreeHunters()
            {
                if (Time.time - LastDistributeTime < DistributeInterval) return;
                LastDistributeTime = Time.time;

                foreach (var key in Squads.Keys.ToList())
                {
                    if (key == null || key.IsDead)
                    {
                        foreach (Hunter h in Squads[key].ToList())
                            if (h) h.SetEscortTarget(null);
                        Squads.Remove(key);
                    }
                }

                var freeHunters = GetFreeHunters();
                var availableStriders = Plugin.SpawnedGNPCs_GNPCType.OfType<Strider>().Where(s => !s.IsDead).ToList();

                foreach (var strider in availableStriders)
                {
                    int needed = 3 - (Squads.ContainsKey(strider) ? Squads[strider].Count : 0);
                    while (needed > 0 && freeHunters.Count > 0)
                    {
                        Hunter closest = freeHunters.OrderBy(h => (h.transform.position - strider.transform.position).sqrMagnitude).First();
                        closest.SetEscortTarget(strider);
                        freeHunters.Remove(closest);
                        needed--;
                    }
                }
            }
        }
    }
}
