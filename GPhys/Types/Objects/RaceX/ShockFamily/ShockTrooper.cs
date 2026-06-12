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
using GPhys.Types;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects.RaceX.ShockFamily
{
    public class ShockTrooper : GNPC
    {
        public override string NpcClass => "Race-X";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Chasing,
            MeleeAttack,
            RangedAttack,
            GrenadeAttack,
            TakingCover,
            Reloading,
            Suppressing,
            Dead
        }

        private State currentState = State.Idle;
        private State previousState;

        public float walkSpeed = 2.8f;
        public float runSpeed = 5.2f;
        public float sprintSpeed = 7f;
        public float turnSpeed = 120f;
        public float detectionRange = 20f;
        public float loseTargetRange = 30f;

        public float meleeRange = 2.8f;
        public float meleeDamage = 35f;
        public float meleeAttackCooldown = 1.8f;

        public float rangedAttackRange = 35f;
        public float rangedAttackMinRange = 4f;
        public float rangedAttackDamage = 20f;
        public float rangedAttackCooldown = 0.35f;
        public int magazineSize = 36;
        public int currentAmmo = 36;
        public float reloadTime = 2.5f;
        public float rechargeSpeed = 0.5f;

        public float grenadeRange = 40f;
        public float grenadeMinRange = 8f;
        public float grenadeDamage = 60f;
        public float grenadeCooldown = 6f;
        public float grenadeThrowTime = 1.5f;

        public float coverSearchDistance = 15f;
        public float tacticalRetreatChance = 0.3f;
        public float lowHealthThreshold = 0.4f;
        public float suppressFireChance = 0.6f;

        public string idleSentence = "ST_IDLE0";
        public string combatIdleSentence = "ST_MONST0";
        public string alertSentence = "ST_ALERT0";
        public string meleeAttackSentence = "ST_CHARGE0";
        public string rangedAttackSentence = "ST_CHARGE0";
        public string grenadeThrowSentence = "ST_THROW0";
        public string reloadSentence = "ST_COVER0";
        public string painSentence = "ST_ALERT1";
        public string deathSentence = "ST_ALERT2";
        public string coverSentence = "ST_COVER0";
        public string chargeSentence = "ST_CHARGE0";
        public string tauntSentence = "ST_TAUNT0";
        public string checkSentence = "ST_CHECK0";
        public string questionSentence = "ST_QUEST0";
        public string answerSentence = "ST_ANSWER0";
        public string clearSentence = "ST_CLEAR0";

        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] fireSounds;

        public AudioClip[] footstepSounds;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public static GameObject sporeGrenadePrefab;
        public static GameObject sporeGrenadePrefabBoom;
        public static GameObject shockBeamPrefab;
        public static GameObject shockBeamPrefabBoom;
        public Transform grenadeThrowPoint;
        public Transform weaponAttachPoint;
        public ParticleSystem muzzleFlash;
        public Light muzzleFlashLight;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private Vector3 coverPosition;

        private float lastMeleeTime = -100f;
        private float lastRangedTime = -100f;
        private float lastGrenadeTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float lastChargeTime = 0f;
        private float patrolChangeInterval = 6f;
        private float takingCoverUntil = 0f;
        private float blinkTimer = 0f;
        private float lastBlinkTime = 0f;
        private float lastBlinkInterval = 0f;
        private float burstShotCount = 0f;
        private float maxBurstShots = 2f;

        private bool isAttacking = false;
        private bool isReloading = false;
        private bool isTakingCover = false;
        private bool needsReload = false;
        private bool hasSpawnedRoach = false;
        private bool isSprinting = false;
        private bool isStanding = false;
        private bool isSuppressing = false;
        private bool canSpeak = true;
        private bool firstEncounter = true;

        private float lastAttackEndTime = 0f;

        #region Anims

        private const string ANIM_IDLE = "idle";
        private const string ANIM_WALK = "walk";
        private const string ANIM_RUN = "run";
        private const string ANIM_SPRINT = "sprint";
        private const string ANIM_MELEE = "melee_attack";
        private const string ANIM_WALK_HURT = "walk";
        private const string ANIM_RUN_HURT = "sprint";
        private const string ANIM_IDLE_ANGRY = "idle";
        private const string ANIM_RANGED_STANDING = "ranged_attack";
        private const string ANIM_GRENADE = "grenade_throw";
        private const string ANIM_RELOAD = "reload";
        private const string ANIM_CROUCH_IDLE = "crouch_idle";
        private const string ANIM_FLINCH = "flinch";
        private const string ANIM_DEATH = "death";
        private const string ANIM_RANGED_CROUCHING = "crouch_shoot";
        private const string ANIM_SIGNAL1 = "signal1";
        private const string ANIM_SIGNAL2 = "signal2";

        #endregion Anims

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float meleeRangeSqr;
        private float rangedAttackRangeSqr;
        private float rangedAttackMinRangeSqr;
        private float grenadeRangeSqr;
        private float grenadeMinRangeSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;

        private static bool squadQuestionAsked = false;
        private static float lastSquadSpeakTime = 0f;
        private int voicePitch = 100;

        protected override void Start()
        {
            maxHealth = 300f;
            base.Start();

            isDangerous = true;
            isCombine = false;

            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            meleeRangeSqr = meleeRange * meleeRange;
            rangedAttackRangeSqr = rangedAttackRange * rangedAttackRange;
            rangedAttackMinRangeSqr = rangedAttackMinRange * rangedAttackMinRange;
            grenadeRangeSqr = grenadeRange * grenadeRange;
            grenadeMinRangeSqr = grenadeMinRange * grenadeMinRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            audioSource.maxDistance = 20f;

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            if (grenadeThrowPoint == null)
                grenadeThrowPoint = FindBone("Bip01 R Hand") ?? transform;

            if (weaponAttachPoint == null)
                weaponAttachPoint = FindBone("roach_drop") ?? transform;

            SetRandomPatrolTarget();
            lastStateChangeTime = Time.time;
            lastChargeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            blinkTimer = Time.time + UnityEngine.Random.Range(3f, 6f);

            voicePitch = UnityEngine.Random.Range(0, 1) == 0 ?
                UnityEngine.Random.Range(109, 117) : UnityEngine.Random.Range(100, 107);

            if (rb != null)
            {
                rb.mass = 180f;
                rb.drag = 2f;
                rb.angularDrag = 5f;
                rb.freezeRotation = true;
            }

            SetWeaponBodyGroup(true);

            this.RagdollCounterpart = Plugin.Instance.ShockTrooperCounterpart;
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = gameobject;
                Rigidbody baseRB = FindBone("Bip01 Pelvis", obj.transform)?.GetComponent<Rigidbody>();
                if (baseRB != null)
                    baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                FindBone("strooper_rifle_reference").gameObject.SetActive(false);
                FindBone("strooper_reference").gameObject.SetActive(false);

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
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void SetWeaponBodyGroup(bool hasWeapon)
        {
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

            UpdateAmmoRecharge();
            UpdateBlinking();
            UpdateState();
            HandleCurrentState();
            UpdateSprinting();
            PlayRandomSounds();
        }

        private void UpdateAmmoRecharge()
        {
            if (Time.time - lastChargeTime >= rechargeSpeed && currentAmmo < magazineSize)
            {
                currentAmmo++;
                lastChargeTime = Time.time;
                if (currentAmmo >= magazineSize)
                {
                    needsReload = false;
                }
            }
        }

        private void UpdateBlinking()
        {
            if (Time.time >= blinkTimer && !isDead)
            {
                StartNamedCoroutine("Blink", BlinkSequence());
                blinkTimer = Time.time + UnityEngine.Random.Range(3f, 7f);
            }
        }

        private IEnumerator BlinkSequence()
        {
            for (int i = 1; i <= 3; i++)
            {
                yield return new WaitForSeconds(0.1f);
            }
            yield return new WaitForSeconds(0.1f);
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

                if (npc.gameObject.GetComponent<ShockTrooper>() != null)
                    continue;

                if (!npc.IsCombine)
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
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
                    if (CanSeeTarget(target))
                    {
                        closestDistance = distSqr;
                        bestTarget = target;
                    }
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
                        SpeakAlert();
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
                        ChangeState(State.Patrol);
                    }
                }
            }
        }

        private void SpeakAlert()
        {
            if (CanSpeak())
            {
                if (currentTarget != null)
                {
                    if (currentTarget.root == GorillaTagger.Instance.transform.root)
                    {
                        PlaySentence(alertSentence);
                    }
                    else
                    {
                        PlaySentence(alertSentence);
                    }
                }
                JustSpoke();
            }
        }

        private bool CanSpeak()
        {
            return canSpeak && Time.time > lastSquadSpeakTime + UnityEngine.Random.Range(1.5f, 2f);
        }

        private void JustSpoke()
        {
            lastSquadSpeakTime = Time.time + UnityEngine.Random.Range(1.5f, 2f);
        }

        private void UpdateState()
        {
            if (isDead)
                return;

            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;
            bool isLowHealth = GetHealthPercentage() < lowHealthThreshold;

            if (Time.time - lastAttackEndTime < 0.3f) // 0.5s pause after burst
                return;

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
                        newState = State.Patrol;
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;

                        if (distSqr <= meleeRangeSqr && Time.time - lastMeleeTime >= meleeAttackCooldown)
                        {
                            newState = State.MeleeAttack;
                        }
                        else if (distSqr >= grenadeMinRangeSqr && distSqr <= grenadeRangeSqr
                                && Time.time - lastGrenadeTime >= grenadeCooldown
                                && UnityEngine.Random.value < 0.3f && CanThrowGrenade())
                        {
                            newState = State.GrenadeAttack;
                        }
                        else if (distSqr >= rangedAttackMinRangeSqr && distSqr <= rangedAttackRangeSqr
                                && Time.time - lastRangedTime >= rangedAttackCooldown
                                && currentAmmo > 0 && HasLineOfSight())
                        {
                            if (UnityEngine.Random.value < suppressFireChance && !isSuppressing)
                                newState = State.Suppressing;
                            else
                                newState = State.RangedAttack;
                        }
                        else if ((isLowHealth && UnityEngine.Random.value < tacticalRetreatChance) ||
                                (currentAmmo <= 0 && needsReload))
                        {
                            newState = State.TakingCover;
                        }
                    }
                    break;

                case State.MeleeAttack:
                case State.RangedAttack:
                case State.GrenadeAttack:
                case State.Suppressing:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Chasing : State.Patrol;
                    break;

                case State.TakingCover:
                    if (Time.time > takingCoverUntil && !isReloading)
                    {
                        if (currentAmmo <= 0)
                            newState = State.Reloading;
                        else
                            newState = currentTarget != null ? State.Chasing : State.Patrol;
                    }
                    break;

                case State.Reloading:
                    if (!isReloading)
                        newState = currentTarget != null ? State.Chasing : State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private bool CanThrowGrenade()
        {
            if (currentTarget == null) return false;

            Vector3 targetPos = currentTarget.position;
            Vector3 throwOrigin = grenadeThrowPoint.position;

            Vector3 tossVelocity = CalculateGrenadeTrajectory(throwOrigin, targetPos);
            return tossVelocity != Vector3.zero;
        }

        private Vector3 CalculateGrenadeTrajectory(Vector3 start, Vector3 target)
        {
            Vector3 displacement = target - start;
            float gravity = Mathf.Abs(Physics.gravity.y);
            float timeToHit = Mathf.Max(0.1f, displacement.magnitude / 15f);

            Vector3 velocity = displacement / timeToHit - 0.5f * Physics.gravity * timeToHit;

            if (float.IsNaN(velocity.x) || float.IsNaN(velocity.y) || float.IsNaN(velocity.z))
                return Vector3.zero;

            return velocity;
        }

        private bool HasLineOfSight()
        {
            if (currentTarget == null) return false;

            RaycastHit hit;
            Vector3 direction = (currentTarget.position - weaponAttachPoint.position).normalized;

            return !Physics.Raycast(weaponAttachPoint.position, direction, out hit,
                Vector3.Distance(weaponAttachPoint.position, currentTarget.position), groundLayer);
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            if ((isAttacking || isReloading || isTakingCover) && newState == State.Chasing)
                return;

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("RangedAttack");
            StopNamedCoroutine("GrenadeAttack");
            StopNamedCoroutine("SuppressingFire");
            StopNamedCoroutine("TakeCover");
            StopNamedCoroutine("Reload");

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

                case State.RangedAttack:
                    StartNamedCoroutine("RangedAttack", PerformRangedAttack());
                    break;

                case State.Suppressing:
                    StartNamedCoroutine("SuppressingFire", PerformSuppressingFire());
                    break;

                case State.GrenadeAttack:
                    StartNamedCoroutine("GrenadeAttack", PerformGrenadeAttack());
                    break;

                case State.TakingCover:
                    StartNamedCoroutine("TakeCover", TakeCover());
                    break;

                case State.Reloading:
                    StartNamedCoroutine("Reload", PerformReload());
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

                case State.TakingCover:
                    HandleTakingCover();
                    break;
            }
        }

        private void HandleIdle()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            string idleAnim = currentTarget != null ? ANIM_IDLE_ANGRY : ANIM_IDLE;
            PlayAnimation(idleAnim);
        }

        private void HandlePatrol()
        {
            if (Vector3.Distance(transform.position, patrolTarget) < 2f)
            {
                SetRandomPatrolTarget();
            }

            float moveSpeed = GetHealthPercentage() <= 0.45f ? walkSpeed * 0.8f : walkSpeed;
            string walkAnim = GetHealthPercentage() <= 0.45f ? ANIM_WALK_HURT : ANIM_WALK;

            MoveTowards(patrolTarget, moveSpeed);
            LookAt(patrolTarget, turnSpeed);
            PlayAnimation(walkAnim);
            PlayMovementSounds();
        }

        private void HandleAlert()
        {
            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
                PlayAnimation(ANIM_IDLE_ANGRY);
            }
        }

        private void HandleChasing()
        {
            if (currentTarget == null)
                return;

            Vector3 targetPos = currentTarget.position;
            lastKnownTargetPosition = targetPos;

            float moveSpeed = GetMoveSpeed();
            string animName = GetMoveAnimation();

            MoveTowards(targetPos, moveSpeed);
            LookAt(targetPos, turnSpeed);
            PlayAnimation(animName);
            PlayMovementSounds();
        }

        private float GetMoveSpeed()
        {
            if (GetHealthPercentage() <= 0.45f)
                return runSpeed * 0.7f;

            return isSprinting ? sprintSpeed : runSpeed;
        }

        private string GetMoveAnimation()
        {
            if (GetHealthPercentage() <= 0.45f)
                return ANIM_RUN_HURT;

            return isSprinting ? ANIM_SPRINT : ANIM_RUN;
        }

        private void HandleTakingCover()
        {
            if (isTakingCover && Vector3.Distance(transform.position, coverPosition) > 1f)
            {
                MoveTowards(coverPosition, runSpeed);
                LookAt(coverPosition, turnSpeed);
                PlayAnimation(ANIM_RUN);
            }
            else
            {
                if (rb != null)
                    rb.velocity = new Vector3(0, rb.velocity.y, 0);
                PlayAnimation(ANIM_CROUCH_IDLE);
            }
        }

        private void UpdateSprinting()
        {
            if (currentTarget == null)
            {
                isSprinting = false;
                return;
            }

            float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
            bool shouldSprint = distSqr > meleeRangeSqr * 4f && currentState == State.Chasing;
            isSprinting = shouldSprint && GetHealthPercentage() > lowHealthThreshold;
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

        private bool FindCoverPosition()
        {
            if (currentTarget == null)
                return false;

            Vector3 directionFromEnemy = (transform.position - currentTarget.position).normalized;

            for (int attempts = 0; attempts < 8; attempts++)
            {
                float angle = attempts * 45f;
                Vector3 searchDir = Quaternion.Euler(0, angle, 0) * directionFromEnemy;
                Vector3 potentialCover = transform.position + searchDir * coverSearchDistance;

                if (!Physics.Raycast(potentialCover, (currentTarget.position - potentialCover).normalized,
                    Vector3.Distance(potentialCover, currentTarget.position), groundLayer))
                {
                    coverPosition = potentialCover;
                    return true;
                }
            }

            coverPosition = transform.position + directionFromEnemy * coverSearchDistance;
            return true;
        }

        private IEnumerator TakeCover()
        {
            isTakingCover = true;

            if (CanSpeak())
            {
                PlaySentence(coverSentence);
                JustSpoke();
            }

            if (FindCoverPosition())
            {
                float timeToReachCover = Vector3.Distance(transform.position, coverPosition) / runSpeed;
                takingCoverUntil = Time.time + timeToReachCover + 1f;
            }
            else
            {
                takingCoverUntil = Time.time + 3f;
            }

            while (Time.time < takingCoverUntil)
            {
                yield return null;
            }

            isTakingCover = false;
        }

        private IEnumerator PerformReload()
        {
            isReloading = true;
            needsReload = false;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            PlayAnimation(ANIM_RELOAD);
            PlaySentence(reloadSentence);

            yield return new WaitForSeconds(reloadTime);

            currentAmmo = magazineSize;
            isReloading = false;
        }

        private IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;
            lastMeleeTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            PlayAnimation(ANIM_MELEE);
            PlaySentence(meleeAttackSentence);
            audioSource.PlayOneShot(attackSounds.Length > 0 ? attackSounds[UnityEngine.Random.Range(0, attackSounds.Length)] : null);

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

        private IEnumerator PerformRangedAttack()
        {
            isAttacking = true;
            lastRangedTime = Time.time;
            burstShotCount = 0f;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            isStanding = UnityEngine.Random.value > 0.5f;
            string attackAnim = isStanding ? ANIM_RANGED_STANDING : ANIM_RANGED_CROUCHING;
            PlayAnimation(attackAnim);
            PlaySentence(rangedAttackSentence);
            audioSource.PlayOneShot(fireSounds.Length > 0 ? fireSounds[UnityEngine.Random.Range(0, fireSounds.Length)] : null);

            Debug.Log(HasLineOfSight() ? "Has line of sight!" : "No line of sight!");
            while (currentTarget != null && burstShotCount < maxBurstShots &&
                   currentAmmo > 0 && HasLineOfSight())
            {
                LookAt(currentTarget.position, turnSpeed * 2f);
                FireShockBeam();
                Debug.Log("Fired shock beam!");
                burstShotCount++;
                yield return new WaitForSeconds(rangedAttackCooldown);
            }

            isAttacking = false;
            lastAttackEndTime = Time.time;
        }

        private IEnumerator PerformSuppressingFire()
        {
            isAttacking = true;
            isSuppressing = true;
            lastRangedTime = Time.time;
            burstShotCount = 0f;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            PlayAnimation(ANIM_SIGNAL2);
            yield return new WaitForSeconds(0.5f);

            isStanding = UnityEngine.Random.value > 0.5f;
            string attackAnim = isStanding ? ANIM_RANGED_STANDING : ANIM_RANGED_CROUCHING;
            PlayAnimation(attackAnim);

            while (currentTarget != null && burstShotCount < maxBurstShots * 1.5f && currentAmmo > 0)
            {
                if (HasLineOfSight())
                {
                    LookAt(currentTarget.position, turnSpeed * 2f);
                    FireShockBeam();
                }
                burstShotCount++;
                yield return new WaitForSeconds(rangedAttackCooldown);
            }

            isSuppressing = false;
            isAttacking = false;
        }

        private IEnumerator PerformGrenadeAttack()
        {
            isAttacking = true;
            lastGrenadeTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (CanSpeak())
            {
                PlaySentence(grenadeThrowSentence);
                JustSpoke();
            }

            PlayAnimation(ANIM_GRENADE);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            yield return new WaitForSeconds(grenadeThrowTime);

            ThrowSporeGrenade();

            yield return new WaitForSeconds(0.5f);

            isAttacking = false;
        }

        private void FireShockBeam()
        {
            if (currentTarget == null || currentAmmo <= 0)
                return;

            currentAmmo--;
            if (currentAmmo <= 0)
                needsReload = true;

            if (muzzleFlash != null)
                muzzleFlash.Play();

            if (muzzleFlashLight != null)
            {
                StartNamedCoroutine("MuzzleFlashLight", MuzzleFlashLightSequence());
            }

            Vector3 shootOrigin = weaponAttachPoint.position;
            Vector3 targetPos = currentTarget.position;
            Vector3 direction = (targetPos - shootOrigin).normalized;

            direction.x += UnityEngine.Random.Range(-0.02f, 0.02f);
            direction.y += UnityEngine.Random.Range(-0.01f, 0.01f);
            direction.z += UnityEngine.Random.Range(-0.02f, 0.02f);
            direction.Normalize();

            if (shockBeamPrefab != null)
            {
                GameObject beam = Instantiate(shockBeamPrefab, shootOrigin,
                    Quaternion.LookRotation(direction));

                var beamScript = beam.AddComponent<ShockBeam>();
                beamScript.damage = rangedAttackDamage;
                beamScript.owner = this;

                var beamRb = beam.GetComponent<Rigidbody>();
                if (beamRb != null)
                {
                    beamRb.velocity = direction * 2000f;
                }

                Destroy(beam, 3f);
            }
            else
            {
                RaycastHit hit;
                if (Physics.Raycast(shootOrigin, direction, out hit, rangedAttackRange))
                {
                    if (hit.transform.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(rangedAttackDamage, GTHealth.DamageType.Shock, "Shock Trooper");
                    }
                    else if (hit.transform.TryGetComponent(out GNPC npc))
                    {
                        npc.TakeDamage(rangedAttackDamage, "Shock Trooper");
                    }
                }
            }
        }

        private IEnumerator MuzzleFlashLightSequence()
        {
            if (muzzleFlashLight != null)
            {
                muzzleFlashLight.enabled = true;
                yield return new WaitForSeconds(0.1f);
                muzzleFlashLight.enabled = false;
            }
        }

        private void ThrowSporeGrenade()
        {
            if (sporeGrenadePrefab == null || currentTarget == null)
                return;

            Vector3 throwStart = grenadeThrowPoint.position;
            Vector3 targetPos = lastKnownTargetPosition;

            Vector3 velocity = CalculateGrenadeTrajectory(throwStart, targetPos);
            if (velocity == Vector3.zero)
                return;

            velocity += Vector3.up * UnityEngine.Random.Range(2f, 4f);

            GameObject grenade = Instantiate(sporeGrenadePrefab, throwStart,
                Quaternion.LookRotation(velocity.normalized));
            var grenadeRb = grenade.GetComponent<Rigidbody>();
            if (grenadeRb != null)
            {
                grenadeRb.velocity = velocity;
            }

            var sporeGrenade = grenade.AddComponent<SporeGrenade>();
            sporeGrenade.damage = grenadeDamage;
            sporeGrenade.owner = this;

            Destroy(grenade, 8f);
        }

        private void DealMeleeDamage()
        {
            if (currentTarget == null)
                return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(meleeDamage, GTHealth.DamageType.Slash, "Shock Trooper");

                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                knockback.y = 0.5f;
                GTHealth.Instance.DoLaunch(knockback * 12f);
            }
            else if (currentTarget.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(meleeDamage, "Shock Trooper");
            }

            BloodSystem.SplashBlood(currentTarget.position);
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null)
                return false;

            Vector3 directionToTarget = (target.position - transform.position).normalized;
            float distance = Vector3.Distance(transform.position, target.position);

            return !Physics.Raycast(transform.position + Vector3.up * 0.5f, directionToTarget, distance, groundLayer);
        }

        public string currentAnimation = "";

        private void PlayAnimation(string animationName)
        {
            if (currentAnimation == animationName)
                return;
            if (animator != null && !string.IsNullOrEmpty(animationName))
            {
                animator.CrossFade(animationName, 0.2f);
                currentAnimation = animationName;
            }
        }

        private void PlaySentence(string sentenceName)
        {
            if (string.IsNullOrEmpty(sentenceName) || audioSource == null)
                return;

            if (SentencesSystem.Instance != null)
            {
                SentencesSystem.Instance.PlaySentence(sentenceName, (sentence, pitch, volume, clip) =>
                {
                    audioSource.pitch = (voicePitch / 100f) * (pitch / 100f);
                    audioSource.volume = volume;
                    audioSource.clip = clip;
                    audioSource.Play();
                });
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.pitch = voicePitch / 100f;
                audioSource.PlayOneShot(clip);
            }
        }

        private void PlayMovementSounds()
        {
            if (Time.time - lastSoundTime > 0.6f && rb != null && rb.velocity.magnitude > 1f)
            {
                if (UnityEngine.Random.value < 0.4f)
                {
                    PlaySound(footstepSounds);
                    lastSoundTime = Time.time;
                }
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 8f && UnityEngine.Random.value < 0.15f)
            {
                if (CanSpeak())
                {
                    if (currentTarget != null)
                    {
                        PlaySentence(combatIdleSentence);
                    }
                    else
                    {
                        if (!squadQuestionAsked && UnityEngine.Random.value < 0.5f)
                        {
                            if (UnityEngine.Random.value < 0.5f)
                            {
                                PlaySentence(checkSentence);
                                squadQuestionAsked = true;
                            }
                            else
                            {
                                PlaySentence(questionSentence);
                                squadQuestionAsked = true;
                            }
                        }
                        else if (squadQuestionAsked)
                        {
                            if (UnityEngine.Random.value < 0.5f)
                            {
                                PlaySentence(answerSentence);
                            }
                            else
                            {
                                PlaySentence(clearSentence);
                            }
                            squadQuestionAsked = false;
                        }
                        else
                        {
                            PlaySentence(idleSentence);
                        }
                    }
                    JustSpoke();
                }
                lastSoundTime = Time.time;
            }
        }

        private void SpawnShockRoach()
        {
            if (hasSpawnedRoach)
                return;

            hasSpawnedRoach = true;

            SetWeaponBodyGroup(false);

            GameObject roach = Plugin.Instance.SpawnShockRoach(FindBone("roach_drop").position, FindBone("roach_drop").rotation).gameObject;
            var roachAI = roach.GetComponent<ShockRoach>();
            if (roachAI != null)
            {
                roachAI.ScheduleTaskPublic(() =>
                {
                    if (roachAI != null && !roachAI.IsDead)
                        roachAI.TakeDamage(roachAI.maxHealth);
                }, 15f);
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void TakeDamage(float damage)
        {
            audioSource.PlayOneShot(painSounds.Length > 0 ? painSounds[UnityEngine.Random.Range(0, painSounds.Length)] : null);

            if (UnityEngine.Random.value < 0.3f && currentState != State.MeleeAttack &&
                currentState != State.RangedAttack && currentState != State.GrenadeAttack &&
                currentState != State.Suppressing)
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
            PlaySentence(deathSentence);

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("RangedAttack");
            StopNamedCoroutine("GrenadeAttack");
            StopNamedCoroutine("SuppressingFire");
            StopNamedCoroutine("TakeCover");
            StopNamedCoroutine("Reload");

            audioSource.PlayOneShot(deathSounds.Length > 0 ? deathSounds[UnityEngine.Random.Range(0, deathSounds.Length)] : null);

            SpawnShockRoach();

            Destroy(gameObject, 5f);
        }

        public class ShockBeam : MonoBehaviour
        {
            public float damage = 20f;
            public ShockTrooper owner;
            public float speed = 2000f;
            public float lifetime = 3f;
            private float spawnTime;
            public bool didExplode = false;
            public Vector3 direction;

            private void Start()
            {
                spawnTime = Time.time;
            }

            private void Update()
            {
                if (Time.time - spawnTime > lifetime)
                {
                    onBoom();
                }
            }

            public void FixedUpdate()
            {
                // if near a target
                if (didExplode)
                    return;
                if (owner == null || owner.isDead)
                    return;

                if (owner.currentTarget != null)
                {
                    float distSqr = (transform.position - owner.currentTarget.position).sqrMagnitude;
                    if (distSqr <= 2f * 2f)
                    {
                        onBoom();
                    }
                }
            }

            private void OnTriggerEnter(Collider other) => onBoom();

            private void OnCollisionEnter(Collision collision) => onBoom();

            private void onBoom()
            {
                if (didExplode)
                    return;
                didExplode = true;

                // damage enemies near the impact point
                Collider[] hitColliders = Physics.OverlapSphere(transform.position, 2f);
                for (int i = 0; i < hitColliders.Length; i++)
                {
                    var hitCollider = hitColliders[i];
                    if (hitCollider.transform.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(damage, GTHealth.DamageType.Shock, "Shock Trooper");
                        // add force to player to reset velocity (so it wont fling them)
                        GTHealth.Instance.DoLaunch(Vector3.zero);
                    }
                    else if (hitCollider.TryGetComponent(out GNPC npc) && npc != owner)
                    {
                        npc.TakeDamage(damage, "Shock Trooper");
                    }
                }

                // Only instantiate effect and destroy once
                Instantiate(ShockTrooper.shockBeamPrefabBoom, transform.position, Quaternion.identity);
                Destroy(gameObject);
            }
        }

        public class SporeGrenade : MonoBehaviour
        {
            public float damage = 60f;
            public ShockTrooper owner;
            public float explosionRadius = 4f;
            public float fuseTime = 3.5f;
            private float spawnTime;
            private bool hasExploded = false;

            private void Start()
            {
                spawnTime = Time.time;
            }

            private void Update()
            {
                if (!hasExploded && Time.time - spawnTime > fuseTime)
                {
                    Explode();
                }
            }

            private void OnCollisionEnter(Collision collision)
            {
                if (!hasExploded)
                {
                    Explode();
                }
            }

            private void Explode()
            {
                hasExploded = true;

                Collider[] hitColliders = Physics.OverlapSphere(transform.position, explosionRadius);
                foreach (var hitCollider in hitColliders)
                {
                    if (hitCollider.transform.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(damage, GTHealth.DamageType.Poison, "Shock Trooper");
                    }
                    else if (hitCollider.TryGetComponent(out GNPC npc) && npc != owner)
                    {
                        npc.TakeDamage(damage, "Shock Trooper");
                    }
                }

                if (ShockTrooper.sporeGrenadePrefabBoom != null)
                {
                    Destroy(Instantiate(ShockTrooper.sporeGrenadePrefabBoom, transform.position, Quaternion.identity), 4f);
                }

                Destroy(gameObject);
            }
        }

        public bool IsReloading => isReloading;
        public bool IsTakingCover => isTakingCover;
        public bool IsSuppressing => isSuppressing;
        public int CurrentAmmo => currentAmmo;
        public bool NeedsReload => needsReload;
        public bool HasSpawnedRoach => hasSpawnedRoach;
    }
}
