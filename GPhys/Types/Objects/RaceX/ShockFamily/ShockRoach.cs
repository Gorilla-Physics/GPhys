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

using GorillaLocomotion;
using GPhys.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.RaceX.ShockFamily
{
    public class ShockRoach : GNPC
    {
        public override string NpcClass => "Race-X";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Chasing,
            Preparing,
            Jumping,
            Landing,
            Attacking,
            Dead
        }

        private State currentState = State.Idle;
        private State previousState;

        public float walkSpeed = 1.5f;
        public float runSpeed = 3f;
        public float turnSpeed = 900f;
        public float detectRange = 10f;
        public float loseTargetRange = 15f;

        public float jumpForce = 5f;
        public float jumpDistance = 2.5f;
        public float jumpHeight = 1.2f;
        public float jumpCooldown = 1.0f;
        public AnimationCurve jumpCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        public float attackDamage = 15f;
        public float attackRange = 1.4f;
        public float attackCooldown = 1.2f;
        public float chaseJumpProbability = 0.4f;
        public float chaseDecisionInterval = 1.2f;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] jumpSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] footstepSounds;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private float jumpStartTime;

        private bool canJump = true;
        private bool canAttack = true;
        private bool isAttacking = false;
        private float lastSoundTime;
        private float lastStateChangeTime;
        private float lastChaseDecisionTime = 0f;
        private float patrolStateChangeInterval = 4f;

        private const string ANIM_IDLE = "idle";
        private const string ANIM_WALK = "walk";
        private const string ANIM_RUN = "run";
        private const string ANIM_ANGRY = "angry";
        private const string ANIM_JUMP = "jump";
        private const string ANIM_JUMP_VAR1 = "jump1";
        private const string ANIM_JUMP_VAR2 = "jump2";
        private const string ANIM_FLINCH = "flinch";
        private const string ANIM_DEATH = "death";

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float attackRangeSqr;
        private float jumpDistanceSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.8f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;

        private string currentAnimationState = "";
        private Vector3 cachedTargetPosition;
        private float cachedDistanceToTarget = float.MaxValue;
        private float lastDistanceCalculationTime;
        private readonly float distanceCalculationInterval = 0.1f;

        protected override void Start()
        {
            maxHealth = 20f;
            base.Start();

            detectRangeSqr = detectRange * detectRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            attackRangeSqr = attackRange * attackRange;
            jumpDistanceSqr = jumpDistance * jumpDistance;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            SetRandomPatrolTarget();
            lastStateChangeTime = Time.time;
            lastChaseDecisionTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (rb != null)
            {
                rb.mass = .9f;
                rb.drag = 1f;
                rb.angularDrag = 3f;
            }

            this.RagdollCounterpart = Plugin.Instance.ShockRoachCounterpart;
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = FindBone("Bone01", obj.transform)?.GetComponent<Rigidbody>();
                if (baseRB != null)
                    baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });

                FindBone("w_shock_rifle_reference").gameObject.SetActive(false);

                Destroy(obj.GetComponent<Collider>());
                Destroy(obj.GetComponent<Rigidbody>());

                Destroy(gameObject.GetComponent<Rigidbody>());
                Destroy(gameObject.GetComponent<Collider>());
            };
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

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                DetectTargets();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            UpdateState();
            HandleCurrentState();
            PlayRandomSounds();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval)
                return;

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
                if (npc == null || npc.IsDead)
                    continue;

                if (npc.gameObject.GetComponent<ShockRoach>() != null)
                    continue;

                sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void DetectTargets()
        {
            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr <= detectRangeSqr && distSqr < closestDistance)
                {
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

                    if (currentState == State.Idle || currentState == State.Patrol)
                    {
                        ChangeState(State.Alert);
                        PlaySound(alertSounds);
                    }
                }
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                    if (currentState == State.Chasing)
                    {
                        ChangeState(State.Idle);
                    }
                }
            }
        }

        private void UpdateState()
        {
            if (isDead)
                return;

            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;
            float distanceToTarget = currentTarget != null ? GetDistanceToTarget() : float.MaxValue;
            float distanceToTargetSqr = distanceToTarget * distanceToTarget;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > patrolStateChangeInterval && UnityEngine.Random.value < 0.3f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > patrolStateChangeInterval && UnityEngine.Random.value < 0.2f)
                        newState = State.Idle;
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Idle;
                    else if (timeSinceStateChange > 1f)
                        newState = State.Chasing;
                    break;

                case State.Chasing:
                    if (currentTarget == null)
                        newState = State.Idle;
                    else if (distanceToTargetSqr <= jumpDistanceSqr && canJump && isGrounded)
                        newState = State.Preparing;
                    else if (canJump && isGrounded && Time.time - lastChaseDecisionTime > chaseDecisionInterval)
                    {
                        lastChaseDecisionTime = Time.time;
                        if (UnityEngine.Random.Range(0f, 1f) < chaseJumpProbability)
                        {
                            newState = State.Preparing;
                        }
                    }
                    break;

                case State.Preparing:
                    // Handled by coroutine
                    break;

                case State.Jumping:
                    if (currentTarget != null && distanceToTargetSqr <= attackRangeSqr)
                    {
                        newState = State.Attacking;
                    }
                    else if (isGrounded)
                        newState = State.Landing;
                    break;

                case State.Landing:
                    if (currentTarget != null && distanceToTargetSqr <= attackRangeSqr && canAttack)
                        newState = State.Attacking;
                    else if (distanceToTargetSqr > attackRangeSqr)
                        newState = State.Chasing;
                    break;

                case State.Attacking:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Chasing : State.Idle;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            StopNamedCoroutine("PrepareToJump");
            StopNamedCoroutine("PerformAttack");

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Preparing:
                    StartNamedCoroutine("PrepareToJump", PrepareToJump());
                    break;

                case State.Attacking:
                    StartNamedCoroutine("PerformAttack", PerformAttack());
                    break;

                case State.Patrol:
                    SetRandomPatrolTarget();
                    break;
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Idle:
                    HandleIdle();
                    break;

                case State.Patrol:
                    HandlePatrol();
                    break;

                case State.Alert:
                    HandleAlert();
                    break;

                case State.Chasing:
                    HandleChasing();
                    break;

                case State.Preparing:
                    HandlePreparing();
                    break;

                case State.Jumping:
                    HandleJumping();
                    break;

                case State.Landing:
                    HandleLanding();
                    break;

                case State.Attacking:
                    HandleAttacking();
                    break;
            }
        }

        private void HandleIdle()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
            SetAnimation(ANIM_IDLE);
        }

        private void HandlePatrol()
        {
            if (Vector3.Distance(transform.position, patrolTarget) < 1.5f)
            {
                SetRandomPatrolTarget();
            }

            MoveTowards(patrolTarget, walkSpeed);
            LookAt(patrolTarget, turnSpeed);
            SetAnimation(ANIM_WALK);
            PlayMovementSounds();
        }

        private void HandleAlert()
        {
            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
                SetAnimation(ANIM_ANGRY);
            }
        }

        private void HandleChasing()
        {
            if (currentTarget == null)
                return;

            Vector3 targetPos = currentTarget.position;
            lastKnownTargetPosition = targetPos;

            MoveTowards(targetPos, runSpeed);
            LookAt(targetPos, turnSpeed);
            SetAnimation(ANIM_RUN);
            PlayMovementSounds();
        }

        private void HandlePreparing()
        {
            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed);

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
        }

        private void HandleJumping()
        {
            string jumpAnim = Random.Range(0, 5) > 3f ? UnityEngine.Random.value < 0.5f ? ANIM_JUMP_VAR1 : ANIM_JUMP_VAR2 : ANIM_JUMP;
            SetAnimation(jumpAnim);
        }

        private void HandleLanding()
        {
            SetAnimation(ANIM_IDLE);
        }

        private void HandleAttacking()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
        }

        private void MoveTowards(Vector3 targetPosition, float speed)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 targetVelocity = direction * speed;
                targetVelocity.y = rb.velocity.y;
                rb.velocity = targetVelocity;
            }
        }

        private void SetRandomPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 8f;
            patrolTarget = transform.position + new Vector3(randomOffset.x, 0, randomOffset.y);
        }

        private float GetDistanceToTarget()
        {
            if (currentTarget == null) return float.MaxValue;

            if (Time.time - lastDistanceCalculationTime > distanceCalculationInterval)
            {
                cachedTargetPosition = currentTarget.position;
                Vector3 diff = cachedTargetPosition - transform.position;
                cachedDistanceToTarget = diff.magnitude;
                lastDistanceCalculationTime = Time.time;
            }

            return cachedDistanceToTarget;
        }

        private IEnumerator PrepareToJump()
        {
            yield return new WaitForSeconds(0.2f);

            if (currentTarget == null)
                yield break;

            if (currentState == State.Preparing)
            {
                JumpAtTarget();
                currentState = State.Jumping;
            }
        }

        private void JumpAtTarget()
        {
            if (!canJump || !isGrounded || currentTarget == null)
                return;

            Vector3 targetPosition = currentTarget.position;
            Vector3 jumpDirection = CalculateJumpTrajectory(targetPosition);

            rb.AddForce(jumpDirection, ForceMode.Impulse);

            Vector3 jumpDirectionFlat = (currentTarget.position - transform.position);
            jumpDirectionFlat.y = 0;
            if (jumpDirectionFlat.sqrMagnitude > 0.01f)
            {
                Quaternion uprightRotation = Quaternion.LookRotation(jumpDirectionFlat.normalized, Vector3.up);
                transform.rotation = uprightRotation;
            }

            canJump = false;
            PlaySound(jumpSounds);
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
            if (!canAttack || currentTarget == null)
            {
                isAttacking = false;
                yield break;
            }

            isAttacking = true;
            canAttack = false;

            PlaySound(attackSounds);

            yield return new WaitForSeconds(0.2f);

            if (currentTarget != null && GetDistanceToTarget() <= attackRange)
            {
                DealDamageToTarget();
            }

            yield return new WaitForSeconds(attackCooldown);

            canAttack = true;
            isAttacking = false;
        }

        private void DealDamageToTarget()
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(attackDamage, "Shock Roach");
            }
            else if (currentTarget.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(attackDamage, "Shock Roach");
            }

            BloodSystem.SplashBlood(currentTarget.position);
        }

        private void SetAnimation(string animationName)
        {
            if (currentAnimationState == animationName)
                return;

            if (animator != null && !string.IsNullOrEmpty(animationName))
            {
                animator.CrossFade(animationName, 0.2f);
                currentAnimationState = animationName;
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        private void PlayMovementSounds()
        {
            if (Time.time - lastSoundTime > 0.8f && rb != null && rb.velocity.magnitude > 1f)
            {
                if (UnityEngine.Random.value < 0.3f)
                {
                    PlaySound(footstepSounds);
                    lastSoundTime = Time.time;
                }
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 6f && UnityEngine.Random.value < 0.1f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void TakeDamage(float damage)
        {
            PlaySound(painSounds);

            if (UnityEngine.Random.value < 0.3f && currentState != State.Jumping && currentState != State.Attacking)
            {
                SetAnimation(ANIM_FLINCH);
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            // Custom damage reaction if needed
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            SetAnimation(ANIM_DEATH);
            PlaySound(deathSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            StopNamedCoroutine("PrepareToJump");
            StopNamedCoroutine("PerformAttack");

            Destroy(gameObject, 3f);
        }

        // Properties for external access
        public bool CanJump => canJump;

        public bool CanAttack => canAttack;
        public bool IsAttacking => isAttacking;
    }
}
