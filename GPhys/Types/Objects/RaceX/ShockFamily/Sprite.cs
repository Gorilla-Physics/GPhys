// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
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

namespace GPhys.Types.Objects.RaceX.ShockFamily
{
    public class Sprite : GNPC
    {
        public override string NpcClass => "Race-X";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Orbiting,
            Striking,
            Retreating,
            Dead
        }

        private State currentState = State.Idle;
        private State previousState;

        public float flySpeed = 6f;
        public float orbitSpeed = 4f;
        public float strikeSpeed = 15f;
        public float turnSpeed = 180f;
        public float hoverHeight = 3f;
        public float detectionRange = 20f;
        public float loseTargetRange = 30f;

        public float orbitRadius = 5f;
        public float strikeRange = 8f;
        public float strikeDamage = 30f;
        public float strikeCooldown = 3f;
        public float orbitTime = 8f;
        public float strikeChance = 0.3f;

        public Animator animator;
        public AudioSource audioSource;
        public Rigidbody rb;
        public ParticleSystem strikeEffect;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 orbitCenter;
        private float orbitAngle;
        private Vector3 patrolTarget;

        private float lastStrikeTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float orbitStartTime = 0f;
        private bool isStriking = false;
        private bool hasStruckTarget = false;
        private Vector3 strikeStartPosition;

        private float detectRangeSqr;
        private float loseTargetRangeSqr;
        private float strikeRangeSqr;
        private float orbitRadiusSqr;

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
            maxHealth = 60f;
            base.Start();

            detectRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            strikeRangeSqr = strikeRange * strikeRange;
            orbitRadiusSqr = orbitRadius * orbitRadius;

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            strikeEffect = this.FindBone("strikeEffect").GetComponent<ParticleSystem>();

            if (rb != null)
            {
                rb.useGravity = false;
                rb.mass = 50f;
                rb.drag = 2f;
                rb.angularDrag = 5f;
                rb.freezeRotation = true;
            }

            SetRandomPatrolTarget();
            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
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
                var npcs = GNPC.FindTargets();
                cachedNPCs.AddRange(npcs);
                lastNPCCacheTime = Time.time;
            }

            for (int i = 0; i < cachedNPCs.Count; i++)
            {
                var npc = cachedNPCs[i];
                if (npc == null || npc.IsDead)
                    continue;

                if (npc.gameObject.GetComponent<Sprite>() != null)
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
                    }
                }
            }
            else if (currentTarget != null)
            {
                float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                if (distSqr > loseTargetRangeSqr)
                {
                    currentTarget = null;
                    if (currentState == State.Orbiting || currentState == State.Alert)
                    {
                        ChangeState(State.Patrol);
                    }
                }
            }
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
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
                    else if (timeSinceStateChange > 5f && UnityEngine.Random.value < 0.4f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > 8f && UnityEngine.Random.value < 0.3f)
                        newState = State.Idle;
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Idle;
                    else if (timeSinceStateChange > 1f)
                        newState = State.Orbiting;
                    break;

                case State.Orbiting:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;
                        float orbitDuration = Time.time - orbitStartTime;

                        if (distSqr <= strikeRangeSqr &&
                            Time.time - lastStrikeTime >= strikeCooldown &&
                            orbitDuration > 2f &&
                            UnityEngine.Random.value < strikeChance)
                        {
                            newState = State.Striking;
                        }
                        else if (orbitDuration > orbitTime)
                        {
                            orbitStartTime = Time.time;
                        }
                    }
                    break;

                case State.Striking:
                    if (!isStriking)
                        newState = State.Retreating;
                    break;

                case State.Retreating:
                    if (timeSinceStateChange > 1.5f)
                        newState = currentTarget != null ? State.Orbiting : State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            StopNamedCoroutine("Strike");
            StopNamedCoroutine("Retreat");

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Orbiting:
                    if (currentTarget != null)
                    {
                        orbitCenter = currentTarget.position;
                        orbitAngle = UnityEngine.Random.Range(0f, 360f);
                        orbitStartTime = Time.time;
                    }
                    break;

                case State.Striking:
                    StartNamedCoroutine("Strike", PerformStrike());
                    break;

                case State.Retreating:
                    StartNamedCoroutine("Retreat", PerformRetreat());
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

                case State.Orbiting:
                    HandleOrbiting();
                    break;

                case State.Striking:
                    break;

                case State.Retreating:
                    break;
            }
        }

        private void HandleIdle()
        {
            MaintainHoverHeight();
            if (rb != null)
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
        }

        private void HandlePatrol()
        {
            if (Vector3.Distance(transform.position, patrolTarget) < 3f)
            {
                SetRandomPatrolTarget();
            }

            FlyTowards(patrolTarget, flySpeed);
            LookAt(patrolTarget, turnSpeed);
        }

        private void HandleAlert()
        {
            MaintainHoverHeight();
            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
            }
        }

        private void HandleOrbiting()
        {
            if (currentTarget == null)
                return;

            orbitCenter = Vector3.Lerp(orbitCenter, currentTarget.position, Time.deltaTime * 2f);

            orbitAngle += orbitSpeed * Time.deltaTime * 57.2958f;
            if (orbitAngle >= 360f)
                orbitAngle -= 360f;

            Vector3 orbitOffset = new Vector3(
                Mathf.Cos(orbitAngle * Mathf.Deg2Rad) * orbitRadius,
                0,
                Mathf.Sin(orbitAngle * Mathf.Deg2Rad) * orbitRadius
            );

            Vector3 targetPosition = orbitCenter + orbitOffset;
            targetPosition.y = orbitCenter.y + hoverHeight;

            FlyTowards(targetPosition, orbitSpeed);
            LookAt(currentTarget.position, turnSpeed);
        }

        protected internal override float PossessedAttackInterval => .1f;
        protected internal override bool PossessedMoveExternally => isStriking;

        protected internal override void OnPossessed() => currentTarget = null;
        protected internal override void OnPossessionEnded() => currentTarget = null;

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || isStriking || Time.time < lastStrikeTime + strikeCooldown) return false;
            currentTarget = PossessionAimVictim(aim, strikeRange);
            StartCoroutine(PerformStrike());
            return true;
        }

        private IEnumerator PerformStrike()
        {
            if (currentTarget == null && !isBeingMindControlled)
            {
                isStriking = false;
                yield break;
            }

            isStriking = true;
            hasStruckTarget = false;
            lastStrikeTime = Time.time;
            strikeStartPosition = transform.position;

            if (strikeEffect != null)
                strikeEffect.Play();

            Vector3 strikePoint = currentTarget ? currentTarget.position : PossessionAimPoint(PossessionAimDirection, strikeRange);
            Vector3 strikeDirection = (strikePoint - transform.position).normalized;
            float strikeDistance = 0f;
            float maxStrikeDistance = Mathf.Max(0f, Vector3.Distance(transform.position, strikePoint) + (currentTarget ? 2f : -1f));

            while (strikeDistance < maxStrikeDistance && !hasStruckTarget)
            {
                strikeDistance += strikeSpeed * Time.deltaTime;

                Vector3 newPosition = strikeStartPosition + strikeDirection * strikeDistance;
                rb.MovePosition(newPosition);

                if (strikeDirection != Vector3.zero)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(strikeDirection);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }

                if (currentTarget != null)
                {
                    float distanceToTarget = Vector3.Distance(transform.position, currentTarget.position);
                    if (distanceToTarget <= 2f && !hasStruckTarget)
                    {
                        DealStrikeDamage();
                        hasStruckTarget = true;
                        break;
                    }
                }

                yield return null;
            }

            yield return new WaitForSeconds(0.2f);

            isStriking = false;
        }

        private IEnumerator PerformRetreat()
        {
            if (currentTarget != null)
            {
                Vector3 retreatDirection = (transform.position - currentTarget.position).normalized;
                Vector3 retreatTarget = transform.position + retreatDirection * orbitRadius * 1.5f;
                retreatTarget.y = currentTarget.position.y + hoverHeight;

                float retreatTime = 0f;
                while (retreatTime < 1.5f)
                {
                    FlyTowards(retreatTarget, flySpeed);
                    retreatTime += Time.deltaTime;
                    yield return null;
                }
            }
        }

        private void DealStrikeDamage()
        {
            if (currentTarget == null)
                return;
            if (DamageWhilePossessed(currentTarget, strikeDamage, GTHealth.DamageType.Slash))
            {
                BloodSystem.SplashBlood(currentTarget.position);
                return;
            }

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(strikeDamage, GTHealth.DamageType.Slash, "Sprite");

                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                knockback.y = 0.3f;
                GTHealth.Instance.DoLaunch(knockback * 10f);
            }
            else if (currentTarget.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(strikeDamage, "Sprite");
            }

            BloodSystem.SplashBlood(currentTarget.position);
        }

        private void FlyTowards(Vector3 targetPosition, float speed)
        {
            Vector3 direction = (targetPosition - transform.position).normalized;

            if (rb != null)
            {
                Vector3 targetVelocity = direction * speed;
                rb.velocity = targetVelocity;
            }
        }

        private void MaintainHoverHeight()
        {
            Vector3 currentPos = transform.position;
            currentPos.y = Mathf.Lerp(currentPos.y, hoverHeight, Time.deltaTime * 2f);
            if (rb != null)
                rb.MovePosition(currentPos);
        }

        private void SetRandomPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 15f;
            patrolTarget = transform.position + new Vector3(randomOffset.x, hoverHeight, randomOffset.y);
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

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 8f && UnityEngine.Random.value < 0.15f)
            {
                lastSoundTime = Time.time;
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        public override void TakeDamage(float damage)
        {
            if (currentState != State.Striking && UnityEngine.Random.value < 0.3f)
            {
            }

            base.TakeDamage(damage);
        }

        protected override void OnTakeDamage(float damage)
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (rb != null)
            {
                rb.useGravity = true;
                rb.velocity = Vector3.zero;
            }

            StopNamedCoroutine("Strike");
            StopNamedCoroutine("Retreat");

            Destroy(gameObject, 5f);
        }

        public bool IsOrbiting => currentState == State.Orbiting;
        public bool IsStriking => currentState == State.Striking;
        public Transform CurrentTarget => currentTarget;
    }
}
