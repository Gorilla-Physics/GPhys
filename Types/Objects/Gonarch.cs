using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Abstracts;
using GPhys.Types.Campaign;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem.HID;
using Valve.VR.InteractionSystem;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    /// <summary>
    /// Name: Gonarch - Large, tank-like alien boss enemy ("Big Momma").
    /// </summary>
    public class Gonarch : GNPC
    {
        private const int AE_STEP1 = 1;
        private const int AE_STEP2 = 2;
        private const int AE_STEP3 = 3;
        private const int AE_STEP4 = 4;
        private const int AE_SACK = 5;
        private const int AE_DEATHSOUND = 6;
        private const int AE_MELEE_ATTACKBR = 8;
        private const int AE_MELEE_ATTACKBL = 9;
        private const int AE_MELEE_ATTACK1 = 10;
        private const int AE_MORTAR_ATTACK1 = 11;
        private const int AE_LAY_CRAB = 12;
        private const int AE_JUMP_FORWARD = 13;
        private const int AE_SCREAM = 14;
        private const int AE_PAIN_SOUND = 15;
        private const int AE_ATTACK_SOUND = 16;
        private const int AE_BIRTH_SOUND = 17;

        private enum State
        {
            Intro,
            Idle,
            Patrol,
            Hunt,
            Attack,
            MortarAttack,
            LayCrab,
            Damaged,
            ScurryingToWeb,
            DamagingWeb,
            ForceWalkTo,
            ThrowObject,
            Dead,
            LaunchChildAttack,      // NEW
            SlamAttack,             // NEW
            BallsackMortarAttack,   // NEW
            HeadcrabSwarm,          // NEW
            ChargeAttack,           // NEW
            Taunt,                  // NEW
        }

        private State currentState = State.Intro;
        private State previousState;

        public float walkSpeed = 7f;
        public float runSpeed = 14f;
        public float turnSpeed = 61f;
        public float attackRange = 7f;
        public float mortarRange = 30f;
        public float meleeDamage = 60f;
        public float mortarDamage = 80f;
        public float mortarCooldown = 18f;
        public float layCrabCooldown = 2.5f;
        public float crabSpawnRadius = 2.5f;
        public int maxChildren = 80;
        public float healthPerNode = 400f;
        public float nodeWaitTime = 3f;

        public AudioClip[] footstepSounds;
        public AudioClip[] sackSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] attackHitSounds;
        public AudioClip[] birthSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] painSounds;

        public bool hasBeenAttackedYet = false;

        public GameObject mortarPrefab;
        public Transform[] crabSpawnPoints;
        public Transform mortarSpawnPoint;
        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Transform playerTransform;
        private float lastMortarTime = -100f;
        private float lastLayCrabTime = -100f;
        private int crabCount = 0;
        private Vector3 patrolTarget;
        private Vector3 lastKnownTargetPosition;
        private float nodeWaitTimer = 0f;
        private bool waitingAtNode = false;
        private bool isAttacking = false;
        private bool isLayingCrab = false;
        private bool isMortaring = false;
        private float nextStateChangeTime = 0f;

        public string idleAnimString = "gonarch_reference_skeleton_idle";
        public string walkAnimString = "gonarchfattywalk";
        public string runAnimString = "Run";
        public string attackAnimString = "gonarch_reference_skeleton_SACK_WHACK_ATTACK";
        public string mortarAnimString = "gonarch_reference_skeleton_MortarSpit";
        public string layCrabAnimString = "gonarch_reference_skeleton_BebcrabSpawn";
        public string painAnimString = "gonarch_reference_skeleton_PhysHit_FL";
        public string deathAnimString = "gonarch_reference_skeleton_death_gas";
        public string MeleStab1String = "gonarch_reference_skeleton_MeleeStab1";
        public string MeleStab2String = "gonarch_reference_skeleton_MeleeStab2";
        public string introAnimString = "gonarch_reference_skeleton_Intro 1";
        public string destroyWebAnimString = "gonarch_reference_skeleton_web_slash";
        public string chargeStartAnimString = "gonarch_reference_skeleton_idletoCharge";
        public string chargeHitAnimString = "gonarch_reference_skeleton_ChargeCrash_Long_quick";
        public string chargeRunAnimString = "gonarch_reference_skeleton_charge";
        public string lairJump = "gonarch_reference_skeleton_c4a2c_final_lair_jump"; // when going into the 4th phase and jumping into the lair

        public string[] tauntAnimStrings = new string[] {
            "gonarch_reference_skeleton_Taunt",
            "gonarch_reference_skeleton_Taunt_OnDeath_Laugh",
            "gonarch_reference_skeleton_Taunt_Quick",
        };

        public Dictionary<string, float> tauntAnimationLengths = new Dictionary<string, float>() {
            { "gonarch_reference_skeleton_Taunt", 3.018f },
            { "gonarch_reference_skeleton_Taunt_OnDeath_Laugh", 3.018f },
            { "gonarch_reference_skeleton_Taunt_Quick", 3.018f },
        };

        private Vector3 forceWalkToTarget;
        private bool hasForceWalkToTarget = false;

        public class GonarchIKFoot
        {
            public Transform footTransform;
            public Transform poleTransform;
            public Vector3 currentIKPosition;
            public Quaternion currentIKRotation;
            public Transform targetIKTransform;
            public Vector3 targetIKPosition;
            public Quaternion targetIKRotation;
            public Vector3 lastIKPosition;
            public float stepHeight = 0.3f;
            public float stepSpeed = 6f;
            public bool isStepping = false;
            public FastIKFabric ikSolver;
        }

        public enum GonarchFootType
        {
            FLeft,
            BLeft,
            FRight,
            BRight
        }

        public Dictionary<GonarchFootType, GonarchIKFoot> ikFeet = new Dictionary<GonarchFootType, GonarchIKFoot>();

        public AudioClip introClip;

        public string currentAnimation = string.Empty;

        public List<HeadcrabAI> childrenGonarch = new List<HeadcrabAI>();
        public bool finishedPlayingIntroAnimation = false;

        public float throwRange = 12f;
        public float throwForce = 25f;
        public float throwCooldown = 10f;
        private float lastThrowTime = -100f;
        private bool isThrowing = false;

        private GonarchThrowable targetThrowable;
        private GonarchThrowable lastAttemptedThrowable;
        private float throwApproachStartTime;
        private const float throwApproachTimeout = 10f;
        private bool isApproachingThrowable = false;

        #region Campaign Variables

        public enum CampaignState
        {
            None,
            Phase1,
            Phase2,
            Phase3,
            Phase4,
        }

        public class GonarchPatrolNode
        {
            public Vector3 position;
            public CampaignState state;

            public GonarchPatrolNode(Vector3 pos, CampaignState state)
            {
                this.position = pos;
                this.state = state;
            }
        }

        public class GonarchWebNode
        {
            public Vector3 position;
            public float healthNeededToScareGonarch = 0f; // if the gonarchs health is below this value, it will go to this node and break the web. Similar to the hl1 gonarch fight
            public GameObject webObject = null; // the web object to destroy when the gonarch reaches this node
            public Transform warpPosition; // failsafe position to teleport to if it gets stuck trying to reach the web

            public GonarchWebNode(
                Vector3 pos,
                float healthNeededToScareGonarch,
                GameObject webObject,
                Transform warpPosition
            )
            {
                this.position = pos;
                this.healthNeededToScareGonarch = healthNeededToScareGonarch;
                this.webObject = webObject;
                this.warpPosition = warpPosition;
            }
        }

        public CampaignState campaignState = CampaignState.None;
        public List<GonarchPatrolNode> patrolNodes = new List<GonarchPatrolNode>();
        public GonarchPatrolNode currentPatrolNode = null;

        public Dictionary<CampaignState, List<GonarchWebNode>> webNodes =
            new Dictionary<CampaignState, List<GonarchWebNode>>();

        private bool isScurryingToWeb = false;
        private bool isDamagingWeb = false;
        private GonarchWebNode targetWebNode = null;
        private float webDamageTimer = 0f;
        private const float webDamageTime = 3f;
        public bool noNoAttacky = false; // completely ignores the player and focuses on whatever the current campaign objective is

        #endregion Campaign Variables

        protected override void Start()
        {
            maxHealth = 15000f;
            base.Start();

            introClip = Plugin.Instance.gonarchIntro;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
            animator = GetComponentInChildren<Animator>();

            mortarPrefab = Plugin.Instance.mortarPrefab;
            mortarSpawnPoint = findBone("Mortar");
            crabSpawnPoints = new Transform[3];
            crabSpawnPoints[0] = findBone("Birther1");
            crabSpawnPoints[1] = findBone("Birther2");
            crabSpawnPoints[2] = findBone("Birther3");

            // unused ik feet, might come back to this later
            /*
            // the ikfeet all have the name foot, so instead we look in stuff like Leg_BL_1 (back left leg 1) and find the last child with the name foot
            // the target transform is just an empty gameobject at the same position as the foot, parented to the gonarch
            // the pole is the middle of the knee, normally named something like Leg_BL_3
            ikFeet[GonarchFootType.BLeft] = new GonarchIKFoot();
            ikFeet[GonarchFootType.BLeft].footTransform = findBone("Leg_BL_1")?.GetChild(0)?.GetChild(0)?.GetChild(0)?.GetChild(0);
            ikFeet[GonarchFootType.BLeft].targetIKTransform = new GameObject("Gonarch_BLeft_Foot_Target").transform;
            if (ikFeet[GonarchFootType.BLeft].footTransform != null)
            {
                ikFeet[GonarchFootType.BLeft].targetIKTransform.position = ikFeet[GonarchFootType.BLeft].footTransform.position;
                ikFeet[GonarchFootType.BLeft].targetIKTransform.rotation = ikFeet[GonarchFootType.BLeft].footTransform.rotation;
                ikFeet[GonarchFootType.BLeft].currentIKPosition = ikFeet[GonarchFootType.BLeft].footTransform.position;
                ikFeet[GonarchFootType.BLeft].currentIKRotation = ikFeet[GonarchFootType.BLeft].footTransform.rotation;
            }
            ikFeet[GonarchFootType.BLeft].targetIKTransform.SetParent(transform);
            ikFeet[GonarchFootType.BLeft].poleTransform = findBone("Leg_BL_3");

            ikFeet[GonarchFootType.BRight] = new GonarchIKFoot();
            ikFeet[GonarchFootType.BRight].footTransform = findBone("Leg_BR_1")?.GetChild(0)?.GetChild(0)?.GetChild(0)?.GetChild(0);
            ikFeet[GonarchFootType.BRight].poleTransform = findBone("Leg_BR_3");
            ikFeet[GonarchFootType.BRight].targetIKTransform = new GameObject("Gonarch_BRight_Foot_Target").transform;
            if (ikFeet[GonarchFootType.BRight].footTransform != null)
            {
                ikFeet[GonarchFootType.BRight].targetIKTransform.position = ikFeet[GonarchFootType.BRight].footTransform.position;
                ikFeet[GonarchFootType.BRight].targetIKTransform.rotation = ikFeet[GonarchFootType.BRight].footTransform.rotation;
                ikFeet[GonarchFootType.BRight].currentIKPosition = ikFeet[GonarchFootType.BRight].footTransform.position;
                ikFeet[GonarchFootType.BRight].currentIKRotation = ikFeet[GonarchFootType.BRight].footTransform.rotation;
            }
            ikFeet[GonarchFootType.BRight].targetIKTransform.SetParent(transform);

            // front feet
            ikFeet[GonarchFootType.FLeft] = new GonarchIKFoot();
            ikFeet[GonarchFootType.FLeft].poleTransform = findBone("Leg_FL_3");
            ikFeet[GonarchFootType.FLeft].footTransform = findBone("Leg_FL_1")?.GetChild(0)?.GetChild(0)?.GetChild(0)?.GetChild(0);
            ikFeet[GonarchFootType.FLeft].targetIKTransform = new GameObject("Gonarch_FLeft_Foot_Target").transform;
            if (ikFeet[GonarchFootType.FLeft].footTransform != null)
            {
                ikFeet[GonarchFootType.FLeft].targetIKTransform.position = ikFeet[GonarchFootType.FLeft].footTransform.position;
                ikFeet[GonarchFootType.FLeft].targetIKTransform.rotation = ikFeet[GonarchFootType.FLeft].footTransform.rotation;
                ikFeet[GonarchFootType.FLeft].currentIKPosition = ikFeet[GonarchFootType.FLeft].footTransform.position;
                ikFeet[GonarchFootType.FLeft].currentIKRotation = ikFeet[GonarchFootType.FLeft].footTransform.rotation;
            }
            ikFeet[GonarchFootType.FLeft].targetIKTransform.SetParent(transform);

            ikFeet[GonarchFootType.FRight] = new GonarchIKFoot();
            ikFeet[GonarchFootType.FRight].poleTransform = findBone("Leg_FR_3");
            ikFeet[GonarchFootType.FRight].footTransform = findBone("Leg_FR_1")?.GetChild(0)?.GetChild(0)?.GetChild(0)?.GetChild(0);
            ikFeet[GonarchFootType.FRight].targetIKTransform = new GameObject("Gonarch_FRight_Foot_Target").transform;
            if (ikFeet[GonarchFootType.FRight].footTransform != null)
            {
                ikFeet[GonarchFootType.FRight].targetIKTransform.position = ikFeet[GonarchFootType.FRight].footTransform.position;
                ikFeet[GonarchFootType.FRight].targetIKTransform.rotation = ikFeet[GonarchFootType.FRight].footTransform.rotation;
                ikFeet[GonarchFootType.FRight].currentIKPosition = ikFeet[GonarchFootType.FRight].footTransform.position;
                ikFeet[GonarchFootType.FRight].currentIKRotation = ikFeet[GonarchFootType.FRight].footTransform.rotation;
            }
            ikFeet[GonarchFootType.FRight].targetIKTransform.SetParent(transform);

            // create ik solvers
            foreach (var footPair in ikFeet)
            {
                var foot = footPair.Value;
                if (foot.footTransform != null)
                {
                    foot.ikSolver = foot.footTransform.gameObject.AddComponent<FastIKFabric>();
                    foot.ikSolver.ChainLength = 2;
                    foot.ikSolver.Target = foot.targetIKTransform;
                    foot.ikSolver.Pole = foot.poleTransform;
                    foot.ikSolver.Iterations = 10;
                    foot.ikSolver.Delta = 0.001f;
                    foot.ikSolver.SnapBackStrength = 1f;
                    foot.ikSolver.IKBlendStrength = 1f;
                    foot.ikSolver.Init();
                }
            }

            Debug.Log("[Gonarch] IK Feet setup complete.");

            // lets do some sanity checks
            foreach (var footPair in ikFeet)
            {
                var footType = footPair.Key;
                var foot = footPair.Value;
                string footName = footType.ToString(); // e.g., "FLeft", "BRight", etc.

                if (foot == null)
                {
                    Debug.LogError($"[Gonarch] IK setup error: The entire GonarchIKFoot object for {footName} is null. This indicates a critical initialization failure.");
                    continue; // Skip further checks for this foot since it's completely null
                }

                if (foot.footTransform == null)
                    Debug.LogError($"[Gonarch] IK setup error: The foot transform for {footName} foot is null. Check bone hierarchy and naming for leg bones ending in 'foot'.");

                if (foot.poleTransform == null)
                    Debug.LogError($"[Gonarch] IK setup error: The pole transform (knee joint) for {footName} foot is null. Check bone hierarchy and naming for leg bones like 'Leg_{footName}_3'.");

                if (foot.targetIKTransform == null)
                    Debug.LogError($"[Gonarch] IK setup error: The target IK transform for {footName} foot is null. IK target GameObject 'Gonarch_{footName}_Foot_Target' may not have been created or assigned.");
            }
            */

            if (animator == null)
                Debug.LogError("[Gonarch] Initialization error: Animator component is missing from this GameObject or its children. Gonarch will not animate properly without it.");

            if (audioSource == null)
                Debug.LogError("[Gonarch] Initialization error: AudioSource component is missing from this GameObject. Gonarch will not play sounds (footsteps, attacks, etc.).");

            if (rb == null)
                Debug.LogError("[Gonarch] Initialization error: Rigidbody component is missing from this GameObject. Gonarch will not move physically and may fall through the ground.");

            if (GorillaTagger.Instance != null)
                playerTransform = GorillaTagger.Instance.transform;

            if (CampaignManager.IsInCampaignMode())
            {
                campaignState = CampaignState.Phase1;
                patrolNodes = CampaignManager.Instance.GetGonarchPatrolNodes();
                if (patrolNodes != null && patrolNodes.Count > 0)
                    currentPatrolNode = patrolNodes[0];
                else
                    currentPatrolNode = null;

                // find web nodes in the scene
                webNodes = CampaignManager.Instance.GetGonarchWebNodes();
            }
            else
            {
                hasBeenAttackedYet = true; // if not in campaign mode, gonarch is always aggressive
            }

            PlayAnim(introAnimString);
            finishedPlayingIntroAnimation = false;
            SuspenseManager.PlaySuspense(2);
            StartCoroutine(
                WaitAndInvoke(
                    () =>
                    {
                        finishedPlayingIntroAnimation = true;
                    },
                    10f
                )
            );
            StartCoroutine(
                WaitAndInvoke(
                    () =>
                    {
                        MusicPlayer.PlayMusic(2, true);
                    },
                    7f
                )
            );
            StartCoroutine(
                WaitAndInvoke(
                    () =>
                    {
                        SuspenseManager.PlaySuspense(4);
                    },
                    4f
                )
            );
            SetRandomPatrolTarget();

            if (introClip != null && audioSource != null)
                audioSource.PlayOneShot(introClip);
        }

        public void WaitInvoke(Action action, float delay)
        {
            StartCoroutine(WaitAndInvoke(action, delay));
        }

        private IEnumerator WaitAndInvoke(Action action, float delay)
        {
            yield return new WaitForSeconds(delay);
            action?.Invoke();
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

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
        }

        public void AntiStuck()
        {
            // Only check if Gonarch is moving (playing walk or run animation) and velocity is low
            if (rb == null || rb.linearVelocity.magnitude >= 3f)
                return;

            // Directions to check: forward, backward, left, right
            Vector3[] directions = new Vector3[]
            {
                transform.forward,
                -transform.forward,
                transform.right,
                -transform.right,
            };
            float[] distances = new float[] { 9.5f, 2f, 4f, 4f }; // forward, backward, left, right

            for (int i = 0; i < directions.Length; i++)
            {
                RaycastHit hit;
                Vector3 origin = transform.position + Vector3.up * 1f;
                bool isStuck = Physics.Raycast(origin, directions[i], out hit, distances[i]);
                if (isStuck)
                {
                    // Move away from the obstacle
                    transform.position += directions[i] * 2f;
                    break; // Only move once per frame
                }
            }
        }

        private void UpdateTargetDetection()
        {
            if (currentState == State.Intro)
                return;

            if (playerTransform == null && GorillaTagger.Instance != null)
                playerTransform = GorillaTagger.Instance.transform;

            if (playerTransform == null)
            {
                if (
                    currentState == State.Hunt
                    || currentState == State.Attack
                    || currentState == State.MortarAttack
                )
                    ChangeState(State.Patrol);
                return;
            }

            float dist = Vector3.Distance(transform.position, playerTransform.position);
            if (dist < 25f)
            {
                lastKnownTargetPosition = playerTransform.position;
                if (currentState == State.Idle || currentState == State.Patrol)
                    ChangeState(State.Hunt);
            }
            else if (currentState == State.Hunt || currentState == State.Attack)
            {
                ChangeState(State.Patrol);
            }
        }

        private void UpdateState()
        {
            previousState = currentState;
            float dist =
                playerTransform != null
                    ? Vector3.Distance(transform.position, playerTransform.position)
                    : float.MaxValue;

            // Check if we should scurry to web based on health
            if (
                currentState != State.ScurryingToWeb
                && currentState != State.DamagingWeb
                && campaignState != CampaignState.None
                && ShouldScurryToWeb() && currentState != State.Intro
            )
            {
                ChangeState(State.ScurryingToWeb);
                return;
            }

            if (currentState != State.Intro)
            {
                if (playerTransform != null && dist < 9 && previousState != State.DamagingWeb)
                {
                    hasBeenAttackedYet = true;
                    // I know we technically havent been attacked yet, but if the player is close enough to the gonarch, it should be aggressive
                    // if you were a mom would you just let a stranger walk up to you and poke you?
                }
            }

            switch (currentState)
            {
                case State.Intro:
                    if (finishedPlayingIntroAnimation)
                    {
                        if (campaignState != CampaignState.None)
                            ChangeState(State.Patrol);
                        else
                            ChangeState(State.Idle);
                    }
                    break;

                case State.Idle:
                    if (playerTransform != null && dist < 25f)
                        ChangeState(State.Hunt);
                    else if (UnityEngine.Random.value < 0.3f)
                        ChangeState(State.Patrol);
                    break;

                case State.Patrol:
                    if (playerTransform != null && dist < 25f)
                        ChangeState(State.Hunt);
                    break;

                case State.Hunt:
                    // terrible if statment, checking health twice for some reason? whatever, it prevents spawn camping hopefully
                    if (playerTransform == null || dist > 35f || (GTHealth.Instance.currentHealth < 0 || GTHealth.Instance.currentHealth == 0))
                    {
                        ChangeState(State.Patrol);
                    }
                    else if (isInAlert)
                    {
                        // 25 percent chance to taunt when first spotting the player
                        if (UnityEngine.Random.value < 0.25f)
                        {
                            ChangeState(State.Taunt);
                        }
                        isInAlert = false;
                        return;
                    }
                    else if (dist < attackRange)
                    {
                        ChangeState(State.Attack);
                        // Randomly pick between melee, slam, or launch child
                        /*float roll = UnityEngine.Random.value;
                        if (roll < 0.2f)
                            ChangeState(State.SlamAttack);
                        else if (roll < 0.4f)
                            ChangeState(State.LaunchChildAttack);
                        else
                            ChangeState(State.Attack);*/
                    }
                    else if (dist < attackRange * 3 && UnityEngine.Random.value < 0.4f)
                    {
                        float roll = UnityEngine.Random.value;
                        if (roll < 0.1f)
                            ChangeState(State.SlamAttack);
                        else if (roll < 0.4f)
                            ChangeState(State.LaunchChildAttack);
                    }
                    else if (
                        Time.time - lastLayCrabTime > layCrabCooldown
                        && crabCount < maxChildren
                        && UnityEngine.Random.value < 0.4f
                    )
                    {
                        ChangeState(State.LayCrab);
                    }
                    else if (dist < attackRange * 2 && UnityEngine.Random.value < 0.2f)
                        ChangeState(State.HeadcrabSwarm);
                    else if (dist < 18f && UnityEngine.Random.value < 0.15f)
                        ChangeState(State.ChargeAttack);
                    else if (dist < mortarRange && Time.time - lastMortarTime > mortarCooldown)
                    {
                        // Rare ballsack mortar
                        if (UnityEngine.Random.value < 0.4f)
                            ChangeState(State.BallsackMortarAttack);
                        else
                            ChangeState(State.MortarAttack);
                    }
                    else if (
                        Time.time - lastThrowTime > throwCooldown &&
                        FindNearestThrowable() != null &&
                        dist < throwRange && FindNearestThrowable() != lastAttemptedThrowable &&
                        UnityEngine.Random.value < 0.3f
                    )
                    {
                        targetThrowable = FindNearestThrowable();
                        throwApproachStartTime = Time.time;
                        isApproachingThrowable = true;
                        ChangeState(State.ThrowObject);
                    }

                    break;

                case State.Attack:
                    if (playerTransform == null || dist > attackRange * 1.5f)
                        ChangeState(State.Hunt);
                    break;

                case State.MortarAttack:
                    if (playerTransform == null || dist > mortarRange * 1.5f)
                        ChangeState(State.Hunt);
                    break;

                case State.LayCrab:
                    if (Time.time - lastLayCrabTime > layCrabCooldown && crabCount < maxChildren)
                        ChangeState(State.LayCrab);
                    else
                        ChangeState(State.Hunt);
                    break;

                case State.Damaged:
                    if (Time.time > nextStateChangeTime)
                        ChangeState(playerTransform != null ? State.Hunt : State.Patrol);
                    break;

                case State.ScurryingToWeb:
                    if (
                        targetWebNode != null
                        && Vector3.Distance(transform.position, targetWebNode.position) < 3f
                    )
                        ChangeState(State.DamagingWeb);
                    break;

                case State.DamagingWeb:
                    if (webDamageTimer <= 0f)
                    {
                        // Web destroyed, advance to next campaign phase
                        // ChangeState(State.Hunt);
                    }
                    break;

                case State.ForceWalkTo:
                    if (!hasForceWalkToTarget)
                    {
                        ChangeState(State.Patrol);
                    }
                    else
                    {
                        float distToTarget = Vector3.Distance(transform.position, forceWalkToTarget);
                        if (distToTarget < 3f)
                        {
                            if (campaignState != CampaignState.Phase4)
                            {
                                hasForceWalkToTarget = false;
                                noNoAttacky = false;
                                didDamageWebThisFrame = false;
                                ChangeState(State.Hunt);
                            }
                            else
                            {
                                PlayAnim(lairJump, true, 3.18f);
                                stupid = true;
                            }
                        }
                    }
                    break;
            }
        }

        public bool stupid = false; // im running out of time so im not gonna name this anything

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            if (CampaignManager.IsInCampaignMode())
            {
                // make it so if it hasnt been attacked yet, it cant hunt or attack
                if (
                    !hasBeenAttackedYet
                    && (
                        newState == State.Hunt
                        || newState == State.Attack
                        || newState == State.MortarAttack
                        || newState == State.LayCrab
                    )
                )
                {
                    return;
                }

                if (noNoAttacky)
                {
                    if (
                        newState == State.Hunt
                        || newState == State.Attack
                        || newState == State.MortarAttack
                        || newState == State.LayCrab
                    )
                    {
                        ChangeState(State.Patrol);
                        return;
                    }
                }
            }

            if (
    playerTransform != null
    && Time.time - GTHealth.LastPlayerSpawnTime < GTHealth.PlayerSpawnProtectionDuration
)
            {
                // Don't change to attack/hunt states
                if (newState == State.Hunt || newState == State.Attack)
                    return;
            }

            previousState = currentState;
            currentState = newState;
            HandleStateChange();
        }

        public float currentScurryTime = 0f;
        public bool isInAlert = false;

        protected override void HandleStateChange()
        {
            isInAlert = false;
            switch (currentState)
            {
                case State.Intro:
                    break;

                case State.Patrol:
                    SetRandomPatrolTarget();
                    break;

                case State.Hunt:
                    if (previousState == State.Patrol || previousState == State.Idle)
                    {
                        isInAlert = true;
                    }
                    break;

                case State.Attack:
                    isAttacking = false;
                    break;

                case State.MortarAttack:
                    isMortaring = false;
                    break;

                case State.LayCrab:
                    isLayingCrab = false;
                    break;

                case State.Damaged:
                    nextStateChangeTime = Time.time + 2f;
                    break;

                case State.ScurryingToWeb:
                    isScurryingToWeb = true;
                    // basically what this does is if the gonarch doesnt reach the web in 20 seconds, it teleports to it
                    currentScurryTime = Time.time + 8f;
                    SetWebTarget();
                    break;

                case State.DamagingWeb:
                    isDamagingWeb = true;
                    webDamageTimer = webDamageTime;
                    break;

                case State.Dead:
                    break;

                case State.ForceWalkTo:
                    break;

                case State.LaunchChildAttack:
                    isAttacking = false;
                    break;

                case State.SlamAttack:
                    isAttacking = false;
                    break;

                case State.BallsackMortarAttack:
                    isMortaring = false;
                    break;
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Intro:
                    HandleIntro();
                    break;

                case State.Idle:
                    HandleIdle();
                    break;

                case State.Patrol:
                    HandlePatrol();
                    break;

                case State.Hunt:
                    HandleHunt();
                    break;

                case State.Attack:
                    HandleAttack();
                    break;

                case State.MortarAttack:
                    HandleMortarAttack();
                    break;

                case State.LayCrab:
                    HandleLayCrab();
                    break;

                case State.Damaged:
                    HandleDamaged();
                    break;

                case State.ScurryingToWeb:
                    HandleScurryingToWeb();
                    break;

                case State.DamagingWeb:
                    HandleDamagingWeb();
                    break;

                case State.ForceWalkTo:
                    HandleForceWalkTo();
                    break;

                case State.ThrowObject:
                    HandleThrowObject();
                    break;

                case State.LaunchChildAttack:
                    if (!isAttacking)
                        StartNamedCoroutine("GonarchLaunchChild", PerformLaunchChildAttack());
                    break;

                case State.SlamAttack:
                    if (!isAttacking)
                        StartNamedCoroutine("GonarchSlam", PerformSlamAttack());
                    break;

                case State.BallsackMortarAttack:
                    if (!isMortaring)
                        StartNamedCoroutine("GonarchBallsackMortar", PerformBallsackMortarAttack());
                    break;

                case State.HeadcrabSwarm:
                    if (!isAttacking)
                        StartNamedCoroutine("GonarchHeadcrabSwarm", PerformHeadcrabSwarm());
                    break;

                case State.ChargeAttack:
                    if (!isAttacking)
                        StartNamedCoroutine("GonarchChargeAttack", PerformChargeAttack());
                    break;

                case State.Taunt:
                    HandleTaunt();
                    break;
            }
        }

        private bool isTaunting = false; // to lazy to move this to the top with the other variables

        private void HandleTaunt()
        {
            if (isTaunting)
                return;

            StartNamedCoroutine("GonarchTaunt", PerformTaunt());
        }

        public string forceTaunt = "";

        private IEnumerator PerformTaunt()
        {
            isTaunting = true;
            if (tauntAnimStrings != null && tauntAnimStrings.Length > 0)
            {
                if (!string.IsNullOrEmpty(forceTaunt))
                {
                    PlayAnim(forceTaunt);
                    yield return new WaitForSeconds(tauntAnimationLengths[forceTaunt]);
                    forceTaunt = "";
                }
                else
                {
                    string tauntAnim = tauntAnimStrings[Random.Range(0, tauntAnimStrings.Length)];
                    PlayAnim(tauntAnim);
                    yield return new WaitForSeconds(tauntAnimationLengths[tauntAnim]);
                }
            }
            isTaunting = false;
            ChangeState(State.Hunt);
        }

        private IEnumerator PerformHeadcrabSwarm()
        {
            isAttacking = true;
            PlayAnim(layCrabAnimString); // Or a unique swarm animation
            PlaySound(birthSounds);
            yield return new WaitForSeconds(0.3f);

            int swarmCount = 5; // Number of headcrabs to launch
            for (int i = 0; i < swarmCount && crabCount < maxChildren; i++)
            {
                Transform spawnPoint = crabSpawnPoints[Random.Range(0, crabSpawnPoints.Length)];
                HeadcrabAI crab = (HeadcrabAI)Plugin.Instance.SpawnHeadcrab(
                    spawnPoint.position,
                    Quaternion.identity,
                    HeadcrabType.Baby
                );
                childrenGonarch.Add(crab);
                crabCount++;
                yield return new WaitForSeconds(0.1f); // Small delay between launches
            }

            yield return new WaitForSeconds(1.0f);
            isAttacking = false;
            ChangeState(State.Hunt);
        }

        public Quaternion lookRotation = Quaternion.identity;

        private IEnumerator PerformChargeAttack()
        {
            isAttacking = true;
            PlayAnim(chargeStartAnimString);
            PlaySound(alertSounds);
            lookRotation = Quaternion.LookRotation((playerTransform.position - transform.position).normalized);
            Vector3 dir = (playerTransform.position - transform.position).normalized;
            dir.y = 0; // so it doesnt magically fly upwards
            yield return new WaitForSeconds(3.007f);

            float chargeDuration = 8f;
            float chargeSpeed = runSpeed * 1.2f;
            float chargeRange = 20f;
            bool hitSomething = false;
            bool hitPlayer = false;

            PlayAnim(chargeRunAnimString);

            float startTime = Time.time;
            while (Time.time - startTime < chargeDuration && !hitSomething)
            {
                if (playerTransform != null)
                {
                    rb.linearVelocity = dir * chargeSpeed;

                    // Check direct collision with player
                    if (Vector3.Distance(transform.position, playerTransform.position) < 3f)
                    {
                        hitSomething = true;
                        hitPlayer = true;
                        break;
                    }

                    // Raycast ahead for any obstacle
                    Vector3 rayOrigin = transform.position + Vector3.up * 3f;
                    // set ray distance to scale of gonarch * 1.3
                    float rayDistance = transform.localScale.magnitude * 2.5f;
                    if (Physics.Raycast(rayOrigin, dir, out RaycastHit hitInfo, rayDistance))
                    {
                        hitSomething = true;

                        break;
                    }
                }
                yield return null;
            }

            rb.linearVelocity = Vector3.zero;
            PlaySound(attackHitSounds);

            if (hitPlayer && playerTransform != null)
            {
                GTHealth.Instance.Damage(meleeDamage * 2f); // Heavy damage only if player was hit
                Vector3 knockbackDir = (playerTransform.position - transform.position).normalized + Vector3.up * 1.5f;
                GTPlayer.Instance.DoLaunch(knockbackDir * 25f);
                PlayAnim(attackAnimString);
            }
            else if (hitSomething)
            {
                // do nothing
                PlayAnim(chargeHitAnimString);
            }
            else
            {
                // prob a canceled charge
            }

            yield return new WaitForSeconds(3f);
            isAttacking = false;
            ChangeState(State.Hunt);
        }

        private void HandleThrowObject()
        {
            if (isThrowing || playerTransform == null || targetThrowable == null)
                return;

            // If not close enough, move toward the throwable
            float distToThrowable = Vector3.Distance(transform.position, targetThrowable.transform.position);

            if (isApproachingThrowable)
            {
                // Timeout check
                if (Time.time - throwApproachStartTime > throwApproachTimeout)
                {
                    // Give up
                    isApproachingThrowable = false;
                    targetThrowable = null;
                    ChangeState(State.Hunt);
                    lastAttemptedThrowable = targetThrowable; // if it didnt work this time, dont even bother trying again
                    return;
                }

                // Move toward the throwable
                Vector3 dir = (targetThrowable.transform.position - transform.position);
                dir.y = 0;
                float dist = dir.magnitude;

                if (dist > 4f)
                {
                    rb.linearVelocity = dir.normalized * runSpeed;
                    SmoothLookAt(targetThrowable.transform.position, turnSpeed);
                    PlayAnim(runAnimString);
                    return;
                }
                else
                {
                    // Arrived near the throwable, now position behind it
                    isApproachingThrowable = false;
                }
            }

            // Position behind the throwable (relative to player)
            Vector3 toPlayer = (playerTransform.position - targetThrowable.transform.position).normalized;
            Vector3 behindPos = targetThrowable.transform.position - toPlayer * 2.5f; // 2.5 units behind

            // check if the behind position is reachable (not inside a wall)
            RaycastHit hitInfo;
            if (Physics.Linecast(transform.position + Vector3.up * 1f, behindPos + Vector3.up * 1f, out hitInfo))
            {
                // If linecast hits something, adjust behindPos to be in front of the obstacle
                behindPos = hitInfo.point + hitInfo.normal * 1f;
            }

            float distToBehind = Vector3.Distance(transform.position, behindPos);

            if (distToBehind > 4f)
            {
                // Move to behind position
                Vector3 dir = (behindPos - transform.position);
                dir.y = 0;
                rb.linearVelocity = dir.normalized * walkSpeed;
                SmoothLookAt(behindPos, turnSpeed);
                PlayAnim(walkAnimString);
                // Timeout check
                if (Time.time - throwApproachStartTime > throwApproachTimeout)
                {
                    // Give up
                    isApproachingThrowable = false;
                    targetThrowable = null;
                    ChangeState(State.Hunt);
                    lastAttemptedThrowable = targetThrowable; // if it didnt work this time, dont even bother trying again
                    return;
                }
                return;
            }
            else
            {
                // At behind position, face player and throw
                rb.linearVelocity = Vector3.zero;
                SmoothLookAt(playerTransform.position, turnSpeed);
                PlayAnim(attackAnimString);

                StartNamedCoroutine("GonarchThrow", PerformThrowObject());
            }
        }

        private IEnumerator PerformLaunchChildAttack()
        {
            isAttacking = true;
            PlayAnim(attackAnimString); // Use your unique animation name
            PlaySound(birthSounds);
            yield return new WaitForSeconds(0.2f);

            if (crabSpawnPoints != null && crabSpawnPoints.Length > 0 && crabCount < maxChildren)
            {
                Transform spawnPoint = crabSpawnPoints[UnityEngine.Random.Range(0, crabSpawnPoints.Length)];
                HeadcrabAI crab = (HeadcrabAI)Plugin.Instance.SpawnHeadcrab(
                    spawnPoint.position,
                    Quaternion.identity,
                    HeadcrabType.Baby
                );
                childrenGonarch.Add(crab);
                crabCount++;

                // Launch toward player
                if (playerTransform != null)
                {
                    Rigidbody crabRb = crab.GetComponent<Rigidbody>();
                    Physics.IgnoreCollision(crab.GetComponent<Collider>(), this.GetComponent<Collider>());
                    Vector3 launchDir = (playerTransform.position - spawnPoint.position).normalized;
                    // Replace this block in PerformLaunchChildAttack
                    float power = Vector3.Distance(playerTransform.position, spawnPoint.position) * 2f;
                    if (float.IsNaN(power) || float.IsInfinity(power))
                        power = 25f; // fallback to a reasonable default
                    crabRb.AddForce(launchDir * power, ForceMode.Impulse); // Adjust force as needed
                }
            }
            yield return new WaitForSeconds(1.0f);
            isAttacking = false;
            ChangeState(State.Hunt);
        }

        private IEnumerator PerformSlamAttack()
        {
            isAttacking = true;
            PlayAnim("gonarch_reference_skeleton_Shockwave"); // Use your unique slam animation
            PlaySound(alertSounds);
            yield return new WaitForSeconds(1.65f);
            PlaySound(attackSounds);
            PlaySound(attackHitSounds);

            if (playerTransform != null)
            {
                float dist = Vector3.Distance(transform.position, playerTransform.position);
                if (dist < attackRange * 1.9f)
                {
                    float damage = Mathf.Lerp(50f, 20f, dist / 8); // 50 dmg close, 20 far
                    GTHealth.Instance.Damage(damage);

                    Vector3 launchDir = (playerTransform.position - transform.position).normalized * 2f + Vector3.up * 1.6f;
                    GTPlayer.Instance.DoLaunch(launchDir);
                }
            }
            yield return new WaitForSeconds(1.27f);
            isAttacking = false;
            ChangeState(State.Hunt);
        }

        private IEnumerator PerformBallsackMortarAttack()
        {
            isMortaring = true;
            PlayAnim(attackAnimString); // Unique animation
            PlaySound(sackSounds);
            yield return new WaitForSeconds(0.2f);

            if (playerTransform != null && crabSpawnPoints != null && crabSpawnPoints.Length > 0)
            {
                Transform birthPoint = crabSpawnPoints[UnityEngine.Random.Range(0, crabSpawnPoints.Length)];
                Vector3 target = playerTransform.position + Vector3.up * 1.5f;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 offset = birthPoint.right * ((i - 2) * 1.2f); // Spread mortars in X
                    SpawnBallsackMortar(birthPoint.position + offset, target);
                }
            }
            lastMortarTime = Time.time;
            yield return new WaitForSeconds(2.0f);
            isMortaring = false;
            ChangeState(State.Hunt);
        }

        private void SpawnBallsackMortar(Vector3 spawnPos, Vector3 target)
        {
            if (mortarPrefab != null)
            {
                GameObject mortarObj = Instantiate(mortarPrefab, spawnPos, Quaternion.identity);
                mortarObj.transform.localScale = mortarObj.transform.localScale * 0.6f;
                Rigidbody mortarRb = mortarObj.GetComponent<Rigidbody>();
                GonarchMortar mortarScript = mortarObj.AddComponent<GonarchMortar>();
                Vector3 velocity = (target - spawnPos).normalized * 18f;
                mortarRb.AddForce(velocity, ForceMode.VelocityChange);
                mortarScript.baseGon = this;
                mortarScript.Init();
            }
        }

        private IEnumerator PerformThrowObject()
        {
            isThrowing = true;
            yield return new WaitForSeconds(0.3f);

            if (targetThrowable != null && playerTransform != null)
            {
                Vector3 toPlayer = (playerTransform.position - this.transform.position).normalized;
                targetThrowable.Throw(toPlayer + new Vector3(0, 0.2f, 0), Vector3.Distance(playerTransform.position, this.transform.position) * 1.7f, this);
            }

            lastThrowTime = Time.time;
            yield return new WaitForSeconds(1.0f);
            isThrowing = false;
            targetThrowable = null;
            ChangeState(State.Hunt);
        }

        private GonarchThrowable FindNearestThrowable()
        {
            var all = GonarchThrowable.Instances;
            int count = all.Count;
            if (count == 0)
                return null;

            Vector3 selfPos = transform.position;
            float minDistSqr = throwRange * throwRange;
            GonarchThrowable nearest = null;

            for (int i = 0; i < count; i++)
            {
                var diff = all[i].transform.position - selfPos;
                float dSqr = diff.sqrMagnitude;
                if (dSqr < minDistSqr)
                {
                    minDistSqr = dSqr;
                    nearest = all[i];
                }
            }

            return nearest;
        }

        private void HandleIdle()
        {
            if (rb != null)
                rb.linearVelocity = Vector3.zero;
            PlayAnim(idleAnimString);
        }

        private void HandlePatrol()
        {
            if (rb == null)
                return;

            if (waitingAtNode)
            {
                nodeWaitTimer -= Time.deltaTime;
                if (nodeWaitTimer <= 0f)
                {
                    waitingAtNode = false;
                    SetRandomPatrolTarget();
                }
                PlayAnim(idleAnimString);
                return;
            }

            Vector3 dir = (patrolTarget - transform.position);
            dir.y = 0;
            float dist = dir.magnitude;
            if (dist < 3f)
            {
                waitingAtNode = true;
                nodeWaitTimer = nodeWaitTime;
                PlayAnim(idleAnimString);
                return;
            }
            dir.Normalize();
            rb.linearVelocity = dir * walkSpeed;
            SmoothLookAt(patrolTarget, turnSpeed);
            PlayAnim(walkAnimString);
        }

        private void HandleHunt()
        {
            if (playerTransform == null)
            {
                ChangeState(State.Patrol);
                return;
            }

            Vector3 dir = (playerTransform.position - transform.position);
            float dist = dir.magnitude;

            if (dist < attackRange)
            {
                ChangeState(State.Attack);
                return;
            }
            else if (dist < mortarRange && Time.time - lastMortarTime > mortarCooldown)
            {
                ChangeState(State.MortarAttack);
                return;
            }

            dir.Normalize();

            if (rb != null)
            {
                Vector3 horizontalVelocity = new Vector3(
                    dir.x * runSpeed,
                    rb.linearVelocity.y,
                    dir.z * runSpeed
                );
                rb.linearVelocity = horizontalVelocity;
            }

            SmoothLookAt(playerTransform.position, turnSpeed);
            PlayAnim(runAnimString);
        }

        private void HandleAttack()
        {
            if (isAttacking || playerTransform == null)
                return;
            StartNamedCoroutine("GonarchAttack", PerformMeleeAttack());
        }

        private void HandleMortarAttack()
        {
            if (isMortaring || playerTransform == null)
                return;
            StartNamedCoroutine("GonarchMortar", PerformMortarAttack());
        }

        private void HandleLayCrab()
        {
            if (isLayingCrab)
                return;
            StartNamedCoroutine("GonarchLayCrab", PerformLayCrab());
        }

        private void HandleDamaged()
        {
            if (rb != null)
                rb.linearVelocity = Vector3.zero;
            PlayAnim(painAnimString);
        }

        private void SetRandomPatrolTarget()
        {
            if (campaignState != CampaignState.None && currentPatrolNode != null)
            {
                // get the next patrol node in the list that matches the current campaign state, if its at the end of the list, loop back to the start
                int currentIndex = patrolNodes.IndexOf(currentPatrolNode);
                for (int i = 1; i <= patrolNodes.Count; i++)
                {
                    int nextIndex = (currentIndex + i) % patrolNodes.Count;
                    if (patrolNodes[nextIndex].state == campaignState)
                    {
                        currentPatrolNode = patrolNodes[nextIndex];
                        break;
                    }
                }

                patrolTarget = currentPatrolNode.position;
                return;
            }
            Vector2 rand = UnityEngine.Random.insideUnitCircle.normalized * 15f;
            patrolTarget = transform.position + new Vector3(rand.x, 0, rand.y);
        }

        private void PlayAnim(string animName, bool teleportToRootAfter = false, float lengthOfAnim = 0f)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                if (currentAnimation == animName)
                    return;

                if (animName == introAnimString || currentAnimation == lairJump)
                {
                    // play intro anim without crossfade, so it doesnt look like it fades into the ground
                    // or if the anim is lairjump, it shouldnt crossfade either
                    animator.Play(animName);
                }
                else
                {
                    animator.CrossFade(animName, 0.2f);
                }
                if (teleportToRootAfter)
                {
                    StartCoroutine(TeleportToRootAfterAnim(animName, lengthOfAnim));
                }
                currentAnimation = animName;
            }
        }

        public IEnumerator TeleportToRootAfterAnim(string animName, float length = 0f)
        {
            if (animator == null)
                yield break;

            yield return new WaitForSeconds(length);

            Transform root = animator.gameObject.transform.Find("gonarch_reference_skeleton").Find("ROOT"); // this sucks
            if (root != null)
            {
                Vector3 rootPos = root.position - new Vector3(0, 2.577155f, 0); // I had to calculate this offset manually, sorry
                Warp(rootPos);

                Debug.Log("Teleported Gonarch to ROOT position after animation: " + animName);

                if (animName.Contains(lairJump))
                {
                    forceTaunt = tauntAnimStrings[0];
                    ChangeState(State.Taunt);
                    hasForceWalkToTarget = false;
                    noNoAttacky = false;
                    didDamageWebThisFrame = false;
                    // force a taunt
                }
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            float randomPitch = Random.Range(0.8f, 1.2f);
            audioSource.pitch = randomPitch;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        // too lazy to put this at the top :P
        public enum AttackType
        {
            Testicle, // like 20% chance
            Hit1, // like 40% chance
            Hit2, // like 40% chance
        }

        private IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;

            AttackType attackType;
            float roll = UnityEngine.Random.value;
            if (roll < 0.2f)
                attackType = AttackType.Testicle;
            else if (roll < 0.6f)
                attackType = AttackType.Hit1;
            else
                attackType = AttackType.Hit2;

            string animToPlay = "";
            float damage = 0f;
            float delayBeforeCanHitAgain = 0f;
            float knockbackForce = 13f;
            float attackRange = this.attackRange;
            Vector3 specialLaunchDirectionMult = this.transform.forward + Vector3.up * 2f;
            switch (attackType)
            {
                case AttackType.Testicle:
                    animToPlay = attackAnimString;
                    damage = meleeDamage * 1.5f;
                    delayBeforeCanHitAgain = 1.2f;
                    knockbackForce = 20f;
                    // completely forward launch, no vertical component
                    specialLaunchDirectionMult = this.transform.forward;
                    // attack range stays the same
                    break;

                case AttackType.Hit1:
                    animToPlay = MeleStab1String;
                    damage = meleeDamage;
                    delayBeforeCanHitAgain = 0.8f;
                    specialLaunchDirectionMult = (this.transform.forward * 2) + Vector3.down * 0.2f;
                    attackRange += 2f;
                    break;

                case AttackType.Hit2:
                    animToPlay = MeleStab2String;
                    damage = meleeDamage;
                    delayBeforeCanHitAgain = 0.8f;
                    attackRange += 2f;
                    specialLaunchDirectionMult = (this.transform.forward * 2) + Vector3.down * 0.2f;
                    break;
            }

            PlayAnim(animToPlay);
            PlaySound(attackSounds);
            PlaySound(alertSounds);
            yield return new WaitForSeconds(0.5f);
            if (
                playerTransform != null
                && Vector3.Distance(transform.position, playerTransform.position) < attackRange + 1f
            )
            {
                GTHealth.Instance.Damage(damage);
                PlaySound(attackHitSounds);

                Vector3 knockbackDir = (playerTransform.position - transform.position).normalized;
                // add specialLaunchDirectionMult to knockbackDir
                knockbackDir += specialLaunchDirectionMult;
                GTPlayer.Instance.DoLaunch(knockbackDir * knockbackForce);
            }
            yield return new WaitForSeconds(delayBeforeCanHitAgain);
            isAttacking = false;
            ChangeState(State.Hunt);
        }

        private IEnumerator PerformMortarAttack()
        {
            isMortaring = true;
            PlayAnim(mortarAnimString);
            PlaySound(sackSounds);
            yield return new WaitForSeconds(0.7f);
            // spawn multiple mortars in a spread
            int mortarCount = UnityEngine.Random.Range(8, 19);
            for (int i = 0; i < mortarCount; i++)
            {
                SpawnMortar();
                yield return new WaitForSeconds(0.02f);
            }
            lastMortarTime = Time.time;
            yield return new WaitForSeconds(1.5f);
            isMortaring = false;
            ChangeState(State.Hunt);
        }

        public void SpawnMortar()
        {
            if (playerTransform != null && mortarPrefab != null && mortarSpawnPoint != null)
            {
                Quaternion randomRot = Quaternion.Euler(
                    UnityEngine.Random.Range(0f, 360f),
                    UnityEngine.Random.Range(0f, 360f),
                    UnityEngine.Random.Range(0f, 360f)
                );
                GameObject mortarObj = Instantiate(
                    mortarPrefab,
                    mortarSpawnPoint.position,
                    randomRot
                );
                Rigidbody mortarRb = mortarObj.GetComponent<Rigidbody>();
                GonarchMortar mortarScript = mortarObj.AddComponent<GonarchMortar>();
                if (mortarRb != null)
                {
                    // random chance to just be up and have a bit of a random dir velocity
                    if (Random.Range(0, 5) == Random.Range(0, 5))
                    {
                        Vector3 randomDir = (
                            playerTransform.position - mortarSpawnPoint.position
                        ).normalized;
                        randomDir += new Vector3(
                            UnityEngine.Random.Range(-1f, 1f),
                            UnityEngine.Random.Range(0f, 1f),
                            UnityEngine.Random.Range(-1f, 1f)
                        );
                        mortarRb.AddForce(
                            randomDir.normalized * 15f + Vector3.up * 10f,
                            ForceMode.VelocityChange
                        );
                        mortarScript.baseGon = this;
                        mortarScript.Init();
                        return;
                    }

                    Vector3 velocity = CalculateMortarVelocity(
                        mortarSpawnPoint.position,
                        playerTransform.position + Vector3.up * 1.5f,
                        5f
                    );

                    // add a bit of random spread to the velocity
                    velocity += new Vector3(
                        UnityEngine.Random.Range(-2f, 2f),
                        UnityEngine.Random.Range(-1f, 1f),
                        UnityEngine.Random.Range(-2f, 2f)
                    );

                    mortarRb.AddForce(velocity, ForceMode.VelocityChange);
                }
                mortarScript.baseGon = this;
                mortarScript.Init();
            }
        }

        private IEnumerator PerformLayCrab()
        {
            isLayingCrab = true;
            PlayAnim(layCrabAnimString);
            PlaySound(birthSounds);
            yield return new WaitForSeconds(0.6f);
            if (crabSpawnPoints != null && crabSpawnPoints.Length > 0 && crabCount < maxChildren)
            {
                Transform spawnPoint = crabSpawnPoints[
                    UnityEngine.Random.Range(0, crabSpawnPoints.Length)
                ];
                HeadcrabAI crab = (HeadcrabAI)
                    Plugin.Instance.SpawnHeadcrab(
                        spawnPoint.position,
                        Quaternion.identity,
                        HeadcrabType.Baby
                    );
                crab.onDeathOrDestroyed += () =>
                {
                    crabCount--;
                    childrenGonarch.Remove(crab);
                    Scream();
                };
                childrenGonarch.Add(crab);
                crabCount++;
            }
            lastLayCrabTime = Time.time;
            yield return new WaitForSeconds(1.2f);
            isLayingCrab = false;
            ChangeState(State.Hunt);
        }

        // when a baby headcrab dies, the mother gonarch screams in mourning
        public void Scream()
        {
            PlaySound(alertSounds);
            hasBeenAttackedYet = true;
        }

        private Vector3 CalculateMortarVelocity(Vector3 start, Vector3 target, float arcHeight)
        {
            Vector3 toTarget = target - start;
            Vector3 toTargetXZ = new Vector3(toTarget.x, 0, toTarget.z);
            float y = toTarget.y;
            float xz = toTargetXZ.magnitude;

            // Prevent NaN by ensuring we have valid input values
            if (xz < 0.1f)
            {
                // Target is too close horizontally, use a simple upward trajectory
                return Vector3.up * 10f + transform.forward * 5f;
            }

            // Ensure arcHeight is reasonable
            arcHeight = Mathf.Max(arcHeight, 1f);

            // Calculate time of flight with safety checks
            float gravity = Mathf.Abs(Physics.gravity.y);
            if (gravity < 0.1f)
                gravity = 9.81f; // Fallback gravity

            float sqrtTerm1 = Mathf.Sqrt(2 * arcHeight / gravity);
            float sqrtTerm2 = Mathf.Sqrt(2 * Mathf.Max(y - arcHeight, 0.1f) / gravity);

            float t = sqrtTerm1 + sqrtTerm2;

            // Prevent division by very small numbers
            if (t < 0.1f)
                t = 0.5f;

            Vector3 velocityY = Vector3.up * Mathf.Sqrt(2 * gravity * arcHeight);
            Vector3 velocityXZ = toTargetXZ / t;

            Vector3 result = velocityXZ + velocityY;

            // Final safety check for NaN values
            if (float.IsNaN(result.x) || float.IsNaN(result.y) || float.IsNaN(result.z))
            {
                // Fallback to a simple trajectory
                Vector3 fallbackDirection = (target - start).normalized;
                return fallbackDirection * 15f + Vector3.up * 10f;
            }

            return result;
        }

        private void SmoothLookAt(Vector3 targetPosition, float turnSpeed)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f)
                return;

            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime * 100f
            );
        }

        private void SmoothLookAt(Quaternion targetRotation, float turnSpeed)
        {
            Quaternion UpdatedTargDir = targetRotation;
            UpdatedTargDir.y = 0f;
            if (UpdatedTargDir.ToEuler().sqrMagnitude < 0.01f)
                return;

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime * 100f
            );
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            PlayAnim(deathAnimString);
            PlaySound(deathSounds);

            if (rb != null)
                rb.isKinematic = true;
            if (bodyCollider != null)
                bodyCollider.enabled = false;
            MusicPlayer.StopMusic();

            if (CampaignManager.IsInCampaignMode())
            {
                StartCoroutine(AfterDeathCampaign());
            }
        }

        public IEnumerator AfterDeathCampaign()
        {
            MusicPlayer.PlayMusic(5, false);
            // spawns 5 vortigaunts after 5 seconds in a circle around 1353, -463, -1227
            yield return new WaitForSeconds(20f);
            Vector3 spawnCenter = new Vector3(51.83247f, 1.291058f, -27.76326f);
            float spawnRadius = 11f;
            int vortCount = 5;
            for (int i = 0; i < vortCount; i++)
            {
                float angle = i * Mathf.PI * 2f / vortCount;
                Vector3 spawnPos = spawnCenter + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * spawnRadius;
                Plugin.Instance.SpawnVortigaunt(spawnPos, Quaternion.identity);
                GameObject tpEffect = Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }

            // then, spawn 2 houndeyes after another 0.5 seconds
            yield return new WaitForSeconds(0.5f);
            int houndCount = 2;
            for (int i = 0; i < houndCount; i++)
            {
                float angle = i * Mathf.PI * 2f / houndCount;
                Vector3 spawnPos = spawnCenter + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (spawnRadius + 2f);
                Plugin.Instance.SpawnHoundeye(spawnPos, Quaternion.identity);
                GameObject tpEffect = Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }

            // spawn 2 alien grunts after another 0.5 seconds
            yield return new WaitForSeconds(0.5f);
            int gruntCount = 2;
            for (int i = 0; i < gruntCount; i++)
            {
                float angle = i * Mathf.PI * 2f / gruntCount;
                Vector3 spawnPos = spawnCenter + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (spawnRadius + 3f);
                Plugin.Instance.SpawnAlienGrunt(spawnPos, Quaternion.identity);
                GameObject tpEffect = Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }

            // spawn 7 headcrabs right after, no delay
            int crabCount = 7;
            for (int i = 0; i < crabCount; i++)
            {
                float angle = i * Mathf.PI * 2f / crabCount;
                Vector3 spawnPos = spawnCenter + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (spawnRadius + 1f);
                HeadcrabAI crab = (HeadcrabAI)
                    Plugin.Instance.SpawnHeadcrab(
                        spawnPos,
                        Quaternion.identity,
                        HeadcrabType.Normal
                    );
                GameObject tpEffect = Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }

            yield return new WaitForSeconds(15f);

            Vector3 spawnCenter2 = new Vector3(25.10227f, 1.203231f, 4.68182f);
            float spawnRadius2 = 8f;
            int vortCount2 = 18;

            for (int i = 0; i < vortCount2; i++)
            {
                float angle = i * Mathf.PI * 2f / vortCount2;
                Vector3 spawnPos = spawnCenter2 + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * spawnRadius2;
                Plugin.Instance.SpawnVortigaunt(spawnPos, Quaternion.identity);
                GameObject tpEffect = Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }

            // spawn 12 headcrabs right after, no delay
            int crabCount2 = 12;
            for (int i = 0; i < crabCount2; i++)
            {
                float angle = i * Mathf.PI * 2f / crabCount2;
                Vector3 spawnPos = spawnCenter2 + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (spawnRadius2 + 1f);
                HeadcrabAI crab = (HeadcrabAI)
                    Plugin.Instance.SpawnHeadcrab(
                        spawnPos,
                        Quaternion.identity,
                        HeadcrabType.Normal
                    );
                GameObject tpEffect = Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }

            // then, spawn 5 houndeyes after another 0.5 seconds
            yield return new WaitForSeconds(0.5f);
            int houndCount2 = 5;
            for (int i = 0; i < houndCount2; i++)
            {
                float angle = i * Mathf.PI * 2f / houndCount2;
                Vector3 spawnPos = spawnCenter2 + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (spawnRadius2 + 2f);
                Plugin.Instance.SpawnHoundeye(spawnPos, Quaternion.identity);
                GameObject tpEffect = Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }

            // spawn 1 bullsquid in the center
            yield return new WaitForSeconds(1f);
            Plugin.Instance.SpawnBullSquid(spawnCenter2 + Vector3.up * 0.5f, Quaternion.identity);

            // spawn 2 alien grunts after another 0.5 seconds
            yield return new WaitForSeconds(0.5f);
            int gruntCount2 = 2;
            for (int i = 0; i < gruntCount2; i++)
            {
                float angle = i * Mathf.PI * 2f / gruntCount2;
                Vector3 spawnPos = spawnCenter2 + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (spawnRadius2 + 3f);
                Plugin.Instance.SpawnAlienGrunt(spawnPos, Quaternion.identity);
                GameObject tpEffect = Instantiate(Plugin.Instance.TPTPrtedPrefab, spawnPos, Quaternion.identity);
                AudioSource source = tpEffect.AddComponent<AudioSource>();
                source.clip = Plugin.Instance.TeleportSound;
                source.spatialBlend = 1f;
                source.Play();
                yield return new WaitForSeconds(Random.Range(0.01f, 0.2f));
            }

            yield return new WaitForSeconds(3);
            // make the portal to the next campaign map at -25.47554, 2.4, -0.04038858
            var obj = GameObject.Instantiate(Plugin.Instance.TeleporterPrefab);
            obj.transform.position = new Vector3(-25.47554f, 2.4f, -0.04038858f);
            var teleporter = obj.AddComponent<Teleporter>();
            teleporter.teleporterType = Teleporter.TeleporterType.NextRoom;
            AudioSource audioSource = teleporter.AddComponent<AudioSource>();
            audioSource.clip = Plugin.Instance.TeleportSound;

            BoxCollider collider = teleporter.AddComponent<BoxCollider>();
            collider.isTrigger = true;
            collider.size = new Vector3(2f, 2f, 2f);
        }

        protected override void OnDestroy()
        {
            MusicPlayer.StopMusic();
            base.OnDestroy();
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(painSounds);
            hasBeenAttackedYet = true;

            switch (campaignState)
            {
                case CampaignState.Phase2:
                    // take a bit more damage
                    currentHealth -= damage * 2f;
                    break;

                case CampaignState.Phase3:
                    currentHealth -= damage * 4f;
                    break;

                case CampaignState.Phase4:
                    currentHealth -= damage * 6f;
                    break;
            }

            if (currentState != State.Damaged && UnityEngine.Random.value < 0.3f)
                ChangeState(State.Damaged);
        }

        private void HandleIntro()
        {
            if (rb != null)
                rb.linearVelocity = Vector3.zero;
        }

        public NavMeshAgent tempAgent;

        private void HandleScurryingToWeb()
        {
            if (rb == null || targetWebNode == null)
            {
                ChangeState(State.Hunt);
                return;
            }

            Vector3 targetPos = campaignState == CampaignState.Phase4 ? targetWebNode.warpPosition.position : targetWebNode.position;

            if (campaignState == CampaignState.Phase4)
            {
                targetPos = targetPos - new Vector3(targetPos.x - 2.4f, targetPos.y, targetPos.z);
            }

            Vector3 dir = (targetPos - transform.position);
            dir.y = 0;
            float dist = dir.magnitude;

            if (Time.time > currentScurryTime)
            {
                // teleport to the web node
                Warp(campaignState == CampaignState.Phase4 ? targetPos : targetWebNode.warpPosition.position);
                ChangeState(State.DamagingWeb);
            }

            if (dist < 3f)
            {
                ChangeState(State.DamagingWeb);
                return;
            }

            Vector3 desiredDir = dir.normalized;
            Vector3 avoidance = Vector3.zero;

            Vector3 origin = transform.position + Vector3.up * 0.5f;
            float sphereRadius = 0.5f;
            float sphereDist = 2f;

            // SphereCast forward
            if (Physics.SphereCast(origin, sphereRadius, transform.forward, out RaycastHit hit, sphereDist))
            {
                // steer away from obstacle
                avoidance += hit.normal;
            }

            // Slight left SphereCast
            if (Physics.SphereCast(origin, sphereRadius, Quaternion.AngleAxis(-30, Vector3.up) * transform.forward, out RaycastHit hitL, sphereDist))
            {
                avoidance += hitL.normal;
            }

            // Slight right SphereCast
            if (Physics.SphereCast(origin, sphereRadius, Quaternion.AngleAxis(30, Vector3.up) * transform.forward, out RaycastHit hitR, sphereDist))
            {
                avoidance += hitR.normal;
            }

            Vector3 finalDir = desiredDir;

            if (avoidance != Vector3.zero)
            {
                Vector3 avoidDir = avoidance.normalized;
                finalDir = Vector3.Lerp(desiredDir, avoidDir, 0.7f).normalized;
            }
            // Apply movement
            if (rb != null)
            {
                Vector3 horizontalVelocity = new Vector3(
                    finalDir.x * runSpeed,
                    rb.linearVelocity.y,
                    finalDir.z * runSpeed
                );
                rb.linearVelocity = horizontalVelocity;
            }

            SmoothLookAt(targetWebNode.position, turnSpeed);
            PlayAnim(runAnimString);
        }

        public void Warp(Vector3 position) => StartCoroutine(FrameWarp(position));

        public void Warp(Transform t) => Warp(t.position);

        public IEnumerator FrameWarp(Vector3 p)
        {
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.angularVelocity = Vector3.zero;
                rb.velocity = Vector3.zero;
            }

            transform.position = p;

            yield return new WaitForEndOfFrame(); // safer to wait next frame before re-enabling physics
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.angularVelocity = Vector3.zero;
                rb.velocity = Vector3.zero;
            }
        }

        public bool didDamageWebThisFrame = false;

        private void HandleDamagingWeb()
        {
            if (rb != null)
                rb.linearVelocity = Vector3.zero;

            if (!didDamageWebThisFrame)
            {
                PlayAnim(destroyWebAnimString);

                StartCoroutine(StopDamagingWeb());
                didDamageWebThisFrame = true;
            }
            webDamageTimer -= Time.deltaTime;
        }

        public IEnumerator StopDamagingWeb()
        {
            yield return new WaitForSeconds(1.7f);
            PlaySound(attackSounds);
            if (targetWebNode != null && targetWebNode.webObject != null)
            {
                Destroy(targetWebNode.webObject);
            }
            else
            {
                Debug.LogWarning("Gonarch tried to destroy a web, but the web object was null!");
                if (targetWebNode == null)
                    Debug.LogWarning("Target web node was null!");
                else if (targetWebNode.webObject == null)
                    Debug.LogWarning("Target web node's web object was null!");
            }
            AdvanceCampaignPhase();
            // force walk to the next patrol node after destroying the web
            ChangeState(State.ForceWalkTo);
            hasForceWalkToTarget = true;
            if (campaignState == CampaignState.Phase3)
            {
                // rage music, final phase
                MusicPlayer.PlayMusic(9, false);
            }
            else if (campaignState == CampaignState.Phase4)
            {
                // no wait this is the last phase mb :3
                MusicPlayer.PlayMusic(4, false);
            }

            // find the first patrol node that matches the current campaign state
            if (campaignState != CampaignState.None && currentPatrolNode != null)
            {
                foreach (var node in patrolNodes)
                {
                    if (node.state == campaignState)
                    {
                        forceWalkToTarget = node.position;
                        break;
                    }
                }
            }

            noNoAttacky = true;
        }

        private void HandleForceWalkTo()
        {
            if (rb == null || !hasForceWalkToTarget)
            {
                hasForceWalkToTarget = false;
                noNoAttacky = false;
                didDamageWebThisFrame = false;
                ChangeState(State.Patrol);
                return;
            }

            if (stupid)
            {
                LookAt(new Vector3(79.99836f, 0.3494062f, -39.29903f), 999);
                return;
            }

            Vector3 dir = (forceWalkToTarget - transform.position);
            if (campaignState != CampaignState.Phase4) // this sucks and we all know it
            {
                dir.y = 0;
            }
            float dist = dir.magnitude;

            if (dist < 3f)
            {
                if (campaignState != CampaignState.Phase4)
                {
                    hasForceWalkToTarget = false;
                    noNoAttacky = false;
                    didDamageWebThisFrame = false;
                    ChangeState(State.Hunt);
                    Debug.Log("Gonarch reached forced walk target, resuming normal behavior.");
                }
                else
                {
                    PlayAnim(lairJump, true, 3.18f);
                    stupid = true;
                }
                return;
            }

            dir.Normalize();
            rb.linearVelocity = dir * walkSpeed;
            SmoothLookAt(forceWalkToTarget, turnSpeed);
            PlayAnim(walkAnimString);
        }

        /// <summary>
        /// Forces the Gonarch to walk to a specific position, ignoring other behaviors until reached.
        /// </summary>
        /// <param name="targetPosition">The position to walk to</param>
        public void ForceWalkTo(Vector3 targetPosition)
        {
            forceWalkToTarget = targetPosition;
            hasForceWalkToTarget = true;
            ChangeState(State.ForceWalkTo);
        }

        private bool ShouldScurryToWeb()
        {
            if (campaignState == CampaignState.None || !webNodes.ContainsKey(campaignState))
                return false;

            float healthPercentage = currentHealth;
            var currentWebNodes = webNodes[campaignState];

            foreach (var webNode in currentWebNodes)
            {
                if (healthPercentage <= webNode.healthNeededToScareGonarch)
                    return true;
            }

            return false;
        }

        private void SetWebTarget()
        {
            if (campaignState == CampaignState.None || !webNodes.ContainsKey(campaignState))
            {
                targetWebNode = null;
                return;
            }

            float healthPercentage = GetHealthPercentage();
            var currentWebNodes = webNodes[campaignState];

            // Find the first web node that matches our health threshold
            foreach (var webNode in currentWebNodes)
            {
                if (healthPercentage <= webNode.healthNeededToScareGonarch)
                {
                    targetWebNode = webNode;
                    break;
                }
            }
        }

        private void AdvanceCampaignPhase()
        {
            switch (campaignState)
            {
                case CampaignState.Phase1:
                    campaignState = CampaignState.Phase2;
                    break;

                case CampaignState.Phase2:
                    campaignState = CampaignState.Phase3;
                    break;

                case CampaignState.Phase3:
                    campaignState = CampaignState.Phase4;
                    break;

                case CampaignState.Phase4:
                    // ded after so no phase >:3
                    break;
            }

            // Reset web variables
            targetWebNode = null;
            isDamagingWeb = false;
            isScurryingToWeb = false;
        }

        public class GonarchMortar : MonoBehaviour
        {
            private AudioSource audioSource;
            public GameObject explosionEffectPrefab;
            public float explosionRadius = 4f;
            public float explosionForce = 700f;
            public float damage = 75f;
            public bool hasExploded = false;
            public Gonarch baseGon;

            public void Init()
            {
                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                    audioSource = gameObject.AddComponent<AudioSource>();
                Destroy(gameObject, 10f);
            }

            private void OnCollisionEnter(Collision collision)
            {
                if (hasExploded)
                    return;

                // Fast type checks and early outs
                if (baseGon != null)
                {
                    if (collision.gameObject.GetComponent<Gonarch>() != null)
                        return;
                }
                if (collision.gameObject.GetComponent<GonarchMortar>() != null)
                    return;
                if (collision.gameObject.GetComponent<RocketLauncher>() != null)
                    return;

                Explode();
            }

            private void Explode()
            {
                hasExploded = true; // Set first to avoid re-entry

                if (audioSource != null)
                    audioSource.Play();

                GameObject boom = Instantiate(
                    Plugin.Instance.mortarBoomPrefab,
                    transform.position,
                    Quaternion.identity
                );
                var ps = boom.GetComponentInChildren<ParticleSystem>();
                if (ps != null)
                    ps.Play();

                // Use a preallocated list to avoid array allocations if possible (Unity 2021+)
                Collider[] colliders = Physics.OverlapSphere(transform.position, explosionRadius);

                // Damage player if in range (single check, no loop)
                Transform playerRoot = GorillaTagger.Instance?.transform.root;
                if (playerRoot != null)
                {
                    for (int i = 0; i < colliders.Length; i++)
                    {
                        if (colliders[i].transform.root == playerRoot)
                        {
                            GTHealth.Instance.Damage(damage, GTHealth.DamageType.Acid);
                            break; // Only damage once
                        }
                    }
                }

                // Damage GNPCs (cache FindObjectsOfType result)
                GNPC[] gnpcs = FindObjectsOfType<GNPC>();
                Vector3 selfPos = transform.position;
                float radius = explosionRadius;
                float minDist = 0.01f;
                for (int i = 0, len = gnpcs.Length; i < len; i++)
                {
                    var gnpc = gnpcs[i];
                    if (gnpc == null || gnpc.IsDead)
                        continue;
                    float dist = Vector3.Distance(gnpc.transform.position, selfPos);
                    if (dist < radius)
                    {
                        float scaledDamage = damage / (dist > minDist ? dist : minDist);

                        // Avoid damaging the base Gonarch
                        Gonarch gonarch = gnpc as Gonarch;
                        if (gonarch != null && gonarch == baseGon)
                            continue;

                        gnpc.TakeDamage(scaledDamage);
                    }
                }

                // Damage player again if using GNPC.GlobalGorillaTransform (avoid duplicate if possible)
                float playerDist = Vector3.Distance(GNPC.GlobalGorillaTransform.position, selfPos);
                if (playerDist < radius)
                {
                    float scaledDamage = damage / (playerDist > minDist ? playerDist : minDist);
                    GTHealth.Instance.Damage(scaledDamage);
                }

                // Disable visuals
                Transform t = this.gameObject.transform;
                if (t.childCount > 0)
                {
                    var child = t.GetChild(0);
                    if (child != null)
                        child.gameObject.SetActive(false);
                }
                Destroy(gameObject, 5f);
            }
        }

        /// <summary>
        /// Debris or objects that the Gonarch uses her large sack to throw at the player.
        /// </summary>
        public class GonarchThrowable : MonoBehaviour
        {
            private static readonly List<GonarchThrowable> _instances = new List<GonarchThrowable>(64);
            public static IReadOnlyList<GonarchThrowable> Instances => _instances;

            private void OnEnable() => _instances.Add(this);

            private void OnDisable() => _instances.Remove(this);

            public float damage = 50f;
            public float explosionRadius = 6f;
            public AudioClip throwSound;
            public AudioClip hitSound;
            public AudioSource audioSource;
            public Gonarch Gonarch;
            public GameObject[] brokenParts;
            private bool hasHit = false;
            private bool hasThrown = false;

            public void Throw(Vector3 direction, float force, Gonarch gonarch)
            {
                Gonarch = gonarch;
                Physics.IgnoreCollision(GetComponent<Collider>(), Gonarch.gameObject.GetComponent<Collider>(), true);

                audioSource = GetComponent<AudioSource>();
                if (audioSource == null)
                    audioSource = gameObject.AddComponent<AudioSource>();

                if (throwSound != null)
                    audioSource.PlayOneShot(throwSound);

                Rigidbody rb = GetComponent<Rigidbody>();
                if (rb == null)
                    rb = gameObject.AddComponent<Rigidbody>();

                rb.isKinematic = false;
                rb.AddForce(direction * force, ForceMode.VelocityChange);

                StartCoroutine(WaitUntilAbleToThrow());
            }

            private IEnumerator WaitUntilAbleToThrow()
            {
                yield return new WaitForSeconds(0.1f);
                hasThrown = true;
            }

            private void OnCollisionEnter(Collision collision)
            {
                if (hasHit || !hasThrown)
                    return;
                if (collision.gameObject.GetComponent<Gonarch>() != null)
                    return;

                hasHit = true;

                if (hitSound != null && audioSource != null)
                    audioSource.PlayOneShot(hitSound);

                // Damage player
                if (collision.gameObject.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(damage);
                }
                else
                {
                    // Damage NPCs except Gonarch
                    GNPC gnpc = collision.gameObject.GetComponent<GNPC>();
                    if (gnpc != null && gnpc != Gonarch)
                        gnpc.TakeDamage(damage);
                }

                Collider[] colliders = Physics.OverlapSphere(transform.position, explosionRadius);

                for (int i = 0; i < colliders.Length; i++)
                {
                    Collider hit = colliders[i];
                    Transform root = hit.transform.root;
                    Rigidbody rb = hit.attachedRigidbody;

                    if (root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(damage);
                        continue;
                    }
                }

                // find all gnpcs, and damage them based on distance
                GNPC[] gnpcs = FindObjectsOfType<GNPC>();
                foreach (var gnpc in gnpcs)
                {
                    if (gnpc == null || gnpc.IsDead)
                        continue;
                    float distance2 = Vector3.Distance(gnpc.transform.position, transform.position);
                    if (distance2 < explosionRadius)
                    {
                        float scaledDamage = damage / Mathf.Max(distance2, 0.01f); // prevent divide by zero

                        Gonarch? gonarch = gnpc.gameObject.GetComponent<Gonarch>();
                        if (gonarch != null)
                        {
                            if (gonarch == Gonarch)
                                continue;
                        }

                        gnpc.TakeDamage(scaledDamage);
                    }
                }

                float distance = Vector3.Distance(
                    GNPC.GlobalGorillaTransform.position,
                    transform.position
                );
                if (distance < explosionRadius)
                {
                    float scaledDamage = damage / Mathf.Max(distance, 0.01f); // prevent divide by zero
                    GTHealth.Instance.Damage(scaledDamage);
                }

                DisableThrowable();
                BreakApart();
            }

            private void DisableThrowable()
            {
                Collider col = GetComponent<Collider>();
                if (col != null)
                    col.enabled = false;

                Rigidbody rb = GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = true;
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }

            private void BreakApart()
            {
                if (brokenParts == null || brokenParts.Length == 0)
                    return;

                foreach (var part in brokenParts)
                {
                    if (part == null)
                        continue;

                    Collider partCol = part.GetComponent<Collider>();
                    if (partCol != null)
                        partCol.enabled = true;

                    Rigidbody partRb = part.GetComponent<Rigidbody>();
                    if (partRb == null)
                        partRb = part.AddComponent<Rigidbody>();

                    partRb.isKinematic = false;
                    partRb.AddExplosionForce(200f, transform.position, 5f);
                    partRb.transform.SetParent(null, true);
                }

                Destroy(gameObject);
            }
        }
    }

    public class GonarchFoot : MonoBehaviour
    {
        public Gonarch gonarch;
        private AudioSource audioSource;

        private void Init()
        {
            audioSource = gonarch.audioSource;
        }

        public void Footstep()
        {
            if (
                gonarch != null
                && gonarch.footstepSounds != null
                && gonarch.footstepSounds.Length > 0
            )
            {
                AudioClip clip = gonarch.footstepSounds[
                    UnityEngine.Random.Range(0, gonarch.footstepSounds.Length)
                ];
                if (clip != null && audioSource != null)
                    audioSource.PlayOneShot(clip);
            }
        }
    }
}