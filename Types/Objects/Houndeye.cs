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

        public float sonicAttackDamage = 15f;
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
            Debug.Log($"[Houndeye] {gameObject.name} Start() - Initializing");

            currentHealth = maxHealth;
            rb = GetComponent<Rigidbody>();
            audioSource = GetComponent<AudioSource>();

            Debug.Log($"[Houndeye] {gameObject.name} Components - RB: {rb != null}, AudioSource: {audioSource != null}, Animator: {animator != null}");

            if (groundCheckPoint == null)
            {
                groundCheckPoint = transform;
                Debug.Log($"[Houndeye] {gameObject.name} Using transform as groundCheckPoint");
            }

            lastStateChangeTime = Time.time;
            patrolDirection = transform.forward;
            patrolDirectionChangeTime = Time.time + UnityEngine.Random.Range(3f, 8f);

            allHoundeyes.RemoveAll(h => h == null);
            allHoundeyes.Add(this);
            Debug.Log($"[Houndeye] {gameObject.name} Added to pack. Total Houndeyes: {allHoundeyes.Count}");

            if (sonicChargeLight != null)
            {
                sonicChargeLight.enabled = false;
                Debug.Log($"[Houndeye] {gameObject.name} Sonic charge light disabled");
            }

            if (rb != null)
            {
                rb.freezeRotation = true;
                rb.useGravity = true;
                Debug.Log($"[Houndeye] {gameObject.name} Rigidbody configured - freezeRotation: true, useGravity: true");
            }

            Debug.Log($"[Houndeye] {gameObject.name} Initialization complete. Health: {currentHealth}/{maxHealth}");
        }

        private void OnDestroy()
        {
            Debug.Log($"[Houndeye] {gameObject.name} OnDestroy() - Cleaning up");
            CleanupState();
            allHoundeyes.Remove(this);
            Debug.Log($"[Houndeye] {gameObject.name} Removed from pack. Remaining Houndeyes: {allHoundeyes.Count}");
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

            if (previousPackSize != nearbyPack.Count || wasPackLeader != isPackLeader)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Pack update - Size: {nearbyPack.Count}, Leader: {isPackLeader}");
            }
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

            Debug.Log($"[Houndeye] {gameObject.name} Pack leadership check - Distance to center: {myDistanceToCenter:F2}");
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

            switch (currentState)
            {
                case State.Idle:
                    if (CanSeePlayer() && distanceToPlayer <= 10f && UnityEngine.Random.Range(0f, 1f) < 0.2f)     
                    {
                        newState = State.Chasing;
                        Debug.Log($"[Houndeye] {gameObject.name} Idle -> Chasing (Player detected at {distanceToPlayer:F2}m, random chance succeeded)");
                    }
                    else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.4f)
                    {
                        newState = State.Patrol;
                        Debug.Log($"[Houndeye] {gameObject.name} Idle -> Patrol (Random patrol trigger)");
                    }
                    break;

                case State.Patrol:
                    if (CanSeePlayer() && distanceToPlayer <= 10f && UnityEngine.Random.Range(0f, 1f) < 0.2f)     
                    {
                        newState = State.Chasing;
                        Debug.Log($"[Houndeye] {gameObject.name} Patrol -> Chasing (Player detected at {distanceToPlayer:F2}m, random chance succeeded)");
                    }
                    else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.3f)
                    {
                        newState = State.Idle;
                        Debug.Log($"[Houndeye] {gameObject.name} Patrol -> Idle (Random idle trigger)");
                    }
                    break;

                case State.Alert:
                    if (distanceToPlayer <= 10f && UnityEngine.Random.Range(0f, 1f) < 0.2f)     
                    {
                        newState = State.Chasing;
                        Debug.Log($"[Houndeye] {gameObject.name} Alert -> Chasing (Player in range: {distanceToPlayer:F2}m, random chance succeeded)");
                    }
                    else if (distanceToPlayer > loseTargetRange)
                    {
                        newState = State.Idle;
                        Debug.Log($"[Houndeye] {gameObject.name} Alert -> Idle (Player lost at {distanceToPlayer:F2}m)");
                    }
                    break;

                case State.Chasing:
                    if (distanceToPlayer > 15f)
                    {
                        newState = State.Idle;
                        Debug.Log($"[Houndeye] {gameObject.name} Chasing -> Idle (Player lost at {distanceToPlayer:F2}m)");
                    }
                    else if (distanceToPlayer <= 10f && canAttack && isGrounded)
                    {
                        newState = State.Charging;
                        Debug.Log($"[Houndeye] {gameObject.name} Chasing -> Charging (Attack range: {distanceToPlayer:F2}m)");
                    }
                    break;

                case State.Charging:
                    Debug.Log($"[Houndeye] {gameObject.name} Charging state - Time elapsed: {Time.time - chargeStartTime:F2}s");
                    break;

                case State.SonicAttack:
                    Debug.Log($"[Houndeye] {gameObject.name} SonicAttack state - CanAttack: {canAttack}");
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private void ChangeState(State newState)
        {
            Debug.Log($"[Houndeye] {gameObject.name} State change: {currentState} -> {newState}");

            CleanupState();
            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            switch (newState)
            {
                case State.Patrol:
                    patrolDirection = Quaternion.Euler(0, UnityEngine.Random.Range(-45f, 45f), 0) * transform.forward;
                    patrolDirectionChangeTime = Time.time + UnityEngine.Random.Range(3f, 8f);
                    Debug.Log($"[Houndeye] {gameObject.name} New patrol direction set: {patrolDirection}");
                    break;
                case State.Charging:
                    if (chargingCoroutine == null)
                    {
                        chargingCoroutine = StartCoroutine(ChargeAttack());
                        Debug.Log($"[Houndeye] {gameObject.name} Started charging coroutine");
                    }
                    break;
                case State.SonicAttack:
                    if (attackingCoroutine == null)
                    {
                        attackingCoroutine = StartCoroutine(PerformSonicAttack());
                        Debug.Log($"[Houndeye] {gameObject.name} Started attack coroutine");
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
                Debug.Log($"[Houndeye] {gameObject.name} Stopped charging coroutine");
            }

            if (attackingCoroutine != null)
            {
                StopCoroutine(attackingCoroutine);
                attackingCoroutine = null;
                Debug.Log($"[Houndeye] {gameObject.name} Stopped attack coroutine");
            }

            if (sonicChargeEffect != null && sonicChargeEffect.isPlaying)
            {
                sonicChargeEffect.Stop();
                Debug.Log($"[Houndeye] {gameObject.name} Stopped sonic charge effect");
            }

            if (sonicChargeLight != null)
            {
                sonicChargeLight.enabled = false;
                Debug.Log($"[Houndeye] {gameObject.name} Disabled sonic charge light");
            }
        }

        private bool ShouldInitiatePackAttack()
        {
            if (isPackLeader)
            {
                nearbyPack.RemoveAll(h => h == null || h.currentState == State.Dead);

                foreach (var houndeye in nearbyPack)
                {
                    if (houndeye.currentState == State.Charging || houndeye.currentState == State.SonicAttack)
                    {
                        Debug.Log($"[Houndeye] {gameObject.name} Pack leader attack denied - Pack member already attacking");
                        return false;
                    }
                }
                Debug.Log($"[Houndeye] {gameObject.name} Pack leader initiating attack with {nearbyPack.Count} pack members");
                return true;
            }
            else
            {
                nearbyPack.RemoveAll(h => h == null || h.currentState == State.Dead);

                foreach (var houndeye in nearbyPack)
                {
                    if (houndeye.isPackLeader && houndeye.currentState == State.Charging)
                    {
                        Debug.Log($"[Houndeye] {gameObject.name} Following pack leader attack");
                        return true;
                    }
                }
                Debug.Log($"[Houndeye] {gameObject.name} Pack member waiting for leader signal");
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

                if (separationCount > 0)
                {
                    Debug.Log($"[Houndeye] {gameObject.name} Applying separation force from {separationCount} pack members");
                }

                direction = (direction + separationForce * 0.3f).normalized;
            }

            if(Vector3.Distance(transform.position, player.position) > loseTargetRange)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Player lost - distance: {Vector3.Distance(transform.position, player.position):F2}m");
                ChangeState(State.Idle);
                return;
            }

            if(Vector3.Distance(transform.position, player.position) < sonicAttackRange && canAttack)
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

            Debug.Log($"[Houndeye] {gameObject.name} Chasing - Velocity: {rb.velocity.magnitude:F2}, Direction: {direction}");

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
                Debug.Log($"[Houndeye] {gameObject.name} Changed patrol direction: {patrolDirection}");
            }

            Vector3 targetVelocity = patrolDirection * walkSpeed;
            targetVelocity.y = rb.velocity.y;
            rb.velocity = targetVelocity;

            Debug.Log($"[Houndeye] {gameObject.name} Patrolling - Velocity: {rb.velocity.magnitude:F2}");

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
                Debug.Log($"[Houndeye] {gameObject.name} Looking at player - Direction: {direction}");
            }
        }

        private IEnumerator ChargeAttack()
        {
            Debug.Log($"[Houndeye] {gameObject.name} Starting charge attack - Charge time: {chargeTime}s");
            chargeStartTime = Time.time;

            PlaySound(Plugin.Instance.HoundeyechargeSounds);

            float packMultiplier = isPackLeader ? 0f : packAttackDelay;
            float totalChargeTime = chargeTime + packMultiplier;
            Debug.Log($"[Houndeye] {gameObject.name} Total charge time: {totalChargeTime}s (Pack leader: {isPackLeader})");

            yield return new WaitForSeconds(totalChargeTime);

            if (currentState == State.Charging)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Charge completed, transitioning to sonic attack");
                ChangeState(State.SonicAttack);
            }
            else
            {
                Debug.Log($"[Houndeye] {gameObject.name} Charge interrupted, current state: {currentState}");
            }

            chargingCoroutine = null;
        }

        private IEnumerator PerformSonicAttack()
        {
            Debug.Log($"[Houndeye] {gameObject.name} Starting sonic attack - Can attack: {canAttack}");

            if (!canAttack || player == null)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Sonic attack aborted - CanAttack: {canAttack}, Player: {player != null}");
                ChangeState(State.Chasing);
                attackingCoroutine = null;
                yield break;
            }

            if (Vector3.Distance(GTPlayer.Instance.transform.position, transform.position) < sonicAttackRange)
            {
                GorillaTagger.Instance.rigidbody.AddExplosionForce(19000f * 9, transform.position, sonicAttackRange);
            }

            canAttack = false;
            Debug.Log($"[Houndeye] {gameObject.name} Attack cooldown started");

            if (sonicChargeEffect != null)
            {
                sonicChargeEffect.Play();
                Debug.Log($"[Houndeye] {gameObject.name} Played sonic attack effect");
            }

            if (sonicChargeLight != null)
            {
                sonicChargeLight.enabled = false;
                Debug.Log($"[Houndeye] {gameObject.name} Disabled sonic charge light");
            }

            PlaySound(Plugin.Instance.HoundeyeboomSounds);

            float distanceToPlayer = GetDistanceToPlayer();
            Debug.Log($"[Houndeye] {gameObject.name} Attack range check - Distance: {distanceToPlayer:F2}m, Max range: {sonicAttackRange}m");

            if (distanceToPlayer <= sonicAttackRange)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Dealing {sonicAttackDamage} damage to player");
                DealDamageToPlayer(sonicAttackDamage);
            }
            else
            {
                Debug.Log($"[Houndeye] {gameObject.name} Player out of damage range");
            }

            Debug.Log($"[Houndeye] {gameObject.name} Waiting for attack cooldown: {sonicAttackCooldown}s");
            yield return new WaitForSeconds(sonicAttackCooldown);

            canAttack = true;
            Debug.Log($"[Houndeye] {gameObject.name} Attack cooldown complete, returning to chase");
            ChangeState(State.Chasing);
            attackingCoroutine = null;
        }

        private void DealDamageToPlayer(float damage)
        {
            Debug.Log($"[Houndeye] {gameObject.name} DealDamageToPlayer called with {damage} damage (not implemented)");
        }

        private bool CanSeePlayer()
        {
            if (player == null) return false;

            float distanceToPlayer = Vector3.Distance(transform.position, player.position);
            if (distanceToPlayer > detectRange)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Player out of detect range: {distanceToPlayer:F2}m > {detectRange}m");
                return false;
            }

            Vector3 directionToPlayer = (player.position - transform.position).normalized;
            float angle = Vector3.Angle(transform.forward, directionToPlayer);
            bool canSee = distanceToPlayer <= detectRange && angle < 120f;   
            if (!canSee)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Player not visible: distance {distanceToPlayer:F2}m, angle {angle:F1}°");
            }

            Debug.Log($"[Houndeye] {gameObject.name} Player visible at {distanceToPlayer:F2}m");
            return true;
        }

        private float GetDistanceToPlayer()
        {
            return player != null ? Vector3.Distance(transform.position, player.position) : float.MaxValue;
        }

        private void CheckGrounded()
        {
            bool wasGrounded = isGrounded;
            isGrounded = Physics.Raycast(groundCheckPoint.position, Vector3.down, groundCheckDistance, groundLayer);

            if (wasGrounded != isGrounded)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Ground state changed: {isGrounded}");
            }
        }

        private void SetAnimation(string animationName)
        {
            if (animator != null)
            {
                animator.Play(animationName);
                Debug.Log($"[Houndeye] {gameObject.name} Playing animation: {animationName}");
            }
            else
            {
                Debug.LogWarning($"[Houndeye] {gameObject.name} Animator is null, cannot play: {animationName}");
            }
        }

        private void PlaySound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip);
                Debug.Log($"[Houndeye] {gameObject.name} Playing sound: {clip.name}");
            }
            else
            {
                Debug.LogWarning($"[Houndeye] {gameObject.name} Cannot play sound - AudioSource: {audioSource != null}, Sounds: {sounds?.Length ?? 0}");
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > soundInterval && UnityEngine.Random.Range(0f, 1f) < 0.15f)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Playing random idle sound");
                PlaySound(Plugin.Instance.HoundeyeidleSounds);
                lastSoundTime = Time.time;
            }
        }

        public void TakeDamage(float damage)
        {
            if (currentState == State.Dead)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Damage ignored - already dead");
                return;
            }

            Debug.Log($"[Houndeye] {gameObject.name} Taking {damage} damage. Health: {currentHealth}/{maxHealth}");
            currentHealth -= damage;

            if (currentHealth <= 0)
            {
                Debug.Log($"[Houndeye] {gameObject.name} Health depleted, dying");
                Die();
            }
            else
            {
                Debug.Log($"[Houndeye] {gameObject.name} Health remaining: {currentHealth}/{maxHealth}");
            }
        }

        private void Die()
        {
            Debug.Log($"[Houndeye] {gameObject.name} Die() called");
            ChangeState(State.Dead);
            SetAnimation("houndeye_death");
            PlaySound(Plugin.Instance.HoundeyedeathSounds);

            if (bodyCollider != null)
            {
                bodyCollider.enabled = false;
                Debug.Log($"[Houndeye] {gameObject.name} Body collider disabled");
            }

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
                Debug.Log($"[Houndeye] {gameObject.name} Rigidbody set to kinematic");
            }

            Debug.Log($"[Houndeye] {gameObject.name} Scheduled for destruction in 3 seconds");
            Destroy(gameObject, 3f);
        }
    }
}
