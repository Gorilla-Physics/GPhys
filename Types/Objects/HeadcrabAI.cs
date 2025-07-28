using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GPhys.Types.Abstracts;
using GorillaLocomotion;

namespace GPhys.Types.Objects
{
    public enum HeadcrabType
    {
        Normal,
        Fast,
        Poison
    }

    public class HeadcrabAI : GNPC
    {
        public Transform player;

        public float detectRange = 12f;
        public float loseTargetRange = 18f;

        public float walkSpeed = 2f;
        public float runSpeed = 5f;
        public float turnSpeed = 10f;

        public float jumpForce = 6f;
        public float jumpDistance = 3f;
        public float jumpCooldown = 1.2f;
        public float jumpHeight = 1f;
        public AnimationCurve jumpCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        private float jumpStartTime;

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

        private enum State { Idle, Patrol, Alert, Chasing, Preparing, Jumping, Landing, Attacking, Dead }
        private State currentState = State.Idle;
        private State previousState;

        public HeadcrabType headcrabType = HeadcrabType.Normal;

        private Coroutine preparingCoroutine;
        private Coroutine attackingCoroutine;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float attackRangeSqr;
        private float jumpDistanceSqr;

        private static readonly List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 2.0f;    
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 5.0f;     

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;    

        private string currentAnimationState = "";

        private Vector3 cachedPlayerPosition;
        private float cachedDistanceToPlayer = float.MaxValue;
        private float lastDistanceCalculationTime;
        private readonly float distanceCalculationInterval = 0.1f;

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GTPlayer.Instance != null && GTPlayer.Instance.transform != null)
            {
                sharedPotentialTargets.Add(GTPlayer.Instance.transform);
            }

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = FindObjectsOfType<GNPC>();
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
            return nearest;
        }

        protected override void InitializeGNPC()
        {
            maxHealth = 25f;
            base.InitializeGNPC();

            rb = GetComponent<Rigidbody>();
            audioSource = gameObject.GetComponent<AudioSource>();
            lastStateChangeTime = Time.time;
            lastChaseDecisionTime = Time.time;

            detectRangeSqr = detectRange * detectRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            attackRangeSqr = attackRange * attackRange;
            jumpDistanceSqr = jumpDistance * jumpDistance;

            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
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

            if (player == null) return;

            float distanceToPlayerSqr = GetDistanceToPlayerSquared();

            if (distanceToPlayerSqr <= attackRangeSqr)
            {
                currentState = State.Attacking;
            }

            UpdateState(distanceToPlayerSqr);
            HandleState(distanceToPlayerSqr);

            if (UnityEngine.Random.Range(0f, 1f) < 0.02f)   
            {
                PlayRandomSounds();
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
            SetAnimation("headcrab_reference_skeleton_ragdoll");
            PlaySound(Plugin.Instance.HeadcrabdeathSounds);

            if (bodyCollider != null) bodyCollider.enabled = false;
            if (rb != null) rb.isKinematic = true;

            Destroy(gameObject, 3f);
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public void ApplyHeadcrab()
        {
            switch (headcrabType)
            {
                case HeadcrabType.Fast:
                    runSpeed = 8f;
                    walkSpeed = 4f;
                    jumpForce = 8f;
                    jumpCooldown = 1f;
                    attackCooldown = 1f;
                    attackDamage = 7f;
                    break;
                case HeadcrabType.Poison:
                    runSpeed = 4f;
                    walkSpeed = 1.5f;
                    jumpForce = 7f;
                    jumpCooldown = 2.5f;
                    attackCooldown = 2.5f;
                    attackDamage = 5f;
                    break;
                case HeadcrabType.Normal:
                default:
                    break;
            }

            jumpDistanceSqr = jumpDistance * jumpDistance;
        }

        private void UpdateState(float distanceToPlayerSqr)
        {
            previousState = currentState;
            float distanceToPlayer = Mathf.Sqrt(distanceToPlayerSqr);

            switch (currentState)
            {
                case State.Idle:
                    if (player == null) return;
                    if (CanSeePlayer() && distanceToPlayerSqr <= detectRangeSqr)
                        currentState = State.Chasing;
                    else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.3f)
                    {
                        currentState = State.Patrol;
                        lastStateChangeTime = Time.time;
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

        private float CalculateJumpDuration(Vector3 targetPosition)
        {
            Vector3 direction = targetPosition - transform.position;
            float horizontalDistance = new Vector2(direction.x, direction.z).magnitude;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float verticalVelocity = jumpHeight * jumpForce;
            float timeVertical = verticalVelocity > 0 ? (2f * verticalVelocity) / gravity : 0.5f;

            float horizontalSpeed = runSpeed > 0 ? runSpeed : 1f;
            float timeHorizontal = horizontalSpeed > 0 ? horizontalDistance / horizontalSpeed : 0.5f;

            return Mathf.Clamp(Mathf.Max(timeVertical, timeHorizontal), 0.5f, 6f);
        }

        private void HandleState(float distanceToPlayerSqr)
        {
            if (player == null) return;

            switch (currentState)
            {
                case State.Idle:
                    SetAnimation("headcrab_reference_skeleton_Idle01");
                    break;

                case State.Patrol:
                    SetAnimation("headcrab_reference_skeleton_Run1");
                    Patrol();
                    break;

                case State.Alert:
                    SetAnimation("headcrab_reference_skeleton_Idle01");
                    LookAtPlayer();
                    break;

                case State.Chasing:
                    SetAnimation("headcrab_reference_skeleton_Run1");
                    ChasePlayer();
                    break;

                case State.Preparing:
                    SetAnimation("headcrab_reference_skeleton_Idle01");
                    LookAtPlayer();
                    break;

                case State.Jumping:
                    SetAnimation("headcrab_reference_skeleton_attack");
                    break;

                case State.Landing:
                    SetAnimation("headcrab_reference_skeleton_Idle01");
                    break;

                case State.Attacking:
                    SetAnimation("headcrab_reference_skeleton_attack");
                    break;
            }
        }

        private void ChasePlayer()
        {
            if (player == null) return;
            if (currentState == State.Jumping) return;

            Vector3 targetPos = Time.time - lastDistanceCalculationTime < distanceCalculationInterval ?
                cachedPlayerPosition : player.position;

            Vector3 direction = (targetPos - transform.position).normalized;
            direction.y = 0;

            Vector3 movement = direction * runSpeed * Time.deltaTime;
            transform.position += movement;

            if (direction.sqrMagnitude > 0.01f)     
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }

            lastKnownPlayerPosition = targetPos;
        }

        private void Patrol()
        {
            if (currentState == State.Jumping) return;
            transform.Translate(Vector3.forward * walkSpeed * Time.deltaTime);

            if (UnityEngine.Random.Range(0f, 1f) < 0.005f)   
            {
                transform.Rotate(0, UnityEngine.Random.Range(-90f, 90f), 0);
            }
        }

        private void LookAtPlayer()
        {
            if (player == null) return;

            Vector3 targetPos = Time.time - lastDistanceCalculationTime < distanceCalculationInterval ?
                cachedPlayerPosition : player.position;

            Vector3 direction = (targetPos - transform.position).normalized;
            direction.y = 0;

            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }
        }

        private IEnumerator PrepareToJump()
        {
            yield return new WaitForSeconds(0.3f);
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

        Vector3 lastJumpTraj;

        private void JumpAtPlayer()
        {
            if (!canJump || !isGrounded || player == null) return;

            Vector3 targetPosition = player.position;
            Vector3 jumpDirection = CalculateJumpTrajectory(targetPosition);
            lastJumpTraj = targetPosition;

            rb.AddForce(jumpDirection, ForceMode.Impulse);
            canJump = false;

            PlaySound(Plugin.Instance.HeadcrabattackSounds);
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

            PlaySound(Plugin.Instance.HeadcrabattackSounds);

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
                Debug.Log($"Headcrab [{name}] dealing {attackDamage} damage to player.");
                GTHealth.Instance.Damage(attackDamage);
            }
            else if (player.GetComponent<Scientist>() != null)
            {
                var sci = player.GetComponent<Scientist>();
                Debug.Log($"Headcrab [{name}] dealing {attackDamage} damage to Scientist [{sci.name}].");
                sci.TakeDamage(attackDamage);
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
                animator.Play(animationName);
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
                PlaySound(Plugin.Instance.HeadcrabidleSounds);
                lastSoundTime = Time.time;
            }
        }

        protected override void OnTakeDamage(float damage)
        {
        }
    }
}