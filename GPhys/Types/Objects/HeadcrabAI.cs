using ExitGames.Client.Photon.StructWrapping;
using GorillaLocomotion;
using GPhys.Abstracts;
using System;
using System.Buffers.Text;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public enum HeadcrabType
    {
        Normal,
        Fast,
        Poison,
        Baby
    }

    public class HeadcrabAI : GNPC
    {
        public override string NpcClass => "Xen-Headcrab";
        public Transform player;

        public float detectRange = 12f;
        public float loseTargetRange = 18f;

        public float walkSpeed = 2f;
        public float runSpeed = 5f;
        public float turnSpeed = 10f;
        public float maxTurnRate = 30f; // degrees per second

        public float jumpForce = 6f;
        public float jumpDistance = 3f;
        public float jumpCooldown = 1.2f;
        public float jumpHeight = 1f;
        public AnimationCurve jumpCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        private float jumpStartTime;
        private float currentTurnRate;
        private Quaternion targetRotation;
        private bool isTurning = false;

        public float chaseJumpProbability = 0.3f;
        public float chaseDecisionInterval = 1.5f;

        public float attackDamage = 23f;
        public float attackRange = 1.6f;
        public float attackCooldown = 1.5f;

        public AudioSource audioSource;

        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        private bool canJump = true;
        private bool canAttack = true;
        private Vector3 lastKnownPlayerPosition;
        private float lastSoundTime;
        private const float soundInterval = 3f;
        private float lastStateChangeTime;
        private float patrolStateChangeInterval = 5f;
        private float lastChaseDecisionTime = 0f;

        public AudioClip[] HeadcrabidleSounds;
        public AudioClip[] HeadcrabattackSounds;
        public AudioClip[] PoisionScreams;
        public AudioClip[] poisionJunmps;
        public AudioClip[] HeadcrabdeathSounds;

        private enum State
        { Idle, Patrol, Alert, Chasing, Preparing, Jumping, Landing, Attacking, Dead, CrawlingFromCanister, ThreatDisplay, Panic, Burrowed }

        private State currentState = State.Idle;
        private State previousState;

        public HeadcrabType headcrabType = HeadcrabType.Normal;

        private Coroutine preparingCoroutine;
        private Coroutine attackingCoroutine;
        private Coroutine threatDisplayCoroutine;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float attackRangeSqr;
        private float jumpDistanceSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        private string currentAnimationState = "";

        private Vector3 cachedPlayerPosition;
        private float cachedDistanceToPlayer = float.MaxValue;
        private float lastDistanceCalculationTime;
        private readonly float distanceCalculationInterval = 0.1f;

        // Normal/Fast Headcrab animations
        public string idleAnimation = "headcrab_reference_skeleton_Idle01";
        public string runAnimation = "headcrab_reference_skeleton_Run1";
        public string attackAnimation = "headcrab_reference_skeleton_attack";
        public string deathAnimation = "headcrab_reference_skeleton_ragdoll";
        public string threatDisplayAnimation = "headcrab_reference_skeleton_rearup";

        // Turn animations
        public string turnLeftAnimation = "headcrab_reference_skeleton_turn_left";
        public string turnRightAnimation = "headcrab_reference_skeleton_turn_right";

        // Canister animations
        public string canisterClimbLeftAnimation = "headcrab_reference_skeleton_canister_left";
        public string canisterClimbCenterAnimation = "headcrab_reference_skeleton_canister_center";
        public string canisterClimbRightAnimation = "headcrab_reference_skeleton_canister_right";

        // Ceiling animations
        public string ceilingIdleAnimation = "headcrab_reference_skeleton_ceiling_idle";
        public string ceilingDetachAnimation = "headcrab_reference_skeleton_ceiling_detach";
        public string ceilingFallAnimation = "headcrab_reference_skeleton_ceiling_fall";
        public string ceilingLandAnimation = "headcrab_reference_skeleton_ceiling_land";

        // Simplified animations for other types
        public string idleAnimation_s = "Idle";
        public string walkAnimation_s = "Run";
        public string runAnimation_s = "Run";
        public string attackAnimation_s = "Jump";
        public string deathAnimation_s = "ragdoll";
        public string turnLeftAnimation_s = "TurnLeft";
        public string turnRightAnimation_s = "TurnRight";
        public string threatAnimation_s = "Threat";

        // Poison headcrab specific animations
        public string poisonIdleAnimation = "Idle";
        public string poisonWalkAnimation = "Walk";
        public string poisonRunAnimation = "Run";
        public string poisonAttackAnimation = "Jump";
        public string poisonThreatAnimation = "headcrabblack_reference_threat";
        public string poisonFlinchAnimation = "headcrabblack_reference_flinch";
        public string poisonPanicRunAnimation = "headcrabblack_reference_panic_run";

        // Baby headcrab animations
        public string babyIdleAnimation = "Idle";
        public string babyRunAnimation = "Run";
        public string babyAttackAnimation = "Jump";

        public Action onDeathOrDestroyed;
        public bool alreadyCalledEvent = false;

        private Transform fallbackTarget;
        public Ragdoll ragdoll;
        public bool RagdollJump = false;

        // Movement state tracking
        private bool isMovingForward = false;
        private float currentMoveSpeed = 0f;
        private Vector3 currentMoveDirection = Vector3.zero;
        private float panicTime = 0f;
        private bool isPanicState = false;

        public bool WillCrawlFromCanisterWhenSpawned = false;

        // Canister related
        private bool crawlFromCanister = false;
        private int canisterDirection = 1; // 0=left, 1=center, 2=right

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
                if (npc is Scientist sci && !sci.IsDead)
                {
                    sharedPotentialTargets.Add(sci.transform);
                }
                else if (npc is BarneyCalhoun barney && !barney.IsDead)
                {
                    sharedPotentialTargets.Add(barney.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private Transform FindNearestTarget()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distSqr = (target.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < detectRangeSqr)
                {
                    minDistSqr = distSqr;
                    nearest = target;
                }
            }
            if (nearest != null)
            {
                return nearest;
            }
            else
            {
                return fallbackTarget;
            }
        }

        protected override void InitializeGNPC()
        {
            maxHealth = 25f;
            base.InitializeGNPC();

            fallbackTarget = new GameObject("HeadcrabFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            rb = GetComponent<Rigidbody>();
            rb.interpolation = RigidbodyInterpolation.None;
            audioSource = gameObject.GetComponent<AudioSource>();
            lastStateChangeTime = Time.time;
            lastChaseDecisionTime = Time.time;

            detectRangeSqr = detectRange * detectRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            attackRangeSqr = attackRange * attackRange;
            jumpDistanceSqr = jumpDistance * jumpDistance;

            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            // Set turn rate based on headcrab type
            SetTurnRateForType();

            switch (headcrabType)
            {
                case HeadcrabType.Fast:
                    this.RagdollCounterpart = Plugin.Instance.HeadcrabCounterpart;
                    break;

                case HeadcrabType.Poison:
                    this.RagdollCounterpart = Plugin.Instance.PoisonHeadcrabCounterpart;
                    break;

                case HeadcrabType.Baby:
                    this.RagdollCounterpart = Plugin.Instance.BabyHeadcrabCounterpart;
                    break;

                case HeadcrabType.Normal:
                    this.RagdollCounterpart = Plugin.Instance.SlowHeadcrabCounterpart;
                    break;
            }

            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = null;

                switch (headcrabType)
                {
                    case HeadcrabType.Fast:
                        baseRB = FindBone("HCfast.body", obj.transform)?.GetComponent<Rigidbody>();
                        FindBone("headcrab_reference")?.gameObject.SetActive(false);
                        break;

                    case HeadcrabType.Poison:
                        baseRB = FindBone("HCblack.body", obj.transform)?.GetComponent<Rigidbody>();
                        FindBone("headcrabblack_reference")?.gameObject.SetActive(false);
                        break;

                    case HeadcrabType.Baby:
                        baseRB = FindBone("bebcrab_root", obj.transform)?.GetComponent<Rigidbody>();
                        FindBone("bebcrab_baby_headcrab")?.gameObject.SetActive(false);
                        break;

                    case HeadcrabType.Normal:
                        baseRB = FindBone("HeadcrabClassic.HipControl", obj.transform)?.GetComponent<Rigidbody>();
                        FindBone("headcrabclassic_reference")?.gameObject.SetActive(false);
                        break;
                }

                if (baseRB != null)
                {
                    baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);
                }

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });

                Destroy(obj.GetComponent<Collider>());
                Destroy(obj.GetComponent<Rigidbody>());
            };

            if (WillCrawlFromCanisterWhenSpawned)
            {
                CrawlFromCanister();
            }
        }

        private void SetTurnRateForType()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast:
                    maxTurnRate = 150f; // Fast headcrabs turn quickly
                    break;
                case HeadcrabType.Poison:
                    maxTurnRate = 90f; // Poison headcrabs turn fast
                    break;
                case HeadcrabType.Baby:
                    maxTurnRate = 45f;
                    break;
                case HeadcrabType.Normal:
                    maxTurnRate = 30f;
                    break;
            }
        }

        protected override void Update()
        {
            base.Update();

            if (isDead) return;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                player = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            if (player == null && currentState != State.Idle && currentState != State.Patrol)
            {
                currentState = State.Idle;
            }

            float distanceToPlayerSqr = GetDistanceToPlayerSquared();

            // Handle panic state for poison headcrabs
            if (isPanicState && Time.time > panicTime)
            {
                isPanicState = false;
                currentState = State.Chasing;
            }

            if (distanceToPlayerSqr <= attackRangeSqr && !isPanicState && threatDisplayCoroutine == null)
            {
                currentState = State.Attacking;
            }

            UpdateTurning();
            UpdateState(distanceToPlayerSqr);
            HandleState(distanceToPlayerSqr);

            if (UnityEngine.Random.Range(0f, 1f) < 0.02f)
            {
                PlayRandomSounds();
            }
        }

        private void UpdateTurning()
        {
            if (isTurning && player != null)
            {
                Vector3 targetDirection = (player.position - transform.position).normalized;
                targetDirection.y = 0;

                Vector3 currentForward = transform.forward;
                currentForward.y = 0;
                currentForward.Normalize();

                float angleToTarget = Vector3.SignedAngle(currentForward, targetDirection, Vector3.up);
                float absTurnAngle = Mathf.Abs(angleToTarget);

                if (absTurnAngle > 1f) // Still need to turn
                {
                    float turnThisFrame = Mathf.Min(maxTurnRate * Time.deltaTime, absTurnAngle);
                    float turnDirection = Mathf.Sign(angleToTarget);

                    transform.Rotate(0, turnDirection * turnThisFrame, 0);

                    // Set appropriate turn animation
                    if (currentAnimationState != (turnDirection > 0 ? GetTurnRightAnim() : GetTurnLeftAnim()))
                    {
                        SetAnimation(turnDirection > 0 ? GetTurnRightAnim() : GetTurnLeftAnim());
                    }
                }
                else
                {
                    isTurning = false;
                }
            }
        }

        private string GetTurnLeftAnim()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: return turnLeftAnimation;
                case HeadcrabType.Poison: return turnLeftAnimation_s;
                default: return turnLeftAnimation_s;
            }
        }

        private string GetTurnRightAnim()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: return turnRightAnimation;
                case HeadcrabType.Poison: return turnRightAnimation_s;
                default: return turnRightAnimation_s;
            }
        }

        private float GetDistanceToPlayerSquared()
        {
            if (player == null) return float.MaxValue;

            if (Time.time - lastDistanceCalculationTime > distanceCalculationInterval)
            {
                cachedPlayerPosition = player.position;
                Vector3 diff = cachedPlayerPosition - transform.position;
                cachedDistanceToPlayer = diff.sqrMagnitude;
                lastDistanceCalculationTime = Time.time;
            }

            return cachedDistanceToPlayer;
        }

        private float GetDistanceToPlayer()
        {
            return Mathf.Sqrt(GetDistanceToPlayerSquared());
        }

        protected override void Think()
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            SetAnimation(GetDeathAnimation());
            PlaySound(HeadcrabdeathSounds);

            onDeathOrDestroyed?.Invoke();
            alreadyCalledEvent = true;

            Destroy(gameObject, 3f);
        }

        public void OnDestroy()
        {
            if (!alreadyCalledEvent)
            {
                onDeathOrDestroyed?.Invoke();
                alreadyCalledEvent = true;
            }
            if (fallbackTarget != null)
            {
                Destroy(fallbackTarget.gameObject);
            }
        }

        protected override void HandleStateChange()
        {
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
                HandleStateChange();
            }
        }

        public void StartPanicState(float duration)
        {
            isPanicState = true;
            panicTime = Time.time + duration;
            currentState = State.Panic;
        }

        public void CrawlFromCanister()
        {
            crawlFromCanister = true;
            canisterDirection = UnityEngine.Random.Range(0, 3);
            currentState = State.CrawlingFromCanister;
            StartCoroutine(CanisterCrawl());
        }

        public IEnumerator CanisterCrawl()
        {
            if (!crawlFromCanister || currentState != State.CrawlingFromCanister)
                yield break;

            SetAnimation(GetCanisterAnimation());

            rb.isKinematic = true;

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            float animationLength = GetCanisterAnimationLength();

            yield return new WaitForSeconds(animationLength);
            // teleport headcrab to skinnedmeshrenderer's bounds center so it doesnt just teleport to origin
            Transform skinnedMesh = null;
            skinnedMesh = GetComponentInChildren<SkinnedMeshRenderer>()?.transform;
            if (skinnedMesh != null)
            {
                Bounds meshBounds = skinnedMesh.GetComponent<SkinnedMeshRenderer>().bounds;
                transform.position = meshBounds.center;
            }
            yield return new WaitForSeconds(0.02f);

            rb.isKinematic = false;
            if (bodyCollider != null)
                bodyCollider.enabled = true;

            crawlFromCanister = false;

            currentState = State.Idle;

            Vector3 randomDirection = UnityEngine.Random.insideUnitCircle.normalized;
            Vector3 pushDirection = new Vector3(randomDirection.x, 0, randomDirection.y);

            rb.AddForce(pushDirection * 2f + Vector3.up * 1f, ForceMode.Impulse);

            // set rotation up and down to zero
            Vector3 euler = transform.rotation.eulerAngles;
            euler.x = 0;
            euler.z = 0;
            transform.rotation = Quaternion.Euler(euler);

            Debug.Log($"Headcrab {name} finished crawling from canister (direction: {canisterDirection})");
        }

        public void ApplyHeadcrab()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast:
                    jumpCooldown = 0.4f;
                    walkSpeed = 3f;
                    runSpeed = 6f;
                    break;

                case HeadcrabType.Normal:
                    walkSpeed = 1f;
                    runSpeed = 1.9f;
                    jumpForce = 9f;
                    jumpHeight = 1.4f;
                    attackDamage = 23f;
                    maxHealth = 50;
                    currentHealth = maxHealth;
                    break;

                case HeadcrabType.Baby:
                    walkSpeed = 2.5f;
                    runSpeed = 1f;
                    jumpForce = 4f;
                    jumpHeight = 1f;
                    attackDamage = 5f;
                    maxHealth = 20;
                    currentHealth = maxHealth;
                    attackCooldown = 2f;
                    break;

                case HeadcrabType.Poison:
                    walkSpeed = 0.7f;
                    runSpeed = 1.2f;
                    jumpForce = 7f;
                    jumpHeight = 1.8f;
                    attackDamage = 1f;
                    maxHealth = 80;
                    currentHealth = maxHealth;
                    attackCooldown = 3.5f;
                    break;
            }

            jumpDistanceSqr = jumpDistance * jumpDistance;
        }

        private void UpdateState(float distanceToPlayerSqr)
        {
            previousState = currentState;

            // Handle canister crawling first
            if (crawlFromCanister && currentState == State.CrawlingFromCanister)
            {
                this.rb.isKinematic = true;
                return; // Let the coroutine handle this
            }

            switch (currentState)
            {
                case State.Idle:
                    if (player == null) return;
                    if (CanSeePlayer() && distanceToPlayerSqr <= detectRangeSqr)
                    {
                        // Show threat display before attacking if we have the animation
                        if (headcrabType == HeadcrabType.Fast || headcrabType == HeadcrabType.Poison)
                        {
                            currentState = State.ThreatDisplay;
                        }
                        else
                        {
                            currentState = State.Chasing;
                        }
                    }
                    else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.3f)
                    {
                        currentState = State.Patrol;
                        lastStateChangeTime = Time.time;
                    }
                    break;

                case State.ThreatDisplay:
                    // Transition to chasing after threat display
                    if (threatDisplayCoroutine == null)
                    {
                        threatDisplayCoroutine = StartCoroutine(ThreatDisplayRoutine());
                    }
                    break;

                case State.Patrol:
                    if (player == null) return;
                    if (CanSeePlayer() && distanceToPlayerSqr <= detectRangeSqr)
                        currentState = State.Chasing;
                    else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.2f)
                    {
                        currentState = State.Idle;
                        lastStateChangeTime = Time.time;
                    }
                    break;

                case State.Alert:
                    if (player == null) return;
                    if (distanceToPlayerSqr <= detectRangeSqr)
                        currentState = State.Chasing;
                    else if (distanceToPlayerSqr > loseTargetRangeSqr)
                        currentState = State.Idle;
                    break;

                case State.Panic:
                    if (!isPanicState)
                        currentState = State.Chasing;
                    break;

                case State.Chasing:
                    if (player == null) return;
                    if (distanceToPlayerSqr > loseTargetRangeSqr)
                        currentState = State.Idle;
                    else if (distanceToPlayerSqr <= jumpDistanceSqr && canJump && isGrounded)
                        currentState = State.Preparing;
                    else if (canJump && isGrounded && Time.time - lastChaseDecisionTime > chaseDecisionInterval)
                    {
                        lastChaseDecisionTime = Time.time;
                        if (UnityEngine.Random.Range(0f, 1f) < chaseJumpProbability)
                        {
                            currentState = State.Preparing;
                        }
                    }
                    break;

                case State.Preparing:
                    if (preparingCoroutine == null)
                        preparingCoroutine = StartCoroutine(PrepareToJump());
                    break;

                case State.Jumping:
                    if (Time.time - jumpStartTime > CalculateJumpDuration(lastJumpTraj))
                    {
                        currentState = State.Idle;
                        break;
                    }
                    if (player != null && distanceToPlayerSqr <= attackRangeSqr)
                    {
                        currentState = State.Attacking;
                    }
                    if (isGrounded)
                        currentState = State.Landing;
                    break;

                case State.Landing:
                    if (player == null) return;
                    if (distanceToPlayerSqr <= attackRangeSqr && canAttack)
                        currentState = State.Attacking;
                    else if (distanceToPlayerSqr > attackRangeSqr)
                        currentState = State.Chasing;
                    break;

                case State.Attacking:
                    if (attackingCoroutine == null)
                        attackingCoroutine = StartCoroutine(PerformAttack());
                    break;
            }
        }

        private IEnumerator ThreatDisplayRoutine(bool changeStateAfter = true)
        {
            // play anim
            animator.Play(GetThreatAnimation());
            this.DelayedAction(0.17f, () => PlaySound(PoisionScreams));
            yield return new WaitForSeconds(headcrabType == HeadcrabType.Fast ? 0.69f : 1.19f);
            if (changeStateAfter)
            { currentState = State.Chasing; }
            threatDisplayCoroutine = null;
        }

        private float CalculateJumpDuration(Vector3 targetPosition)
        {
            Vector3 direction = targetPosition - transform.position;
            float horizontalDistance = new Vector2(direction.x, direction.z).magnitude;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float verticalVelocity = jumpHeight * jumpForce;
            float timeVertical = verticalVelocity > 0 ? (2f * verticalVelocity) / gravity : 0.5f;

            float horizontalSpeed = runSpeed > 0 ? runSpeed : 1f;
            float timeHorizontal = horizontalSpeed > 0 ? horizontalDistance / horizontalSpeed : 0.5f;

            return Mathf.Clamp(Mathf.Max(timeVertical, timeHorizontal), 0f, 6f);
        }

        private void HandleState(float distanceToPlayerSqr)
        {
            if (player == null && currentState != State.Patrol && currentState != State.Idle) return;

            switch (currentState)
            {
                case State.Idle:
                    SetAnimation(GetIdleAnimation());
                    break;

                case State.Patrol:
                    SetAnimation(GetMoveAnimation());
                    Patrol();
                    break;

                case State.Alert:
                    SetAnimation(GetThreatAnimation());
                    LookAtPlayer();
                    break;

                case State.ThreatDisplay:
                    SetAnimation(GetThreatAnimation());
                    LookAtPlayer();
                    break;

                case State.Panic:
                    if (headcrabType == HeadcrabType.Poison)
                        SetAnimation(poisonPanicRunAnimation);
                    else
                        SetAnimation(GetRunAnimation());
                    PanicMovement();
                    break;

                case State.Chasing:
                    SetAnimation(GetRunAnimation());
                    ChasePlayer();
                    break;

                case State.Preparing:
                    SetAnimation(GetThreatAnimation());
                    LookAtPlayer();
                    break;

                case State.Jumping:
                    SetAnimation(GetAttackAnimation());
                    break;

                case State.Landing:
                    SetAnimation(GetIdleAnimation());
                    break;

                case State.Attacking:
                    SetAnimation(GetAttackAnimation());
                    break;

                case State.CrawlingFromCanister:
                    //SetAnimation(GetCanisterAnimation());
                    break;
            }
        }

        private string GetIdleAnimation()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: return idleAnimation;
                case HeadcrabType.Poison: return poisonIdleAnimation;
                case HeadcrabType.Baby: return babyIdleAnimation;
                default: return idleAnimation_s;
            }
        }

        private string GetMoveAnimation()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: return runAnimation;
                case HeadcrabType.Poison: return poisonWalkAnimation;
                case HeadcrabType.Baby: return babyRunAnimation;
                default: return walkAnimation_s;
            }
        }

        private string GetRunAnimation()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: return runAnimation;
                case HeadcrabType.Poison: return poisonRunAnimation;
                case HeadcrabType.Baby: return babyRunAnimation;
                default: return runAnimation_s;
            }
        }

        private string GetAttackAnimation()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: return attackAnimation;
                case HeadcrabType.Poison: return poisonAttackAnimation;
                case HeadcrabType.Baby: return babyAttackAnimation;
                default: return attackAnimation_s;
            }
        }

        private string GetThreatAnimation()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: return threatDisplayAnimation;
                case HeadcrabType.Poison: return poisonThreatAnimation;
                default: return threatAnimation_s;
            }
        }

        private string GetDeathAnimation()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast: return deathAnimation;
                default: return deathAnimation_s;
            }
        }

        private string GetCanisterAnimation()
        {
            switch (canisterDirection)
            {
                case 0: return canisterClimbLeftAnimation;
                case 2: return canisterClimbRightAnimation;
                default: return canisterClimbCenterAnimation;
            }
        }

        public float GetCanisterAnimationLength()
        {
            return 2f;
        }

        private void PanicMovement()
        {
            if (currentState == State.Jumping) return;

            // Move in random directions when panicking
            if (UnityEngine.Random.Range(0f, 1f) < 0.1f)
            {
                Vector3 randomDirection = UnityEngine.Random.insideUnitSphere;
                randomDirection.y = 0;
                randomDirection.Normalize();

                transform.position += randomDirection * walkSpeed * Time.deltaTime;

                if (randomDirection.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(randomDirection, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }
            }
        }

        private Vector3 GetGroundNormal()
        {
            RaycastHit hit;
            Vector3 origin = groundCheckPoint != null ? groundCheckPoint.position : transform.position;
            if (Physics.Raycast(origin, Vector3.down, out hit, groundCheckDistance + 0.5f, groundLayer))
            {
                return hit.normal;
            }
            return Vector3.up;
        }

        private void ChasePlayer()
        {
            if (player == null) return;
            if (currentState == State.Jumping) return;

            Vector3 targetPos = Time.time - lastDistanceCalculationTime < distanceCalculationInterval ?
                cachedPlayerPosition : player.position;

            Vector3 direction = (targetPos - transform.position).normalized;
            direction.y = 0;

            // Check if we need to turn significantly
            Vector3 currentForward = transform.forward;
            currentForward.y = 0;
            currentForward.Normalize();

            float angleToTarget = Vector3.Angle(currentForward, direction);

            if (angleToTarget > 15f) // Significant turn needed
            {
                isTurning = true;
            }
            else
            {
                isTurning = false;
                // Move forward
                Vector3 movement = direction * runSpeed * Time.deltaTime;
                transform.position += movement;

                Vector3 groundNormal = GetGroundNormal();
                if (direction.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(direction, groundNormal);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }
            }

            lastKnownPlayerPosition = targetPos;
        }

        private void Patrol()
        {
            if (currentState == State.Jumping) return;

            if (!isTurning)
            {
                transform.Translate(Vector3.forward * walkSpeed * Time.deltaTime);

                if (UnityEngine.Random.Range(0f, 1f) < 0.005f)
                {
                    isTurning = true;
                    float turnAmount = UnityEngine.Random.Range(-90f, 90f);
                    targetRotation = transform.rotation * Quaternion.Euler(0, turnAmount, 0);
                }
            }
        }

        private void LookAtPlayer()
        {
            if (player == null) return;

            Vector3 targetPos = Time.time - lastDistanceCalculationTime < distanceCalculationInterval ?
                cachedPlayerPosition : player.position;

            Vector3 direction = (targetPos - transform.position).normalized;
            direction.y = 0;

            Vector3 groundNormal = GetGroundNormal();
            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction, groundNormal);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }
        }

        private static List<Transform> boneSearchList = new List<Transform>(32);

        private Transform FindBone(string name, Transform targ = null)
        {
            boneSearchList.Clear();
            boneSearchList.Add(targ == null ? transform : targ);

            while (boneSearchList.Count > 0)
            {
                var current = boneSearchList[boneSearchList.Count - 1];
                boneSearchList.RemoveAt(boneSearchList.Count - 1);
                if (current.name == name)
                    return current;

                for (int i = 0, count = current.childCount; i < count; i++)
                {
                    boneSearchList.Add(current.GetChild(i));
                }
            }
            return null;
        }

        private IEnumerator PrepareToJump()
        {
            if (headcrabType == HeadcrabType.Fast)
                yield return new WaitForSeconds(0f);
            else if(headcrabType != HeadcrabType.Poison)
                yield return new WaitForSeconds(0.3f);
            else
            {
                threatDisplayCoroutine = StartCoroutine(ThreatDisplayRoutine(false));
                yield return new WaitForSeconds(1.19f);
            }

            if (player == null)
            {
                preparingCoroutine = null;
                yield break;
            }
            if (currentState == State.Preparing)
            {
                JumpAtPlayer();
                currentState = State.Jumping;
            }
            preparingCoroutine = null;
        }

        private Vector3 lastJumpTraj;

        private void JumpAtPlayer()
        {
            if (!canJump || !isGrounded || player == null) return;

            Vector3 targetPosition = player.position;
            Vector3 jumpDirection = CalculateJumpTrajectory(targetPosition);
            lastJumpTraj = targetPosition;

            rb.AddForce(jumpDirection, ForceMode.Impulse);
            Vector3 jumpDirectionFlat = (player.position - transform.position);
            jumpDirectionFlat.y = 0;
            if (jumpDirectionFlat.sqrMagnitude > 0.01f)
            {
                Quaternion uprightRotation = Quaternion.LookRotation(jumpDirectionFlat.normalized, Vector3.up);
                transform.rotation = uprightRotation;
            }
            canJump = false;

            if (headcrabType == HeadcrabType.Poison)
            {
                PlaySound(poisionJunmps);
            }
            else
            {
                PlaySound(HeadcrabattackSounds);
            }

            StartCoroutine(JumpCooldownCoroutine());

            jumpStartTime = Time.time;
        }

        private Vector3 CalculateJumpTrajectory(Vector3 targetPosition)
        {
            Vector3 startPos = transform.position;
            Vector3 endPos = targetPosition;

            Vector3 displacement = endPos - startPos;
            Vector3 displacementXZ = new Vector3(displacement.x, 0, displacement.z);
            float distanceXZ = displacementXZ.magnitude;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float heightDifference = endPos.y - startPos.y;

            float safeJumpHeight = Mathf.Max(jumpHeight, 0.1f);

            float timeToApex = Mathf.Sqrt((2 * safeJumpHeight) / gravity);
            float descentHeight = Mathf.Max(safeJumpHeight - heightDifference, 0.1f);
            float timeFromApex = Mathf.Sqrt((2 * descentHeight) / gravity);

            float totalFlightTime = timeToApex + timeFromApex;
            if (totalFlightTime <= 0.01f || float.IsNaN(totalFlightTime))
                totalFlightTime = 0.5f;

            Vector3 velocityY = Vector3.up * Mathf.Sqrt(2 * gravity * safeJumpHeight);
            Vector3 velocityXZ = displacementXZ / totalFlightTime;

            Vector3 finalVelocity = velocityXZ + velocityY;

            if (float.IsNaN(finalVelocity.x) || float.IsNaN(finalVelocity.y) || float.IsNaN(finalVelocity.z))
            {
                Vector3 direction = displacementXZ.normalized;
                float fallbackMultiplier = Mathf.Clamp(distanceXZ / jumpDistance, 0.5f, 1.5f);
                finalVelocity = direction * jumpForce * fallbackMultiplier;
                finalVelocity.y = jumpHeight * jumpForce;
            }

            return finalVelocity;
        }

        private IEnumerator JumpCooldownCoroutine()
        {
            yield return new WaitForSeconds(jumpCooldown);
            canJump = true;
        }

        private IEnumerator PerformAttack()
        {
            if (!canAttack || player == null)
            {
                attackingCoroutine = null;
                yield break;
            }

            canAttack = false;
            currentState = State.Attacking;

            PlaySound(HeadcrabattackSounds);

            yield return new WaitForSeconds(0.2f);

            if (player != null && GetDistanceToPlayerSquared() <= attackRangeSqr)
            {
                DealDamageToTarget();
            }

            yield return new WaitForSeconds(attackCooldown);

            canAttack = true;
            currentState = State.Chasing;

            attackingCoroutine = null;
        }

        private void DealDamageToTarget()
        {
            if (player == null) return;
            if (player.transform.root == GorillaTagger.Instance.transform.root)
            {
                if (headcrabType == HeadcrabType.Poison)
                {
                    Debug.Log($"Poison Headcrab [{name}] poisoning player.");
                    GTHealth.Instance.SetHealth(1f);
                }
                else
                {
                    Debug.Log($"Headcrab [{name}] dealing {attackDamage} damage to player.");
                    GTHealth.Instance.Damage(attackDamage);
                }
            }
            else if (player.GetComponent<Scientist>() != null)
            {
                var sci = player.GetComponent<Scientist>();
                if (headcrabType == HeadcrabType.Poison)
                {
                    Debug.Log($"Poison Headcrab [{name}] poisoning Scientist [{sci.name}].");
                    sci.SetHealth(1f);
                }
                else
                {
                    Debug.Log($"Headcrab [{name}] dealing {attackDamage} damage to Scientist [{sci.name}].");
                    sci.TakeDamage(attackDamage);
                }
            }
            else if (player.GetComponent<BarneyCalhoun>() != null)
            {
                var barney = player.GetComponent<BarneyCalhoun>();
                if (headcrabType == HeadcrabType.Poison)
                {
                    Debug.Log($"Poison Headcrab [{name}] poisoning Barney [{barney.name}].");
                    barney.SetHealth(1f);
                }
                else
                {
                    Debug.Log($"Headcrab [{name}] dealing {attackDamage} damage to Barney [{barney.name}].");
                    barney.TakeDamage(attackDamage);
                }
            }
            else
            {
                Debug.LogWarning($"Headcrab [{name}] tried to attack an unsupported target: {player.name}");
            }
        }

        private bool CanSeePlayer()
        {
            if (player == null) return false;
            return GetDistanceToPlayerSquared() <= detectRangeSqr;
        }

        private void SetAnimation(string animationName)
        {
            if (animator != null && currentAnimationState != animationName)
            {
                animator.CrossFade(animationName, 0.2f);
                currentAnimationState = animationName;
            }
        }

        private void PlaySound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip);
            }
        }

        private void PlayRandomSounds()
        {
            if (player == null) return;
            if (Time.time - lastSoundTime > soundInterval)
            {
                PlaySound(HeadcrabidleSounds);
                lastSoundTime = Time.time;
            }
        }

        protected override void OnTakeDamage(float damage)
        {
            if (headcrabType == HeadcrabType.Poison && damage > 1f)
            {
                if (UnityEngine.Random.Range(0f, 1f) < 0.5f)
                {
                    StartPanicState(UnityEngine.Random.Range(2f, 5f));
                }
            }
        }
    }
}
