using System;
using System.Collections;
using System.Collections.Generic;
using GorillaLocomotion;
using GPhys.Types.Abstracts;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    /// <summary>
    /// Name: Gonarch - Large, tank-like alien boss enemy ("Big Momma").
    /// </summary>
    public class Gonarch : GNPC
    {
        private const int AE_STEP1 = 1;
        private const int AE_STEP2 = 2;
        private const int AE_STEP3 = 3;
        private const int AE_STEP4 = 4;
        private const int AE_SACK = 5;
        private const int AE_DEATHSOUND = 6;
        private const int AE_MELEE_ATTACKBR = 8;
        private const int AE_MELEE_ATTACKBL = 9;
        private const int AE_MELEE_ATTACK1 = 10;
        private const int AE_MORTAR_ATTACK1 = 11;
        private const int AE_LAY_CRAB = 12;
        private const int AE_JUMP_FORWARD = 13;
        private const int AE_SCREAM = 14;
        private const int AE_PAIN_SOUND = 15;
        private const int AE_ATTACK_SOUND = 16;
        private const int AE_BIRTH_SOUND = 17;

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
            Dead,
        }

        private State currentState = State.Intro;
        private State previousState;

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
        public int maxChildren = 20;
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

        public string idleAnimString = "gonarch_reference_skeleton_idle";
        public string walkAnimString = "gonarchfattywalk";
        public string runAnimString = "Run";
        public string attackAnimString = "gonarch_reference_skeleton_SACK_WHACK_ATTACK";
        public string mortarAnimString = "gonarch_reference_skeleton_MortarSpit";
        public string layCrabAnimString = "gonarch_reference_skeleton_BebcrabSpawn";
        public string painAnimString = "gonarch_reference_skeleton_PhysHit_FL";
        public string deathAnimString = "gonarch_reference_skeleton_death";
        public string MeleStab1String = "gonarch_reference_skeleton_MeleeStab1";
        public string MeleStab2String = "gonarch_reference_skeleton_MeleeStab2";
        public string introAnimString = "gonarch_reference_skeleton_Intro 1";

        public AudioClip introClip;

        public string currentAnimation = string.Empty;

        public List<HeadcrabAI> childrenGonarch = new List<HeadcrabAI>();
        public bool finishedPlayingIntroAnimation = false;

        #region Campaign Variables
        public enum CampaignState
        {
            None,
            Phase1,
            Phase2,
            Phase3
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
        public CampaignState campaignState = CampaignState.None;
        public List<GonarchPatrolNode> patrolNodes = new List<GonarchPatrolNode>();
        #endregion

        protected override void Start()
        {
            maxHealth = 15000f;
            base.Start();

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

            if (GorillaTagger.Instance != null)
                playerTransform = GorillaTagger.Instance.transform;

            PlayAnim(introAnimString);
            finishedPlayingIntroAnimation = false;
            SuspenseManager.PlaySuspense(2);
            StartCoroutine(WaitAndInvoke(() => { finishedPlayingIntroAnimation = true; }, 10f));
            StartCoroutine(WaitAndInvoke(() => { MusicPlayer.PlayMusic(2, true); }, 7f));
            StartCoroutine(WaitAndInvoke(() => { SuspenseManager.PlaySuspense(4); }, 4f));
            SetRandomPatrolTarget();

            if (introClip != null && audioSource != null)
                audioSource.PlayOneShot(introClip);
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

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            AntiStuck();
        }

        public void AntiStuck()
        {
            // Only check if Gonarch is moving (playing walk or run animation) and velocity is low
            bool isMovingAnim = currentAnimation == walkAnimString || currentAnimation == runAnimString;
            if (rb == null || rb.linearVelocity.magnitude >= 3f || !isMovingAnim)
                return;

            // Directions to check: forward, backward, left, right
            Vector3[] directions = new Vector3[]
            {
                transform.forward,
                -transform.forward,
                transform.right,
                -transform.right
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
            if (currentState == State.Intro)
                return;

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

            switch (currentState)
            {
                case State.Intro:
                    if (finishedPlayingIntroAnimation)
                        ChangeState(State.Idle);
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
                    if (playerTransform == null || dist > 35f)
                    {
                        ChangeState(State.Patrol);
                    }
                    else if (dist < attackRange)
                    {
                        ChangeState(State.Attack);
                    }
                    else if (
                        Time.time - lastLayCrabTime > layCrabCooldown
                        && crabCount < maxChildren
                        && UnityEngine.Random.value < 0.4f
                    )
                    {
                        ChangeState(State.LayCrab);
                    }
                    else if (
                        dist < mortarRange
                        && Time.time - lastMortarTime > mortarCooldown
                        && UnityEngine.Random.value < 0.6f
                    )
                    {
                        ChangeState(State.MortarAttack);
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
            }
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;
            previousState = currentState;
            currentState = newState;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Intro:
                    break;
                case State.Patrol:
                    SetRandomPatrolTarget();
                    break;
                case State.Hunt:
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
                case State.Dead:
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
            }
        }
        private void HandleIdle()
        {
            if (rb != null)
                rb.linearVelocity = Vector3.zero;
            PlayAnim(idleAnimString);
        }

        private void HandlePatrol()
        {
            if (rb == null)
                return;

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

            if (rb != null)
            {
                Vector3 horizontalVelocity = new Vector3(
                    dir.x * runSpeed,
                    rb.linearVelocity.y,
                    dir.z * runSpeed
                );
                rb.linearVelocity = horizontalVelocity;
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
            Vector2 rand = UnityEngine.Random.insideUnitCircle.normalized * 15f;
            patrolTarget = transform.position + new Vector3(rand.x, 0, rand.y);
        }

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                if (currentAnimation == animName)
                    return;

                if (animName == introAnimString)
                {
                    // play intro anim without crossfade, so it doesnt look like it fades into the ground
                    animator.Play(animName);
                }
                else
                {
                    animator.CrossFade(animName, 0.2f);
                }
                currentAnimation = animName;
            }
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
            Hit2 // like 40% chance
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
                GTHealth.Instance.Damage(damage);
                PlaySound(attackHitSounds);

                Vector3 knockbackDir = (playerTransform.position - transform.position).normalized;
                // add specialLaunchDirectionMult to knockbackDir
                knockbackDir += specialLaunchDirectionMult;
                GTPlayer.Instance.DoLaunch(knockbackDir * knockbackForce);
            }
            yield return new WaitForSeconds(delayBeforeCanHitAgain);
            isAttacking = false;
            ChangeState(State.Hunt);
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
            yield return new WaitForSeconds(1.5f);
            isMortaring = false;
            ChangeState(State.Hunt);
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
                    if (Random.Range(0,5) == Random.Range(0,5))
                    {
                        Vector3 randomDir = (playerTransform.position - mortarSpawnPoint.position).normalized;
                        randomDir += new Vector3(
                            UnityEngine.Random.Range(-1f, 1f),
                            UnityEngine.Random.Range(0f, 1f),
                            UnityEngine.Random.Range(-1f, 1f)
                        );
                        mortarRb.AddForce(randomDir.normalized * 15f + Vector3.up * 10f, ForceMode.VelocityChange);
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
                HeadcrabAI crab = (HeadcrabAI)Plugin.Instance.SpawnHeadcrab(
                    spawnPoint.position,
                    Quaternion.identity,
                    HeadcrabType.Baby
                );
                crab.onDeathOrDestroyed += () => { crabCount--; childrenGonarch.Remove(crab); Scream();  };
                childrenGonarch.Add(crab);
                crabCount++;
            }
            lastLayCrabTime = Time.time;
            yield return new WaitForSeconds(1.2f);
            isLayingCrab = false;
            ChangeState(State.Hunt);
        }

        // when a baby headcrab dies, the mother gonarch screams in mourning
        public void Scream()
        {
            PlaySound(alertSounds);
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
            if (gravity < 0.1f) gravity = 9.81f; // Fallback gravity

            float sqrtTerm1 = Mathf.Sqrt(2 * arcHeight / gravity);
            float sqrtTerm2 = Mathf.Sqrt(2 * Mathf.Max(y - arcHeight, 0.1f) / gravity);

            float t = sqrtTerm1 + sqrtTerm2;

            // Prevent division by very small numbers
            if (t < 0.1f) t = 0.5f;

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

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim(deathAnimString);
            PlaySound(deathSounds);
            if (rb != null)
                rb.isKinematic = true;
            if (bodyCollider != null)
                bodyCollider.enabled = false;
            MusicPlayer.StopMusic();
            Destroy(gameObject, 8f);
        }

        protected override void OnDestroy()
        {
            MusicPlayer.StopMusic();
            base.OnDestroy();
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(painSounds);
            if (currentState != State.Damaged && UnityEngine.Random.value < 0.3f)
                ChangeState(State.Damaged);
        }
        private void HandleIntro()
        {
            if (rb != null)
                rb.linearVelocity = Vector3.zero;
        }

        public class GonarchMortar : MonoBehaviour
        {
            private AudioSource audioSource;
            public GameObject explosionEffectPrefab;
            public float explosionRadius = 4f;
            public float explosionForce = 700f;
            public float damage = 25f;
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

                if(collision.gameObject.GetComponent<Gonarch>() != null)
                    return; // don't explode on the gonarch itself, that would be silly

                if (collision.gameObject.GetComponent<GonarchMortar>())
                    return;

                Explode();
            }
            private void Explode()
            {
                if (audioSource != null)
                    audioSource.Play();

                GameObject boom = Instantiate(Plugin.Instance.mortarBoomPrefab, transform.position, Quaternion.identity);
                boom.GetComponentInChildren<ParticleSystem>().Play();
                Collider[] colliders = Physics.OverlapSphere(transform.position, explosionRadius);
                int colliderCount = colliders.Length;
                for (int i = 0; i < colliderCount; i++)
                {
                    Collider hit = colliders[i];
                    Rigidbody rb = hit.attachedRigidbody;
                    if (hit.transform.root == GorillaTagger.Instance.transform.root)
                        GTHealth.Instance.Damage(damage);
                }
                float distance = Vector3.Distance(GNPC.GlobalGorillaTransform.position, transform.position);
                if (distance < explosionRadius)
                {
                    float scaledDamage = damage / Mathf.Max(distance, 0.01f); // prevent divide by zero
                    GTHealth.Instance.Damage(scaledDamage);
                }
                this.gameObject.transform.GetChild(0).gameObject.SetActive(false);
                Destroy(gameObject, 5f);
                hasExploded = true;
            }
        }

        public class GonarchFoot : MonoBehaviour
        {
            public Gonarch gonarch;
            private AudioSource audioSource;

            private void Init()
            {
                audioSource = gonarch.audioSource;

            }
            public void Footstep()
            {
                if (gonarch != null && gonarch.footstepSounds != null && gonarch.footstepSounds.Length > 0)
                {
                    AudioClip clip = gonarch.footstepSounds[UnityEngine.Random.Range(0, gonarch.footstepSounds.Length)];
                    if (clip != null && audioSource != null)
                        audioSource.PlayOneShot(clip);
                }
            }
        }
    }
}
