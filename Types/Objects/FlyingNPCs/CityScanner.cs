using GorillaLocomotion;
using GPhys.Types.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class CityScanner : GNPC
    {
        public enum State { Idle, Patrol, Alert, Chasing, FlashAttack, Dead }
        private State currentState = State.Idle;
        private State previousState;

        public Transform player;
        public float detectRange = 18f;
        public float loseTargetRange = 28f;
        public float patrolSpeed = 3.5f;
        public float chaseSpeed = 7f;
        public float turnSpeed = 7f;
        public float flashAttackRange = 3.5f;
        public float flashCooldown = 4f;
        public float flashDamage = 15f;
        public float patrolRadius = 12f;
        public float patrolChangeInterval = 6f;

        public AudioSource audioSource;
        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] flashSounds;
        public AudioClip[] deathSounds;
        public ParticleSystem flashEffect;
        public Light flashLight;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Vector3 patrolTarget;
        private float lastStateChangeTime;
        private float lastFlashTime;
        private float lastSoundTime;
        private const float soundInterval = 3f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        private static readonly List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 2.0f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 5.0f;

        private readonly Dictionary<Transform, float> ignoredTargets = new Dictionary<Transform, float>(32);
        private bool obstacleFront, obstacleLeft, obstacleRight, obstacleUp, obstacleDown;

        private enum PatrolDirection
        {
            Up,
            Down,
            Left,
            Right,
            Forward,
            Backward,
            UpForward,
            UpBackward,
            DownForward,
            DownBackward,
            LeftUp,
            RightUp,
            LeftDown,
            RightDown
        }
        private PatrolDirection lastPatrolDirection = PatrolDirection.Up;

        private Vector3 swingStartDir;
        private Vector3 swingEndDir;
        private float swingStartTime;
        private float swingDuration = 1.2f;     
        private bool isSwingingTurn;

        protected override void Start()
        {
            isCombine = true;
            maxHealth = 40f;
            base.Start();

            rb = GetComponent<Rigidbody>();
            audioSource = GetComponent<AudioSource>();
            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            lastStateChangeTime = Time.time;
            SetRandomPatrolTarget();

            flashEffect = transform.GetChild(1).GetComponent<ParticleSystem>();

            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (flashLight != null)
                flashLight.enabled = false;
        }

        protected override void Update()
        {
            base.Update();
            if (isDead) return;

            ScanForObstacles();     

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                player = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            float distanceToPlayer = GetDistanceToPlayer();

            UpdateState(distanceToPlayer);
            HandleState(distanceToPlayer);

            PlayRandomSounds();
        }
        private void ScanForObstacles()
        {
            float rayLength = 3.5f;
            Vector3 origin = transform.position;
            Vector3 forward = transform.forward;
            Vector3 left = -transform.right;
            Vector3 right = transform.right;
            Vector3 up = Vector3.up;
            Vector3 down = Vector3.down;

            obstacleFront = Physics.Raycast(origin, forward, rayLength, groundLayer);
            obstacleLeft = Physics.Raycast(origin, left, rayLength * 0.75f, groundLayer);
            obstacleRight = Physics.Raycast(origin, right, rayLength * 0.75f, groundLayer);
            obstacleUp = Physics.Raycast(origin, up, rayLength * 0.75f, groundLayer);
            obstacleDown = Physics.Raycast(origin, down, rayLength * 0.75f, groundLayer);
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GTPlayer.Instance != null && GTPlayer.Instance.transform != null)
                sharedPotentialTargets.Add(GTPlayer.Instance.transform);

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
                if (npc == null || npc.IsDead) continue;
                if (npc is Scientist sci && !sci.IsDead)
                    sharedPotentialTargets.Add(sci.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private Transform FindNearestTarget()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;
            float now = Time.time;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                if (ignoredTargets.TryGetValue(target, out float ignoreUntil) && now < ignoreUntil)
                    continue;

                float distSqr = (target.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < detectRange * detectRange)
                {
                    minDistSqr = distSqr;
                    nearest = target;
                }
            }
            return nearest;
        }

        private float GetDistanceToPlayer()
        {
            return player != null ? Vector3.Distance(transform.position, player.position) : float.MaxValue;
        }

        private void UpdateState(float distanceToPlayer)
        {
            previousState = currentState;
            State newState = currentState;

            switch (currentState)
            {
                case State.Idle:
                    if (player != null && CanSeePlayer() && distanceToPlayer <= detectRange)
                        newState = State.Alert;
                    else if (Time.time - lastStateChangeTime > patrolChangeInterval)
                        newState = State.Patrol;
                    break;
                case State.Patrol:
                    if (player != null && CanSeePlayer() && distanceToPlayer <= detectRange)
                        newState = State.Alert;
                    else if (Time.time - lastStateChangeTime > patrolChangeInterval)
                        SetRandomPatrolTarget();
                    break;
                case State.Alert:
                    if (player == null || distanceToPlayer > loseTargetRange)
                        newState = State.Patrol;
                    else if (distanceToPlayer <= flashAttackRange && Time.time - lastFlashTime > flashCooldown * 1.5f && UnityEngine.Random.value < 0.3f)
                        newState = State.FlashAttack;
                    else if (distanceToPlayer <= detectRange * 0.7f)
                        newState = State.Chasing;
                    break;
                case State.Chasing:
                    if (player == null || distanceToPlayer > loseTargetRange)
                        newState = State.Patrol;
                    else if (distanceToPlayer <= flashAttackRange && Time.time - lastFlashTime > flashCooldown * 1.5f && UnityEngine.Random.value < 0.3f)
                        newState = State.FlashAttack;
                    break;
                case State.FlashAttack:
                    if (player == null || distanceToPlayer > loseTargetRange)
                        newState = State.Patrol;
                    else
                        newState = State.Alert;
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private void ChangeState(State newState)
        {
            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Patrol:
                    SetRandomPatrolTarget();
                    break;
                case State.FlashAttack:
                    StartNamedCoroutine("FlashAttack", PerformFlashAttack());
                    break;
            }
        }

        private void HandleState(float distanceToPlayer)
        {
            switch (currentState)
            {
                case State.Idle:
                    SetAnimation("Idle");
                    HoverInPlace();
                    break;
                case State.Patrol:
                    SetAnimation("Patrol");
                    Patrol();
                    break;
                case State.Alert:
                    SetAnimation("Alert");
                    HoverNearPlayer();
                    break;
                case State.Chasing:
                    SetAnimation("Chase");
                    ChasePlayer();
                    break;
                case State.FlashAttack:
                    SetAnimation("FlashAttack");
                    HoverNearPlayer();
                    break;
                case State.Dead:
                    SetAnimation("Dead");
                    break;
            }
        }

        private void SetRandomPatrolTarget()
        {
            PatrolDirection[] directions = (PatrolDirection[])Enum.GetValues(typeof(PatrolDirection));
            PatrolDirection dir;
            do
            {
                dir = directions[UnityEngine.Random.Range(0, directions.Length)];
            } while (dir == lastPatrolDirection);

            lastPatrolDirection = dir;

            swingStartDir = patrolDirectionVector.normalized;
            swingEndDir = GetDirectionVector(dir).normalized;
            swingStartTime = Time.time;
            isSwingingTurn = true;
        }

        private void Patrol()
        {
            Vector3 moveDir;

            if (isSwingingTurn)
            {
                float t = Mathf.Clamp01((Time.time - swingStartTime) / swingDuration);
                patrolDirectionVector = Vector3.Slerp(swingStartDir, swingEndDir, t);

                if (t >= 1f)
                    isSwingingTurn = false;
            }

            moveDir = patrolDirectionVector;

            bool blocked = false;
            if (obstacleFront && Vector3.Dot(moveDir, transform.forward) > 0.5f) blocked = true;
            if (obstacleLeft && Vector3.Dot(moveDir, -transform.right) > 0.5f) blocked = true;
            if (obstacleRight && Vector3.Dot(moveDir, transform.right) > 0.5f) blocked = true;
            if (obstacleUp && Vector3.Dot(moveDir, Vector3.up) > 0.5f) blocked = true;
            if (obstacleDown && Vector3.Dot(moveDir, Vector3.down) > 0.5f) blocked = true;

            if (blocked)
            {
                SetRandomPatrolTarget();
                lastStateChangeTime = Time.time;
                return;
            }

            SmoothMoveTowards(moveDir, patrolSpeed);

            if (Time.time - lastStateChangeTime > patrolChangeInterval)
            {
                SetRandomPatrolTarget();
                lastStateChangeTime = Time.time;
            }

            LookAt(transform.position + moveDir * 2f, turnSpeed * 0.5f);
        }

        private void HoverInPlace()
        {
            rb.velocity = Vector3.Lerp(rb.velocity, Vector3.zero, Time.deltaTime * 5f);
        }

        private Vector3 hoverOffset;
        private float hoverUpdateTimer;

        private void HoverNearPlayer()
        {
            if (player == null) return;
            MoveNearPlayer(false);
        }

        private Vector3 chaseOffset;
        private float chaseUpdateTimer;

        private void ChasePlayer()
        {
            if (player == null) return;
            MoveNearPlayer(true);
        }

        private void SmoothMoveTowards(Vector3 direction, float speed)
        {
            if (obstacleFront)
            {
                if (!obstacleLeft)
                    direction += -transform.right * 0.5f;
                else if (!obstacleRight)
                    direction += transform.right * 0.5f;
                else
                    direction = Vector3.up * 0.5f;    
            }

            Vector3 desiredVelocity = direction.normalized * speed;
            desiredVelocity = new Vector3(desiredVelocity.x, Mathf.Clamp(desiredVelocity.y, -2f, 2f), desiredVelocity.z);
            rb.velocity = Vector3.Lerp(rb.velocity, desiredVelocity, Time.deltaTime * 4f);
        }

        private bool CanSeePlayer()
        {
            if (player == null) return false;
            float distance = Vector3.Distance(transform.position, player.position);
            Vector3 directionToPlayer = (player.position - transform.position).normalized;
            float angle = Vector3.Angle(transform.forward, directionToPlayer);
            return distance <= detectRange && angle < 120f;
        }

        private IEnumerator PerformFlashAttack()
        {
            lastFlashTime = Time.time;
            yield return new WaitForSeconds(2f);
            StartCoroutine(FlashAllCameras(0.8f));
            flashEffect.Play();
            PlaySound(flashSounds);

            if (player != null && Vector3.Distance(transform.position, player.position) <= flashAttackRange)
            {
                ignoredTargets[player] = Time.time + UnityEngine.Random.Range(12f, 40f);

                if (player.transform.root == GorillaTagger.Instance.transform.root)
                {
                }
                else if (player.GetComponent<Scientist>() != null)
                {
                    var sci = player.GetComponent<Scientist>();
                }
            }

            yield return new WaitForSeconds(0.8f);
        }

        private IEnumerator FlashAllCameras(float duration)
        {
            var cameras = Camera.allCameras;
            var overlays = new GameObject[cameras.Length];

            for (int i = 0; i < cameras.Length; i++)
            {
                var cam = cameras[i];

                var overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
                overlay.name = "FlashOverlay";
                overlay.transform.SetParent(cam.transform);
                overlay.transform.localPosition = new Vector3(0, 0, 0.5f);
                overlay.transform.localRotation = Quaternion.identity;
                overlay.transform.localScale = new Vector3(3f, 3f, 1f);

                var mat = new Material(Shader.Find("GUI/Text Shader"));
                mat.color = new Color(1f, 1f, 1f, 1f);
                overlay.GetComponent<MeshRenderer>().material = mat;

                overlays[i] = overlay;

                StartCoroutine(FadeOutOverlay(mat, duration));
            }

            yield return new WaitForSeconds(duration);

            for (int i = 0; i < overlays.Length; i++)
            {
                if (overlays[i] != null)
                    Destroy(overlays[i]);
            }
        }

        private IEnumerator FadeOutOverlay(Material mat, float duration)
        {
            float startTime = Time.time;
            while (Time.time - startTime < duration)
            {
                float t = (Time.time - startTime) / duration;
                float alpha = Mathf.Lerp(1f, 0f, t);
                mat.color = new Color(1f, 1f, 1f, alpha);
                yield return null;
            }
        }

        private void SetAnimation(string animName)
        {
            if (animator != null)
            {
                animator.CrossFade("Patrol", 0.2f);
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
            if (Time.time - lastSoundTime > soundInterval && UnityEngine.Random.Range(0f, 1f) < 0.15f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        protected override void Think()
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            SetAnimation("Dead");
            PlaySound(deathSounds);

            if (bodyCollider != null) bodyCollider.enabled = false;
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }
            Destroy(gameObject, 3f);
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        private void MoveNearPlayer(bool isChasing)
        {
            if (player == null) return;

            bool isGP = player.transform.root == GorillaTagger.Instance.transform.root;
            Vector3 baseOffset = !isGP ? player.forward : GorillaTagger.Instance.bodyCollider.transform.forward * 1.2f + Vector3.up * 0.2f;
            Vector3 targetPos = player.position + baseOffset;
            float lerpSpeed = isChasing ? 3.0f : 1.5f;
            float lookSpeed = isChasing ? turnSpeed * 0.8f : turnSpeed * 0.5f;

            Vector3 newPos = Vector3.Lerp(transform.position, targetPos, Time.deltaTime * lerpSpeed);
            transform.position = newPos;

            LookAt(player.position + Vector3.up * 1.5f, lookSpeed);
        }
        private Vector3 patrolDirectionVector = Vector3.forward;

        private Vector3 GetDirectionVector(PatrolDirection dir)
        {
            switch (dir)
            {
                case PatrolDirection.Up: return Vector3.up;
                case PatrolDirection.Down: return Vector3.down;
                case PatrolDirection.Left: return -transform.right;
                case PatrolDirection.Right: return transform.right;
                case PatrolDirection.Forward: return transform.forward;
                case PatrolDirection.Backward: return -transform.forward;
                case PatrolDirection.UpForward: return (Vector3.up + transform.forward).normalized;
                case PatrolDirection.UpBackward: return (Vector3.up - transform.forward).normalized;
                case PatrolDirection.DownForward: return (Vector3.down + transform.forward).normalized;
                case PatrolDirection.DownBackward: return (Vector3.down - transform.forward).normalized;
                case PatrolDirection.LeftUp: return (-transform.right + Vector3.up).normalized;
                case PatrolDirection.RightUp: return (transform.right + Vector3.up).normalized;
                case PatrolDirection.LeftDown: return (-transform.right + Vector3.down).normalized;
                case PatrolDirection.RightDown: return (transform.right + Vector3.down).normalized;
                default: return Vector3.forward;
            }
        }
    }
}
