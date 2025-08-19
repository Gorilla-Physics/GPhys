using GPhys.Types;
using GPhys.Types.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Strider : GNPC
    {
        public float walkSpeed = 3f;
        public float runSpeed = 8f;
        public float turnSpeed = 4f;
        public float scaleMultiplier = 64.4f;
        public Vector3 headToBodyOffset = new Vector3(0f, 8f, 12f);
        public bool autoDetectScale = true;
        public Transform bodyTransform;
        public bool autoCreateBodyTransform = true;
        public float detectRange = 50f;
        public float loseTargetRange = 80f;
        public float attackRange = 40f;
        public float cannonDamage = 15f;
        public float cannonFireRate = 0.2f;
        public float cannonRange = 60f;
        public Animator animator;
        public AudioSource audioSource;
        public AudioSource weaponAudioSource;
        public AudioClip[] walkSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] cannonSounds;
        public AudioClip[] damageSounds;
        public AudioClip[] deathSounds;
        public ParticleSystem cannonMuzzleFlash;
        public LineRenderer cannonBeam;
        public Transform cannonMount;
        public Light cannonChargeLight;
        public Rigidbody rb;
        public CapsuleCollider bodyCollider;
        public bool enableLogging = true;
        private int groundLayerMask;
        private RaycastHit[] raycastHitCache = new RaycastHit[1];
        private Transform cachedTransform;
        private Transform cachedBodyTransform;
        private Transform playerTransform;
        private GNPC[] cachedNPCs;
        private float npcCacheTime = 0f;
        private const float NPC_CACHE_REFRESH = 2f;
        private float nextUpdateTime = 0f;
        private float nextTargetDetectionTime = 0f;
        private enum StriderState { Patrol, Hunt, Attack, Damaged, Dead, Search }
        private StriderState currentState = StriderState.Patrol;
        private StriderState previousState;
        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private float lastCannonTime;
        private float lastStepSoundTime;
        private float damageRecoveryTime;
        private float patrolWaitTime = 3f;
        private float patrolWaitTimer = 0f;
        private bool waitingAtPatrol = false;
        private Vector3 targetVelocity;
        private float currentMoveSpeed;
        private Dictionary<string, Coroutine> activeCoroutines = new Dictionary<string, Coroutine>();
        private float ScaledBodyHeight => 15f * scaleMultiplier;
        private float ScaledDetectRange => detectRange * scaleMultiplier;
        private float ScaledAttackRange => attackRange * scaleMultiplier;
        private float ScaledCannonRange => cannonRange * scaleMultiplier;
        private bool isShooting = false;
        public bool isMoving = false;
        public bool finishedWalkTransiton = false;
        private float searchTimer = 0f;
        private const float SEARCH_DURATION = 5f;    


        protected override void Start()
        {
            isCombine = true;
            maxHealth = 1500f;
            base.Start();

            isMachineryOrPowerful = true;

            cachedTransform = transform;

            if (autoDetectScale)
            {
                DetectScale();
            }

            MusicPlayer.PlayMusic(3, true);

            cannonMuzzleFlash = findBone("GunPoint").GetChild(0).gameObject.GetComponent<ParticleSystem>();

            SetupBodyTransform();

            groundLayerMask = groundLayer;

            LogInfo($"Starting Strider initialization with scale multiplier: {scaleMultiplier}");
            InitializeStrider();
        }

        void DetectScale()
        {
            Transform root = cachedTransform;
            Vector3 localScale = root.localScale;
            float maxScale = Mathf.Max(localScale.x, localScale.y, localScale.z);

            if (maxScale > 1f)
            {
                scaleMultiplier = maxScale;
                LogInfo($"Auto-detected scale multiplier: {scaleMultiplier}");
            }

            Renderer[] renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds combinedBounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    combinedBounds.Encapsulate(renderers[i].bounds);
                }

                float boundSize = Mathf.Max(combinedBounds.size.x, combinedBounds.size.y, combinedBounds.size.z);
                if (boundSize > 50f)
                {
                    float estimatedScale = boundSize / 20f;
                    scaleMultiplier = estimatedScale;
                    LogInfo($"Scale estimated from bounds: {scaleMultiplier} (bounds size: {boundSize})");
                }
            }
        }

        void SetupBodyTransform()
        {
            if (bodyTransform == null)
            {
                bodyTransform = cachedTransform.Find("combine_strider_strider_ref_skeleton");
            }

            if (bodyTransform == null && autoCreateBodyTransform)
            {
                GameObject bodyGO = new GameObject("StriderBody");
                bodyTransform = bodyGO.transform;
                bodyTransform.SetParent(cachedTransform.parent);

                Vector3 scaledOffset = Vector3.Scale(headToBodyOffset, new Vector3(scaleMultiplier, scaleMultiplier, scaleMultiplier));
                bodyTransform.position = cachedTransform.position - cachedTransform.TransformDirection(scaledOffset);
                bodyTransform.rotation = cachedTransform.rotation;

                LogInfo("Created virtual body transform");
            }

            cachedBodyTransform = bodyTransform;

            if (cachedBodyTransform == null)
            {
                LogWarning("No body transform found, using head transform as fallback");
                cachedBodyTransform = cachedTransform;
            }
        }

        Vector3 GetBodyPosition()
        {
            if (this.transform != null)
            {
                return this.transform.position;
            }

            Vector3 scaledOffset = Vector3.Scale(headToBodyOffset, new Vector3(scaleMultiplier, scaleMultiplier, scaleMultiplier));
            return cachedTransform.position - cachedTransform.TransformDirection(scaledOffset);
        }

        void InitializeStrider()
        {
            LogInfo("Initializing Strider components");

            rb = GetComponent<Rigidbody>();
            if (rb == null && cachedBodyTransform != null)
            {
                rb = cachedBodyTransform.GetComponent<Rigidbody>();
            }

            if (rb == null)
            {
                GameObject rbTarget = cachedBodyTransform != null ? cachedBodyTransform.gameObject : gameObject;
                rb = rbTarget.AddComponent<Rigidbody>();
                LogInfo("Added Rigidbody component");
            }

            rb.mass = 1000f * scaleMultiplier;
            rb.drag = 2f;
            rb.angularDrag = 10f;
            rb.freezeRotation = true;

            bodyCollider = GetComponent<CapsuleCollider>();
            bodyCollider.radius = 0.02f;
            if (bodyCollider == null && cachedBodyTransform != null)
            {
                bodyCollider = cachedBodyTransform.GetComponent<CapsuleCollider>();
            }

            if (bodyCollider == null)
            {
                GameObject colliderTarget = cachedBodyTransform != null ? cachedBodyTransform.gameObject : gameObject;
                bodyCollider = colliderTarget.AddComponent<CapsuleCollider>();
                bodyCollider.height = ScaledBodyHeight;
                bodyCollider.radius = ScaledBodyHeight * 0.3f;
                LogInfo("Added CapsuleCollider component");
            }

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                LogInfo("Added AudioSource component");
            }

            if (weaponAudioSource == null)
            {
                GameObject weaponAudio = new GameObject("WeaponAudio");
                weaponAudio.transform.SetParent(cachedTransform);
                weaponAudioSource = weaponAudio.AddComponent<AudioSource>();
                LogInfo("Created weapon audio source");
            }

            InitializeCannonSystem();
            SetRandomPatrolDirection();

            if (GorillaTagger.Instance != null)
            {
                playerTransform = GorillaTagger.Instance.transform;
                LogInfo("Found player transform");
            }

            LogInfo("Strider initialization complete");
        }

        void UpdateTargetDetection()
        {
            Transform bestTarget = null;
            float highestThreat = 0f;
            Vector3 bodyPos = GetBodyPosition();

            if (playerTransform != null)
            {
                float distance = Vector3.Distance(bodyPos, playerTransform.position);
                if (distance <= ScaledDetectRange)
                {
                    bestTarget = playerTransform;
                    highestThreat = 100f;
                }
            }

            if (cachedNPCs != null)
            {
                foreach (var npc in cachedNPCs)
                {
                    if (npc == this || npc == null || npc.IsDead) continue;
                    float distance = Vector3.Distance(bodyPos, npc.transform.position);
                    float threat = 10f;   

                    if (npc.IsDangerous) threat += 20f;
                    if (npc.IsCombine) threat -= 300;     
                    if (distance < ScaledDetectRange && threat > highestThreat)
                    {
                        bestTarget = npc.transform;
                        highestThreat = threat;
                    }
                }
            }

            if (bestTarget != currentTarget)
            {
                currentTarget = bestTarget;
                nextUpdateTime = 0;
            }
        }

        void UpdateState()
        {
            previousState = currentState;
            Vector3 bodyPos = GetBodyPosition();
            float distanceToTarget = currentTarget != null ? Vector3.Distance(bodyPos, currentTarget.position) : float.MaxValue;

            LogInfo($"Evaluating state: current={currentState}, target={(currentTarget != null ? currentTarget.name : "null")}, distance={distanceToTarget}");

            StriderState newState = currentState;

            switch (currentState)
            {
                case StriderState.Patrol:
                    if (currentTarget != null)
                    {
                        LogInfo("Patrol -> Hunt: Target detected");
                        newState = StriderState.Hunt;
                    }
                    break;

                case StriderState.Hunt:
                    if (currentTarget == null)
                    {
                        LogInfo("Hunt -> Search: Lost target");
                        newState = StriderState.Search;
                    }
                    else if (distanceToTarget <= ScaledAttackRange)
                    {
                        LogInfo("Hunt -> Attack: Target in range");
                        newState = StriderState.Attack;
                    }
                    break;

                case StriderState.Attack:
                    if (currentTarget == null)
                    {
                        LogInfo("Attack -> Search: Lost target");
                        newState = StriderState.Search;
                    }
                    else if (distanceToTarget > ScaledAttackRange * 1.2f)
                    {
                        LogInfo("Attack -> Hunt: Target out of range");
                        newState = StriderState.Hunt;
                    }
                    break;

                case StriderState.Search:
                    break;

                case StriderState.Damaged:
                    if (Time.time > damageRecoveryTime)
                    {
                        if (currentTarget != null && distanceToTarget <= ScaledAttackRange)
                        {
                            LogInfo("Damaged -> Attack: Recovered and target in range");
                            newState = StriderState.Attack;
                        }
                        else if (currentTarget != null)
                        {
                            LogInfo("Damaged -> Hunt: Recovered with target");
                            newState = StriderState.Hunt;
                        }
                        else
                        {
                            LogInfo("Damaged -> Patrol: Recovered with no target");
                            newState = StriderState.Patrol;
                        }
                    }
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        void HandlePatrol()
        {
            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction = (patrolTarget - bodyPos).normalized;
            direction.y = 0f;

            if (Physics.Raycast(bodyPos, direction, out RaycastHit hit, 5f * scaleMultiplier, groundLayerMask))
            {
                if (hit.distance < 2f * scaleMultiplier && hit.point.y - bodyPos.y < 1.5f * scaleMultiplier)
                {
                    patrolTarget.y += 2f * scaleMultiplier;
                }
                else
                {
                    SetRandomPatrolDirection();
                    return;
                }
            }

            targetVelocity = direction * (currentMoveSpeed * 0.5f);
            rb.AddForce(direction * 3, ForceMode.Acceleration);
            isMoving = true;

            if (direction != Vector3.zero)
                LookAtWithBody(patrolTarget, turnSpeed);

            if (Vector3.Distance(bodyPos, patrolTarget) < (5f * scaleMultiplier))
            {
                SetRandomPatrolDirection();
            }
        }

        void HandleHunt()
        {
            if (currentTarget == null)
            {
                isMoving = false;
                return;
            }

            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction = (currentTarget.position - bodyPos).normalized;
            direction.y = 0f;
            targetVelocity = direction * (currentMoveSpeed * 0.7f);    

            isMoving = true;

            LookAtWithBody(currentTarget.position, turnSpeed);
            lastKnownTargetPosition = currentTarget.position;
        }

        void HandleAttack()
        {
            if (currentTarget == null)
            {
                isMoving = false;
                return;
            }

            targetVelocity = Vector3.zero;
            isMoving = false;

            Vector3 bodyPos = GetBodyPosition();
            LookAtWithBody(currentTarget.position, turnSpeed * 1.5f);

            if (!isShooting && Time.time - lastCannonTime >= cannonFireRate)
            {
                lastCannonTime = Time.time;
                StartNamedCoroutine("CannonAttack", FireCannon());
            }
        }


        void LookAtWithBody(Vector3 targetPosition, float turnSpeed = 5f)
        {
            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction = (targetPosition - bodyPos).normalized;
            direction.y = 0f;

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);

                if (this.transform != null)
                {
                    this.transform.rotation = Quaternion.Slerp(this.transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }
                else
                {
                    this.transform.rotation = Quaternion.Slerp(this.transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }
            }
        }

        void UpdateBodyPosition()
        {
            if (isShooting)
            {
                if (rb != null)
                {
                    rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                }
                if (cachedBodyTransform != null)
                {
                    cachedBodyTransform.position = cachedBodyTransform.position;
                }
                else
                {
                    Vector3 scaledOffset = Vector3.Scale(headToBodyOffset, new Vector3(scaleMultiplier, scaleMultiplier, scaleMultiplier));
                    cachedTransform.position = cachedTransform.position;
                }
                return;
            }

            Vector3 currentPos = GetBodyPosition();
            Vector3 targetBodyPos = currentPos + targetVelocity * Time.deltaTime;
            targetBodyPos.y = currentPos.y;

            if (cachedBodyTransform != null)
            {
                cachedBodyTransform.position = targetBodyPos;
            }
            else
            {
                Vector3 scaledOffset = Vector3.Scale(headToBodyOffset, new Vector3(scaleMultiplier, scaleMultiplier, scaleMultiplier));
                cachedTransform.position = targetBodyPos + cachedTransform.TransformDirection(scaledOffset);
            }

            if (rb != null)
            {
                Vector3 horizontalVel = new Vector3(targetVelocity.x, rb.velocity.y, targetVelocity.z);
                rb.velocity = horizontalVel;
            }
        }

        void HandleIdle()
        {
            targetVelocity = Vector3.zero;
            isMoving = false;
        }

        void HandleDamaged()
        {
            if (currentTarget != null)
            {
                Vector3 bodyPos = GetBodyPosition();
                Vector3 retreatDir = (bodyPos - currentTarget.position).normalized;
                retreatDir.y = 0f;
                targetVelocity = retreatDir * (runSpeed * scaleMultiplier * 0.5f);
                rb.AddForce(retreatDir * 5, ForceMode.Acceleration);
                isMoving = true;
            }
            else
            {
                targetVelocity = Vector3.zero;
                isMoving = false;
            }
        }

        bool CanSeeTarget()
        {
            if (currentTarget == null) return false;
            Vector3 origin = cannonMount != null ? cannonMount.position : GetBodyPosition();
            Vector3 direction = (currentTarget.position - origin).normalized;
            float distance = Vector3.Distance(origin, currentTarget.position);

            if (Physics.Raycast(origin, direction, out RaycastHit hit, distance, groundLayerMask))
            {
                if (hit.transform != currentTarget && hit.transform.root != currentTarget.root)
                    return false;
            }
            return true;
        }


        void UpdateAnimations()
        {
            if (animator != null)
            {
                float speed = targetVelocity.magnitude;
                animator.SetFloat("Speed", speed);
                animator.SetBool("IsAttacking", currentState == StriderState.Attack);
                animator.SetBool("IsDamaged", currentState == StriderState.Damaged);
                animator.SetBool("IsDead", isDead);

                bool isWalking = ((currentState == StriderState.Patrol || currentState == StriderState.Hunt) && isMoving && !isDead);
                string desiredAnim = isWalking ? "Walk" : "Idle";

                Debug.Log(speed);
                if (!animator.GetCurrentAnimatorStateInfo(0).IsName(desiredAnim))
                {
                    if (finishedWalkTransiton)
                    {
                        animator.CrossFade(desiredAnim, 0.2f);
                        finishedWalkTransiton = false;
                    }
                }

                if (animator.GetCurrentAnimatorStateInfo(0).IsName(desiredAnim) && !finishedWalkTransiton)
                {
                    finishedWalkTransiton = true;
                }
            }
        }

        void SetRandomPatrolDirection()
        {
            float patrolDistance = 30f * scaleMultiplier;
            Vector2 randomDir = UnityEngine.Random.insideUnitCircle.normalized;
            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction = new Vector3(randomDir.x, 0f, randomDir.y);
            patrolTarget = bodyPos + direction * patrolDistance;
            patrolTarget.y = bodyPos.y;

            this.rb.AddForce(direction * 3, ForceMode.Acceleration);

            LogInfo($"New patrol direction set: {direction}, target: {patrolTarget}");
            waitingAtPatrol = false;
        }

        void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        protected override void Update()
        {
            base.Update();

            if (isDead) return;

            UpdateTargetDetection();

            UpdateBodyPosition();
            UpdateAnimations();

            Think();
        }

        protected override void Think()
        {
            if (isDead) return;

            LogInfo($"Thinking in state: {currentState}");
            UpdateState();
            HandleCurrentState();
            UpdateTargetDetection();
        }

        void ChangeState(StriderState newState)
        {
            if (currentState == newState) return;

            LogInfo($"State change: {currentState} -> {newState}");

            previousState = currentState;
            currentState = newState;

            switch (newState)
            {
                case StriderState.Patrol:
                    SetRandomPatrolDirection();
                    currentMoveSpeed = walkSpeed * scaleMultiplier;
                    break;

                case StriderState.Hunt:
                    currentMoveSpeed = runSpeed * scaleMultiplier;
                    PlaySound(alertSounds);
                    break;

                case StriderState.Attack:
                    currentMoveSpeed = 0f;
                    break;

                case StriderState.Damaged:
                    damageRecoveryTime = Time.time + 2f;
                    currentMoveSpeed = 0f;
                    break;

                case StriderState.Search:
                    searchTimer = SEARCH_DURATION;
                    currentMoveSpeed = walkSpeed * scaleMultiplier;
                    break;
            }
        }

        void HandleCurrentState()
        {
            switch (currentState)
            {
                case StriderState.Patrol:
                    HandlePatrol();
                    break;
                case StriderState.Hunt:
                    HandleHunt();
                    break;
                case StriderState.Attack:
                    HandleAttack();
                    break;
                case StriderState.Damaged:
                    HandleDamaged();
                    break;
                case StriderState.Search:
                    HandleSearch();
                    break;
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
        void InitializeCannonSystem()
        {
            LogInfo("Initializing cannon system");

            cannonMount = findBone("GunPoint");
            if (cannonMount == null)
            {
                GameObject cannon = new GameObject("CannonMount");
                cannon.transform.SetParent(cachedTransform);
                cannon.transform.localPosition = Vector3.up * (8f * scaleMultiplier);
                cannonMount = cannon.transform;
                LogInfo("Created cannon mount");
            }

            if (cannonBeam == null)
            {
                GameObject beamObj = new GameObject("CannonBeam");
                beamObj.transform.SetParent(cannonMount);
                cannonBeam = beamObj.AddComponent<LineRenderer>();
                SetupBeamRenderer();
                LogInfo("Created cannon beam");
            }

            if (cannonChargeLight == null)
            {
                GameObject lightObj = new GameObject("CannonLight");
                lightObj.transform.SetParent(cannonMount);
                cannonChargeLight = lightObj.AddComponent<Light>();
                cannonChargeLight.enabled = false;
                cannonChargeLight.color = Color.red;
                cannonChargeLight.intensity = 3f * scaleMultiplier;
                cannonChargeLight.range = 50f * scaleMultiplier;
                LogInfo("Created cannon charge light");
            }
        }

        void SetupBeamRenderer()
        {
            cannonBeam.enabled = false;
            cannonBeam.positionCount = 2;
            cannonBeam.startWidth = 0.3f * scaleMultiplier;
            cannonBeam.endWidth = 0.1f * scaleMultiplier;
            cannonBeam.material = new Material(Shader.Find("Sprites/Default"));

            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(244, 244, 244), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) }
            );
            cannonBeam.colorGradient = gradient;
        }

        IEnumerator FireCannon()
        {
            isShooting = true;
            lastCannonTime = Time.time;
            LogInfo("Firing cannon");

            if (cannonChargeLight != null)
            {
                cannonChargeLight.enabled = true;
                yield return new WaitForSeconds(0.2f);
            }

            if (currentTarget == null)
            {
                LogWarning("Lost target during cannon charge");
                if (cannonChargeLight != null)
                    cannonChargeLight.enabled = false;
                isShooting = false;
                yield break;
            }

            Vector3 direction = (currentTarget.position - cannonMount.position).normalized;

            if (cannonMuzzleFlash != null)
                cannonMuzzleFlash.Play();

            if (cannonBeam != null)
            {
                StartNamedCoroutine("BeamEffect", ShowBeamEffect(cannonMount.position, currentTarget.position));
            }

            PlaySound(cannonSounds);

            if (Physics.Raycast(cannonMount.position, direction, out RaycastHit hit, Vector3.Distance(cannonBeam.GetPosition(0), cannonBeam.GetPosition(1)) - 0.05f, groundLayerMask))
            {
                LogWarning($"Cannon fire blocked by {hit.collider.name} at distance {hit.distance}");
            }
            else
            {
                LogInfo("Cannon fire hit nothing");
                DealDamageToTarget(currentTarget, cannonDamage);
            }

            if (cannonChargeLight != null)
                cannonChargeLight.enabled = false;

            yield return new WaitForSeconds(0.01f);
            isShooting = false;
        }

        IEnumerator ShowBeamEffect(Vector3 start, Vector3 end)
        {
            cannonBeam.enabled = true;
            cannonBeam.SetPosition(0, start);
            cannonBeam.SetPosition(1, end);

            yield return new WaitForSeconds(0.1f);

            cannonBeam.enabled = false;
        }

        void DealDamageToTarget(Transform target, float damage)
        {
            if (target == null) return;

            if (playerTransform != null && target.root == playerTransform.root || target.gameObject.name == "GorillaPlayer")
            {
                GTHealth.Instance.Damage(damage);
            }
            else if (target.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(damage);
            }
        }
        void HandleSearch()
        {
            Vector3 bodyPos = GetBodyPosition();
            Vector3 direction = (lastKnownTargetPosition - bodyPos).normalized;
            direction.y = 0f;
            targetVelocity = direction * (walkSpeed * scaleMultiplier * 0.5f);
            isMoving = true;

            LookAtWithBody(lastKnownTargetPosition, turnSpeed);

            if (Vector3.Distance(bodyPos, lastKnownTargetPosition) < (5f * scaleMultiplier))
            {
                targetVelocity = Vector3.zero;
                isMoving = false;
            }

            searchTimer -= Time.deltaTime;
            if (searchTimer <= 0f)
            {
                ChangeState(StriderState.Patrol);
            }
        }

        protected override void OnDie()
        {
            LogInfo("Strider dying");
            ChangeState(StriderState.Dead);
            PlaySound(deathSounds);

            MusicPlayer.StopMusic();

            if (rb != null)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
            }

            var transforms = GetComponentsInChildren<Transform>();
            foreach (var t in transforms)
            {
                t.gameObject.AddComponent<Rigidbody>();
            }

            foreach (var coroutine in activeCoroutines.Values)
            {
                if (coroutine != null)
                    StopCoroutine(coroutine);
            }
            activeCoroutines.Clear();

            Destroy(gameObject, 5f);
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnTakeDamage(float damage)
        {
            LogInfo($"Strider took {damage} damage, health: {currentHealth}/{maxHealth}");

            if (currentState != StriderState.Damaged && UnityEngine.Random.value < 0.3f)
            {
                ChangeState(StriderState.Damaged);
            }
            PlaySound(damageSounds);
        }

        public override void TakeDamage(float damage)
        {
            base.TakeDamage(damage);
        }

        void LogInfo(string message)
        {
            if (enableLogging)
                Debug.Log($"[Strider {gameObject.name}] {message}");
        }

        void LogWarning(string message)
        {
            if (enableLogging)
                Debug.LogWarning($"[Strider {gameObject.name}] {message}");
        }

        void LogError(string message)
        {
            if (enableLogging)
                Debug.LogError($"[Strider {gameObject.name}] {message}");
        }

        public void OnDestroy()
        {
            LogInfo("Strider destroyed");
            MusicPlayer.StopMusic();
            foreach (var coroutine in activeCoroutines.Values)
            {
                if (coroutine != null)
                    StopCoroutine(coroutine);
            }
            activeCoroutines.Clear();
        }
    }
}