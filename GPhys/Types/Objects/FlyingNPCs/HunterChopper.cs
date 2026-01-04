using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class HunterChopper : GNPC
    {
        public override string NpcClass => "Hostile";

        private enum ChopperState
        { Patrol, Hunt, Attack, Evade, Dead }

        private ChopperState currentState = ChopperState.Patrol;

        public float maxSpeed = 32f;
        public float acceleration = 8f;
        public float turnSpeed = 2.5f;
        public float stabilizationForce = 18f;
        public float uprightForce = 30f;

        public float detectionRange = 90f;
        public float loseTargetRange = 160f;
        public float attackRange = 110f;

        public float gunDamage = 12f;
        public float gunFireRate = 0.13f;
        public int burstCount = 7;
        public ParticleSystem muzzleFlashParticleSystem;
        public Transform[] gunMounts;
        public LineRenderer gunLineRenderer;
        public float lineDisplayTime = 0.09f;

        public AudioClip[] engineSounds;
        public AudioClip[] gunSounds;
        public AudioClip[] alertSounds;
        public AudioSource audioSource;
        public AudioSource weaponAudioSource;

        public Rigidbody rb;
        public ParticleSystem engineEffect;
        public Light searchLight;

        public Transform rotorTransform;
        public float rotorSpeed = 900f;

        public float targetDetectionInterval = 0.35f;

        private ChopperState previousState;
        private Transform currentTarget;
        private Vector3 patrolTarget;
        private Vector3 lastKnownTargetPosition;

        private float lastGunTime;
        private float evasionTimer;
        private float searchTimer;
        private int currentBurstCount;
        private bool isAttacking;
        private bool hasLostTarget;

        private Vector3 targetVelocity;
        private float engineSoundInterval = 2.2f;

        private Quaternion targetRotation;
        private float detectionRangeSqr;
        private float loseTargetRangeSqr;

        private float lastTargetDetectionTime;
        private Vector3 cachedPosition;
        private bool isInitialized = false;

        public Vector3 boundaryMin = new Vector3(-9000f, -9000f, -9000f);
        public Vector3 boundaryMax = new Vector3(9000f, 9000f, 9000f);
        public float boundaryForce = 12f;

        private float patrolWaitTime = 2.8f;
        private float patrolWaitTimer = 0f;
        private bool waitingAtPatrol = false;
        private Vector3 patrolDriftOffset;

        public float minFlightHeight = 40f;
        public float maxFlightHeight = 300f;

        private bool isIn2DMode = false;
        private float lockedYPosition = 0f;

        public List<GameObject> ActiveTargets;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 900f;
            base.Start();
            InitializeChopper();
        }

        private void InitializeChopper()
        {
            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.includeLayers = groundLayer;
            GetComponent<Collider>().includeLayers = groundLayer;

            audioSource = GetComponent<AudioSource>();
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

        private void SetupGunMounts()
        {
            if (gunMounts == null || gunMounts.Length == 0)
            {
                gunMounts = new Transform[1];
            }

            Transform gunMount = findBone("CGM");
            if (gunMount != null)
            {
                gunMounts[0] = gunMount;
            }
            else
            {
                GameObject mountObj = new GameObject("ChopperGunMount");
                mountObj.transform.SetParent(transform);
                gunMounts[0] = mountObj.transform;
            }

            if (gunMounts[0] != null)
                muzzleFlashParticleSystem = gunMounts[0].GetComponentInChildren<ParticleSystem>();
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

        private void InitializeLineRenderer()
        {
            if (gunLineRenderer == null)
            {
                gunLineRenderer = GetComponentInChildren<LineRenderer>();
                if (gunLineRenderer == null)
                {
                    GameObject lineObj = new GameObject("ChopperGunLineRenderer");
                    lineObj.transform.SetParent(gunMounts[0]);
                    gunLineRenderer = lineObj.AddComponent<LineRenderer>();
                }
            }

            if (gunLineRenderer != null)
            {
                gunLineRenderer.enabled = false;
                gunLineRenderer.positionCount = 2;
                gunLineRenderer.startWidth = 0.07f;
                gunLineRenderer.endWidth = 0.03f;
                gunLineRenderer.material = new Material(Shader.Find("GUI/Text Shader"));

                Gradient gradient = new Gradient();
                gradient.SetKeys(
                    new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.grey, 2f) },
                    new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 2f) }
                );
                gunLineRenderer.colorGradient = gradient;
            }
        }

        private void OnDestroy()
        {
            base.OnDestroy();
        }

        protected override void Think()
        {
            if (isDead || !isInitialized) return;

            cachedPosition = transform.position;
            UpdateTargetDetectionThrottled();

            switch (currentState)
            {
                case ChopperState.Patrol:
                    HandlePatrol();
                    break;

                case ChopperState.Hunt:
                    HandleHunt();
                    break;

                case ChopperState.Attack:
                    HandleAttack();
                    break;

                case ChopperState.Evade:
                    HandleEvade();
                    break;
            }
        }

        private void Update()
        {
            if (isDead)
            {
                SetTargetMovement(transform.position + Vector3.down * 7f, maxSpeed * 2f);
                rb.AddForce(Vector3.down * boundaryForce, ForceMode.Force);
                return;
            }
            UpdateRotor();
        }

        public override void HandleForceChangeState(string newState)
        {
        }

        private void FixedUpdate()
        {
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

        private void UpdateTargetDetectionThrottled()
        {
            if (Time.time - lastTargetDetectionTime < targetDetectionInterval)
                return;

            lastTargetDetectionTime = Time.time;
            UpdateTargetDetection();
        }

        protected override void OnDie()
        {
            currentState = ChopperState.Dead;
            StopNamedCoroutine("EngineSound");
            StopNamedCoroutine("GunBurst");

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 0.7f;
            }

            if (engineEffect != null)
                engineEffect.Stop();

            if (searchLight != null)
                searchLight.enabled = false;

            PlaySound(alertSounds);

            Destroy(gameObject, 6f);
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
            if (currentState != ChopperState.Evade && UnityEngine.Random.value < 0.25f)
            {
                currentState = ChopperState.Evade;
                evasionTimer = 2.5f;
            }
            PlaySound(alertSounds);
            base.TakeDamage(damage);
        }

        private void UpdateTargetDetection()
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
                        closestDistanceSqr = distanceSqr;
                        bestTarget = npcTransform;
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

                if (currentState == ChopperState.Patrol)
                {
                    currentState = ChopperState.Hunt;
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

        private void HandlePatrol()
        {
            float distanceToPatrol = Vector3.Distance(cachedPosition, patrolTarget);

            if (waitingAtPatrol)
            {
                patrolWaitTimer -= Time.deltaTime;

                patrolDriftOffset = new Vector3(
                    Mathf.Sin(Time.time * 0.4f) * 2.5f,
                    0f,
                    Mathf.Cos(Time.time * 0.3f) * 2.5f
                );

                if (patrolWaitTimer <= 0f)
                {
                    waitingAtPatrol = false;
                    SetRandomPatrolTarget();
                }
                return;
            }

            if (distanceToPatrol < 14f)
            {
                waitingAtPatrol = true;
                patrolWaitTimer = patrolWaitTime;
                patrolDriftOffset = Vector3.zero;
                return;
            }

            Vector3 targetWithDrift = patrolTarget + new Vector3(
                Mathf.Sin(Time.time * 0.3f) * 6f,
                0f,
                Mathf.Cos(Time.time * 0.3f) * 6f
            );

            Vector3 flatTarget = new Vector3(targetWithDrift.x, cachedPosition.y, targetWithDrift.z);
            SetTargetMovement(flatTarget, maxSpeed * 0.7f);

            SetTargetRotation(flatTarget + Vector3.up * 12f);
        }

        private void HandleHunt()
        {
            if (currentTarget == null)
            {
                if (hasLostTarget)
                {
                    searchTimer -= Time.deltaTime;
                    SetTargetMovement(lastKnownTargetPosition, maxSpeed * 0.9f);

                    if (searchTimer <= 0f)
                    {
                        currentState = ChopperState.Patrol;
                        hasLostTarget = false;
                        isIn2DMode = true;
                        lockedYPosition = transform.position.y;
                        SetRandomPatrolTarget();
                    }
                }
                else
                {
                    currentState = ChopperState.Patrol;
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
                currentState = ChopperState.Attack;
                isIn2DMode = false;
            }
            else
            {
                SetTargetMovement(currentTarget.position, maxSpeed);
            }
        }

        private void HandleAttack()
        {
            if (currentTarget == null)
            {
                currentState = ChopperState.Hunt;
                return;
            }

            float distanceToTarget = Vector3.Distance(cachedPosition, currentTarget.position);

            if (distanceToTarget > attackRange + 18f)
            {
                currentState = ChopperState.Hunt;
                return;
            }

            Vector3 toTarget = currentTarget.position - cachedPosition;
            Vector3 strafeDirection = Vector3.Cross(toTarget.normalized, Vector3.up).normalized;

            float circleRadius = attackRange * 0.8f;
            float heightOffset = Mathf.Sin(Time.time * 0.3f) * 12f;
            float strafeOffset = Mathf.Sin(Time.time * 0.7f) * 18f;

            Vector3 idealPosition = currentTarget.position +
                                   (cachedPosition - currentTarget.position).normalized * circleRadius +
                                   strafeDirection * strafeOffset +
                                   Vector3.up * heightOffset;

            SetTargetMovement(idealPosition, maxSpeed * 0.8f);
            SetTargetRotation(currentTarget.position);

            if (Time.time - lastGunTime >= gunFireRate && !isAttacking)
            {
                if (currentBurstCount <= 0)
                {
                    StartNamedCoroutine("GunBurst", FireGunBurst());
                }
            }
        }

        private void HandleEvade()
        {
            evasionTimer -= Time.deltaTime;

            Vector3 evasionDirection = Vector3.zero;
            if (currentTarget != null)
            {
                Vector3 toTarget = (cachedPosition - currentTarget.position).normalized;
                Vector3 lateralDirection = Vector3.Cross(toTarget, Vector3.up);

                evasionDirection = toTarget * 0.7f +
                                  lateralDirection * UnityEngine.Random.Range(-1f, 1f) * 0.9f +
                                  Vector3.up * UnityEngine.Random.Range(-0.3f, 0.8f);
            }
            else
            {
                evasionDirection = UnityEngine.Random.insideUnitSphere;
                evasionDirection.y = Mathf.Abs(evasionDirection.y) * 0.6f;
            }

            Vector3 evasionTarget = cachedPosition + evasionDirection * 30f;
            SetTargetMovement(evasionTarget, maxSpeed * 1.3f);

            if (evasionTimer <= 0f)
            {
                currentState = currentTarget != null ? ChopperState.Attack : ChopperState.Patrol;
            }
        }

        private void SetTargetMovement(Vector3 targetPosition, float speed)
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

        private void SetTargetRotation(Vector3 lookPosition)
        {
            Vector3 direction = (lookPosition - cachedPosition).normalized;
            if (direction != Vector3.zero)
            {
                targetRotation = Quaternion.LookRotation(direction);
            }
        }

        private void ApplyMovementForces()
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
        }

        private void ApplyStabilizationForces()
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

            if (currentState == ChopperState.Attack || currentState == ChopperState.Patrol)
            {
                Vector3 stabilityForce = -rb.velocity * 0.5f;

                if (isIn2DMode)
                    stabilityForce.y = 0f;
                else
                    stabilityForce.y *= 0.1f;

                rb.AddForce(stabilityForce, ForceMode.Force);
            }
        }

        private void UpdateRotor()
        {
            if (rotorTransform != null)
            {
                float spinSpeedScaled = rotorSpeed * (1f + rb.velocity.magnitude / maxSpeed);
                rotorTransform.Rotate(Vector3.up, spinSpeedScaled * Time.deltaTime);
            }
        }

        private void SetRandomPatrolTarget()
        {
            float patrolRadius = 220f;
            Vector2 randCircle = UnityEngine.Random.insideUnitCircle * patrolRadius;

            float newX = Mathf.Clamp(transform.position.x + randCircle.x, boundaryMin.x + 60f, boundaryMax.x - 60f);
            float newZ = Mathf.Clamp(transform.position.z + randCircle.y, boundaryMin.z + 60f, boundaryMax.z - 60f);

            patrolTarget = new Vector3(newX, transform.position.y, newZ);
        }

        private IEnumerator FireGunBurst()
        {
            isAttacking = true;
            currentBurstCount = burstCount;

            while (currentBurstCount > 0 && currentTarget != null && currentState == ChopperState.Attack)
            {
                FireGun();
                currentBurstCount--;
                yield return new WaitForSeconds(gunFireRate);
            }

            isAttacking = false;
            currentBurstCount = 0;
        }

        private void FireGun()
        {
            if (gunMounts == null || gunMounts.Length == 0 || currentTarget == null) return;

            lastGunTime = Time.time;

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
                    DealDamageToTarget(gunDamage);
                }
            }

            if (gunLineRenderer != null)
            {
                StartNamedCoroutine("LineRenderer", ShowLineRenderer(gunLineRenderer, gunMount.position, endPosition));
            }

            PlayWeaponSound(gunSounds);
        }

        private IEnumerator ShowLineRenderer(LineRenderer lineRenderer, Vector3 startPos, Vector3 endPos)
        {
            if (lineRenderer == null) yield break;

            lineRenderer.enabled = true;
            lineRenderer.SetPosition(0, startPos);
            lineRenderer.SetPosition(1, endPos);

            yield return new WaitForSeconds(lineDisplayTime);

            lineRenderer.enabled = false;
        }

        private void DealDamageToTarget(float damage)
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

        private IEnumerator PlayEngineSounds()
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

        private IEnumerator UpdateActiveTargets()
        {
            while (!isDead)
            {
                ActiveTargets.Clear();
                var allNPCs = Plugin.EmulateFindGNPC();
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

        private void PlaySound(AudioClip[] clips)
        {
            if (clips != null && clips.Length > 0 && audioSource != null)
            {
                AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
                if (clip != null)
                    audioSource.PlayOneShot(clip);
            }
        }

        private void PlayWeaponSound(AudioClip[] clips)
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