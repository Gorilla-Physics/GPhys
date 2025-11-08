using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Abstracts;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

public enum HoundeyeType
{
    Normal,
    Starved,
    Combine
}

namespace GPhys.Types.Objects
{
    public class Houndeye : GNPC
    {
        public Transform player;

        public float detectRange = 15f;
        public float loseTargetRange = 20f;

        public float walkSpeed = 0.8f;
        public float runSpeed = 4f;
        public float turnSpeed = 8f;

        public float sonicAttackDamage = 50f;
        public float sonicAttackRange = 8f;
        public float sonicAttackCooldown = 3f;
        public float chargeTime = 2f;
        public AnimationCurve sonicChargeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        public float packCoordinationRange = 12f;
        public float packAttackDelay = 0.5f;

        public AudioSource audioSource;
        public ParticleSystem sonicChargeEffect;
        public Light sonicChargeLight;

        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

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

        private enum State
        { Idle, Patrol, Alert, Chasing, Charging, SonicAttack, Dead }

        private State currentState = State.Idle;
        private State previousState;
        public HoundeyeType houndeyeType = HoundeyeType.Normal;

        private Vector3 patrolDirection;
        private float patrolDirectionChangeTime;

        private static readonly List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 2.0f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 5.0f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        protected override void Start()
        {
            maxHealth = 35f;
            base.Start();

            rb = GetComponent<Rigidbody>();
            audioSource = GetComponent<AudioSource>();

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

            this.RagdollCounterpart = Plugin.Instance.HoundeyeCounterpart;
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = FindBone("ROOT", obj.transform)?.GetComponent<Rigidbody>();
                baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                FindBone("houndeye").gameObject.SetActive(false); // Disable original model
                FindBone("houndeye_eye").gameObject.SetActive(false); // Disable original model

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());

                Destroy(this.gameObject.GetComponent<Rigidbody>());
                Destroy(this.gameObject.GetComponent<CapsuleCollider>());
            };

            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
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

        protected override void OnDestroy()
        {
            allHoundeyes.Remove(this);
            base.OnDestroy();
        }

        protected override void Update()
        {
            if (isDead) return;

            base.Update();

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                player = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }
            if (player == null)
            {
                if (currentState != State.Idle && currentState != State.Patrol)
                {
                    ChangeState(State.Idle);
                }
                else if (currentState == State.Idle && Time.time - lastStateChangeTime > patrolStateChangeInterval)
                {
                    ChangeState(State.Patrol);
                }
                else if (currentState == State.Patrol && Time.time - lastStateChangeTime > patrolStateChangeInterval)
                {
                    ChangeState(State.Idle);
                }
                HandleState(0f);
                canAttack = true; // Reset attack state if no player is found
                return;
            }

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

        protected override void Think()
        {
            if (isDead) return;
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(Plugin.Instance.HoundeyedeathSounds);
        }

        protected override void OnDie()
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

        private void UpdatePackBehavior()
        {
            if (Time.time - lastPackUpdate < packUpdateInterval) return;
            lastPackUpdate = Time.time;

            allHoundeyes.RemoveAll(h => h == null || h.isDead);
            nearbyPack.Clear();

            foreach (var houndeye in allHoundeyes)
            {
                if (houndeye != this && houndeye != null && !houndeye.isDead)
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
                        if (CanSeePlayer() && distanceToPlayer <= 96f)
                        {
                            newState = State.Chasing;
                        }
                    }
                    else
                    {
                        if (CanSeePlayer() && distanceToPlayer <= 160f && UnityEngine.Random.Range(0f, 1f) < 0.5f)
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
                        if (CanSeePlayer() && distanceToPlayer <= 96f)
                        {
                            newState = State.Chasing;
                        }
                    }
                    else
                    {
                        if (CanSeePlayer() && distanceToPlayer <= 160f && UnityEngine.Random.Range(0f, 1f) < 0.5f)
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
                        if (distanceToPlayer <= 96f)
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
                        if (distanceToPlayer <= 160f && UnityEngine.Random.Range(0f, 1f) < 0.5f)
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
                        if (distanceToPlayer > 360f)
                        {
                            newState = State.Idle;
                        }
                        else if (distanceToPlayer <= 48f && canAttack && isGrounded)
                        {
                            newState = State.Charging;
                        }
                        else if (distanceToPlayer <= 10 && canAttack)
                        {
                            newState = State.Charging;
                        }
                    }
                    else
                    {
                        if (distanceToPlayer > 440f)
                        {
                            newState = State.Idle;
                        }
                        else if (distanceToPlayer <= 48f && canAttack && isGrounded)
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
            StopNamedCoroutine("ChargeAttack");
            StopNamedCoroutine("SonicAttack");

            if (sonicChargeEffect != null && sonicChargeEffect.isPlaying)
            {
                sonicChargeEffect.Stop();
            }

            if (sonicChargeLight != null)
            {
                sonicChargeLight.enabled = false;
            }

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
                    StartNamedCoroutine("ChargeAttack", ChargeAttack());
                    break;

                case State.SonicAttack:
                    StartNamedCoroutine("SonicAttack", PerformSonicAttack());
                    break;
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
                nearbyPack.RemoveAll(h => h == null || h.isDead);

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
                nearbyPack.RemoveAll(h => h == null || h.isDead);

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
                    LookAt(player.position, turnSpeed);
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;

                case State.Chasing:
                    SetAnimation("houndeye_skeleton_run");
                    ChasePlayer();
                    break;

                case State.Charging:
                    SetAnimation("houndeye_skeleton_attack");
                    LookAt(player.position, turnSpeed);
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

                foreach (var houndeye in nearbyPack)
                {
                    if (houndeye == null) continue;

                    Vector3 diff = transform.position - houndeye.transform.position;
                    if (diff.magnitude < 3f && diff.magnitude > 0f)
                    {
                        separationForce += diff.normalized / diff.magnitude;
                    }
                }

                direction = (direction + separationForce * 0.3f).normalized;
            }

            if (Vector3.Distance(transform.position, player.position) > loseTargetRange * 20f)
            {
                ChangeState(State.Idle);
                return;
            }

            float distance = Vector3.Distance(transform.position, player.position);
            if (distance < sonicAttackRange && canAttack)
            {
                if (distance <= sonicAttackRange * 0.8f && ShouldInitiatePackAttack())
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

        private IEnumerator ChargeAttack()
        {
            chargeStartTime = Time.time;

            var sound = Plugin.Instance.HoundeyechargeSounds[Random.Range(0, Plugin.Instance.HoundeyechargeSounds.Length)];

            PlaySound(new AudioClip[] { sound });

            float packMultiplier = isPackLeader ? 0f : packAttackDelay;
            float totalChargeTime = sound.length;

            yield return new WaitForSeconds(totalChargeTime);

            if (currentState == State.Charging)
            {
                ChangeState(State.SonicAttack);
            }
        }

        private IEnumerator PerformSonicAttack()
        {
            if (!canAttack || player == null)
            {
                ChangeState(State.Chasing);
                yield break;
            }

            canAttack = false;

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

            int squadCount = 1 + nearbyPack.Count;
            float squadBonus = 1f + (Mathf.Max(0, squadCount - 1) * 1.1f);
            float baseDamage = sonicAttackDamage * squadBonus;

            if (distanceToPlayer <= sonicAttackRange)
            {
                float proximityMultiplier = 1f - Mathf.Clamp01(distanceToPlayer / sonicAttackRange);
                float damage = baseDamage * (0.5f + proximityMultiplier * 0.5f);

                if (player.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(damage, GTHealth.DamageType.Sonic);
                }
                else if (player.GetComponent<Scientist>() != null)
                {
                    var sci = player.GetComponent<Scientist>();
                    sci.TakeDamage(damage);
                }
            }

            yield return new WaitForSeconds(sonicAttackCooldown);

            canAttack = true;
            ChangeState(State.Chasing);
        }

        private void DealDamageToPlayer(float damage)
        {
            GTHealth.Instance.Damage(damage, GTHealth.DamageType.Sonic);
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

        private void DealDamageToTarget()
        {
            if (player == null) return;

            if (player.transform.root == GorillaTagger.Instance.transform.root)
            {
                Debug.Log($"Houndeye [{name}] dealing {sonicAttackDamage} damage to player.");
                GTHealth.Instance.Damage(sonicAttackDamage, GTHealth.DamageType.Sonic);
            }
            else if (player.GetComponent<GNPC>() != null)
            {
                var sci = player.GetComponent<GNPC>();
                Debug.Log($"Houndeye [{name}] dealing {sonicAttackDamage} damage to GNPC [{sci.name}].");
                sci.TakeDamage(sonicAttackDamage);
            }
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GTPlayer.Instance != null && GlobalGorillaTransform != null)
            {
                sharedPotentialTargets.Add(GlobalGorillaTransform);
            }

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = GameObject.FindObjectsOfType<GNPC>();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead) continue;
                if (npc.gameObject.GetComponent<Houndeye>() != null) continue; // Don't target other houndeyes, they work together this isnt a boxing match

                sharedPotentialTargets.Add(npc.transform);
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
                if (distSqr < minDistSqr && distSqr < detectRange * detectRange)
                {
                    minDistSqr = distSqr;
                    nearest = target;
                }
            }
            return nearest;
        }
    }
}