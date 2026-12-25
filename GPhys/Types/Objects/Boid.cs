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

using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class Boid : GNPC
    {
        public override string NpcClass => "Friendly";

        private enum State
        {
            Idle,
            Flying,
            Migrating,
            Flocking,
            Avoiding,
            Mating,
            Panicking,
            Dead,
        }

        private State currentState = State.Idle;

        public float normalFlySpeed = 8f;
        public float maxSpeed = 15f;
        public float accelerationRate = 10f;
        public float turnRate = 75f;
        public float goalSpeed = 8f;

        public float detectionRadius = 15f;
        public float separationRadius = 3f;
        public float cohesionRadius = 10f;
        public float alignmentRadius = 8f;
        public float obstacleAvoidanceDistance = 12f;
        public float maxRecruitRadius = 64f;
        public float leaderFollowDistance = 16f;
        public float tooCloseDistance = 6f;
        public float tooFarDistance = 36f;
        public float panicDistance = 100f;
        public float lethalCollisionSpeed = 20f;

        public float separationWeight = 2f;
        public float cohesionWeight = 1f;
        public float alignmentWeight = 1.5f;
        public float obstacleAvoidanceWeight = 3f;
        public float leaderFollowWeight = 2f;
        public float migrationWeight = 1f;
        public float panicWeight = 4f;

        public Vector3 migrationDirection = Vector3.forward;
        public float migrationSpeed = 6f;
        public float migrationVariance = 30f;
        public bool allowSingularMigration = true;

        public bool canMate = true;
        public float matingRadius = 5f;
        public float matingCooldown = 30f;
        public float gestationTime = 10f;
        public float matingUrge = 0f;
        public float matingUrgeThreshold = 80f;
        public float matingUrgeIncreaseRate = 9f;
        public int maxOffspring = 3;
        public float matingSuccessChance = 0.9f;
        public float maxMatingDistance = 20f;

        public bool enableLogging = false;
        public bool drawDebugRays = false;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] matingSounds;
        public AudioClip[] panicSounds;
        public AudioSource audioSource;
        public Animator animator;

        private static readonly List<Boid> tempBoids = new List<Boid>(32);
        private static readonly RaycastHit[] raycastResults = new RaycastHit[8];

        private Vector3 cachedPosition;
        private Vector3 cachedForward;
        private Vector3 cachedRight;
        private Vector3 cachedUp;
        private bool transformCacheValid;

        private float detectionRadiusSqr;
        private float separationRadiusSqr;
        private float cohesionRadiusSqr;
        private float alignmentRadiusSqr;
        private float maxRecruitRadiusSqr;
        private float tooCloseDistanceSqr;
        private float tooFarDistanceSqr;
        private float matingRadiusSqr;
        private float panicDistanceSqr;
        private float maxMatingDistanceSqr;

        private Boid squadLeader;
        private List<Boid> squadMembers = new List<Boid>();
        private List<Boid> nearbyBoids = new List<Boid>();
        private bool isTurning = false;
        private bool courseAdjust = false;
        private Vector3 referencePoint;
        private Vector3 adjustedVelocity;

        private Boid originalSquadLeader;
        private Vector3 lastSquadPosition;
        private float squadRejoinAttemptTime = 0f;
        private float squadRejoinInterval = 2f;

        private Vector3 velocity;
        private Vector3 targetVelocity;
        private bool pathBlocked = false;
        private float lastSoundTime = -100f;
        private float soundInterval = 3f;
        private float alertTime = -100f;
        private float nextFlockUpdateTime = 0f;
        private float flockUpdateInterval = 0.2f;
        private float lastBlockedTime = -100f;
        private float fakeBlockedTime = -100f;

        private float lastFlapTime = -100f;
        private float flapInterval = 1.5f;
        private bool isFlapping = false;
        private float flapDuration = 0.3f;
        private float glideThreshold = 0.7f;

        private Vector3 migrationTarget;
        private float nextMigrationUpdate = 0f;

        private Rigidbody rb;
        private Collider bodyCollider;

        private bool obstacleFront = false;
        private bool obstacleLeft = false;
        private bool obstacleRight = false;
        private bool obstacleDown = false;

        private float avoidanceTurnRate = 0f;
        private bool isAvoidanceTurning = false;

        private static List<Boid> allBoids = new List<Boid>();
        private static float globalFlockUpdateTime = -100f;
        private static float globalFlockUpdateInterval = 1f;

        private int updateGroup;
        private static int nextUpdateGroup = 0;
        private const int UPDATE_GROUPS = 4;

        private Vector3 tempVec1;
        private Vector3 tempVec2;
        private Vector3 tempVec3;

        private float lastMatingTime = -100f;
        private bool isPregnant = false;
        private float pregnancyStartTime = -100f;
        private Boid currentMate = null;
        private bool isMating = false;
        private float matingStartTime = -100f;
        private float matingDuration = 12f;
        private List<Boid> potentialMates = new List<Boid>();

        private bool isPanicking = false;
        private bool isDiving = false;
        private float lastPanicSoundTime = -100f;
        private float panicSoundInterval = 2f;
        private float diveSpeed = 25f;
        private float lastCollisionTime = -100f;

        protected override void Start()
        {
            maxHealth = 10f;
            isDangerous = false;
            base.Start();

            Initialize();
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void Initialize()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            rb.useGravity = false;
            rb.drag = 1f;
            rb.angularDrag = 5f;
            rb.mass = 2f;

            velocity = transform.forward * normalFlySpeed;
            targetVelocity = velocity;
            goalSpeed = normalFlySpeed;

            detectionRadiusSqr = detectionRadius * detectionRadius;
            separationRadiusSqr = separationRadius * separationRadius;
            cohesionRadiusSqr = cohesionRadius * cohesionRadius;
            alignmentRadiusSqr = alignmentRadius * alignmentRadius;
            maxRecruitRadiusSqr = maxRecruitRadius * maxRecruitRadius;
            tooCloseDistanceSqr = tooCloseDistance * tooCloseDistance;
            tooFarDistanceSqr = tooFarDistance * tooFarDistance;
            matingRadiusSqr = matingRadius * matingRadius;
            panicDistanceSqr = panicDistance * panicDistance;
            maxMatingDistanceSqr = maxMatingDistance * maxMatingDistance;

            updateGroup = nextUpdateGroup;
            nextUpdateGroup = (nextUpdateGroup + 1) % UPDATE_GROUPS;

            CleanupDeadBoids();
            allBoids.Add(this);

            SetupMigrationTarget();
            TryFormFlock();

            ChangeState(allowSingularMigration ? State.Migrating : State.Flying);

            matingUrge = Random.Range(0f, matingUrgeThreshold * 0.5f);

            LogDebug("Boid initialized");
        }

        private static void CleanupDeadBoids()
        {
            for (int i = allBoids.Count - 1; i >= 0; i--)
            {
                if (allBoids[i] == null || allBoids[i].isDead)
                {
                    allBoids.RemoveAt(i);
                }
            }
        }

        private void CacheTransformData()
        {
            if (!transformCacheValid)
            {
                cachedPosition = transform.position;
                cachedForward = transform.forward;
                cachedRight = transform.right;
                cachedUp = transform.up;
                transformCacheValid = true;
            }
        }

        private void SetupMigrationTarget()
        {
            tempVec1.Set(
                Random.Range(-migrationVariance, migrationVariance),
                Random.Range(-migrationVariance * 0.5f, migrationVariance * 0.5f),
                Random.Range(-migrationVariance, migrationVariance)
            );

            migrationTarget = cachedPosition + (migrationDirection * 100f) + tempVec1;
            nextMigrationUpdate = Time.time + Random.Range(5f, 15f);

            LogDebug($"Migration target set to: {migrationTarget}");
        }

        protected override void OnDestroy()
        {
            allBoids.Remove(this);
            if (InSquad())
            {
                if (squadLeader != null)
                {
                    squadLeader.SquadRemove(this);
                }
            }
            base.OnDestroy();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (IsNetworkReplica) return;
            if (isDead || Time.time - lastCollisionTime < 0.1f)
                return;
            lastCollisionTime = Time.time;

            float impactSpeed = rb.velocity.magnitude;

            if (impactSpeed >= lethalCollisionSpeed)
            {
                LogDebug($"Lethal collision! Speed: {impactSpeed}, killing boid");
                TakeDamage(maxHealth * 10f);
                return;
            }

            if (((1 << collision.gameObject.layer) & groundLayer) != 0)
            {
                LogDebug($"Wall collision at speed: {impactSpeed}");
            }
        }

        protected override void Think()
        {
            if (rb == null)
                rb = GetComponent<Rigidbody>();

            if (isDead)
                return;

            transformCacheValid = false;
            CacheTransformData();

            if (Time.frameCount % UPDATE_GROUPS == updateGroup)
            {
                ScanForObstacles();
                UpdateFlockData();
            }

            UpdateMatingUrge();
            UpdatePregnancy();
            UpdatePanicBehavior();
            TryRejoinOriginalSquad();
            UpdateBoidBehavior();
            HandleCurrentState();
            UpdateMovement();
            UpdateFlightAnimation();
            PlayRandomSounds();
        }

        private void UpdateMatingUrge()
        {
            if (!canMate || isPregnant || isDead)
                return;

            matingUrge += matingUrgeIncreaseRate * Time.deltaTime;

            if (matingUrge > matingUrgeThreshold * 2f)
                matingUrge = matingUrgeThreshold * 2f;
        }

        private void UpdatePregnancy()
        {
            if (!isPregnant)
                return;

            if (Time.time - pregnancyStartTime >= gestationTime)
            {
                SpawnOffspring();
                isPregnant = false;
                pregnancyStartTime = -100f;
                matingUrge = 0f;
                lastMatingTime = Time.time;
                LogDebug("Pregnancy completed, offspring spawned");
            }
        }

        private void SpawnOffspring()
        {
            int offspring = Random.Range(1, maxOffspring + 1);
            Plugin.Instance.SpawnBoids(
                this.transform.position,
                this.transform.rotation,
                offspring,
                true
            );
        }

        private void UpdatePanicBehavior()
        {
            if (!InSquad() || squadLeader == null || squadLeader.isDead)
            {
                if (isPanicking)
                {
                    isPanicking = false;
                    isDiving = false;
                    LogDebug("No longer panicking - no squad leader");
                }
                return;
            }

            tempVec1 = squadLeader.cachedPosition - cachedPosition;
            float distanceSqr = tempVec1.sqrMagnitude;

            bool shouldPanic = distanceSqr > panicDistanceSqr;

            if (shouldPanic && !isPanicking)
            {
                isPanicking = true;
                ChangeState(State.Panicking);
                LogDebug($"Started panicking! Distance to leader: {Mathf.Sqrt(distanceSqr)}");

                if (Time.time - lastPanicSoundTime > panicSoundInterval)
                {
                    PlaySound(panicSounds);
                    lastPanicSoundTime = Time.time;
                }
            }
            else if (!shouldPanic && isPanicking)
            {
                isPanicking = false;
                isDiving = false;
                ChangeState(State.Flocking);
                LogDebug("Stopped panicking - caught up to squad");
            }
        }

        private void TryRejoinOriginalSquad()
        {
            if (
                InSquad()
                || isMating
                || originalSquadLeader == null
                || Time.time < squadRejoinAttemptTime
            )
                return;

            squadRejoinAttemptTime = Time.time + squadRejoinInterval;

            if (originalSquadLeader.isDead || !originalSquadLeader.IsLeader())
            {
                originalSquadLeader = null;
                return;
            }

            tempVec1 = originalSquadLeader.cachedPosition - cachedPosition;
            float distanceToOriginalSquad = tempVec1.sqrMagnitude;

            if (distanceToOriginalSquad <= maxRecruitRadiusSqr * 2f)
            {
                originalSquadLeader.SquadAdd(this);
                if (InSquad())
                {
                    LogDebug(
                        $"Rejoined original squad with {squadLeader.squadMembers.Count} members"
                    );
                    originalSquadLeader = null;
                }
            }
        }

        private void FindPotentialMates()
        {
            potentialMates.Clear();

            if (
                !canMate
                || isPregnant
                || isMating
                || Time.time - lastMatingTime < matingCooldown
                || matingUrge < matingUrgeThreshold
            )
                return;

            int boidCount = allBoids.Count;
            for (int i = 0; i < boidCount; i++)
            {
                var boid = allBoids[i];
                if (
                    boid == null
                    || boid == this
                    || boid.isDead
                    || !boid.canMate
                    || boid.isPregnant
                    || boid.isMating
                    || Time.time - boid.lastMatingTime < boid.matingCooldown
                    || boid.matingUrge < boid.matingUrgeThreshold
                )
                    continue;

                tempVec1 = boid.cachedPosition - cachedPosition;
                float distanceSqr = tempVec1.sqrMagnitude;

                if (distanceSqr <= matingRadiusSqr && distanceSqr <= maxMatingDistanceSqr)
                {
                    potentialMates.Add(boid);
                }
            }

            if (
                potentialMates.Count > 0
                && currentState != State.Mating
                && matingUrge >= matingUrgeThreshold * 1.2f
            )
            {
                if (InSquad() && squadLeader != null)
                {
                    originalSquadLeader = squadLeader;
                    lastSquadPosition = squadLeader.cachedPosition;
                }

                ChangeState(State.Mating);
                LogDebug($"Found {potentialMates.Count} potential mates");
            }
        }

        private void UpdateMatingBehavior()
        {
            if (currentMate == null || currentMate.isDead || !currentMate.canMate)
            {
                if (potentialMates.Count > 0)
                {
                    currentMate = potentialMates[Random.Range(0, potentialMates.Count)];
                    if (currentMate.currentMate == null)
                    {
                        currentMate.currentMate = this;
                        currentMate.ChangeState(State.Mating);
                        isMating = true;
                        currentMate.isMating = true;
                        matingStartTime = Time.time;
                        currentMate.matingStartTime = Time.time;

                        PlaySound(matingSounds);
                        if (currentMate.audioSource != null)
                            currentMate.PlaySound(currentMate.matingSounds);

                        LogDebug($"Started mating with {currentMate.name}");
                    }
                    else
                    {
                        currentMate = null;
                    }
                }
                else
                {
                    EndMating();
                    return;
                }
            }

            if (currentMate != null && isMating)
            {
                tempVec1 = currentMate.cachedPosition - cachedPosition;
                float distanceToMate = tempVec1.magnitude;

                if (distanceToMate > matingRadius * 0.5f)
                {
                    targetVelocity = tempVec1.normalized * (normalFlySpeed * 0.7f);
                }
                else
                {
                    targetVelocity = Vector3.zero;

                    if (Time.time - matingStartTime >= matingDuration)
                    {
                        AttemptReproduction();
                    }
                }
            }
        }

        private void AttemptReproduction()
        {
            if (currentMate == null || !isMating)
                return;

            bool success = Random.value < matingSuccessChance;

            if (success)
            {
                Boid pregnantBoid = Random.value < 0.5f ? this : currentMate;
                pregnantBoid.isPregnant = true;
                pregnantBoid.pregnancyStartTime = Time.time;

                LogDebug($"Mating successful! {pregnantBoid.name} is now pregnant");
            }
            else
            {
                LogDebug("Mating unsuccessful");
            }

            EndMating();
            if (currentMate != null)
                currentMate.EndMating();
        }

        private void EndMating()
        {
            isMating = false;
            lastMatingTime = Time.time;
            matingStartTime = -100f;

            if (currentMate != null)
            {
                currentMate.currentMate = null;
                currentMate = null;
            }

            matingUrge *= 0.3f;

            if (
                originalSquadLeader != null
                && !originalSquadLeader.isDead
                && originalSquadLeader.IsLeader()
            )
            {
                tempVec1 = originalSquadLeader.cachedPosition - cachedPosition;
                if (tempVec1.sqrMagnitude <= maxRecruitRadiusSqr * 1.5f)
                {
                    originalSquadLeader.SquadAdd(this);
                    if (InSquad())
                    {
                        originalSquadLeader = null;
                        ChangeState(State.Flocking);
                        LogDebug("Rejoined original squad after mating");
                        return;
                    }
                }
            }

            if (nearbyBoids.Count > 0)
            {
                TryFormFlock();
                if (InSquad())
                {
                    ChangeState(State.Flocking);
                    LogDebug("Joined new squad after mating");
                    return;
                }
            }

            if (allowSingularMigration)
            {
                ChangeState(State.Migrating);
            }
            else
            {
                ChangeState(State.Flying);
            }

            LogDebug("Ended mating");
        }

        public LineRenderer[] debugLineRenderers;

        private void ScanForObstacles()
        {
            float checkDistance = obstacleAvoidanceDistance;
            Vector3 down = -cachedUp;

            obstacleFront = false;
            obstacleLeft = false;
            obstacleRight = false;
            obstacleDown = false;

            int hitCount = Physics.RaycastNonAlloc(
                cachedPosition,
                cachedForward,
                raycastResults,
                checkDistance,
                groundLayer
            );
            if (hitCount > 0)
            {
                obstacleFront = true;
                LogDebug($"Front obstacle detected at distance: {raycastResults[0].distance}");
            }

            hitCount = Physics.RaycastNonAlloc(
                cachedPosition,
                -cachedRight,
                raycastResults,
                checkDistance,
                groundLayer
            );
            if (hitCount > 0)
            {
                obstacleLeft = true;
                LogDebug($"Left obstacle detected at distance: {raycastResults[0].distance}");
            }

            hitCount = Physics.RaycastNonAlloc(
                cachedPosition,
                cachedRight,
                raycastResults,
                checkDistance,
                groundLayer
            );
            if (hitCount > 0)
            {
                obstacleRight = true;
                LogDebug($"Right obstacle detected at distance: {raycastResults[0].distance}");
            }

            tempVec1 = cachedPosition + cachedRight * 1.2f;
            hitCount = Physics.RaycastNonAlloc(
                tempVec1,
                cachedForward,
                raycastResults,
                checkDistance,
                groundLayer
            );
            if (hitCount > 0)
            {
                obstacleRight = true;
                LogDebug($"Extended right obstacle detected");
            }

            tempVec1 = cachedPosition - cachedRight * 1.2f;
            hitCount = Physics.RaycastNonAlloc(
                tempVec1,
                cachedForward,
                raycastResults,
                checkDistance,
                groundLayer
            );
            if (hitCount > 0)
            {
                obstacleLeft = true;
                LogDebug($"Extended left obstacle detected");
            }

            hitCount = Physics.RaycastNonAlloc(
                cachedPosition,
                down,
                raycastResults,
                2f,
                groundLayer
            );
            if (hitCount > 0)
            {
                obstacleDown = true;
                LogDebug($"Ground obstacle detected at distance: {raycastResults[0].distance}");
            }

            if (drawDebugRays)
            {
                if (debugLineRenderers == null || debugLineRenderers.Length < 4)
                {
                    debugLineRenderers = new LineRenderer[4];

                    debugLineRenderers[0] = CreateDebugLineRenderer("FrontRay", Color.red);
                    debugLineRenderers[1] = CreateDebugLineRenderer("LeftRay", Color.green);
                    debugLineRenderers[2] = CreateDebugLineRenderer("RightRay", Color.blue);
                    debugLineRenderers[3] = CreateDebugLineRenderer("DownRay", Color.yellow);
                }
                else
                {
                    // do raycasts and update line renderers
                    debugLineRenderers[0].SetPosition(0, cachedPosition);
                    debugLineRenderers[0].SetPosition(1, cachedPosition + cachedForward * checkDistance);
                    debugLineRenderers[1].SetPosition(0, cachedPosition);
                    debugLineRenderers[1].SetPosition(1, cachedPosition - cachedRight * checkDistance);
                    debugLineRenderers[2].SetPosition(0, cachedPosition);
                    debugLineRenderers[2].SetPosition(1, cachedPosition + cachedRight * checkDistance);
                    debugLineRenderers[3].SetPosition(0, cachedPosition);
                    debugLineRenderers[3].SetPosition(1, cachedPosition - cachedUp * 2f);
                }
            }
        }

        public LineRenderer CreateDebugLineRenderer(string name, Color color)
        {
            GameObject lineObj = new GameObject(name);
            lineObj.transform.parent = this.transform;
            LineRenderer lr = lineObj.AddComponent<LineRenderer>();
            lr.startWidth = 0.1f;
            lr.endWidth = 0.1f;
            lr.material = new Material(Shader.Find("GUI/Text Shader"));
            lr.material.color = color;
            return lr;
        }

        private bool IsPathBlocked()
        {
            if (Time.time < fakeBlockedTime)
            {
                pathBlocked = true;
                lastBlockedTime = Time.time;
                LogDebug("Path blocked by fake block timer");
                return true;
            }

            bool blocked = obstacleFront || obstacleLeft || obstacleRight;

            if (blocked)
            {
                lastBlockedTime = Time.time;
                pathBlocked = true;
                LogDebug("Path blocked by obstacles");
            }
            else
            {
                pathBlocked = false;
                if (Time.time - lastBlockedTime > 6f)
                {
                    fakeBlockedTime = Time.time + Random.Range(1f, 3f);
                    LogDebug("Setting fake block timer");
                }
            }

            return blocked;
        }

        private Vector3 CalculateObstacleAvoidance()
        {
            bool needsAvoidance = IsPathBlocked();

            if (!needsAvoidance)
            {
                isAvoidanceTurning = false;
                avoidanceTurnRate = 0f;
                return Vector3.zero;
            }

            LogDebug("Calculating obstacle avoidance");

            if (!isAvoidanceTurning)
            {
                float rightClearance = GetClearanceInDirection(cachedRight);
                float leftClearance = GetClearanceInDirection(-cachedRight);

                LogDebug($"Clearance - Right: {rightClearance}, Left: {leftClearance}");

                if (rightClearance > leftClearance)
                {
                    avoidanceTurnRate = -turnRate;
                    LogDebug("Choosing to turn right");
                }
                else if (leftClearance > rightClearance)
                {
                    avoidanceTurnRate = turnRate;
                    LogDebug("Choosing to turn left");
                }
                else
                {
                    avoidanceTurnRate = Random.Range(0, 2) == 0 ? turnRate : -turnRate;
                    LogDebug(
                        $"Equal clearance, random turn: {(avoidanceTurnRate > 0 ? "left" : "right")}"
                    );
                }

                isAvoidanceTurning = true;
            }

            float turnDirection = avoidanceTurnRate > 0 ? 1f : -1f;
            tempVec1 = (-cachedRight * turnDirection + cachedForward).normalized;

            LogDebug($"Avoidance direction: {tempVec1}");
            return tempVec1 * normalFlySpeed;
        }

        private float GetClearanceInDirection(Vector3 direction)
        {
            int hitCount = Physics.RaycastNonAlloc(
                cachedPosition,
                direction,
                raycastResults,
                obstacleAvoidanceDistance,
                groundLayer
            );
            if (hitCount > 0)
            {
                return raycastResults[0].distance;
            }
            return obstacleAvoidanceDistance;
        }

        private void UpdateFlockData()
        {
            if (Time.time < nextFlockUpdateTime)
                return;
            nextFlockUpdateTime = Time.time + flockUpdateInterval;

            if (Time.time - globalFlockUpdateTime > globalFlockUpdateInterval)
            {
                UpdateGlobalFlockData();
                globalFlockUpdateTime = Time.time;
            }

            nearbyBoids.Clear();

            int boidCount = allBoids.Count;
            for (int i = 0; i < boidCount; i++)
            {
                var boid = allBoids[i];
                if (boid == null || boid == this || boid.isDead)
                    continue;

                tempVec1 = boid.cachedPosition - cachedPosition;
                float distanceSqr = tempVec1.sqrMagnitude;
                if (distanceSqr <= detectionRadiusSqr)
                {
                    nearbyBoids.Add(boid);
                }
            }

            FindPotentialMates();

            LogDebug($"Found {nearbyBoids.Count} nearby boids");
        }

        private void UpdateGlobalFlockData()
        {
            CleanupDeadBoids();

            int boidCount = allBoids.Count;
            for (int i = 0; i < boidCount; i++)
            {
                var boid = allBoids[i];
                if ((boid.squadLeader == null || boid.squadLeader.isDead) && !boid.isDead)
                {
                    boid.TryFormFlock();
                }
            }
        }

        private void TryFormFlock()
        {
            if (InSquad() || currentState == State.Mating)
                return;

            int boidCount = allBoids.Count;
            for (int i = 0; i < boidCount; i++)
            {
                var boid = allBoids[i];
                if (
                    boid == this
                    || boid == null
                    || boid.isDead
                    || !boid.InSquad()
                    || boid.currentState == State.Mating
                )
                    continue;

                tempVec1 = boid.cachedPosition - cachedPosition;
                float distanceSqr = tempVec1.sqrMagnitude;
                if (distanceSqr <= maxRecruitRadiusSqr && boid.squadLeader.IsLeader())
                {
                    boid.squadLeader.SquadAdd(this);
                    LogDebug(
                        $"Joined existing flock with {boid.squadLeader.squadMembers.Count} members"
                    );
                    ChangeState(State.Flocking);
                    return;
                }
            }

            squadLeader = this;
            squadMembers.Clear();
            squadMembers.Add(this);

            for (int i = 0; i < boidCount; i++)
            {
                var boid = allBoids[i];
                if (
                    boid == this
                    || boid == null
                    || boid.isDead
                    || boid.currentState == State.Mating
                )
                    continue;

                tempVec1 = boid.cachedPosition - cachedPosition;
                float distanceSqr = tempVec1.sqrMagnitude;
                if (distanceSqr <= maxRecruitRadiusSqr)
                {
                    if (boid.InSquad())
                    {
                        if (boid.squadLeader.IsLeader() && boid.squadLeader != this)
                        {
                            MergeSquads(boid.squadLeader);
                        }
                    }
                    else
                    {
                        SquadAdd(boid);
                        boid.ChangeState(State.Flocking);
                    }
                    LogDebug($"Recruited boid at distance: {Mathf.Sqrt(distanceSqr)}");
                }
            }

            if (squadMembers.Count > 1)
            {
                LogDebug($"Formed flock with {squadMembers.Count} members");
                ChangeState(State.Flocking);
            }
        }

        private void MergeSquads(Boid otherLeader)
        {
            if (otherLeader == null || otherLeader == this || !otherLeader.IsLeader())
                return;

            LogDebug(
                $"Merging squad of {otherLeader.squadMembers.Count} into squad of {squadMembers.Count}"
            );

            var otherMembers = new List<Boid>(otherLeader.squadMembers);
            for (int i = 0; i < otherMembers.Count; i++)
            {
                var member = otherMembers[i];
                if (member != null && !member.isDead)
                {
                    squadMembers.Add(member);
                    member.squadLeader = this;
                    member.ChangeState(State.Flocking);
                }
            }

            otherLeader.squadMembers.Clear();
            otherLeader.squadLeader = null;

            LogDebug($"Merged squad now has {squadMembers.Count} members");
        }

        private bool IsLeader()
        {
            return squadLeader == this;
        }

        private bool InSquad()
        {
            return squadLeader != null;
        }

        private int SquadCount()
        {
            if (!InSquad())
                return 0;
            return squadLeader.squadMembers.Count;
        }

        private void SquadAdd(Boid pAdd)
        {
            if (pAdd == null || pAdd.InSquad() || !IsLeader())
                return;

            squadMembers.Add(pAdd);
            pAdd.squadLeader = this;

            if (pAdd.currentState != State.Mating)
            {
                pAdd.ChangeState(State.Flocking);
            }
        }

        private void SquadRemove(Boid pRemove)
        {
            if (pRemove == null || !IsLeader() || pRemove.squadLeader != this)
                return;

            if (!pRemove.isDead)
            {
                LogDebug("Attempted to remove living boid from squad - denied");
                return;
            }

            squadMembers.Remove(pRemove);
            pRemove.SquadUnlink();

            if (squadMembers.Count <= 1)
            {
                SquadDisband();
            }
            else if (pRemove == this)
            {
                Boid newLeader = squadMembers[0];
                newLeader.squadLeader = newLeader;
                newLeader.squadMembers.Clear();
                newLeader.squadMembers.AddRange(squadMembers);

                for (int i = 0; i < newLeader.squadMembers.Count; i++)
                {
                    newLeader.squadMembers[i].squadLeader = newLeader;
                }

                this.SquadUnlink();
            }
        }

        private void SquadUnlink()
        {
            squadLeader = null;
            squadMembers.Clear();
        }

        private void SquadDisband()
        {
            if (!InSquad())
                return;

            for (int i = 0; i < squadLeader.squadMembers.Count; i++)
            {
                squadLeader.squadMembers[i].SquadUnlink();
            }
        }

        private void ApplyFlockingForces()
        {
            if (!InSquad() || squadLeader == null)
                return;

            Vector3 separation = CalculateSeparation();
            Vector3 cohesion = CalculateCohesion();
            Vector3 alignment = CalculateAlignment();

            Vector3 flockingForce =
                separation * separationWeight
                + cohesion * cohesionWeight
                + alignment * alignmentWeight;

            targetVelocity = Vector3.Lerp(
                targetVelocity,
                targetVelocity + flockingForce,
                Time.deltaTime * 2f
            );
        }

        private Vector3 CalculateSeparation()
        {
            Vector3 separationForce = Vector3.zero;
            int count = 0;

            for (int i = 0; i < squadLeader.squadMembers.Count; i++)
            {
                var boid = squadLeader.squadMembers[i];
                if (boid == this || boid == null || boid.isDead)
                    continue;

                tempVec1 = cachedPosition - boid.cachedPosition;
                float distanceSqr = tempVec1.sqrMagnitude;

                if (distanceSqr < separationRadiusSqr && distanceSqr > 0)
                {
                    tempVec1 = tempVec1.normalized / Mathf.Sqrt(distanceSqr);
                    separationForce += tempVec1;
                    count++;
                }
            }

            if (count > 0)
            {
                separationForce /= count;
                separationForce = separationForce.normalized * normalFlySpeed;
            }

            return separationForce;
        }

        private Vector3 CalculateCohesion()
        {
            Vector3 centerOfMass = Vector3.zero;
            int count = 0;

            for (int i = 0; i < squadLeader.squadMembers.Count; i++)
            {
                var boid = squadLeader.squadMembers[i];
                if (boid == this || boid == null || boid.isDead)
                    continue;

                tempVec1 = boid.cachedPosition - cachedPosition;
                float distanceSqr = tempVec1.sqrMagnitude;

                if (distanceSqr <= cohesionRadiusSqr)
                {
                    centerOfMass += boid.cachedPosition;
                    count++;
                }
            }

            if (count > 0)
            {
                centerOfMass /= count;
                tempVec1 = (centerOfMass - cachedPosition).normalized * normalFlySpeed;
                return tempVec1;
            }

            return Vector3.zero;
        }

        private Vector3 CalculateAlignment()
        {
            Vector3 averageVelocity = Vector3.zero;
            int count = 0;

            for (int i = 0; i < squadLeader.squadMembers.Count; i++)
            {
                var boid = squadLeader.squadMembers[i];
                if (boid == this || boid == null || boid.isDead)
                    continue;

                tempVec1 = boid.cachedPosition - cachedPosition;
                float distanceSqr = tempVec1.sqrMagnitude;

                if (distanceSqr <= alignmentRadiusSqr)
                {
                    averageVelocity += boid.velocity;
                    count++;
                }
            }

            if (count > 0)
            {
                averageVelocity /= count;
                return averageVelocity.normalized * normalFlySpeed;
            }

            return Vector3.zero;
        }

        private Vector3 CalculatePanicBehavior()
        {
            if (!isPanicking || squadLeader == null)
                return Vector3.zero;

            tempVec1 = squadLeader.cachedPosition - cachedPosition;
            Vector3 directionToLeader = tempVec1.normalized;

            if (!isDiving && Random.value < 0.3f)
            {
                isDiving = true;
                LogDebug("Started panic dive");
            }

            Vector3 panicDirection = directionToLeader;
            if (isDiving)
            {
                panicDirection += Vector3.down * 0.5f;
                panicDirection = panicDirection.normalized;
            }

            return panicDirection * diveSpeed;
        }

        private void UpdateBoidBehavior()
        {
            Vector3 obstacleAvoidance = CalculateObstacleAvoidance();

            if (obstacleAvoidance != Vector3.zero)
            {
                targetVelocity = obstacleAvoidance;
                LogDebug("Using obstacle avoidance as primary behavior");
                return;
            }

            if (currentState == State.Panicking)
            {
                Vector3 panicBehavior = CalculatePanicBehavior();
                if (panicBehavior != Vector3.zero)
                {
                    targetVelocity = panicBehavior;
                    LogDebug("Using panic behavior");
                    return;
                }
            }

            if (currentState == State.Mating)
            {
                UpdateMatingBehavior();
                return;
            }

            if (InSquad())
            {
                if (IsLeader())
                {
                    UpdateLeaderBehavior();
                }
                else
                {
                    UpdateFollowerBehavior();
                }

                if (currentState != State.Mating && currentState != State.Panicking)
                {
                    ApplyFlockingForces();
                }
            }
            else
            {
                switch (currentState)
                {
                    case State.Migrating:
                        UpdateMigrationBehavior();
                        break;

                    default:
                        targetVelocity = cachedForward * normalFlySpeed;
                        break;
                }
            }
        }

        private void UpdateLeaderBehavior()
        {
            if (!IsPathBlocked())
            {
                if (isTurning)
                {
                    isTurning = false;
                }

                pathBlocked = false;

                if (goalSpeed <= normalFlySpeed)
                    goalSpeed += 0.5f;

                targetVelocity = cachedForward * goalSpeed;
            }
            else
            {
                pathBlocked = true;

                if (!isTurning)
                {
                    float rightClearance = GetClearanceInDirection(cachedRight);
                    float leftClearance = GetClearanceInDirection(-cachedRight);

                    if (rightClearance > leftClearance)
                    {
                        avoidanceTurnRate = -turnRate;
                        isTurning = true;
                    }
                    else if (leftClearance > rightClearance)
                    {
                        avoidanceTurnRate = turnRate;
                        isTurning = true;
                    }
                    else
                    {
                        isTurning = true;
                        avoidanceTurnRate = Random.Range(0, 2) == 0 ? turnRate : -turnRate;
                    }
                }

                targetVelocity = cachedForward * goalSpeed;
            }
        }

        private void UpdateFollowerBehavior()
        {
            if (squadLeader == null || squadLeader.isDead)
            {
                LogDebug("Leader died, trying to find new leader or form new flock");
                SquadUnlink();
                TryFormFlock();
                return;
            }

            tempVec1 = squadLeader.cachedPosition - cachedPosition;
            float distToLeader = tempVec1.magnitude;

            if (distToLeader > tooFarDistance && !isPanicking)
            {
                goalSpeed = squadLeader.velocity.magnitude * 1.5f;

                Vector3 dirToLeader = tempVec1.normalized;
                targetVelocity = Vector3.Lerp(velocity.normalized, dirToLeader, 0.7f) * goalSpeed;
            }
            else if (distToLeader < tooCloseDistance)
            {
                goalSpeed = squadLeader.velocity.magnitude * 0.8f;
                targetVelocity = velocity.normalized * goalSpeed;
            }
            else
            {
                goalSpeed = squadLeader.velocity.magnitude;
                targetVelocity = squadLeader.velocity.normalized * goalSpeed;
            }

            if (goalSpeed > maxSpeed)
                goalSpeed = maxSpeed;
        }

        private void UpdateMigrationBehavior()
        {
            if (Time.time > nextMigrationUpdate)
            {
                SetupMigrationTarget();
            }

            tempVec1 = (migrationTarget - cachedPosition).normalized;
            targetVelocity = tempVec1 * migrationSpeed;
            goalSpeed = migrationSpeed;

            LogDebug($"Migration behavior - target: {migrationTarget}");

            if (nearbyBoids.Count > 0 && currentState != State.Mating)
            {
                TryFormFlock();
            }
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            if (!rb) return false;
            isTurning = isAvoidanceTurning = false;
            goalSpeed = input.magnitude * maxSpeed * (sprint ? 1f : .55f);
            targetVelocity = input * goalSpeed;
            UpdateMovement();
            return true;
        }

        private void UpdateMovement()
        {
            if (goalSpeed > maxSpeed)
                goalSpeed = maxSpeed;

            float currentSpeed = velocity.magnitude;
            float speedDelta = accelerationRate * Time.deltaTime;

            if (currentSpeed < goalSpeed)
            {
                currentSpeed += speedDelta;
            }
            else if (currentSpeed > goalSpeed)
            {
                currentSpeed -= speedDelta;
            }

            float lerpFactor = Time.deltaTime * accelerationRate;
            velocity = Vector3.Lerp(velocity, targetVelocity.normalized * currentSpeed, lerpFactor);

            rb.velocity = velocity;

            if (
                (isTurning || isAvoidanceTurning)
                && avoidanceTurnRate != 0f
                && velocity.magnitude > 0.1f
            )
            {
                float turnDirection = avoidanceTurnRate > 0 ? 1f : -1f;
                tempVec1 = (-cachedRight * turnDirection + cachedForward).normalized;

                Quaternion avoidanceRotation = Quaternion.LookRotation(tempVec1);
                float turnSpeed = Mathf.Abs(avoidanceTurnRate) / 10f;
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    avoidanceRotation,
                    Time.deltaTime * turnSpeed
                );
            }
            else if (velocity.magnitude > 0.1f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(velocity);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation,
                    targetRotation,
                    Time.deltaTime * (turnRate / 10f)
                );
            }

            Vector3 angularVelocity = rb.angularVelocity;
            float bankAngle = -angularVelocity.y * 30f;
            Vector3 currentEuler = transform.eulerAngles;
            currentEuler.z = Mathf.LerpAngle(currentEuler.z, bankAngle, Time.deltaTime * 2f);
            transform.eulerAngles = currentEuler;

            if (obstacleDown && velocity.y < 0)
            {
                tempVec1 = velocity;
                tempVec1.y = 0;
                velocity = tempVec1;
                rb.velocity = velocity;
                LogDebug("Prevented ground collision");
            }
        }

        private void UpdateFlightAnimation()
        {
            if (currentState == State.Dead || currentState == State.Idle)
                return;

            float speedRatio = velocity.magnitude / maxSpeed;
            bool shouldFlap = Time.time - lastFlapTime > flapInterval;
            bool isAccelerating =
                Vector3.Dot(velocity.normalized, targetVelocity.normalized) > 0.8f
                && targetVelocity.magnitude > velocity.magnitude;

            if (isFlapping && Time.time - lastFlapTime > flapDuration)
            {
                isFlapping = false;
            }

            if (shouldFlap || isAccelerating || pathBlocked || isPanicking)
            {
                if (!isFlapping)
                {
                    lastFlapTime = Time.time;
                    isFlapping = true;

                    if (pathBlocked || isAccelerating || speedRatio < 0.4f || isPanicking)
                    {
                        SetAnimation("flap_multi");
                        flapDuration = isPanicking ? 0.5f : 0.8f;
                    }
                    else
                    {
                        SetAnimation("flap_once");
                        flapDuration = 0.3f;
                    }
                }
            }
            else if (!isFlapping && speedRatio > glideThreshold)
            {
                if (currentState == State.Mating && !isMating)
                {
                    SetAnimation("display");
                }
                else
                {
                    SetAnimation("glide");
                }
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Idle:
                    SetAnimation("glide");
                    if (nearbyBoids.Count > 0)
                    {
                        TryFormFlock();
                    }
                    else if (allowSingularMigration)
                    {
                        ChangeState(State.Migrating);
                    }
                    break;

                case State.Flying:
                    if (nearbyBoids.Count > 0 && potentialMates.Count == 0)
                    {
                        TryFormFlock();
                    }
                    else if (allowSingularMigration && !InSquad())
                    {
                        ChangeState(State.Migrating);
                    }
                    break;

                case State.Migrating:
                    if (nearbyBoids.Count > 0 && potentialMates.Count == 0)
                    {
                        TryFormFlock();
                    }
                    if (pathBlocked)
                    {
                        ChangeState(State.Avoiding);
                    }
                    if (InSquad())
                    {
                        ChangeState(State.Flocking);
                    }
                    break;

                case State.Flocking:
                    if (pathBlocked && IsLeader())
                    {
                        ChangeState(State.Avoiding);
                    }
                    if (!InSquad())
                    {
                        if (allowSingularMigration)
                        {
                            ChangeState(State.Migrating);
                        }
                        else
                        {
                            ChangeState(State.Flying);
                        }
                    }
                    break;

                case State.Panicking:
                    break;

                case State.Mating:
                    if (!isMating && potentialMates.Count == 0)
                    {
                        EndMating();
                    }
                    break;

                case State.Avoiding:
                    if (!pathBlocked)
                    {
                        if (InSquad())
                        {
                            ChangeState(State.Flocking);
                        }
                        else if (allowSingularMigration)
                        {
                            ChangeState(State.Migrating);
                        }
                        else
                        {
                            ChangeState(State.Flying);
                        }
                    }
                    break;
            }
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            LogDebug($"State change: {currentState} -> {newState}");
            currentState = newState;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    break;

                case State.Flying:
                    goalSpeed = normalFlySpeed;
                    break;

                case State.Migrating:
                    goalSpeed = migrationSpeed;
                    SetupMigrationTarget();
                    break;

                case State.Flocking:
                    goalSpeed = normalFlySpeed;
                    break;

                case State.Mating:
                    goalSpeed = normalFlySpeed * 0.7f;
                    break;

                case State.Panicking:
                    goalSpeed = diveSpeed;
                    if (Time.time - lastPanicSoundTime > panicSoundInterval)
                    {
                        PlaySound(panicSounds);
                        lastPanicSoundTime = Time.time;
                    }
                    break;

                case State.Avoiding:
                    if (Time.time - alertTime > 5f)
                    {
                        PlaySound(alertSounds);
                        alertTime = Time.time;
                        AlertNearbyBoids();
                    }
                    break;

                case State.Dead:
                    AlertNearbyBoids();
                    break;
            }
        }

        private void AlertNearbyBoids()
        {
            if (InSquad())
            {
                for (int i = 0; i < squadLeader.squadMembers.Count; i++)
                {
                    var boid = squadLeader.squadMembers[i];
                    if (boid != this && !boid.isDead)
                    {
                        boid.alertTime = Time.time;
                        if (boid.currentState == State.Mating)
                        {
                            boid.EndMating();
                            boid.ChangeState(State.Avoiding);
                        }
                    }
                }
            }

            int nearbyCount = nearbyBoids.Count;
            for (int i = 0; i < nearbyCount; i++)
            {
                var boid = nearbyBoids[i];
                if (boid != null && !boid.isDead)
                {
                    boid.alertTime = Time.time;
                    if (boid.currentState == State.Mating)
                    {
                        boid.EndMating();
                        boid.ChangeState(State.Avoiding);
                    }
                }
            }
            LogDebug($"Alerted squad and {nearbyCount} nearby boids");
        }

        private void SetAnimation(string animationName)
        {
            if (animator != null)
            {
                animator.Play(animationName);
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

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > soundInterval && UnityEngine.Random.value < 0.1f)
            {
                if (Time.time - alertTime < 10f)
                {
                    PlaySound(alertSounds);
                }
                else if (currentState == State.Panicking)
                {
                    PlaySound(panicSounds);
                }
                else if (currentState == State.Mating && !isMating)
                {
                    PlaySound(matingSounds);
                }
                else
                {
                    PlaySound(idleSounds);
                }
                lastSoundTime = Time.time;
            }
        }

        public override void TakeDamage(float damage)
        {
            alertTime = Time.time;
            AlertNearbyBoids();

            if (currentState == State.Mating)
            {
                EndMating();
                ChangeState(State.Avoiding);
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(alertSounds);
        }

        protected override void OnDie()
        {
            ChangeState(State.Dead);
            SetAnimation("glide");
            PlaySound(alertSounds);

            if (isMating && currentMate != null)
            {
                currentMate.EndMating();
                EndMating();
            }

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 0.5f;
            }

            if (InSquad() && squadLeader != null)
            {
                squadLeader.SquadRemove(this);
            }

            Destroy(gameObject, 5f);

            LogDebug("Boid died");
        }

        public override string GetCurrentState()
        {
            string state = currentState.ToString();
            if (isPregnant)
                state += " (Pregnant)";
            if (isMating)
                state += " (Mating)";
            if (isPanicking)
                state += " (Panicking)";
            if (isDiving)
                state += " (Diving)";
            return state;
        }

        private void LogDebug(string message)
        {
            if (enableLogging)
            {
                Log.Info($"[Boid {name}] {message}");
            }
        }
    }
}
