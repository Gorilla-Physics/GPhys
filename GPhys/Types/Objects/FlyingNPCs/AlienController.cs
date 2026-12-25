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

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class AlienController : GNPC
    {
        private static AudioClip[] _AlertSoundsClips;
        internal static AudioClip[] AlertSounds => _AlertSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("controller_con_alert1"),
            GSounds.Get("controller_con_alert2"),
            GSounds.Get("controller_con_alert3"),
        };
        private static AudioClip[] _DeathSoundsClips;
        internal static AudioClip[] DeathSounds => _DeathSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("controller_con_die1"),
        };
        private static AudioClip[] _IdleSoundsClips;
        internal static AudioClip[] IdleSounds => _IdleSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("controller_con_idle1"),
            GSounds.Get("controller_con_idle2"),
        };
        private static AudioClip[] _AttackSoundsClips;
        internal static AudioClip[] AttackSounds => _AttackSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("controller_con_lift1"),
            GSounds.Get("controller_con_lift2"),
            GSounds.Get("controller_con_throw1"),
            GSounds.Get("controller_energyorb_exp"),
            GSounds.Get("controller_energyorb_exp2"),
            GSounds.Get("controller_energyorb_exp3"),
            GSounds.Get("controller_energyorb_loop"),
        };
        private static AudioClip[] _PainSoundsClips;
        internal static AudioClip[] PainSounds => _PainSoundsClips ??= new AudioClip[]
        {
            GSounds.Get("controller_con_pain1"),
            GSounds.Get("controller_con_pain2"),
            GSounds.Get("controller_con_pain3"),
        };

        public override string NpcClass => "Xen-AlienForces";

        private enum State
        {
            Idle,
            Patrol,
            Alert,
            Hunt,
            Strafe,
            RangeAttack,
            Head_Ball_Attack,
            TakeCover,
            CommandVortigaunts,
            Dead,
        }

        private State currentState = State.Idle;
        private State previousState;

        public float floatSpeed = 100f;
        public float turnSpeed = 120f;
        public float detectRange = 20f;
        public float loseTargetRange = 25f;

        public float energyBallDamage = 4f;
        public float headBallDamage = 25f;
        public float energyBallRange = 30f;
        public float headBallRange = 20f;
        public float energyBallCooldown = 2f;
        public float headBallCooldown = 5f;
        public float strafeTime = 3f;

        public Transform player;
        public AudioSource audioSource;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        public GameObject energyBallPrefab;
        public GameObject headBallPrefab;
        public Transform[] handAttachments;
        public Transform headAttachment;
        public Light[] handLights;

        public AudioClip[] attackSounds;
        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private Vector3 patrolTarget;
        private Vector3 strafeDirection;
        private Vector3 velocity;

        private float lastEnergyBallTime = -100f;
        private float lastHeadBallTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float strafeStartTime = 0f;
        private float nextPatrolTime = 0f;

        private bool isAttacking = false;
        private bool inCombat = false;
        private int[] ballBrightness = new int[2];
        private float[] ballTime = new float[2];
        private int[] ballCurrent = new int[2];

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        protected override void Start()
        {
            maxHealth = 60f;
            isCombine = true;
            isDangerous = true;

            base.Start();

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            audioSource.spatialBlend = 1f;
            audioSource.minDistance = 5f;
            audioSource.maxDistance = 120f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;

            if (rb != null)
            {
                rb.useGravity = false;
                rb.freezeRotation = true;
                rb.mass = 150f;
                rb.drag = 2f;
            }

            handAttachments = FindBones(new[] { "Hand_L", "Hand_R" });
            headAttachment = FindBone("Middle");

            if (handLights == null || handLights.Length < 2)
                handLights = new Light[2];

            for (int i = 0; i < 2; i++)
            {
                if (
                    handAttachments != null
                    && i < handAttachments.Length
                    && handAttachments[i] != null
                )
                {
                    GameObject lightObj = new GameObject($"HandLight_{i}");
                    lightObj.transform.SetParent(handAttachments[i]);
                    lightObj.transform.localPosition = Vector3.zero;

                    handLights[i] = lightObj.AddComponent<Light>();
                    handLights[i].type = LightType.Point;
                    handLights[i].color = new Color(1f, 0.75f, 0.25f);
                    handLights[i].range = 5f;
                    handLights[i].intensity = 0f;
                }

                ballBrightness[i] = 0;
                ballTime[i] = Time.time;
                ballCurrent[i] = 0;
            }

            SetRandomPatrolTarget();
            individualTargetCheckTime =
                Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            lastStateChangeTime = Time.time;
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateTargetDetection();
            UpdateHandEffects();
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
                sharedPotentialTargets.Add(GlobalGorillaTransform);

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
                if (npc is AlienController)
                    continue;

                if (npc is ClassicScientist sci && !sci.IsDead)
                    sharedPotentialTargets.Add(sci.transform);
                else if (npc is ClassicBarneyCalhoun barney && !barney.IsDead)
                    sharedPotentialTargets.Add(barney.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (Time.time < individualTargetCheckTime)
                return;
            individualTargetCheckTime = Time.time + individualTargetCheckInterval;

            Transform bestTarget = null;
            float closestDistance = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null)
                    continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance > detectRange)
                    continue;

                if (CanSeeTarget(target) && distance < closestDistance)
                {
                    closestDistance = distance;
                    bestTarget = target;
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
                else
                {
                    lastKnownTargetPosition = bestTarget.position;
                }
            }
            else if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance > loseTargetRange)
                {
                    currentTarget = null;
                    if (currentState != State.Idle && currentState != State.Patrol)
                        ChangeState(State.Patrol);
                }
            }

            player = currentTarget;
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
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

        public void CommandVortigauntsToAttack(Transform target)
        {
            var allVorts = VortigauntManager.allVortigaunts;

            if (allVorts == null || allVorts.Count == 0) return;

            var aliveVorts = new List<Vortigaunt>();
            foreach (var vort in allVorts)
            {
                if (vort != null && !vort.IsDead)
                    aliveVorts.Add(vort);
            }
            if (aliveVorts.Count == 0) return;

            Vortigaunt chosenVort = null;
            if (UnityEngine.Random.value < 0.5f)
            {
                float minDist = float.MaxValue;
                foreach (var vort in aliveVorts)
                {
                    float dist = Vector3.Distance(vort.transform.position, target.position);
                    if (dist < minDist)
                    {
                        minDist = dist;
                        chosenVort = vort;
                    }
                }
            }
            else
            {
                int idx = UnityEngine.Random.Range(0, aliveVorts.Count);
                chosenVort = aliveVorts[idx];
            }

            if (chosenVort != null)
            {
                chosenVort.isProvoked = true;
                chosenVort.waitUntilProvoked = false;
                chosenVort.currentTarget = target;
                chosenVort.lastKnownTargetPosition = target.position;
                chosenVort.ChangeState(Vortigaunt.State.Alert);
            }
        }

        private void UpdateState()
        {
            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;

            switch (currentState)
            {
                case State.Idle:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (timeSinceStateChange > 5f && UnityEngine.Random.value < 0.3f)
                        newState = State.Patrol;
                    break;

                case State.Patrol:
                    if (currentTarget != null)
                        newState = State.Alert;
                    else if (
                        Vector3.Distance(transform.position, patrolTarget) < 2f
                        || timeSinceStateChange > 10f
                    )
                        SetRandomPatrolTarget();
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Idle;
                    else if (timeSinceStateChange > 1f)
                        newState = State.CommandVortigaunts;
                    break;

                case State.CommandVortigaunts:
                    newState = State.Hunt;
                    break;

                case State.Hunt:
                    if (currentTarget == null)
                        newState = State.Patrol;
                    else
                    {
                        float distance = Vector3.Distance(
                            transform.position,
                            currentTarget.position
                        );
                        if (
                            distance <= energyBallRange
                            && Time.time - lastEnergyBallTime >= energyBallCooldown
                        )
                        {
                            if (
                                distance <= headBallRange
                                && Time.time - lastHeadBallTime >= headBallCooldown
                                && UnityEngine.Random.value < 0.4f
                            )
                                newState = State.Head_Ball_Attack;
                            else
                                newState = State.RangeAttack;
                        }
                        else if (UnityEngine.Random.value < 0.2f && timeSinceStateChange > 3f)
                            newState = State.Strafe;
                    }
                    break;

                case State.Strafe:
                    if (currentTarget == null)
                        newState = State.Hunt;
                    else if (Time.time - strafeStartTime > strafeTime)
                        newState = State.Hunt;
                    break;

                case State.RangeAttack:
                case State.Head_Ball_Attack:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Hunt : State.Patrol;
                    break;

                case State.TakeCover:
                    if (timeSinceStateChange > 2f)
                        newState = currentTarget != null ? State.Hunt : State.Patrol;
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("EnergyBallAttack");
            StopNamedCoroutine("HeadBallAttack");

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

                case State.Strafe:
                    strafeStartTime = Time.time;
                    strafeDirection = GetStrafeDirection();
                    break;

                case State.RangeAttack:
                    StartNamedCoroutine("EnergyBallAttack", PerformEnergyBallAttack());
                    break;

                case State.Head_Ball_Attack:
                    StartNamedCoroutine("HeadBallAttack", PerformHeadBallAttack());
                    break;

                case State.CommandVortigaunts:
                    if (currentTarget != null)
                        CommandVortigauntsToAttack(currentTarget);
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

                case State.Hunt:
                    HandleHunt();
                    break;

                case State.Strafe:
                    HandleStrafe();
                    break;

                case State.TakeCover:
                    HandleTakeCover();
                    break;

                case State.CommandVortigaunts:
                    HandleCommandVortigaunts();
                    break;
            }
        }

        private void HandleCommandVortigaunts()
        {
            PlayAnim("controller_float");
            if (currentTarget != null)
            {
                Vector3 targetPos = currentTarget.position + Vector3.up * 5f;
                Vector3 direction = (targetPos - transform.position).normalized;
                velocity = Vector3.Lerp(velocity, direction * floatSpeed, Time.deltaTime * 2f);
                LookAt(currentTarget.position, turnSpeed);
            }
            ApplyMovement();
        }

        private void HandleIdle()
        {
            PlayAnim("controller_idle");
            velocity = Vector3.Lerp(velocity, Vector3.zero, Time.deltaTime * 3f);
            ApplyMovement();
        }

        private void HandlePatrol()
        {
            PlayAnim("controller_float");

            Vector3 direction = (patrolTarget - transform.position).normalized;
            velocity = Vector3.Lerp(velocity, direction * floatSpeed * 0.5f, Time.deltaTime * 2f);

            LookAt(patrolTarget, turnSpeed * 0.5f);
            ApplyMovement();
        }

        private void HandleAlert()
        {
            PlayAnim("controller_alert");

            if (currentTarget != null)
            {
                LookAt(currentTarget.position, turnSpeed);
                velocity = Vector3.Lerp(velocity, Vector3.zero, Time.deltaTime * 4f);
            }

            ApplyMovement();
        }

        private void HandleHunt()
        {
            PlayAnim("controller_float");

            if (currentTarget != null)
            {
                Vector3 targetPos = currentTarget.position + Vector3.up * 5f;
                Vector3 direction = (targetPos - transform.position).normalized;

                velocity = Vector3.Lerp(velocity, direction * floatSpeed, Time.deltaTime * 2f);
                LookAt(currentTarget.position, turnSpeed);
            }

            ApplyMovement();
        }

        private void HandleStrafe()
        {
            PlayAnim("controller_float");

            if (currentTarget != null)
            {
                velocity = Vector3.Lerp(
                    velocity,
                    strafeDirection * floatSpeed * 0.7f,
                    Time.deltaTime * 2f
                );
                LookAt(currentTarget.position, turnSpeed);
            }

            ApplyMovement();
        }

        private void HandleTakeCover()
        {
            PlayAnim("controller_float");

            Vector3 coverDirection = Vector3.zero;
            if (currentTarget != null)
                coverDirection = (transform.position - currentTarget.position).normalized;

            velocity = Vector3.Lerp(velocity, coverDirection * floatSpeed, Time.deltaTime * 2f);
            ApplyMovement();
        }

        private Vector3 GetStrafeDirection()
        {
            if (currentTarget == null)
                return Vector3.right;

            Vector3 toTarget = (currentTarget.position - transform.position).normalized;
            Vector3 right = Vector3.Cross(toTarget, Vector3.up).normalized;

            return UnityEngine.Random.value < 0.5f ? right : -right;
        }

        private void ApplyMovement()
        {
            if (rb != null)
            {
                rb.velocity = velocity;
            }
        }

        protected internal override float PossessedAttackInterval => .1f;

        protected internal override void OnPossessed() => currentTarget = null;
        protected internal override void OnPossessionEnded()
        {
            currentTarget = null;
            velocity = Vector3.zero;
            ChangeState(State.Idle);
        }

        // flying is fine as it is, this just keeps the hands glowing.
        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            UpdateHandEffects();
            return false;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload || isAttacking || Time.time < lastEnergyBallTime + energyBallCooldown) return false;
            StartCoroutine(PerformEnergyBallAttack());
            return true;
        }

        protected internal override bool UsePossessedSecondary(Vector3 aim)
        {
            if (isAttacking || Time.time < lastHeadBallTime + headBallCooldown) return true;
            currentTarget = PossessionAimVictim(aim, headBallRange);
            StartCoroutine(PerformHeadBallAttack());
            return true;
        }

        private bool HitPossessed(Collider hit, float damage)
        {
            var npc = hit.GetComponentInParent<GNPC>();
            var victim = npc ? npc.transform : AGrunt.HitTarget(hit);
            return victim && victim != transform && victim != GlobalGorillaTransform && DamageWhilePossessed(victim, damage, GTHealth.DamageType.Shock);
        }

        private IEnumerator PerformEnergyBallAttack()
        {
            isAttacking = true;
            inCombat = true;
            lastEnergyBallTime = Time.time;

            PlayAnim("controller_attack_small");
            PlaySound(attackSounds);

            ballBrightness[0] = 255;
            ballBrightness[1] = 255;
            ballTime[0] = Time.time + 1f;
            ballTime[1] = Time.time + 1f;

            yield return new WaitForSeconds(0.5f);

            for (int i = 0; i < 3; i++)
            {
                FireEnergyBall();
                yield return new WaitForSeconds(0.2f);
            }

            ballBrightness[0] = 64;
            ballBrightness[1] = 64;
            ballTime[0] = Time.time + 1f;
            ballTime[1] = Time.time + 1f;

            yield return new WaitForSeconds(0.5f);

            isAttacking = false;
            inCombat = false;
        }

        private IEnumerator PerformHeadBallAttack()
        {
            isAttacking = true;
            inCombat = true;
            lastHeadBallTime = Time.time;

            PlayAnim("controller_attack_head");
            PlaySound(attackSounds);

            ballBrightness[0] = 192;
            ballBrightness[1] = 255;
            ballTime[0] = Time.time + 2f;
            ballTime[1] = Time.time + 2f;

            yield return new WaitForSeconds(1f);

            FireHeadBall();

            ballBrightness[0] = 0;
            ballBrightness[1] = 0;
            ballTime[0] = Time.time + 1f;
            ballTime[1] = Time.time + 1f;

            yield return new WaitForSeconds(1f);

            isAttacking = false;
            inCombat = false;
        }

        private void FireEnergyBall()
        {
            if (energyBallPrefab == null || currentTarget == null && !isBeingMindControlled)
                return;

            Transform firePoint =
                handAttachments != null && handAttachments.Length > 0
                    ? handAttachments[0]
                    : transform;
            Vector3 targetPos = isBeingMindControlled ? PossessionAimPoint(PossessionAimDirection, energyBallRange) : PredictTargetPosition(currentTarget);
            Vector3 direction = (targetPos - firePoint.position).normalized;

            direction += new Vector3(
                UnityEngine.Random.Range(-0.05f, 0.05f),
                UnityEngine.Random.Range(-0.05f, 0.05f),
                UnityEngine.Random.Range(-0.05f, 0.05f)
            );
            direction.Normalize();

            GameObject ball = Instantiate(
                energyBallPrefab,
                firePoint.position,
                Quaternion.LookRotation(direction)
            );
            var ballRb = ball.GetComponent<Rigidbody>();
            if (ballRb != null)
                ballRb.velocity = direction * 25f;

            var ballScript = ball.AddComponent<EnergyBall>();
            ballScript.damage = energyBallDamage;
            ballScript.owner = this;

            Destroy(ball, 5f);
        }

        private void FireHeadBall()
        {
            if (headBallPrefab == null || currentTarget == null && !isBeingMindControlled)
                return;

            Transform firePoint = headAttachment != null ? headAttachment : transform;

            GameObject ball = Instantiate(headBallPrefab, firePoint.position, Quaternion.identity);
            var ballScript = ball.AddComponent<HeadBall>();
            ballScript.target = currentTarget;
            ballScript.damage = headBallDamage;
            ballScript.owner = this;
            if (isBeingMindControlled) ballScript.Launch(PossessionAimPoint(PossessionAimDirection, headBallRange) - firePoint.position);
        }

        private Vector3 PredictTargetPosition(Transform target)
        {
            if (target == null)
                return Vector3.zero;

            Vector3 targetVelocity = Vector3.zero;
            if (target.root == GorillaTagger.Instance.transform.root)
            {
                var playerRb = target.root.GetComponent<Rigidbody>();
                if (playerRb != null)
                    targetVelocity = playerRb.velocity;
            }

            float distance = Vector3.Distance(transform.position, target.position);
            float timeToTarget = distance / 25f;

            return target.position + targetVelocity * timeToTarget;
        }

        private void UpdateHandEffects()
        {
            if (handLights == null || handLights.Length < 2)
                return;
            if (ballTime == null || ballTime.Length < 2)
                return;
            if (ballCurrent == null || ballCurrent.Length < 2)
                return;

            for (int i = 0; i < 2; i++)
            {
                if (handLights[i] == null)
                    continue;

                float t = ballTime[i] - Time.time;
                if (t > 0.1f)
                    t = 0.1f / t;
                else
                    t = 1.0f;

                ballCurrent[i] = Mathf.RoundToInt(Mathf.Lerp(ballCurrent[i], ballBrightness[i], t));
                handLights[i].intensity = ballCurrent[i] / 255f * 2f;
            }
        }

        private void SetRandomPatrolTarget()
        {
            Vector2 randomOffset = UnityEngine.Random.insideUnitCircle * 15f;
            patrolTarget =
                transform.position
                + new Vector3(randomOffset.x, UnityEngine.Random.Range(-5f, 10f), randomOffset.y);
            nextPatrolTime = Time.time + UnityEngine.Random.Range(5f, 10f);
        }

        private Transform FindBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(transform);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name.Contains(name))
                    return current;
                for (int i = 0, c = current.childCount; i < c; i++)
                    stack.Push(current.GetChild(i));
            }
            return null;
        }

        private Transform[] FindBones(string[] names)
        {
            List<Transform> found = new List<Transform>();
            foreach (var name in names)
            {
                var bone = FindBone(name);
                if (bone != null)
                    found.Add(bone);
            }
            return found.Count > 0 ? found.ToArray() : null;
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
            if (clip)
                audioSource.PlayOneShot(clip);
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > 4f && UnityEngine.Random.value < 0.1f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
        }

        public override string GetCurrentState() => currentState.ToString();

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(painSounds);

            if (UnityEngine.Random.value < 0.3f && currentState != State.TakeCover)
                ChangeState(State.TakeCover);
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnim("controller_death");
            PlaySound(deathSounds);

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            for (int i = 0; i < handLights.Length; i++)
            {
                if (handLights[i] != null)
                    Destroy(handLights[i].gameObject);
            }

            Destroy(gameObject, 5f);
        }

        public class EnergyBall : MonoBehaviour
        {
            public float damage = 40f;
            public AlienController owner;

            private void Update()
            {
                Collider[] hits = Physics.OverlapSphere(transform.position, 0.5f);
                for (int i = 0, len = hits.Length; i < len; i++)
                {
                    var target = hits[i];
                    if (owner && owner.isBeingMindControlled)
                    {
                        if (!owner.HitPossessed(target, damage)) continue;
                        Destroy(gameObject);
                        return;
                    }
                    if (ReferenceEquals(target.transform.root, GorillaTagger.Instance.transform.root))
                    {
                        GTHealth.Instance.Damage(damage, "Alien Controller");
                        Destroy(gameObject);
                        return;
                    }
                    GNPC npc = target.GetComponent<GNPC>();
                    if (npc != null && !ReferenceEquals(npc, this.owner))
                    {
                        npc.TakeDamage(damage, "Alien Controller");
                        Destroy(gameObject);
                        return;
                    }
                }
            }

            private void OnCollisionEnter(Collision collision)
            {
                var target = collision.collider;
                if (owner && target.transform.IsChildOf(owner.transform)) return;
                if (owner && owner.isBeingMindControlled)
                {
                    owner.HitPossessed(target, damage);
                    Destroy(gameObject);
                    return;
                }

                if (target.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(damage, "Alien Controller");
                }
                else if (target.GetComponent<GNPC>() != null)
                {
                    var npc = target.GetComponent<GNPC>();
                    if (npc != this.owner)
                        npc.TakeDamage(damage, "Alien Controller");
                    else
                        return;
                }

                Destroy(gameObject);
            }
        }

        public class HeadBall : MonoBehaviour
        {
            public Transform target;
            public float damage = 60f;
            public AlienController owner;

            private Vector3 velocity;
            private float speed = 15f;

            internal void Launch(Vector3 direction) => velocity = direction.normalized * speed;
            private float life = 8f;

            private void Start()
            {
                Destroy(gameObject, life);
            }

            private void Update()
            {
                if (target != null)
                {
                    Vector3 direction = (target.position - transform.position).normalized;
                    velocity = Vector3.Lerp(velocity, direction * speed, Time.deltaTime * 2f);
                }

                transform.position += velocity * Time.deltaTime;

                if (target != null && Vector3.Distance(transform.position, target.position) < 2f)
                {
                    AttackTarget();
                }
            }

            private void AttackTarget()
            {
                if (owner && owner.DamageWhilePossessed(target, damage, GTHealth.DamageType.Shock))
                {
                    Destroy(gameObject);
                    return;
                }
                if (target.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(damage, "Alien Controller");
                }
                else if (target.GetComponent<GNPC>() != null)
                {
                    var npc = target.GetComponent<GNPC>();
                    if (npc != this.owner)
                    {
                        npc.TakeDamage(damage, "Alien Controller");
                    }
                    else
                    {
                        return;
                    }
                }

                Destroy(gameObject);
            }

            private void OnCollisionEnter(Collision collision)
            {
                if (collision.collider.transform == target)
                {
                    AttackTarget();
                }
                else
                {
                    Vector3 reflection = Vector3.Reflect(
                        velocity.normalized,
                        collision.contacts[0].normal
                    );
                    velocity = reflection * velocity.magnitude;
                }
            }
        }
    }
}
