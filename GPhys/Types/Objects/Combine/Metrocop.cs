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
using GPhys.Abstracts;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public enum MetrocopType
    {
        Normal,      
        Simple,       
    }

    public class Metrocop : GNPC
    {
        public override string NpcClass => "Combine";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Chasing,
            Combat,
            Dead,
        }

        private State currentState = State.Idle;
        private State previousState = State.Idle;

        public MetrocopType metrocopType = MetrocopType.Normal;

        public float walkSpeed = 2.5f; // Increased for better movement
        public float runSpeed = 4.2f;  // Increased for better movement
        public float turnSpeed = 900f; // Increased for snappier turning

        public float detectRange = 22f;
        public float loseTargetRange = 35f;
        public float attackRange = 20f;
        public float meleeRange = 1.6f;

        public float shootCooldown = 0.06f; // Much faster shooting
        public float meleeDamage = 18f;
        public int maxWarnings = 3;

        public AudioSource audioSource;

        public Animator animator;
        public Collider bodyCollider;

        private NPCPistol pistol;
        private bool weaponDrawn = false;
        private bool canShoot = true;

        private NavMeshAgent navAgent;
        private bool usingNavAgent = false;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPos;
        private Vector3 patrolTarget;
        private float lastStateChangeTime;
        private float patrolChangeInterval = 6f;
        private float lastIdleSoundTime = -100f;
        private int warningCount = 0;
        private bool isMeleeAttacking = false;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        public string animIdle = "WalkAnimator";
        public string animWalk = "WalkAnimator";
        public string animRun = "RunAnimator";
      //  public string animAlert = "cop_idle_angry";
       // public string animDrawPistol = "cop_draw_pistol";
        public string animShoot = "shot";
        //public string animMelee = "cop_melee_swing";
      // public string animDeath = "cop_death";

        public BaseAnimating baseAnimator;

        private string currentAnim = "";

        private static readonly List<Transform> boneSearchList = new List<Transform>(32);

        private float lastSentenceTime = -100f;
        private string lastSentencePlayed = "";
        private float sentenceCooldown = 1.2f; // Minimum time between any two sentences

        private Dictionary<string, float> sentenceLastPlayed = new Dictionary<string, float>();

        protected override void Start()
        {
            isCombine = true;
            isDangerous = true;
            maxHealth = metrocopType == MetrocopType.Simple ? 26f : 50f;

            base.Start();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

            baseAnimator = GetComponentInChildren<BaseAnimating>();
            if (baseAnimator == null)
            {
                baseAnimator = gameObject.AddComponent<BaseAnimating>();
                baseAnimator.animator = GetComponentInChildren<Animator>();
            }
            bodyCollider = GetComponent<Collider>();

            // --- NavMeshAgent is now on this GameObject ---
            navAgent = GetComponent<NavMeshAgent>();
            if (navAgent == null)
                navAgent = gameObject.AddComponent<NavMeshAgent>();
            navAgent.agentTypeID = 0;
            navAgent.height = 1.14f;
            navAgent.radius = 0.21f;
            navAgent.speed = walkSpeed;
            navAgent.angularSpeed = 0f;
            navAgent.acceleration = 32f;
            navAgent.stoppingDistance = 0.4f;
            navAgent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
            navAgent.autoBraking = true;
            navAgent.autoRepath = true;
            navAgent.updateRotation = true;
            navAgent.updateUpAxis = true;

            Transform pistolParent = FindBone("PistolAttachment") ?? transform;
            pistol = Plugin.Instance.SpawnNPCPistol(pistolParent, this);
            if (pistol != null)
            {
                pistol.damage = 8f;
                pistol.maxRange = attackRange;
                pistol.fireCooldown = 0.35f; // Set to 0.35s for 0.3-0.4s fire rate
                pistol.gameObject.SetActive(false);    
            }

            if (baseAnimator != null && navAgent != null)
            {
                baseAnimator.SetupGroundMovementFloats(navAgent, "MoveX", "MoveZ", 0.08f);
            }

            this.CustomRagdollManag += HandleRagdoll;

            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + Random.Range(0f, individualTargetCheckInterval);
            SetRandomPatrolTarget();
        }

        private void HandleRagdoll(GameObject ragdollObj)
        {
            FindBone("Police_reference")?.gameObject.SetActive(false);
            FindBone("Manhack_reference")?.gameObject.SetActive(false);

            ragdollObj.GetComponentsInChildren<SkinnedMeshRenderer>()
                      .ForEach(r => r.updateWhenOffscreen = true);

            var rootCol = ragdollObj.GetComponent<Collider>();
            var rootRb = ragdollObj.GetComponent<Rigidbody>();
            if (rootCol != null) Destroy(rootCol);
            if (rootRb != null) Destroy(rootRb);
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
        }

        protected override void Think()
        {
            if (isDead) return;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                currentTarget = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            UpdateState();
            HandleCurrentState();

            if (currentState == State.Idle || currentState == State.Patrol)
            {
                if (Time.time - lastIdleSoundTime > Random.Range(10f, 22f)) 
                {
                    PlaySentence("METROPOLICE_IDLE", 8, 8f); 
                    lastIdleSoundTime = Time.time;
                }
            }

            if(currentTarget != null)
            {
                base.LookAt(currentTarget.position, turnSpeed);
                navAgent.angularSpeed = 0f; 
            }
            else
            {
                navAgent.angularSpeed = turnSpeed;
            }
        }

        public string lastWeaponString = "";
        private void UpdateAnimatorBools()
        {
            if (baseAnimator == null) return;

            bool isRunning = currentState == State.Chasing || currentState == State.Combat;
            baseAnimator.SetParam("running", isRunning);
            string letursisterknow = weaponDrawn ? isRunning ? "RunPistol" : "WalkPistol" : "Default";
            if (lastWeaponString != letursisterknow)
            {
                lastWeaponString = letursisterknow;
                baseAnimator.animator.CrossFade(letursisterknow, 0.2f, 2);
            }


            baseAnimator.SetParam("holdingWeapon", weaponDrawn);

            bool isMoving = baseAnimator.animator.GetFloat("MoveX") != 0f || baseAnimator.animator.GetFloat("MoveZ") != 0f;
            baseAnimator.SetParam("isMoving", isMoving);
        }

        protected override void Update()
        {
            base.Update();
            if (isDead) return;

            if (baseAnimator != null)
            {
                baseAnimator.UpdateAnimator();
                UpdateAnimatorBools();
            }
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

            sharedPotentialTargets.Clear();

            if (GlobalGorillaTransform != null)
                sharedPotentialTargets.Add(GlobalGorillaTransform);

            if (Time.time - lastNPCCacheTime > npcCacheInterval)
            {
                cachedNPCs.Clear();
                cachedNPCs.AddRange(Plugin.EmulateFindGNPC());
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead || npc.IsCombine) continue;
                sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private Transform FindNearestTarget()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = detectRange * detectRange;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var t = sharedPotentialTargets[i];
                if (t == null) continue;
                float dSqr = (t.position - selfPos).sqrMagnitude;
                if (dSqr < minDistSqr)
                {
                    minDistSqr = dSqr;
                    nearest = t;
                }
            }
            return nearest;
        }

        private void UpdateState()
        {
            if (currentTarget == null)
            {
                if (currentState == State.Combat ||
                    currentState == State.Chasing ||
                    currentState == State.Alert)
                {
                    ChangeState(State.Patrol);
                }
                else if (currentState == State.Idle &&
                         Time.time - lastStateChangeTime > patrolChangeInterval)
                {
                    ChangeState(State.Patrol);
                }
                else if (currentState == State.Patrol &&
                         Time.time - lastStateChangeTime > patrolChangeInterval)
                {
                    ChangeState(State.Idle);
                }
                return;
            }

            float dist = Vector3.Distance(transform.position, currentTarget.position);

            switch (currentState)
            {
                case State.Idle:
                case State.Patrol:
                    if (warningCount < maxWarnings &&
                        currentTarget.root == GorillaTagger.Instance.transform.root)
                    {
                        ChangeState(State.Alert);
                    }
                    else
                    {
                        ChangeState(State.Alert);
                    }
                    break;

                case State.Alert:
                    if (dist > loseTargetRange)
                    {
                        currentTarget = null;
                        ChangeState(State.Patrol);
                    }
                    else
                    {
                        if (Time.time - lastStateChangeTime > 1.2f)
                            ChangeState(State.Chasing);
                    }
                    break;

                case State.Chasing:
                    if (dist > loseTargetRange)
                    {
                        currentTarget = null;
                        ChangeState(State.Patrol);
                    }
                    else if (dist <= attackRange)
                    {
                        ChangeState(State.Combat);
                    }
                    break;

                case State.Combat:
                    if (currentTarget == null || dist > loseTargetRange)
                    {
                        currentTarget = null;
                        ChangeState(State.Patrol);
                    }
                    else if (dist > attackRange)
                    {
                        ChangeState(State.Chasing);
                    }
                    break;
            }
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState) return;

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Idle: HandleIdle(); break;
                case State.Patrol: HandlePatrol(); break;
                case State.Alert: HandleAlert(); break;
                case State.Chasing: HandleChasing(); break;
                case State.Combat: HandleCombat(); break;
            }
        }

        private void HandleIdle()
        {
            StopNavAgent();
            PlayAnimation(animIdle);
        }

        private void HandlePatrol()
        {
            PlayAnimation(animWalk);

            if (navAgent == null)
                return;

            navAgent.speed = walkSpeed;
            navAgent.acceleration = 32f;
            EnsureNavAgent();

            if (Vector3.Distance(transform.position, patrolTarget) < 2.5f)
                SetRandomPatrolTarget();

            MoveNavAgentTo(patrolTarget);
        }

        public void SetRandomPatrolTarget()
        {
            Vector3 randomDir = UnityEngine.Random.insideUnitSphere * 12f;
            randomDir.y = 0f;
            patrolTarget = transform.position + randomDir;
            if (navAgent != null && navAgent.isOnNavMesh)
            {
                if (NavMesh.SamplePosition(patrolTarget, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                    patrolTarget = hit.position;
            }
        }

        private void HandleAlert()
        {
            StopNavAgent();

            if (currentTarget != null)
            {
                FaceTarget(currentTarget.position);
            }

            if (previousState == State.Idle || previousState == State.Patrol)
            {
                PlaySentence("METROPOLICE_GO_ALERT", 4, 4f);
                if (currentTarget != null &&
                    currentTarget.root == GorillaTagger.Instance.transform.root)
                {
                    warningCount++;
                    PlaySentence("METROPOLICE_MOVE_ALONG_A", 3, 6f);
                }
            }
        }

        private void HandleChasing()
        {
            PlayAnimation(animRun);
            DrawWeapon();
            navAgent.speed = runSpeed;
            navAgent.acceleration = 40f;
            EnsureNavAgent();

            if (currentTarget != null)
            {
                lastKnownTargetPos = currentTarget.position;
                MoveNavAgentTo(lastKnownTargetPos);

                if (Random.value < 0.005f)
                {
                    PlaySentence("METROPOLICE_MONST_PLAYER", 7, 10f); 
                }
            }
        }

        private void HandleCombat()
        {
            if (currentTarget == null) return;

            lastKnownTargetPos = currentTarget.position;

            float dist = Vector3.Distance(transform.position, currentTarget.position);

            if (dist <= meleeRange && !isMeleeAttacking)
            {
                StopNavAgent();
                StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
            }
            else if (dist <= attackRange)
            {
                StopNavAgent();
                TryShoot(); 

                FaceTarget(currentTarget.position);
            }
            else
            {
                PlayAnimation(animRun);
                navAgent.speed = runSpeed;
                navAgent.acceleration = 40f;
                EnsureNavAgent();
                MoveNavAgentTo(lastKnownTargetPos);
            }
        }

        // Helper to smoothly face a target position
        private void FaceTarget(Vector3 targetPos)
        {
            Vector3 dir = targetPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 8f);
            }
        }

        private void DrawWeapon()
        {
            if (weaponDrawn || pistol == null) return;
            weaponDrawn = true;
            pistol.gameObject.SetActive(true);
            //PlayAnimation(animDrawPistol);
        }

        private float lastShootTime = -100f;
        private void TryShoot()
        {
            if (!weaponDrawn || pistol == null || currentTarget == null) return;

            float fireRate = 0.35f;
            if (Time.time - lastShootTime < fireRate) return;

            if (pistol.shootPoint != null)
            {
                Vector3 aimPoint = currentTarget.position + Vector3.up * 0.9f;
                pistol.shootPoint.LookAt(aimPoint);
            }
            if (animator != null) animator.Play("Shoot", 1);
            pistol.Shoot();
            lastShootTime = Time.time;
        }

        private IEnumerator PerformMeleeAttack()
        {
            isMeleeAttacking = true;
            //PlayAnimation(animMelee);

            yield return new WaitForSeconds(0.25f);    

            if (currentTarget != null)
            {
                float dist = Vector3.Distance(transform.position, currentTarget.position);
                if (dist <= meleeRange + 0.4f)
                {
                    bool hitPlayer = currentTarget.root == GorillaTagger.Instance.transform.root;
                    if (hitPlayer)
                    {
                        GTHealth.Instance.Damage(meleeDamage, "Metrocop");
                        EZBHaptic.GPhysHaptics.PlayNPCHaptic("metrocop", "baton");
                    }
                    else if (currentTarget.TryGetComponent<GNPC>(out var gnpc))
                    {
                        gnpc.TakeDamage(meleeDamage, "Metrocop");
                    }
                }
            }

            yield return new WaitForSeconds(0.6f);     
            isMeleeAttacking = false;
        }

        private void EnsureNavAgent()
        {
            if (!usingNavAgent)
            {
                usingNavAgent = true;
                if (navAgent != null && !navAgent.enabled)
                    navAgent.enabled = true;
            }
        }

        private void MoveNavAgentTo(Vector3 worldPos)
        {
            if (navAgent == null || !navAgent.isOnNavMesh) return;
            if (NavMesh.SamplePosition(worldPos, out NavMeshHit hit, 5f, NavMesh.AllAreas))
                navAgent.SetDestination(hit.position);
        }

        private void StopNavAgent()
        {
            if (usingNavAgent && navAgent != null && navAgent.isOnNavMesh)
            {
                navAgent.ResetPath();
                navAgent.velocity = Vector3.zero;
            }
            usingNavAgent = false;
        }

        private void PlayAnimation(string animName)
        {
            if (baseAnimator == null || baseAnimator.CurrentAnim == animName) return;
            baseAnimator.PlayAnim(animName);
        }

        private void PlaySentence(string baseName, int variantCount, float minInterval = 1.2f)
        {
            if (audioSource == null) return;

            if (!sentenceLastPlayed.TryGetValue(baseName, out float lastTime))
                lastTime = -100f;

            if (Time.time - lastTime < minInterval)
                return;

            if (Time.time - lastSentenceTime < sentenceCooldown)
                return;

            if (audioSource.isPlaying)
                return;

            int idx = Random.Range(0, variantCount);
            SentencesSystem.Instance.PlaySentence($"{baseName}{idx}", audioSource);

            lastSentenceTime = Time.time;
            lastSentencePlayed = baseName;
            sentenceLastPlayed[baseName] = Time.time;
        }

        private Transform FindBone(string boneName, Transform root = null)
        {
            boneSearchList.Clear();
            boneSearchList.Add(root != null ? root : transform);

            while (boneSearchList.Count > 0)
            {
                int last = boneSearchList.Count - 1;
                var cur = boneSearchList[last];
                boneSearchList.RemoveAt(last);

                if (cur.name == boneName) return cur;

                for (int i = 0; i < cur.childCount; i++)
                    boneSearchList.Add(cur.GetChild(i));
            }
            return null;
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    PlayAnimation(animIdle);
                    if (pistol != null && !weaponDrawn) pistol.gameObject.SetActive(false);
                    break;

                case State.Patrol:
                    PlayAnimation(animWalk);
                    break;

                case State.Alert:
                   // PlayAnimation(animAlert);
                    break;

                case State.Chasing:
                    PlayAnimation(animRun);
                    DrawWeapon();
                    break;

                case State.Combat:
                    DrawWeapon();
                    break;

                case State.Dead:
                    break;
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            StopNavAgent();
            StopNamedCoroutine("MeleeAttack");

            //   PlayAnimation(animDeath);
            PlaySentence("METROPOLICE_DIE", 9, 2f);

            if (pistol != null) pistol.gameObject.SetActive(false);
            if (bodyCollider != null) bodyCollider.enabled = false;

            Destroy(gameObject, 6f);
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySentence("METROPOLICE_PAIN", 3, 1.5f);
            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.HumanBlood,
                transform.position,
                damage * 0.5f, 15, true);

            if (currentState != State.Combat &&
                currentState != State.Dead &&
                currentState != State.Chasing)
            {
                ChangeState(State.Alert);
            }
        }

        public override string GetCurrentState() => currentState.ToString();

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsed))
                ChangeState(parsed);
        }
    }
}