using GorillaLocomotion;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Houndeye : MonoBehaviour
    {
        public Transform player;

        public float detectRange = 15f;
        public float loseTargetRange = 20f;

        public float walkSpeed = 1.5f;
        public float runSpeed = 4f;
        public float turnSpeed = 8f;

        public float sonicAttackDamage = 50f;
        public float sonicAttackRange = 8f;
        public float sonicAttackCooldown = 3f;
        public float chargeTime = 2f;
        public AnimationCurve sonicChargeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        public float packCoordinationRange = 12f;
        public float packAttackDelay = 0.5f;

        public LayerMask groundLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");
        public float groundCheckDistance = 0.1f;
        public Transform groundCheckPoint;

        public AudioSource audioSource;
        public ParticleSystem sonicChargeEffect;
        public Light sonicChargeLight;

        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        public float maxHealth = 35f;

        private float currentHealth;
        private bool isGrounded;
        private bool canAttack = true;
        private Vector3 lastKnownPlayerPosition;
        private float lastSoundTime;
        private const float soundInterval = 4f;
        private float lastStateChangeTime;
        private float patrolStateChangeInterval = 6f;
        private float chargeStartTime;

        private static List<Houndeye> allHoundeyes = new List<Houndeye>();
        private List<Houndeye> nearbyPack = new List<Houndeye>();
        private bool isPackLeader = false;
        private float lastPackUpdate = 0f;
        private const float packUpdateInterval = 1f;
        private float lastExpensiveUpdate = 0f;
        private const float expensiveUpdateInterval = 0.1f;

        private enum State { Idle, Patrol, Alert, Chasing, Charging, SonicAttack, Dead }
        private State currentState = State.Idle;
        private State previousState;

        private Coroutine chargingCoroutine;
        private Coroutine attackingCoroutine;
        private Vector3 patrolDirection;
        private float patrolDirectionChangeTime;

        private void Start()
        {
            currentHealth = maxHealth;
            rb = GetComponent<Rigidbody>();
            audioSource = GetComponent<AudioSource>();

            if (groundCheckPoint == null)
            {
                groundCheckPoint = transform;
            }

            lastStateChangeTime = Time.time;
            patrolDirection = transform.forward;
            patrolDirectionChangeTime = Time.time + UnityEngine.Random.Range(3f, 8f);

            allHoundeyes.RemoveAll(h => h == null);
            allHoundeyes.Add(this);

            if (sonicChargeLight != null)
            {
                sonicChargeLight.enabled = false;
            }

            if (rb != null)
            {
                rb.freezeRotation = true;
                rb.useGravity = true;
            }
        }

        private void OnDestroy()
        {
            CleanupState();
            allHoundeyes.Remove(this);
        }

        private void Update()
        {
            if (player == null || currentState == State.Dead) return;

            CheckGrounded();

            if (Time.time - lastExpensiveUpdate >= expensiveUpdateInterval)
            {
                UpdatePackBehavior();
                lastExpensiveUpdate = Time.time;
            }

            float distanceToPlayer = GetDistanceToPlayer();

            UpdateState(distanceToPlayer);
            HandleState(distanceToPlayer);
            PlayRandomSounds();
        }

        private void UpdatePackBehavior()
        {
            if (Time.time - lastPackUpdate < packUpdateInterval) return;
            lastPackUpdate = Time.time;

            int previousPackSize = nearbyPack.Count;
            bool wasPackLeader = isPackLeader;

            allHoundeyes.RemoveAll(h => h == null || h.currentState == State.Dead);
            nearbyPack.Clear();

            foreach (var houndeye in allHoundeyes)
            {
                if (houndeye != this && houndeye != null && houndeye.currentState != State.Dead)
                {
                    float distance = Vector3.Distance(transform.position, houndeye.transform.position);
                    if (distance <= packCoordinationRange)
                    {
                        nearbyPack.Add(houndeye);
                    }
                }
            }

            isPackLeader = nearbyPack.Count > 0 && IsClosestToPackCenter();
        }

        private bool IsClosestToPackCenter()
        {
            if (nearbyPack.Count == 0) return false;

            Vector3 packCenter = GetPackCenter();
            float myDistanceToCenter = Vector3.Distance(transform.position, packCenter);

            foreach (var houndeye in nearbyPack)
            {
                if (houndeye == null) continue;
                float theirDistance = Vector3.Distance(houndeye.transform.position, packCenter);
                if (theirDistance < myDistanceToCenter)
                    return false;
            }

            return true;
        }

        private Vector3 GetPackCenter()
        {
            Vector3 center = transform.position;
            int validCount = 1;

            foreach (var houndeye in nearbyPack)
            {
                if (houndeye != null)
                {
                    center += houndeye.transform.position;
                    validCount++;
                }
            }
            return center / validCount;
        }

        private void UpdateState(float distanceToPlayer)
        {
            State newState = currentState;

            bool isAlone = allHoundeyes.Count == 1;

            switch (currentState)
            {
                case State.Idle:
                    if (isAlone)
                    {
                        if (CanSeePlayer() && distanceToPlayer <= 8f)
                        {
                            newState = State.Chasing;
                        }
                    }
                    else
                    {
                        if (CanSeePlayer() && distanceToPlayer <= 13f && UnityEngine.Random.Range(0f, 1f) < 0.5f)
                        {
                            newState = State.Chasing;
                        }
                        else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.4f)
                        {
                            newState = State.Patrol;
                        }
                    }
                    break;

                case State.Patrol:
                    if (isAlone)
                    {
                        if (CanSeePlayer() && distanceToPlayer <= 8f)
                        {
                            newState = State.Chasing;
                        }
                    }
                    else
                    {
                        if (CanSeePlayer() && distanceToPlayer <= 13f && UnityEngine.Random.Range(0f, 1f) < 0.5f)
                        {
                            newState = State.Chasing;
                        }
                        else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.3f)
                        {
                            newState = State.Idle;
                        }
                    }
                    break;

                case State.Alert:
                    if (isAlone)
                    {
                        if (distanceToPlayer <= 8f)
                        {
                            newState = State.Chasing;
                        }
                        else if (distanceToPlayer > loseTargetRange)
                        {
                            newState = State.Idle;
                        }
                    }
                    else
                    {
                        if (distanceToPlayer <= 13f && UnityEngine.Random.Range(0f, 1f) < 0.5f)
                        {
                            newState = State.Chasing;
                        }
                        else if (distanceToPlayer > loseTargetRange)
                        {
                            newState = State.Idle;
                        }
                    }
                    break;

                case State.Chasing:
                    if (isAlone)
                    {
                        if (distanceToPlayer > 18f)
                        {
                            newState = State.Idle;
                        }
                        else if (distanceToPlayer <= 3f && canAttack && isGrounded)
                        {
                            newState = State.Charging;
                        }
                    }
                    else
                    {
                        if (distanceToPlayer > 22f)
                        {
                            newState = State.Idle;
                        }
                        else if (distanceToPlayer <= 3f && canAttack && isGrounded)
                        {
                            newState = State.Charging;
                        }
                    }
                    break;

                case State.Charging:
                    break;

                case State.SonicAttack:
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private void ChangeState(State newState)
        {
            CleanupState();
            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            switch (newState)
            {
                case State.Patrol:
                    patrolDirection = Quaternion.Euler(0, UnityEngine.Random.Range(-45f, 45f), 0) * transform.forward;
                    patrolDirectionChangeTime = Time.time + UnityEngine.Random.Range(3f, 8f);
                    break;
                case State.Charging:
                    if (chargingCoroutine == null)
                    {
                        chargingCoroutine = StartCoroutine(ChargeAttack());
                    }
                    break;
                case State.SonicAttack:
                    if (attackingCoroutine == null)
                    {
                        attackingCoroutine = StartCoroutine(PerformSonicAttack());
                    }
                    break;
            }
        }

        private void CleanupState()
        {
            if (chargingCoroutine != null)
            {
                StopCoroutine(chargingCoroutine);
                chargingCoroutine = null;
            }

            if (attackingCoroutine != null)
            {
                StopCoroutine(attackingCoroutine);
                attackingCoroutine = null;
            }

            if (sonicChargeEffect != null && sonicChargeEffect.isPlaying)
            {
                sonicChargeEffect.Stop();
            }

            if (sonicChargeLight != null)
            {
                sonicChargeLight.enabled = false;
            }
        }

        private bool ShouldInitiatePackAttack()
        {
            if (allHoundeyes.Count == 1)
            {
                if (this.currentState == State.Charging || this.currentState == State.SonicAttack)
                {
                    return false;
                }
                return true;
            }

            if (isPackLeader)
            {
                nearbyPack.RemoveAll(h => h == null || h.currentState == State.Dead);

                foreach (var houndeye in nearbyPack)
                {
                    if (houndeye.currentState == State.Charging || houndeye.currentState == State.SonicAttack)
                    {
                        return false;
                    }
                }
                return true;
            }
            else
            {
                nearbyPack.RemoveAll(h => h == null || h.currentState == State.Dead);

                foreach (var houndeye in nearbyPack)
                {
                    if (houndeye.isPackLeader && houndeye.currentState == State.Charging)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        private void HandleState(float distanceToPlayer)
        {
            switch (currentState)
            {
                case State.Idle:
                    SetAnimation("houndeye_skeleton_idle2");
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;

                case State.Patrol:
                    SetAnimation("houndeye_skeleton_walk");
                    Patrol();
                    break;

                case State.Alert:
                    SetAnimation("houndeye_skeleton_idle2");
                    LookAtPlayer();
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;

                case State.Chasing:
                    SetAnimation("houndeye_skeleton_run");
                    ChasePlayer();
                    break;

                case State.Charging:
                    SetAnimation("houndeye_skeleton_attack");
                    LookAtPlayer();
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;

                case State.SonicAttack:
                    SetAnimation("houndeye_skeleton_whimper");
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;
            }
        }

        private void ChasePlayer()
        {
            if (player == null || rb == null) return;

            Vector3 direction = (player.position - transform.position).normalized;
            direction.y = 0;

            if (nearbyPack.Count > 0)
            {
                Vector3 separationForce = Vector3.zero;
                int separationCount = 0;

                foreach (var houndeye in nearbyPack)
                {
                    if (houndeye == null) continue;

                    Vector3 diff = transform.position - houndeye.transform.position;
                    if (diff.magnitude < 3f && diff.magnitude > 0f)
                    {
                        separationForce += diff.normalized / diff.magnitude;
                        separationCount++;
                    }
                }

                direction = (direction + separationForce * 0.3f).normalized;
            }

            if (Vector3.Distance(transform.position, player.position) > loseTargetRange)
            {
                ChangeState(State.Idle);
                return;
            }

            if (Vector3.Distance(transform.position, player.position) < sonicAttackRange && canAttack)
            {
                if (ShouldInitiatePackAttack())
                {
                    ChangeState(State.Charging);
                    return;
                }
            }

            Vector3 targetVelocity = direction * runSpeed;
            targetVelocity.y = rb.velocity.y;
            rb.velocity = targetVelocity;

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }

            lastKnownPlayerPosition = player.position;
        }

        private void Patrol()
        {
            if (rb == null) return;

            if (Time.time >= patrolDirectionChangeTime)
            {
                patrolDirection = Quaternion.Euler(0, UnityEngine.Random.Range(-120f, 120f), 0) * transform.forward;
                patrolDirectionChangeTime = Time.time + UnityEngine.Random.Range(3f, 8f);
            }

            Vector3 targetVelocity = patrolDirection * walkSpeed;
            targetVelocity.y = rb.velocity.y;
            rb.velocity = targetVelocity;

            if (patrolDirection != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(patrolDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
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

        private IEnumerator ChargeAttack()
        {
            chargeStartTime = Time.time;

            PlaySound(Plugin.Instance.HoundeyechargeSounds);

            float packMultiplier = isPackLeader ? 0f : packAttackDelay;
            float totalChargeTime = chargeTime + packMultiplier;

            yield return new WaitForSeconds(totalChargeTime);

            if (currentState == State.Charging)
            {
                ChangeState(State.SonicAttack);
            }

            chargingCoroutine = null;
        }

        private IEnumerator PerformSonicAttack()
        {
            if (!canAttack || player == null)
            {
                ChangeState(State.Chasing);
                attackingCoroutine = null;
                yield break;
            }

            canAttack = false;

            if (Vector3.Distance(GTPlayer.Instance.transform.position, transform.position) < sonicAttackRange)
            {
                GorillaTagger.Instance.rigidbody.AddExplosionForce(19000f * 9, transform.position, sonicAttackRange);
            }

            if (sonicChargeEffect != null)
            {
                sonicChargeEffect.Play();
            }

            if (sonicChargeLight != null)
            {
                sonicChargeLight.enabled = false;
            }

            PlaySound(Plugin.Instance.HoundeyeboomSounds);

            float distanceToPlayer = GetDistanceToPlayer();

            if (distanceToPlayer <= sonicAttackRange)
            {
                float proximityMultiplier = 1f - Mathf.Clamp01(distanceToPlayer / sonicAttackRange);
                float damage = sonicAttackDamage * (0.5f + proximityMultiplier * 0.5f);
                DealDamageToPlayer(damage);
            }

            yield return new WaitForSeconds(sonicAttackCooldown);

            canAttack = true;
            ChangeState(State.Chasing);
            attackingCoroutine = null;
        }

        private void DealDamageToPlayer(float damage)
        {
            GTHealth.Instance.Damage(damage);
        }

        private bool CanSeePlayer()
        {
            if (player == null) return false;

            float distanceToPlayer = Vector3.Distance(transform.position, player.position);
            if (distanceToPlayer > detectRange)
            {
                return false;
            }

            Vector3 directionToPlayer = (player.position - transform.position).normalized;
            float angle = Vector3.Angle(transform.forward, directionToPlayer);
            bool canSee = distanceToPlayer <= detectRange && angle < 120f;
            return canSee;
        }

        private float GetDistanceToPlayer()
        {
            return player != null ? Vector3.Distance(transform.position, player.position) : float.MaxValue;
        }

        private void CheckGrounded()
        {
            bool wasGrounded = isGrounded;
            isGrounded = Physics.Raycast(groundCheckPoint.position, Vector3.down, groundCheckDistance, groundLayer);
        }

        private void SetAnimation(string animationName)
        {
            if (animator != null)
            {
                animator.Play(animationName);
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
            if (Time.time - lastSoundTime > soundInterval && UnityEngine.Random.Range(0f, 1f) < 0.15f)
            {
                PlaySound(Plugin.Instance.HoundeyeidleSounds);
                lastSoundTime = Time.time;
            }
        }

        public void TakeDamage(float damage)
        {
            if (currentState == State.Dead)
            {
                return;
            }

            currentHealth -= damage;

            if (currentHealth <= 0)
            {
                Die();
            }
        }

        private void Die()
        {
            ChangeState(State.Dead);
            SetAnimation("houndeye_death");
            PlaySound(Plugin.Instance.HoundeyedeathSounds);

            if (bodyCollider != null)
            {
                bodyCollider.enabled = false;
            }

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            Destroy(gameObject, 3f);
        }
    }
}
