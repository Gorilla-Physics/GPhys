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
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class HumanGrunt : GNPC
    {
        private static AudioClip[] _IdleQuestionsClips;
        internal static AudioClip[] IdleQuestions => _IdleQuestionsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_question01"),
            GSounds.Get("hg_question02"),
            GSounds.Get("hg_question03"),
            GSounds.Get("hg_question04"),
            GSounds.Get("hg_question05")
        };
        private static AudioClip[] _IdleAnswersClips;
        internal static AudioClip[] IdleAnswers => _IdleAnswersClips ??= new AudioClip[]
        {
            GSounds.Get("hg_answer01"),
            GSounds.Get("hg_answer02"),
            GSounds.Get("hg_answer03"),
            GSounds.Get("hg_answer04"),
            GSounds.Get("hg_answer05_var01")
        };
        private static AudioClip[] _CheckInSoundsClips;
        internal static AudioClip[] CheckInSounds => _CheckInSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_check01"),
            GSounds.Get("hg_check02"),
            GSounds.Get("hg_check03"),
            GSounds.Get("hg_check04")
        };
        private static AudioClip[] _ClearSoundsClips;
        internal static AudioClip[] ClearSounds => _ClearSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_clear01"),
            GSounds.Get("hg_clear02"),
            GSounds.Get("hg_clear07"),
            GSounds.Get("hg_clear08")
        };
        private static AudioClip[] _PlayerSpottedSoundsClips;
        internal static AudioClip[] PlayerSpottedSounds => _PlayerSpottedSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_alert01"),
            GSounds.Get("hg_alert02"),
            GSounds.Get("hg_alert03"),
            GSounds.Get("hg_alert04")
        };
        private static AudioClip[] _AlienSpottedSoundsClips;
        internal static AudioClip[] AlienSpottedSounds => _AlienSpottedSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_monst01"),
            GSounds.Get("hg_monst02"),
            GSounds.Get("hg_monst03"),
            GSounds.Get("hg_monst04")
        };
        private static AudioClip[] _ChargingSoundsClips;
        internal static AudioClip[] ChargingSounds => _ChargingSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_charge01"),
            GSounds.Get("hg_charge02"),
            GSounds.Get("hg_charge03"),
            GSounds.Get("hg_charge04"),
            GSounds.Get("hg_charge05")
        };
        private static AudioClip[] _TauntSoundsClips;
        internal static AudioClip[] TauntSounds => _TauntSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_taunt01"),
            GSounds.Get("hg_taunt03"),
            GSounds.Get("hg_taunt04"),
            GSounds.Get("hg_taunt05"),
            GSounds.Get("hg_taunt06"),
            GSounds.Get("hg_taunt07")
        };
        private static AudioClip[] _CoverSoundsClips;
        internal static AudioClip[] CoverSounds => _CoverSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_cover01"),
            GSounds.Get("hg_cover02"),
            GSounds.Get("hg_cover03"),
            GSounds.Get("hg_cover04"),
            GSounds.Get("hg_cover05")
        };
        private static AudioClip[] _GrenadeThrowSoundsClips;
        internal static AudioClip[] GrenadeThrowSounds => _GrenadeThrowSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_throw01"),
            GSounds.Get("hg_throw02"),
            GSounds.Get("hg_throw03"),
            GSounds.Get("hg_throw04"),
            GSounds.Get("hg_throw05"),
            GSounds.Get("hg_throw06")
        };
        private static AudioClip[] _GrenadeWarningSoundsClips;
        internal static AudioClip[] GrenadeWarningSounds => _GrenadeWarningSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_gren01"),
            GSounds.Get("hg_gren02"),
            GSounds.Get("hg_gren03"),
            GSounds.Get("hg_gren04"),
            GSounds.Get("hg_gren05")
        };
        private static AudioClip[] _PainSoundsClips;
        internal static AudioClip[] PainSounds => _PainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_pain01"),
            GSounds.Get("hg_pain02"),
            GSounds.Get("hg_pain03"),
            GSounds.Get("hg_pain04"),
            GSounds.Get("hg_pain05"),
            GSounds.Get("hg_pain06"),
            GSounds.Get("hg_pain07")
        };
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("hg_gibdeath01"),
            GSounds.Get("hg_gibdeath02"),
            GSounds.Get("hg_gibdeath03"),
            GSounds.Get("hg_gibdeath04"),
            GSounds.Get("hg_gibdeath05"),
            GSounds.Get("hg_gibdeath06"),
            GSounds.Get("hg_gibdeath07"),
            GSounds.Get("hg_gibdeath08")
        };

        public override string NpcClass => "United States";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Combat,
            TakingCover,
            Suppressing,
            ThrowingGrenade,
            Reloading,
            MovingToPosition,
            VictoryDance,
            Dead,
        }

        private State currentState = State.Idle;

        public float walkSpeed = 2f;
        public float runSpeed = 4.5f;
        public float turnSpeed = 120f;
        public float detectionRange = 20f;
        public float loseTargetRange = 30f;

        public float shootingRange = 25f;
        public float meleeRange = 2f;
        public float rifDamage = 4f;
        public float shotgunDamage = 5f;
        public float meleeDamage = 10f;
        public float rifCooldown = 0.05f;
        public float shotgunCooldown = 0.8f;
        public float grenadeCooldown = 8f;
        public int clipSize = 30;

        public bool isRepellingFromRope = false;
        private bool hasRepelled = false;
        private LineRenderer ropeLine;
        private Vector3 repelTargetPosition;
        private float repelSpeed = 10f;
        private float ropeOffset = 2.5f; 

        public bool hasRifle = true;
        public bool hasShotgun = false;
        public bool hasGrenades = true;
        public bool hasGrenadeLauncher = false;

        public AudioClip[] idleQuestions;
        public AudioClip[] idleAnswers;
        public AudioClip[] checkInSounds;
        public AudioClip[] clearSounds;
        public AudioClip[] playerSpottedSounds;
        public AudioClip[] alienSpottedSounds;
        public AudioClip[] chargingSounds;
        public AudioClip[] tauntSounds;
        public AudioClip[] coverSounds;
        public AudioClip[] grenadeThrowSounds;
        public AudioClip[] grenadeWarningSounds;
        public AudioClip[] shootSounds;
        public AudioClip[] reloadSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] footstepSounds;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Transform shootOrigin;
        public LineRenderer muzzleFlash;
        public ParticleSystem muzzleEffect;
        public GameObject grenadePrefab;

        public static List<HumanGrunt> squadMembers = new List<HumanGrunt>();

        private HumanGrunt squadLeader;
        private bool isSquadLeader = false;
        private float lastSquadUpdate = 0f;
        private const float squadUpdateInterval = 1f;

        private Transform currentTarget;

        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolDestination;
        private Vector3 coverPosition;

        private int currentAmmo;
        private bool canShoot = true;
        private bool canThrowGrenade = true;
        private bool isReloading = false;
        private bool inCover = false;
        private bool hasSpokenRecently = false;

        private float lastShootTime = -100f;
        private float lastGrenadeTime = -100f;
        private float lastSpeechTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float nextIdleSound = 0f;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);

        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;

        private const string ANIM_IDLE = "hgrunt_qc_skeleton_idle1";

        private const string ANIM_WALK = "hgrunt_qc_skeleton_walk1";
        private const string ANIM_RUN = "hgrunt_qc_skeleton_run";
        private const string ANIM_CROUCH = "hgrunt_qc_skeleton_crouching_idle";
        private const string ANIM_SHOOT_STAND = "hgrunt_qc_skeleton_standing_mp5_blend02";
        private const string ANIM_SHOOT_CROUCH = "hgrunt_qc_skeleton_crouching_mp5_blend02";
        private const string ANIM_RELOAD = "hgrunt_qc_skeleton_reload_mp5";
        private const string ANIM_THROW_GRENADE = "hgrunt_qc_skeleton_throwgrenade";
        private const string ANIM_KICK = "hgrunt_qc_skeleton_frontkick";
        private const string ANIM_DEATH = "death";
        private const string ANIM_VICTORY = "hgrunt_qc_skeleton_victorydance";

        private const string BLEND_UP_STAND = "up_stand";

        private const string BLEND_DOWN_STAND = "down_stand";
        private const string BLEND_UP_CROUCH = "up_crouch";
        private const string BLEND_DOWN_CROUCH = "down_crouch";

        protected override void Start()
        {
            maxHealth = 50f;
            isDangerous = true;
            isCombine = true;
            base.Start();

            InitializeComponents();
            InitializeSquad();
            SetRandomPatrolDestination();

            currentAmmo = clipSize;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            nextIdleSound = Time.time + UnityEngine.Random.Range(5f, 15f);

            this.RagdollCounterpart = Plugin.Instance.HumanGruntCounterpart;
            this.CustomRagdollManag += HandleRagdoll;

            StartNamedCoroutine("IdleSpeech", IdleSpeechRoutine());

            if (isRepellingFromRope)
            {
                BeginRepel();
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void InitializeComponents()
        {
            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();

            if (shootOrigin == null)
                shootOrigin = FindBone("SayGex") ?? transform;

            rb.mass = 80f;
            rb.drag = 2f;
            rb.angularDrag = 10f;
            rb.freezeRotation = true;

            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.maxDistance = 30f;

            if (debugDraw)
            {
                GameObject go = new GameObject("DebugLine_ToTarget");
                debugLine = go.AddComponent<LineRenderer>();
                debugLine.positionCount = 2;
                debugLine.startWidth = 0.05f;
                debugLine.endWidth = 0.05f;
                debugLine.material = new Material(Shader.Find("GUI/Text Shader"));
                debugLine.startColor = Color.green;
                debugLine.endColor = Color.red;
                debugLine.useWorldSpace = true;
            }
        }

        private void InitializeSquad()
        {
            squadMembers.RemoveAll(g => g == null);
            squadMembers.Add(this);

            if (squadMembers.Count == 1 || squadMembers.All(g => !g.isSquadLeader))
            {
                isSquadLeader = true;
                squadLeader = this;
            }
            else
            {
                squadLeader = squadMembers.FirstOrDefault(g => g.isSquadLeader);
            }
        }

        private void HandleRagdoll(object gameobject)
        {
            GameObject obj = (GameObject)gameobject;
            Rigidbody baseRB = FindBone("Bip01 Pelvis", obj.transform)?.GetComponent<Rigidbody>();
            if (baseRB != null)
                baseRB.AddForce(rb.velocity, ForceMode.VelocityChange);

            var originalModel = FindBone("DC_soldier_reference");
            if (originalModel != null)
                originalModel.gameObject.SetActive(false);

            FindBone("DC_soldier_M4_reference")?.gameObject.SetActive(false);
            FindBone("DC_soldier_head_mask_reference")?.gameObject.SetActive(false);

            obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
            {
                renderer.updateWhenOffscreen = true;
            });

            Destroy(obj.GetComponent<CapsuleCollider>());
            Destroy(obj.GetComponent<Rigidbody>());
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateSquadBehavior();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateAudio();
            UpdateBlendTreeParameters();    
        }
        private void BeginRepel()
        {
            hasRepelled = false;
            RaycastHit hit;
            if (Physics.Raycast(transform.position, Vector3.down, out hit, 200f))
            {
                repelTargetPosition = hit.point;
            }
            else
            {
                repelTargetPosition = transform.position + Vector3.down * 10f;
            }

            transform.position += Vector3.up * ropeOffset;

            if (rb != null)
            {
                rb.isKinematic = true;
            }

            PlayAnimation("hgrunt_qc_skeleton_repel_repel");      

            ropeLine = gameObject.AddComponent<LineRenderer>();
            ropeLine.positionCount = 2;
            ropeLine.startWidth = 0.05f;
            ropeLine.endWidth = 0.05f;
            ropeLine.material = new Material(Shader.Find("Sprites/Default"));
            ropeLine.startColor = Color.gray;
            ropeLine.endColor = Color.gray;
        }

        private void Update()
        {
            base.Update();

            if (isRepellingFromRope && !hasRepelled)
            {
                UpdateRepel();
            }
        }

        private void UpdateRepel()
        {
            Vector3 pos = transform.position;
            Vector3 target = new Vector3(pos.x, repelTargetPosition.y + 0.1f, pos.z);
            float step = repelSpeed * Time.deltaTime;
            transform.position = Vector3.MoveTowards(pos, target, step);

            if (ropeLine != null)
            {
                ropeLine.SetPosition(0, transform.position + Vector3.up * ropeOffset);
                ropeLine.SetPosition(1, transform.position);
            }

            if (Vector3.Distance(transform.position, target) < 0.05f)
            {
                hasRepelled = true;
                isRepellingFromRope = false;

                if (ropeLine != null)
                    Destroy(ropeLine);

                if (rb != null)
                    rb.isKinematic = false;

                PlayAnimation("hgrunt_qc_skeleton_repel_land"); 

                ChangeState(State.Idle);
            }
        }

        public Transform child;

        public void FixedUpdate()
        {
            if (child == null)
            {
                child = this.transform.GetChild(0);
            }
            if (currentAnim != ANIM_RUN && currentAnim != ANIM_WALK)
                child.localPosition = Vector3.zero;
        }

        private bool debugDraw = false;
        private LineRenderer debugLine;

        private void UpdateBlendTreeParameters()
        {
            if (animator == null || currentTarget == null || isDead)
                return;

            if (currentState != State.Combat)
            {
                animator.SetFloat(BLEND_UP_STAND, 0f);
                animator.SetFloat(BLEND_DOWN_STAND, 0f);
                animator.SetFloat(BLEND_UP_CROUCH, 0f);
                animator.SetFloat(BLEND_DOWN_CROUCH, 0f);
                animator.speed = 1f;

                if (debugDraw)
                    Log.Info("[BlendDebug] Reset blend because not in shoot anim");
                if (debugLine)
                    debugLine.enabled = false;
                return;
            }

            Vector3 worldDir = (currentTarget.position - transform.position).normalized;

            if (debugDraw)
                Log.Info($"[BlendDebug] World Dir to Target: {worldDir}, Target Pos: {currentTarget.position}, Self Pos: {transform.position}");

            Quaternion lookRot = Quaternion.LookRotation(worldDir, transform.up);
            Vector3 euler = lookRot.eulerAngles;
            float pitch = euler.x > 180f ? euler.x - 360f : euler.x;
            float verticalAngle = Mathf.Clamp(pitch, -90f, 90f);

            if (debugDraw)
                Log.Info($"[BlendDebug] LookRotation Euler: {euler}, Pitch: {pitch}");

            float upValue = 0f;
            float downValue = 0f;

            if (verticalAngle > 0f)
            {
                upValue = Mathf.Clamp01(verticalAngle / 45f);
            }
            else if (verticalAngle < 0f)
            {
                downValue = Mathf.Clamp01(Mathf.Abs(verticalAngle) / 45f);
            }
            bool targetInFront = Vector3.Dot(transform.forward, worldDir) > 0f;
            animator.speed = targetInFront ? 2f : 1f;

            if (debugDraw)
            {
                Log.Info($"[BlendDebug] verticalAngle = {verticalAngle}, upValue = {upValue}, downValue = {downValue}, targetInFront = {targetInFront}, animator.speed = {animator.speed}");
            }

            if (inCover)
            {
                animator.SetFloat(BLEND_UP_CROUCH, upValue);
                animator.SetFloat(BLEND_DOWN_CROUCH, downValue);
                animator.SetFloat(BLEND_UP_STAND, 0f);
                animator.SetFloat(BLEND_DOWN_STAND, 0f);
            }
            else
            {
                animator.SetFloat(BLEND_UP_STAND, upValue);
                animator.SetFloat(BLEND_DOWN_STAND, downValue);
                animator.SetFloat(BLEND_UP_CROUCH, 0f);
                animator.SetFloat(BLEND_DOWN_CROUCH, 0f);
            }

            if (debugDraw && debugLine != null)
            {
                debugLine.enabled = true;
                debugLine.SetPosition(0, transform.position);
                debugLine.SetPosition(1, currentTarget.position);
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

                if (npc is AlienGrunt || npc is ClassicBullSquid || npc is Headcrab ||
                    npc is ClassicScientist || npc is ClassicBarneyCalhoun)
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateSquadBehavior()
        {
            if (Time.time - lastSquadUpdate < squadUpdateInterval)
                return;

            squadMembers.RemoveAll(g => g == null || g.isDead);
            lastSquadUpdate = Time.time;

            if (squadLeader == null || squadLeader.isDead)
            {
                squadLeader = squadMembers.FirstOrDefault();
                if (squadLeader != null)
                {
                    squadLeader.isSquadLeader = true;
                    isSquadLeader = (squadLeader == this);
                }
            }
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime)
                return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;
            int bestPriority = 0;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance > detectionRange)
                    continue;

                int priority = GetTargetPriority(target);

                if (priority > bestPriority || (priority == bestPriority && distance < closestDistance))
                {
                    bestPriority = priority;
                    closestDistance = distance;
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

                        if (isSquadLeader && CanSpeak())
                        {
                            if (bestTarget.root == GorillaTagger.Instance.transform.root)
                                PlaySound(playerSpottedSounds, "Player spotted!");
                            else
                                PlaySound(alienSpottedSounds, "Alien contact!");
                        }
                    }
                }
                else
                {
                    lastKnownTargetPosition = bestTarget.position;
                }
            }
            else if (currentTarget != null)
            {
                float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);
                if (distanceToTarget > loseTargetRange)
                {
                    currentTarget = null;
                    if (currentState == State.Combat)
                        ChangeState(State.Patrol);
                }
            }
        }

        private int GetTargetPriority(Transform target)
        {
            if (target.root == GorillaTagger.Instance.transform.root)
                return 1000;     

            var npc = target.GetComponent<GNPC>();
            if (npc == null)
                return 0;

            if (npc is AlienGrunt)
                return 900;
            if (npc is ClassicBullSquid)
                return 800;
            if (npc is Headcrab)
                return 700;
            if (npc is ClassicScientist || npc is ClassicBarneyCalhoun)
                return 600;

            return 0;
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
                    else if (timeSinceStateChange > 8f && UnityEngine.Random.value < 0.3f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (Vector3.Distance(transform.position, patrolDestination) < 2f)
                        SetRandomPatrolDestination();
                    else if (timeSinceStateChange > 12f && UnityEngine.Random.value < 0.2f)
                        newState = State.Idle;
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Idle;
                    else if (timeSinceStateChange > 1.5f)
                        newState = State.Combat;
                    break;

                case State.Combat:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else
                    {
                        float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);

                        if (currentAmmo <= 0 && !isReloading)
                            newState = State.Reloading;
                        else if (currentHealth < maxHealth * 0.3f && !inCover)
                            newState = State.TakingCover;
                        else if (hasGrenades && canThrowGrenade && distanceToTarget > 10f && distanceToTarget < 20f)
                            newState = State.ThrowingGrenade;
                    }
                    break;

                case State.TakingCover:
                    if (Vector3.Distance(transform.position, coverPosition) < 2f || timeSinceStateChange > 8f)
                        newState = State.Combat;
                    break;

                case State.Reloading:
                    if (!isReloading)
                        newState = State.Combat;
                    break;

                case State.ThrowingGrenade:
                    if (timeSinceStateChange > 3f)
                        newState = State.Combat;
                    break;

                case State.VictoryDance:
                    if (timeSinceStateChange > 5f)
                        newState = State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            currentState = newState;
            lastStateChangeTime = Time.time;

            switch (newState)
            {
                case State.Alert:
                    PlayAnimation(ANIM_IDLE);
                    break;

                case State.Combat:
                    break;

                case State.TakingCover:
                    FindCoverPosition();
                    if (CanSpeak())
                        PlaySound(coverSounds, "Taking cover!");
                    break;

                case State.Reloading:
                    StartNamedCoroutine("Reload", PerformReload());
                    break;

                case State.ThrowingGrenade:
                    StartNamedCoroutine("ThrowGrenade", ThrowGrenade());
                    break;

                case State.VictoryDance:
                    PlayAnimation(ANIM_VICTORY);
                    if (CanSpeak())
                        PlaySound(tauntSounds, "Target neutralized!");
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

                case State.Combat:
                    HandleCombat();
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

            PlayAnimation(ANIM_IDLE);
        }

        private void HandlePatrol()
        {
            if (Vector3.Distance(transform.position, patrolDestination) > 1f)
            {
                MoveTowards(patrolDestination, walkSpeed);
                LookAt(patrolDestination, turnSpeed);
                PlayAnimation(ANIM_WALK);
            }
        }

        private void HandleAlert()
        {
            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed);

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            PlayAnimation(ANIM_IDLE);
        }

        private void HandleCombat()
        {
            if (currentTarget == null)
                return;

            float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);
            LookAt(lastKnownTargetPosition, turnSpeed);

            if (distanceToTarget <= meleeRange)
            {
                PerformMeleeAttack();
            }
            else if (distanceToTarget <= shootingRange && currentAmmo > 0 && canShoot)
            {
                isRangedAttack = true;
                PerformRangedAttack();
            }
            else if (distanceToTarget > shootingRange)
            {
                MoveTowards(lastKnownTargetPosition, runSpeed);
                PlayAnimation(ANIM_RUN);
            }
            else
            {
                if (rb != null)
                    rb.velocity = new Vector3(0, rb.velocity.y, 0);
                PlayAnimation(ANIM_IDLE);
                isRangedAttack = false;
            }
        }

        private void HandleTakingCover()
        {
            if (Vector3.Distance(transform.position, coverPosition) > 1f)
            {
                MoveTowards(coverPosition, runSpeed);
                PlayAnimation(ANIM_RUN);
            }
            else
            {
                inCover = true;
                if (rb != null)
                    rb.velocity = new Vector3(0, rb.velocity.y, 0);
                PlayAnimation(ANIM_CROUCH);
            }
        }

        public bool isRangedAttack = false;

        private float nextPossessedKick;
        protected internal override float PossessedAttackInterval => hasShotgun ? shotgunCooldown : .1f;

        protected internal override void OnPossessed()
        {
            currentTarget = null;
            inCover = false;
            currentAnim = null;
        }

        protected internal override void OnPossessionEnded()
        {
            currentTarget = null;
            currentAnim = null;
            ChangeState(State.Idle);
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (isReloading || isRepellingFromRope) return false;
            currentAnim = null;
            if (reload || currentAmmo <= 0)
            {
                if (currentAmmo < clipSize) StartCoroutine(PerformReload());
                return false;
            }
            if (!canShoot) return false;
            currentTarget = PossessionAimVictim(aim, shootingRange);
            PerformRangedAttack();
            return true;
        }

        // kick if they're close, grenade if they aren't.
        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (isReloading || isRepellingFromRope || Time.time < nextPossessedKick) return true;
            currentAnim = null;
            currentTarget = PossessionAimVictim(aim, meleeRange);
            if (!currentTarget && hasGrenades && canThrowGrenade)
            {
                lastKnownTargetPosition = PossessionAimPoint(aim, 20f);
                StartCoroutine(ThrowGrenade());
                return true;
            }
            nextPossessedKick = Time.time + 1f;
            PerformMeleeAttack();
            return true;
        }

        private void PerformRangedAttack()
        {
            if (!canShoot || currentAmmo <= 0)
                return;
            isRangedAttack = true;
            canShoot = false;
            float cooldown = hasShotgun ? shotgunCooldown : rifCooldown;
            float damage = hasShotgun ? shotgunDamage : rifDamage;

            PlayAnimation(inCover ? ANIM_SHOOT_CROUCH : ANIM_SHOOT_STAND);
            PlaySound(shootSounds);

            if (muzzleEffect != null)
                GPhys.PhysNetwork.NpcParticleRelay.Play(this, muzzleEffect);

            if (muzzleFlash != null)
                StartNamedCoroutine("MuzzleFlash", ShowMuzzleFlash());

            if (isBeingMindControlled)
            {
                if (DamageWhilePossessed(currentTarget, damage, GTHealth.DamageType.Bullet) && currentTarget) BloodSystem.SplashBlood(currentTarget.position);
            }
            else if (shootOrigin != null && currentTarget != null)
            {
                Vector3 shootDirection = (currentTarget.position - shootOrigin.position).normalized;
                RaycastHit hit;

                if (Physics.Raycast(shootOrigin.position, shootDirection, out hit, shootingRange))
                {
                    if (hit.transform.root == currentTarget.root)
                    {
                        DealDamageToTarget(damage);
                        BloodSystem.SplashBlood(hit.point);
                    }
                }
            }

            currentAmmo--;
            lastShootTime = Time.time;

            StartCoroutine(ShootCooldown(cooldown));
        }

        private void PerformMeleeAttack()
        {
            PlayAnimation(ANIM_KICK);
            isRangedAttack = false;
            if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance <= meleeRange)
                {
                    DealDamageToTarget(meleeDamage);

                    Vector3 knockback = (currentTarget.position - transform.position).normalized;
                    if (currentTarget.root == GorillaTagger.Instance.transform.root)
                    {
                        knockback.y = 0.5f;
                        GTHealth.Instance.DoLaunch(knockback * 8f);
                    }
                }
            }
        }

        private void DealDamageToTarget(float damage)
        {
            if (currentTarget == null)
                return;
            if (DamageWhilePossessed(currentTarget, damage, GTHealth.DamageType.Bullet)) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Bullet, "Human Grunt");
            }
            else if (currentTarget.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(damage, "Human Grunt");

                if (npc.IsDead && UnityEngine.Random.value < 0.3f)
                {
                    ScheduleTask(() => ChangeState(State.VictoryDance), 2f);
                }
            }
        }

        private IEnumerator PerformReload()
        {
            isReloading = true;
            PlayAnimation(ANIM_RELOAD);
            PlaySound(reloadSounds);

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            yield return new WaitForSeconds(2.5f);

            currentAmmo = clipSize;
            isReloading = false;
        }

        private IEnumerator ThrowGrenade()
        {
            if (!hasGrenades || !canThrowGrenade || currentTarget == null && !isBeingMindControlled)
                yield break;

            canThrowGrenade = false;
            lastGrenadeTime = Time.time;
            isRangedAttack = false;

            PlayAnimation(ANIM_THROW_GRENADE);

            if (CanSpeak())
                PlaySound(grenadeThrowSounds, "Grenade out!");

            yield return new WaitForSeconds(1f);

            if (grenadePrefab != null)
            {
                Vector3 throwPos = transform.position + Vector3.up * 1.5f + transform.forward * 0.5f;
                Vector3 targetPos = lastKnownTargetPosition;

                GameObject grenade = Instantiate(grenadePrefab, throwPos, Quaternion.identity);
                HL2Grenade.Apply(grenade);
                var grenadeRb = grenade.GetComponent<Rigidbody>();
                ExplosiveObject g = grenade.AddComponent<ExplosiveObject>();
                g.effect = grenade.transform.GetChild(0).GetComponent<ParticleSystem>();
                g.source = grenade.transform.GetChild(0).GetComponent<AudioSource>();
                g.explosionData.DamagePlayer = true;
                g.explosionData.IsLethal = false;
                g.explosionData.DamageAmount = 100f;
                if (HL2Grenade.ExplosionClips.Length > 0) g.explosionData.BoomSFX = HL2Grenade.ExplosionClips;
                g.explosionDelay = 3f;

                if (grenadeRb != null)
                {
                    Vector3 throwVelocity = CalculateGrenadeVelocity(throwPos, targetPos);
                    grenadeRb.velocity = throwVelocity;
                }
            }

            yield return new WaitForSeconds(grenadeCooldown - 1f);
            canThrowGrenade = true;
        }

        private Vector3 CalculateGrenadeVelocity(Vector3 from, Vector3 to)
        {
            Vector3 displacement = to - from;
            Vector3 displacementXZ = new Vector3(displacement.x, 0, displacement.z);

            float time = 2f;   
            Vector3 velocityY = Vector3.up * Mathf.Sqrt(-2 * Physics.gravity.y * 2f);
            Vector3 velocityXZ = displacementXZ / time;

            return velocityXZ + velocityY;
        }

        private IEnumerator ShowMuzzleFlash()
        {
            if (muzzleFlash == null || shootOrigin == null)
                yield break;

            muzzleFlash.enabled = true;
            muzzleFlash.SetPosition(0, shootOrigin.position);
            muzzleFlash.SetPosition(1, shootOrigin.position + shootOrigin.forward * 2f);

            yield return new WaitForSeconds(0.1f);
            muzzleFlash.enabled = false;
        }

        private IEnumerator ShootCooldown(float cooldown)
        {
            yield return new WaitForSeconds(cooldown);
            canShoot = true;
            isRangedAttack = false;
        }

        private IEnumerator IdleSpeechRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(10f, 25f));

                if (CanSpeak() && (currentState == State.Idle || currentState == State.Patrol))
                {
                    if (isSquadLeader && squadMembers.Count > 1)
                    {
                        if (UnityEngine.Random.value < 0.6f)
                            PlaySound(checkInSounds, "Squad, check in.");
                        else
                            PlaySound(idleQuestions, "Status report?");
                    }
                    else if (!isSquadLeader && squadLeader != null && squadLeader.hasSpokenRecently)
                    {
                        yield return new WaitForSeconds(UnityEngine.Random.Range(1f, 3f));
                        PlaySound(clearSounds, "All clear here.");
                    }
                    else
                    {
                        PlaySound(idleAnswers, "Nothing to report.");
                    }
                }
            }
        }

        private void UpdateAudio()
        {
            if (rb != null && rb.velocity.magnitude > 1f && Time.time - lastSoundTime > 0.5f)
            {
                if (UnityEngine.Random.value < 0.3f)
                {
                    PlaySound(footstepSounds);
                    lastSoundTime = Time.time;
                }
            }

            if (Time.time - lastSpeechTime > 5f)
                hasSpokenRecently = false;
        }

        private void MoveTowards(Vector3 targetPosition, float speed)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 movement = direction * speed;
                movement.y = rb.velocity.y;
                rb.velocity = movement;
            }
        }

        private void SetRandomPatrolDestination()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 15f;
            patrolDestination = transform.position + new Vector3(randomOffset.x, 0, randomOffset.y);
        }

        private void FindCoverPosition()
        {
            if (currentTarget != null)
            {
                Vector3 directionAway = (transform.position - currentTarget.position).normalized;
                coverPosition = transform.position + directionAway * 8f;
            }
            else
            {
                coverPosition = transform.position + UnityEngine.Random.insideUnitSphere * 5f;
                coverPosition.y = transform.position.y;
            }
        }

        public string currentAnim = "";

        private void PlayAnimation(string animName)
        {
            if (animator != null)
            {
                if (currentAnim == animName)
                    return;
                animator.CrossFade(animName, 0.2f);
                currentAnim = animName;
            }
        }

        private void PlaySound(AudioClip[] clips, string caption = "")
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.PlayOneShot(clip);
                if (!string.IsNullOrEmpty(caption) || !string.IsNullOrEmpty(CaptionsManager.Instance.GetCaption(clip.name)))
                {
                    VRGUI.Instance.ShowCaptionsText(clip.name, Color.red, clip.length);
                }
            }
        }

        private bool CanSpeak()
        {
            return !hasSpokenRecently && Time.time - lastSpeechTime > 3f;
        }

        private Transform FindBone(string name, Transform root = null)
        {
            var searchRoot = root ?? transform;
            var stack = new Stack<Transform>();
            stack.Push(searchRoot);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name.ToLower().Contains(name.ToLower()))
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
            PlaySound(painSounds);

            if (squadMembers.Count > 1)
            {
                foreach (var grunt in squadMembers)
                {
                    if (grunt != this && grunt != null && !grunt.isDead)
                    {
                        if (grunt.currentTarget == null && Vector3.Distance(transform.position, grunt.transform.position) < 20f)
                        {
                            grunt.currentTarget = currentTarget;
                            grunt.lastKnownTargetPosition = lastKnownTargetPosition;
                            grunt.ChangeState(State.Alert);
                        }
                    }
                }
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            inCover = false;
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnimation(ANIM_DEATH);
            PlaySound(deathSounds);

            squadMembers.Remove(this);

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            if (UnityEngine.Random.value < 0.7f)
            {
                DropWeapon();
            }

            Destroy(gameObject, 5f);
        }

        private void DropWeapon()
        {
        }

        protected override void OnDestroy()
        {
            squadMembers.Remove(this);
            base.OnDestroy();
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public bool IsSquadLeader => isSquadLeader;

        public int SquadSize => squadMembers.Count;
        public int CurrentAmmo => currentAmmo;
        public bool InCover => inCover;
    }
}
