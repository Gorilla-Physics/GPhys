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
using GPhys;
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Objects;
using GPhys.Types.Objects.RaceX;
using GPhys.Types.Objects.RaceX.PitFamily;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Objects.RaceX.PitFamily
{
    public class Pitdrone : GNPC
    {
        public override string NpcClass => "Race-X";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Chasing,
            MeleeAttack,
            RangedAttack,
            TakingCover,
            Reloading,
            Dead,
        }

        public class PitSkinnedMeshRendererManager
        {
            public Pitdrone owner;

            public class PitSpikeOrigin
            {
                public Transform spikeOrigin;
                public int spikeIndex;

                public PitSpikeOrigin(Transform origin, int spikeIndex)
                {
                    spikeOrigin = origin;
                    this.spikeIndex = spikeIndex;
                }
            }

            // there is a renderer for each spike amount, max is 6
            // the order is flipped, "pit_drone_horns01" (go name) is 6 spikes, "pit_drone_horns06" is 1 spike
            public class PitSkinnedMeshRenderer
            {
                public SkinnedMeshRenderer skinnedMeshRenderer;
                public int spikeAmount;

                public PitSkinnedMeshRenderer(SkinnedMeshRenderer renderer, int spikeAmount)
                {
                    skinnedMeshRenderer = renderer;
                    this.spikeAmount = spikeAmount;
                }
            }

            public List<PitSkinnedMeshRenderer> skinnedMeshRenderers = new List<PitSkinnedMeshRenderer>();
            public List<PitSpikeOrigin> spikeOrigins = new List<PitSpikeOrigin>();

            public void AddSkinnedMeshRenderer(SkinnedMeshRenderer renderer, int spikeAmount) => skinnedMeshRenderers.Add(new PitSkinnedMeshRenderer(renderer, spikeAmount));

            public void Clear() => skinnedMeshRenderers.Clear();

            public void FindSpikes(Transform spikeParent)
            {
                skinnedMeshRenderers.Clear();
                for (int i = 1; i <= 6; i++)
                {
                    string goName = $"pit_drone_horns0{i}";
                    var spikeObj = owner.FindBone(goName, spikeParent);
                    if (spikeObj != null)
                    {
                        var renderer = spikeObj.GetComponent<SkinnedMeshRenderer>();
                        if (renderer != null)
                        {
                            int spikeAmount = 7 - i; // reverse order
                            AddSkinnedMeshRenderer(renderer, spikeAmount);
                            renderer.enabled = false; // disable all at start
                        }
                    }
                }
                // find corrosponding spike origin, simply known as "spike*", these are not reversed.

                for (int i = 1; i <= 6; i++)
                {
                    // so for the
                    string goName = $"spike{i}";
                    var spikeObj = owner.FindBone(goName, spikeParent);
                    if (spikeObj != null)
                    {
                        // create a spike origin
                        var spikeOrigin = new PitSpikeOrigin(spikeObj, i);
                        spikeOrigins.Add(spikeOrigin);
                    }
                }

                ShowSpikes(6); // show all at start
            }

            public void ShowSpikes(int currentSpikes)
            {
                if (currentSpikes > 6)
                {
                    Debug.LogWarning($"[PitSkinnedMeshRendererManager] ShowSpikes called with invalid spike amount: {currentSpikes}");
                    return;
                }

                if (currentSpikes > 0) // not worth checking for 0 spikes
                {
                    var renderer = skinnedMeshRenderers.FirstOrDefault(skinnedMeshRenderer => skinnedMeshRenderer.spikeAmount == currentSpikes);
                    if (renderer != null)
                    {
                        renderer.skinnedMeshRenderer.enabled = true;
                    }
                }

                // disable all others
                for (int i = 0; i < skinnedMeshRenderers.Count; i++) // for loop to avoid Linq overhead
                {
                    var smr = skinnedMeshRenderers[i];
                    if (smr.spikeAmount != currentSpikes)
                    {
                        smr.skinnedMeshRenderer.enabled = false;
                    }
                }
            }

            public PitSkinnedMeshRendererManager(Pitdrone owner)
            {
                this.owner = owner;
            }
        }

        public PitSkinnedMeshRendererManager psmrm_manager;

        private State currentState = State.Idle;
        private State previousState;

        public float walkSpeed = 2f;
        public float runSpeed = 5f;
        public float turnSpeed = 120f;
        public float detectionRange = 18f;
        public float loseTargetRange = 25f;

        public float meleeRange = 2.5f;
        public float meleeDamage = 15f;
        public float meleeAttackCooldown = 1.5f;

        public float rangedAttackRange = 25f;
        public float rangedAttackMinRange = 3f;
        public float rangedAttackDamage = 25f;
        public float rangedAttackCooldown = 2f;
        public int maxSpikes = 6;
        public int currentSpikes = 6;

        public float coverSearchDistance = 15f;
        public float reloadTime = 3f;

        public AudioClip[] idleSounds;
        public AudioClip[] combatIdleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] meleeAttackSounds;
        public AudioClip[] rangedAttackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] footstepSounds;
        public AudioClip eatSound;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public static GameObject spikeProjectilePrefab;
        public ParticleSystem spikeSpawnEffect;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private Vector3 coverPosition;

        private float lastMeleeTime = -100f;
        private float lastRangedTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float patrolChangeInterval = 6f;
        private float takingCoverUntil = 0f;

        private bool isAttacking = false;
        private bool isReloading = false;
        private bool isTakingCover = false;

        private const string ANIM_IDLE = "idle";
        private const string ANIM_WALK = "walk";
        private const string ANIM_RUN = "run";
        private const string ANIM_MELEE1 = "melee1";
        private const string ANIM_MELEE2 = "melee2";
        private const string ANIM_RANGED = "ranged";
        private const string ANIM_RELOAD = "reload";
        private const string ANIM_FLINCH = "flinch";
        private const string ANIM_DEATH = "death";

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float meleeRangeSqr;
        private float rangedAttackRangeSqr;
        private float rangedAttackMinRangeSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 1.5f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;

        protected override void Start()
        {
            maxHealth = 80f;
            base.Start();

            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            meleeRangeSqr = meleeRange * meleeRange;
            rangedAttackRangeSqr = rangedAttackRange * rangedAttackRange;
            rangedAttackMinRangeSqr = rangedAttackMinRange * rangedAttackMinRange;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();

            psmrm_manager = new PitSkinnedMeshRendererManager(this);
            psmrm_manager.FindSpikes(transform);
            psmrm_manager.ShowSpikes(currentSpikes);

            SetRandomPatrolTarget();
            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            spikeSpawnEffect = FindBone("GoopSpray").GetComponent<ParticleSystem>();

            if (rb != null)
            {
                rb.mass = 120f;
                rb.drag = 2f;
                rb.angularDrag = 5f;
                rb.freezeRotation = true;
            }

            RagdollCounterpart = Plugin.Instance.PitdroneCounterpart;
            CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = gameobject;
                Rigidbody baseRB = FindBone("Bip01 Pelvis", obj.transform)?.GetComponent<Rigidbody>();
                baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                FindBone("pit_drone_reference").gameObject.SetActive(false); // Disable original model

                // enable the spike renderers for the ragdoll
                psmrm_manager.Clear();
                psmrm_manager.FindSpikes(obj.transform);
                psmrm_manager.ShowSpikes(currentSpikes);

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());

                Destroy(gameObject.GetComponent<Rigidbody>());
                Destroy(gameObject.GetComponent<CapsuleCollider>());
            };
        }

        private static List<Transform> boneSearchList = new List<Transform>(32);

        private Transform FindBone(string name, Transform targ = null)
        {
            boneSearchList.Clear();
            boneSearchList.Add(targ == null ? transform : targ);

            while (boneSearchList.Count > 0)
            {
                var current = boneSearchList[boneSearchList.Count - 1];
                boneSearchList.RemoveAt(boneSearchList.Count - 1);
                if (current.name == name)
                    return current;

                for (int i = 0, count = current.childCount; i < count; i++)
                {
                    boneSearchList.Add(current.GetChild(i));
                }
            }
            return null;
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                DetectTargets();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            UpdateState();
            HandleCurrentState();
            PlayRandomSounds();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval)
                return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
            {
                sharedPotentialTargets.Add(GlobalGorillaTransform);
            }

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                var npcs = Plugin.EmulateFindGNPC();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead)
                    continue;

                if (npc.gameObject.GetComponent<Pitdrone>() != null)
                    continue;

                sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void DetectTargets()
        {
            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distSqr = (transform.position - target.position).sqrMagnitude;
                if (distSqr <= detectRangeSqr && distSqr < closestDistance)
                {
                    if (CanSeeTarget(target))
                    {
                        closestDistance = distSqr;
                        bestTarget = target;
                    }
                }
            }

            if (bestTarget != null)
            {
                if (currentTarget != bestTarget)
                {
                    currentTarget = bestTarget;
                    lastKnownTargetPosition = bestTarget.position;

                    if (currentState == State.Idle || currentState == State.Patrol)
                    {
                        ChangeState(State.Alert);
                        PlaySound(alertSounds);
                    }
                }
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                    if (currentState == State.Chasing)
                    {
                        ChangeState(State.Patrol);
                    }
                }
            }
        }

        private void UpdateState()
        {
            if (isDead)
                return;

            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > patrolChangeInterval && UnityEngine.Random.value < 0.4f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > patrolChangeInterval && UnityEngine.Random.value < 0.3f)
                        newState = State.Idle;
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Idle;
                    else if (timeSinceStateChange > 1f)
                        newState = State.Chasing;
                    break;

                case State.Chasing:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;

                        if (distSqr <= meleeRangeSqr && Time.time - lastMeleeTime >= meleeAttackCooldown)
                        {
                            newState = State.MeleeAttack;
                        }
                        else if (distSqr >= rangedAttackMinRangeSqr && distSqr <= rangedAttackRangeSqr
                                && Time.time - lastRangedTime >= rangedAttackCooldown
                                && currentSpikes > 0)
                        {
                            newState = State.RangedAttack;
                        }
                        else if (currentSpikes <= 0 && !isTakingCover)
                        {
                            newState = State.TakingCover;
                        }
                    }
                    break;

                case State.MeleeAttack:
                case State.RangedAttack:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Chasing : State.Patrol;
                    break;

                case State.TakingCover:
                    if (Time.time > takingCoverUntil && !isReloading)
                        newState = State.Reloading;
                    break;

                case State.Reloading:
                    if (!isReloading)
                        newState = currentTarget != null ? State.Chasing : State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("RangedAttack");
            StopNamedCoroutine("TakeCover");
            StopNamedCoroutine("Reload");

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.MeleeAttack:
                    StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
                    break;

                case State.RangedAttack:
                    StartNamedCoroutine("RangedAttack", PerformRangedAttack());
                    break;

                case State.TakingCover:
                    StartNamedCoroutine("TakeCover", TakeCover());
                    break;

                case State.Reloading:
                    StartNamedCoroutine("Reload", PerformReload());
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

                case State.Chasing:
                    HandleChasing();
                    break;

                case State.TakingCover:
                    HandleTakingCover();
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
            if (Vector3.Distance(transform.position, patrolTarget) < 2f)
            {
                SetRandomPatrolTarget();
            }

            MoveTowards(patrolTarget, walkSpeed);
            LookAt(patrolTarget, turnSpeed);
            PlayAnimation(ANIM_WALK);
            PlayMovementSounds();
        }

        private void HandleAlert()
        {
            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
                PlayAnimation(ANIM_IDLE);
            }
        }

        private void HandleChasing()
        {
            if (currentTarget == null)
                return;

            Vector3 targetPos = currentTarget.position;
            lastKnownTargetPosition = targetPos;

            MoveTowards(targetPos, runSpeed);
            LookAt(targetPos, turnSpeed);
            PlayAnimation(ANIM_RUN);
            PlayMovementSounds();
        }

        private void HandleTakingCover()
        {
            if (isTakingCover && Vector3.Distance(transform.position, coverPosition) > 1f)
            {
                MoveTowards(coverPosition, runSpeed);
                LookAt(coverPosition, turnSpeed);
                PlayAnimation(ANIM_RUN);
            }
            else if (rb != null)
            {
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
                PlayAnimation(ANIM_IDLE);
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
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 12f;
            patrolTarget = transform.position + new Vector3(randomOffset.x, 0, randomOffset.y);
        }

        private bool FindCoverPosition()
        {
            if (currentTarget == null)
                return false;

            Vector3 directionFromEnemy = (transform.position - currentTarget.position).normalized;

            // Try to find cover in the opposite direction from the enemy
            for (int attempts = 0; attempts < 8; attempts++)
            {
                float angle = attempts * 45f;
                Vector3 searchDir = Quaternion.Euler(0, angle, 0) * directionFromEnemy;
                Vector3 potentialCover = transform.position + searchDir * coverSearchDistance;

                // Simple check - if we can't see the enemy from the cover position, it's good
                if (!Physics.Raycast(potentialCover, (currentTarget.position - potentialCover).normalized,
                    Vector3.Distance(potentialCover, currentTarget.position), groundLayer))
                {
                    coverPosition = potentialCover;
                    return true;
                }
            }

            // Fallback: just move away from enemy
            coverPosition = transform.position + directionFromEnemy * coverSearchDistance;
            return true;
        }

        private IEnumerator TakeCover()
        {
            isTakingCover = true;

            if (FindCoverPosition())
            {
                float timeToReachCover = Vector3.Distance(transform.position, coverPosition) / runSpeed;
                takingCoverUntil = Time.time + timeToReachCover + 0.5f;
            }
            else
            {
                takingCoverUntil = Time.time + 2f;
            }

            while (Time.time < takingCoverUntil)
            {
                yield return null;
            }

            isTakingCover = false;
        }

        private IEnumerator PerformReload()
        {
            isReloading = true;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            PlayAnimation(ANIM_RELOAD);

            yield return new WaitForSeconds(reloadTime);

            psmrm_manager.ShowSpikes(maxSpikes);
            currentSpikes = maxSpikes;
            isReloading = false;
        }

        private IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;
            lastMeleeTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            string attackAnim = UnityEngine.Random.value < 0.5f ? ANIM_MELEE1 : ANIM_MELEE2;
            PlayAnimation(attackAnim);
            PlaySound(meleeAttackSounds);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            yield return new WaitForSeconds(0.4f);

            if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance <= meleeRange)
                {
                    DealMeleeDamage();
                }
            }

            yield return new WaitForSeconds(0.8f);

            isAttacking = false;
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private IEnumerator PerformRangedAttack()
        {
            isAttacking = true;
            lastRangedTime = Time.time;

            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);

            PlayAnimation(ANIM_RANGED);
            PlaySound(rangedAttackSounds);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            yield return new WaitForSeconds(0.3f);

            FireSpike();

            yield return new WaitForSeconds(1f);

            isAttacking = false;
        }

        private void FireSpike()
        {
            if (spikeProjectilePrefab == null || currentTarget == null || currentSpikes <= 0)
                return;

            Vector3 spikeStart = psmrm_manager.spikeOrigins[currentSpikes - 1].spikeOrigin.position;
            Vector3 targetPos = currentTarget.position;

            // Calculate the required velocity to hit the target
            Vector3 displacement = targetPos - spikeStart;
            float gravity = Mathf.Abs(Physics.gravity.y);
            float timeToHit = Mathf.Max(0.1f, displacement.magnitude / 30f); // initial estimate based on distance

            Vector3 velocity = displacement / timeToHit - 0.5f * Physics.gravity * timeToHit;

            GameObject spike = Instantiate(spikeProjectilePrefab, spikeStart, Quaternion.LookRotation(velocity.normalized));
            PitdroneSpike ike = spike.AddComponent<PitdroneSpike>();

            var spikeRb = spike.GetComponent<Rigidbody>();
            if (spikeRb != null)
            {
                spikeRb.velocity = velocity;
            }

            if (spikeSpawnEffect != null)
            {
                spikeSpawnEffect.transform.position = spikeStart;
                spikeSpawnEffect.Play();
            }

            psmrm_manager.ShowSpikes(currentSpikes - 1);

            currentSpikes--;
            Destroy(spike, 8f);
        }

        private void DealMeleeDamage()
        {
            if (currentTarget == null)
                return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(meleeDamage, GTHealth.DamageType.Slash, "Pitdrone");

                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                knockback.y = 0.5f;
                GTHealth.Instance.DoLaunch(knockback * 8f);
            }
            else if (currentTarget.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(meleeDamage, "Pitdrone");
            }

            BloodSystem.SplashBlood(currentTarget.position);
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null)
                return false;

            Vector3 directionToTarget = (target.position - transform.position).normalized;
            float distance = Vector3.Distance(transform.position, target.position);

            return !Physics.Raycast(transform.position + Vector3.up * 0.5f, directionToTarget, distance, groundLayer);
        }

        public string currentAnimation = "";

        private void PlayAnimation(string animationName)
        {
            if (currentAnimation == animationName)
                return;
            if (animator != null && !string.IsNullOrEmpty(animationName))
            {
                animator.CrossFade(animationName, 0.2f);
                currentAnimation = animationName;
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                audioSource.PlayOneShot(clip);
        }

        private void PlayMovementSounds()
        {
            if (Time.time - lastSoundTime > 0.6f && rb != null && rb.velocity.magnitude > 1f)
            {
                if (UnityEngine.Random.value < 0.4f)
                {
                    PlaySound(footstepSounds);
                    lastSoundTime = Time.time;
                }
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 8f && UnityEngine.Random.value < 0.15f)
            {
                if (currentTarget != null)
                    PlaySound(combatIdleSounds);
                else
                    PlaySound(idleSounds);

                lastSoundTime = Time.time;
            }
        }

        private Transform FindBoneTransform(string boneName)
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

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void TakeDamage(float damage)
        {
            PlaySound(painSounds);

            if (UnityEngine.Random.value < 0.3f && currentState != State.MeleeAttack && currentState != State.RangedAttack)
            {
                PlayAnimation(ANIM_FLINCH);
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
            // Override for custom damage reactions if needed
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

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("RangedAttack");
            StopNamedCoroutine("TakeCover");
            StopNamedCoroutine("Reload");

            Destroy(gameObject, 5f);
        }

        public class PitdroneSpike : MonoBehaviour
        {
            public float damage = 25f;
            public float lifetime = 8f;
            private float spawnTime;
            private Rigidbody rb;

            private void Start()
            {
                spawnTime = Time.time;
                rb = GetComponent<Rigidbody>();
            }

            private void Update()
            {
                if (Time.time - spawnTime > lifetime)
                {
                    Destroy(gameObject);
                }
            }

            private void OnCollisionEnter(Collision collision)
            {
                var hitTransform = collision.transform;
                if (hitTransform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(damage, GTHealth.DamageType.Bullet, "Pitdrone");
                }
                else if (hitTransform.TryGetComponent(out GNPC npc))
                {
                    npc.TakeDamage(damage, "Pitdrone");
                }
                Destroy(gameObject);
            }
        }

        // Properties for external access
        public bool HasSpikes => currentSpikes > 0;

        public int SpikeCount => currentSpikes;
        public bool IsReloading => isReloading;
        public bool IsTakingCover => isTakingCover;
    }
}
