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
using GPhys.Types.Maps;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class AlienGrunt : GNPC
    {
        // alien grunt
        // bored noises
        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("agrunt_idle_1"),
            GSounds.Get("agrunt_idle_2"),
            GSounds.Get("agrunt_idle_3"),
            GSounds.Get("agrunt_idle_4"),
            GSounds.Get("agrunt_idle_5"),
            GSounds.Get("agrunt_idle_6"),
            GSounds.Get("agrunt_idle_7"),
            GSounds.Get("agrunt_idle_8"),
            GSounds.Get("agrunt_idle_9"),
        };
        // less bored noises
        private static AudioClip[] _AlertSoundsClips;
        internal static AudioClip[] AlertSounds => _AlertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("agrunt_idle_angry_1"),
            GSounds.Get("agrunt_idle_angry_2"),
            GSounds.Get("agrunt_idle_angry_3"),
            GSounds.Get("agrunt_idle_angry_4"),
        };
        // punchy noises
        private static AudioClip[] _AttackSoundsClips;
        internal static AudioClip[] AttackSounds => _AttackSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("agrunt_melee_attack_high_1"),
            GSounds.Get("agrunt_melee_attack_high_2"),
            GSounds.Get("agrunt_melee_attack_high_3"),
            GSounds.Get("agrunt_melee_attack_low_1"),
            GSounds.Get("agrunt_melee_attack_low_2"),
            GSounds.Get("agrunt_melee_attack_low_3"),
            GSounds.Get("agrunt_melee_attack_low_4"),
        };
        // ow noises
        private static AudioClip[] _PainSoundsClips;
        internal static AudioClip[] PainSounds => _PainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("agrunt_pain_1"),
            GSounds.Get("agrunt_pain_2"),
            GSounds.Get("agrunt_pain_3"),
            GSounds.Get("agrunt_pain_4"),
        };
        // dead noises
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("agrunt_die_1"),
            GSounds.Get("agrunt_die_2"),
            GSounds.Get("agrunt_die_3"),
        };
        // bees!!!
        private static AudioClip[] _HornetFireSoundsClips;
        internal static AudioClip[] HornetFireSounds => _HornetFireSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hh_single"),
        };
        // stompy noises
        private static AudioClip[] _FootstepSoundsClips;
        internal static AudioClip[] FootstepSounds => _FootstepSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("agrunt_step_1"),
            GSounds.Get("agrunt_step_2"),
            GSounds.Get("agrunt_step_3"),
            GSounds.Get("agrunt_step_4"),
            GSounds.Get("agrunt_step_5"),
            GSounds.Get("agrunt_step_6_new"),
            GSounds.Get("agrunt_step_7_new"),
            GSounds.Get("agrunt_step_8_new"),
            GSounds.Get("agrunt_step_9_new"),
            GSounds.Get("agrunt_step_10_new"),
        };
        // charging noises
        private static AudioClip[] _AttackHitSoundsClips;
        internal static AudioClip[] AttackHitSounds => _AttackHitSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("agrunt_charge_smack_1"),
            GSounds.Get("agrunt_charge_smack_2"),
            GSounds.Get("agrunt_charge_smack_3"),
        };
        private static AudioClip[] _AttackMissSoundsClips;
        internal static AudioClip[] AttackMissSounds => _AttackMissSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("agrunt_charge_crash_1"),
        };

        public override string NpcClass => "Xen-AlienForces";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Chasing,
            RangedAttack,
            MeleeAttack,
            ThreatDisplay,
            VictoryDance,
            TakeCover,
            Suppress,
            Dead,
        }

        private State currentState = State.Idle;

        public float detectRange = 20f;
        public float loseTargetRange = 30f;
        public float seeTime = 8f;

        public float walkSpeed = 3f;
        public float runSpeed = 6f;
        public float turnSpeed = 100f;

        public float meleeAttackRange = 3f;
        public float meleeAttackDamage = 20f;
        public float hornetAttackRange = 25f;
        public float hornetAttackDamage = 5f;
        public float attackCooldown = 2f;
        public float hornetCooldown = 1.5f;

        public float armorReduction = 0.5f;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public Transform hornetLaunchPoint;
        public GameObject hornetProjectilePrefab;
        public ParticleSystem muzzleFlash;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] attackHitSounds;
        public AudioClip[] attackMissSounds;
        public AudioClip[] hornetFireSounds;
        public AudioClip[] footstepSounds;

        private Transform currentTarget;
        private Vector3 patrolDestination;
        private Vector3 lastKnownTargetPosition;
        private float lastAttackTime = -100f;
        private float lastHornetTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float lastSpeakTime = -100f;
        private float lastWordTime = -100f;
        private float nextSeeTime = 0f;
        private int lastWordIndex = -1;

        private bool canAttack = true;
        private bool canHornetAttack = true;
        private bool isAttacking = false;
        private bool isSpeaking = false;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.8f;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float meleeAttackRangeSqr;
        private float hornetAttackRangeSqr;

        protected override void Start()
        {
            maxHealth = 90f;
            isDangerous = true;
            base.Start();

            if (MapManager.Instance.isInAMap)
            {
                XenStealth.Instance.OnAlertAllNPCs += () =>
                {
                    Alert(GTPlayer.Instance.transform);
                };
            }

            Initialize();
        }

        private void Initialize()
        {
            detectRangeSqr = detectRange * detectRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            meleeAttackRangeSqr = meleeAttackRange * meleeAttackRange;
            hornetAttackRangeSqr = hornetAttackRange * hornetAttackRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();

            rb.mass = 120f;
            rb.drag = 2f;
            rb.angularDrag = 10f;
            rb.freezeRotation = true;

            if (hornetLaunchPoint == null)
                hornetLaunchPoint = FindBoneTransform("attachment") ?? transform;

            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.maxDistance = 40f;
            audioSource.volume = 1f;

            SetRandomPatrolDestination();
            nextSeeTime = Time.time + seeTime;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            lastSpeakTime = Time.time + UnityEngine.Random.Range(5f, 15f);

            StartNamedCoroutine("SpeechRoutine", SpeechRoutine());
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
        }

        protected override void Update()
        {
            if (isDead)
                return;
            base.Update();
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval)
                return;

            if (MapManager.Instance.isInAMap)
            {
                if (MapManager.Instance.CurrentMap != null &&
                   MapManager.Instance.CurrentMap.RoomSceneName == "xen_mines")
                {
                    if (!XenStealth.Instance.hasAlerted)
                    {
                        sharedPotentialTargets.Clear();
                        lastGlobalTargetScanTime = Time.time;
                        return;
                    }
                }
            }

            sharedPotentialTargets.Clear();

            if (GTPlayer.Instance != null && GlobalGorillaTransform != null)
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

                if(npc.isNPCTypeThis("test"))
                {
                    sharedPotentialTargets.Add(npc.transform);
                    continue;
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
                if (target == null || Gargantua.IsGargantua(target.GetComponent<GNPC>()))
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr < detectRangeSqr && distSqr < closestDistance)
                {
                    closestDistance = distSqr;
                    bestTarget = target;
                }
            }

            if (bestTarget != null && currentTarget != bestTarget)
            {
                currentTarget = bestTarget;
                lastKnownTargetPosition = bestTarget.position;
                nextSeeTime = Time.time + seeTime;

                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    ChangeState(State.Alert);
                }
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr || Time.time > nextSeeTime)
                {
                    if (UnityEngine.Random.value < 0.3f && currentTarget.GetComponent<GNPC>()?.IsDead == true)
                    {
                        ChangeState(State.VictoryDance);
                    }
                    else
                    {
                        currentTarget = null;
                        ChangeState(State.Patrol);
                    }
                }
                else
                {
                    lastKnownTargetPosition = currentTarget.position;
                }
            }
        }

        public void Alert(Transform target)
        {
            if (target == null || Gargantua.IsGargantua(target.GetComponentInParent<GNPC>()))
                return;
            currentTarget = target;
            lastKnownTargetPosition = target.position;
            nextSeeTime = Time.time + seeTime;
            if (currentState == State.Idle || currentState == State.Patrol)
            {
                ChangeState(State.Alert);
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
                    else if (timeSinceStateChange > 5f && UnityEngine.Random.value < 0.4f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (Vector3.Distance(transform.position, patrolDestination) < 3f)
                        SetRandomPatrolDestination();
                    else if (timeSinceStateChange > 10f && UnityEngine.Random.value < 0.3f)
                        newState = State.Idle;
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else if (timeSinceStateChange > 2f)
                        newState = State.Chasing;
                    break;

                case State.Chasing:
                    if (currentTarget == null)
                    {
                        newState = State.Patrol;
                    }
                    else if (canAttack && Time.time - lastAttackTime >= attackCooldown)
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;

                        if (distSqr <= meleeAttackRangeSqr)
                        {
                            newState = State.MeleeAttack;
                        }
                        else if (distSqr <= hornetAttackRangeSqr && canHornetAttack &&
                                Time.time - lastHornetTime >= hornetCooldown)
                        {
                            newState = State.RangedAttack;
                        }
                    }
                    break;

                case State.MeleeAttack:
                case State.RangedAttack:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Chasing : State.Patrol;
                    break;

                case State.ThreatDisplay:
                    if (timeSinceStateChange > 3f)
                        newState = currentTarget != null ? State.Chasing : State.Patrol;
                    break;

                case State.VictoryDance:
                    if (timeSinceStateChange > 8f)
                        newState = State.Patrol;
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private void ChangeState(State newState)
        {
            StopTalking();
            currentState = newState;
            lastStateChangeTime = Time.time;

            switch (newState)
            {
                case State.Idle:
                    PlayAnimation("agrunt_idle");
                    break;

                case State.Alert:
                    PlaySound(alertSounds);
                    PlayAnimation("agrunt_idle");
                    break;

                case State.MeleeAttack:
                    StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
                    break;

                case State.RangedAttack:
                    StartNamedCoroutine("RangedAttack", PerformHornetAttack());
                    break;

                case State.ThreatDisplay:
                    StartNamedCoroutine("ThreatDisplay", PerformThreatDisplay());
                    break;

                case State.VictoryDance:
                    StartNamedCoroutine("VictoryDance", PerformVictoryDance());
                    break;

                case State.Patrol:
                    PlayAnimation("agrunt_walk");
                    if (Vector3.Distance(transform.position, patrolDestination) < 3f)
                        SetRandomPatrolDestination();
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
            }
        }

        private void HandleIdle()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
        }

        private void HandlePatrol()
        {
            Vector3 direction = (patrolDestination - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 movement = direction * walkSpeed;
                movement.y = rb.velocity.y;
                rb.velocity = movement;
            }

            if (direction != Vector3.zero)
            {
                LookAt(patrolDestination, turnSpeed * 0.5f);
            }
        }

        private void HandleAlert()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
            }
        }

        private void HandleChasing()
        {
            if (currentTarget == null)
                return;

            PlayAnimation("agrunt_run");

            Vector3 direction = (currentTarget.position - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 movement = direction * runSpeed;
                movement.y = rb.velocity.y;
                rb.velocity = movement;
            }

            LookAt(currentTarget.position, turnSpeed);
        }

        protected internal override float PossessedAttackInterval => .1f;
        protected internal override bool PossessedMovementLocked => isAttacking;

        protected internal override void OnPossessed()
        {
            currentTarget = null;
            StopTalking();
        }

        protected internal override void OnPossessionEnded()
        {
            currentTarget = null;
            ChangeState(State.Idle);
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || isAttacking || !canAttack || !canHornetAttack || Time.time < lastHornetTime + hornetCooldown) return false;
            currentTarget = null;
            StartCoroutine(PerformHornetAttack());
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (isAttacking || !canAttack) return true;
            currentTarget = PossessionAimVictim(aim, meleeAttackRange);
            StartCoroutine(PerformMeleeAttack());
            return true;
        }

        private IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;
            canAttack = false;
            lastAttackTime = Time.time;

            PlayAnimation("agrunt_melee");
            PlaySound(attackSounds);

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            yield return new WaitForSeconds(0.6f);

            if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr <= meleeAttackRangeSqr)
                {
                    DealDamageToTarget(currentTarget, meleeAttackDamage, true);
                    PlaySound(attackHitSounds);
                }
                else
                {
                    PlaySound(attackMissSounds);
                }
            }

            yield return new WaitForSeconds(1.4f);
            canAttack = true;
            isAttacking = false;
        }

        private IEnumerator PerformHornetAttack()
        {
            isAttacking = true;
            canAttack = false;
            canHornetAttack = false;
            lastAttackTime = Time.time;
            lastHornetTime = Time.time;

            PlayAnimation("agrunt_shoot");

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            yield return new WaitForSeconds(0.3f);

            int hornetCount = UnityEngine.Random.Range(4, 6);
            for (int i = 0; i < hornetCount; i++)
            {
                FireHornet();
                yield return new WaitForSeconds(0.1f);
            }

            yield return new WaitForSeconds(0.1f);
            canAttack = true;
            canHornetAttack = true;
            isAttacking = false;
        }

        private void FireHornet()
        {
            if (currentTarget == null && !isBeingMindControlled)
                return;

            Vector3 launchPos = hornetLaunchPoint.position;
            Vector3 targetPos = isBeingMindControlled ? PossessionAimPoint(PossessionAimDirection, hornetAttackRange) : currentTarget.position + Vector3.up * 1f;
            Vector3 direction = (targetPos - launchPos).normalized;
            Quaternion rotation = Quaternion.LookRotation(direction);

            GNPC hornet = Plugin.Instance.SpawnHornet(launchPos, rotation);

            var hornetRb = hornet.GetComponent<Rigidbody>();
            if (hornetRb != null)
            {
                hornetRb.velocity = direction * 3f;
            }

            if (muzzleFlash != null)
            {
                GPhys.PhysNetwork.NpcParticleRelay.Play(this, muzzleFlash);
            }

            PlaySound(hornetFireSounds);
        }

        private IEnumerator PerformThreatDisplay()
        {
            PlayAnimation("agrunt_threat");
            PlaySound(alertSounds);

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed);

            yield return new WaitForSeconds(3f);
        }

        private IEnumerator PerformVictoryDance()
        {
            PlayAnimation("agrunt_victory");
            PlaySound(idleSounds);

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            yield return new WaitForSeconds(2f);
            PlayAnimation("agrunt_threat");
            yield return new WaitForSeconds(2f);
            PlayAnimation("agrunt_victory");
            yield return new WaitForSeconds(2f);
            PlayAnimation("agrunt_threat");
            yield return new WaitForSeconds(2f);
        }

        private IEnumerator SpeechRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(5f, 15f));

                if (!isAttacking && !isSpeaking && currentState != State.Dead)
                {
                    if (currentState == State.Idle || currentState == State.Patrol)
                    {
                        StartNamedCoroutine("Speaking", SpeakWords());
                    }
                }
            }
        }

        private IEnumerator SpeakWords()
        {
            isSpeaking = true;
            int wordsToSpeak = UnityEngine.Random.Range(1, 4);

            for (int i = 0; i < wordsToSpeak; i++)
            {
                if (isDead || isAttacking)
                    break;

                int wordIndex;
                do
                {
                    wordIndex = UnityEngine.Random.Range(0, idleSounds.Length);
                } while (wordIndex == lastWordIndex && idleSounds.Length > 1);

                lastWordIndex = wordIndex;
                PlaySound(new AudioClip[] { idleSounds[wordIndex] });

                yield return new WaitForSeconds(UnityEngine.Random.Range(0.5f, 1.5f));
            }

            isSpeaking = false;
        }

        private void StopTalking()
        {
            isSpeaking = false;
            StopNamedCoroutine("Speaking");
        }

        private void DealDamageToTarget(Transform target, float damage, bool applyKnockback = false)
        {
            if (DamageWhilePossessed(target, damage, GTHealth.DamageType.Slash)) return;
            if (target.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Slash, "Alien Grunt");
                if (applyKnockback)
                {
                    Vector3 knockback = (target.position - transform.position).normalized;
                    knockback.y = 0.5f;
                    GTHealth.Instance.DoLaunch(knockback * 12f);
                }
            }
            else if (target.GetComponent<GNPC>() != null)
            {
                var npc = target.GetComponent<GNPC>();
                npc.TakeDamage(damage, "Alien Grunt");
                if (applyKnockback && npc.GetComponent<Rigidbody>() != null)
                {
                    Vector3 knockback = (target.position - transform.position).normalized;
                    npc.GetComponent<Rigidbody>().AddForce(knockback * 10f, ForceMode.Impulse);
                }
            }
        }

        private void SetRandomPatrolDestination()
        {
            Vector3 randomOffset = UnityEngine.Random.insideUnitSphere * 20f;
            randomOffset.y = 0f;
            patrolDestination = transform.position + randomOffset;
        }

        private void PlayAnimation(string animName)
        {
            if (animator != null)
            {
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
                audioSource.PlayOneShot(clip);
            }
        }

        private Transform FindBoneTransform(string boneName)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name.ToLower().Contains(boneName.ToLower()))
                    return current;

                for (int i = 0; i < current.childCount; i++)
                {
                    stack.Push(current.GetChild(i));
                }
            }
            return null;
        }

        public override void TakeDamage(float damage)
        {
            float modifiedDamage = damage * armorReduction;

            PlaySound(painSounds);

            if (currentState == State.Idle || currentState == State.Patrol)
            {
                if (currentTarget == null)
                {
                    UpdateTargetDetection();
                }
            }

            if (UnityEngine.Random.value < 0.2f && !isAttacking)
            {
                ChangeState(State.ThreatDisplay);
            }

            base.TakeDamage(modifiedDamage);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (currentState == State.Idle || currentState == State.Patrol)
            {
                if (currentTarget == null)
                {
                    UpdateTargetDetection();
                }
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            StopTalking();
            PlaySound(deathSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;
            if (rb != null)
                rb.isKinematic = true;

            PlayAnimation("agrunt_death");

            Destroy(gameObject, 5f);
        }

        protected override void HandleStateChange()
        { }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}
