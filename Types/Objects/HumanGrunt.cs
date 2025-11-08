using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Abstracts;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class HumanGrunt : GNPC
    {
        public float walkSpeed = 2f;
        public float runSpeed = 4f;
        public float turnSpeed = 120f;
        public float detectionRange = 20f;
        public float loseTargetRange = 30f;
        public float shootingRange = 25f;
        public float meleeRange = 2f;

        public float weaponDamage = 15f;
        public float fireRate = 0.15f;
        public int burstCount = 3;
        public float burstDelay = 0.1f;
        public float reloadTime = 2f;
        public int maxAmmo = 36;
        public float grenadeCooldown = 6f;
        public float grenadeDamage = 75f;
        public float grenadeRange = 15f;

        public float squadCoordinationRange = 20f;
        public bool isSquadLeader = false;
        public float suppressionDuration = 3f;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] reloadSounds;
        public AudioClip[] grenadeSounds;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public Transform gunMuzzle;
        public Transform grenadeThrowPoint;
        public ParticleSystem muzzleFlash;
        public LineRenderer laserSight;

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Combat,
            TakingCover,
            Reloading,
            ThrowingGrenade,
            Suppressing,
            MovingToPosition,
            Dead
        }

        private State currentState = State.Idle;
        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 coverPosition;
        private Vector3 patrolTarget;

        private bool hasAmmo = true;
        private int currentAmmo;
        private bool canShoot = true;
        private bool canThrowGrenade = true;
        private bool isInCover = false;
        private bool isReloading = false;
        private bool isSuppressing = false;

        private float lastShootTime;
        private float lastGrenadeTime;
        private float lastSoundTime;
        private float lastBurstTime;
        private int shotsInBurst = 0;
        private float suppressionStartTime;

        private List<HumanGrunt> squad = new List<HumanGrunt>();
        private static List<HumanGrunt> allGrunts = new List<HumanGrunt>();

        // Animation states
        private const string ANIM_IDLE = "idle";

        private const string ANIM_WALK = "walk";
        private const string ANIM_RUN = "run";
        private const string ANIM_CROUCH = "crouch";
        private const string ANIM_CROUCH_FIRE = "crouch_fire";
        private const string ANIM_STAND_FIRE = "stand_fire";
        private const string ANIM_RELOAD = "reload";
        private const string ANIM_THROW_GRENADE = "throw_grenade";
        private const string ANIM_DEATH = "death";

        private static readonly List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 5.0f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.3f;

        protected override void Start()
        {
            maxHealth = 80f;
            isDangerous = true;
            isCombine = false;
            base.Start();

            InitializeComponents();
            currentAmmo = maxAmmo;
            SetRandomPatrolTarget();

            allGrunts.Add(this);
            FindSquadMembers();

            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            if (rb != null)
            {
                rb.mass = 70f;
                rb.drag = 4f;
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

            if (gunMuzzle == null)
                gunMuzzle = FindBone("gun_muzzle") ?? transform;

            if (grenadeThrowPoint == null)
                grenadeThrowPoint = FindBone("hand_R") ?? transform;

            if (muzzleFlash == null && gunMuzzle != null)
                muzzleFlash = gunMuzzle.GetComponent<ParticleSystem>();

            if (laserSight != null)
                laserSight.enabled = false;
        }

        private Transform FindBone(string boneName)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name.ToLower().Contains(boneName.ToLower()))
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
            if (isDead) return;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                DetectTargets();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            UpdateSquadBehavior();
            UpdateState();
            HandleCurrentState();
            UpdateWeaponSystems();
            PlayRandomSounds();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
            {
                sharedPotentialTargets.Add(GlobalGorillaTransform);
            }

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

                if (npc.gameObject.GetComponent<HumanGrunt>() != null) continue;

                if (npc.IsDangerous || npc is HeadcrabAI || npc is BullSquid)
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void DetectTargets()
        {
            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            Vector3 selfPos = transform.position;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distance = Vector3.Distance(selfPos, target.position);
                if (distance > detectionRange) continue;

                if (CanSeeTarget(target) && distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
                }
            }

            if (bestTarget != null && bestTarget != currentTarget)
            {
                currentTarget = bestTarget;
                lastKnownTargetPosition = bestTarget.position;

                if (currentState != State.Combat)
                {
                    ChangeState(State.Alert);
                    PlaySound(alertSounds);
                }
            }
            else if (currentTarget != null)
            {
                float distance = Vector3.Distance(selfPos, currentTarget.position);
                if (distance > loseTargetRange)
                {
                    currentTarget = null;
                    if (currentState == State.Combat || currentState == State.Alert)
                    {
                        ChangeState(State.Patrol);
                    }
                }
                else
                {
                    lastKnownTargetPosition = currentTarget.position;
                }
            }
        }

        private void UpdateSquadBehavior()
        {
            // Update squad list
            squad.RemoveAll(g => g == null || g.isDead);

            if (isSquadLeader && currentTarget != null)
            {
                // Share target information with squad
                foreach (var grunt in squad)
                {
                    if (grunt != this && grunt.currentTarget == null)
                    {
                        grunt.currentTarget = currentTarget;
                        grunt.lastKnownTargetPosition = lastKnownTargetPosition;
                    }
                }
            }
        }

        private void FindSquadMembers()
        {
            squad.Clear();
            foreach (var grunt in allGrunts)
            {
                if (grunt != this && grunt != null && !grunt.isDead)
                {
                    float distance = Vector3.Distance(transform.position, grunt.transform.position);
                    if (distance <= squadCoordinationRange)
                    {
                        squad.Add(grunt);
                    }
                }
            }

            // Determine squad leader (closest to squad center)
            if (squad.Count > 0)
            {
                Vector3 squadCenter = GetSquadCenter();
                float myDistance = Vector3.Distance(transform.position, squadCenter);

                isSquadLeader = true;
                foreach (var grunt in squad)
                {
                    float theirDistance = Vector3.Distance(grunt.transform.position, squadCenter);
                    if (theirDistance < myDistance)
                    {
                        isSquadLeader = false;
                        break;
                    }
                }
            }
        }

        private Vector3 GetSquadCenter()
        {
            Vector3 center = transform.position;
            int count = 1;

            foreach (var grunt in squad)
            {
                if (grunt != null)
                {
                    center += grunt.transform.position;
                    count++;
                }
            }

            return center / count;
        }

        private void UpdateState()
        {
            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        ChangeState(State.Alert);
                    else if (UnityEngine.Random.value < 0.1f && Time.time - lastSoundTime > 5f)
                        ChangeState(State.Patrol);
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        ChangeState(State.Alert);
                    else if (Vector3.Distance(transform.position, patrolTarget) < 2f)
                    {
                        SetRandomPatrolTarget();
                        if (UnityEngine.Random.value < 0.3f)
                            ChangeState(State.Idle);
                    }
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        ChangeState(State.Idle);
                    else if (Time.time - lastSoundTime > 1f)
                        ChangeState(State.Combat);
                    break;

                case State.Combat:
                    if (currentTarget == null)
                        ChangeState(State.Patrol);
                    else if (!hasAmmo && !isReloading)
                        ChangeState(State.Reloading);
                    else if (NeedsCover())
                        ChangeState(State.TakingCover);
                    break;

                case State.TakingCover:
                    if (isInCover && currentTarget != null && hasAmmo)
                        ChangeState(State.Combat);
                    break;

                case State.Reloading:
                    if (!isReloading)
                        ChangeState(State.Combat);
                    break;

                case State.ThrowingGrenade:
                    if (canThrowGrenade)
                        ChangeState(State.Combat);
                    break;
            }
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState) return;

            currentState = newState;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            StopNamedCoroutine("Suppression");
            StopNamedCoroutine("GrenadeAttack");
            StopNamedCoroutine("ReloadWeapon");

            switch (currentState)
            {
                case State.Combat:
                    if (isSquadLeader && UnityEngine.Random.value < 0.3f)
                    {
                        StartNamedCoroutine("Suppression", SuppressionFire());
                    }
                    break;

                case State.ThrowingGrenade:
                    StartNamedCoroutine("GrenadeAttack", ThrowGrenade());
                    break;

                case State.Reloading:
                    StartNamedCoroutine("ReloadWeapon", ReloadSequence());
                    break;

                case State.Patrol:
                    SetRandomPatrolTarget();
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

                case State.Reloading:
                    HandleReloading();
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
            MoveTowards(patrolTarget, walkSpeed);
            LookAt(patrolTarget, turnSpeed);
            PlayAnimation(ANIM_WALK);
        }

        private void HandleAlert()
        {
            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed * 1.5f);
            }
            PlayAnimation(ANIM_IDLE);
        }

        private void HandleCombat()
        {
            if (currentTarget == null) return;

            float distance = Vector3.Distance(transform.position, currentTarget.position);

            if (distance <= meleeRange && !hasAmmo)
            {
                // Melee attack
                PerformMeleeAttack();
            }
            else if (distance <= shootingRange && hasAmmo && CanSeeTarget(currentTarget))
            {
                // Ranged attack
                LookAt(currentTarget.position, turnSpeed * 2f);

                if (canShoot && Time.time - lastShootTime >= fireRate)
                {
                    if (ShouldCrouch())
                    {
                        PlayAnimation(ANIM_CROUCH_FIRE);
                    }
                    else
                    {
                        PlayAnimation(ANIM_STAND_FIRE);
                    }

                    FireWeapon();
                }
            }
            else if (distance > shootingRange)
            {
                // Move closer
                MoveTowards(lastKnownTargetPosition, runSpeed);
                LookAt(lastKnownTargetPosition, turnSpeed);
                PlayAnimation(ANIM_RUN);
            }
            else if (distance <= grenadeRange && canThrowGrenade && !CanSeeTarget(currentTarget))
            {
                // Grenade attack for occluded targets
                ChangeState(State.ThrowingGrenade);
            }
        }

        private void HandleTakingCover()
        {
            if (!isInCover)
            {
                Vector3 cover = FindCoverPosition();
                if (cover != Vector3.zero)
                {
                    MoveTowards(cover, runSpeed);
                    PlayAnimation(ANIM_RUN);

                    if (Vector3.Distance(transform.position, cover) < 1f)
                    {
                        isInCover = true;
                    }
                }
                else
                {
                    ChangeState(State.Combat);
                }
            }
        }

        private void HandleReloading()
        {
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 0.5f);
        }

        private void FireWeapon()
        {
            lastShootTime = Time.time;

            if (shotsInBurst == 0)
                lastBurstTime = Time.time;

            shotsInBurst++;
            currentAmmo--;

            if (currentAmmo <= 0)
                hasAmmo = false;

            PlaySound(attackSounds);

            if (muzzleFlash != null)
                muzzleFlash.Play();

            // Create bullet trajectory
            if (gunMuzzle != null && currentTarget != null)
            {
                Vector3 shootDirection = (currentTarget.position - gunMuzzle.position).normalized;

                // Add some spread
                shootDirection += UnityEngine.Random.insideUnitSphere * 0.05f;

                if (Physics.Raycast(gunMuzzle.position, shootDirection, out RaycastHit hit, shootingRange))
                {
                    if (hit.transform.root == currentTarget.root)
                    {
                        DealDamageToTarget(weaponDamage);
                    }
                    GunshotSystem.CreateBulletHole(hit);
                }
            }

            // Burst fire logic
            if (shotsInBurst >= burstCount || Time.time - lastBurstTime > burstDelay * burstCount)
            {
                shotsInBurst = 0;
                canShoot = false;
                ScheduleTask(() => { canShoot = true; }, 0.3f);
            }
        }

        private void PerformMeleeAttack()
        {
            if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance <= meleeRange)
                {
                    DealDamageToTarget(weaponDamage * 2f);
                    PlaySound(attackSounds);
                }
            }
        }

        private IEnumerator SuppressionFire()
        {
            isSuppressing = true;
            suppressionStartTime = Time.time;

            while (isSuppressing && currentTarget != null && Time.time - suppressionStartTime < suppressionDuration)
            {
                if (hasAmmo && canShoot && CanSeeTarget(currentTarget))
                {
                    FireWeapon();
                    yield return new WaitForSeconds(fireRate * 0.8f);
                }
                else
                {
                    yield return new WaitForSeconds(0.1f);
                }
            }

            isSuppressing = false;
        }

        private IEnumerator ThrowGrenade()
        {
            canThrowGrenade = false;
            lastGrenadeTime = Time.time;

            PlayAnimation(ANIM_THROW_GRENADE);
            PlaySound(grenadeSounds);

            yield return new WaitForSeconds(0.5f);

            if (currentTarget != null && grenadeThrowPoint != null)
            {
                Vector3 throwDirection = CalculateGrenadeTrajectory(lastKnownTargetPosition);

                // Create grenade projectile here
                // This would typically instantiate a grenade prefab with the calculated trajectory
            }

            yield return new WaitForSeconds(grenadeCooldown - 0.5f);
            canThrowGrenade = true;
        }

        private Vector3 CalculateGrenadeTrajectory(Vector3 targetPos)
        {
            Vector3 displacement = targetPos - grenadeThrowPoint.position;
            float distance = displacement.magnitude;

            // Simple ballistic calculation
            float angle = 45f * Mathf.Deg2Rad;
            float velocity = Mathf.Sqrt(distance * Physics.gravity.magnitude / Mathf.Sin(2 * angle));

            Vector3 direction = displacement.normalized;
            direction.y = Mathf.Tan(angle);

            return direction.normalized * velocity;
        }

        private IEnumerator ReloadSequence()
        {
            isReloading = true;
            PlayAnimation(ANIM_RELOAD);
            PlaySound(reloadSounds);

            yield return new WaitForSeconds(reloadTime);

            currentAmmo = maxAmmo;
            hasAmmo = true;
            isReloading = false;
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null) return false;

            Vector3 directionToTarget = target.position - transform.position;
            return !Physics.Raycast(transform.position + Vector3.up, directionToTarget.normalized,
                                  directionToTarget.magnitude - 0.5f, groundLayer);
        }

        private bool ShouldCrouch()
        {
            return currentHealth < maxHealth * 0.5f || UnityEngine.Random.value < 0.4f;
        }

        private bool NeedsCover()
        {
            return currentHealth < maxHealth * 0.3f && !isInCover;
        }

        private Vector3 FindCoverPosition()
        {
            // Simple cover finding - move away from target
            if (currentTarget != null)
            {
                Vector3 awayFromTarget = (transform.position - currentTarget.position).normalized;
                return transform.position + awayFromTarget * 5f;
            }
            return Vector3.zero;
        }

        private void UpdateWeaponSystems()
        {
            // Update laser sight
            if (laserSight != null && currentTarget != null && currentState == State.Combat)
            {
                laserSight.enabled = true;
                laserSight.SetPosition(0, gunMuzzle.position);

                Vector3 targetDir = (currentTarget.position - gunMuzzle.position).normalized;
                laserSight.SetPosition(1, gunMuzzle.position + targetDir * shootingRange);
            }
            else if (laserSight != null)
            {
                laserSight.enabled = false;
            }
        }

        private void MoveTowards(Vector3 targetPosition, float speed)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            direction.y = 0;

            if (rb != null)
            {
                Vector3 targetVelocity = direction * speed;
                targetVelocity.y = rb.velocity.y;
                rb.velocity = targetVelocity;
            }
        }

        private void SetRandomPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 10f;
            patrolTarget = transform.position + new Vector3(randomOffset.x, 0, randomOffset.y);
        }

        private void PlayAnimation(string animationName)
        {
            if (animator != null)
            {
                animator.CrossFade(animationName, 0.2f);
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips != null && clips.Length > 0 && audioSource != null)
            {
                AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
                if (clip != null)
                {
                    audioSource.PlayOneShot(clip);
                    lastSoundTime = Time.time;
                }
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 8f && UnityEngine.Random.value < 0.1f)
            {
                if (currentState == State.Idle || currentState == State.Patrol)
                {
                    PlaySound(idleSounds);
                }
            }
        }

        private void DealDamageToTarget(float damage)
        {
            if (currentTarget == null) return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage);
            }
            else if (currentTarget.GetComponent<GNPC>() != null)
            {
                var npc = currentTarget.GetComponent<GNPC>();
                npc.TakeDamage(damage);
            }
        }

        public override void TakeDamage(float damage)
        {
            PlaySound(painSounds);

            // Become more aggressive when damaged
            if (currentState != State.Combat && currentTarget != null)
            {
                ChangeState(State.Combat);
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            isInCover = false; // No longer in safe cover if taking damage
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnimation(ANIM_DEATH);
            PlaySound(deathSounds);

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            // Drop weapon
            if (gunMuzzle != null && UnityEngine.Random.value < 0.7f)
            {
                // This would typically instantiate a weapon pickup
            }

            StopAllCoroutines();
            Destroy(gameObject, 5f);
        }

        protected override void OnDestroy()
        {
            allGrunts.Remove(this);
            base.OnDestroy();
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}