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

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.XR;
using Collision = UnityEngine.Collision;

namespace GPhys.Types.Objects
{
    public enum BarnacleType
    {
        Default,
        FastBarnacle,
    }

    public class ClassicBarnacle : GNPC
    {
        public override string NpcClass => "Xen-DangerousAll";
        public float detectionRange = 512f;
        public float tongueExtendSpeed = 999f;
        public float tonguePullSpeed = 0.3f;
        public float maxTongueLength = 2048f;
        public float killDistance = 0.3f;

        public float tongueRetractSpeed = 0.8f;
        public bool enableBounce = true;
        public float bounceAmount = 0.15f;
        public float bounceSpeed = 4f;

        public AudioSource audioSource;
        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] chewSounds;
        public AudioClip[] deathSounds;

        public Transform tongueTransform;
        public Transform mouthTransform;
        public Animator animator;
        public Rigidbody rb;

        public LayerMask groundLayer = LayerMask.GetMask("Gorilla Object", "Default", "NoMirror");

        private enum State
        {
            Idle,
            Extending,
            Grabbing,
            Pulling,
            Eating,
            Digesting,
            Scat,
            Dead,
        }

        private State currentState = State.Idle;

        private Transform target;
        private bool tongueExtended = false;
        private bool liftingPrey = false;
        private float currentTongueLength = 0f;
        private float targetTongueLength = 0f;
        private float killVictimTime = -1f;
        private Vector3 originalPlayerPosition;
        private Quaternion originalPlayerRotation;
        private bool hasGrabbedPlayer = false;
        private float smoothedBobbingAmount = 0f;
        private float bobbingSmoothTime = 0.08f;
        private float bobbingVelocity = 0f;
        private float lastSoundTime = 0f;
        private float soundInterval = 5f;

        public static bool isABarnacleAttackingAlready = false;

        private bool isBouncing = false;
        private float bounceStartTime = 0f;
        private float baseTongueLength = 0f;

        public bool enablePullingBounce = true;
        public float pullingBounceAmount = 0.14f;
        public float pullingBounceFrequency = 4f;
        public AnimationCurve pullingBounceCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        private float pullingBounceTimer = 0f;

        public BarnacleType BarnacleType = BarnacleType.Default;

        private BoxCollider boxCollider;
        public float tongueGroundOffset = 0.3f;

        public Transform[] tongueBones;

        private Rigidbody grabbedRigidbody = null;
        private bool isSpittingOut = false;
        private float spitOutStartTime = 0f;
        private float spitOutDuration = 2f;
        private Transform grabbedTargetTransform = null;
        public bool noGibsOnEat = false;

        // Cache for target detection optimization
        private float lastTargetSearchTime = -10f;

        private Transform cachedNearestTarget = null;
        private const float targetSearchInterval = 2f;

        // Digestion state
        private float digestingStartTime;

        public float digestionDuration = 90f;

        public LayerMask lastLocoLayers;

        protected override void Start()
        {
            maxHealth = 35f;
            isDangerous = true;
            base.Start();

            Initialize();
        }

        private void Initialize()
        {
            if (rb == null)
                rb = GetComponent<Rigidbody>();

            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();

            if (animator == null)
                animator = GetComponentInChildren<Animator>();

            boxCollider = GetComponent<BoxCollider>();
            if (boxCollider == null)
                boxCollider = gameObject.AddComponent<BoxCollider>();

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }

            // Setup tongue transforms
            SetupTongueTransforms();
            ConfigureAudioSource();
            UpdateMaxTongueLength();

            ApplyBarnacleType();
        }

        private void SetupTongueTransforms()
        {
            if (transform.childCount > 0)
            {
                var child0 = transform.GetChild(0);
                if (child0.childCount > 0)
                {
                    var child1 = child0.GetChild(0);
                    if (child1.childCount > 1)
                    {
                        tongueTransform = child1.GetChild(1);
                        if (child1.childCount > 2)
                            mouthTransform = child1.GetChild(2);
                    }
                }
            }

            if (tongueTransform != null)
            {
                Vector3 localPosition = tongueTransform.localPosition;
                localPosition.z = 0;
                tongueTransform.localPosition = localPosition;

                SetupTongueBones();
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void SetupTongueBones()
        {
            var bones = new List<Transform>();
            var current = tongueTransform;

            while (current != null && current.childCount > 0)
            {
                bones.Add(current);
                current = current.GetChild(0);
            }
            if (current != null)
                bones.Add(current);

            tongueBones = bones.ToArray();
        }

        private void ApplyBarnacleType()
        {
            switch (BarnacleType)
            {
                case BarnacleType.FastBarnacle:
                    tongueExtendSpeed = 13f;
                    tonguePullSpeed = 15f;
                    detectionRange = 8f;
                    maxHealth = 25f;
                    currentHealth = maxHealth;
                    if (animator != null)
                        animator.speed = 2f;
                    digestionDuration = 20f;
                    ApplyFastBarnacleVisuals();
                    break;
            }
        }

        private void ApplyFastBarnacleVisuals()
        {
            var smr = GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null && smr.materials != null)
            {
                foreach (var mat in smr.materials)
                {
                    if (mat != null)
                    {
                        mat.color = new Color(0.8f, 0.2f, 0.2f, 0.7f);
                        mat.SetColor("_EmissionColor", new Color(0.8f, 0.2f, 0.2f, 0.7f) * 2f);
                    }
                }
            }
        }

        private void ConfigureAudioSource()
        {
            if (audioSource != null)
            {
                audioSource.spatialBlend = 1f;
                audioSource.rolloffMode = AudioRolloffMode.Linear;
                audioSource.maxDistance = detectionRange * 2f;
                audioSource.volume = 0.5f;
            }
        }

        protected override void OnDestroy()
        {
            ReleasePlayer();
            base.OnDestroy();
        }

        protected override void Update()
        {
            if (isDead) return;

            if (mindControl)
            {
                if (mindControlCamera == null)
                {
                    CreateMindControlCamera();
                }
                HandleMindControlCameraInput();
            }
            else
            {
                if (mindControlCamera != null)
                {
                    DestroyMindControlCamera();
                }
            }

            base.Update();

            PlayRandomSounds();
            UpdateTongueMovement();
            UpdateMaxTongueLength();
            UpdateBoxColliderSize();
        }


        protected override void Think()
        {
            if (isDead) return;

            switch (currentState)
            {
                case State.Idle:
                    HandleIdle();
                    break;

                case State.Extending:
                    HandleExtending();
                    break;

                case State.Grabbing:
                    HandleGrabbing();
                    break;

                case State.Pulling:
                    HandlePulling();
                    break;

                case State.Eating:
                    HandleEating();
                    break;

                case State.Digesting:
                    HandleDigesting();
                    break;

                case State.Scat:
                    HandleScat();
                    break;
            }
        }

        private void HandleIdle()
        {
            SetAnimation("idle");

            // Use cached target search for performance
            if (Time.time - lastTargetSearchTime > targetSearchInterval)
            {
                cachedNearestTarget = FindNearestTarget();
                lastTargetSearchTime = Time.time;
            }

            target = cachedNearestTarget;

            if (target != null)
            {
                ChangeState(State.Extending);
                PlaySound(alertSounds);
            }
        }

        private void HandleExtending()
        {
            // Check for closer targets occasionally
            if (Time.time - lastTargetSearchTime > targetSearchInterval)
            {
                Transform newTarget = FindNearestTarget();
                lastTargetSearchTime = Time.time;
                cachedNearestTarget = newTarget;
            }

            Transform newTargetCached = cachedNearestTarget;
            if (newTargetCached != null && newTargetCached != target)
            {
                float newDist = Vector3.Distance(transform.position, newTargetCached.position);
                float currDist = target != null ? Vector3.Distance(transform.position, target.position) : float.MaxValue;
                if (newDist < currDist)
                {
                    target = newTargetCached;
                }
            }

            if (target == null)
            {
                ChangeState(State.Idle);
                return;
            }

            float distanceToTarget = Vector3.Distance(transform.position, target.position);
            float extendDistance = Mathf.Min(distanceToTarget, maxTongueLength);

            // Check for ground obstruction
            RaycastHit hit;
            if (Physics.Raycast(transform.position, Vector3.down, out hit, extendDistance, groundLayer))
            {
                return; // Paused by ground
            }

            if (tongueExtended && IsTouchingTarget())
            {
                ChangeState(State.Grabbing);
            }
        }

        private void HandleGrabbing()
        {
            SetAnimation("attack_loop");
            if (target == null)
            {
                ChangeState(State.Idle);
                return;
            }

            if (target == GorillaTagger.Instance.transform)
            {
                if (!isABarnacleAttackingAlready)
                {
                    isABarnacleAttackingAlready = true;
                    GrabTarget();
                    ChangeState(State.Pulling);
                    PlaySound(alertSounds);
                }
                else
                {
                    ChangeState(State.Idle);
                }
            }
            else
            {
                var rb = target.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    grabbedRigidbody = rb;
                    grabbedTargetTransform = target;
                    rb.isKinematic = true;
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    if (tongueTransform != null)
                    {
                        rb.transform.position = tongueTransform.position;
                        rb.transform.SetParent(tongueTransform, true);
                    }
                    ChangeState(State.Pulling);
                    PlaySound(alertSounds);
                }
                else
                {
                    ChangeState(State.Idle);
                }
            }
        }

        private void HandlePulling()
        {
            SetAnimation("attack_loop");
            if (target == null)
            {
                if (hasGrabbedPlayer)
                    isABarnacleAttackingAlready = false;
                ChangeState(State.Idle);
                return;
            }

            if (target == GorillaTagger.Instance.transform)
            {
                if (!hasGrabbedPlayer)
                {
                    isABarnacleAttackingAlready = false;
                    ChangeState(State.Idle);
                    return;
                }

                float distanceToMouth = currentTongueLength;
                if (distanceToMouth <= 0.06)
                {
                    ChangeState(State.Eating);
                    killVictimTime = Time.time + 0.03f;
                }
            }
            else if (grabbedRigidbody != null && grabbedTargetTransform != null)
            {
                float distanceToMouth = currentTongueLength;
                if (!isSpittingOut && distanceToMouth <= 0.06f)
                {
                    if (IsEdibleTarget(grabbedTargetTransform))
                    {
                        Destroy(grabbedTargetTransform.gameObject);
                        grabbedRigidbody = null;
                        grabbedTargetTransform = null;
                        ChangeState(State.Digesting);
                    }
                    else
                    {
                        isSpittingOut = true;
                        spitOutStartTime = Time.time;
                        noGibsOnEat = true;
                        ChangeState(State.Scat);
                    }
                }
            }
        }

        private void HandleEating()
        {
            SetAnimation("attack_loop");

            if (hasGrabbedPlayer)
            {
                GTPlayer.Instance.locomotionEnabledLayers = lastLocoLayers;
            }

            if (Time.time >= killVictimTime && killVictimTime != -1f)
            {
                KillTarget();
                ChangeState(State.Digesting);
            }
            else
            {
                if (UnityEngine.Random.Range(0f, 1f) < 0.02f)
                {
                    PlaySound(chewSounds);
                }
            }
        }

        private void HandleDigesting()
        {
            SetAnimation("digesting");

            if (digestingStartTime == 0f)
            {
                digestingStartTime = Time.time;
            }

            if (Time.time - digestingStartTime >= digestionDuration)
            {
                ChangeState(State.Scat);
                digestingStartTime = 0f;
            }
        }

        private void HandleScat()
        {
            SetAnimation("scat");

            if (isSpittingOut && grabbedRigidbody != null && grabbedTargetTransform != null)
            {
                if (Time.time - spitOutStartTime > 0.5f)
                {
                    grabbedTargetTransform.SetParent(null, true);
                    grabbedRigidbody.isKinematic = false;
                    grabbedRigidbody.AddForce(
                        Vector3.down * 8f + UnityEngine.Random.onUnitSphere * 2f,
                        ForceMode.Impulse
                    );
                    grabbedRigidbody = null;
                    grabbedTargetTransform = null;
                    isSpittingOut = false;
                }
            }

            // Check if scat animation is complete
            if (animator != null)
            {
                AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                if (stateInfo.IsName("scat") && stateInfo.normalizedTime >= 1.0f)
                {
                    ChangeState(State.Idle);
                    noGibsOnEat = false;
                }
            }
            else
            {
                // Fallback if no animator
                ScheduleTask(() => ChangeState(State.Idle), 3f);
            }
        }

        private bool IsEdibleTarget(Transform target)
        {
            return target.GetComponent<GPhys.Types.Objects.Houndeye>() != null ||
                   target.GetComponent<GPhys.Types.Objects.Headcrab>() != null ||
                   target.GetComponent<GNPC>() != null;
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            currentState = newState;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Pulling:
                    pullingBounceTimer = 0f;
                    break;

                case State.Digesting:
                    digestingStartTime = Time.time;
                    break;
            }
        }

        private Transform FindNearestTarget()
        {
            Transform closestTarget = null;
            float closestDistanceSqr = detectionRange * detectionRange;
            Vector3 myPos = transform.position;

            // Check player first (highest priority)
            var player = GorillaTagger.Instance;
            if (player != null)
            {
                float distSqr = (myPos - player.transform.position).sqrMagnitude;
                if (distSqr <= closestDistanceSqr)
                {
                    closestTarget = player.transform;
                    closestDistanceSqr = distSqr;
                }
            }

            // Check NPCs
            var gnpcs = Plugin.EmulateFindGNPC();
            for (int i = 0; i < gnpcs.Length; i++)
            {
                var npc = gnpcs[i];
                if (npc == null || npc == this || !npc.enabled || npc.IsDead)
                    continue;

                var go = npc.gameObject;
                if (go == null || !go.activeInHierarchy)
                    continue;

                var npcRb = npc.GetComponent<Rigidbody>();
                if (npcRb == null || npcRb.isKinematic)
                    continue;

                if (GibSystem.activeGibs.Any(g => g.instance == go))
                    continue;

                float distSqr = (myPos - npc.transform.position).sqrMagnitude;
                if (distSqr <= closestDistanceSqr)
                {
                    closestTarget = npc.transform;
                    closestDistanceSqr = distSqr;
                }
            }

            // Check other rigidbodies as fallback
            var allRigidbodies = GameObject.FindObjectsOfType<Rigidbody>();
            for (int i = 0; i < allRigidbodies.Length; i++)
            {
                var rb = allRigidbodies[i];
                if (rb == null || rb.gameObject == this.gameObject)
                    continue;

                var go = rb.gameObject;
                if (!go.activeInHierarchy || rb.isKinematic)
                    continue;

                if (rb.GetComponent<GorillaTagger>() != null)
                    continue;

                if (GibSystem.activeGibs.Any(g => g.instance == go))
                    continue;

                float distSqr = (myPos - rb.transform.position).sqrMagnitude;
                if (distSqr <= closestDistanceSqr)
                {
                    closestTarget = rb.transform;
                    closestDistanceSqr = distSqr;
                }
            }

            return closestTarget;
        }

        private bool IsTouchingTarget()
        {
            if (target == null || tongueTransform == null)
                return false;

            Vector3 tongueEnd = transform.position + Vector3.down * currentTongueLength;
            float distanceToTarget = Vector3.Distance(tongueEnd, target.position);
            return distanceToTarget <= 2f;
        }

        private void GrabTarget()
        {
            if (target == GorillaTagger.Instance.transform)
            {
                hasGrabbedPlayer = true;
                liftingPrey = true;

                originalPlayerPosition = GTPlayer.Instance.transform.position;
                originalPlayerRotation = GTPlayer.Instance.turnParent.transform.rotation;

                GPhysGorTag.isInVehicle = true;

                EZBHaptic.GPhysHaptics.PlayNPCHaptic("barnacle", "grab");

                if (XRSettings.isDeviceActive)
                {
                    currentTongueLength = currentTongueLength - 2f;
                    lastLocoLayers = GTPlayer.Instance.locomotionEnabledLayers;
                    GTPlayer.Instance.locomotionEnabledLayers = 0;
                }

                if (tongueTransform != null)
                {
                    GTPlayer.Instance.transform.position = Vector3.Lerp(
                        GTPlayer.Instance.transform.position,
                        tongueTransform.position,
                        0.5f
                    );
                }
            }
        }

        private void KillTarget()
        {
            if (hasGrabbedPlayer)
            {
                ReleasePlayer();
                DeathMGR.KillPlayer();
            }

            PlaySound(chewSounds);
            ResetTongue();
            isABarnacleAttackingAlready = false;
        }

        private void ReleasePlayer()
        {
            if (!hasGrabbedPlayer)
                return;

            hasGrabbedPlayer = false;
            liftingPrey = false;
            GPhysGorTag.isInVehicle = false;

            GTPlayer.Instance.locomotionEnabledLayers = lastLocoLayers;

            if (GTPlayer.Instance != null)
            {
                GTPlayer.Instance.turnParent.transform.rotation = originalPlayerRotation;
                GorillaTagger.Instance.rigidbody.isKinematic = false;
            }
            isABarnacleAttackingAlready = false;
        }

        private void ResetTongue()
        {
            currentTongueLength = 0f;
            targetTongueLength = 0f;
            tongueExtended = false;
            target = null;
            isBouncing = false;
            UpdateTongueLength();
        }

        private void UpdateTongueMovement()
        {
            if (currentState == State.Dead)
                return;

            switch (currentState)
            {
                case State.Extending:
                    UpdateTongueExtension();
                    break;

                case State.Pulling:
                    UpdateTonguePulling();
                    break;

                case State.Idle:
                    UpdateTongueRetraction();
                    break;
            }

            if (isBouncing && enableBounce)
            {
                UpdateBounceEffect();
            }

            UpdateTongueLength();
        }

        private void UpdateTongueExtension()
        {
            if (target == null)
                return;

            float distanceToTarget = Vector3.Distance(transform.position, target.position);
            targetTongueLength = Mathf.Min(distanceToTarget, maxTongueLength);

            currentTongueLength = Mathf.MoveTowards(
                currentTongueLength,
                targetTongueLength,
                tongueExtendSpeed * Time.deltaTime
            );

            if (Mathf.Abs(currentTongueLength - targetTongueLength) < 0.05f)
            {
                currentTongueLength = targetTongueLength;
                tongueExtended = true;

                if (enableBounce)
                {
                    StartBounceEffect();
                }
            }
        }

        private void UpdateTonguePulling()
        {
            if (target == GorillaTagger.Instance.transform)
            {
                if (!hasGrabbedPlayer || target == null)
                    return;

                targetTongueLength = Mathf.Max(
                    targetTongueLength - tonguePullSpeed * Time.deltaTime,
                    0f
                );
                currentTongueLength = Mathf.MoveTowards(
                    currentTongueLength,
                    targetTongueLength,
                    tonguePullSpeed * Time.deltaTime
                );

                float targetBobbingAmount = 0f;
                if (animator != null)
                {
                    targetBobbingAmount = animator.GetFloat("BobbingAmount");
                }
                smoothedBobbingAmount = Mathf.SmoothDamp(
                    smoothedBobbingAmount,
                    targetBobbingAmount,
                    ref bobbingVelocity,
                    bobbingSmoothTime
                );
                float bobbingAmount = smoothedBobbingAmount;

                float effectiveTongueLength = currentTongueLength + bobbingAmount;

                Vector3 headOffset = Camera.main.transform.position - GTPlayer.Instance.transform.position;
                Vector3 tongueHeadPosition = (transform.position + Vector3.down * effectiveTongueLength) - headOffset;

                GTPlayer.Instance.transform.position = tongueHeadPosition;
                GTPlayer.Instance.lastHeadPosition = tongueHeadPosition;

                GTPlayer.Instance.turnParent.transform.rotation = originalPlayerRotation;
                GTHealth.Instance.DoLaunch(Vector3.zero);
            }
            else if (grabbedRigidbody != null && grabbedTargetTransform != null)
            {
                targetTongueLength = Mathf.Max(
                    targetTongueLength - tonguePullSpeed * Time.deltaTime,
                    0f
                );
                currentTongueLength = Mathf.MoveTowards(
                    currentTongueLength,
                    targetTongueLength,
                    tonguePullSpeed * Time.deltaTime
                );

                Vector3 tongueEnd = transform.position + Vector3.down * currentTongueLength;
                grabbedTargetTransform.position = tongueEnd;
            }
        }

        private void UpdateTongueRetraction()
        {
            if (currentTongueLength > 0f && target == null)
            {
                currentTongueLength = Mathf.MoveTowards(
                    currentTongueLength,
                    0f,
                    tongueRetractSpeed * Time.deltaTime
                );

                if (currentTongueLength < 0.01f)
                {
                    currentTongueLength = 0f;
                    tongueExtended = false;
                }
            }
        }

        private void StartBounceEffect()
        {
            if (!enableBounce)
                return;

            isBouncing = true;
            bounceStartTime = Time.time;
            baseTongueLength = currentTongueLength;
        }

        private void UpdateBounceEffect()
        {
            float bounceTime = Time.time - bounceStartTime;
            float bounceDuration = 0.3f;

            if (bounceTime < bounceDuration)
            {
                float bounceProgress = bounceTime / bounceDuration;
                float bounceOffset = Mathf.Sin(bounceProgress * Mathf.PI * 2f) * bounceAmount * (1f - bounceProgress);
                currentTongueLength = baseTongueLength + bounceOffset;
            }
            else
            {
                isBouncing = false;
                currentTongueLength = baseTongueLength;
            }
        }

        private void UpdateTongueLength()
        {
            if (tongueTransform != null)
            {
                Vector3 position = tongueTransform.localPosition;
                position.z = -currentTongueLength * 0.4f;
                tongueTransform.localPosition = position;
            }
        }

        private void SetAnimation(string animationName)
        {
            if (animator != null)
            {
                animator.Play(animationName);
            }
        }

        private void PlaySound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip);
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > soundInterval && UnityEngine.Random.Range(0f, 1f) < 0.1f)
            {
                if (currentState == State.Idle)
                {
                    PlaySound(idleSounds);
                }
                lastSoundTime = Time.time;
            }
        }

        public override void TakeDamage(float damage)
        {
            if (currentState == State.Dead)
                return;

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (GetActivity() == "idle")
            {
                SetAnimation("small_flinch");
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            SetAnimation("die");
            PlaySound(deathSounds);

            if (hasGrabbedPlayer)
            {
                ReleasePlayer();
            }

            if (grabbedRigidbody != null && grabbedTargetTransform != null)
            {
                grabbedTargetTransform.SetParent(null, true);
                grabbedRigidbody.isKinematic = false;
                grabbedRigidbody = null;
                grabbedTargetTransform = null;
                isSpittingOut = false;
            }

            ResetTongue();
            isABarnacleAttackingAlready = false;

            Destroy(gameObject, 120f);
        }

        private void UpdateMaxTongueLength()
        {
            RaycastHit hit;
            if (Physics.Raycast(transform.position, Vector3.down, out hit, 1000f, groundLayer))
            {
                float groundDistance = hit.distance;
                maxTongueLength = Mathf.Max(groundDistance - tongueGroundOffset, 0.1f);
            }
            else
            {
                maxTongueLength = 5f;
            }
        }

        private void UpdateBoxColliderSize()
        {
            if (boxCollider == null)
                return;

            Vector3 size = boxCollider.size;
            size.y = currentTongueLength;
            boxCollider.size = size;

            Vector3 center = boxCollider.center;
            center.y = -currentTongueLength * 0.5f;
            boxCollider.center = center;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (currentState == State.Extending && tongueExtended)
            {
                if (other == GorillaTagger.Instance.bodyCollider || other == GorillaTagger.Instance.headCollider)
                {
                    target = GorillaTagger.Instance.transform;
                    ChangeState(State.Grabbing);
                    return;
                }

                var gnpc = other.GetComponent<GNPC>();
                if (gnpc != null)
                {
                    target = gnpc.transform;
                    ChangeState(State.Grabbing);
                    return;
                }

                var rb = other.attachedRigidbody;
                if (rb != null && rb != this.rb && rb.GetComponent<GorillaTagger>() == null)
                {
                    target = rb.transform;
                    ChangeState(State.Grabbing);
                    return;
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (currentState == State.Extending && tongueExtended)
            {
                var gnpc = collision.collider.GetComponent<GNPC>();
                if (gnpc != null)
                {
                    target = gnpc.transform;
                    ChangeState(State.Grabbing);
                    return;
                }

                var rb = collision.collider.attachedRigidbody;
                if (rb != null && rb != this.rb && rb.GetComponent<GorillaTagger>() == null)
                {
                    target = rb.transform;
                    ChangeState(State.Grabbing);
                    return;
                }
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        private string GetActivity()
        {
            return currentState == State.Idle ? "idle" : currentState.ToString().ToLower();
        }
    }
}
