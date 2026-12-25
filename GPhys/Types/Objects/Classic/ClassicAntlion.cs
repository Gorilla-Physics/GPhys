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
using Collision = UnityEngine.Collision;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class ClassicAntlion : GNPC
    {
        private static AudioClip[] _AntlionidleSoundsClips;
        internal static AudioClip[] AntlionidleSounds => _AntlionidleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("antlion_idle1"),
            GSounds.Get("antlion_idle2"),
            GSounds.Get("antlion_idle3"),
            GSounds.Get("antlion_idle4"),
            GSounds.Get("antlion_idle5"),
        };
        private static AudioClip[] _AntlionattackSoundsClips;
        internal static AudioClip[] AntlionattackSounds => _AntlionattackSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("antlion_attack_double1"),
            GSounds.Get("antlion_attack_double2"),
            GSounds.Get("antlion_attack_double3"),
            GSounds.Get("antlion_attack_single1"),
            GSounds.Get("antlion_attack_single2"),
            GSounds.Get("antlion_attack_single3"),
        };
        private static AudioClip[] _AntlionburrowSoundsClips;
        internal static AudioClip[] AntlionburrowSounds => _AntlionburrowSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("antlion_digdown1"),
        };
        private static AudioClip[] _AntlionemergeSoundsClips;
        internal static AudioClip[] AntlionemergeSounds => _AntlionemergeSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("antlion_digup1"),
        };
        private static AudioClip[] _AntlionchargeSoundsClips;
        internal static AudioClip[] AntlionchargeSounds => _AntlionchargeSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("antlion_distract1"),
        };
        private static AudioClip[] _AntliondeathSoundsClips;
        internal static AudioClip[] AntliondeathSounds => _AntliondeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("antlion_pain1"),
            GSounds.Get("antlion_pain2"),
        };
        private static AudioClip[] _AntlionfootstepSoundsClips;
        internal static AudioClip[] AntlionfootstepSounds => _AntlionfootstepSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("antlion_foot1"),
            GSounds.Get("antlion_foot2"),
            GSounds.Get("antlion_foot3"),
            GSounds.Get("antlion_foot4"),
        };

        public class AntlionSkin : INPCSkin
        {
            public string Name { get; }
            private Material material;
            public AntlionSkin(string name, Material material)
            {
                Name = name;
                this.material = material;
            }

            public void ApplyTo(GameObject npc) => npc.transform.GetChild(0).GetChild(1).GetComponent<SkinnedMeshRenderer>().material = material;
            
            [ExtremelyDeprecated]
            public void RemoveFrom(GameObject npc) => throw new NotImplementedException("This skin does not support removal. It is meant to be a permanent replacement for the original materials.");
        }

        public override string NpcClass => "Xen-AntlionSpecies";

        private enum State
        { Intro, Idle, Patrol, Burrowed, Emerging, Hunt, Charge, Leap, Attack, Retreating, Flanking, Ambush, CombatBurrowed, Dead }

        private State currentState = State.Intro;
        private State previousState;

        public float walkSpeed = 5f;
        public float runSpeed = 8f;
        public float chargeSpeed = 12f;
        public float climbSpeed = 6f;
        public float turnSpeed = 0.9f;
        public float detectionRange = 15f;
        public float loseTargetRange = 25f;
        public float leapForce = 12f;
        public float leapRange = 8f;
        public float leapCooldown = 3f;
        public float chargeDamage = 5f;
        public float clawDamage = 5f;
        public float attackRange = 2f;
        public float chargeRange = 15f;
        public float burrowDepth = 2f;
        public float emergeCooldown = 2f;
        public float burrowTime = 15f;
        public float detectionWhileBurrowed = 8f;
        public float maxClimbAngle = 80f;
        public float surfaceAlignSpeed = 10f;
        public float ambushRange = 20f;
        public float flankingDistance = 8f;
        public float packCoordinationRange = 15f;
        public float forceAttackRange = 3f;
        public float combatBurrowCooldown = 120f;
        public float combatBurrowDuration = 5f;

        public AudioClip[] idleSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] chargeSounds;
        public AudioClip[] emergeSounds;
        public AudioClip[] burrowSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] footstepSounds;
        public AudioClip[] climbSounds;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public ParticleSystem burrowEffect;
        public ParticleSystem emergeEffect;

        private Transform playerTransform;
        private Vector3 burrowPosition;
        private Vector3 lastKnownTargetPosition;
        private Vector3 predictedTargetPosition;
        private Vector3 flankingPosition;
        private Vector3 currentGroundNormal = Vector3.up;

        private bool isBurrowed = false;
        private bool canLeap = true;
        private bool canBurrow = true;
        private bool isCharging = false;
        private bool isAttacking = false;
        private bool isBurrowAnimating = false;
        private bool isClimbing = false;
        private bool isCoordinating = false;
        private bool isInCombat = false;

        private float lastLeapTime = -100f;
        private float lastBurrowTime = -100f;
        private float lastFootstepTime = -100f;
        private float lastSoundTime = -100f;
        private float lastClimbSoundTime = -100f;
        private float chargeStartTime = 0f;
        private float stateChangeTime = 0f;
        private float lastTargetPredictionTime = 0f;
        private float lastPackCoordinationTime = 0f;
        private float surfaceCheckTime = 0f;
        private float lastCombatBurrowTime = -200f;
        private float combatBurrowStartTime = 0f;

        private static List<ClassicAntlion> allAntlions = new List<ClassicAntlion>();
        private List<ClassicAntlion> nearbyPack = new List<ClassicAntlion>();
        private float packRange = 20f;
        private float lastPackUpdate = 0f;

        private const string ANIM_IDLE = "Idle_antlion";
        private const string ANIM_WALK = "Walk_antlion";
        private const string ANIM_RUN = "Run_antlion";
        private const string ANIM_BURROW = "DigIn_antlion";
        private const string ANIM_EMERGE = "DigOut_antlion";
        private const string ANIM_CHARGE = "Charge_antlion";
        private const string ANIM_LEAP = "Glide_antlion";
        private const string ANIM_ATTACK = "Attack_antlion";
        private const string ANIM_DEATH = "Death_antlion";
        private const string ANIM_CLIMB = "Climb_antlion";
        private const string ANIM_JUMP_START = "jump_start";
        private const string ANIM_JUMP_STOP = "jump_stop";
        private const string ANIM_CHARGE_START = "charge_start";
        private const string ANIM_CHARGE_END = "charge_end";
        private const string ANIM_DISTRACT1 = "distract1";

        private bool hasPlayedDistract = false;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float attackRangeSqr;
        private float leapRangeSqr;
        private float chargeRangeSqr;
        private float ambushRangeSqr;
        private float flankingDistanceSqr;
        private float packCoordinationRangeSqr;
        private float forceAttackRangeSqr;

        private Vector3 lastPlayerPosition;
        private Vector3 playerVelocity;
        private float lastPlayerPositionUpdateTime;
        private float minLeapDistance = 6f;
        private float maxRunEfficiencyDistance = 10f;
        public bool isEverythingSetup = false;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;
        public static bool isPlayingMusic = false;
        public bool isPlayingNonOverridableAnimation = false;

        private bool isStrafing = false;
        private float strafeTimer = 0f;
        private float strafeDuration = 1.5f;
        private int strafeDirection = 0;
        private bool isSneaking = false;
        private float sneakChance = 0f; 
        private float sneakSpeed = 1.5f;  // sneak speed

        protected override void Start()
        {
            maxHealth = 30f;
            base.Start();

            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            attackRangeSqr = attackRange * attackRange;
            leapRangeSqr = leapRange * leapRange;
            chargeRangeSqr = chargeRange * chargeRange;
            ambushRangeSqr = ambushRange * ambushRange;
            flankingDistanceSqr = flankingDistance * flankingDistance;
            packCoordinationRangeSqr = packCoordinationRange * packCoordinationRange;
            forceAttackRangeSqr = forceAttackRange * forceAttackRange;

            if (!isPlayingMusic && allAntlions.Count > 30)
            {
                isPlayingMusic = true;
                MusicPlayer.PlayMusic(3, true);
            }

            rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            allAntlions.RemoveAll(a => a == null);
            allAntlions.Add(this);

            burrowPosition = transform.position;
            SetBurrowedState(false);

            stateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            Plugin.Instance.antlionSkins.ForEach(
                (antlionskin) => 
                    availableSkins.Add(new AntlionSkin(
                        antlionskin.name, 
                            antlionskin
                    )
                )
            );

            // random skin, everybody's special
            ApplySkin(availableSkins[Random.Range(0, availableSkins.Count)]);

            isEverythingSetup = true;

            this.RagdollCounterpart = Plugin.Instance.AntlionCounterpart;
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = FindBone("Antlion.Body_Bone", obj.transform)?.GetComponent<Rigidbody>();
                baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                FindBone("AntLion_reference").gameObject.SetActive(false); // old model go away
                FindBone("wings_reference").gameObject.SetActive(false); // old wings too

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());

                Destroy(this.gameObject.GetComponent<Rigidbody>());
                Destroy(this.gameObject.GetComponent<CapsuleCollider>());
            };
            currentState = State.Intro;
            StartNamedCoroutine("IntroSequence", IntroSequence());
        }
        private IEnumerator IntroSequence()
        {
            animator.Play(ANIM_EMERGE);
            PlaySound(emergeSounds);
            if (emergeEffect != null)
                emergeEffect.Play();

            yield return new WaitForSeconds(1.01f);

            ChangeState(State.Hunt);
        }

        protected override void OnDestroy()
        {
            if (isPlayingMusic && allAntlions.Count <= 1)
            {
                isPlayingMusic = false;
                MusicPlayer.StopMusic();
            }
            allAntlions.Remove(this);
            base.OnDestroy();
        }

        protected override void Think()
        {
            if (isDead || !isEverythingSetup || currentState == State.Intro || isPlayingNonOverridableAnimation) return;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                playerTransform = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            UpdateGroundNormal();
            UpdateTargetDetection();
            UpdateTargetPrediction();
            UpdatePackBehavior();
            UpdatePackCoordination();
            UpdateCombatState();
            UpdateState();
            UpdateWingblur();
            WalkAnim();
            HandleCurrentState();
        }


        public void WalkAnim()
        {
            float moveX = Vector3.Dot(rb.velocity, transform.right);
            float moveZ = Vector3.Dot(rb.velocity, transform.forward);
            animator.SetFloat("MoveX", moveX);
            animator.SetFloat("MoveZ", moveZ);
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

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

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
                if (npc == null || npc.IsDead) continue;
                if (npc is ClassicScientist sci && !sci.IsDead)
                {
                    sharedPotentialTargets.Add(sci.transform);
                }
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
                if (distSqr < minDistSqr && distSqr < detectRangeSqr)
                {
                    minDistSqr = distSqr;
                    nearest = target;
                }
            }
            return nearest;
        }

        private void UpdateCombatState()
        {
            if (playerTransform == null) return;

            float distSqr = (transform.position - playerTransform.position).sqrMagnitude;
            bool wasInCombat = isInCombat;

            isInCombat = distSqr <= chargeRangeSqr && (currentState == State.Hunt || currentState == State.Attack ||
                        currentState == State.Charge || currentState == State.Flanking || currentState == State.Leap);

            if (isInCombat && !wasInCombat)
            {
                if (Time.time - lastCombatBurrowTime > combatBurrowCooldown * 0.5f)
                {
                    lastCombatBurrowTime = Time.time - combatBurrowCooldown + 30f;
                }
            }
        }

        private void UpdateGroundNormal()
        {
            if (Time.time - surfaceCheckTime < 0.1f) return;
            surfaceCheckTime = Time.time;

            Vector3 groundNormal = GetGroundNormal();
            currentGroundNormal = Vector3.Slerp(currentGroundNormal, groundNormal, surfaceAlignSpeed * Time.deltaTime);

            if (!isBurrowed && !isAttacking)
            {
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, currentGroundNormal).normalized;
                if (forward.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(forward, currentGroundNormal);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, surfaceAlignSpeed * Time.deltaTime);
                }
            }

            float surfaceAngle = Vector3.Angle(currentGroundNormal, Vector3.up);
            isClimbing = surfaceAngle > 15f && surfaceAngle <= maxClimbAngle;
        }

        private Vector3 GetGroundNormal()
        {
            RaycastHit hit;
            Vector3 origin = groundCheckPoint != null ? groundCheckPoint.position : transform.position;

            Vector3[] rayDirections = {
                Vector3.down,
                -transform.up,
                (Vector3.down + transform.forward * 0.5f).normalized,
                (Vector3.down - transform.forward * 0.5f).normalized
            };

            foreach (Vector3 direction in rayDirections)
            {
                if (Physics.Raycast(origin, direction, out hit, groundCheckDistance + 1f, groundLayer))
                {
                    return hit.normal;
                }
            }

            return Vector3.up;
        }

        public bool isWingblurOn = false;
        public bool shouldWingblurBeOn
        {
            get
            {
                if (playerTransform == null) return false;
                float distSqr = (transform.position - playerTransform.position).sqrMagnitude;
                return distSqr <= chargeRangeSqr && (currentState == State.Charge || currentState == State.Leap);
            }
        }

        public void UpdateWingblur()
        {
            if (isWingblurOn && !shouldWingblurBeOn)
            {
                isWingblurOn = false;
                // wing blur off
                var wings = FindBone("wings_reference");
                if (wings != null)
                    wings.gameObject.SetActive(false);
            }
            else if (!isWingblurOn && shouldWingblurBeOn)
            {
                isWingblurOn = true;
                // wing blur on
                var wings = FindBone("wings_reference");
                if (wings != null)
                    wings.gameObject.SetActive(true);
            }
        }

        private void UpdateTargetDetection()
        {
            if (playerTransform == null)
            {
                if (isGrounded && currentState != State.Burrowed && currentState != State.CombatBurrowed &&
                    currentState != State.Emerging && currentState != State.Dead && canBurrow)
                {
                    if (Time.time - lastBurrowTime > burrowTime)
                    {
                        ChangeState(State.Burrowed);
                    }
                    else if (currentState != State.Patrol && currentState != State.Idle)
                    {
                        ChangeState(State.Patrol);
                    }
                }
                return;
            }

            float detectionDist = isBurrowed ? detectionWhileBurrowed : detectionRange;
            float distSqr = (transform.position - playerTransform.position).sqrMagnitude;

            if (distSqr <= detectionDist * detectionDist)
            {
                lastKnownTargetPosition = playerTransform.position;

                if (!hasPlayedDistract)
                {
                    PlayAnim_NOINTERUPT(ANIM_DISTRACT1, 3.12f);
                    hasPlayedDistract = true;
                }

                if (isBurrowed && Time.time - lastBurrowTime > emergeCooldown)
                {
                    ChangeState(State.Emerging);
                }

                if (isBurrowed && Time.time - lastBurrowTime > emergeCooldown)
                {
                    ChangeState(State.Emerging);
                }
                else if (!isBurrowed && (currentState == State.Idle || currentState == State.Patrol))
                {
                    if (nearbyPack.Count > 1 && UnityEngine.Random.value < 0.4f)
                    {
                        ChangeState(State.Flanking);
                    }
                    else if (distSqr > ambushRangeSqr && canBurrow && UnityEngine.Random.value < 0.3f)
                    {
                        ChangeState(State.Ambush);
                    }
                    else
                    {
                        ChangeState(State.Hunt);
                    }
                }
            }
            else if (distSqr > loseTargetRangeSqr && (currentState == State.Hunt || currentState == State.Flanking))
            {
                if (canBurrow && isGrounded && Time.time - lastBurrowTime > burrowTime)
                {
                    ChangeState(State.Burrowed);
                }
                else
                {
                    ChangeState(State.Patrol);
                }
            }
        }

        private void UpdateTargetPrediction()
        {
            if (playerTransform == null || Time.time - lastTargetPredictionTime < 0.1f) return;
            lastTargetPredictionTime = Time.time;

            if (Time.time - lastPlayerPositionUpdateTime > 0.1f)
            {
                if (lastPlayerPositionUpdateTime > 0f)
                {
                    float deltaTime = Time.time - lastPlayerPositionUpdateTime;
                    playerVelocity = (playerTransform.position - lastPlayerPosition) / deltaTime;
                }
                lastPlayerPosition = playerTransform.position;
                lastPlayerPositionUpdateTime = Time.time;
            }

            float distanceToTarget = Vector3.Distance(transform.position, playerTransform.position);
            float predictionTime = Mathf.Clamp(distanceToTarget / runSpeed, 0.2f, 1.5f);

            Vector3 velocityDecay = playerVelocity * Mathf.Exp(-predictionTime * 0.8f);
            predictedTargetPosition = playerTransform.position + velocityDecay * predictionTime;
        }

        private void UpdatePackBehavior()
        {
            if (Time.time - lastPackUpdate < 1f) return;
            lastPackUpdate = Time.time;

            nearbyPack.Clear();
            allAntlions.RemoveAll(a => a == null || a.isDead);

            foreach (var antlion in allAntlions)
            {
                if (antlion != this && antlion != null && !antlion.isDead)
                {
                    float dist = Vector3.Distance(transform.position, antlion.transform.position);
                    if (dist <= packRange)
                    {
                        nearbyPack.Add(antlion);
                    }
                }
            }
        }

        private void UpdatePackCoordination()
        {
            if (Time.time - lastPackCoordinationTime < 2f || nearbyPack.Count == 0) return;
            lastPackCoordinationTime = Time.time;

            if (playerTransform == null) return;

            int attackingCount = 0;
            int flankingCount = 0;

            foreach (var antlion in nearbyPack)
            {
                if (antlion.currentState == State.Attack || antlion.currentState == State.Charge)
                    attackingCount++;
                else if (antlion.currentState == State.Flanking)
                    flankingCount++;
            }

            if (currentState == State.Hunt && attackingCount == 0 && UnityEngine.Random.value < 0.3f)
            {
                if (flankingCount < 2)
                    ChangeState(State.Flanking);
            }
        }

        private float attackStateStartTime = 0f;

        private void UpdateState()
        {
            if (playerTransform == null)
            {
                if (isGrounded && currentState != State.Burrowed && currentState != State.CombatBurrowed &&
                    currentState != State.Emerging && currentState != State.Dead && !isBurrowAnimating)
                {
                    ChangeState(State.Burrowed);
                }
                return;
            }

            float distSqr = (transform.position - playerTransform.position).sqrMagnitude;
            float distance = Mathf.Sqrt(distSqr);
            State newState = currentState;

            if (currentState == State.Attack && Time.time - attackStateStartTime > 3f)
            {
                newState = State.Hunt;
            }
            else if (distSqr <= forceAttackRangeSqr &&
                currentState != State.CombatBurrowed &&
                currentState != State.Emerging &&
                currentState != State.Burrowed &&
                currentState != State.Dead)
            {
                newState = State.Attack;
            }
            else if (distance <= 4f &&
                     currentState != State.Attack &&
                     currentState != State.CombatBurrowed &&
                     currentState != State.Emerging &&
                     currentState != State.Burrowed &&
                     currentState != State.Dead &&
                     !isAttacking)
            {
                newState = State.Attack;
            }
            else if (isInCombat &&
                     Time.time - lastCombatBurrowTime > combatBurrowCooldown &&
                     distSqr > forceAttackRangeSqr &&
                     distSqr <= chargeRangeSqr &&
                     currentState != State.CombatBurrowed &&
                     currentState != State.Burrowed &&
                     UnityEngine.Random.value < 0.4f)
            {
                newState = State.CombatBurrowed;
            }
            else
            {
                switch (currentState)
                {
                    case State.Burrowed:
                        if (distSqr <= detectionWhileBurrowed * detectionWhileBurrowed &&
                            Time.time - lastBurrowTime > emergeCooldown)
                        {
                            newState = State.Emerging;
                        }
                        break;

                    case State.CombatBurrowed:
                        if (Time.time - combatBurrowStartTime > combatBurrowDuration)
                        {
                            newState = State.Emerging;
                        }
                        break;

                    case State.Emerging:
                        break;

                    case State.Idle:
                    case State.Patrol:
                        if (distSqr <= detectRangeSqr)
                        {
                            newState = State.Hunt;
                        }
                        else if (isGrounded && canBurrow)
                        {
                            newState = State.Burrowed;
                        }
                        break;

                    case State.Hunt:
                        if (distSqr > loseTargetRangeSqr)
                        {
                            newState = (canBurrow && isGrounded) ? State.Burrowed : State.Patrol;
                        }
                        else if (distSqr <= attackRangeSqr)
                        {
                            newState = State.Attack;
                        }
                        else if (distSqr <= chargeRangeSqr && Time.time - stateChangeTime > 2f && UnityEngine.Random.value < 0.6f)
                        {
                            newState = State.Charge;
                        }
                        else if (ShouldLeap(distance))
                        {
                            newState = State.Leap;
                        }
                        break;

                    case State.Flanking:
                        if (distSqr > loseTargetRangeSqr)
                        {
                            newState = State.Patrol;
                        }
                        else if (distSqr <= attackRangeSqr)
                        {
                            newState = State.Attack;
                        }
                        else if (Vector3.Distance(transform.position, flankingPosition) < 2f)
                        {
                            newState = State.Hunt;
                        }
                        break;

                    case State.Ambush:
                        if (ShouldLeap(distance))
                        {
                            newState = State.Leap;
                        }
                        else if (Time.time - stateChangeTime > 5f)
                        {
                            newState = State.Hunt;
                        }
                        break;

                    case State.Charge:
                        if (distSqr <= attackRangeSqr || Time.time - chargeStartTime > 4f)
                        {
                            newState = State.Hunt;
                        }
                        break;

                    case State.Attack:
                        if (distSqr > attackRangeSqr * 2f && distSqr > forceAttackRangeSqr && distance > 4f)
                        {
                            newState = State.Hunt;
                        }
                        break;

                    case State.Retreating:
                        if (Time.time - stateChangeTime > 1.5f)
                        {
                            newState = State.Hunt;
                        }
                        break;
                }
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private bool ShouldLeap(float distance)
        {
            if (!canLeap || !isGrounded || distance < minLeapDistance) return false;

            Vector3 predictedPos = predictedTargetPosition.sqrMagnitude > 0 ? predictedTargetPosition : playerTransform.position;
            float predictedDistance = Vector3.Distance(transform.position, predictedPos);

            float playerSpeed = playerVelocity.magnitude;
            float effectiveLeapRange = leapRange + (playerSpeed * 0.5f);

            bool withinLeapRange = predictedDistance <= effectiveLeapRange;
            bool runningWouldBeSlow = distance > maxRunEfficiencyDistance ||
                                    (playerSpeed > runSpeed * 0.7f && distance > minLeapDistance);

            return withinLeapRange && runningWouldBeSlow;
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState) return;

            if (currentState == State.Charge && newState != State.Charge)
            {
                PlayAnim_NOINTERUPT(ANIM_CHARGE_END, 1.03f);
            }

            StopNamedCoroutine("EmergingSequence");
            StopNamedCoroutine("AttackSequence");
            StopNamedCoroutine("LeapSequence");
            StopNamedCoroutine("BurrowSequence");
            StopNamedCoroutine("CombatBurrowSequence");

            previousState = currentState;
            currentState = newState;
            stateChangeTime = Time.time;

            if (newState == State.Attack)
            {
                attackStateStartTime = Time.time;
            }

            Log.Info($"Antlion {name} changing state from {previousState} to {currentState}");

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Burrowed:
                    StartNamedCoroutine("BurrowSequence", BurrowSequence());
                    break;

                case State.CombatBurrowed:
                    StartNamedCoroutine("CombatBurrowSequence", CombatBurrowSequence());
                    break;

                case State.Emerging:
                    StartNamedCoroutine("EmergingSequence", EmergingSequence());
                    break;

                case State.Hunt:
                    if (playerTransform != null)
                    {
                        float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);
                        PlayAnim(distanceToPlayer > 4.5f ? ANIM_RUN : ANIM_WALK);
                    }
                    break;

                case State.Flanking:
                    CalculateFlankingPosition();
                    PlayAnim(ANIM_RUN);
                    break;

                case State.Ambush:
                    PlayAnim(ANIM_IDLE);
                    break;

                case State.Charge:
                    PlayAnim_NOINTERUPT(ANIM_CHARGE_START, 0.19f);
                    this.DelayedAction(0.19f, () =>
                    {
                        PlayAnim(ANIM_CHARGE);
                        PlaySound(chargeSounds);
                        chargeStartTime = Time.time;
                        isCharging = true;
                    });
                    break;

                case State.Leap:
                    StartNamedCoroutine("LeapSequence", LeapSequence());
                    break;

                case State.Attack:
                    StartNamedCoroutine("AttackSequence", AttackSequence());
                    break;

                case State.Idle:
                    PlayAnim(ANIM_IDLE);
                    break;

                case State.Patrol:
                    PlayAnim(ANIM_WALK);
                    break;
            }
        }

        private void CalculateFlankingPosition()
        {
            if (playerTransform == null) return;

            Vector3 toPlayer = (playerTransform.position - transform.position).normalized;
            Vector3 right = Vector3.Cross(toPlayer, Vector3.up).normalized;

            Vector3 flankDirection = UnityEngine.Random.value > 0.5f ? right : -right;
            flankingPosition = playerTransform.position + flankDirection * flankingDistance;
        }

        private void HandleCurrentState()
        {
            if (currentState != State.Attack && isAttacking)
            {
                isAttacking = false;
                StopNamedCoroutine("AttackSequence");
            }
            switch (currentState)
            {
                case State.Burrowed:
                case State.CombatBurrowed:
                    if (!isBurrowAnimating && rb != null)
                    {
                        rb.velocity = Vector3.zero;
                        transform.position = burrowPosition - Vector3.up * burrowDepth;
                    }
                    break;

                case State.Hunt:
                    if (playerTransform != null)
                    {
                        if (!isStrafing && UnityEngine.Random.value < 0.3f)
                        {
                            isStrafing = true;
                            strafeTimer = strafeDuration;
                            strafeDirection = UnityEngine.Random.value > 0.5f ? 1 : -1;
                        }
                        ChaseTarget();
                        PlayMovementSounds();
                    }
                    break;

                case State.Attack:
                    if (playerTransform != null)
                    {
                        float distSqr = (transform.position - playerTransform.position).sqrMagnitude;
                        if (distSqr > attackRangeSqr)
                        {
                            // go as fast as possible to the player
                            if (rb != null)
                            {
                                Vector3 direction = (playerTransform.position - transform.position).normalized;
                                MoveAlongSurface(direction, runSpeed);
                                LookAt(playerTransform.position, turnSpeed);
                            }
                        }

                        if (!isAttacking)
                            StartNamedCoroutine("AttackSequence", AttackSequence());
                    }
                    break;

                case State.Flanking:
                    if (playerTransform != null)
                    {
                        MoveToFlankingPosition();
                        PlayMovementSounds();
                    }
                    break;

                case State.Ambush:
                    if (rb != null)
                        rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;

                case State.Charge:
                    if (playerTransform != null && isCharging)
                    {
                        ChargeAtTarget();
                    }
                    break;

                case State.Patrol:
                    Patrol();
                    break;

                case State.Idle:
                    if (rb != null)
                        rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    PlayRandomSounds();
                    break;

                case State.Retreating:
                    if (playerTransform != null)
                    {
                        RetreatFromTarget();
                    }
                    break;
            }
            if (isStrafing)
            {
                strafeTimer -= Time.deltaTime;
                if (strafeTimer <= 0f)
                {
                    isStrafing = false;
                }
            }
        }

        private void ChaseTarget()
        {
            Vector3 targetPos = predictedTargetPosition.sqrMagnitude > 0 ? predictedTargetPosition : playerTransform.position;

            float smoothTime = 0.18f;
            lastKnownTargetPosition = Vector3.Lerp(lastKnownTargetPosition, targetPos, smoothTime);

            Vector3 direction = (lastKnownTargetPosition - transform.position).normalized;

            float distanceToPlayer = Vector3.Distance(transform.position, playerTransform.position);
            float speed = runSpeed;

            if (isSneaking)
            {
                speed = sneakSpeed;
                direction = (direction + UnityEngine.Random.insideUnitSphere * 0.2f).normalized;
            }
            else if (distanceToPlayer < 4.5f)
            {
                speed = walkSpeed;
            }

            if (nearbyPack.Count > 0)
            {
                Vector3 separation = Vector3.zero;
                foreach (var antlion in nearbyPack)
                {
                    if (antlion == null) continue;
                    Vector3 diff = transform.position - antlion.transform.position;
                    if (diff.magnitude < 4f && diff.magnitude > 0f)
                    {
                        separation += diff.normalized / diff.magnitude;
                    }
                }
                direction = (direction + separation * 0.4f).normalized;
            }

            MoveAlongSurface(direction, speed);
            LookAt(lastKnownTargetPosition, turnSpeed);
        }

        private void MoveToFlankingPosition()
        {
            Vector3 direction = (flankingPosition - transform.position).normalized;
            MoveAlongSurface(direction, runSpeed * 0.9f);
            LookAt(flankingPosition, turnSpeed);
        }

        private void MoveAlongSurface(Vector3 direction, float speed)
        {
            Vector3 surfaceDirection = Vector3.ProjectOnPlane(direction, currentGroundNormal).normalized;

            float currentSpeed = isClimbing ? climbSpeed : speed;
            Vector3 movement = surfaceDirection * currentSpeed;

            rb.velocity = new Vector3(movement.x, rb.velocity.y + movement.y, movement.z);
        }

        private void ChargeAtTarget()
        {
            Vector3 direction = (lastKnownTargetPosition - transform.position).normalized;
            MoveAlongSurface(direction, chargeSpeed);
            LookAt(lastKnownTargetPosition, turnSpeed * 2f);
        }

        private void Patrol()
        {
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, currentGroundNormal).normalized;
            MoveAlongSurface(forward, walkSpeed);

            if (UnityEngine.Random.value < 0.015f)
            {
                transform.Rotate(currentGroundNormal, UnityEngine.Random.Range(-90f, 90f), Space.World);
            }
        }

        private void RetreatFromTarget()
        {
            if (playerTransform == null) return;

            Vector3 direction = (transform.position - playerTransform.position).normalized;
            MoveAlongSurface(direction, runSpeed * 0.8f);
            LookAt(transform.position + direction, turnSpeed);
        }

        private IEnumerator BurrowSequence()
        {
            while (!isGrounded)
            {
                yield return new WaitForSeconds(0.1f);
            }

            isBurrowAnimating = true;
            PlayAnim(ANIM_BURROW);
            PlaySound(burrowSounds);

            if (burrowEffect != null)
                burrowEffect.Play();

            burrowPosition = transform.position;
            Vector3 startPos = transform.position;
            Vector3 endPos = startPos - currentGroundNormal * burrowDepth;

            float duration = 1.5f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (rb != null)
                    rb.velocity = Vector3.zero;
                transform.position = Vector3.Lerp(startPos, endPos, t / duration);
                yield return null;
            }

            transform.position = endPos;
            SetBurrowedState(true);
            lastBurrowTime = Time.time;
            isBurrowAnimating = false;
        }

        private IEnumerator CombatBurrowSequence()
        {
            while (!isGrounded)
            {
                yield return new WaitForSeconds(0.1f);
            }

            isBurrowAnimating = true;
            PlayAnim(ANIM_BURROW);
            PlaySound(burrowSounds);
            lastCombatBurrowTime = Time.time;
            combatBurrowStartTime = Time.time;

            if (burrowEffect != null)
                burrowEffect.Play();

            burrowPosition = transform.position;
            Vector3 startPos = transform.position;
            Vector3 endPos = startPos - currentGroundNormal * burrowDepth;

            float duration = 0.8f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (rb != null)
                    rb.velocity = Vector3.zero;
                transform.position = Vector3.Lerp(startPos, endPos, t / duration);
                yield return null;
            }

            transform.position = endPos;
            SetBurrowedState(true);

            while (Time.time - combatBurrowStartTime < combatBurrowDuration)
            {
                if (playerTransform != null)
                {
                    Vector3 playerForward = playerTransform.forward;
                    Vector3 behindPlayer = playerTransform.position - playerForward * 4f;

                    RaycastHit hit;
                    if (Physics.Raycast(behindPlayer + Vector3.up * 5f, Vector3.down, out hit, 10f, groundLayer))
                    {
                        burrowPosition = hit.point;
                    }
                    else
                    {
                        burrowPosition = behindPlayer;
                    }
                }
                yield return new WaitForSeconds(0.5f);
            }

            isBurrowAnimating = false;
        }

        private IEnumerator EmergingSequence()
        {
            Vector3 emergencePosition = burrowPosition;

            if (previousState == State.CombatBurrowed && playerTransform != null)
            {
                Vector3 playerForward = playerTransform.forward;
                Vector3 behindPlayer = playerTransform.position - playerForward * 3f;

                RaycastHit hit;
                if (Physics.Raycast(behindPlayer + Vector3.up * 5f, Vector3.down, out hit, 10f, groundLayer))
                {
                    emergencePosition = hit.point;
                }
                else
                {
                    emergencePosition = behindPlayer;
                }
            }
            else if (playerTransform != null)
            {
                Vector3 playerVelocity = GTPlayer.Instance?.GetComponent<Rigidbody>()?.velocity ?? Vector3.zero;
                Vector3 emergenceOffset = -playerVelocity.normalized * 3f;
                emergencePosition = playerTransform.position + emergenceOffset;

                RaycastHit hit;
                if (Physics.Raycast(emergencePosition + Vector3.up * 5f, Vector3.down, out hit, 10f, groundLayer))
                {
                    emergencePosition = hit.point;
                }
            }

            if (emergeEffect != null)
                emergeEffect.Play();

            PlaySound(emergeSounds);
            PlayAnim(ANIM_EMERGE);

            float duration = previousState == State.CombatBurrowed ? 0.6f : 1.0f;
            Vector3 startPos = transform.position;
            Vector3 endPos = emergencePosition;

            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(startPos, endPos, Mathf.SmoothStep(0f, 1f, t / duration));
                yield return null;
            }

            transform.position = endPos;
            SetBurrowedState(false);

            if (previousState == State.CombatBurrowed)
            {
                ChangeState(State.Attack);
            }
            else
            {
                ChangeState(State.Hunt);
            }
        }

        private IEnumerator LeapSequence()
        {
            if (!canLeap || playerTransform == null) yield break;

            canLeap = false;
            PlayAnim_NOINTERUPT(ANIM_JUMP_START, 0.19f);
            yield return new WaitForSeconds(0.19f);

            PlayAnim(ANIM_LEAP);
            PlaySound(attackSounds);

            yield return new WaitForSeconds(0.15f);

            Vector3 targetPos = predictedTargetPosition.sqrMagnitude > 0 ? predictedTargetPosition : playerTransform.position;
            Vector3 leapVelocity = CalculateLeapTrajectory(targetPos);
            rb.velocity = leapVelocity;

            Vector3 leapDirectionFlat = (targetPos - transform.position);
            leapDirectionFlat.y = 0;
            if (leapDirectionFlat.sqrMagnitude > 0.01f)
            {
                Quaternion uprightRotation = Quaternion.LookRotation(leapDirectionFlat.normalized, currentGroundNormal);
                transform.rotation = uprightRotation;
            }
            lastLeapTime = Time.time;

            float leapStartTime = Time.time;
            bool huntReset = false;
            bool hasLeftGround = false;
            while (!huntReset)
            {
                RaycastHit hit;
                Vector3 origin = groundCheckPoint != null ? groundCheckPoint.position : transform.position;
                bool isOnGround = Physics.Raycast(origin, Vector3.down, out hit, groundCheckDistance + 0.5f, groundLayer);

                if (!hasLeftGround && !isOnGround)
                {
                    hasLeftGround = true;
                }

                if (hasLeftGround && isOnGround)
                {
                    huntReset = true;
                }
                else if (Time.time - leapStartTime > leapCooldown)
                {
                    huntReset = true;
                }
                yield return null;
            }

            PlayAnim_NOINTERUPT(ANIM_JUMP_STOP, 0.21f);
            yield return new WaitForSeconds(0.21f);

            canLeap = true;

            if (currentState == State.Leap)
                ChangeState(State.Hunt);
        }

        private Vector3 CalculateLeapTrajectory(Vector3 targetPosition)
        {
            Vector3 startPos = transform.position;
            Vector3 endPos = targetPosition;

            if (predictedTargetPosition.sqrMagnitude > 0)
            {
                endPos = predictedTargetPosition;
            }

            Vector3 displacement = endPos - startPos;
            Vector3 displacementXZ = new Vector3(displacement.x, 0, displacement.z);
            float distanceXZ = displacementXZ.magnitude;

            float gravity = Mathf.Abs(Physics.gravity.y);
            float heightDifference = endPos.y - startPos.y;

            float playerSpeed = playerVelocity.magnitude;
            float speedMultiplier = Mathf.Clamp(1f + (playerSpeed / 15f), 1f, 1.8f);
            float calculatedLeapHeight = Mathf.Max(distanceXZ * 0.35f * speedMultiplier, 2.2f);
            float safeLeapHeight = Mathf.Max(calculatedLeapHeight, 0.1f);

            float timeToApex = Mathf.Sqrt((2 * safeLeapHeight) / gravity);
            float descentHeight = Mathf.Max(safeLeapHeight - heightDifference, 0.1f);
            float timeFromApex = Mathf.Sqrt((2 * descentHeight) / gravity);

            float totalFlightTime = timeToApex + timeFromApex;
            if (totalFlightTime <= 0.01f || float.IsNaN(totalFlightTime))
                totalFlightTime = 0.8f;

            Vector3 velocityY = Vector3.up * Mathf.Sqrt(2 * gravity * safeLeapHeight);
            Vector3 velocityXZ = displacementXZ / totalFlightTime;

            Vector3 finalVelocity = velocityXZ + velocityY;

            if (float.IsNaN(finalVelocity.x) || float.IsNaN(finalVelocity.y) || float.IsNaN(finalVelocity.z))
            {
                Vector3 direction = displacementXZ.normalized;
                float fallbackMultiplier = Mathf.Clamp(distanceXZ / leapRange, 0.8f, 1.6f);
                finalVelocity = direction * leapForce * fallbackMultiplier;
                finalVelocity.y = calculatedLeapHeight * leapForce * 0.65f;
            }

            return finalVelocity;
        }

        private Coroutine possessedMove;

        protected internal override float PossessedAttackInterval => .1f;
        protected internal override bool PossessedMoveExternally => possessedMove != null && !canLeap;

        protected internal override void OnPossessed()
        {
            StopAllPossessedMoves();
            isCharging = isAttacking = false;
            currentAnim = "";
            playerTransform = null;
        }

        protected internal override void OnPossessionEnded()
        {
            StopAllPossessedMoves();
            playerTransform = null;
            currentAnim = "";
            ChangeState(State.Idle);
        }

        private void StopAllPossessedMoves()
        {
            if (possessedMove != null) StopCoroutine(possessedMove);
            possessedMove = null;
            isAttacking = false;
            canLeap = true;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || possessedMove != null || isBurrowed) return false;
            possessedMove = StartCoroutine(PossessedClaw(aim));
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            PossessedLeap(PossessionAimPoint(aim, leapRange));
            return true;
        }

        protected internal override bool TryPossessedJump(Vector3 direction) => PossessedLeap(transform.position + direction * leapRange * .6f);

        private bool PossessedLeap(Vector3 point)
        {
            if (possessedMove != null || isBurrowed || !canLeap || !rb) return false;
            possessedMove = StartCoroutine(PossessedLeapRoutine(point));
            return true;
        }

        private IEnumerator PossessedClaw(Vector3 aim)
        {
            isAttacking = true;
            currentAnim = "";
            PlayAnim($"attack{UnityEngine.Random.Range(1, 6)}");
            PlaySound(attackSounds);
            yield return new WaitForSeconds(0.25f);
            playerTransform = PossessionAimVictim(NpcPossession.Controls(this) ? PossessionAimDirection : aim, attackRange + 1f);
            DealDamageToTarget();
            yield return new WaitForSeconds(0.6f);
            isAttacking = false;
            possessedMove = null;
        }

        private IEnumerator PossessedLeapRoutine(Vector3 point)
        {
            canLeap = false;
            currentAnim = "";
            PlayAnim(ANIM_LEAP);
            PlaySound(attackSounds);
            predictedTargetPosition = Vector3.zero;
            rb.linearVelocity = CalculateLeapTrajectory(point);
            float started = Time.time;
            yield return new WaitForSeconds(0.25f);
            while (Time.time - started < leapCooldown && !Physics.Raycast(groundCheckPoint ? groundCheckPoint.position : transform.position,
                       Vector3.down, groundCheckDistance + 0.5f, groundLayer))
                yield return null;
            currentAnim = "";
            PlayAnim(ANIM_JUMP_STOP);
            canLeap = true;
            yield return new WaitForSeconds(0.21f);
            possessedMove = null;
        }

        private IEnumerator AttackSequence()
        {
            if (isAttacking) yield break;

            isAttacking = true;
            while (playerTransform != null &&
                   (transform.position - playerTransform.position).sqrMagnitude <= attackRangeSqr &&
                   currentState == State.Attack)
            {
                int animIdx = UnityEngine.Random.Range(1, 6); 
                string animName = $"attack{animIdx}";
                PlayAnim(animName);
                PlaySound(attackSounds);

                yield return new WaitForSeconds(0.25f);

                if ((transform.position - playerTransform.position).sqrMagnitude <= attackRangeSqr)
                {
                    DealDamageToTarget();
                }

                yield return new WaitForSeconds(0.6f);
            }
            isAttacking = false;

            if (currentState == State.Attack)
            {
                ChangeState(State.Hunt);
            }
        }

        private void DealDamageToTarget()
        {
            if (playerTransform == null) return;
            if (DamageWhilePossessed(playerTransform, clawDamage, GTHealth.DamageType.Slash)) return;

            if (playerTransform.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(clawDamage, GTHealth.DamageType.Slash, "Antlion");

                Vector3 knockback = (playerTransform.position - transform.position).normalized;
                knockback.y = 0.4f;
                GTHealth.Instance.DoLaunch(knockback * 10f);
            }
            else if (playerTransform.GetComponent<ClassicScientist>() != null)
            {
                var sci = playerTransform.GetComponent<ClassicScientist>();
                sci.TakeDamage(clawDamage, "Antlion");
            }
        }

        private void SetBurrowedState(bool burrowed)
        {
            isBurrowed = burrowed;

            if (bodyCollider != null)
                bodyCollider.enabled = !burrowed;

            if (!burrowed)
            {
                burrowPosition = transform.position;
            }
        }

        public void AttackTarget(Collision collision)
        {
            if (isCharging && collision.collider.transform.root == playerTransform)
            {
                GTHealth.Instance.Damage(chargeDamage, GTHealth.DamageType.Crush, "Antlion");
                Vector3 knockback = (collision.transform.position - transform.position).normalized;
                knockback.y = 0.6f;
                GTHealth.Instance.DoLaunch(knockback * 18f);

                isCharging = false;
                ChangeState(State.Retreating);
            }
        }

        public void AttackTarget(Transform collision)
        {
            if (isCharging && collision.root == playerTransform)
            {
                GTHealth.Instance.Damage(chargeDamage, GTHealth.DamageType.Slash, "Antlion");
                Vector3 knockback = (collision.transform.position - transform.position).normalized;
                knockback.y = 0.6f;
                GTHealth.Instance.DoLaunch(knockback * 18f);

                isCharging = false;
                ChangeState(State.Retreating);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsNetworkReplica) return;
            AttackTarget(collision);
        }

        public string currentAnim = "";
        public List<string> scheduledAnims = new List<string>();
        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName) && currentAnim != animName)
            {
                if(isPlayingNonOverridableAnimation)
                {
                    scheduledAnims.Add(animName);
                    return;
                }

                animator.CrossFade(animName, 0.15f);
                currentAnim = animName;
            }
        }

        private void PlayAnim_NOINTERUPT(string animName, float animLength)
        {
            if (animator == null || string.IsNullOrEmpty(animName) || isPlayingNonOverridableAnimation)
                return;

            animator.CrossFade(animName, 0.15f);
            isPlayingNonOverridableAnimation = true;

            float finalLength = animLength;

            if (animator.runtimeAnimatorController != null)
            {
                var clips = animator.runtimeAnimatorController.animationClips;
                for (int i = 0; i < clips.Length; i++)
                {
                    Log.Info($"Clip {i}: {clips[i].name} ({clips[i].length}s)");
                    if (clips[i].name == animName)
                    {
                        finalLength = clips[i].length;
                        Log.Info($"Found clip '{animName}' with length {finalLength}s");
                        break;
                    }
                }
            }

            this.DelayedAction(finalLength, () =>
            {
                isPlayingNonOverridableAnimation = false;
                if (scheduledAnims.Count > 0)
                {
                    string nextAnim = scheduledAnims[0];
                    scheduledAnims.RemoveAt(0);
                    PlayAnim(nextAnim);
                }
            });
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null) return;
            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null) audioSource.PlayOneShot(clip);
        }

        private void PlayMovementSounds()
        {
            if (Time.time - lastFootstepTime > 0.4f && rb.velocity.magnitude > 1f)
            {
                if (isClimbing && Time.time - lastClimbSoundTime > 0.6f)
                {
                    PlaySound(climbSounds);
                    lastClimbSoundTime = Time.time;
                }
                else
                {
                    PlaySound(footstepSounds);
                }
                lastFootstepTime = Time.time;
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 3f && UnityEngine.Random.value < 0.15f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim(ANIM_DEATH);
            PlaySound(deathSounds);

            if (bodyCollider != null) bodyCollider.enabled = false;
            if (rb != null) rb.isKinematic = true;

            if (isPlayingMusic && allAntlions.Count <= 1)
            {
                isPlayingMusic = false;
                MusicPlayer.StopMusic();
            }

            allAntlions.Remove(this);
            Destroy(gameObject, 5f);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (isBurrowed && damage > 8f)
            {
                ChangeState(State.Emerging);
            }

            foreach (var antlion in nearbyPack)
            {
                if (antlion != null && antlion.currentState == State.Idle)
                {
                    antlion.ChangeState(State.Hunt);
                }
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }
    }
}
