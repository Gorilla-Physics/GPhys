using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public enum HeadcrabType
    {
        Normal,
        Fast,
        Poison
    }

    public class HeadcrabAI : MonoBehaviour
    {
        public Transform player;

        public float detectRange = 12f;
        public float loseTargetRange = 18f;

        public float walkSpeed = 2f;
        public float runSpeed = 5f;
        public float turnSpeed = 10f;

        public float jumpForce = 6f;
        public float jumpDistance = 3f;
        public float jumpCooldown = 2f;
        public float jumpHeight = 1f;
        public AnimationCurve jumpCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        private float jumpStartTime;

        public float chaseJumpProbability = 0.3f;
        public float chaseDecisionInterval = 1.5f;

        public float attackDamage = 23f;
        public float attackRange = 1.2f;
        public float attackCooldown = 1.5f;

        public LayerMask groundLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
        public float groundCheckDistance = 0.1f;
        public Transform groundCheckPoint;

        public AudioSource audioSource;

        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        public float maxHealth = 25f;

        private float currentHealth;
        private bool isGrounded;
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

        private void Start()
        {
            currentHealth = maxHealth;
            rb = GetComponent<Rigidbody>();
            audioSource = gameObject.GetComponent<AudioSource>();
            if (groundCheckPoint == null)
                groundCheckPoint = transform;
            lastStateChangeTime = Time.time;
            lastChaseDecisionTime = Time.time;
        }

        private void Update()
        {
            if (player == null) return;
            if (currentState == State.Dead) return;

            CheckGrounded();
            float distanceToPlayer = GetDistanceToPlayer();

            UpdateState(distanceToPlayer);
            HandleState(distanceToPlayer);
            PlayRandomSounds();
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
                    // Use default inspector values
                    break;
            }
        }


        private void UpdateState(float distanceToPlayer)
        {
            previousState = currentState;

            switch (currentState)
            {
                case State.Idle:
                    if (player == null) return;
                    if (CanSeePlayer() && distanceToPlayer <= detectRange)
                        currentState = State.Chasing;
                    else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.3f)
                    {
                        currentState = State.Patrol;
                        lastStateChangeTime = Time.time;
                    }
                    break;

                case State.Patrol:
                    if (player == null) return;
                    if (CanSeePlayer() && distanceToPlayer <= detectRange)
                        currentState = State.Chasing;
                    else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.2f)
                    {
                        currentState = State.Idle;
                        lastStateChangeTime = Time.time;
                    }
                    break;

                case State.Alert:
                    if (player == null) return;
                    if (distanceToPlayer <= detectRange)
                        currentState = State.Chasing;
                    else if (distanceToPlayer > loseTargetRange)
                        currentState = State.Idle;
                    break;

                case State.Chasing:
                    if (player == null) return;
                    if (distanceToPlayer > loseTargetRange)
                        currentState = State.Idle;
                    else if (distanceToPlayer <= jumpDistance && canJump && isGrounded)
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
                    if (Time.time - jumpStartTime > 10f)
                    {
                        currentState = State.Idle;
                        break;
                    }
                    if (isGrounded)
                        currentState = State.Landing;
                    break;

                case State.Landing:
                    if (player == null) return;
                    if (GetDistanceToPlayer() <= attackRange && canAttack)
                        currentState = State.Attacking;
                    else if (GetDistanceToPlayer() > attackRange)
                        currentState = State.Chasing;
                    break;

                case State.Attacking:
                    if (attackingCoroutine == null)
                        attackingCoroutine = StartCoroutine(PerformAttack());
                    break;
            }
        }

        private void HandleState(float distanceToPlayer)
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

            Vector3 direction = (player.position - transform.position).normalized;
            direction.y = 0;

            Vector3 movement = direction * runSpeed * Time.deltaTime;
            transform.position += movement;

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }

            lastKnownPlayerPosition = player.position;
        }

        private void Patrol()
        {
            if (currentState == State.Jumping) return;
            transform.Translate(Vector3.forward * walkSpeed * Time.deltaTime);

            if (UnityEngine.Random.Range(0f, 1f) < 0.01f)
            {
                transform.Rotate(0, UnityEngine.Random.Range(-90f, 90f), 0);
            }
        }

        private void LookAtPlayer()
        {
            if (player == null) return;

            Vector3 direction = (player.position - transform.position).normalized;
            direction.y = 0;

            if (direction != Vector3.zero)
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

        private void JumpAtPlayer()
        {
            if (!canJump || !isGrounded || player == null) return;

            Vector3 targetPosition = player.position;
            Vector3 jumpDirection = CalculateJumpTrajectory(targetPosition);

            rb.AddForce(jumpDirection, ForceMode.Impulse);
            canJump = false;

            PlaySound(Plugin.Instance.HeadcrabattackSounds);
            StartCoroutine(JumpCooldownCoroutine());

            jumpStartTime = Time.time;        
        }
        private Vector3 CalculateJumpTrajectory(Vector3 targetPosition)
        {
            Vector3 direction = targetPosition - transform.position;
            direction.y = 0;
            direction = direction.normalized;

            float distance = Vector3.Distance(transform.position, targetPosition);
            float jumpForceMultiplier = Mathf.Clamp(distance / jumpDistance, 0.5f, 1.5f);

            Vector3 jumpVector = direction * jumpForce * jumpForceMultiplier;
            jumpVector.y = jumpHeight * jumpForce;

            return jumpVector;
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

            if (player != null && GetDistanceToPlayer() <= attackRange)
            {
                DealDamageToPlayer();
            }

            yield return new WaitForSeconds(attackCooldown);

            canAttack = true;
            currentState = State.Chasing;

            attackingCoroutine = null;
        }

        private void DealDamageToPlayer()
        {
            Debug.Log($"Headcrab [{name}] dealing {attackDamage} damage to player.");
            GTHealth.Instance.Damage(attackDamage);
        }

        private bool CanSeePlayer()
        {
            if (player == null) return false;
            float distanceToPlayer = Vector3.Distance(transform.position, player.position);
            return distanceToPlayer <= detectRange;
        }

        private float GetDistanceToPlayer()
        {
            return player != null ? Vector3.Distance(transform.position, player.position) : float.MaxValue;
        }

        private void CheckGrounded()
        {
            isGrounded = Physics.Raycast(groundCheckPoint.position, Vector3.down, groundCheckDistance, groundLayer);
        }

        private void SetAnimation(string animationName)
        {
            if (animator != null)
                animator.Play(animationName);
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
            if (Time.time - lastSoundTime > soundInterval && UnityEngine.Random.Range(0f, 1f) < 0.1f)
            {
                PlaySound(Plugin.Instance.HeadcrabidleSounds);
                lastSoundTime = Time.time;
            }
        }

        public void TakeDamage(float damage)
        {
            if (currentState == State.Dead) return;

            currentHealth -= damage;

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        private void Die()
        {
            currentState = State.Dead;
            SetAnimation("headcrab_reference_skeleton_ragdoll");
            PlaySound(Plugin.Instance.HeadcrabdeathSounds);

            if (bodyCollider != null) bodyCollider.enabled = false;
            if (rb != null) rb.isKinematic = true;

            Destroy(gameObject, 3f);
        }
    }
}
