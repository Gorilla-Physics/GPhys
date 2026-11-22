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

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public enum ZombieType
    {
        Default,
        HEV,
        // ill add more types later
    }

    public class Zombie : GNPC
    {
        public override string NpcClass => "Xen-Headcrab";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Chasing,
            Attacking,
            Dead
        }

        private State currentState = State.Idle;
        private State previousState;

        public float walkSpeed = 1.2f;
        public float runSpeed = 1.8f;
        public float turnSpeed = 120f;
        public float detectRange = 12f;
        public float loseTargetRange = 18f;

        public float meleeRange = 2f;
        public float meleeDamage = 30f;
        public float attackCooldown = 2f;
        public float patrolChangeInterval = 5f;
        public float bulletDamageMultiplier = 0.3f;

        public AudioClip[] attackSounds;
        public AudioClip[] attackHitSounds;
        public AudioClip[] attackMissSounds;
        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] painSounds;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;

        private float lastAttackTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float lastPatrolChangeTime = 0f;
        private float nextFlinchTime = 0f;

        private bool isAttacking = false;
        private const float flinchDelay = 2f;

        private const string ANIM_IDLE = "classic_Headcrab_reference_skeleton_Idle01";
        private const string ANIM_WALK = "classic_Headcrab_reference_skeleton_a_ZombieWalkN_01";
        private const string ANIM_RUN = "classic_Headcrab_reference_skeleton_a_ZombieWalkN_04";
        private const string ANIM_ATTACK_LEFT = "classic_Headcrab_reference_skeleton_attackA";
        private const string ANIM_ATTACK_RIGHT = "classic_Headcrab_reference_skeleton_attackB";
        private const string ANIM_ATTACK_BOTH = "classic_Headcrab_reference_skeleton_attackF";
        private const string ANIM_FLINCH = "classic_Headcrab_reference_skeleton_physflinch1";
        private const string ANIM_DEATH = "classic_Headcrab_reference_skeleton_playdead01_pose";

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float meleeRangeSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 3.0f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;

        public ZombieType zombieType = ZombieType.Default;
        public bool wasHeadshotted = false;

        protected override void Start()
        {
            maxHealth = 50f;
            isDangerous = true;
            base.Start();

            detectRangeSqr = detectRange * detectRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            meleeRangeSqr = meleeRange * meleeRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();
            rb.freezeRotation = true;

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            SetRandomPatrolTarget();
            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (rb != null)
            {
                rb.mass = 80f;
                rb.drag = 2f;
                rb.angularDrag = 5f;
            }

            switch (zombieType)
            {
                case ZombieType.Default:
                    // default
                    this.RagdollCounterpart = Plugin.Instance.ZombieCounterpart;
                    break;

                case ZombieType.HEV:
                    maxHealth = 999f;
                    currentHealth = maxHealth;
                    meleeDamage = 30f;
                    bulletDamageMultiplier = 0.2f;
                    this.RagdollCounterpart = Plugin.Instance.HEVZombieCounterpart;
                    break;
            }

            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = null;

                switch (zombieType)
                {
                    case ZombieType.Default:
                        baseRB = FindBone("ValveBiped.Bip01_Pelvis", obj.transform)?.GetComponent<Rigidbody>();
                        FindBone("classic_Headcrab_reference").gameObject.SetActive(false); // Disable original model
                        FindBone("classic_Zombie_reference").gameObject.SetActive(false); // Disable original model

                        if (wasHeadshotted)
                        {
                            // 50% dead headcrab, %50 live headcrab
                            float roll = UnityEngine.Random.value;

                            Vector3 spawnPos;
                            Quaternion spawnRot;

                            var headBone = FindBone("ValveBiped.HC_Body_Bone", obj.transform);
                            spawnPos = headBone.position;
                            spawnRot = headBone.rotation;

                            if (roll < 0.5f)
                            {
                                var headcrab = GameObject.Instantiate(Plugin.Instance.SlowHeadcrabCounterpart, spawnPos, spawnRot);
                            }
                            else
                            {
                                Plugin.Instance.SpawnHeadcrab(
                                    headBone.position,
                                    headBone.rotation,
                                    HeadcrabType.Normal
                                );
                            }

                            FindBone("classic_Headcrab_reference", obj.transform).gameObject.SetActive(false); // Disable headcrab
                        }

                        break;

                    case ZombieType.HEV:
                        baseRB = FindBone("ValveBiped.Bip01_Pelvis_Root", obj.transform)?.GetComponent<Rigidbody>();
                        FindBone("zombie_hev_mp_ref").gameObject.SetActive(false); // Disable original model
                        FindBone("hev_longjump").gameObject.SetActive(false);
                        FindBone("zombiesci_bg").gameObject.SetActive(false);
                        break;
                        /*case HeadcrabType.Fast:
                            baseRB = FindBone("HCfast.body", obj.transform)?.GetComponent<Rigidbody>();
                            FindBone("headcrab_reference").gameObject.SetActive(false); // Disable original model
                            break;

                        case HeadcrabType.Poison:
                            baseRB = FindBone("HCblack.body", obj.transform)?.GetComponent<Rigidbody>();
                            FindBone("headcrabblack_reference").gameObject.SetActive(false); // Disable original model
                            break;

                        case HeadcrabType.Baby:
                            baseRB = FindBone("bebcrab_root", obj.transform)?.GetComponent<Rigidbody>();
                            FindBone("bebcrab_baby_headcrab").gameObject.SetActive(false); // Disable original model
                            break;

                        case HeadcrabType.Normal:
                            baseRB = FindBone("HeadcrabClassic.HipControl", obj.transform)?.GetComponent<Rigidbody>();
                            FindBone("headcrabclassic_reference").gameObject.SetActive(false); // Disable original model
                            break;*/
                }
            };

            StartNamedCoroutine("IdleSounds", IdleSoundRoutine());
        }

        private static List<Transform> boneSearchList = new List<Transform>(32);

        public Transform FindBone(string name, Transform targ = null)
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
            if (isDead) return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            PlayRandomSounds();
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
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

                if (npc is ClassicScientist sci && !sci.IsDead)
                {
                    sharedPotentialTargets.Add(sci.transform);
                }
                else if (npc is ClassicBarneyCalhoun barney && !barney.IsDead)
                {
                    sharedPotentialTargets.Add(barney.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime)
                return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr > detectRangeSqr)
                    continue;

                if (distSqr < closestDistance)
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
                    if (currentState == State.Chasing || currentState == State.Alert)
                    {
                        ChangeState(State.Patrol);
                    }
                }
            }
        }

        private void UpdateState()
        {
            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > patrolChangeInterval && UnityEngine.Random.value < 0.3f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > patrolChangeInterval && UnityEngine.Random.value < 0.2f)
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
                        if (distSqr <= meleeRangeSqr && Time.time - lastAttackTime >= attackCooldown)
                        {
                            newState = State.Attacking;
                        }
                    }
                    break;

                case State.Attacking:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Chasing : State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("Attack");

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Attacking:
                    StartNamedCoroutine("Attack", PerformAttack());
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
                    HandleChase();
                    break;
            }
        }

        private void HandleIdle()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
            PlayAnim(ANIM_IDLE);
        }

        private void HandlePatrol()
        {
            if (Vector3.Distance(transform.position, patrolTarget) < 2f ||
                Time.time - lastPatrolChangeTime > patrolChangeInterval)
            {
                SetRandomPatrolTarget();
                lastPatrolChangeTime = Time.time;
            }

            MoveTowards(patrolTarget, walkSpeed);
            LookAt(patrolTarget, turnSpeed);
            PlayAnim(ANIM_WALK);
        }

        private void HandleAlert()
        {
            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
                PlayAnim(ANIM_IDLE);
            }
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
        }

        private void HandleChase()
        {
            if (currentTarget == null)
                return;

            Vector3 targetPos = currentTarget.position;
            lastKnownTargetPosition = targetPos;

            MoveTowards(targetPos, runSpeed);
            LookAt(targetPos, turnSpeed);
            PlayAnim(ANIM_RUN);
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

        private IEnumerator PerformAttack()
        {
            isAttacking = true;
            lastAttackTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            string attackAnim;
            int attackType = UnityEngine.Random.Range(0, 3);
            switch (attackType)
            {
                case 0:
                    attackAnim = ANIM_ATTACK_LEFT;
                    break;

                case 1:
                    attackAnim = ANIM_ATTACK_RIGHT;
                    break;

                default:
                    attackAnim = ANIM_ATTACK_BOTH;
                    break;
            }

            PlayAnim(attackAnim);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            yield return new WaitForSeconds(0.4f);

            if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr <= meleeRangeSqr)
                {
                    DealDamageToTarget(attackType);
                    PlaySound(attackHitSounds);
                }
                else
                {
                    PlaySound(attackMissSounds);
                }
            }

            if (UnityEngine.Random.value < 0.5f)
                PlaySound(attackSounds);

            yield return new WaitForSeconds(0.8f);

            isAttacking = false;
        }

        private void DealDamageToTarget(int attackType)
        {
            if (currentTarget == null)
                return;

            float damage = meleeDamage;
            if (attackType == 2)
                damage *= 1.5f;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, "Zombie");
            }
            else if (currentTarget.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(damage, "Zombie");
            }
        }

        private IEnumerator IdleSoundRoutine()
        {
            while (!isDead)
            {
                float minWait = 8f;
                float maxWait = 15f;

                switch (zombieType)
                {
                    case ZombieType.HEV:
                        minWait = 4f;
                        maxWait = 8f;
                        break;
                }

                yield return new WaitForSeconds(UnityEngine.Random.Range(minWait, maxWait));

                if (currentState == State.Idle && !isAttacking)
                {
                    PlaySound(idleSounds);
                }
            }
        }

        public string currentAnim = "";

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                if (currentAnim == animName)
                    return;
                currentAnim = animName;
                animator.CrossFade(animName, 0.2f);
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                audioSource.PlayOneShot(clip);

                if (zombieType == ZombieType.HEV)
                {
                    Debug.Log(clip.name);
                    VRGUI.Instance.ShowCaptionsText(clip.name, Color.orangeRed, clip.length);
                }
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 6f && UnityEngine.Random.value < 0.1f)
            {
                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    PlaySound(idleSounds);
                    lastSoundTime = Time.time;
                }
            }
        }

        public override void TakeDamage(float damage)
        {
            damage *= bulletDamageMultiplier;

            if (rb != null)
            {
                Vector3 knockback = UnityEngine.Random.insideUnitSphere * (damage * 2f);
                knockback.y = Mathf.Abs(knockback.y);
                rb.AddForce(knockback, ForceMode.Impulse);
            }

            if (Time.time >= nextFlinchTime && !isAttacking)
            {
                PlayAnim(ANIM_FLINCH);
                nextFlinchTime = Time.time + flinchDelay;
            }

            PlaySound(painSounds);

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim(ANIM_DEATH);
            PlaySound(painSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            StopNamedCoroutine("IdleSounds");

            Destroy(gameObject, 5f);
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}
