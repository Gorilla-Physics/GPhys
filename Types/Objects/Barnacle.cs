using System.Collections;
using System.Collections.Generic;
using System.Linq;
using GorillaLocomotion;
using GPhys.Types.Abstracts;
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

    public class Barnacle : MonoBehaviour
    {
        public float detectionRange = 512f;
        public float tongueExtendSpeed = 999f;
        public float tonguePullSpeed = 0.3f;
        public float maxTongueLength = 2048f;
        public float killDistance = 0.3f;
        public float health = 35f;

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
        private float currentHealth;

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

        private void Log(string message) { }

        public void Init()
        {
            Log("Initializing Barnacle...");
            currentHealth = health;

            if (rb == null)
            {
                rb = GetComponent<Rigidbody>();
                Log("Rigidbody assigned via GetComponent.");
            }

            if (audioSource == null)
            {
                audioSource = GetComponent<AudioSource>();
                Log("AudioSource assigned via GetComponent.");
            }

            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
                Log("Animator assigned via GetComponentInChildren.");
            }

            boxCollider = GetComponent<BoxCollider>();
            if (boxCollider == null)
            {
                boxCollider = gameObject.AddComponent<BoxCollider>();
                Log("BoxCollider assigned via AddComponent.");
            }

            rb.isKinematic = true;
            rb.useGravity = false;

            tongueTransform = this.transform.GetChild(0).GetChild(0).GetChild(1);
            mouthTransform = this.transform.GetChild(0).GetChild(0).GetChild(2);

            Vector3 localPosition = tongueTransform.localPosition;
            localPosition.z = 0;
            tongueTransform.localPosition = localPosition;

            var bones = new List<Transform>();
            var current = tongueTransform;

            while (current.childCount > 0)
            {
                bones.Add(current);
                current = current.GetChild(0);
            }
            bones.Add(current);

            tongueBones = bones.ToArray();

            Log("Tongue and mouth transforms assigned.");

            UpdateMaxTongueLength();

            switch (BarnacleType)
            {
                case BarnacleType.FastBarnacle:
                    tongueExtendSpeed = 13f;
                    tonguePullSpeed = 15f;
                    detectionRange = 8f;
                    health = 25f;
                    animator.speed = 2f;
                    digestionDuration = 20f;
                    var smr = GetComponentInChildren<SkinnedMeshRenderer>();
                    if (smr != null && smr.materials != null)
                    {
                        foreach (var mat in smr.materials)
                        {
                            if (mat != null)
                            {
                                mat.color = new Color(0.8f, 0.2f, 0.2f, 0.7f);
                                mat.SetColor(
                                    "_EmissionColor",
                                    new Color(0.8f, 0.2f, 0.2f, 0.7f) * 2f
                                );
                            }
                        }
                    }
                    Log("Barnacle type set to FastBarnacle.");
                    break;
            }

            SetState(State.Idle);
            StartCoroutine(BarnacleThink());
        }

        public void OnDestroy()
        {
            ReleasePlayer();
        }

        void Update()
        {
            PlayRandomSounds();
            UpdateTongueMovement();
            UpdateMaxTongueLength();
            UpdateBoxColliderSize();
        }

        void UpdateTongueMovement()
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

        void UpdateTongueExtension()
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

            Log($"Extending tongue. Current length: {currentTongueLength:F2}.");

            if (Mathf.Abs(currentTongueLength - targetTongueLength) < 0.05f)
            {
                currentTongueLength = targetTongueLength;
                tongueExtended = true;
                Log("Tongue fully extended.");

                if (enableBounce)
                {
                    StartBounceEffect();
                }
            }
        }

        void UpdateTonguePulling()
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

                Vector3 headOffset =
                    Camera.main.transform.position - GTPlayer.Instance.transform.position;
                Vector3 tongueHeadPosition =
                    (transform.position + Vector3.down * effectiveTongueLength) - headOffset;

                GTPlayer.Instance.transform.position = tongueHeadPosition;
                GTPlayer.Instance.lastHeadPosition = tongueHeadPosition;

                GTPlayer.Instance.turnParent.transform.rotation = originalPlayerRotation;
                GTPlayer.Instance.DoLaunch(Vector3.zero);

                Log(
                    $"Player pulled with animation bobbing. Tongue length: {currentTongueLength:F2}, bobbing: {bobbingAmount:F2}."
                );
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

                Log($"Non-player target pulled. Tongue length: {currentTongueLength:F2}.");

                if (!isSpittingOut && currentTongueLength <= 0.06f)
                {
                    if (
                        grabbedTargetTransform.GetComponent<GPhys.Types.Objects.Houndeye>() != null
                        || grabbedTargetTransform.GetComponent<GPhys.Types.Objects.HeadcrabAI>()
                            != null
                    )
                    {
                        Log("Non-player target reached mouth. Eating.");
                        Destroy(grabbedTargetTransform.gameObject);
                        grabbedRigidbody = null;
                        grabbedTargetTransform = null;
                        SetState(State.Digesting);
                    }
                    else
                    {
                        Log("Generic Rigidbody reached mouth. Spitting out.");
                        isSpittingOut = true;
                        spitOutStartTime = Time.time;
                        noGibsOnEat = true;
                        SetState(State.Scat);
                    }
                }
            }
        }

        void UpdateTongueRetraction()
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
                    Log("Tongue fully retracted.");
                }

                Log($"Retracting tongue. Current length: {currentTongueLength:F2}.");
            }
        }

        void StartBounceEffect()
        {
            if (!enableBounce)
                return;

            isBouncing = true;
            bounceStartTime = Time.time;
            baseTongueLength = currentTongueLength;
            Log("Starting bounce effect.");
        }

        void UpdateBounceEffect()
        {
            float bounceTime = Time.time - bounceStartTime;
            float bounceDuration = 0.3f;

            if (bounceTime < bounceDuration)
            {
                float bounceProgress = bounceTime / bounceDuration;
                float bounceOffset =
                    Mathf.Sin(bounceProgress * Mathf.PI * 2f)
                    * bounceAmount
                    * (1f - bounceProgress);
                currentTongueLength = baseTongueLength + bounceOffset;
            }
            else
            {
                isBouncing = false;
                currentTongueLength = baseTongueLength;
                Log("Bounce effect completed.");
            }
        }

        IEnumerator BarnacleThink()
        {
            Log("BarnacleThink coroutine started.");
            while (currentState != State.Dead)
            {
                Log($"BarnacleThink: Current state is {currentState}.");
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

                yield return new WaitForSeconds(0.02f);
            }
            Log("BarnacleThink coroutine ended (Dead state reached).");
        }

        void HandleIdle()
        {
            Log("HandleIdle called.");
            SetAnimation("idle");

            target = FindNearestTarget();

            if (target != null)
            {
                Log($"Target found: {target.name}. Switching to Extending state.");
                if (currentState != State.Extending)
                {
                    SetState(State.Extending);
                    PlaySound(alertSounds);
                }
            }
        }

        private float lastTargetSearchTime = -10f;
        private Transform cachedNearestTarget = null;
        private const float targetSearchInterval = 10f;

        void HandleExtending()
        {
            Log("HandleExtending called.");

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
                float currDist =
                    target != null
                        ? Vector3.Distance(transform.position, target.position)
                        : float.MaxValue;
                if (newDist < currDist)
                {
                    Log(
                        $"Found a closer target: {newTargetCached.name} (distance: {newDist:F2}). Switching target."
                    );
                    target = newTargetCached;
                }
            }

            if (target == null)
            {
                Log("No target found. Returning to Idle state.");
                SetState(State.Idle);
                return;
            }

            float distanceToTarget = Vector3.Distance(transform.position, target.position);
            float extendDistance = Mathf.Min(distanceToTarget, maxTongueLength);

            RaycastHit hit;
            if (
                Physics.Raycast(
                    transform.position,
                    Vector3.down,
                    out hit,
                    extendDistance,
                    groundLayer
                )
            )
            {
                Log(
                    $"Raycast hit {hit.collider.name} while extending tongue. Pausing tongue extension."
                );
                return;
            }

            if (tongueExtended && IsTouchingTarget())
            {
                Log("Tongue is touching target. Switching to Grabbing state.");
                SetState(State.Grabbing);
            }
        }

        void HandleGrabbing()
        {
            Log("HandleGrabbing called.");
            SetAnimation("attack_loop");
            if (target == null)
            {
                Log("No target to grab. Returning to Idle state.");
                SetState(State.Idle);
                return;
            }

            if (target == GorillaTagger.Instance.transform)
            {
                if (!isABarnacleAttackingAlready)
                {
                    isABarnacleAttackingAlready = true;
                    GrabTarget();
                    Log("Player grabbed. Switching to Pulling state.");
                    SetState(State.Pulling);
                    PlaySound(alertSounds);
                }
                else
                {
                    Log(
                        "Another Barnacle is already attacking the player. Returning to Idle state."
                    );
                    SetState(State.Idle);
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
                    rb.transform.position = tongueTransform.position;
                    rb.transform.SetParent(tongueTransform, true);
                    Log("Non-player target grabbed. Switching to Pulling state.");
                    SetState(State.Pulling);
                    PlaySound(alertSounds);
                }
                else
                {
                    Log("Target has no Rigidbody. Returning to Idle state.");
                    SetState(State.Idle);
                }
            }
        }

        void HandlePulling()
        {
            Log("HandlePulling called.");
            SetAnimation("attack_loop");
            if (target == null)
            {
                if (hasGrabbedPlayer)
                    isABarnacleAttackingAlready = false;
                Log("No target. Returning to Idle state.");
                SetState(State.Idle);
                return;
            }

            if (target == GorillaTagger.Instance.transform)
            {
                if (!hasGrabbedPlayer)
                {
                    isABarnacleAttackingAlready = false;
                    Log("Player not grabbed. Returning to Idle state.");
                    SetState(State.Idle);
                    return;
                }

                float distanceToMouth = currentTongueLength;
                Log($"Pulling player. Distance to mouth: {distanceToMouth:F2}.");
                if (distanceToMouth <= 0.06)
                {
                    Log("Player within kill distance. Switching to Eating state.");
                    SetState(State.Eating);
                    killVictimTime = Time.time + 0.03f;
                }
            }
            else if (grabbedRigidbody != null && grabbedTargetTransform != null)
            {
                float distanceToMouth = currentTongueLength;
                Log($"Pulling non-player target. Distance to mouth: {distanceToMouth:F2}.");
                if (!isSpittingOut && distanceToMouth <= 0.06f)
                {
                    if (
                        grabbedTargetTransform.GetComponent<GPhys.Types.Objects.Houndeye>() != null
                        || grabbedTargetTransform.GetComponent<GPhys.Types.Objects.HeadcrabAI>()
                            != null
                    )
                    {
                        Log("Non-player target within mouth. Eating.");
                        Destroy(grabbedTargetTransform.gameObject);
                        grabbedRigidbody = null;
                        grabbedTargetTransform = null;
                        SetState(State.Digesting);
                    }
                    else
                    {
                        Log("Generic Rigidbody within mouth. Spitting out.");
                        isSpittingOut = true;
                        spitOutStartTime = Time.time;
                        noGibsOnEat = true;
                        SetState(State.Scat);
                    }
                }
            }
        }

        void HandleEating()
        {
            Log("HandleEating called.");
            SetAnimation("attack_loop");

            GTPlayer.Instance.locomotionEnabledLayers = lastLocoLayers;

            if (Time.time >= killVictimTime && killVictimTime != -1f)
            {
                Log("Kill victim time reached. Killing target.");
                KillTarget();
                SetState(State.Digesting);
            }
            else
            {
                if (UnityEngine.Random.Range(0f, 1f) < 0.02f)
                {
                    Log("Playing chew sound during eating.");
                    PlaySound(chewSounds);
                }
            }
        }

        Transform FindNearestTarget()
        {
            Transform closestTarget = null;
            float closestDistanceSqr = detectionRange * detectionRange;
            Vector3 myPos = transform.position;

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

            var houndeyes = GameObject.FindObjectsOfType<GPhys.Types.Objects.Houndeye>();
            for (int i = 0, len = houndeyes.Length; i < len; ++i)
            {
                var h = houndeyes[i];
                if (h == null || !h.enabled)
                    continue;
                var go = h.gameObject;
                if (go == null || !go.activeInHierarchy)
                    continue;
                var hRb = h.GetComponent<Rigidbody>();
                if (hRb == null || hRb.isKinematic)
                    continue;
                if (GibSystem.activeGibs.Any(g => g.instance == go))
                    continue;
                float distSqr = (myPos - h.transform.position).sqrMagnitude;
                if (distSqr <= closestDistanceSqr)
                {
                    closestTarget = h.transform;
                    closestDistanceSqr = distSqr;
                }
            }

            var headcrabs = GameObject.FindObjectsOfType<GPhys.Types.Objects.HeadcrabAI>();
            for (int i = 0, len = headcrabs.Length; i < len; ++i)
            {
                var h = headcrabs[i];
                if (h == null || !h.enabled)
                    continue;
                var go = h.gameObject;
                if (go == null || !go.activeInHierarchy)
                    continue;
                var hRb = h.GetComponent<Rigidbody>();
                if (hRb == null || hRb.isKinematic)
                    continue;
                if (GibSystem.activeGibs.Any(g => g.instance == go))
                    continue;
                float distSqr = (myPos - h.transform.position).sqrMagnitude;
                if (distSqr <= closestDistanceSqr)
                {
                    closestTarget = h.transform;
                    closestDistanceSqr = distSqr;
                }
            }

            var gnpcs = GameObject.FindObjectsOfType<GNPC>();
            for (int i = 0, len = gnpcs.Length; i < len; ++i)
            {
                var npc = gnpcs[i];
                if (npc == null || !npc.enabled)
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

            var allRigidbodies = GameObject.FindObjectsOfType<Rigidbody>();
            for (int i = 0, len = allRigidbodies.Length; i < len; ++i)
            {
                var rb = allRigidbodies[i];
                if (rb == null || rb.gameObject == this.gameObject)
                    continue;
                var go = rb.gameObject;
                if (!go.activeInHierarchy || rb.isKinematic)
                    continue;
                if (rb.GetComponent<GorillaTagger>() != null)
                    continue;
                if (rb.GetComponent<GPhys.Types.Objects.Houndeye>() != null)
                    continue;
                if (rb.GetComponent<GPhys.Types.Objects.HeadcrabAI>() != null)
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

        bool IsTouchingTarget()
        {
            if (target == null)
                return false;

            Vector3 tongueEnd = transform.position + Vector3.down * currentTongueLength;
            float distanceToTarget = Vector3.Distance(tongueEnd, target.position);
            Log($"IsTouchingTarget: Distance to target: {distanceToTarget:F2}.");

            return distanceToTarget <= 2f;
        }

        public LayerMask lastLocoLayers;

        void GrabTarget()
        {
            Log("GrabTarget called.");
            if (target == GorillaTagger.Instance.transform)
            {
                hasGrabbedPlayer = true;
                liftingPrey = true;

                originalPlayerPosition = GTPlayer.Instance.transform.position;
                originalPlayerRotation = GTPlayer.Instance.turnParent.transform.rotation;

                GPhysGorTag.isInVehicle = true;

                if (XRSettings.isDeviceActive)
                {
                    currentTongueLength = currentTongueLength - 2f;
                    lastLocoLayers = GTPlayer.Instance.locomotionEnabledLayers;
                    GTPlayer.Instance.locomotionEnabledLayers = 0;
                }

                GTPlayer.Instance.transform.position = Vector3.Lerp(
                    GTPlayer.Instance.transform.position,
                    tongueTransform.position,
                    0.5f
                );
                Log("Player grabbed and moved to tongue end.");
            }
        }

        void UpdateTongueLength()
        {
            if (tongueTransform != null)
            {
                Vector3 position = tongueTransform.localPosition;
                position.z = -currentTongueLength * 0.4f;
                tongueTransform.localPosition = position;
            }
        }

        void KillTarget()
        {
            Log("KillTarget called.");
            if (hasGrabbedPlayer)
            {
                ReleasePlayer();
                Log("Player released and killed.");
                DeathMGR.KillPlayer();
            }

            PlaySound(chewSounds);
            ResetTongue();
            isABarnacleAttackingAlready = false;
        }

        void ReleasePlayer()
        {
            Log("ReleasePlayer called.");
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
                Log("Player rotation restored and rigidbody set to non-kinematic.");
            }
            isABarnacleAttackingAlready = false;
        }

        void ResetTongue()
        {
            Log("ResetTongue called.");
            currentTongueLength = 0f;
            targetTongueLength = 0f;
            tongueExtended = false;
            target = null;
            isBouncing = false;
            UpdateTongueLength();
        }

        void SetState(State newState)
        {
            Log($"State changed from {currentState} to {newState}.");
            if (newState == State.Pulling)
                pullingBounceTimer = 0f;
            currentState = newState;
        }

        void SetAnimation(string animationName)
        {
            if (animator != null)
            {
                Log($"Playing animation: {animationName}.");
                animator.Play(animationName);
            }
        }

        void PlaySound(AudioClip[] sounds)
        {
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                Log($"Playing sound: {clip.name}.");
                audioSource.PlayOneShot(clip);
            }
        }

        void PlayRandomSounds()
        {
            if (
                Time.time - lastSoundTime > soundInterval
                && UnityEngine.Random.Range(0f, 1f) < 0.1f
            )
            {
                if (currentState == State.Idle)
                {
                    Log("Playing random idle sound.");
                    PlaySound(idleSounds);
                }
                lastSoundTime = Time.time;
            }
        }

        public void TakeDamage(float damage)
        {
            Log($"TakeDamage called. Damage: {damage:F2}.");
            if (currentState == State.Dead)
                return;

            currentHealth -= damage;
            Log($"Current health: {currentHealth:F2}.");

            if (currentHealth <= 0)
            {
                Log("Health depleted. Dying.");
                Die();
            }
        }

        void Die()
        {
            Log("Die called.");
            SetState(State.Dead);
            SetAnimation("die");
            PlaySound(deathSounds);

            if (hasGrabbedPlayer)
            {
                Log("Releasing player on death.");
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

            Log("Scheduling Barnacle destruction in 120 seconds.");
            Destroy(gameObject, 120f);
        }

        void OnTriggerEnter(Collider other)
        {
            Debug.Log($"OnTriggerEnter called. Collider: {other.name}.");
            if (currentState == State.Extending && tongueExtended)
            {
                if (
                    other == GorillaTagger.Instance.bodyCollider
                    || other == GorillaTagger.Instance.headCollider
                )
                {
                    Log("Player collider detected during extending. Switching to Grabbing state.");
                    target = GorillaTagger.Instance.transform;
                    SetState(State.Grabbing);
                }

                var houndeye = other.GetComponent<GPhys.Types.Objects.Houndeye>();
                if (houndeye != null)
                {
                    Log("Houndeye detected during extending. Switching to Grabbing state.");
                    target = houndeye.transform;
                    SetState(State.Grabbing);
                    return;
                }

                var headcrab = other.GetComponent<GPhys.Types.Objects.HeadcrabAI>();
                if (headcrab != null)
                {
                    Log("HeadcrabAI detected during extending. Switching to Grabbing state.");
                    target = headcrab.transform;
                    SetState(State.Grabbing);
                    return;
                }

                var gnpc = other.GetComponent<GNPC>();
                if (gnpc != null)
                {
                    Log("GNPC detected during extending. Switching to Grabbing state.");
                    target = gnpc.transform;
                    SetState(State.Grabbing);
                    return;
                }

                var rb = other.attachedRigidbody;
                if (rb != null && rb != this.rb && rb.GetComponent<GorillaTagger>() == null)
                {
                    Log(
                        "Generic Rigidbody detected during extending. Switching to Grabbing state."
                    );
                    target = rb.transform;
                    SetState(State.Grabbing);
                    return;
                }
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            Log($"OnCollisionEnter called. Collider: {collision.collider.name}.");

            if (currentState == State.Extending && tongueExtended)
            {
                var houndeye = collision.collider.GetComponent<GPhys.Types.Objects.Houndeye>();
                if (houndeye != null)
                {
                    Log("Houndeye detected during extending. Switching to Grabbing state.");
                    target = houndeye.transform;
                    SetState(State.Grabbing);
                    return;
                }

                var headcrab = collision.collider.GetComponent<GPhys.Types.Objects.HeadcrabAI>();
                if (headcrab != null)
                {
                    Log("HeadcrabAI detected during extending. Switching to Grabbing state.");
                    target = headcrab.transform;
                    SetState(State.Grabbing);
                    return;
                }

                var gnpc = collision.collider.GetComponent<GNPC>();
                if (gnpc != null)
                {
                    Log("GNPC detected during extending. Switching to Grabbing state.");
                    target = gnpc.transform;
                    SetState(State.Grabbing);
                    return;
                }

                var rb = collision.collider.attachedRigidbody;
                if (rb != null && rb != this.rb && rb.GetComponent<GorillaTagger>() == null)
                {
                    Log(
                        "Generic Rigidbody detected during extending. Switching to Grabbing state."
                    );
                    target = rb.transform;
                    SetState(State.Grabbing);
                    return;
                }
            }
        }

        private void UpdateMaxTongueLength()
        {
            RaycastHit hit;
            if (Physics.Raycast(transform.position, Vector3.down, out hit, 1000f, groundLayer))
            {
                Debug.Log(maxTongueLength);
                float groundDistance = hit.distance;
                maxTongueLength = Mathf.Max(groundDistance - tongueGroundOffset, 0.1f);
                Log(
                    $"Calculated maxTongueLength: {maxTongueLength:F2} (groundDistance: {groundDistance:F2})"
                );
            }
            else
            {
                maxTongueLength = 5f;
                Log("Ground not found below Barnacle, using fallback maxTongueLength.");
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

        private float digestingStartTime;
        public float digestionDuration = 90f;

        void HandleDigesting()
        {
            Log("HandleDigesting called.");
            SetAnimation("digesting");

            if (digestingStartTime == 0f)
            {
                digestingStartTime = Time.time;
                Log("Starting digesting phase - 90 seconds.");
            }

            float digestingDuration = digestionDuration;
            if (Time.time - digestingStartTime >= digestingDuration)
            {
                Log("Digesting complete. Switching to Scat state.");
                SetState(State.Scat);
                digestingStartTime = 0f;
            }
        }

        private float lastGibSpawnTime = 0f;
        private const float gibSpawnInterval = 0.5f;

        void HandleScat()
        {
            Log("HandleScat called.");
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
                    Log("Spat out generic Rigidbody.");
                    grabbedRigidbody = null;
                    grabbedTargetTransform = null;
                    isSpittingOut = false;
                }
            }

            if (animator != null)
            {
                float scatAmount = animator.GetFloat("ScatAmount");
                Log($"ScatAmount: {scatAmount:F3}");

                if (scatAmount > 0.01f)
                {
                    Log($"Scatting with amount: {scatAmount:F3}");

                    if (Time.time - lastGibSpawnTime >= gibSpawnInterval)
                    {
                        lastGibSpawnTime = Time.time;

                        if (!noGibsOnEat)
                        {
                            GibSystem.SpawnGib(
                                "GorillaGib",
                                mouthTransform.position,
                                mouthTransform.rotation
                            );
                        }
                        Log("Gib spawned.");
                    }
                }

                AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
                if (stateInfo.IsName("scat"))
                {
                    if (stateInfo.normalizedTime >= 1.0f)
                    {
                        Log("Scat animation finished. Returning to Idle state.");
                        SetState(State.Idle);
                        noGibsOnEat = false;
                    }
                }

                if (animator.GetCurrentAnimatorClipInfo(0).Length > 0)
                {
                    AnimatorClipInfo clipInfo = animator.GetCurrentAnimatorClipInfo(0)[0];
                    Log(
                        $"Current animation: {clipInfo.clip.name}, length: {clipInfo.clip.length:F2} seconds."
                    );
                }
            }
            else
            {
                Log("No animator found, returning to Idle state.");
                SetState(State.Idle);
            }
        }
    }
}
