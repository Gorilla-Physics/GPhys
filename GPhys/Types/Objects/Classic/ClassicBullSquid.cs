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
using GPhys.Types.Maps.GoldSrc;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class ClassicBullSquid : GNPC
    {
        private static AudioClip[] _BullSquidgrowlSoundsClips;
        internal static AudioClip[] BullSquidgrowlSounds => _BullSquidgrowlSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("bc_idle1"),
            GSounds.Get("bc_idle2"),
            GSounds.Get("bc_idle3"),
        };
        private static AudioClip[] _BullSquidmovementSoundsClips;
        internal static AudioClip[] BullSquidmovementSounds => _BullSquidmovementSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("bc_idle4"),
            GSounds.Get("bc_idle5"),
            GSounds.Get("bc_idle4"),
        };
        private static AudioClip[] _BullSquidroarSoundsClips;
        internal static AudioClip[] BullSquidroarSounds => _BullSquidroarSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("bc_attackgrowl"),
            GSounds.Get("bc_attackgrowl2"),
            GSounds.Get("bc_attackgrowl3"),
        };
        private static AudioClip[] _BullSquidDeathsoundsClips;
        internal static AudioClip[] BullSquidDeathsounds => _BullSquidDeathsoundsClips ??= new AudioClip[]
        {
            GSounds.Get("bc_die1"),
            GSounds.Get("bc_die2"),
        };
        private static AudioClip[] _BullSquidPainSoundsClips;
        internal static AudioClip[] BullSquidPainSounds => _BullSquidPainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("bc_pain1"),
            GSounds.Get("bc_pain2"),
            GSounds.Get("bc_pain3"),
        };
        internal static AudioClip BullSquidspitSound => GSounds.Get("bc_attack3");
        internal static AudioClip BullSquidbiteSound => GSounds.Get("bc_attackgrowl3");

        private GoldSrcNpcNavigation mapNavigation;
        private bool mapPrisoner;

        internal void ConfigureMap(bool prisoner)
        {
            mapNavigation = new GoldSrcNpcNavigation();
            mapPrisoner = prisoner;
            isDangerous = !prisoner;
        }
        public override string NpcClass => "Xen-DangerousAll";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Hunt,
            Chase,
            MeleeAttack,
            RangedAttack,
            Eating,
            Searching,
            HurtHop,
            SeeCrab,
            Dead,
        }

        private State currentState = State.Patrol;
        private State previousState;

        public float walkSpeed = 3f;
        public float runSpeed = 6f;
        public float sprintSpeed = 8f;
        public float turnSpeed = 90f;
        public float detectionRange = 15f;
        public float loseTargetRange = 25f;

        public float meleeRange = 2.5f;
        public float spitRange = 20f;
        public float tailWhipRange = 3f;
        public float meleeDamage = 25f;
        public float tailWhipDamage = 35f;
        public float spitDamage = 10f;
        public float meleeCooldown = 1.5f;
        public float spitCooldown = 3f;
        public float sprintDistance = 8f;

        public float aggressionChance = 0.7f;
        public float headcrabForgetTime = 20f;
        public float headcrabAvoidTime = 5f;
        public float idleAnimationInterval = 8f;
        public float patrolChangeInterval = 6f;
        public float gibDetectionRange = 8f;
        public float gibEatingRange = 2f;

        public AudioClip[] idleSounds;
        public AudioClip[] movementSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip spitSound;
        public AudioClip biteSound;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public ParticleSystem spitParticle;
        public GameObject spitProjectilePrefab;
        public Transform spitOrigin;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private Vector3 lastEatenPosition;
        private Transform nearestGib;

        private float lastMeleeTime = -100f;
        private float lastSpitTime = -100f;
        private float lastHurtTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float lastPatrolChangeTime = 0f;
        private float nextSpitTime = 0f;
        private float searchTimer = 0f;
        private float eatTimer = 0f;

        private bool isAttacking = false;
        private bool isAggressive = true;
        private bool canThreatDisplay = true;
        private bool isSprinting = false;
        private bool isEating = false;
        private bool hasEatenRecently = false;

        // mind control stuff
        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 4f;
        private bool mindControlMeleeAttacking = false;
        private bool mindControlRangedAttacking = false;
        private Transform fallbackTarget;
        private bool mindControlMeleeDebounce = false;
        private bool mindControlRangedDebounce = false;

        private const string ANIM_IDLE = "bullsquid_reference_skeleton_idle";
        private const string ANIM_WALK = "bullsquid_reference_skeleton_walk";
        private const string ANIM_RUN = "bullsquid_reference_skeleton_run";
        private const string ANIM_BITE = "bullsquid_reference_skeleton_bite";
        private const string ANIM_SPIT = "bullsquid_reference_skeleton_range";
        private const string ANIM_TAILWHIP = "bullsquid_reference_skeleton_spin_whip";
        private const string ANIM_EAT = "bullsquid_reference_skeleton_eat";
        private const string ANIM_EXCITED = "bullsquid_reference_skeleton_idle_combat";
        private const string ANIM_HOP = "bullsquid_reference_skeleton_idle_combat";
        private const string ANIM_DEATH = "bullsquid_reference_skeleton_ragdoll";

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float meleeRangeSqr;
        private float spitRangeSqr;
        private float tailWhipRangeSqr;
        private float sprintDistanceSqr;
        private float gibDetectionRangeSqr;
        private float gibEatingRangeSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.3f;

        protected override void Start()
        {
            maxHealth = 40f;
            base.Start();

            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            meleeRangeSqr = meleeRange * meleeRange;
            spitRangeSqr = spitRange * spitRange;
            tailWhipRangeSqr = tailWhipRange * tailWhipRange;
            sprintDistanceSqr = sprintDistance * sprintDistance;
            gibDetectionRangeSqr = gibDetectionRange * gibDetectionRange;
            gibEatingRangeSqr = gibEatingRange * gibEatingRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            if (spitOrigin == null)
                spitOrigin = FindBoneTransform("Spit1") ?? transform;

            SetRandomPatrolTarget();
            lastStateChangeTime = Time.time;
            individualTargetCheckTime =
                Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (rb != null)
            {
                rb.mass = 150f;
                rb.drag = 2f;
                rb.angularDrag = 5f;
            }

            // where the mind control camera sits
            cameraDistance = 12f;
            cameraHeight = 1f;

            // something to aim at when theres nothing to aim at
            fallbackTarget = new GameObject("BullSquidFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            this.RagdollCounterpart = Plugin.Instance.BullsquidCounterpart;
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = FindBone("joint_BASE", obj.transform)?.GetComponent<Rigidbody>();
                baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                FindBone("bullsquid_reference").gameObject.SetActive(false); // old model go away

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());

                Destroy(this.gameObject.GetComponent<Rigidbody>());
                Destroy(this.gameObject.GetComponent<CapsuleCollider>());
            };

            StartNamedCoroutine("IdleAnimations", IdleAnimationRoutine());
            StartNamedCoroutine("BlinkRoutine", BlinkRoutine());

            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
        }

        public override void HandleMindControlCameraInput()
        {
            if (!mindControl || mindControlCamera == null)
                return;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null)
                return;

            Vector2 mouseDelta = mouse.delta.ReadValue();

            cameraYaw += mouseDelta.x * mouseSensitivity * Time.deltaTime * 10f;
            cameraPitch -= mouseDelta.y * mouseSensitivity * Time.deltaTime * 10f;

            cameraPitch = Mathf.Clamp(cameraPitch, minPitch, maxPitch);

            CalculateTargetCameraPosition();

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 0.5f, 4f, 12f);
            }
        }

        private void HandleMindControlInput()
        {
            if (!mindControl) return;
            if (isAttacking) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;

            Vector3 movementInput = Vector3.zero;

            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;

            mindControlMovementInput = movementInput.normalized;

            bool isShiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

            if (mindControlMovementInput.magnitude > 0.1f)
            {
                if (isShiftHeld)
                {
                    currentState = State.Chase;
                    mindControlSpeed = runSpeed;
                }
                else
                {
                    currentState = State.Patrol;
                    mindControlSpeed = walkSpeed;
                }
            }
            else
            {
                currentState = State.Idle;
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlMeleeAttacking = mouse.leftButton.isPressed;
                mindControlRangedAttacking = mouse.rightButton.isPressed;

                if (mindControlMeleeAttacking && !mindControlMeleeDebounce)
                {
                    mindControlMeleeDebounce = true;
                    currentState = State.MeleeAttack;
                    StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
                }
                else if (!mindControlMeleeAttacking)
                {
                    mindControlMeleeDebounce = false;
                }

                if (mindControlRangedAttacking && !mindControlRangedDebounce)
                {
                    mindControlRangedDebounce = true;
                    currentState = State.RangedAttack;
                    StartNamedCoroutine("RangedAttack", PerformSpitAttack());
                }
                else if (!mindControlRangedAttacking)
                {
                    mindControlRangedDebounce = false;
                }
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl) return;
            if (isAttacking) return;

            if (mindControlMovementInput.magnitude > 0.1f && mindControlCamera != null)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;

                cameraForward.y = 0;
                cameraForward.Normalize();
                cameraRight.y = 0;
                cameraRight.Normalize();

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x);

                Vector3 movement = worldMovement * mindControlSpeed * Time.deltaTime;
                transform.position += movement;

                if (worldMovement.sqrMagnitude > 0.01f)
                {
                    // shut the base GNPC rotation up or they fight over who's facing where
                    currentTargetLookAt = Vector3.zero;
                    currentLookAtTime = 0f;

                    Quaternion targetRotation = Quaternion.LookRotation(worldMovement, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }
            }
        }

        private Transform FindNearestGNPCForAttack()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;
            float attackRangeSqr = spitRange * spitRange;

            for (int i = 0; i < GNPC.TargetableNPCs.Count; i++)
            {
                var npc = GNPC.TargetableNPCs[i];
                if (npc == null || npc.IsDead || npc == this) continue;

                float distSqr = (npc.transform.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < attackRangeSqr)
                {
                    minDistSqr = distSqr;
                    nearest = npc.transform;
                }
            }

            return nearest;
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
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
            if (fallbackTarget != null)
            {
                Destroy(fallbackTarget.gameObject);
            }
            base.OnDestroy();
        }

        protected override void Think()
        {
            if (isDead)
                return;

            if (mindControl)
            {
                if (mindControlCamera == null)
                {
                    CreateMindControlCamera();
                }
                HandleMindControlCameraInput();
                HandleMindControlInput();
                return;
            }
            else
            {
                if (mindControlCamera != null)
                {
                    DestroyMindControlCamera();
                }
            }

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateScentDetection();
            UpdateGibDetection();
            UpdateState();
            HandleCurrentState();
            UpdateSprinting();
            PlayRandomSounds();
        }

        protected override void Update()
        {
            if (isDead) return;

            base.Update();
            if (disableThinking) return;
            if (mapPrisoner && !mindControl)
            {
                PlayAnim(ANIM_IDLE);
                return;
            }

            if (mindControl)
            {
                HandleMindControlMovement();

                // something to aim at when theres nothing to aim at
                if (mindControlCamera != null)
                {
                    Vector3 forwardPosition = transform.position + transform.forward * 8f;
                    if (fallbackTarget != null)
                    {
                        fallbackTarget.position = forwardPosition;
                        currentTarget = fallbackTarget;
                    }
                }

                // driver wants to bite something
                if (mindControlMeleeAttacking || mindControlRangedAttacking)
                {
                    var nearestGNPC = FindNearestGNPCForAttack();
                    if (nearestGNPC != null)
                    {
                        currentTarget = nearestGNPC;
                    }
                }

                // what state are we in while someone's driving
                HandleCurrentState();
                PlayRandomSounds();
                return;
            }

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                if (!mindControl)
                {
                    UpdateTargetDetection();
                }
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            UpdateScentDetection();
            UpdateGibDetection();
            UpdateState();
            HandleCurrentState();
            UpdateSprinting();
            PlayRandomSounds();
        }

        public override void FixedUpdate()
        {
            if (isDead) return;

            base.FixedUpdate();

            if (mindControl && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
            }
        }

        private void UpdateGibDetection()
        {
            if (currentTarget != null && mindControl)
                return;

            nearestGib = null;
            float closestDistanceSqr = gibDetectionRangeSqr;

            GibSystem.GibData[] gibs = GibSystem.activeGibs.ToArray();
            foreach (var gib in gibs)
            {
                if (gib.instance == null)
                    continue;

                float distSqr = (transform.position - gib.instance.transform.position).sqrMagnitude;
                if (distSqr < closestDistanceSqr)
                {
                    closestDistanceSqr = distSqr;
                    nearestGib = gib.instance.transform;
                }
            }

            if (nearestGib != null && (currentState == State.Idle || currentState == State.Patrol) && !mindControl)
            {
                lastKnownTargetPosition = nearestGib.position;
                ChangeState(State.Eating);
            }
        }

        private void UpdateScentDetection()
        {
            if (mindControl) return;

            if (
                currentTarget != null
                || nearestGib != null
                || Time.time - lastHurtTime < headcrabForgetTime
            )
                return;

            if (ScentManager.cachedScents == null)
                return;

            ScentManager.Scent bestScent = null;
            float bestScore = 0f;

            foreach (var scent in ScentManager.cachedScents)
            {
                if (scent == null)
                    continue;

                float distance = Vector3.Distance(transform.position, scent.transform.position);
                if (distance > detectionRange)
                    continue;

                float score = GetScentScore(scent) * scent.Strength;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestScent = scent;
                }
            }

            if (bestScent != null && bestScore > 50f)
            {
                lastKnownTargetPosition = bestScent.transform.position;
                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    if (
                        bestScent.ScentKind == ScentManager.Scents.Gib
                        || bestScent.ScentKind == ScentManager.Scents.Meat
                        || bestScent.ScentKind == ScentManager.Scents.DeadBody
                    )
                    {
                        ChangeState(State.Eating);
                    }
                    else
                    {
                        ChangeState(State.Searching);
                        searchTimer = 8f;
                    }
                }
            }
        }

        private void HandleEating()
        {
            if (mindControl) return;

            eatTimer -= Time.deltaTime;

            if (nearestGib != null)
            {
                float distToGib = Vector3.Distance(transform.position, nearestGib.position);

                if (distToGib > gibEatingRange)
                {
                    LookAt(MoveTowards(nearestGib.position, walkSpeed), turnSpeed);
                    PlayAnim(ANIM_WALK);
                }
                else
                {
                    if (rb != null)
                        rb.velocity = new Vector3(0, rb.velocity.y, 0);

                    PlayAnim(ANIM_EAT);

                    if (eatTimer <= 0f)
                    {
                        ConsumeGib(nearestGib.gameObject);
                        nearestGib = null;
                        eatTimer = 2f;
                    }
                }
            }
            else
            {
                if (rb != null)
                    rb.velocity = new Vector3(0, rb.velocity.y, 0);

                if (eatTimer <= 0f)
                {
                    ChangeState(State.Patrol);
                }
            }
        }

        private void ConsumeGib(GameObject gib)
        {
            if (gib != null)
            {
                Heal(15f);
                hasEatenRecently = true;
                lastEatenPosition = transform.position;

                PlaySound(attackSounds);

                Destroy(gib);
            }
        }

        private void SpawnGibs(Vector3 position, int count = 3) => GibSystem.SpawnGibs("GorillaGib", position, count);

        private void DealDamageToTarget(float damage, bool isTailWhip)
        {
            if (currentTarget == null)
                return;

            if (DamageWhilePossessed(currentTarget, damage, GTHealth.DamageType.Slash)) return;
            Vector3 targetDeathPosition = currentTarget.position;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                if (isTailWhip)
                {
                    GTHealth.Instance.Damage(GTHealth.Instance.maxHealth, "Bullsquid");
                    SpawnGibs(targetDeathPosition, 5);
                }
                else
                {
                    GTHealth.Instance.Damage(damage, GTHealth.DamageType.Slash, "Bullsquid");
                }

                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                if (isTailWhip)
                {
                    knockback += transform.right * 2f;
                    knockback.y = 1f;
                    GTHealth.Instance.DoLaunch(knockback * 15f);
                }
                else
                {
                    knockback.y = 0.5f;
                    GTHealth.Instance.DoLaunch(knockback * 10f);
                }
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();

                if (isTailWhip)
                {
                    npc.TakeDamage(npc.maxHealth, "Bullsquid");
                    SpawnGibs(targetDeathPosition, 4);
                }
                else
                {
                    npc.TakeDamage(damage, "Bullsquid");
                }
            }
        }

        private void UpdateState()
        {
            if (isDead || mindControl)
                return;

            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (nearestGib != null)
                        newState = State.Eating;
                    else if (
                        timeSinceStateChange > patrolChangeInterval
                        && UnityEngine.Random.value < 0.4f
                    )
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (nearestGib != null)
                        newState = State.Eating;
                    else if (
                        timeSinceStateChange > patrolChangeInterval
                        && UnityEngine.Random.value < 0.3f
                    )
                        newState = State.Idle;
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Idle;
                    else if (timeSinceStateChange > 1f)
                        newState = State.Hunt;
                    break;

                case State.Hunt:
                case State.Chase:
                    if (currentTarget == null)
                        newState = State.Searching;
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                        if (mapNavigation != null && !CanSee(currentTarget)) break;

                        if (distSqr <= meleeRangeSqr && Time.time - lastMeleeTime >= meleeCooldown)
                        {
                            if (distSqr <= tailWhipRangeSqr && UnityEngine.Random.value < 0.6f)
                                newState = State.MeleeAttack;
                            else
                                newState = State.MeleeAttack;
                        }
                        else if (
                            distSqr > meleeRangeSqr
                            && distSqr <= spitRangeSqr
                            && Time.time >= nextSpitTime
                            && CanSpit()
                        )
                        {
                            newState = State.RangedAttack;
                        }
                    }
                    break;

                case State.MeleeAttack:
                case State.RangedAttack:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Chase : State.Searching;
                    break;

                case State.Eating:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (nearestGib == null && eatTimer <= 0f)
                        newState = State.Patrol;
                    break;

                case State.Searching:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (nearestGib != null)
                        newState = State.Eating;
                    else if (searchTimer <= 0f)
                        newState = State.Patrol;
                    break;

                case State.HurtHop:
                    if (timeSinceStateChange > 2f)
                        newState = currentTarget != null ? State.Hunt : State.Patrol;
                    break;

                case State.SeeCrab:
                    if (timeSinceStateChange > 3f)
                        newState = currentTarget != null ? State.Hunt : State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.MeleeAttack:
                    StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
                    break;

                case State.RangedAttack:
                    StartNamedCoroutine("RangedAttack", PerformSpitAttack());
                    break;

                case State.Eating:
                    if (!mindControl)
                        eatTimer = 5f;
                    break;

                case State.HurtHop:
                    StartNamedCoroutine("HurtHop", HurtHopSequence());
                    break;

                case State.SeeCrab:
                    StartNamedCoroutine("SeeCrab", SeeCrabSequence());
                    break;

                case State.Patrol:
                    if (!mindControl)
                        SetRandomPatrolTarget();
                    break;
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
                var npcs = GNPC.FindTargets();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead)
                    continue;

                if (npc.gameObject.GetComponent<ClassicBullSquid>() != null)
                    continue;

                sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (mindControl) return;

            if (Time.time < individualTargetCheckTime)
                return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;
            int bestScore = int.MinValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr > detectRangeSqr || mapNavigation != null && !CanSee(target))
                    continue;

                int score = GetTargetScore(target);

                if (target.GetComponent<Headcrab>() != null)
                {
                    if (Time.time - lastHurtTime < headcrabAvoidTime)
                        score = 0;
                    else if (!isAggressive && UnityEngine.Random.value > aggressionChance)
                        score = 0;
                }

                if (score > bestScore || (score == bestScore && distSqr < closestDistance))
                {
                    bestScore = score;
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

                    if (bestTarget.GetComponent<Headcrab>() != null && canThreatDisplay)
                    {
                        canThreatDisplay = false;
                        ChangeState(State.SeeCrab);
                        return;
                    }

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
                    if (currentState == State.Chase || currentState == State.Hunt)
                    {
                        ChangeState(State.Searching);
                        searchTimer = 5f;
                    }
                }
            }
        }

        private int GetTargetScore(Transform target)
        {
            if (target.root == GorillaTagger.Instance.transform.root)
                return 1000;

            var headcrab = target.GetComponent<Headcrab>();
            if (headcrab != null)
                return 800;

            if (target.GetComponent<ClassicScientist>() || target.GetComponent<Scientist>())
                return 600;

            if (target.GetComponent<ClassicBarneyCalhoun>() || target.GetComponent<Barney>())
                return 600;

            return 0;
        }

        private float GetScentScore(ScentManager.Scent scent)
        {
            switch (scent.ScentKind)
            {
                case ScentManager.Scents.Meat:
                    return 900f;

                case ScentManager.Scents.DeadBody:
                    return 700f;

                case ScentManager.Scents.Gib:
                    return 800f;

                case ScentManager.Scents.Headcrab:
                    return 600f;

                case ScentManager.Scents.BloodHuman:
                    return 400f;

                case ScentManager.Scents.BloodAlien:
                    return 500f;

                case ScentManager.Scents.Garbage:
                    return 200f;

                case ScentManager.Scents.SmellFood:
                    return 300f;

                default:
                    return 0f;
            }
        }

        private bool CanSpit()
        {
            if (currentTarget == null)
                return false;

            bool isMovingFast = rb != null && rb.velocity.magnitude > runSpeed * 0.8f;
            float distance = Vector3.Distance(transform.position, currentTarget.position);

            if (isMovingFast && distance >= 15f)
                return false;

            float heightDiff = Mathf.Abs(transform.position.y - currentTarget.position.y);
            if (heightDiff > 8f)
                return false;

            return true;
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("RangedAttack");
            StopNamedCoroutine("EatingSequence");

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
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

                case State.Hunt:
                case State.Chase:
                    HandleChase();
                    break;

                case State.Searching:
                    HandleSearching();
                    break;

                case State.Eating:
                    HandleEating();
                    break;
            }
        }

        private void HandleIdle()
        {
            if (mindControl)
            {
            }
            else
            {
                if (rb != null)
                    rb.velocity = new Vector3(0, rb.velocity.y, 0);
            }
            PlayAnim(ANIM_IDLE);
        }

        private void HandlePatrol()
        {
            if (mindControl)
            {
                PlayAnim(ANIM_WALK);
            }
            else
            {
                if (
                    Vector3.Distance(transform.position, patrolTarget) < 2f
                    || Time.time - lastPatrolChangeTime > patrolChangeInterval
                )
                {
                    SetRandomPatrolTarget();
                    lastPatrolChangeTime = Time.time;
                }

                LookAt(MoveTowards(patrolTarget, walkSpeed), turnSpeed);
                PlayAnim(ANIM_WALK);
                PlayMovementSounds();
            }
        }

        private void HandleAlert()
        {
            if (currentTarget != null && !mindControl)
            {
                LookAt(currentTarget.position, turnSpeed);
                PlayAnim(ANIM_IDLE);
            }
        }

        private void HandleChase()
        {
            if (mindControl)
            {
                // HandleMindControlMovement does the walking (still)
                PlayAnim(isSprinting ? ANIM_RUN : ANIM_RUN);
            }
            else
            {
                if (currentTarget == null)
                    return;

                Vector3 targetPos = currentTarget.position;
                float distance = Vector3.Distance(transform.position, targetPos);

                lastKnownTargetPosition = targetPos;

                float moveSpeed = isSprinting ? sprintSpeed : runSpeed;

                LookAt(MoveTowards(targetPos, moveSpeed), turnSpeed);
                PlayAnim(isSprinting ? ANIM_RUN : ANIM_RUN);
                PlayMovementSounds();
            }
        }

        private void HandleSearching()
        {
            if (mindControl) return;

            searchTimer -= Time.deltaTime;

            if (Vector3.Distance(transform.position, lastKnownTargetPosition) > 1f)
            {
                LookAt(MoveTowards(lastKnownTargetPosition, walkSpeed), turnSpeed);
                PlayAnim(ANIM_WALK);
            }
            else
            {
                if (UnityEngine.Random.value < 0.02f)
                {
                    Vector3 randomDir = UnityEngine.Random.insideUnitSphere;
                    randomDir.y = 0;
                    LookAt(transform.position + randomDir, turnSpeed);
                }
                PlayAnim(ANIM_IDLE);
            }
        }

        private void UpdateSprinting()
        {
            if (mindControl)
            {
                isSprinting = currentState == State.Chase;
                return;
            }

            if (currentTarget == null)
            {
                isSprinting = false;
                return;
            }

            float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
            isSprinting = distSqr <= sprintDistanceSqr && currentState == State.Chase;

            if (animator != null && currentState == State.Chase)
            {
                animator.speed = isSprinting ? 1.25f : 1f;
            }
        }

        private Vector3 MoveTowards(Vector3 targetPosition, float speed)
        {
            if (mapNavigation != null)
                targetPosition = mapNavigation.Steer(transform.position, targetPosition, Time.time);
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 targetVelocity = direction * speed;
                targetVelocity.y = rb.velocity.y;
                rb.velocity = targetVelocity;
            }
            return targetPosition;
        }

        private void SetRandomPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 10f;
            patrolTarget = transform.position + new Vector3(randomOffset.x, 0, randomOffset.y);
        }

        private IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;
            lastMeleeTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            bool useTailWhip =
                currentTarget != null
                && Vector3.Distance(transform.position, currentTarget.position) <= tailWhipRange
                && UnityEngine.Random.value < 0.4f;

            string attackAnim = useTailWhip ? ANIM_TAILWHIP : ANIM_BITE;
            float damage = useTailWhip ? tailWhipDamage : meleeDamage;

            PlayAnim(attackAnim);
            PlaySound(attackSounds);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            yield return new WaitForSeconds(0.4f);

            if (currentTarget != null)
            {
                float attackRange = useTailWhip ? tailWhipRange : meleeRange;
                if (Vector3.Distance(transform.position, currentTarget.position) <= attackRange)
                {
                    DealDamageToTarget(damage, useTailWhip);
                }
            }

            yield return new WaitForSeconds(0.8f);

            isAttacking = false;

            // back to whatever a driven squid should be doing
            if (mindControl)
            {
                currentState = State.Idle;
            }
        }

        private Transform findBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name == name)
                    return current;

                for (int i = 0; i < current.childCount; i++)
                {
                    stack.Push(current.GetChild(i));
                }
            }
            return null;
        }

        private IEnumerator PerformSpitAttack()
        {
            isAttacking = true;
            lastSpitTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            PlayAnim(ANIM_SPIT);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            yield return new WaitForSeconds(0.3f);
            var spitParticle = findBone("Spit1").GetComponent<ParticleSystem>();
            if (spitParticle != null)
            {
                spitParticle.transform.LookAt(currentTarget);
                var mainModule = spitParticle.main;
                mainModule.gravityModifier =
                    Vector3.Distance(transform.position, currentTarget.position) / 50f;
                spitParticle.Play();
                PlaySound(new AudioClip[] { spitSound });

                Bounds spitBounds = spitParticle.shape.enabled
                    ? new Bounds(spitOrigin.position, Vector3.one * spitRange)
                    : spitParticle.GetComponent<Renderer>()?.bounds
                        ?? new Bounds(spitOrigin.position, Vector3.one * spitRange);

                Vector3 toTarget = (currentTarget.position - spitOrigin.position);
                float distance = toTarget.magnitude;

                if (distance <= spitRange && spitBounds.Contains(currentTarget.position))
                {
                    if (currentTarget.TryGetComponent(out GNPC headcrab))
                    {
                        headcrab.TakeDamage(spitDamage, "Bullsquid");
                    }
                    else if (currentTarget.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(spitDamage, GTHealth.DamageType.Acid, "Bullsquid");
                    }
                }
            }

            bool isMoving = rb != null && rb.velocity.magnitude > 1f;
            nextSpitTime = Time.time + (isMoving ? spitCooldown * 2f : spitCooldown * 0.5f);

            yield return new WaitForSeconds(1f);

            isAttacking = false;

            // back to whatever a driven squid should be doing
            if (mindControl)
            {
                currentState = State.Idle;
            }
        }

        protected internal override float PossessedAttackInterval => 1f;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || !spitOrigin || !spitProjectilePrefab) return false;
            FireSpitAlong(aim);
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (isAttacking) return true;
            currentTarget = PossessionAimVictim(aim, tailWhipRange);
            StartCoroutine(PerformMeleeAttack());
            return true;
        }

        private void FireSpitProjectile()
        {
            if (!spitProjectilePrefab || !currentTarget || !spitOrigin) return;
            FireSpitAlong((currentTarget.position + Vector3.up - spitOrigin.position).normalized);
        }

        private void FireSpitAlong(Vector3 spitDirection)
        {
            Vector3 spitStart = spitOrigin.position;

            spitDirection.x += UnityEngine.Random.Range(-0.05f, 0.05f);
            spitDirection.y += UnityEngine.Random.Range(-0.05f, 0.05f);
            spitDirection.z += UnityEngine.Random.Range(-0.05f, 0.05f);
            spitDirection.Normalize();

            GameObject spit = Instantiate(
                spitProjectilePrefab,
                spitStart,
                Quaternion.LookRotation(spitDirection)
            );

            var spitRb = spit.GetComponent<Rigidbody>();
            if (spitRb != null)
            {
                spitRb.velocity = spitDirection * 25f;
            }

            if (spitParticle != null)
            {
                spitParticle.Play();
            }

            Destroy(spit, 5f);
        }

        private IEnumerator EatingSequence()
        {
            isEating = true;
            eatTimer = 10f;

            PlayAnim(ANIM_EAT);
            PlaySound(attackSounds);

            while (eatTimer > 0f && currentTarget == null && currentState == State.Eating)
            {
                yield return new WaitForSeconds(0.5f);
            }

            hasEatenRecently = true;
            lastEatenPosition = transform.position;

            Heal(10f);

            isEating = false;
        }

        private IEnumerator HurtHopSequence()
        {
            PlayAnim(ANIM_HOP);
            PlaySound(painSounds);

            if (rb != null && isGrounded)
            {
                rb.velocity = new Vector3(rb.velocity.x, 8f, rb.velocity.z);
            }

            yield return new WaitForSeconds(1f);

            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed * 2f);
            }

            yield return new WaitForSeconds(1f);
        }

        private IEnumerator SeeCrabSequence()
        {
            PlayAnim(ANIM_EXCITED);
            PlaySound(alertSounds);

            yield return new WaitForSeconds(2f);

            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
            }

            yield return new WaitForSeconds(1f);
        }

        private IEnumerator IdleAnimationRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(
                    idleAnimationInterval + UnityEngine.Random.Range(-2f, 3f)
                );

                if (currentState == State.Idle && !isAttacking && !mindControl)
                {
                    if (UnityEngine.Random.value < 0.3f)
                    {
                        PlaySound(idleSounds);
                    }
                }
            }
        }

        private IEnumerator BlinkRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(3f, 8f));

                if (animator != null)
                {
                    animator.SetTrigger("Blink");
                }
            }
        }

        string lastAnim = "";
        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName) && lastAnim != animName)
            {
                animator.CrossFade(animName, 0.2f);
                lastAnim = animName;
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
                    PlaySound(movementSounds);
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

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void TakeDamage(float damage)
        {
            lastHurtTime = Time.time;
            isAggressive = true;

            PlaySound(painSounds);

            if (currentState != State.HurtHop && UnityEngine.Random.value < 0.3f && !mindControl)
            {
                ChangeState(State.HurtHop);
            }

            if (currentTarget != null && !currentTarget.GetComponent<Headcrab>())
            {
                if (currentTarget.GetComponent<Headcrab>() != null)
                {
                    currentTarget = null;
                }
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        { }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            PlayAnim(ANIM_DEATH);
            PlaySound(deathSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            StopNamedCoroutine("IdleAnimations");
            StopNamedCoroutine("BlinkRoutine");

            Destroy(gameObject, 5f);
        }
    }
}
