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

using BepInEx.Logging;
using GorillaLocomotion;
using GPhys.Abstracts;

using GPhys.Abstracts;
using GPhys.Types.Achievements;
using GPhys.Types.Campaign;
using GPhys.Types.Patches;
using Photon.Realtime;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations.Rigging;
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
        public static Gonarch CampaignInstance = null;

        public override string NpcClass => "Xen-DangerousPlayer";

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
            LaunchChildAttack,
            SlamAttack,
            BallsackMortarAttack,
            HeadcrabSwarm,
            ChargeAttack,
            Taunt,
            IncrementalFollow,
            Nothing,
        }

        private State currentState = State.Intro;
        private State previousState;

		private const float SourceToUnityUnit = 0.01905f; 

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
        public int maxChildren = 300;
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
        public static AudioClip gaySex1;
        public static AudioClip gaySex2; // amazing names :3

        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 8f;
        private bool mindControlMeleeAttacking = false;
        private bool mindControlMortarAttacking = false;
        private bool mindControlSpawnCrabAttacking = false;
        private Transform fallbackTarget;
        private bool mindControlMeleeDebounce = false;
        private bool mindControlMortarDebounce = false;
        private bool mindControlSpawnDebounce = false;
        private bool mindControlLaunchChildAttacking = false;
        private bool mindControlSlamAttacking = false;
        private bool mindControlBallsackMortarAttacking = false;
        private bool mindControlHeadcrabSwarmAttacking = false;
        private bool mindControlChargeAttacking = false;
        private bool mindControlTauntAttacking = false;
        private bool mindControlLaunchChildDebounce = false;
        private bool mindControlSlamDebounce = false;
        private bool mindControlBallsackMortarDebounce = false;
        private bool mindControlHeadcrabSwarmDebounce = false;
        private bool mindControlChargeDebounce = false;
        private bool mindControlTauntDebounce = false;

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

        public bool stayInPlace = false; // limits attacks to all ranged attacks, and the gonarch will not move.
        public bool incrementalFollow = false;
        public Transform currentIFTarget;
        public Dictionary<Transform, string> IFTargets = new Dictionary<Transform, string>(); // transform is target, string is the animation that plays once reaching
        public Dictionary<Transform, float> IFTargetTimes = new Dictionary<Transform, float>(); // length of anims
        public Dictionary<Transform, Action> IFTargetActions = new Dictionary<Transform, Action>(); // action to perform after reaching target
        public Dictionary<Transform, float> IFTargetAttackSections = new Dictionary<Transform, float>(); // once reaching the point, it will turn on stay in place and then once the health is below this value, it will continue

        public string idleAnimString = "gonarch_reference_skeleton_idle";
        public string walkAnimString = "gonarchfattywalk";
        public string runAnimString = "gonarch_reference_skeleton_a_run_N";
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

        public enum NonCampaignStages
        {
            Phase1,
            Phase2,
            Phase3,
            Phase4,
        }
        public NonCampaignStages CurrentNCPhase;

        public class GonarchIKFoot : MonoBehaviour
        {
            public Transform footTransform;
            public Transform ikTarget;
            public LayerMask groundMask;
            public float rayDistance = 12f;
            public float stickSpeed = 12f;
            public Gonarch parentGonarch;

            private Vector3 lastGroundedPos;
            private Vector3 parentOffset;

            private void Start()
            {
                if (ikTarget == null || footTransform == null)
                {
                    Debug.LogError($"[GonarchIKFoot] Missing ikTarget or footTransform on {gameObject.name} in scene {gameObject.scene.name}");
                    enabled = false;
                    return;
                }
                lastGroundedPos = ikTarget.position;
                parentOffset = ikTarget.position - footTransform.parent.position;
                PhysicsScene physicsScene = parentGonarch.gameObject.scene.GetPhysicsScene();
            }

            private void FixedUpdate()
            {
                RaycastHit hit;

                // do a spherecast instead of a raycast
                // only update ikTarget's Y position if we hit something
                if (Physics.Raycast(footTransform.position, Vector3.down, out hit, int.MaxValue, groundMask))
                {
                    Vector3 targetPos = new Vector3(ikTarget.position.x, hit.point.y, ikTarget.position.z);
                    ikTarget.position = targetPos;
                    lastGroundedPos = ikTarget.position;
                    /*  VisualDebug.Instance.DrawSphere(name + "_GonarchFootIK", hit.point, 0.3f, Color.green, 0.05f);
                      VisualDebug.Instance.DrawSphere(name + "_GonarchFootIK_HitNormal", hit.point + hit.normal * 0.5f, 0.1f, Color.blue, 0.05f);
                      VisualDebug.Instance.DrawLine(name + "_GonarchFootIK_Ray", footTransform.position, hit.point, Color.yellow, 0.05f);
                      VisualDebug.Instance.DrawSphere(name + "_GonarchFootIK_RayEnd", footTransform.position + Vector3.down * rayDistance, 0.2f, Color.cyan, 0.05f);
                      // draw start
                      VisualDebug.Instance.DrawSphere(name + "_GonarchFootIK_RayStart", footTransform.position, 0.2f, Color.magenta, 0.05f);*/
                }
                else
                {
                    // no ground detected, slowly return to last grounded position
                    ikTarget.position = lastGroundedPos;
                    //  VisualDebug.Instance.DrawSphere(name + "_GonarchFootIK", ikTarget.position, 0.3f, Color.red, 0.05f);
                }
            }
        }

        public enum GonarchFootType
        {
            FLeft,
            BLeft,
            FRight,
            BRight
        }

        public Dictionary<GonarchFootType, GonarchIKFoot> ikFeet = new Dictionary<GonarchFootType, GonarchIKFoot>();
        public List<GonarchIKFoot> ikFeetList = new List<GonarchIKFoot>();

        public AudioClip introClip;

        public string currentAnimation = string.Empty;

        public List<Headcrab> childrenGonarch = new List<Headcrab>();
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

        public class GonarchSpawnNode : MonoBehaviour
        {
            public bool isUsed = false;
            public Animator animator;
            public Gonarch parentGonarch;
            public bool finalNode = false;
            public Action OnButtonPress;

            public void Update()
            {
                if (!isUsed)
                {
                    if ((HEVSuit.Instance.leftHEVHand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f
                        && Vector3.Distance(HEVSuit.Instance.leftHEVHand.handTransform.position, this.transform.position) < 2f) || (HEVSuit.Instance.rightHEVHand.manager.GetInput(HEVSuit.HEVHand.HEVInput.HEVHandInputType.Trigger) > 0.5f
                        && Vector3.Distance(HEVSuit.Instance.rightHEVHand.handTransform.position, this.transform.position) < 2f))
                    {
                        Activate();
                    }
                }
            }

            public void Activate()
            {
                isUsed = true;
                animator.Play("ActivateCrystal");
                OnButtonPress?.Invoke();
                parentGonarch.spawnNodes.Remove(this);
            }
        }

        public List<GonarchSpawnNode> spawnNodes = new List<GonarchSpawnNode>();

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
        public AudioClip[] GonarchLairSounds;
        public List<Transform> Feet;
        public GameObject FootstepPrefab;
        public ParticleSystem IntroParticle;

        #endregion Campaign Variables

        protected override void Start()
        {
            maxHealth = 15000f;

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

            cameraDistance = 25f;
            cameraHeight = 2f;

            fallbackTarget = new GameObject("GonarchFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            IntroParticle = findBone("Escape").GetComponent<ParticleSystem>();

            for (int i = 0; i < PoolSize; i++)
            {
                var obj = Instantiate(FootstepPrefab, Vector3.zero, _identity);
                obj.SetActive(false);
                _pool.Enqueue(obj);
            }

            if (animator == null)
                Debug.LogError("[Gonarch] Initialization error: Animator component is missing from this GameObject or its children. Gonarch will not animate properly without it.");

            if (audioSource == null)
                Debug.LogError("[Gonarch] Initialization error: AudioSource component is missing from this GameObject. Gonarch will not play sounds (footsteps, attacks, etc.).");

            if (rb == null)
                Debug.LogError("[Gonarch] Initialization error: Rigidbody component is missing from this GameObject. Gonarch will not move physically and may fall through the ground.");

            if (GorillaTagger.Instance != null)
                playerTransform = GorillaTagger.Instance.transform;

            // find all children (and deeper) named "Foot"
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

                    var foot = child.gameObject.AddComponent<GonarchFoot>();
                    foot.gonarch = this;
                    foot.gameObject.layer = 2; // Ignore Raycast layer

                    var source = child.gameObject.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.volume = 5f;
                    source.spatialBlend = 1f;
                    source.maxDistance = 40f;
                    foot.audioSource = source;

                    Feet.Add(child);
                }
                if (child.name.IndexOf("target", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    try
                    {
                        string footStart = child.name.Replace("_target", "");
                        var ikFoot = child.gameObject.AddComponent<GonarchIKFoot>();
                        ikFoot.ikTarget = child;
                        int mixedLayers = ~(1 << 2); // everything except Ignore Raycast layer
                        ikFoot.groundMask = mixedLayers;
                        ikFoot.footTransform = this.FindBone(footStart + "Caster", ikFoot.transform.parent.parent);
                        string casterName = footStart + "Caster";

                        // Type 1: Search entire gonarch
                        ikFoot.footTransform = this.FindBone(casterName, this.transform);

                        // Type 2: Alternative Find method
                        if (ikFoot.footTransform == null)
                            ikFoot.footTransform = findBone(casterName);

                        // Type 3: Search children of the foot's parent
                        if (ikFoot.footTransform == null && child.parent != null)
                            ikFoot.footTransform = this.FindBone(casterName, child.parent);

                        // Type 4: Search siblings of the foot
                        if (ikFoot.footTransform == null && child.parent != null)
                        {
                            foreach (Transform sibling in child.parent)
                            {
                                if (sibling.name.Contains("Caster"))
                                {
                                    ikFoot.footTransform = sibling;
                                    break;
                                }
                            }
                        }

                        // Type 5: Search ancestors recursively
                        if (ikFoot.footTransform == null)
                        {
                            Transform current = child.parent;
                            while (current != null)
                            {
                                Transform found = current.Find(casterName);
                                if (found != null)
                                {
                                    ikFoot.footTransform = found;
                                    break;
                                }
                                current = current.parent;
                            }
                        }

                        // Type 6: Partial name match anywhere in hierarchy
                        if (ikFoot.footTransform == null)
                        {
                            Transform[] allChildren = this.GetComponentsInChildren<Transform>();
                            foreach (Transform t in allChildren)
                            {
                                if (t.name.Contains("Caster"))
                                {
                                    ikFoot.footTransform = t;
                                    break;
                                }
                            }
                        }

                        ikFeetList.Add(ikFoot);

                        if (ikFoot.footTransform != null)
                            Debug.Log("[Gonarch] Added GonarchIKFoot to " + child.name + " Foot Start: " + footStart);
                        else
                            Debug.LogWarning("[Gonarch] Failed to find foot caster for " + child.name + " Foot Start: " + footStart);
                    }
                    catch (Exception e)
                    {
                        Debug.LogError("[Gonarch] Failed to add GonarchIKFoot to " + child.name + ": " + e.Message);
                    }
                }
            }

            if (CampaignManager.IsInCampaignMode())
            {
                campaignState = CampaignState.Phase1;
                patrolNodes = CampaignManager.Instance.GetGonarchPatrolNodes();
                if (patrolNodes != null && patrolNodes.Count > 0)
                    currentPatrolNode = patrolNodes[0];
                else
                    currentPatrolNode = null;

                CampaignInstance = this;

                // find web nodes in the scene
                webNodes = CampaignManager.Instance.GetGonarchWebNodes();
            }
            else
            {
                hasBeenAttackedYet = true; // if not in campaign mode, gonarch is always aggressive
            }

            if (!CampaignManager.Instance.isInCampaignMode)
            {
                CurrentNCPhase = NonCampaignStages.Phase1;
                PlayAnim(introAnimString);
                finishedPlayingIntroAnimation = false;
                MusicPlayer.PlayMusic(9, true);
                this.DelayedAction(6f, () => PlaySound(new AudioClip[] { GonarchLairSounds[7] }));
                StartCoroutine(
    WaitAndInvoke(
        () =>
        {
            finishedPlayingIntroAnimation = true;
        },
        10f
    )
);
            }
            else
            {
                // do not play intro animation in campaign mode, we have a thing where the gonarch needs to be summoned and then it starts the intro
                PlayAnim("gonarch_reference_skeleton_Intro_Before");
                spawnNodes = CampaignManager.Instance.GetSpawnNodes(this);
                spawnNodes.First((n) => n.finalNode).OnButtonPress += () =>
                {
                    this.DelayedAction(0.1f, () => CameraMovement());
                };
            }

            SetRandomPatrolTarget();
            base.Start();
        }

        public void CampaignStart()
        {
            MusicPlayer.PlayMusic(9, true);
            PlayAnim("thegoon", true, 15.417f);
            finishedPlayingIntroAnimation = false;
            StartCoroutine(
    WaitAndInvoke(
        () =>
        {
            finishedPlayingIntroAnimation = true;
        },
        15.417f
    )
);
        }

        public bool skibidiSkibidiHawkTuahRizz = false;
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
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 2f, 15f, 50f);
            }
        }

        private void HandleMindControlInput()
        {
            if (!mindControl) return;
            if (!finishedPlayingIntroAnimation) return;
            if (isAttacking || isMortaring || isLayingCrab) return;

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
                    currentState = State.Hunt;
                    mindControlSpeed = runSpeed;
                }
                else
                {
                    currentState = State.Patrol;
                    mindControlSpeed = walkSpeed;
                }
            }
            else if (!mindControlMeleeAttacking && !mindControlMortarAttacking && !mindControlSpawnCrabAttacking &&
                     !mindControlLaunchChildAttacking && !mindControlSlamAttacking && !mindControlBallsackMortarAttacking &&
                     !mindControlHeadcrabSwarmAttacking && !mindControlChargeAttacking && !mindControlTauntAttacking)
            {
                currentState = State.Idle;
            }

            // Keyboard bindings for new attacks
            mindControlLaunchChildAttacking = keyboard.qKey.isPressed;
            mindControlSlamAttacking = keyboard.eKey.isPressed;
            mindControlBallsackMortarAttacking = keyboard.rKey.isPressed;
            mindControlHeadcrabSwarmAttacking = keyboard.tKey.isPressed;
            mindControlChargeAttacking = keyboard.fKey.isPressed;
            mindControlTauntAttacking = keyboard.gKey.isPressed;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlMeleeAttacking = mouse.leftButton.isPressed;
                mindControlMortarAttacking = mouse.rightButton.isPressed;
                mindControlSpawnCrabAttacking = mouse.middleButton.isPressed;

                // Existing mouse attacks
                if (mindControlMeleeAttacking && !mindControlMeleeDebounce)
                {
                    mindControlMeleeDebounce = true;
                    currentState = State.Attack;
                    StartNamedCoroutine("GonarchAttack", PerformMeleeAttack());
                }
                else if (!mindControlMeleeAttacking)
                {
                    mindControlMeleeDebounce = false;
                }

                if (mindControlMortarAttacking && !mindControlMortarDebounce)
                {
                    mindControlMortarDebounce = true;
                    currentState = State.MortarAttack;
                    StartNamedCoroutine("GonarchMortar", PerformMortarAttack());
                }
                else if (!mindControlMortarAttacking)
                {
                    mindControlMortarDebounce = false;
                }

                if (mindControlSpawnCrabAttacking && !mindControlSpawnDebounce)
                {
                    mindControlSpawnDebounce = true;
                    currentState = State.LayCrab;
                    StartNamedCoroutine("GonarchLayCrab", PerformLayCrab());
                }
                else if (!mindControlSpawnCrabAttacking)
                {
                    mindControlSpawnDebounce = false;
                }
            }

            // New keyboard attack handlers
            if (mindControlLaunchChildAttacking && !mindControlLaunchChildDebounce)
            {
                mindControlLaunchChildDebounce = true;
                currentState = State.LaunchChildAttack;
                StartNamedCoroutine("GonarchLaunchChild", PerformLaunchChildAttack());
            }
            else if (!mindControlLaunchChildAttacking)
            {
                mindControlLaunchChildDebounce = false;
            }

            if (mindControlSlamAttacking && !mindControlSlamDebounce)
            {
                mindControlSlamDebounce = true;
                currentState = State.SlamAttack;
                StartNamedCoroutine("GonarchSlam", PerformSlamAttack());
            }
            else if (!mindControlSlamAttacking)
            {
                mindControlSlamDebounce = false;
            }

            if (mindControlBallsackMortarAttacking && !mindControlBallsackMortarDebounce)
            {
                mindControlBallsackMortarDebounce = true;
                currentState = State.BallsackMortarAttack;
                StartNamedCoroutine("GonarchBallsackMortar", PerformBallsackMortarAttack());
            }
            else if (!mindControlBallsackMortarAttacking)
            {
                mindControlBallsackMortarDebounce = false;
            }

            if (mindControlHeadcrabSwarmAttacking && !mindControlHeadcrabSwarmDebounce)
            {
                mindControlHeadcrabSwarmDebounce = true;
                currentState = State.HeadcrabSwarm;
                StartNamedCoroutine("GonarchHeadcrabSwarm", PerformHeadcrabSwarm());
            }
            else if (!mindControlHeadcrabSwarmAttacking)
            {
                mindControlHeadcrabSwarmDebounce = false;
            }

            if (mindControlChargeAttacking && !mindControlChargeDebounce)
            {
                mindControlChargeDebounce = true;
                currentState = State.ChargeAttack;
                StartNamedCoroutine("GonarchChargeAttack", PerformChargeAttack());
            }
            else if (!mindControlChargeAttacking)
            {
                mindControlChargeDebounce = false;
            }

            if (mindControlTauntAttacking && !mindControlTauntDebounce)
            {
                mindControlTauntDebounce = true;
                currentState = State.Taunt;
                StartNamedCoroutine("GonarchTaunt", PerformTaunt());
            }
            else if (!mindControlTauntAttacking)
            {
                mindControlTauntDebounce = false;
            }
        }
        private void HandleMindControlMovement()
        {
            if (!mindControl) return;
            if (isAttacking || isMortaring || isLayingCrab) return;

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

                if (rb != null && worldMovement.sqrMagnitude > 0.01f)
                {
                    Vector3 movement = worldMovement * mindControlSpeed;
                    rb.linearVelocity = new Vector3(movement.x, rb.linearVelocity.y, movement.z);

                    // Clear the base GNPC rotation system to prevent conflicts
                    currentTargetLookAt = Vector3.zero;
                    currentLookAtTime = 0f;

                    Quaternion targetRotation = Quaternion.LookRotation(worldMovement, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }
            }
            else if (rb != null)
            {
                rb.linearVelocity = new Vector3(0, rb.linearVelocity.y, 0);
            }
        }

        private Transform FindNearestGNPCForAttack()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;
            float attackRangeSqr = attackRange * attackRange;

            for (int i = 0; i < Plugin.SpawnedGNPCs_GNPCType.Count; i++)
            {
                var npc = Plugin.SpawnedGNPCs_GNPCType[i];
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
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        public void CameraMovement()
        {
            Transform cam = CampaignManager.Instance.findGonarchCamera();
            cam.GetChild(0).transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            GlobalEffects.ScreenEffects.Instance.FollowObject(cam.transform.GetChild(0).gameObject, true);
            GameObject gonTele = GameObject.Find("TempTelle");
            gonTele.GetComponent<AudioSource>().PlayOneShot(GonarchLairSounds[2]);
            gonTele.GetComponent<AudioSource>().volume = 0.7f;

            // get all children named something like "Flame-2-Particles"

            ParticleSystem[] parts = gonTele.GetComponentsInChildren<ParticleSystem>();
            ParticleSystem explosion = null;
            for (int i = 0; parts != null && i < parts.Length; i++)
            {
                if (parts[i].gameObject.name.IndexOf("Flame-2-Particles", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    parts[i].Play();
                }
                else if (parts[i].gameObject.name.IndexOf("BigExplosion", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    explosion = parts[i];
                }
            }

            this.DelayedAction(0.5f, () =>
            {
                gonTele.GetComponent<AudioSource>().Play();
            });
            this.DelayedAction(1f, () =>
            {
                PlaySound(new AudioClip[] { attackSounds[1] });
            });
            this.DelayedAction(3f, () =>
            {
                CampaignStart();
                this.DelayedAction(6f, () => PlaySound(new AudioClip[] { GonarchLairSounds[7] }));

                this.DelayedAction(5.91f, () =>
                {
                    gonTele.GetComponent<AudioSource>().PlayOneShot(GonarchLairSounds[3]);
                });

                this.DelayedAction(9.21f, () =>
                {
                    if (cam == null)
                    {
                        Debug.Log("Camera was destroyed before callback");
                        return;
                    }
                    Debug.Log("Applying physics to cam");
                    GlobalEffects.ScreenEffects.Instance.HidePlayerAndCosmetics();

                    Animator anim = cam.GetComponent<Animator>();
                    if (anim != null) Destroy(anim);

                    Rigidbody rb = cam.AddComponent<Rigidbody>();
                    if (rb == null)
                    {
                        Debug.Log("Failed to add Rigidbody");
                        return;
                    }

                    gonTele.GetComponent<AudioSource>().Stop();
                    gonTele.GetComponent<AudioSource>().PlayOneShot(GonarchLairSounds[4]);

                    gonTele.transform.GetChild(0).gameObject.SetActive(true);
                    gonTele.transform.GetChild(1).gameObject.SetActive(false);
                    // get all of the rigidbodies in gontele child 0 and add a bit of force to them out from the center
                    List<Rigidbody> ls = gonTele.transform.GetChild(0).GetComponentsInChildren<Rigidbody>().ToList();
                    //foreach (Rigidbody r in gonTele.transform.GetChild(0).GetComponentsInChildren<Rigidbody>())
                    for (int i = 0; i < ls.Count; i++)
                    {
                        Rigidbody r = ls[i];
                        Vector3 dir = (r.transform.position - gonTele.transform.position).normalized;
                        r.AddForce(dir * 5f, ForceMode.VelocityChange);
                    }

                    BoxCollider sc = cam.AddComponent<BoxCollider>();
                    sc.size = new Vector3(0.2f, 0.2f, 0.2f);

                    rb.mass = 2f;
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    rb.includeLayers = ~0;

                    Plugin.Instance.IgnoreAllPlayerColliders(GorillaTagger.Instance.gameObject, sc);

                    Vector3 forceDirection = (cam.right + cam.up * 0.4f + (-cam.GetChild(0).forward * 0.9f)).normalized;
                    rb.AddForce(forceDirection * 5.6f, ForceMode.VelocityChange);

                    skibidiSkibidiHawkTuahRizz = true;
                    Debug.Log("Physics applied successfully");
                    GlobalEffects.ScreenEffects.Instance.FlashScreen(0.8f, Color.red);
                    GlobalEffects.ScreenEffects.Instance.RestartFollowing(true);

                    PlaySound(new AudioClip[] { painSounds[3] });
                    explosion.Play();

                    this.DelayedAction(3f, () =>
                    {
                        GlobalEffects.ScreenEffects.Instance.StopFollowingObject();
                        skibidiSkibidiHawkTuahRizz = false;
                        GlobalEffects.ScreenEffects.Instance.ShowPlayerAndCosmetics();
                    });
                });
            });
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

            if (!CampaignManager.IsInCampaignMode())
            {
                NonCampaignHealthManager();
            }

            if (mindControl)
            {
                if (mindControlCamera == null)
                {
                    CreateMindControlCamera();
                }
                HandleMindControlCameraInput();
                HandleMindControlInput();

                // Set fallback target for mind control
                if (mindControlCamera != null)
                {
                    Vector3 forwardPosition = transform.position + transform.forward * 8f;
                    if (fallbackTarget != null)
                    {
                        fallbackTarget.position = forwardPosition;
                        playerTransform = fallbackTarget;
                    }
                }

                // Handle mind control attack targeting
                if (mindControlMeleeAttacking || mindControlMortarAttacking)
                {
                    var nearestGNPC = FindNearestGNPCForAttack();
                    if (nearestGNPC != null)
                    {
                        playerTransform = nearestGNPC;
                    }
                }

                HandleCurrentState();
                return;
            }
            else
            {
                if (mindControlCamera != null)
                {
                    DestroyMindControlCamera();
                }

                if (GorillaTagger.Instance != null)
                    playerTransform = GorillaTagger.Instance.transform;
            }

            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
        }
        public void NonCampaignHealthManager()
        {
            // this just plays music and advances the gonarch through phases based on health, doesnt actually do anything fancy
            if (isDead)
                return;

            if (CurrentNCPhase == NonCampaignStages.Phase1 && currentHealth <= maxHealth * 0.75f) // health would be under 11250
            {
                CurrentNCPhase = NonCampaignStages.Phase2;
                MusicPlayer.FadeOut(5, true);
            }
            if (CurrentNCPhase == NonCampaignStages.Phase2 && currentHealth <= maxHealth * 0.5f) // health would be under 7500
            {
                CurrentNCPhase = NonCampaignStages.Phase3;
                MusicPlayer.PlayMusic(67, false);
                MusicPlayer.FadeIn(3, 1f);
            }
            if (CurrentNCPhase == NonCampaignStages.Phase3 && currentHealth <= maxHealth * 0.25f) // health would be under 3750
            {
                CurrentNCPhase = NonCampaignStages.Phase4;
                MusicPlayer.CrossFade(4, 5);
            }
        }

        public override void FixedUpdate()
        {
            if (skibidiSkibidiHawkTuahRizz)
            {
                ManageCameraRigidbodyMovement();
            }

            base.FixedUpdate();

            if (isDead) return;

            if (mindControl && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
            }
        }

        public void ManageCameraRigidbodyMovement()
        {
            Transform thing = CampaignManager.Instance.findGonarchCamera();
            thing.transform.GetChild(0).LookAt(new Vector3(-22.654f, -1.8f, 4.255f));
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
            if (currentState == State.Intro || currentState == State.IncrementalFollow || currentState == State.Nothing)
                return;

            if (mindControl)
            {
                if (fallbackTarget != null)
                {
                    Vector3 forwardPosition = transform.position + transform.forward * 8f;
                    fallbackTarget.position = forwardPosition;
                    playerTransform = fallbackTarget;
                    lastKnownTargetPosition = forwardPosition;
                }
                return;
            }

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

            if(isSpooking)
            {
                return;
            }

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

            if (currentState != State.Intro && currentState != State.Nothing)
            {
                if (playerTransform != null && dist < 9 && previousState != State.DamagingWeb)
                {
                    hasBeenAttackedYet = true;
                    // I know we technically havent been attacked yet, but if the player is close enough to the gonarch, it should be aggressive
                    // if you were a mom would you just let a stranger walk up to you and poke you?
                }
            }

            if (incrementalFollow && IFTargets.Count > 0 && currentState != State.IncrementalFollow &&
    currentState != State.Intro && currentState != State.Dead)
            {
                if (currentIFTarget == null)
                {
                    SetNextIncrementalTarget();
                }
                if (currentIFTarget != null)
                {
                    ChangeState(State.IncrementalFollow);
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
                        if (Random.Range(0, 3) == Random.Range(0, 3))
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

            if (isSpooking)
            {
                return;
            }

            if (stayInPlace && (newState == State.Attack || newState == State.ChargeAttack || newState == State.SlamAttack))
            {
                // Stay in current state or switch to Hunt if valid ranged attacks are available
                return;
            }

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

        private int PoolSize = 32;
        private readonly Queue<GameObject> _pool = new Queue<GameObject>();
        private static readonly Quaternion _identity = Quaternion.identity;

        public void Footstep(Vector3 position)
        {
            if (_pool.Count == 0) return;

            var obj = _pool.Dequeue();
            obj.transform.position = position;
            obj.SetActive(true);

            this.DelayedAction(2f, () =>
            {
                obj.SetActive(false);
                _pool.Enqueue(obj);
            });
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
                    didDamageWebThisFrame = false; 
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

                case State.IncrementalFollow:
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

                case State.IncrementalFollow:
                    HandleIncrementalFollow();
                    break;

                case State.Taunt:
                    HandleTaunt();
                    break;
            }
        }

        public bool isSpooking = false;
        public bool didSpookFirst = false;
        public bool didSpookLast = false;
        public void Spook(bool isSecond)
        {
            GameObject Spook = CampaignManager.Instance.getSpookNodes(isSecond);
            if(!isSecond)
            {
                if (didSpookFirst)
                {
                    return;
                }
                didSpookFirst = true;
                this.rb.isKinematic = true;
                // teleport to spook
                Warp(new Vector3(22.5735f, -1.508f, -99.33f), false);
                this.transform.rotation = Spook.transform.rotation;
                PlayAnim("gonarch_reference_skeleton_c4a2c_finalchase_reach1");
                isSpooking = true;
                stayInPlace = true;          
            }
            else
            {
                if (didSpookLast)
                {
                    return;
                }
                didSpookLast = true;
                this.rb.isKinematic = true;
                // teleport to spook
                Warp(Spook.transform, false);
                this.transform.rotation = Spook.transform.rotation;
                float delay = 2.03f;
                this.DelayedAction(delay, () => PlaySound(alertSounds));
                this.DelayedAction(delay, () => MusicPlayer.PlayMusic(67));
                PlayAnim("gonarch_reference_skeleton_c4a2b_crystal_ambush", true, 4.04f);
                isSpooking = true;
                stayInPlace = true;
            }
        }

        public void StartAscension()
        {
            // using incremental follow to go through the ascension sequence
            incrementalFollow = true;
            // set stuff
            IFTargets.Clear();
            IFTargetTimes.Clear();
            currentIFTarget = null;

            Transform firstPoint = GameObject.Find("tnum1")?.transform;
            Transform secondPoint = GameObject.Find("tnum2")?.transform;
            Transform thirdPoint = GameObject.Find("tnum3")?.transform;
            Transform fourthPoint = GameObject.Find("tnum4")?.transform;

            // Add null checks
            if (firstPoint == null || secondPoint == null || thirdPoint == null || fourthPoint == null)
            {
                Debug.LogError("[Gonarch] StartAscension: One or more target points not found in scene!");
                Debug.LogError($"tnum1: {(firstPoint != null ? "Found" : "NULL")}");
                Debug.LogError($"tnum2: {(secondPoint != null ? "Found" : "NULL")}");
                Debug.LogError($"tnum3: {(thirdPoint != null ? "Found" : "NULL")}");
                Debug.LogError($"tnum4: {(fourthPoint != null ? "Found" : "NULL")}");
                incrementalFollow = false;
                return;
            }

            IFTargets.Add(firstPoint, "gonarch_reference_skeleton_c4a2b_crystal_jump");
            IFTargetTimes.Add(firstPoint, 3.18f);
            IFTargets.Add(secondPoint, "gonarch_reference_skeleton_c4a2b_ledge_exit");
            IFTargetTimes.Add(secondPoint, 4.14f);
            IFTargets.Add(thirdPoint, "gonarch_reference_skeleton_c4a2b_crystal_enter");
            IFTargetTimes.Add(thirdPoint, 3.13f);
            IFTargets.Add(fourthPoint, "gonarch_reference_skeleton_c4a2c_final_fall");
            IFTargetTimes.Add(fourthPoint, 8.18f);

            PlayAnimBeforeFirst = true;

            Debug.Log("[Gonarch] StartAscension: Setup complete, starting incremental follow");
            // start at the beginning
            ChangeState(State.IncrementalFollow);
            SetNextIncrementalTarget();
        }

        public float lastTimeIncrementalFollowCheck = 0f;
        public bool PlayAnimBeforeFirst = true;
        private bool isPlayingTargetAnimation = false;
        private float animationEndTime = 0f;
        private bool waitingForTeleport = false; // ADD THIS LINE

        /// chatgpt cuz im LAZY
        private void HandleIncrementalFollow()
        {
            if (currentIFTarget == null || rb == null)
            {
                Debug.Log("[Gonarch] HandleIncrementalFollow: Setting next target");
                SetNextIncrementalTarget();
                if (currentIFTarget == null)
                {
                    Debug.Log("[Gonarch] HandleIncrementalFollow: No targets available, switching to Patrol");
                    ChangeState(State.Patrol);
                    return;
                }
            }

            // Handle initial animation
            if (PlayAnimBeforeFirst)
            {
                // teleport and rotate and play anim
                Warp(currentIFTarget.position);
                transform.rotation = currentIFTarget.rotation;
                rb.linearVelocity = Vector3.zero;

                string animToPlay = IFTargets[currentIFTarget];
                if (!string.IsNullOrEmpty(animToPlay))
                {
                    Debug.Log($"[Gonarch] Playing initial animation: {animToPlay}");
                    PlayAnim(animToPlay, true, IFTargetTimes[currentIFTarget]);
                    isPlayingTargetAnimation = true;
                    waitingForTeleport = true; // ADD THIS LINE
                                               // Don't set animationEndTime here since TeleportToRootAfterAnim will handle it
                }
                PlayAnimBeforeFirst = false;
                return; // EXIT HERE - don't do movement logic
            }

            // If we're waiting for teleport or playing animation, don't do anything
            if (waitingForTeleport || (isPlayingTargetAnimation && Time.time < animationEndTime))
            {
                rb.linearVelocity = Vector3.zero; // Stay still during animation
                return;
            }
            else if (isPlayingTargetAnimation && Time.time >= animationEndTime)
            {
                // Animation finished, move to next target
                isPlayingTargetAnimation = false;
                SetNextIncrementalTarget();
                if (currentIFTarget == null)
                {
                    Debug.Log("[Gonarch] HandleIncrementalFollow: Sequence complete, switching to Patrol");
                    incrementalFollow = false;
                    ChangeState(State.Patrol);
                    return;
                }
            }

            Vector3 dir = (currentIFTarget.position - transform.position);
            dir.y = 0;
            float dist = dir.magnitude;

            Debug.Log($"[Gonarch] HandleIncrementalFollow: Target: {currentIFTarget.name}, Distance: {dist:F2}");

            if (dist < 3f)
            {
                Debug.Log($"[Gonarch] HandleIncrementalFollow: Reached target {currentIFTarget.name}");

                // Stop movement and play target animation
                rb.linearVelocity = Vector3.zero;
                Warp(currentIFTarget.position);
                transform.rotation = currentIFTarget.rotation;

                string animToPlay = IFTargets[currentIFTarget];
                if (!string.IsNullOrEmpty(animToPlay))
                {
                    Debug.Log($"[Gonarch] Playing animation: {animToPlay}");
                    PlayAnim(animToPlay, true, IFTargetTimes[currentIFTarget]);
                    isPlayingTargetAnimation = true;
                    waitingForTeleport = true; // ADD THIS LINE
                                               // Don't set animationEndTime here since TeleportToRootAfterAnim will handle it
                }
                return; // EXIT HERE - don't play walk animation
            }

            // Only play walk animation if we're actually moving
            if (!isPlayingTargetAnimation && !waitingForTeleport)
            {
                // Timeout check
                if (Time.time - lastTimeIncrementalFollowCheck > 10f)
                {
                    lastTimeIncrementalFollowCheck = Time.time;
                    Debug.Log($"[Gonarch] HandleIncrementalFollow: Timeout, warping to {currentIFTarget.name}");
                    Warp(currentIFTarget.position);
                }

                dir.Normalize();
                rb.linearVelocity = dir * walkSpeed;
                this.transform.rotation = Quaternion.LookRotation(dir);
                PlayAnim(walkAnimString); // Only play walk anim when moving
            }
        }

        private void SetNextIncrementalTarget()
        {
            if (IFTargets.Count == 0)
            {
                currentIFTarget = null;
                incrementalFollow = false;
                isPlayingTargetAnimation = false;
                waitingForTeleport = false;
                return;
            }
            GetComponentsInChildren<TwoBoneIKConstraint>().ForEach(c => c.weight = 0); // reset ik constraints to prevent weird limb stuff after teleport
            GetComponentInChildren<Rig>().weight = 0; // often re-enabled during animations, so reset it too
            var targets = IFTargets.Keys.ToList();

            if (currentIFTarget == null)
            {
                currentIFTarget = targets[0];
                Debug.Log($"[Gonarch] SetNextIncrementalTarget: Starting with {currentIFTarget.name}");
            }
            else
            {
                int currentIndex = targets.IndexOf(currentIFTarget);
                if (currentIndex >= 0)
                {
                    int nextIndex = (currentIndex + 1);
                    if (nextIndex >= targets.Count)
                    {
                        // Sequence complete
                        Debug.Log("[Gonarch] SetNextIncrementalTarget: Sequence complete");
                        currentIFTarget = null;
                        incrementalFollow = false;
                        isPlayingTargetAnimation = false;
                        waitingForTeleport = false;
                        return;
                    }
                    currentIFTarget = targets[nextIndex];
                    Debug.Log($"[Gonarch] SetNextIncrementalTarget: Moving to {currentIFTarget.name}");
                }
                else
                {
                    currentIFTarget = targets[0];
                    Debug.Log($"[Gonarch] SetNextIncrementalTarget: Resetting to {currentIFTarget.name}");
                }
            }

            lastTimeIncrementalFollowCheck = Time.time;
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
                Headcrab crab = (Headcrab)Plugin.Instance.SpawnHeadcrab(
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
            yield return new WaitForSeconds(3.007f);
            lookRotation = Quaternion.LookRotation((playerTransform.position - transform.position).normalized);
            Vector3 dir = (playerTransform.position - transform.position).normalized;
            dir.y = 0; // so it doesnt magically fly upwards

            float chargeDuration = 8f;
            float chargeSpeed = runSpeed * 1.2f;
            float chargeRange = 20f;
            bool hitSomething = false;
            bool hitPlayer = false;
            bool exceededRange = false;

            PlayAnim(chargeRunAnimString);

            float startTime = Time.time;
            while (Time.time - startTime < chargeDuration && !hitSomething)
            {
                if (playerTransform != null)
                {
                    rb.linearVelocity = dir * chargeSpeed;

                    // make dir slowly adjust to face the player over time
                    Vector3 toPlayer = (playerTransform.position - transform.position).normalized;
                    dir = Vector3.Slerp(dir, toPlayer, Time.deltaTime * 0.5f);

                    // Check direct collision with player
                    if (Vector3.Distance(transform.position, playerTransform.position) < 3f)
                    {
                        hitSomething = true;
                        hitPlayer = true;
                        break;
                    }

                    // if the gonarch passed the player, stop the charge and play "gonarch_reference_skeleton_ChargeStop" (looks like its stumbling and cant stop until it finally does)
                    if (Vector3.Dot(dir, toPlayer) < 0)
                    {
                        exceededRange = true;
                        break;
                    }

                    // Raycast ahead for any obstacle
                    Vector3 rayOrigin = transform.position + Vector3.up * 1.2f;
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
                GTHealth.Instance.Damage(80f, "Gonarch"); // Heavy damage only if player was hit
                Vector3 knockbackDir = (playerTransform.position - transform.position).normalized;
                GTHealth.Instance.DoLaunch(knockbackDir * 25f);
                PlayAnim(attackAnimString);
            }
            else if (hitSomething)
            {
                // do nothing
                PlayAnim(chargeHitAnimString);
            }
            else if (exceededRange)
            {
                PlayAnim("gonarch_reference_skeleton_ChargeStop");
                // anim length is 4.04f, add force to rb to simulate it sliding from the speed
                rb.AddForce(dir * (chargeSpeed * 0.5f), ForceMode.VelocityChange);
                yield return new WaitForSeconds(4.04f);
            }
            else
            {
                PlayAnim("gonarch_reference_skeleton_ChargeCancel");
            }

            if (!exceededRange)
            {
                yield return new WaitForSeconds(3f);
            }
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
                Headcrab crab = (Headcrab)Plugin.Instance.SpawnHeadcrab(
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
                    GTHealth.Instance.Damage(damage, "Gonarch");

                    Vector3 launchDir = (playerTransform.position - transform.position).normalized * 2f + Vector3.up * 1.6f;
                    GTHealth.Instance.DoLaunch(launchDir);
                }
            }
            yield return new WaitForSeconds(1.27f);
            isAttacking = false;
            ChangeState(State.Hunt);
        }

        private IEnumerator PerformBallsackMortarAttack()
        {
            isMortaring = true;
            PlayAnim("gonarch_reference_skeleton_a_BallSpit"); // too lazy to make it a varible
            PlaySound(sackSounds);
            yield return new WaitForSeconds(0.17f);

            if (playerTransform != null && crabSpawnPoints != null && crabSpawnPoints.Length > 0)
            {
                Transform birthPoint = crabSpawnPoints[UnityEngine.Random.Range(0, crabSpawnPoints.Length)];
                Vector3 target = playerTransform.position + Vector3.up * 1.5f;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 offset = birthPoint.up * ((i - 2) * 1.2f); // Spread mortars in X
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
            if (mindControl)
            {
                if (rb != null)
                    rb.linearVelocity = new Vector3(0, rb.linearVelocity.y, 0);
            }
            else
            {
                if (rb != null)
                    rb.linearVelocity = Vector3.zero;
            }
            PlayAnim(idleAnimString);
        }

        private void HandlePatrol()
        {
            if (rb == null)
                return;

            if (stayInPlace && !mindControl)
            {
                if (rb != null)
                    rb.linearVelocity = Vector3.zero;
                PlayAnim(idleAnimString);
                return;
            }

            if (mindControl)
            {
                // Movement handled by HandleMindControlMovement
                if (mindControlMovementInput.magnitude > 0.1f)
                {
                    PlayAnim(walkAnimString);
                }
                else
                {
                    PlayAnim(idleAnimString);
                }
                return;
            }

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
            if (mindControl)
            {
                if (mindControlMovementInput.magnitude > 0.1f)
                {
                    PlayAnim(mindControlSpeed >= runSpeed ? runAnimString : walkAnimString);
                }
                else
                {
                    PlayAnim(idleAnimString);
                }
                return;
            }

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

            if (!stayInPlace && rb != null)
            {
                Vector3 horizontalVelocity = new Vector3(
                    dir.x * runSpeed,
                    rb.linearVelocity.y,
                    dir.z * runSpeed
                );
                rb.linearVelocity = horizontalVelocity;
                PlayAnim(runAnimString);
            }
            else if (stayInPlace && rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                PlayAnim(idleAnimString);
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

                if (animName == introAnimString || currentAnimation == lairJump || currentAnimation == "gonarch_reference_skeleton_Intro_Before" || currentAnimation == "thegoon" || currentAnimation == "gonarch_reference_skeleton_c4a2c_chase_jump" || incrementalFollow || currentState == State.IncrementalFollow)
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
            {
                waitingForTeleport = false;
                yield break;
            }

            yield return new WaitForSeconds(length);

            Transform root = animator.gameObject.transform.Find("gonarch_reference_skeleton").Find("ROOT");
            if (root != null)
            {
                Vector3 rootPos = root.position - new Vector3(0, 2.577155f, 0);
                Warp(rootPos);

                Debug.Log("Teleported Gonarch to ROOT position after animation: " + animName);

                if (animName.Contains(lairJump))
                {
                    forceTaunt = tauntAnimStrings[0];
                    hasForceWalkToTarget = false;
                    noNoAttacky = false;
                    didDamageWebThisFrame = false;
                }
            }

            if(animName == "gonarch_reference_skeleton_c4a2b_crystal_ambush")
            {
                isSpooking = false;
                stayInPlace = false;
                this.rb.isKinematic = false;
                noNoAttacky = false;
            }

            // ADD THIS: Move to next target after teleport
            if (incrementalFollow && IFTargets.Count > 0)
            {
                SetNextIncrementalTarget();
                Debug.Log($"[Gonarch] Moving to next target after teleport: {(currentIFTarget != null ? currentIFTarget.name : "SEQUENCE COMPLETE")}");
            }

            // Reset flags
            waitingForTeleport = false;
            isPlayingTargetAnimation = false;
            Debug.Log($"[Gonarch] Animation and teleport complete for: {animName}");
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
                GTHealth.Instance.Damage(damage, "Gonarch");
                PlaySound(attackHitSounds);

                Vector3 knockbackDir = (playerTransform.position - transform.position).normalized;
                // add specialLaunchDirectionMult to knockbackDir
                knockbackDir += specialLaunchDirectionMult;
                GTHealth.Instance.DoLaunch(knockbackDir * knockbackForce);
            }
            yield return new WaitForSeconds(delayBeforeCanHitAgain);
            isAttacking = false;
            if (mindControl)
            {
                currentState = State.Idle;
            }
            else
            {
                ChangeState(State.Hunt);
            }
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
            isMortaring = false;
            if (mindControl)
            {
                currentState = State.Idle;
            }
            else
            {
                ChangeState(State.Hunt);
            }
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
                Headcrab crab = (Headcrab)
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
            if (mindControl)
            {
                currentState = State.Idle;
            }
            else
            {
                ChangeState(State.Hunt);
            }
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
        protected override void Update()
        {
            if (isDead) return;

            base.Update();

            if (mindControl)
            {
                HandleMindControlMovement();
                HandleCurrentState();
                return;
            }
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

            AchievementsManager.Instance.UnlockAchievement("ach_the_nutcracker");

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
                Headcrab crab = (Headcrab)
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
                Headcrab crab = (Headcrab)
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

            if (currentState != State.ForceWalkTo)
            {
                if (currentState != State.Damaged && (UnityEngine.Random.value < 0.3f || damage > 80))
                    ChangeState(State.Damaged);
            }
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

        public void Warp(Vector3 position, bool ResetKinematic = true) => StartCoroutine(FrameWarp(position, ResetKinematic));

        public void Warp(Transform t, bool ResetKinematic = true) => Warp(t.position, ResetKinematic);

        public IEnumerator FrameWarp(Vector3 p, bool ResetKinematic = true)
        {
            if (rb == null)
                yield break;

            rb.isKinematic = true;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            float timer = 0f;

            while (timer < 0.3f)
            {
                rb.transform.position = p;

                yield return new WaitForFixedUpdate();
                timer += Time.fixedDeltaTime;
            }

            rb.transform.position = p;
            if (ResetKinematic)
            {
                rb.isKinematic = false;
            }
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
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
            Vector3 webgoonpos = targetWebNode.warpPosition.position;
            Quaternion webgoonrot = targetWebNode.warpPosition.rotation;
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
            if (campaignState == CampaignState.Phase2)
            {
                MusicPlayer.CrossFade(122, 5);
                this.transform.rotation = webgoonrot;
                Warp(webgoonpos);
                PlayAnim("gonarch_reference_skeleton_c4a2c_chase_jump", true, 5.11f);
                noNoAttacky = true;
                hasForceWalkToTarget = false;
                ChangeState(State.Nothing);
                // stop the function heere
                yield break;
            }
            if (campaignState == CampaignState.Phase3)
            {
                /*if (MusicPlayer.Source.time < 60f)
                {
                    MusicPlayer.CrossFade(60.36f - 5f, 5);
                }*/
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
                LookAt(new Vector3(121.8f, -3.01f, -57.55614f), 999);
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
                if (baseGon != null && collision.gameObject.GetComponent<Gonarch>() != null)
                    return;
                if (collision.gameObject.GetComponent<GonarchMortar>() != null)
                    return;
                if (collision.gameObject.GetComponent<RocketLauncher>() != null)
                    return;

                hasExploded = true;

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

                Collider[] colliders = Physics.OverlapSphere(transform.position, explosionRadius);

                // Damage player and NPCs in one loop
                Transform playerRoot = GorillaTagger.Instance?.transform.root;
                Vector3 selfPos = transform.position;
                float minDist = 0.01f;
                bool playerDamaged = false;

                for (int i = 0; i < colliders.Length; i++)
                {
                    var hit = colliders[i];
                    Transform root = hit.transform.root;

                    // Damage player (once)
                    if (!playerDamaged && playerRoot != null && root == playerRoot)
                    {
                        GTHealth.Instance.Damage(damage, GTHealth.DamageType.Acid, "Gonarch");
                        playerDamaged = true;
                        continue;
                    }

                    // Damage GNPCs except base Gonarch
                    GNPC gnpc = hit.GetComponent<GNPC>();
                    if (gnpc != null && !gnpc.IsDead)
                    {
                        Gonarch gonarch = gnpc as Gonarch;
                        if (gonarch != null && gonarch == baseGon)
                            continue;

                        float dist = Vector3.Distance(gnpc.transform.position, selfPos);
                        if (dist < explosionRadius)
                        {
                            float scaledDamage = damage / Mathf.Max(dist, minDist);
                            gnpc.TakeDamage(scaledDamage, "Gonarch");
                        }
                    }
                }

                // Damage player again if using GNPC.GlobalGorillaTransform (avoid duplicate if possible)
                float playerDist = Vector3.Distance(GNPC.GlobalGorillaTransform.position, selfPos);
                if (playerDist < explosionRadius)
                {
                    float scaledDamage = damage / Mathf.Max(playerDist, minDist);
                    GTHealth.Instance.Damage(scaledDamage, "Gonarch");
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
                    GTHealth.Instance.Damage(damage, "Gonarch");
                }
                else
                {
                    // Damage NPCs except Gonarch
                    GNPC gnpc = collision.gameObject.GetComponent<GNPC>();
                    if (gnpc != null && gnpc != Gonarch)
                        gnpc.TakeDamage(damage, "Gonarch");
                }

                Collider[] colliders = Physics.OverlapSphere(transform.position, explosionRadius);

                for (int i = 0; i < colliders.Length; i++)
                {
                    Collider hit = colliders[i];
                    Transform root = hit.transform.root;
                    Rigidbody rb = hit.attachedRigidbody;

                    if (root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(damage, "Gonarch");
                        continue;
                    }
                }

                // find all gnpcs, and damage them based on distance
                GNPC[] gnpcs = Plugin.EmulateFindGNPC();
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

                        gnpc.TakeDamage(scaledDamage, "Gonarch");
                    }
                }

                float distance = Vector3.Distance(
                    GNPC.GlobalGorillaTransform.position,
                    transform.position
                );
                if (distance < explosionRadius)
                {
                    float scaledDamage = damage / Mathf.Max(distance, 0.01f); // prevent divide by zero
                    GTHealth.Instance.Damage(scaledDamage, "Gonarch");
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
                if (Physics.Raycast(this.transform.position, Vector3.down, out RaycastHit hit, 5f))
                    gonarch.Footstep(hit.point);
                else
                    gonarch.Footstep(this.transform.position);
            }
        }
    }
}
