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

using GorillaLocomotion;
using GPhys.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects.RaceX.ShockFamily.Heavy
{
    public class ClassicVortigore : GNPC
    {
        // idle
        private static AudioClip[] _VortigoreidleSoundsClips;
        internal static AudioClip[] VortigoreidleSounds => _VortigoreidleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("voltigore_idle1"),
            GSounds.Get("voltigore_idle2"),
            GSounds.Get("voltigore_idle3"),
        };
        // alert
        private static AudioClip[] _VortigorealertSoundsClips;
        internal static AudioClip[] VortigorealertSounds => _VortigorealertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("voltigore_alert1"),
            GSounds.Get("voltigore_alert2"),
            GSounds.Get("voltigore_alert3"),
        };
        // chatting
        private static AudioClip[] _VortigorecommunicateSoundsClips;
        internal static AudioClip[] VortigorecommunicateSounds => _VortigorecommunicateSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("voltigore_communicate1"),
            GSounds.Get("voltigore_communicate2"),
            GSounds.Get("voltigore_communicate3"),
        };
        // chomp
        private static AudioClip[] _VortigoremeleeAttackSoundsClips;
        internal static AudioClip[] VortigoremeleeAttackSounds => _VortigoremeleeAttackSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("voltigore_attack_melee1"),
            GSounds.Get("voltigore_attack_melee2"),
        };
        // zap
        private static AudioClip[] _VortigorerangedAttackSoundsClips;
        internal static AudioClip[] VortigorerangedAttackSounds => _VortigorerangedAttackSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("voltigore_attack_shock"),
        };
        // ow
        private static AudioClip[] _VortigorepainSoundsClips;
        internal static AudioClip[] VortigorepainSounds => _VortigorepainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("voltigore_pain1"),
            GSounds.Get("voltigore_pain2"),
            GSounds.Get("voltigore_pain3"),
            GSounds.Get("voltigore_pain4"),
        };
        // dead
        private static AudioClip[] _VortigoredeathSoundsClips;
        internal static AudioClip[] VortigoredeathSounds => _VortigoredeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("voltigore_die1"),
            GSounds.Get("voltigore_die2"),
            GSounds.Get("voltigore_die3"),
        };
        // stomps and running grunts
        private static AudioClip[] _VortigorefootstepSoundsClips;
        internal static AudioClip[] VortigorefootstepSounds => _VortigorefootstepSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("voltigore_footstep1"),
            GSounds.Get("voltigore_footstep2"),
            GSounds.Get("voltigore_footstep3"),
            GSounds.Get("voltigore_run_grunt1"),
            GSounds.Get("voltigore_run_grunt2"),
        };

        public override string NpcClass => "Race-X";

        public enum VortigoreType
        {
            Adult,
            Baby
        }

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Chasing,
            ChargeAttack,
            MeleeAttack,
            RangedAttack,
            Dead
        }

        private State currentState = State.Idle;
        private State previousState;

        public VortigoreType vortigoreType = VortigoreType.Adult;

        public float walkSpeed = 2.5f;
        public float runSpeed = 5.5f;
        public float turnSpeed = 90f;
        public float detectionRange = 18f;
        public float loseTargetRange = 25f;

        public float meleeRange = 3.5f;
        public float meleeDamage = 30f;
        public float meleeAttackCooldown = 2f;

        public float rangedAttackRange = 30f;
        public float rangedAttackMinRange = 5f;
        public float rangedAttackDamage = 40f;
        public float rangedAttackCooldown = 4f;
        public float chargeTime = 1.5f;

        public float explosionRadius = 8f;
        public float explosionDamage = 50f;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] communicateSounds;
        public AudioClip[] meleeAttackSounds;
        public AudioClip[] rangedAttackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] footstepSounds;

        public ParticleSystem electricChargeEffect;
        public Light electricLight;
        public static GameObject electricBallPrefab;
        public static GameObject electricBallExplosionPrefab;
        public Transform[] electricAttachments;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;

        private float lastMeleeTime = -100f;
        private float lastRangedTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float patrolChangeInterval = 6f;
        private float chargeStartTime;
        private float nextFootstepTime;

        private bool isAttacking = false;
        private bool isCharging = false;

        private const string ANIM_IDLE = "idle";
        private const string ANIM_WALK = "walk";
        private const string ANIM_RUN = "run";
        private string[] ANIM_MELEE = new string[] { "melee_attack_01", "melee_attack_02" };
        private const string ANIM_RANGED = "range_attack";
        private const string ANIM_DEATH = "death";
        private const string ANIM_FLINCH = "flinch";

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float meleeRangeSqr;
        private float rangedAttackRangeSqr;
        private float rangedAttackMinRangeSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;

        public List<Transform> Feet;

        protected override void Start()
        {
            ApplyVortigoreType();
            base.Start();

            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            meleeRangeSqr = meleeRange * meleeRange;
            rangedAttackRangeSqr = rangedAttackRange * rangedAttackRange;
            rangedAttackMinRangeSqr = rangedAttackMinRange * rangedAttackMinRange;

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
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (electricLight != null)
                electricLight.enabled = false;

            electricChargeEffect = FindBone("Particle").GetComponent<ParticleSystem>();

            if (rb != null)
            {
                rb.mass = vortigoreType == VortigoreType.Adult ? 200f : 80f;
                rb.drag = 2f;
                rb.angularDrag = 5f;
                rb.freezeRotation = true;
            }

            Feet = new List<Transform>();

            var targets = transform.GetComponentsInChildren<Transform>();

            for (int i = 0; i < targets.Length; i++)
            {
                var child = targets[i];
                if (child == null) continue;

                if (child.name.IndexOf("foot", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var col = child.GetComponent<Collider>();
                    if (col != null) col.enabled = true;

                    if (bodyCollider != null && col != null)
                    {
                        Physics.IgnoreCollision(bodyCollider, col);
                    }
                    else if (this.GetComponent<Collider>() != null && col != null)
                    {
                        Physics.IgnoreCollision(this.GetComponent<Collider>(), col);
                    }

                    var rb = child.GetComponent<Rigidbody>();
                    if (rb == null)
                    {
                        rb = child.gameObject.AddComponent<Rigidbody>();
                        rb.isKinematic = true;
                    }

                    var foot = child.gameObject.AddComponent<VortigoreFoot>();
                    foot.gonarch = this;

                    var source = child.gameObject.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.volume = 5f;
                    source.spatialBlend = 1f;
                    source.maxDistance = 40f;
                    foot.audioSource = source;

                    Feet.Add(child);
                }
            }

            this.RagdollCounterpart = vortigoreType == VortigoreType.Adult ?
                Plugin.Instance.VortigoreCounterpart : Plugin.Instance.BabyVortigoreCounterpart;

            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = gameobject;
                string boneName = vortigoreType == VortigoreType.Adult ? "Bone41" : "Bone41";
                Rigidbody baseRB = FindBone(boneName, obj.transform)?.GetComponent<Rigidbody>();
                if (baseRB != null)
                    baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                string modelName = vortigoreType == VortigoreType.Adult ? "voltigore_ref" : "voltigore_ref";
                FindBone(modelName)?.gameObject.SetActive(false);

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });

                Destroy(obj.GetComponent<Collider>());
                Destroy(obj.GetComponent<Rigidbody>());

                Destroy(gameObject.GetComponent<Rigidbody>());
                Destroy(gameObject.GetComponent<Collider>());
            };
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void ApplyVortigoreType()
        {
            switch (vortigoreType)
            {
                case VortigoreType.Adult:
                    maxHealth = 320f;
                    meleeDamage = 40f;
                    rangedAttackDamage = 50f;
                    walkSpeed = 2.5f;
                    runSpeed = 5.5f;
                    meleeRange = 3.5f;
                    rangedAttackRange = 30f;
                    rangedAttackCooldown = 4f;
                    break;

                case VortigoreType.Baby:
                    maxHealth = 60f;
                    meleeDamage = 15f;
                    rangedAttackDamage = 20f;
                    walkSpeed = 1.8f;
                    runSpeed = 4.8f;
                    meleeRange = 2f;
                    rangedAttackRange = 15f;
                    rangedAttackCooldown = 15f;
                    break;
            }
            currentHealth = maxHealth;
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
                var npcs = GNPC.FindTargets();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead)
                    continue;

                if (npc.gameObject.GetComponent<ClassicVortigore>() != null)
                    continue;

                sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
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

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > patrolChangeInterval && UnityEngine.Random.value < 0.4f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > patrolChangeInterval && UnityEngine.Random.value < 0.3f)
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
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;

                        if (distSqr <= meleeRangeSqr && Time.time - lastMeleeTime >= meleeAttackCooldown)
                        {
                            newState = State.MeleeAttack;
                        }
                        else if ((distSqr >= rangedAttackMinRangeSqr && distSqr <= rangedAttackRangeSqr
                                && Time.time - lastRangedTime >= rangedAttackCooldown) && vortigoreType == VortigoreType.Adult)
                        {
                            newState = State.ChargeAttack;
                        }
                    }
                    break;

                case State.ChargeAttack:
                case State.MeleeAttack:
                case State.RangedAttack:
                    if (!isAttacking && !isCharging)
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

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("ChargeAttack");
            StopNamedCoroutine("RangedAttack");

            if (electricLight != null)
                electricLight.enabled = false;

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.MeleeAttack:
                    StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
                    break;

                case State.ChargeAttack:
                    StartNamedCoroutine("ChargeAttack", PerformChargeAttack());
                    break;

                case State.RangedAttack:
                    StartNamedCoroutine("RangedAttack", PerformRangedAttack());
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

                case State.ChargeAttack:
                    HandleCharging();
                    break;
            }
        }

        private void HandleIdle()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
            PlayAnimation(ANIM_IDLE);

            if (UnityEngine.Random.value < 0.01f)
            {
                PlaySound(communicateSounds);
            }
        }

        private void HandlePatrol()
        {
            if (Vector3.Distance(transform.position, patrolTarget) < 2f)
            {
                SetRandomPatrolTarget();
            }

            MoveTowards(patrolTarget, walkSpeed);
            LookAt(patrolTarget, turnSpeed);
            PlayAnimation(ANIM_WALK);
        }

        private void HandleAlert()
        {
            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
                PlayAnimation(ANIM_IDLE);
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
            PlayAnimation(ANIM_RUN);
        }

        private void HandleCharging()
        {
            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed);

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            PlayAnimation(ANIM_RANGED);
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
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 12f;
            patrolTarget = transform.position + new Vector3(randomOffset.x, 0, randomOffset.y);
        }

        private IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;
            lastMeleeTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            PlayAnimation(ANIM_MELEE);
            PlaySound(meleeAttackSounds);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            yield return new WaitForSeconds(0.5f);

            if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance <= meleeRange)
                {
                    DealMeleeDamage();
                }
            }

            yield return new WaitForSeconds(1f);

            isAttacking = false;
        }

        private IEnumerator PerformChargeAttack()
        {
            isCharging = true;
            chargeStartTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (electricChargeEffect != null)
                electricChargeEffect.Play();

            if (electricLight != null)
                electricLight.enabled = true;

            PlaySound(rangedAttackSounds);

            StartElectricalEffects();

            yield return new WaitForSeconds(chargeTime);

            isCharging = false;

            if (currentState == State.ChargeAttack)
            {
                ChangeState(State.RangedAttack);
            }
        }

        private IEnumerator PerformRangedAttack()
        {
            isAttacking = true;
            lastRangedTime = Time.time;

            if (electricChargeEffect != null)
                electricChargeEffect.Stop();

            if (electricLight != null)
                electricLight.enabled = false;

            FireElectricalBall();

            if (vortigoreType == VortigoreType.Baby && UnityEngine.Random.Range(1, 150) == 1)
            {
                yield return new WaitForSeconds(1f);
                if (!isDead)
                {
                    TakeDamage(maxHealth + 10f);
                }
                yield break;
            }

            yield return new WaitForSeconds(1f);

            isAttacking = false;
        }

        private void StartElectricalEffects()
        {
            if (electricAttachments == null || electricAttachments.Length < 3)
                return;

            for (int i = 0; i < electricAttachments.Length; i++)
            {
                if (electricAttachments[i] == null)
                    continue;
            }
        }

        protected internal override float PossessedAttackInterval => 1.2f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !electricBallPrefab) return false;
            FireElectricalBallAt(PossessionAimPoint(aim, 30f));
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (isAttacking) return true;
            currentTarget = PossessionAimVictim(aim, meleeRange);
            currentAnim = "";
            StartCoroutine(PerformMeleeAttack());
            return true;
        }

        private void FireElectricalBall()
        {
            if (currentTarget && electricBallPrefab) FireElectricalBallAt(currentTarget.position);
        }

        private void FireElectricalBallAt(Vector3 targetPosition)
        {

            Transform firePoint = electricChargeEffect != null ?
                electricChargeEffect.transform : this.transform;

            Vector3 firePosition = firePoint.position;
            Vector3 direction = (targetPosition - firePosition).normalized;

            GameObject electricBall = Instantiate(electricBallPrefab, firePosition, Quaternion.LookRotation(direction));

            var ballRb = electricBall.AddComponent<Rigidbody>();
            SphereCollider col = ballRb.gameObject.AddComponent<SphereCollider>();
            col.radius = 0.32f;
            ballRb.useGravity = false;
            col.includeLayers = ~0; // collide with everything
            if (ballRb != null)
            {
                ballRb.velocity = direction * 20f;
            }

            var electricalBall = electricBall.AddComponent<VortigoreElectricalBall>();
            electricalBall.damage = rangedAttackDamage;
            electricalBall.owner = this;

            Destroy(electricBall, 8f);
        }

        private void DealMeleeDamage()
        {
            if (currentTarget == null)
                return;
            if (DamageWhilePossessed(currentTarget, meleeDamage, GTHealth.DamageType.Slash)) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(meleeDamage, GTHealth.DamageType.Slash, "Vortigore");

                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                knockback.y = 0.5f;
                GTHealth.Instance.DoLaunch(knockback * 12f);
            }
            else if (currentTarget.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(meleeDamage, "Vortigore");
            }

            BloodSystem.SplashBlood(currentTarget.position);
        }

        public string currentAnim = "";

        private void PlayAnimation(string animationName)
        {
            if (currentAnim == animationName)
                return;
            if (animator != null && !string.IsNullOrEmpty(animationName))
            {
                animator.CrossFade(animationName, 0.2f);
                currentAnim = animationName;
            }
        }

        public void PlayAnimation(string[] animationClips)
        {
            if (animationClips == null || animationClips.Length == 0)
                return;
            string clip = animationClips[UnityEngine.Random.Range(0, animationClips.Length)];
            PlayAnimation(clip);
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        [Obsolete]
        [Unused]
        private void PlayFootstepSounds() => Log.Warn("PlayFootstepSounds is obsolete and unused.");

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 8f && UnityEngine.Random.value < 0.1f)
            {
                if (currentTarget != null)
                    PlaySound(communicateSounds);
                else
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

            if (UnityEngine.Random.value < 0.3f && currentState != State.MeleeAttack &&
                currentState != State.RangedAttack && currentState != State.ChargeAttack)
            {
                PlayAnimation(ANIM_FLINCH);
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnimation(ANIM_DEATH);
            PlaySound(deathSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("ChargeAttack");
            StopNamedCoroutine("RangedAttack");

            /* if (vortigoreType == VortigoreType.Adult)
             {
                 StartCoroutine(DeathExplosion());
             }
             else
             {
                 Destroy(gameObject, 3f);
             }*/
            Destroy(gameObject, 5f);
        }

        private IEnumerator DeathExplosion()
        {
            yield return new WaitForSeconds(0.5f);

            Collider[] hitColliders = Physics.OverlapSphere(transform.position, explosionRadius);
            foreach (var hitCollider in hitColliders)
            {
                if (hitCollider.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(explosionDamage, GTHealth.DamageType.Blast, "Vortigore");
                }
                else if (hitCollider.TryGetComponent(out GNPC npc) && npc != this)
                {
                    npc.TakeDamage(explosionDamage, "Vortigore");
                }
            }

            BloodSystem.SplashBlood(transform.position);

            Destroy(gameObject, 0.1f);
        }

        public class VortigoreElectricalBall : MonoBehaviour
        {
            public float damage = 200f;
            public ClassicVortigore owner;

            private void OnCollisionEnter(Collision collision)
            {
                // everything in the circle
                Collider[] hitColliders = Physics.OverlapSphere(transform.position, 4f);
                var zapped = new HashSet<Transform>();
                for (int i = 0; i < hitColliders.Length; i++)
                {
                    var hitCollider = hitColliders[i];
                    if (owner && owner.isBeingMindControlled)
                    {
                        // once each, a rig has a lot of colliders.
                        var victim = AGrunt.HitTarget(hitCollider);
                        if (victim && victim != owner.transform && zapped.Add(victim)) owner.DamageWhilePossessed(victim, damage, GTHealth.DamageType.Shock);
                        continue;
                    }
                    if (hitCollider.transform.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(damage, GTHealth.DamageType.Shock, "Vortigore");
                    }
                    else if (hitCollider.TryGetComponent(out GNPC npc) && npc != owner)
                    {
                        npc.TakeDamage(damage, "Vortigore");
                    }
                }

                Destroy(gameObject, 0.0001f);
                Destroy(Instantiate(ClassicVortigore.electricBallExplosionPrefab, transform.position, Quaternion.identity), 3f);
            }
        }

        public class VortigoreFoot : MonoBehaviour // just a slight modification of GonarchFoot to work with Vortigore
        {
            public ClassicVortigore gonarch;
            public AudioSource audioSource;
            public float cooldown = 0.25f;

            private float _nextAllowedTime;

            public void OnCollisionEnter(Collision c) => Footstep();

            public void OnTriggerEnter(Collider o) => Footstep();

            private void Footstep()
            {
                if (Time.time < _nextAllowedTime) return;
                _nextAllowedTime = Time.time + cooldown;

                if (
                    gonarch != null &&
                    gonarch.footstepSounds != null &&
                    gonarch.footstepSounds.Length > 0 &&
                    audioSource != null
                )
                {
                    var clip = gonarch.footstepSounds[
                        UnityEngine.Random.Range(0, gonarch.footstepSounds.Length)
                    ];
                    if (clip != null) audioSource.PlayOneShot(clip);
                }
            }
        }

        public VortigoreType Type => vortigoreType;
        public bool IsCharging => isCharging;
        public bool IsAttacking => isAttacking;
    }
}
