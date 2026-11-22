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
using static GPhys.Types.Objects.ClassicScientist;

namespace GPhys.Types.Objects
{
    public class ClassicBarneyCalhoun : GNPC
    {
        public override string NpcClass => "Friendly";
        public float walkSpeed = 1.5f;
        public float runSpeed = 3.5f;
        public float turnSpeed = 120f;
        public float detectionRange = 15f;
        public float loseTargetRange = 25f;
        public float followDistance = 3f;
        public float shootingRange = 20f;
        public float pistolDamage = 15f;
        public float shootCooldown = 1.7f;

        public AudioClip[] greetingSounds;
        public AudioClip[] idleTalkSounds;
        public AudioClip[] followSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] shootSounds;
        public AudioClip[] angrySounds;
        public AudioClip[] staySounds;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Transform shootOrigin;
        public LineRenderer muzzleFlash;
        public ParticleSystem muzzleEffect;

        public bool enableLogging = false;

        public bool enableVerboseLogging = false;

        private enum State
        {
            Idle,
            Patrol,
            Following,
            Combat,
            Investigating,
            Talking,
            Dead,
        }

        private State currentState = State.Idle;
        private Transform currentTarget;
        private Transform followTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;

        private bool gunDrawn = false;
        private bool canShoot = true;
        private bool isFollowing = false;
        private bool hasGreetedPlayer = false;
        private bool isAngry = false;
        private float lastShootTime;
        private float lastTalkTime;
        private float lastSoundTime;
        private float playerDamageDealt = 0f;
        private float patrolWaitTime = 0f;

        private bool isFollowToggled = false;
        private float lastFollowToggleTime = -100f;
        private float followToggleDebounce = 0.3f;

        private Vector3 lastPosition;
        private float stuckTimer = 0f;
        private float stuckThreshold = 3f;
        private float lastObstacleAvoidTime = 0f;

        private const string ANIM_IDLE = "idle";
        private const string ANIM_WALK = "walk";
        private const string ANIM_RUN = "run";
        private const string ANIM_DRAW_GUN = "draw";
        private const string ANIM_HOLSTER_GUN = "holster";
        private const string ANIM_SHOOT = "shoot";
        private const string ANIM_TALK = "idle";
        private const string ANIM_DEATH = "death";

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        private string instanceId;
        private float lastLogTime;
        private int framesSinceLastLog;

        protected override void Start()
        {
            instanceId = GetInstanceID().ToString();
            LogInfo("Starting BarneyCalhoun initialization", "INIT");

            isDangerous = false;
            maxHealth = 100f;
            base.Start();

            InitializeComponents();
            SetRandomPatrolTarget();
            individualTargetCheckTime =
                Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            lastPosition = transform.position;

            LogInfo(
                $"BarneyCalhoun initialized - Health: {maxHealth}, State: {currentState}",
                "INIT"
            );

            this.RagdollCounterpart = PrecacheAsset<GameObject>("ClassicBarneyCalhounRagdoll_P");
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = FindBone("Bip01 Pelvis", obj.transform)?.GetComponent<Rigidbody>();
                baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                FindBone("dc_barney_Reference").gameObject.SetActive(false); // Disable original model

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());

                Destroy(this.gameObject.GetComponent<Rigidbody>());
                Destroy(this.gameObject.GetComponent<CapsuleCollider>());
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

        private void InitializeComponents()
        {
            Debug.Assert(
                GTPlayer.Instance != null,
                "GTPlayer.Instance must be initialized before BarneyCalhoun"
            );
            Debug.Log(
                $"Initializing BarneyCalhoun - Instance ID: {instanceId}, Player: {GTPlayer.Instance.name}"
            );
            try
            {
                LogVerbose("Initializing components", "INIT");

                rb = GetComponent<Rigidbody>();
                if (rb == null)
                {
                    rb = gameObject.AddComponent<Rigidbody>();
                    LogWarning("Rigidbody component was missing, added automatically", "INIT");
                }

                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                {
                    audioSource = gameObject.AddComponent<AudioSource>();
                    LogWarning("AudioSource component was missing, added automatically", "INIT");
                }

                animator = GetComponentInChildren<Animator>();
                if (animator == null)
                    LogWarning("Animator not found in children", "INIT");

                if (shootOrigin == null)
                {
                    shootOrigin = findBone("PistolFetish");
                    if (shootOrigin == null)
                    {
                        GameObject shootOriginGO = new GameObject("ShootOrigin");
                        shootOriginGO.transform.SetParent(transform);
                        shootOriginGO.transform.localPosition = new Vector3(0.5f, 1.5f, 0.5f);
                        shootOrigin = shootOriginGO.transform;
                        LogWarning(
                            "Could not find PistolFetish bone, created fallback shootOrigin",
                            "INIT"
                        );
                    }
                    else
                        LogVerbose("Found PistolFetish bone for shootOrigin", "INIT");
                }

                if (muzzleFlash == null)
                {
                    var muzzleFlashBone = findBone("vfx_MuzzleFlash_02");
                    if (muzzleFlashBone != null)
                    {
                        muzzleFlash = muzzleFlashBone.gameObject.GetComponent<LineRenderer>();
                        muzzleEffect = muzzleFlashBone.gameObject.GetComponent<ParticleSystem>();
                        LogVerbose("Found muzzle flash components", "INIT");
                    }
                    else
                    {
                        LogWarning("Could not find vfx_MuzzleFlash_02 bone", "INIT");
                    }
                }
            }
            catch (Exception ex)
            {
                LogError($"Error during component initialization: {ex.Message}", "INIT");
            }
        }

        private Transform findBone(string name)
        {
            LogVerbose($"Searching for bone: {name}", "BONE_SEARCH");

            var stack = new Stack<Transform>();
            stack.Push(transform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name == name)
                {
                    LogVerbose($"Found bone: {name}", "BONE_SEARCH");
                    return current;
                }

                for (int i = 0; i < current.childCount; i++)
                {
                    stack.Push(current.GetChild(i));
                }
            }

            LogVerbose($"Bone not found: {name}", "BONE_SEARCH");
            return null;
        }

        private Transform[] findBones(string[] names)
        {
            LogVerbose($"Searching for multiple bones: {string.Join(", ", names)}", "BONE_SEARCH");

            List<Transform> foundBones = new List<Transform>();
            foreach (var name in names)
            {
                var bone = findBone(name);
                if (bone != null)
                    foundBones.Add(bone);
            }

            LogVerbose($"Found {foundBones.Count}/{names.Length} bones", "BONE_SEARCH");

            if (foundBones.Count > 0)
                return foundBones.ToArray();
            else
                return null;
        }

        protected override void Think()
        {
            if (isDead)
                return;

            framesSinceLastLog++;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                LogVerbose("Running individual target check", "THINK");
                DetectThreats();
                CheckForPlayer();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            UpdateState();
            HandleCurrentState();
            ProcessTalking();
            CheckStuckState();

            if (Time.time - lastLogTime > 5f)
            {
                LogVerbose(
                    $"Performance: {framesSinceLastLog} think calls in 5s, Current State: {currentState}",
                    "PERFORMANCE"
                );
                lastLogTime = Time.time;
                framesSinceLastLog = 0;
            }
        }

        private void CheckStuckState()
        {
            float distanceMoved = Vector3.Distance(transform.position, lastPosition);

            if (distanceMoved < 0.1f && rb != null && rb.velocity.magnitude > 0.1f)
            {
                stuckTimer += Time.deltaTime;
                if (stuckTimer > stuckThreshold)
                {
                    LogInfo("Barney appears stuck, resetting patrol target", "NAVIGATION");
                    SetRandomPatrolTarget();
                    stuckTimer = 0f;
                }
            }
            else
            {
                stuckTimer = 0f;
            }

            lastPosition = transform.position;
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval)
                return;

            sharedPotentialTargets.Clear();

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

                if (npc.IsDangerous && npc is not ClassicBarneyCalhoun and not Barney)
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void DetectThreats()
        {
            Transform bestThreat = null;
            float closestDistance = float.MaxValue;
            bool foundDangerousNPC = false;

            LogVerbose(
                $"Scanning {sharedPotentialTargets.Count} potential targets",
                "THREAT_DETECTION"
            );

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                bool isPlayer = target.root == GorillaTagger.Instance.transform.root;
                if (isPlayer && !isAngry)
                    continue;

                bool isDangerousNPC = false;
                if (!isPlayer)
                {
                    var npc = target.GetComponent<GNPC>();
                    if (npc != null && npc.IsDangerous && npc is not ClassicBarneyCalhoun and not Barney)
                    {
                        isDangerousNPC = true;
                        foundDangerousNPC = true;
                        LogVerbose($"Found dangerous NPC: {npc.name}", "THREAT_DETECTION");
                    }
                }

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance <= detectionRange && distance < closestDistance)
                {
                    if (CanSeeTarget(target))
                    {
                        if (isDangerousNPC || (!foundDangerousNPC && isAngry))
                        {
                            closestDistance = distance;
                            bestThreat = target;
                            LogVerbose(
                                $"New best threat: {target.name} at distance {distance:F2}",
                                "THREAT_DETECTION"
                            );
                        }
                    }
                }
            }

            if (foundDangerousNPC && bestThreat != null)
            {
                var npc = bestThreat.GetComponent<GNPC>();
                    if (npc != null && npc.IsDangerous && npc is not ClassicBarneyCalhoun and not Barney)
                {
                    if (currentTarget != bestThreat)
                    {
                        LogInfo($"Engaging dangerous NPC: {npc.name}", "COMBAT");
                        currentTarget = bestThreat;
                        lastKnownTargetPosition = bestThreat.position;
                        ChangeState(State.Combat);
                        PlaySound(attackSounds);
                        return;
                    }
                }
            }

            if (
                !foundDangerousNPC
                && bestThreat != null
                && (currentState != State.Combat || currentTarget != bestThreat)
            )
            {
                LogInfo($"Engaging target: {bestThreat.name} (angry: {isAngry})", "COMBAT");
                currentTarget = bestThreat;
                lastKnownTargetPosition = bestThreat.position;
                ChangeState(State.Combat);
                PlaySound(attackSounds);
            }
            else if (currentTarget != null)
            {
                float distanceToTarget = Vector3.Distance(
                    transform.position,
                    currentTarget.position
                );
                if (distanceToTarget > loseTargetRange)
                {
                    LogInfo(
                        $"Lost target: {currentTarget.name} (distance: {distanceToTarget:F2})",
                        "COMBAT"
                    );
                    currentTarget = null;
                    if (isFollowToggled)
                        ChangeState(State.Following);
                    else
                        ChangeState(State.Patrol);
                }
            }
        }

        private void CheckForPlayer()
        {
            if (GTPlayer.Instance == null)
            {
                LogWarning("GTPlayer.Instance is null", "PLAYER_CHECK");
                return;
            }

            if (
                ControllerInputPoller.instance.rightControllerPrimaryButton
                && Time.time - lastFollowToggleTime > followToggleDebounce
            )
            {
                isFollowToggled = !isFollowToggled;
                lastFollowToggleTime = Time.time;

                LogInfo($"Follow toggled: {isFollowToggled}", "PLAYER_INTERACTION");

                if (isFollowToggled)
                {
                    isFollowing = true;
                    followTarget = GlobalGorillaTransform;
                    if (currentState != State.Combat)
                        ChangeState(State.Following);
                    PlaySound(followSounds);
                }
                else
                {
                    isFollowing = false;
                    followTarget = null;
                    if (currentState != State.Combat)
                        ChangeState(State.Patrol);
                    PlaySound(staySounds);
                }
            }

            if (isAngry)
                return;

            float distanceToPlayer = Vector3.Distance(
                transform.position,
                GlobalGorillaTransform.position
            );

            if (distanceToPlayer <= detectionRange)
            {
                if (!hasGreetedPlayer && CanSeeTarget(GlobalGorillaTransform))
                {
                    LogInfo(
                        $"Greeting player at distance {distanceToPlayer:F2}",
                        "PLAYER_INTERACTION"
                    );
                    hasGreetedPlayer = true;
                    StartNamedCoroutine("GreetPlayer", GreetPlayer());
                }
            }
        }

        private void UpdateState()
        {
            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        ChangeState(State.Combat);
                    else if (isFollowToggled && followTarget != null)
                        ChangeState(State.Following);
                    else if (Time.time - lastTalkTime > 10f && UnityEngine.Random.value < 0.3f)
                        ChangeState(State.Patrol);
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        ChangeState(State.Combat);
                    else if (isFollowToggled && followTarget != null)
                        ChangeState(State.Following);
                    else if (Vector3.Distance(transform.position, patrolTarget) < 2f)
                    {
                        LogVerbose("Reached patrol target, switching to idle", "PATROL");
                        patrolWaitTime = Time.time + UnityEngine.Random.Range(2f, 5f);
                        ChangeState(State.Idle);
                    }
                    break;

                case State.Following:
                    if (currentTarget != null)
                        ChangeState(State.Combat);
                    else if (!isFollowToggled || followTarget == null)
                        ChangeState(State.Idle);
                    break;

                case State.Combat:
                    if (currentTarget == null)
                    {
                        LogInfo("No target in combat, switching states", "COMBAT");
                        if (isFollowToggled)
                            ChangeState(State.Following);
                        else
                            ChangeState(State.Patrol);
                    }
                    break;
            }
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            LogInfo($"State change: {currentState} -> {newState}", "STATE_CHANGE");
            State previousState = currentState;
            currentState = newState;

            switch (newState)
            {
                case State.Idle:
                    PlayAnimation(ANIM_IDLE);
                    if (gunDrawn && currentTarget == null)
                        StartNamedCoroutine("HolsterGun", HolsterGun());
                    break;

                case State.Patrol:
                    PlayAnimation(ANIM_WALK);
                    SetRandomPatrolTarget();
                    break;

                case State.Following:
                    PlayAnimation(ANIM_WALK);
                    break;

                case State.Combat:
                    if (!gunDrawn)
                        StartNamedCoroutine("DrawGun", DrawGun());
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

                case State.Following:
                    HandleFollowing();
                    break;

                case State.Combat:
                    HandleCombat();
                    break;
            }
        }

        private void HandleIdle()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (Time.time - lastSoundTime > 8f && UnityEngine.Random.value < 0.2f)
            {
                LogVerbose("Playing idle talk sounds", "AUDIO");
                PlaySound(idleTalkSounds);
                lastSoundTime = Time.time;
            }
        }

        private void HandlePatrol()
        {
            if (Vector3.Distance(transform.position, patrolTarget) > 1f)
            {
                MoveTowards(patrolTarget, walkSpeed);
                LookAtImproved(patrolTarget, turnSpeed);
            }
        }

        private void HandleFollowing()
        {
            if (followTarget == null)
            {
                LogWarning("Follow target is null while in Following state", "FOLLOWING");
                return;
            }

            float distanceToTarget = Vector3.Distance(transform.position, followTarget.position);
            LogVerbose($"Following target at distance: {distanceToTarget:F2}", "FOLLOWING");

            if (distanceToTarget > followDistance + 1f)
            {
                Vector3 targetPos = followTarget.position - followTarget.forward * followDistance;
                MoveTowards(
                    targetPos,
                    distanceToTarget > followDistance * 2f ? runSpeed : walkSpeed
                );
                LookAtImproved(targetPos, turnSpeed);
                PlayAnimation(distanceToTarget > followDistance * 2f ? ANIM_RUN : ANIM_WALK);
            }
            else if (distanceToTarget < followDistance - 0.5f)
            {
                Vector3 direction = (transform.position - followTarget.position).normalized;
                MoveTowards(transform.position + direction * 2f, walkSpeed * 0.5f);
            }
            else
            {
                if (rb != null)
                    rb.velocity = new Vector3(0, rb.velocity.y, 0);
                LookAtImproved(followTarget.position, turnSpeed);
                PlayAnimation(ANIM_IDLE);
            }
        }

        private void HandleCombat()
        {
            if (currentTarget == null)
            {
                LogWarning("Current target is null while in Combat state", "COMBAT");
                return;
            }

            float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);

            if (CanSeeTarget(currentTarget))
            {
                lastKnownTargetPosition = currentTarget.position;
            }

            LookAtImproved(lastKnownTargetPosition, turnSpeed * 1.5f);

            if (distanceToTarget > shootingRange)
            {
                LogVerbose($"Moving closer to target (distance: {distanceToTarget:F2})", "COMBAT");
                MoveTowards(lastKnownTargetPosition, runSpeed);
                PlayAnimation(ANIM_RUN);
            }
            else
            {
                if (rb != null)
                    rb.velocity = new Vector3(0, rb.velocity.y, 0);

                PlayAnimation(ANIM_IDLE);

                if (gunDrawn && CanSeeTarget(currentTarget))
                {
                    LogVerbose("Shooting at target", "COMBAT");
                    StartNamedCoroutine("ShootAtTarget", ShootAtTarget());
                }
            }
        }

        private void MoveTowards(Vector3 targetPosition, float speed)
        {
            if (rb == null)
            {
                LogError("Rigidbody is null in MoveTowards", "MOVEMENT");
                return;
            }

            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            if (DetectObstacle(direction))
            {
                direction = GetAvoidanceDirection(direction);
                LogVerbose("Obstacle detected, adjusting direction", "NAVIGATION");
            }

            Vector3 movement = direction * speed;
            rb.velocity = new Vector3(movement.x, rb.velocity.y, movement.z);
        }

        private bool DetectObstacle(Vector3 moveDirection)
        {
            float checkDistance = 2f;
            Vector3 rayStart = transform.position + Vector3.up * 0.5f;

            if (Physics.Raycast(rayStart, moveDirection, checkDistance, groundLayer))
            {
                return true;
            }

            Vector3 leftDir = Quaternion.Euler(0, -30, 0) * moveDirection;
            Vector3 rightDir = Quaternion.Euler(0, 30, 0) * moveDirection;

            if (
                Physics.Raycast(rayStart, leftDir, checkDistance * 0.8f, groundLayer)
                || Physics.Raycast(rayStart, rightDir, checkDistance * 0.8f, groundLayer)
            )
            {
                return true;
            }

            return false;
        }

        private Vector3 GetAvoidanceDirection(Vector3 originalDirection)
        {
            Vector3 rayStart = transform.position + Vector3.up * 0.5f;
            float checkDistance = 2f;

            Vector3 rightDir = Quaternion.Euler(0, 45, 0) * originalDirection;
            if (!Physics.Raycast(rayStart, rightDir, checkDistance, groundLayer))
            {
                lastObstacleAvoidTime = Time.time;
                return rightDir;
            }

            Vector3 leftDir = Quaternion.Euler(0, -45, 0) * originalDirection;
            if (!Physics.Raycast(rayStart, leftDir, checkDistance, groundLayer))
            {
                lastObstacleAvoidTime = Time.time;
                return leftDir;
            }

            Vector3 hardRightDir = Quaternion.Euler(0, 90, 0) * originalDirection;
            if (!Physics.Raycast(rayStart, hardRightDir, checkDistance, groundLayer))
            {
                lastObstacleAvoidTime = Time.time;
                return hardRightDir;
            }

            Vector3 hardLeftDir = Quaternion.Euler(0, -90, 0) * originalDirection;
            if (!Physics.Raycast(rayStart, hardLeftDir, checkDistance, groundLayer))
            {
                lastObstacleAvoidTime = Time.time;
                return hardLeftDir;
            }

            lastObstacleAvoidTime = Time.time;
            return -originalDirection;
        }

        private void LookAtImproved(Vector3 targetPosition, float turnSpeed)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                float angle = Quaternion.Angle(transform.rotation, targetRotation);

                float adjustedSpeed = turnSpeed;
                if (angle > 90f)
                    adjustedSpeed *= 2f;
                else if (angle > 45f)
                    adjustedSpeed *= 1.5f;

                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    adjustedSpeed * Time.deltaTime
                );
            }
        }

        private void SetRandomPatrolTarget()
        {
            Vector3 newTarget;
            int attempts = 0;

            do
            {
                Vector2 randomDirection = UnityEngine.Random.insideUnitCircle * 10f;
                newTarget =
                    transform.position + new Vector3(randomDirection.x, 0, randomDirection.y);
                attempts++;
            } while (Vector3.Distance(transform.position, newTarget) < 3f && attempts < 5);

            patrolTarget = newTarget;
            LogVerbose($"New patrol target set: {patrolTarget}", "PATROL");
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null)
            {
                LogVerbose("CanSeeTarget: target is null", "VISION");
                return false;
            }

            return true;
        }

        private IEnumerator DrawGun()
        {
            if (gunDrawn)
            {
                LogVerbose("Gun already drawn, skipping", "WEAPON");
                yield break;
            }

            LogInfo("Drawing gun", "WEAPON");
            PlayAnimation(ANIM_DRAW_GUN);
            yield return new WaitForSeconds(0.3f);
            gunDrawn = true;
            LogInfo("Gun drawn", "WEAPON");
        }

        private IEnumerator HolsterGun()
        {
            if (!gunDrawn)
            {
                LogVerbose("Gun already holstered, skipping", "WEAPON");
                yield break;
            }

            LogInfo("Holstering gun", "WEAPON");
            PlayAnimation(ANIM_HOLSTER_GUN);
            yield return new WaitForSeconds(0.3f);
            gunDrawn = false;
            LogInfo("Gun holstered", "WEAPON");
        }

        private IEnumerator ShootAtTarget()
        {
            if (currentTarget == null || !gunDrawn)
            {
                LogVerbose(
                    $"Cannot shoot - hasTarget: {currentTarget != null}, gunDrawn: {gunDrawn}",
                    "WEAPON"
                );
                yield break;
            }

            LogInfo($"Shooting at {currentTarget.name}", "WEAPON");

            PlayAnimation(ANIM_SHOOT);
            PlaySound(shootSounds);

            if (muzzleEffect != null)
                muzzleEffect.Play();

            if (muzzleFlash != null)
                StartNamedCoroutine("MuzzleFlash", ShowMuzzleFlash());

            if (shootOrigin == null)
            {
                LogError("ShootOrigin is null, cannot shoot", "WEAPON");
                yield break;
            }

            Vector3 shootDirection = (currentTarget.position - shootOrigin.position).normalized;
            RaycastHit hit;

            if (Physics.Raycast(shootOrigin.position, shootDirection, out hit, shootingRange))
            {
                LogVerbose($"Shot hit: {hit.transform.name}", "WEAPON");
                DecalSystem.CreateBulletHole(hit, shootDirection);
                if (hit.transform.root == currentTarget.root)
                {
                    LogInfo($"Shot hit target: {currentTarget.name}", "WEAPON");
                    DealDamageToTarget();
                }
            }
            else
            {
                LogVerbose("Shot missed - no hit", "WEAPON");
            }

            yield return new WaitForSeconds(0.1f);
        }

        private IEnumerator ShowMuzzleFlash()
        {
            if (muzzleFlash == null || shootOrigin == null)
            {
                LogVerbose("Muzzle flash or shootOrigin is null", "WEAPON");
                yield break;
            }

            muzzleFlash.enabled = true;
            muzzleFlash.SetPosition(0, shootOrigin.position);
            muzzleFlash.SetPosition(1, shootOrigin.position + shootOrigin.forward * 2f);

            yield return new WaitForSeconds(0.1f);
            muzzleFlash.enabled = false;
        }

        private void DealDamageToTarget()
        {
            if (currentTarget == null)
            {
                LogError("Current target is null when dealing damage", "WEAPON");
                return;
            }

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                LogInfo($"Dealing {pistolDamage} damage to player", "WEAPON");
                GTHealth.Instance.Damage(pistolDamage, GTHealth.DamageType.Bullet, "Barney Calhoun");
            }
            else if (currentTarget.TryGetComponent(out GNPC npc))
            {
                LogInfo($"Dealing {pistolDamage} damage to NPC: {npc.name}", "WEAPON");
                npc.TakeDamage(pistolDamage, "Barney Calhoun");
            }
            else
            {
                LogWarning($"Could not deal damage to target: {currentTarget.name}", "WEAPON");
            }
            BloodSystem.SplashBlood(currentTarget.transform.position);
        }

        private IEnumerator GreetPlayer()
        {
            LogInfo("Starting player greeting sequence", "PLAYER_INTERACTION");
            Vector3 oldTarget = patrolTarget;
            State oldState = currentState;

            ChangeState(State.Talking);
            LookAtImproved(GlobalGorillaTransform.position, turnSpeed);

            yield return new WaitForSeconds(0.5f);

            PlaySound(greetingSounds);
            PlayAnimation(ANIM_TALK);

            yield return new WaitForSeconds(2f);

            LogInfo("Ending player greeting sequence", "PLAYER_INTERACTION");
            patrolTarget = oldTarget;
            ChangeState(oldState);
        }

        private void ProcessTalking()
        {
            if (currentState != State.Combat && currentState != State.Talking)
            {
                if (Time.time - lastTalkTime > 15f && UnityEngine.Random.value < 0.1f)
                {
                    LogVerbose("Playing random idle talk", "AUDIO");
                    PlaySound(idleTalkSounds);
                    lastTalkTime = Time.time;
                }
            }
        }

        public void ToggleFollowing()
        {
            if (isAngry)
            {
                LogWarning("Cannot toggle following while angry", "PLAYER_INTERACTION");
                return;
            }

            isFollowToggled = !isFollowToggled;
            isFollowing = isFollowToggled;

            LogInfo($"Following toggled via method: {isFollowToggled}", "PLAYER_INTERACTION");

            if (isFollowToggled)
            {
                followTarget = GlobalGorillaTransform?.transform;
                PlaySound(followSounds);
                if (currentState != State.Combat)
                    ChangeState(State.Following);
            }
            else
            {
                followTarget = null;
                if (currentState != State.Combat)
                    ChangeState(State.Patrol);
                PlaySound(staySounds);
            }
        }

        public override void TakeDamage(float damage)
        {
            LogInfo(
                $"Taking {damage} damage (Health: {currentHealth} -> {currentHealth - damage})",
                "HEALTH"
            );

            if (GTPlayer.Instance != null)
            {
                float distanceToPlayer = Vector3.Distance(
                    transform.position,
                    GlobalGorillaTransform.position
                );
                if (distanceToPlayer < 10f)
                {
                    playerDamageDealt += damage;
                    LogInfo(
                        $"Player damage dealt: {playerDamageDealt} (distance: {distanceToPlayer:F2})",
                        "HEALTH"
                    );

                    if (playerDamageDealt > 20f && !isAngry)
                    {
                        LogInfo("Becoming angry due to player damage", "HEALTH");
                        BecomeAngry();
                    }
                    else if (!isAngry)
                    {
                        PlaySound(painSounds);
                    }
                }
            }

            PlaySound(painSounds);
            base.TakeDamage(damage);
        }

        private void BecomeAngry()
        {
            LogInfo("Becoming angry - targeting player", "BEHAVIOR");
            isAngry = true;
            isFollowing = false;
            isFollowToggled = false;
            followTarget = null;
            PlaySound(angrySounds);

            if (GTPlayer.Instance != null)
            {
                currentTarget = GlobalGorillaTransform;
                ChangeState(State.Combat);
            }
        }

        private string currentlyPlayingAnimation = "";

        private void PlayAnimation(string animationName)
        {
            if (animator != null)
            {
                if (
                    currentlyPlayingAnimation == ANIM_SHOOT
                    && animator.GetCurrentAnimatorStateInfo(0).IsName(ANIM_SHOOT)
                    && animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.3f
                )
                {
                    LogVerbose($"Not interrupting shoot animation {animationName}", "ANIMATION");
                    return;
                }

                if (
                    currentlyPlayingAnimation == animationName
                    && animator.GetCurrentAnimatorStateInfo(0).IsName(animationName)
                    && animationName != ANIM_SHOOT
                )
                {
                    LogVerbose(
                        $"Animation {animationName} is already playing, skipping",
                        "ANIMATION"
                    );
                    return;
                }

                LogVerbose($"Playing animation: {animationName}", "ANIMATION");

                float transitionTime = 0.2f;
                if (animationName == ANIM_SHOOT)
                    transitionTime = 0.05f;
                else if (animationName == ANIM_DRAW_GUN || animationName == ANIM_HOLSTER_GUN)
                    transitionTime = 0.1f;

                animator.CrossFade(animationName, transitionTime);
                currentlyPlayingAnimation = animationName;
            }
            else
            {
                LogWarning(
                    $"Cannot play animation {animationName} - animator is null",
                    "ANIMATION"
                );
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips != null && clips.Length > 0 && audioSource != null)
            {
                AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
                if (clip != null)
                {
                    LogVerbose($"Playing sound: {clip.name}", "AUDIO");
                    VRGUI.Instance.ShowCaptionsText(clip.name, Color.blue, clip.length);
                    audioSource.PlayOneShot(clip);
                }
                else
                {
                    LogWarning("Selected audio clip is null", "AUDIO");
                }
            }
            else
            {
                LogWarning(
                    $"Cannot play sound - clips: {clips?.Length ?? 0}, audioSource: {audioSource != null}",
                    "AUDIO"
                );
            }
        }

        protected override void OnDie()
        {
            LogInfo("Barney is dying", "HEALTH");
            currentState = State.Dead;
            PlayAnimation(ANIM_DEATH);
            PlaySound(deathSounds);

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            StopNamedCoroutine("DrawGun");
            StopNamedCoroutine("HolsterGun");
            StopNamedCoroutine("ShootAtTarget");
            StopNamedCoroutine("GreetPlayer");

            LogInfo("Barney will be destroyed in 5 seconds", "HEALTH");
            Destroy(gameObject, 5f);
        }

        protected override void HandleStateChange()
        { }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnTakeDamage(float damage)
        { }

        public bool IsFollowing => isFollowToggled;
        public bool IsAngry => isAngry;
        public bool HasGunDrawn => gunDrawn;

        private void LogInfo(string message, string category = "GENERAL")
        {
            if (!enableLogging)
                return;
            Debug.Log($"[BARNEY-{instanceId}] [{category}] {message}");
        }

        private void LogWarning(string message, string category = "GENERAL")
        {
            if (!enableLogging)
                return;
            Debug.LogWarning($"[BARNEY-{instanceId}] [{category}] {message}");
        }

        private void LogError(string message, string category = "GENERAL")
        {
            if (!enableLogging)
                return;
            Debug.LogError($"[BARNEY-{instanceId}] [{category}] {message}");
        }

        private void LogVerbose(string message, string category = "GENERAL")
        {
            if (!enableLogging || !enableVerboseLogging)
                return;
            Debug.Log($"[BARNEY-{instanceId}] [VERBOSE] [{category}] {message}");
        }
    }
}
