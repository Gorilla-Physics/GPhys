using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GPhys.Types.Abstracts;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class GunShip : GNPC
    {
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
        public float lineDisplayTime = 0.1f;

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

        protected override void Start()
        {
            maxHealth = 200f;
            base.Start();

            InitializeGunShip();
        }

        void InitializeGunShip()
        {
            MusicPlayer.PlayMusic(1, true);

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
            InitializeMuzzleFlash();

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

        void InitializeMuzzleFlash()
        {
            if (muzzleFlashParticleSystem == null && gunMounts != null && gunMounts.Length > 0 && gunMounts[0] != null)
            {
                GameObject muzzleObj = new GameObject("MuzzleFlash");
                muzzleObj.transform.SetParent(gunMounts[0]);
                muzzleObj.transform.localPosition = Vector3.zero;
                muzzleFlashParticleSystem = muzzleObj.AddComponent<ParticleSystem>();

                var main = muzzleFlashParticleSystem.main;
                main.startLifetime = 0.1f;
                main.startSpeed = 5f;
                main.startSize = 0.5f;
                main.startColor = Color.yellow;
                main.maxParticles = 10;

                var emission = muzzleFlashParticleSystem.emission;
                emission.enabled = false;

                var shape = muzzleFlashParticleSystem.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 25f;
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
            MusicPlayer.StopMusic();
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
            UpdateArmTracking();
            UpdatePropeller();
        }

        void FixedUpdate()
        {
            if (isDead || !isInitialized || rb == null) return;

            ApplyMovementForces();
            transform.GetChild(0).localPosition = Vector3.zero;           
            transform.GetChild(0).localRotation = Quaternion.identity;        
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

            MusicPlayer.StopMusic();

            var explosive = gameObject.AddComponent<ExplosiveObject>();
            explosive.manualDetonation = true;
            explosive.destructOnTouch = true;
            explosive.explosionForce = 19000f;
            explosive.explosionRadius = 12f;
            explosive.explosionDelay = 0f;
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

            if (distanceToPatrol < 15f)
            {
                SetRandomPatrolTarget();
            }

            SetTargetMovement(patrolTarget, maxSpeed * 0.6f);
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
                        SetRandomPatrolTarget();
                    }
                }
                else
                {
                    currentState = AIState.Patrol;
                    SetRandomPatrolTarget();
                }
                return;
            }

            float distanceToTarget = Vector3.Distance(cachedPosition, currentTarget.position);

            if (distanceToTarget <= attackRange)
            {
                currentState = AIState.Attack;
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
            targetVelocity = direction * Mathf.Min(speed, maxSpeed);
            Debug.Log($"GunShip targetVelocity: {targetVelocity}");
        }

        void SetTargetRotation(Vector3 lookPosition)
        {
            Vector3 direction = (lookPosition - cachedPosition).normalized;
            if (direction != Vector3.zero)
            {
                targetRotation = Quaternion.LookRotation(direction);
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
            float patrolRadius = 30f;
            Vector2 randomCircle = UnityEngine.Random.insideUnitCircle * patrolRadius;
            patrolTarget = cachedPosition + new Vector3(randomCircle.x, UnityEngine.Random.Range(-5f, 5f), randomCircle.y);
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
