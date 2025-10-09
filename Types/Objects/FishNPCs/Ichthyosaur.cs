using System.Collections;
using System.Collections.Generic;
using GorillaLocomotion;
using GPhys.Types.Abstracts;
using UnityEngine;

namespace GPhys.Types.Objects.FishNPCs
{
    public class Ichthyosaur : GNPC
    {
        private enum State
        {
            Idle,
            SwimAround,
            Alert,
            CircleEnemy,
            RangeAttack,
            MeleeAttack,
            SwimAgitated,
            Dead,
        }

        private State currentState = State.SwimAround;
        private State previousState;

        public float swimmingSpeed = 150f;
        public float minSpeed = 80f;
        public float maxSpeed = 300f;
        public float turnSpeed = 100f;
        public float probeLength = 150f;

        public float detectRange = 384f;
        public float loseTargetRange = 512f;
        public float idealDistance = 384f;
        public float maxDistance = 384f;
        public float shakeDamage = 30f;
        public float meleeRange = 64f;
        public float rangeAttackDistance = 192f;

        public Material eyeBaseMaterial;
        public Material eyeMadMaterial;
        public Material eyeClosedMaterial;
        private float blinkTime = 0f;
        private bool isBlinking = false;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Collider bodyCollider;
        public Renderer eyeRenderer;
        public GPhysWaterVolume waterVolume;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] biteSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 saveVelocity;
        private Vector3 steeringVector;
        private bool onAttack = false;
        private bool enemyTouched = false;
        private float enemyTouchedTime = -100f;
        private float lastAlertTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float meleeRangeSqr;
        private float rangeAttackDistanceSqr;

        private static readonly List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 2.0f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 5.0f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        protected override void Start()
        {
            maxHealth = 200f;
            base.Start();

            detectRangeSqr = detectRange * detectRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            meleeRangeSqr = meleeRange * meleeRange;
            rangeAttackDistanceSqr = rangeAttackDistance * rangeAttackDistance;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();
            eyeRenderer = GetComponentInChildren<Renderer>();

            if (rb != null)
            {
                rb.useGravity = false;
                rb.drag = 1f;
                rb.angularDrag = 5f;
                rb.mass = 100f;
            }

            if (audioSource != null)
            {
                audioSource.spatialBlend = 1f;
                audioSource.minDistance = 10f;
                audioSource.maxDistance = 100f;
                audioSource.rolloffMode = AudioRolloffMode.Linear;
            }

            if (waterVolume == null)
            {
                // check all water volumes in the scene and check if the ichthyosaur is inside one, else just find the closest one
                var waterVolumes = GameObject.FindObjectsOfType<GPhysWaterVolume>();
                int volumeCount = waterVolumes.Length;
                float closestDistSqr = float.MaxValue;
                Vector3 currentPos = transform.position;

                for (int i = 0; i < volumeCount; i++)
                {
                    var volume = waterVolumes[i];
                    if (volume.IsPointInsideXZ(currentPos))
                    {
                        waterVolume = volume;
                        break;
                    }

                    Vector3 delta = currentPos - volume.transform.position;
                    float distSqr = delta.x * delta.x + delta.y * delta.y + delta.z * delta.z;
                    if (distSqr < closestDistSqr)
                    {
                        closestDistSqr = distSqr;
                        waterVolume = volume;
                    }
                }
            }

            saveVelocity = transform.forward * swimmingSpeed;
            if (rb != null)
                rb.velocity = saveVelocity;

            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            blinkTime = Time.time + UnityEngine.Random.Range(3f, 8f);

            StartNamedCoroutine("BlinkingRoutine", BlinkingRoutine());
            StartNamedCoroutine("SoundRoutine", RandomSoundRoutine());
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateSwimming();
            UpdateVisuals();
        }

        #region Target Detection

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval)
                return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
                sharedPotentialTargets.Add(GlobalGorillaTransform);

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = GameObject.FindObjectsOfType<GNPC>();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead)
                    continue;
                if (npc is Ichthyosaur)
                    continue;

                sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime)
                return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistanceSqr = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr > detectRangeSqr)
                    continue;

                if (CanSeeTarget(target) && distSqr < closestDistanceSqr)
                {
                    closestDistanceSqr = distSqr;
                    bestTarget = target;
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;

                    if (currentState == State.Idle || currentState == State.SwimAround)
                    {
                        ChangeState(State.Alert);
                        PlaySound(alertSounds);
                    }
                }
                else
                {
                    lastKnownTargetPosition = bestTarget.position;
                }
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                    if (currentState != State.SwimAround)
                        ChangeState(State.SwimAround);
                }
            }
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null)
                return false;

            Vector3 dirToTarget = (target.position - transform.position).normalized;
            float distance = Vector3.Distance(transform.position, target.position);

            if (Physics.Raycast(transform.position, dirToTarget, distance, groundLayer))
                return false;

            return true;
        }

        #endregion

        #region State Management

        private void UpdateState()
        {
            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > 3f)
                        newState = State.SwimAround;
                    break;

                case State.SwimAround:
                    if (currentTarget != null)
                        newState = State.Alert;
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.SwimAround;
                    else if (timeSinceStateChange > 1f)
                        newState = State.CircleEnemy;
                    break;

                case State.CircleEnemy:
                    if (currentTarget == null)
                        newState = State.SwimAround;
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;

                        if (enemyTouched && Time.time - enemyTouchedTime < 0.2f)
                            newState = State.MeleeAttack;
                        else if (onAttack || (distSqr <= rangeAttackDistanceSqr && idealDistance <= rangeAttackDistance))
                            newState = State.RangeAttack;
                    }
                    break;

                case State.RangeAttack:
                case State.MeleeAttack:
                    if (currentTarget == null)
                        newState = State.SwimAround;
                    else if (timeSinceStateChange > 2f)
                        newState = State.CircleEnemy;
                    break;

                case State.SwimAgitated:
                    if (timeSinceStateChange > 2f)
                        newState = currentTarget != null ? State.CircleEnemy : State.SwimAround;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("AttackSequence");

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Alert:
                    swimmingSpeed = 150f;
                    break;

                case State.CircleEnemy:
                    swimmingSpeed = 200f;
                    break;

                case State.RangeAttack:
                    StartNamedCoroutine("AttackSequence", PerformRangeAttack());
                    break;

                case State.MeleeAttack:
                    StartNamedCoroutine("AttackSequence", PerformMeleeAttack());
                    break;

                case State.SwimAgitated:
                    swimmingSpeed = maxSpeed;
                    break;

                case State.SwimAround:
                    swimmingSpeed = 80f;
                    break;
            }
        }

        #endregion

        #region State Handlers

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Idle:
                    HandleIdle();
                    break;
                case State.SwimAround:
                    HandleSwimAround();
                    break;
                case State.Alert:
                    HandleAlert();
                    break;
                case State.CircleEnemy:
                    HandleCircleEnemy();
                    break;
                case State.SwimAgitated:
                    HandleSwimAgitated();
                    break;
            }
        }

        private void HandleIdle()
        {
            PlayAnim("idle");
            if (rb != null)
            {
                rb.velocity = Vector3.Lerp(rb.velocity, Vector3.zero, Time.deltaTime);
            }
        }

        private void HandleSwimAround()
        {
            PlayAnim("swim");
            if (UnityEngine.Random.value < 0.01f)
            {
                Vector3 randomDir = UnityEngine.Random.insideUnitSphere;
                randomDir.y *= 0.5f;    
                saveVelocity = randomDir.normalized * swimmingSpeed;
            }
        }

        private void HandleAlert()
        {
            PlayAnim("idle");
            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
            }
        }

        private void HandleCircleEnemy()
        {
            PlayAnim("swim");
            if (currentTarget != null)
            {
                CircleTarget();

                if (Time.time - lastAlertTime > 0.1f)
                {
                    if (Vector3.Dot(transform.forward, (currentTarget.position - transform.position).normalized) > 0.5f)
                    {
                        if (idealDistance < maxDistance)
                            idealDistance += 4f;
                        if (swimmingSpeed > minSpeed)
                            swimmingSpeed -= 2f;
                    }
                    else
                    {
                        if (idealDistance > 128f)
                            idealDistance -= 4f;
                        if (swimmingSpeed < maxSpeed)
                            swimmingSpeed += 4f;
                    }
                }

                if (Time.time - lastAlertTime > UnityEngine.Random.Range(3f, 5f))
                {
                    PlaySound(alertSounds);
                    lastAlertTime = Time.time;
                }
            }
        }

        private void HandleSwimAgitated()
        {
            PlayAnim("swim_fast");
            if (UnityEngine.Random.value < 0.02f)
            {
                Vector3 randomDir = UnityEngine.Random.insideUnitSphere;
                saveVelocity = randomDir.normalized * swimmingSpeed;
            }
        }

        private void CircleTarget()
        {
            if (currentTarget == null) return;

            Vector3 vecFrom = currentTarget.position;
            Vector3 vecDelta = (transform.position - vecFrom).normalized;
            Vector3 vecSwim = Vector3.Cross(vecDelta, Vector3.up).normalized;

            if (Vector3.Dot(vecSwim, saveVelocity) < 0)
                vecSwim = -vecSwim;

            Vector3 vecPos = vecFrom + vecDelta * idealDistance + vecSwim * 32f;

            RaycastHit hit;
            float totalDistance = Vector3.Distance(vecFrom, vecPos);
            if (Physics.Raycast(vecFrom, vecPos - vecFrom, out hit, totalDistance, groundLayer))
            {
                float fraction = hit.distance / totalDistance;
                if (fraction > 0.5f)
                    vecPos = hit.point;
            }

            saveVelocity = Vector3.Lerp(saveVelocity, (vecPos - transform.position).normalized * swimmingSpeed, Time.deltaTime * 2f);
        }

        #endregion

        #region Swimming and Movement

        private void UpdateSwimming()
        {
            if (rb == null) return;

            Vector3 steering = DoEnvironmentProbes();
            saveVelocity = (saveVelocity + steering * 0.5f).normalized * swimmingSpeed;

            Vector3 forward = transform.forward;
            float dot = Vector3.Dot(forward, saveVelocity.normalized);

            if (dot > 0.5f)
                rb.velocity = saveVelocity;
            else if (dot > 0f)
                rb.velocity = saveVelocity * (dot + 0.5f);
            else
                rb.velocity = saveVelocity * 0.3f;

            if (saveVelocity.magnitude > 0.1f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(saveVelocity);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime * 0.01f);
            }
        }

        private Vector3 DoEnvironmentProbes()
        {
            Vector3 forward = transform.forward;
            Vector3 right = transform.right;
            Vector3 up = transform.up;

            Vector3 f = DoProbe(transform.position + probeLength * forward);
            Vector3 r = DoProbe(transform.position + probeLength / 3 * (forward + right));
            Vector3 l = DoProbe(transform.position + probeLength / 3 * (forward - right));
            Vector3 u = DoProbe(transform.position + probeLength / 3 * (forward + up));
            Vector3 d = DoProbe(transform.position + probeLength / 3 * (forward - up));

            return f + r + l + u + d;
        }

        private Vector3 DoProbe(Vector3 probePosition)
        {
            RaycastHit hit;
            Vector3 probeDir = probePosition - transform.position;

            if (Physics.Raycast(transform.position, probeDir.normalized, out hit, probeDir.magnitude, groundLayer))
            {
                if (currentTarget == null || hit.collider.transform != currentTarget)
                {
                    Vector3 wallNormal = hit.normal;
                    Vector3 normalToProbeAndWall = Vector3.Cross(probeDir, wallNormal);
                    Vector3 steeringVector = Vector3.Cross(normalToProbeAndWall, probeDir);

                    float steeringForce = swimmingSpeed * (1f - (hit.distance / probeDir.magnitude)) *
                        Mathf.Abs(Vector3.Dot(wallNormal.normalized, saveVelocity.normalized));

                    return steeringForce * steeringVector.normalized;
                }
            }

            return Vector3.zero;
        }

        #endregion

        #region Combat

        private IEnumerator PerformMeleeAttack()
        {
            PlayAnim("attack");
            PlaySound(attackSounds);

            yield return new WaitForSeconds(0.5f);

            if (currentTarget != null && Vector3.Distance(transform.position, currentTarget.position) <= meleeRange)
            {
                DealDamageToTarget(shakeDamage, true);
                PlaySound(biteSounds);
            }

            yield return new WaitForSeconds(1f);
        }

        private IEnumerator PerformRangeAttack()
        {
            PlayAnim("attack");
            PlaySound(attackSounds);

            float attackTime = 2f;
            float elapsed = 0f;

            while (elapsed < attackTime && currentTarget != null)
            {
                Vector3 dirToTarget = (currentTarget.position - transform.position).normalized;
                saveVelocity = dirToTarget * maxSpeed;

                if (Vector3.Distance(transform.position, currentTarget.position) <= meleeRange)
                {
                    DealDamageToTarget(shakeDamage, true);
                    PlaySound(biteSounds);
                    break;
                }

                elapsed += Time.deltaTime;
                yield return null;
            }

            yield return new WaitForSeconds(0.5f);
        }

        private void DealDamageToTarget(float damage, bool applyKnockback)
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage);

                if (applyKnockback)
                {
                    Vector3 knockback = (currentTarget.position - transform.position).normalized;
                    knockback += UnityEngine.Random.insideUnitSphere * 0.5f;
                    knockback.y = Mathf.Abs(knockback.y);
                    GTPlayer.Instance.DoLaunch(knockback * 10f);
                }
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(damage);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.transform == currentTarget)
            {
                enemyTouched = true;
                enemyTouchedTime = Time.time;
                onAttack = true;
            }
        }

        #endregion

        #region Visual and Audio

        private void UpdateVisuals()
        {
            if (eyeRenderer != null)
            {
                if (isBlinking)
                {
                    eyeRenderer.material = eyeClosedMaterial;
                }
                else if (onAttack || currentState == State.MeleeAttack || currentState == State.RangeAttack)
                {
                    eyeRenderer.material = eyeMadMaterial;
                }
                else
                {
                    eyeRenderer.material = eyeBaseMaterial;
                }
            }

            if (animator != null)
            {
                animator.speed = Mathf.Clamp(swimmingSpeed / 150f, 0.5f, 2f);
            }
        }

        private IEnumerator BlinkingRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(3f, 8f));

                isBlinking = true;
                yield return new WaitForSeconds(0.2f);
                isBlinking = false;
            }
        }

        private IEnumerator RandomSoundRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(8f, 15f));

                if (currentState == State.SwimAround || currentState == State.Idle)
                {
                    PlaySound(idleSounds);
                }
            }
        }

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
                animator.CrossFade(animName, 0.2f);
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            var clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        #endregion

        #region GNPC Implementation

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(painSounds);
            onAttack = true;

            if (currentState != State.SwimAgitated && UnityEngine.Random.value < 0.4f)
                ChangeState(State.SwimAgitated);
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim("death");
            PlaySound(deathSounds);

            if (bodyCollider != null)
                bodyCollider.enabled = false;

            if (rb != null)
            {
                rb.useGravity = true;
                rb.drag = 2f;
            }

            StopNamedCoroutine("BlinkingRoutine");
            StopNamedCoroutine("SoundRoutine");

            StartNamedCoroutine("DeathFloat", DeathFloatSequence());
        }

        private IEnumerator DeathFloatSequence()
        {
            float floatTime = 5f;
            Vector3 surfaceDirection = Vector3.up;

            if (waterVolume != null)
            {
                float surfaceY = waterVolume.GetSurfaceY(transform.position);
                surfaceDirection = (Vector3.up * surfaceY - transform.position).normalized;
            }

            while (floatTime > 0f && rb != null)
            {
                rb.velocity = Vector3.Lerp(rb.velocity, surfaceDirection * 2f, Time.deltaTime);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.identity, Time.deltaTime * 0.5f);

                floatTime -= Time.deltaTime;
                yield return null;
            }

            Destroy(gameObject, 10f);
        }

        #endregion
    }
}
