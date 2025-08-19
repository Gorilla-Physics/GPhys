using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GPhys.Types.Abstracts;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class GunShip : GNPC
    {
        public static GunShip onlyOneGunShipInstance;

        public float maxSpeed = 25f;
        public float acceleration = 6f;
        public float turnSpeed = 2f;
        public float stabilizationForce = 15f;
        public float uprightForce = 25f;

        public float detectionRange = 70f;
        public float loseTargetRange = 125f;
        public float attackRange = 90f;

        public float machineGunDamage = 8f;
        public float machineGunFireRate = 0.1f;
        public int burstCount = 5;
        public ParticleSystem muzzleFlashParticleSystem;
        public Transform[] gunMounts;
        public LineRenderer gunLineRenderer;
        public float lineDisplayTime = 0.07f;

        public AudioClip[] engineSounds;
        public AudioClip[] machineGunSounds;
        public AudioClip[] alertSounds;
        public AudioSource audioSource;
        public AudioSource weaponAudioSource;

        public Rigidbody rb;
        public ParticleSystem engineEffect;
        public Light searchLight;

        public Transform leftArmBone;
        public Transform rightArmBone;
        public Transform middleBodyTransform;
        public Transform propellerRotator;
        public float propellerSpeed = 720f;
        public float armTrackingSpeed = 6f;
        public float middleBodyTrackingSpeed = 3f;

        public float maxArmRotationAngle = 60f;
        public float maxBodyRotationAngle = 45f;

        public float targetDetectionInterval = 0.3f;

        private enum AIState { Patrol, Hunt, Attack, Evade, Dead }
        private AIState currentState = AIState.Patrol;

        private Transform currentTarget;
        private Vector3 patrolTarget;
        private Vector3 lastKnownTargetPosition;

        private float lastMachineGunTime;
        private float evasionTimer;
        private float searchTimer;
        private int currentBurstCount;
        private bool isAttacking;
        private bool hasLostTarget;

        private Vector3 targetVelocity;
        private float engineSoundInterval = 2f;

        private Quaternion initialLeftArmRotation;
        private Quaternion initialRightArmRotation;
        private Quaternion initialMiddleBodyRotation;

        private Quaternion targetRotation;
        private float detectionRangeSqr;
        private float loseTargetRangeSqr;

        public List<GameObject> ActiveTargets;

        private float lastTargetDetectionTime;
        private Vector3 cachedPosition;
        private bool isInitialized = false;

        public Vector3 boundaryMin = new Vector3(-9000f, -9000f, -9000f);
        public Vector3 boundaryMax = new Vector3(9000f, 9000f, 9000f);
        public float boundaryForce = 10f;

        private float patrolWaitTime = 2.5f;
        private float patrolWaitTimer = 0f;
        private bool waitingAtPatrol = false;
        private Vector3 patrolDriftOffset;

        public float minFlightHeight = 30f;
        public float maxFlightHeight = 250f;
        public float flightVerticalOscillation = 20f;

        private bool isIn2DMode = false;
        private float lockedYPosition = 0f;

        public bool dontPlayMusic = false;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 750f;
            base.Start();

            InitializeGunShip();
        }

        void InitializeGunShip()
        {
            if (onlyOneGunShipInstance != null)
            {
                Debug.LogWarning("Multiple GunShip instances detected, only one will be used.");
                Destroy(gameObject);
                return;
            }

            if (!dontPlayMusic)
            {
                MusicPlayer.PlayMusic(1, true);
            }

            isMachineryOrPowerful = true;

            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.includeLayers = groundLayer;
            GetComponent<Collider>().includeLayers = groundLayer;

            audioSource = GetComponents<AudioSource>()[0];
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            weaponAudioSource = GetComponents<AudioSource>().Length > 1 ? GetComponents<AudioSource>()[1] : null;
            if (weaponAudioSource == null)
            {
                GameObject weaponAudio = new GameObject("WeaponAudio");
                weaponAudio.transform.SetParent(transform);
                weaponAudioSource = weaponAudio.AddComponent<AudioSource>();
            }

            SetupGunMounts();
            SetupBones();

            SetRandomPatrolTarget();
            targetRotation = transform.rotation;
            cachedPosition = transform.position;

            if (searchLight != null)
                searchLight.enabled = true;

            InitializeLineRenderer();

            if (ActiveTargets == null)
                ActiveTargets = new List<GameObject>();

            StartNamedCoroutine("EngineSound", PlayEngineSounds());
            StartNamedCoroutine("UpdatePersTargets", UpdateActiveTargets());

            isInitialized = true;
        }

        void SetupGunMounts()
        {
            if (gunMounts == null || gunMounts.Length == 0)
            {
                gunMounts = new Transform[1];
            }

            Transform pewpewpart = findBone("pewpewpart");
            if (pewpewpart != null)
            {
                gunMounts[0] = pewpewpart;
            }
            else
            {
                Debug.LogWarning("Could not find 'pewpewpart' bone, creating placeholder gun mount");
                GameObject gunMount = new GameObject("GunMount");
                gunMount.transform.SetParent(transform);
                gunMounts[0] = gunMount.transform;
            }

            if (gunMounts[0] != null)
                muzzleFlashParticleSystem = gunMounts[0].GetChild(0).gameObject.GetComponent<ParticleSystem>();
        }

        void SetupBones()
        {
            leftArmBone = findBone("Gunship.humerus_L");
            rightArmBone = findBone("Gunship.humerus_R");
            middleBodyTransform = findBone("Gunship.Spine");

            if (leftArmBone != null)
                initialLeftArmRotation = leftArmBone.localRotation;

            if (rightArmBone != null)
                initialRightArmRotation = rightArmBone.localRotation;

            if (middleBodyTransform != null)
                initialMiddleBodyRotation = middleBodyTransform.localRotation;
        }

        void InitializeLineRenderer()
        {
            if (gunLineRenderer == null)
            {
                gunLineRenderer = GetComponentInChildren<LineRenderer>();

                if (gunLineRenderer == null)
                {
                    GameObject lineObj = new GameObject("GunLineRenderer");
                    lineObj.transform.SetParent(gunMounts[0]);
                    gunLineRenderer = lineObj.AddComponent<LineRenderer>();
                }
            }

            if (gunLineRenderer != null)
            {
                gunLineRenderer.enabled = false;
                gunLineRenderer.positionCount = 2;
                gunLineRenderer.startWidth = 0.05f;
                gunLineRenderer.endWidth = 0.02f;

                gunLineRenderer.material = new Material(Shader.Find("GUI/Text Shader"));

                Gradient gradient = new Gradient();
                gradient.SetKeys(
                    new GradientColorKey[]
                    {
                       new GradientColorKey(Color.cyan, 0f),
                       new GradientColorKey(Color.blue, 1f)
                    },
                    new GradientAlphaKey[]
                    {
                       new GradientAlphaKey(1f, 0f),
                       new GradientAlphaKey(1f, 1f)
                    }
                );
                gunLineRenderer.colorGradient = gradient;
            }
        }

        Transform findBone(string name)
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

        void OnDestroy()
        {
            if (!dontPlayMusic)
            {
                MusicPlayer.StopMusic();
            }
            base.OnDestroy();
        }

        Transform[] findBones(string[] names)
        {
            List<Transform> foundBones = new List<Transform>();
            foreach (var name in names)
            {
                var bone = findBone(name);
                if (bone != null)
                    foundBones.Add(bone);
            }
            if (foundBones.Count > 0)
                return foundBones.ToArray();
            else
                return null;
        }

        protected override void Think()
        {
            if (isDead || !isInitialized) return;

            cachedPosition = transform.position;
            UpdateTargetDetectionThrottled();

                switch (currentState)
                {
                    case AIState.Patrol:
                        HandlePatrol();
                        break;
                    case AIState.Hunt:
                        HandleHunt();
                        break;
                    case AIState.Attack:
                        HandleAttack();
                        break;
                    case AIState.Evade:
                        HandleEvade();
                        break;
                }
        }

        void Update()
        {
            if (isDead)
            {
                SetTargetMovement(transform.position + Vector3.down * 5f, maxSpeed * 2f);
                rb.AddForce(Vector3.down * boundaryForce, ForceMode.Force);
                return;
            }
            UpdateArmTracking();
            UpdatePropeller();
        }

        void FixedUpdate()
        {
            transform.GetChild(0).localPosition = Vector3.zero;
            transform.GetChild(0).localRotation = Quaternion.identity;
            if (isDead || !isInitialized || rb == null) return;

            if (isIn2DMode)
            {
                Vector3 pos = transform.position;
                pos.y = lockedYPosition;
                transform.position = pos;

                Vector3 vel = rb.velocity;
                vel.y = 0f;
                rb.velocity = vel;
            }

            ApplyMovementForces();     
            ApplyStabilizationForces();         
        }

        void UpdateTargetDetectionThrottled()
        {
            if (Time.time - lastTargetDetectionTime < targetDetectionInterval)
                return;

            lastTargetDetectionTime = Time.time;
            UpdateTargetDetection();
        }

        protected override void OnDie()
        {
            currentState = AIState.Dead;
            StopNamedCoroutine("EngineSound");
            StopNamedCoroutine("MachineGunBurst");

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 0.5f;
            }

            if (engineEffect != null)
                engineEffect.Stop();

            if (searchLight != null)
                searchLight.enabled = false;

            PlaySound(alertSounds);

            if (!dontPlayMusic)
            {
                MusicPlayer.StopMusic();
            }

            Transform fallBone = findBone("Falling");
            if (fallBone != null)
            {
                fallBone.gameObject.GetComponent<ParticleSystem>()?.Play();
            }

            var explosive = gameObject.AddComponent<ExplosiveObject>();
            explosive.manualDetonation = true;
            explosive.destructOnTouch = true;
            explosive.explosionForce = 19000f;
            explosive.explosionRadius = 12f;
            explosive.explosionDelay = 0f;
            explosive.dontDestroy = true;
            explosive.ignoreColliders.Add(this.gameObject.GetComponent<Collider>());
            if (audioSource != null) explosive.source = audioSource;
            if (engineEffect != null) explosive.effect = engineEffect;
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void TakeDamage(float damage)
        {
            if (currentState != AIState.Evade && UnityEngine.Random.value < 0.3f)
            {
                currentState = AIState.Evade;
                evasionTimer = 3f;
            }
            PlaySound(alertSounds);
            base.TakeDamage(damage);
        }

        void UpdateTargetDetection()
        {
            Transform bestTarget = null;
            float closestDistanceSqr = float.MaxValue;

            if (ActiveTargets != null && ActiveTargets.Count > 0)
            {
                for (int i = ActiveTargets.Count - 1; i >= 0; i--)
                {
                    var npc = ActiveTargets[i];
                    if (npc == null || !npc.activeInHierarchy)
                    {
                        ActiveTargets.RemoveAt(i);
                        continue;
                    }

                    if (npc.gameObject == this.gameObject) continue;

                    var npcTransform = npc.transform;
                    if (npcTransform == null) continue;

                    float distanceSqr = (cachedPosition - npcTransform.position).sqrMagnitude;
                    if (distanceSqr < detectionRangeSqr && distanceSqr < closestDistanceSqr)
                    {
                        var collider = npc.GetComponent<Collider>();
                        if (collider != null)
                        {
                            int targetScore = GetTargetScore(collider);
                            if (targetScore > 0 && CanSeeTarget(npcTransform))
                            {
                                closestDistanceSqr = distanceSqr;
                                bestTarget = npcTransform;
                            }
                        }
                    }
                }
            }

            if (bestTarget == null)
            {
                var player = GorillaTagger.Instance;
                if (player != null)
                {
                    float distSqr = (cachedPosition - player.transform.position).sqrMagnitude;
                    if (distSqr <= detectionRangeSqr)
                    {
                        bestTarget = player.transform;
                        closestDistanceSqr = distSqr;
                    }
                }
            }

            if (bestTarget != null)
            {
                currentTarget = bestTarget;
                lastKnownTargetPosition = bestTarget.position;
                hasLostTarget = false;

                if (currentState == AIState.Patrol)
                {
                    currentState = AIState.Hunt;
                    isIn2DMode = false;
                    PlaySound(alertSounds);
                }
            }
            else if (currentTarget != null)
            {
                float distanceSqr = (cachedPosition - currentTarget.position).sqrMagnitude;
                if (distanceSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                    hasLostTarget = true;
                    searchTimer = 5f;
                }
            }
        }

        int GetTargetScore(Collider target)
        {
            if (target == GorillaTagger.Instance.headCollider || target == GorillaTagger.Instance.bodyCollider)
                return 1000;

            if (target.gameObject.TryGetComponent<HeadcrabAI>(out _))
                return 300;
            if (target.gameObject.TryGetComponent<Houndeye>(out _))
                return 400;
            if (target.gameObject.TryGetComponent<BullSquid>(out _))
                return 500;
            if (target.gameObject.TryGetComponent<Barnacle>(out _))
                return 200;

            if (target.gameObject.TryGetComponent<GNPC>(out _))
                return 250;

            var rb = target.attachedRigidbody;
            if (rb != null && !rb.isKinematic && rb.gameObject.activeInHierarchy)
                return 100;

            return 0;
        }

        bool CanSeeTarget(Transform target)
        {
            return true;
        }

        void HandlePatrol()
        {
            float distanceToPatrol = Vector3.Distance(cachedPosition, patrolTarget);

            if (waitingAtPatrol)
            {
                patrolWaitTimer -= Time.deltaTime;

                patrolDriftOffset = new Vector3(
                    Mathf.Sin(Time.time * 0.4f) * 2f,
                    0f,    
                    Mathf.Cos(Time.time * 0.3f) * 2f
                );

                if (patrolWaitTimer <= 0f)
                {
                    waitingAtPatrol = false;
                    SetRandomPatrolTarget();
                }
                return;
            }

            if (distanceToPatrol < 12f)
            {
                waitingAtPatrol = true;
                patrolWaitTimer = patrolWaitTime;
                patrolDriftOffset = Vector3.zero;
                return;
            }

            Vector3 targetWithDrift = patrolTarget + new Vector3(
                Mathf.Sin(Time.time * 0.3f) * 5f,
                0f,    
                Mathf.Cos(Time.time * 0.3f) * 5f
            );

            Vector3 flatTarget = new Vector3(targetWithDrift.x, cachedPosition.y, targetWithDrift.z);
            SetTargetMovement(flatTarget, maxSpeed * 0.6f);

            SetTargetRotation(flatTarget + Vector3.up * 10f);
        }

        void HandleHunt()
        {
            if (currentTarget == null)
            {
                if (hasLostTarget)
                {
                    searchTimer -= Time.deltaTime;
                    SetTargetMovement(lastKnownTargetPosition, maxSpeed * 0.8f);

                    if (searchTimer <= 0f)
                    {
                        currentState = AIState.Patrol;
                        hasLostTarget = false;
                        isIn2DMode = true;
                        lockedYPosition = transform.position.y;
                        SetRandomPatrolTarget();
                    }
                }
                else
                {
                    currentState = AIState.Patrol;
                    isIn2DMode = true;
                    lockedYPosition = transform.position.y;
                    SetRandomPatrolTarget();
                }
                return;
            }

            isIn2DMode = true;
            lockedYPosition = transform.position.y;

            float distanceToTarget = Vector3.Distance(cachedPosition, currentTarget.position);

            if (distanceToTarget <= attackRange)
            {
                currentState = AIState.Attack;
                isIn2DMode = false;
            }
            else
            {
                SetTargetMovement(currentTarget.position, maxSpeed);
            }
        }

        void HandleAttack()
        {
            if (currentTarget == null)
            {
                currentState = AIState.Hunt;
                return;
            }

            float distanceToTarget = Vector3.Distance(cachedPosition, currentTarget.position);

            if (distanceToTarget > attackRange + 15f)
            {
                currentState = AIState.Hunt;
                return;
            }

            Vector3 toTarget = currentTarget.position - cachedPosition;
            Vector3 strafeDirection = Vector3.Cross(toTarget.normalized, Vector3.up).normalized;

            float circleRadius = attackRange * 0.8f;
            float heightOffset = Mathf.Sin(Time.time * 0.3f) * 10f;
            float strafeOffset = Mathf.Sin(Time.time * 0.7f) * 15f;

            Vector3 idealPosition = currentTarget.position +
                                   (cachedPosition - currentTarget.position).normalized * circleRadius +
                                   strafeDirection * strafeOffset +
                                   Vector3.up * heightOffset;

            SetTargetMovement(idealPosition, maxSpeed * 0.7f);
            SetTargetRotation(currentTarget.position);

            if (Time.time - lastMachineGunTime >= machineGunFireRate && !isAttacking)
            {
                if (currentBurstCount <= 0)
                {
                    StartNamedCoroutine("MachineGunBurst", FireMachineGunBurst());
                }
            }
        }

        void HandleEvade()
        {
            evasionTimer -= Time.deltaTime;

            Vector3 evasionDirection = Vector3.zero;
            if (currentTarget != null)
            {
                Vector3 toTarget = (cachedPosition - currentTarget.position).normalized;
                Vector3 lateralDirection = Vector3.Cross(toTarget, Vector3.up);

                evasionDirection = toTarget * 0.6f +     
                                  lateralDirection * UnityEngine.Random.Range(-1f, 1f) * 0.8f +    
                                  Vector3.up * UnityEngine.Random.Range(-0.3f, 0.7f);   
            }
            else
            {
                evasionDirection = UnityEngine.Random.insideUnitSphere;
                evasionDirection.y = Mathf.Abs(evasionDirection.y) * 0.5f;
            }

            Vector3 evasionTarget = cachedPosition + evasionDirection * 25f;
            SetTargetMovement(evasionTarget, maxSpeed * 1.2f);    

            if (evasionTimer <= 0f)
            {
                currentState = currentTarget != null ? AIState.Attack : AIState.Patrol;
            }
        }

        void SetTargetMovement(Vector3 targetPosition, float speed)
        {
            Vector3 direction = (targetPosition - cachedPosition).normalized;

            if (isIn2DMode)
            {
                targetPosition.y = lockedYPosition;
                direction = (targetPosition - cachedPosition);
                direction.y = 0f;
                direction.Normalize();
            }

            targetVelocity = direction * Mathf.Min(speed, maxSpeed);
        }

        void SetTargetRotation(Vector3 lookPosition)
        {
            Vector3 direction = (lookPosition - cachedPosition).normalized;
            if (direction != Vector3.zero)
            {
                targetRotation = Quaternion.LookRotation(direction);
            }
        }

        void OnCollisionEnter()
        {
            if (IsDead)
            {
                this.gameObject.GetComponent<ExplosiveObject>()?.Explode();
                Transform exp = findBone("HittingGround");
                exp.SetParent(null, true);
                exp.gameObject.GetComponent<ParticleSystem>()?.Play();

                var audioSources = this.gameObject.GetComponents<AudioSource>();
                var aSChildren = this.gameObject.GetComponentsInChildren<AudioSource>();
                var animators = this.gameObject.GetComponentsInChildren<Animator>();

                StartNamedCoroutine("SlowAndDestroyAudioAnim", SlowAndDestroyAudioAnim(audioSources, aSChildren, animators));
            }
        }

        IEnumerator SlowAndDestroyAudioAnim(AudioSource[] audioSources, AudioSource[] aSChildren, Animator[] animators)
        {
            float duration = 10f;
            float elapsed = 0f;

            float[] origPitches = new float[audioSources.Length];
            for (int i = 0; i < audioSources.Length; i++)
                origPitches[i] = audioSources[i] != null ? audioSources[i].pitch : 1f;

            float[] origChildPitches = new float[aSChildren.Length];
            for (int i = 0; i < aSChildren.Length; i++)
                origChildPitches[i] = aSChildren[i] != null ? aSChildren[i].pitch : 1f;

            float[] origAnimSpeeds = new float[animators.Length];
            for (int i = 0; i < animators.Length; i++)
                origAnimSpeeds[i] = animators[i] != null ? animators[i].speed : 1f;

            while (elapsed < duration)
            {
                float t = 1f - (elapsed / duration);
                for (int i = 0; i < audioSources.Length; i++)
                {
                    if (audioSources[i] != null)
                        audioSources[i].pitch = Mathf.Lerp(0f, origPitches[i], t);
                }
                for (int i = 0; i < aSChildren.Length; i++)
                {
                    if (aSChildren[i] != null)
                        aSChildren[i].pitch = Mathf.Lerp(0f, origChildPitches[i], t);
                }
                for (int i = 0; i < animators.Length; i++)
                {
                    if (animators[i] != null)
                        animators[i].speed = Mathf.Lerp(0f, origAnimSpeeds[i], t);
                }
                elapsed += Time.deltaTime;
                yield return null;
            }

            for (int i = 0; i < audioSources.Length; i++)
            {
                if (audioSources[i] != null)
                    audioSources[i].pitch = 0f;
            }
            for (int i = 0; i < aSChildren.Length; i++)
            {
                if (aSChildren[i] != null)
                    aSChildren[i].pitch = 0f;
            }
            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i] != null)
                    animators[i].speed = 0f;
            }

            for (int i = 0; i < audioSources.Length; i++)
            {
                if (audioSources[i] != null)
                {
                    Destroy(audioSources[i]);
                }
            }

            for (int i = 0; i < aSChildren.Length; i++)
            {
                if (aSChildren[i] != null)
                {
                    Destroy(aSChildren[i]);
                }
            }

            for (int i = 0; i < animators.Length; i++)
            {
                if (animators[i] != null)
                {
                    Destroy(animators[i]);
                }
            }
        }

        void ApplyMovementForces()
        {
            if (rb == null || targetVelocity.magnitude < 0.001f)
                return;

            Vector3 currentVelocity = rb.velocity;
            Vector3 velocityDifference = targetVelocity - currentVelocity;

            Vector3 thrustForce = velocityDifference * acceleration;

            float maxThrustForce = acceleration * rb.mass;
            if (thrustForce.magnitude > maxThrustForce)
            {
                thrustForce = thrustForce.normalized * maxThrustForce;
            }

            if (isIn2DMode)
            {
                targetVelocity.y = 0f;
            }

            rb.AddForce(thrustForce, ForceMode.Force);

            Vector3 horizontalVelocity = new Vector3(currentVelocity.x, 0, currentVelocity.z);
            if (horizontalVelocity.magnitude > 1f)
            {
                Vector3 bankDirection = Vector3.Cross(horizontalVelocity.normalized, Vector3.up);
                float bankAmount = Vector3.Dot(velocityDifference, bankDirection) * 0.5f;

                Vector3 bankTorque = transform.forward * bankAmount * turnSpeed;
                rb.AddTorque(bankTorque, ForceMode.Force);
            }

            if (targetRotation != Quaternion.identity)
            {
                Vector3 targetForward = targetRotation * Vector3.forward;
                Vector3 currentForward = transform.forward;

                Vector3 rotationAxis = Vector3.Cross(currentForward, targetForward);
                float rotationAngle = Vector3.Angle(currentForward, targetForward);

                if (rotationAngle > 0.1f)
                {
                    Vector3 torque = rotationAxis.normalized * rotationAngle * turnSpeed * rb.mass;
                    rb.AddTorque(torque, ForceMode.Force);
                }
            }

            Debug.Log($"GunShip Thrust: {thrustForce.magnitude:F2}, Velocity: {currentVelocity.magnitude:F2}");
        }

        void ApplyStabilizationForces()
        {
            Vector3 angularVel = rb.angularVelocity;

            Vector3 currentUp = transform.up;
            Vector3 targetUp = Vector3.up;
            Vector3 uprightTorque = Vector3.Cross(currentUp, targetUp) * uprightForce;
            rb.AddTorque(uprightTorque, ForceMode.Force);

            if (angularVel.magnitude > 0.1f)
            {
                Vector3 dampingTorque = -angularVel * stabilizationForce;
                rb.AddTorque(dampingTorque, ForceMode.Force);
            }

            Vector3 linearVel = rb.velocity;
            if (linearVel.magnitude > 0.1f)
            {
                Vector3 dragForce = -linearVel * rb.drag * linearVel.magnitude;
                rb.AddForce(dragForce, ForceMode.Force);
            }

            if (currentState == AIState.Attack || currentState == AIState.Patrol)
            {
                Vector3 stabilityForce = -rb.velocity * 0.5f;

                if (isIn2DMode)
                    stabilityForce.y = 0f;
                else
                    stabilityForce.y *= 0.1f;

                rb.AddForce(stabilityForce, ForceMode.Force);
            }
        }

        void UpdateArmTracking()
        {
            Vector3 directionToUse;
            if (currentTarget == null)
            {
                if (rb != null && rb.velocity.sqrMagnitude > 0.01f)
                    directionToUse = rb.velocity.normalized;
                else
                    directionToUse = transform.forward;
            }
            else
            {
                directionToUse = (currentTarget.position - cachedPosition).normalized;
            }

            if (middleBodyTransform != null)
            {
                Vector3 localTargetDir = transform.InverseTransformDirection(directionToUse);

                float yawAngle = Mathf.Clamp(Mathf.Atan2(localTargetDir.x, localTargetDir.z) * Mathf.Rad2Deg,
                                           -maxBodyRotationAngle, maxBodyRotationAngle);
                float pitchAngle = Mathf.Clamp(Mathf.Asin(-localTargetDir.y) * Mathf.Rad2Deg,
                                             -maxBodyRotationAngle * 0.5f, maxBodyRotationAngle * 0.5f);

                Quaternion targetRotation = initialMiddleBodyRotation *
                    Quaternion.Euler(pitchAngle, yawAngle, 0);

                middleBodyTransform.localRotation = Quaternion.Slerp(
                    middleBodyTransform.localRotation,
                    targetRotation,
                    middleBodyTrackingSpeed * Time.deltaTime);
            }

            if (leftArmBone != null && rightArmBone != null)
            {
                foreach (var mount in gunMounts)
                {
                    if (mount == null) continue;

                    Vector3 mountToTarget;
                    if (currentTarget == null)
                    {
                        mountToTarget = directionToUse;
                    }
                    else
                    {
                        mountToTarget = currentTarget.position - mount.position;
                    }
                    Vector3 localMountDir = mount.InverseTransformDirection(mountToTarget).normalized;

                    float yawAngle = Mathf.Clamp(Mathf.Atan2(localMountDir.x, localMountDir.z) * Mathf.Rad2Deg,
                                               -maxArmRotationAngle, maxArmRotationAngle);
                    float pitchAngle = Mathf.Clamp(Mathf.Asin(-localMountDir.y) * Mathf.Rad2Deg,
                                                 -maxArmRotationAngle, maxArmRotationAngle);

                    Quaternion leftTargetRot = initialLeftArmRotation *
                        Quaternion.Euler(pitchAngle * 0.8f, yawAngle, 0);
                    leftArmBone.localRotation = Quaternion.Slerp(
                        leftArmBone.localRotation,
                        leftTargetRot,
                        armTrackingSpeed * Time.deltaTime);

                    Quaternion rightTargetRot = initialRightArmRotation *
                        Quaternion.Euler(pitchAngle * 0.8f, -yawAngle, 0);
                    rightArmBone.localRotation = Quaternion.Slerp(
                        rightArmBone.localRotation,
                        rightTargetRot,
                        armTrackingSpeed * Time.deltaTime);

                    break;
                }
            }
        }

        void UpdatePropeller()
        {
            if (propellerRotator != null)
            {
                float spinSpeedScaled = propellerSpeed * (1f + rb.velocity.magnitude / maxSpeed);
                propellerRotator.Rotate(Vector3.forward, spinSpeedScaled * Time.deltaTime);
            }
        }

        void ResetBoneRotations()
        {
            if (middleBodyTransform != null)
            {
                middleBodyTransform.localRotation = Quaternion.Slerp(
                    middleBodyTransform.localRotation,
                    initialMiddleBodyRotation,
                    middleBodyTrackingSpeed * 0.5f * Time.deltaTime);
            }

            if (leftArmBone != null)
            {
                leftArmBone.localRotation = Quaternion.Slerp(
                    leftArmBone.localRotation,
                    initialLeftArmRotation,
                    armTrackingSpeed * 0.5f * Time.deltaTime);
            }

            if (rightArmBone != null)
            {
                rightArmBone.localRotation = Quaternion.Slerp(
                    rightArmBone.localRotation,
                    initialRightArmRotation,
                    armTrackingSpeed * 0.5f * Time.deltaTime);
            }
        }

        void SetRandomPatrolTarget()
        {
            float patrolRadius = 180f;
            Vector2 randCircle = UnityEngine.Random.insideUnitCircle * patrolRadius;

            float newX = Mathf.Clamp(transform.position.x + randCircle.x, boundaryMin.x + 50f, boundaryMax.x - 50f);
            float newZ = Mathf.Clamp(transform.position.z + randCircle.y, boundaryMin.z + 50f, boundaryMax.z - 50f);

            patrolTarget = new Vector3(newX, transform.position.y, newZ);
        }

        IEnumerator FireMachineGunBurst()
        {
            isAttacking = true;
            currentBurstCount = burstCount;

            while (currentBurstCount > 0 && currentTarget != null && currentState == AIState.Attack)
            {
                FireMachineGun();
                currentBurstCount--;
                yield return new WaitForSeconds(machineGunFireRate);
            }

            isAttacking = false;
            currentBurstCount = 0;
        }

        void FireMachineGun()
        {
            if (gunMounts == null || gunMounts.Length == 0 || currentTarget == null) return;

            lastMachineGunTime = Time.time;

            Transform gunMount = gunMounts[0];
            if (gunMount == null) return;

            Vector3 direction = (currentTarget.position - gunMount.position).normalized;
            Vector3 endPosition = gunMount.position + direction * attackRange;

            if (muzzleFlashParticleSystem != null)
            {
                muzzleFlashParticleSystem.transform.rotation = Quaternion.LookRotation(direction);
                muzzleFlashParticleSystem.Play();
            }

            RaycastHit hit;
            if (Physics.Raycast(gunMount.position, direction, out hit, attackRange))
            {
                endPosition = hit.point;

                if (hit.transform == currentTarget)
                {
                    DealDamageToTarget(machineGunDamage);
                }
            }

            if (gunLineRenderer != null)
            {
                StartNamedCoroutine("LineRenderer", ShowLineRenderer(gunLineRenderer, gunMount.position, endPosition));
            }

            PlayWeaponSound(machineGunSounds);
        }

        IEnumerator ShowLineRenderer(LineRenderer lineRenderer, Vector3 startPos, Vector3 endPos)
        {
            if (lineRenderer == null) yield break;

            lineRenderer.enabled = true;
            lineRenderer.SetPosition(0, startPos);
            lineRenderer.SetPosition(1, endPos);

            yield return new WaitForSeconds(lineDisplayTime);

            lineRenderer.enabled = false;
        }

        void DealDamageToTarget(float damage)
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.bodyCollider.transform.root)
            {
                GTHealth.Instance.Damage(damage);
            }
            else if (currentTarget.TryGetComponent(out HeadcrabAI headcrab))
            {
                headcrab.TakeDamage(damage);
            }
            else if (currentTarget.TryGetComponent(out Houndeye houndeye))
            {
                houndeye.TakeDamage(damage);
            }
            else if (currentTarget.TryGetComponent(out BullSquid bullSquid))
            {
                bullSquid.TakeDamage(damage);
            }
        }

        IEnumerator PlayEngineSounds()
        {
            while (!isDead)
            {
                if (rb.velocity.magnitude > 1f)
                {
                    PlaySound(engineSounds);
                }
                yield return new WaitForSeconds(engineSoundInterval);
            }
        }

        IEnumerator UpdateActiveTargets()
        {
            while (!isDead)
            {
                ActiveTargets.Clear();
                var allNPCs = GameObject.FindObjectsOfType<GNPC>();
                int count = allNPCs.Length;
                for (int i = 0; i < count; i++)
                {
                    var npc = allNPCs[i];
                    if (npc != null && npc.gameObject.activeInHierarchy && npc != this)
                    {
                        ActiveTargets.Add(npc.gameObject);
                    }
                }
                yield return new WaitForSeconds(10f);
            }
        }

        void PlaySound(AudioClip[] clips)
        {
            if (clips != null && clips.Length > 0 && audioSource != null)
            {
                AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
                if (clip != null)
                    audioSource.PlayOneShot(clip);
            }
        }

        void PlayWeaponSound(AudioClip[] clips)
        {
            if (clips != null && clips.Length > 0 && weaponAudioSource != null)
            {
                AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
                if (clip != null)
                    weaponAudioSource.PlayOneShot(clip);
            }
        }
    }
}
