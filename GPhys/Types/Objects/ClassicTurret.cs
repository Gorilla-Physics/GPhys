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

using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects
{
    public class ClassicTurret : GNPC
    {
        public override bool CanBleed => false;
        public override string NpcClass => "Machine";

        public float detectionRange = 12f;
        public float loseTargetRange = 15f;
        public float fieldOfView = 360f;

        public float baseTurnRate = 360f;
        public float currentTurnRate = 360f;
        public int minPitch = -90;
        public int maxPitch = 90;
        public bool ceilingMounted = false;

        public float attackDamage = 12f;
        public float fireRate = 0.3f;
        public int burstCount = 2;
        public float burstDelay = 0.1f;

        public float maxWaitTime = 15f;
        public float maxSpinTime = 5f;
        public float pingInterval = 1f;

        public Transform turretBase;
        public Transform turretBarrel;
        public Transform gunMuzzle;
        public Transform eyeGlow;
        public AudioSource audioSource;
        public AudioSource weaponAudioSource;
        public Animator animator;
        public Light spotLight;
        public ParticleSystem muzzleFlash;

        public AudioClip[] fireSounds;
        public AudioClip[] pingSounds;
        public AudioClip[] activeSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] deploySounds;
        public AudioClip[] spinUpSounds;
        public AudioClip[] spinDownSounds;
        public AudioClip[] searchSounds;
        public AudioClip[] alertSounds;

        private enum TurretState
        {
            Idle,
            Deploying,
            Searching,
            Alert,
            Tracking,
            Attacking,
            Berserk,
            Retiring,
            Dead,
        }

        private TurretState currentState = TurretState.Idle;
        private TurretState previousState;

        private Transform currentTarget;
        private Vector3 lastKnownTargetPosition;
        private float lastTargetSightTime;
        private float detectionRangeSqr;
        private float loseTargetRangeSqr;

        private Vector3 currentAngles;
        private Vector3 goalAngles;
        private float startYaw;

        private float lastFireTime;
        private float lastPingTime;
        private float spinUpTime;
        private float stateChangeTime;
        private bool isSpinning = false;
        private bool isDeployed = false;
        private bool isBerserk = false;
        private bool autoStart = false;

        private Transform cachedTransform;
        private Vector3 cachedPosition;
        private static GNPC[] npcArray = new GNPC[64];
        private static List<ClassicTurret> allTurrets = new List<ClassicTurret>(16);

        private int frameSkipCounter;
        private int frameSkipInterval;

        private static Transform sharedPlayerTarget;
        private static float lastPlayerCheckTime;
        private const float PLAYER_CHECK_INTERVAL = 0.1f;

        private static int globalUpdateCounter = 0;
        private int turretUpdateOffset;

        protected override void Start()
        {
            maxHealth = 50f;
            isCombine = true;

            cachedTransform = transform;
            detectionRangeSqr = detectionRange * detectionRange;
            loseTargetRangeSqr = loseTargetRange * loseTargetRange;
            startYaw = cachedTransform.eulerAngles.y;

            turretUpdateOffset = allTurrets.Count % 5;
            frameSkipInterval = 5 + turretUpdateOffset;

            cachedPosition = cachedTransform.position;
            allTurrets.Add(this);

            this.gameObject.AddComponent<BoxCollider>();

            base.Start();
            InitializeTurret();
        }

        private void InitializeTurret()
        {
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
            if (weaponAudioSource == null)
                weaponAudioSource = gameObject.transform.GetChild(0).AddComponent<AudioSource>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();

            if (turretBase == null)
                turretBase = FindBone("Dummy05") ?? cachedTransform;
            if (turretBarrel == null)
                turretBarrel = FindBone("Dummy03") ?? turretBase;
            if (gunMuzzle == null)
                gunMuzzle = FindBone("vfx_MuzzleFlash_02") ?? turretBarrel;
            if (eyeGlow == null)
                eyeGlow = FindBone("EyeGlow") ?? turretBarrel;

            muzzleFlash = gunMuzzle?.GetComponent<ParticleSystem>();

            currentAngles = new Vector3(0, startYaw, 0);
            goalAngles = currentAngles;

            ConfigureAudioSources();

            if (ceilingMounted)
            {
                currentAngles.x = 180f;
                goalAngles.x = 180f;
                cachedTransform.eulerAngles = new Vector3(180f, startYaw + 180f, 0f);
            }

            if (autoStart)
            {
                lastTargetSightTime = Time.time + maxWaitTime;
                ChangeState(TurretState.Searching);
            }
            else
            {
                ChangeState(TurretState.Idle);
            }

            if (spotLight != null)
                spotLight.enabled = false;
        }

        private void ConfigureAudioSources()
        {
            var maxDist = detectionRange * 2f;

            audioSource.loop = true;
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.maxDistance = maxDist;

            weaponAudioSource.loop = false;
            weaponAudioSource.spatialBlend = 1f;
            weaponAudioSource.rolloffMode = AudioRolloffMode.Linear;
            weaponAudioSource.maxDistance = maxDist;
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<TurretState>(newState, out TurretState parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private Transform FindBone(string name)
        {
            var stack = new Stack<Transform>();
            stack.Push(cachedTransform);

            while (stack.Count > 0)
            {
                var current = stack.Pop();
                if (current.name.Contains(name))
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

            cachedPosition = cachedTransform.position;

            frameSkipCounter++;
            if (frameSkipCounter >= frameSkipInterval)
            {
                frameSkipCounter = 0;
                UpdateTargetDetection();
            }

            UpdateState();
            HandleCurrentState();
        }

        private void UpdateTargetDetection()
        {
            Transform bestTarget = null;
            float closestDistanceSqr = float.MaxValue;

            var currentTime = Time.time;
            if (currentTime - lastPlayerCheckTime > PLAYER_CHECK_INTERVAL)
            {
                lastPlayerCheckTime = currentTime;
                sharedPlayerTarget = GorillaTagger.Instance?.transform;
            }

            if (sharedPlayerTarget != null)
            {
                Vector3 dirToPlayer = sharedPlayerTarget.position - cachedPosition;
                float distSqr = dirToPlayer.sqrMagnitude;

                if (distSqr <= detectionRangeSqr && CanSeeTarget(sharedPlayerTarget, distSqr))
                {
                    bestTarget = sharedPlayerTarget;
                    closestDistanceSqr = distSqr;
                }
            }

            var npcCount = GetNPCsInRange();
            for (int i = 0; i < npcCount; i++)
            {
                var npc = npcArray[i];
                if (npc == this || npc.IsDead)
                    continue;

                Vector3 dirToNPC = npc.transform.position - cachedPosition;
                float distSqr = dirToNPC.sqrMagnitude;

                if (distSqr < closestDistanceSqr && distSqr <= detectionRangeSqr)
                {
                    if (CanSeeTarget(npc.transform, distSqr))
                    {
                        bestTarget = npc.transform;
                        closestDistanceSqr = distSqr;
                    }
                }
            }

            ProcessTargetResult(bestTarget);
        }

        private void ProcessTargetResult(Transform bestTarget)
        {
            if (bestTarget != null)
            {
                currentTarget = bestTarget;
                lastKnownTargetPosition = bestTarget.position;
                lastTargetSightTime = 0f;

                if (currentState == TurretState.Idle || currentState == TurretState.Searching)
                {
                    ChangeState(TurretState.Alert);
                }
            }
            else if (currentTarget != null)
            {
                Vector3 dirToCurrent = currentTarget.position - cachedPosition;
                float distSqr = dirToCurrent.sqrMagnitude;

                if (distSqr > loseTargetRangeSqr || !CanSeeTarget(currentTarget, distSqr))
                {
                    if (lastTargetSightTime == 0f)
                        lastTargetSightTime = Time.time + 0.5f;
                    else if (Time.time > lastTargetSightTime)
                    {
                        currentTarget = null;
                        lastTargetSightTime = Time.time + maxWaitTime;
                    }
                }
                else
                {
                    lastKnownTargetPosition = currentTarget.position;
                }
            }
        }

        private int GetNPCsInRange()
        {
            var npcs = Plugin.SpawnedGNPCs_GNPCType.ToArray();
            int count = 0;

            for (int i = 0; i < npcs.Length && count < npcArray.Length; i++)
            {
                var npc = npcs[i];
                if (npc != this && !npc.IsDead)
                {
                    Vector3 dirToNPC = npc.transform.position - cachedPosition;
                    if (dirToNPC.sqrMagnitude <= loseTargetRangeSqr)
                    {
                        npcArray[count++] = npc;
                    }
                }
            }

            return count;
        }

        private bool CanSeeTarget(Transform target, float distanceSqr = -1f)
        {
            if (target == null)
                return false;

            Vector3 rayOrigin =
                currentState != TurretState.Idle
                    ? gunMuzzle.position
                    : gunMuzzle.position + Vector3.up * 3f;

            Vector3 directionToTarget = target.position - rayOrigin;
            float distance =
                distanceSqr > 0 ? Mathf.Sqrt(distanceSqr) : directionToTarget.magnitude;
            directionToTarget /= distance;

            return !Physics.Raycast(
                    rayOrigin,
                    directionToTarget,
                    out RaycastHit hit,
                    distance,
                    groundLayer
                )
                || hit.transform.root == target.root;
        }

        private void UpdateState()
        {
            switch (currentState)
            {
                case TurretState.Idle:
                    if (currentTarget != null && CanSeeTarget(currentTarget))
                        ChangeState(TurretState.Deploying);
                    SetTurretAnimation("idle");
                    break;

                case TurretState.Searching:
                    if (currentTarget != null)
                        ChangeState(TurretState.Alert);
                    else if (Time.time > lastTargetSightTime)
                        ChangeState(TurretState.Retiring);
                    break;

                case TurretState.Alert:
                    if (currentTarget == null)
                        ChangeState(TurretState.Searching);
                    else if (IsTargetInRange())
                        ChangeState(TurretState.Tracking);
                    break;

                case TurretState.Tracking:
                    if (currentTarget == null)
                        ChangeState(TurretState.Searching);
                    else if (CanAttackTarget())
                        ChangeState(TurretState.Attacking);
                    break;

                case TurretState.Attacking:
                    if (currentTarget == null || !IsTargetInRange())
                        ChangeState(TurretState.Tracking);
                    break;

                case TurretState.Berserk:
                    break;
            }
        }

        private void ChangeState(TurretState newState)
        {
            if (currentState == newState)
                return;

            previousState = currentState;
            currentState = newState;
            stateChangeTime = Time.time;
            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            muzzleFlash?.Stop();
            switch (currentState)
            {
                case TurretState.Deploying:
                    StartNamedCoroutine("Deploy", DeploySequence());
                    break;

                case TurretState.Retiring:
                    StartNamedCoroutine("Retire", RetireSequence());
                    break;

                case TurretState.Alert:
                    PlaySound(alertSounds);
                    break;

                case TurretState.Attacking:
                    StartNamedCoroutine("Attack", AttackSequence());
                    break;

                case TurretState.Berserk:
                    isBerserk = true;
                    currentTurnRate = baseTurnRate * 2f;
                    burstCount = 5;
                    burstDelay = 0.05f;
                    StartNamedCoroutine("Berserk", BerserkSequence());
                    break;

                case TurretState.Dead:
                    StartNamedCoroutine("Death", DeathSequence());
                    break;
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case TurretState.Idle:
                    HandleIdle();
                    break;

                case TurretState.Searching:
                    HandleSearching();
                    break;

                case TurretState.Alert:
                case TurretState.Tracking:
                    HandleTracking();
                    break;

                case TurretState.Attacking:
                    HandleAttacking();
                    break;

                case TurretState.Berserk:
                    HandleBerserk();
                    break;
            }
        }

        private void HandleIdle()
        {
            SetTurretAnimation("idle");
            TurnOffEye();
            ResetTurretRotation();
        }

        private void HandleSearching()
        {
            SetTurretAnimation("Spin");

            var currentTime = Time.time;
            if (currentTime - lastPingTime > pingInterval)
            {
                lastPingTime = currentTime;
                PlaySound(pingSounds);
                TurnOnEye();
            }
            else if (currentTime - lastPingTime > pingInterval * 0.5f)
            {
                TurnOffEye();
            }

            goalAngles.y += baseTurnRate * 0.5f * Time.deltaTime;
            if (goalAngles.y >= 360f)
                goalAngles.y -= 360f;

            MoveTurret();
        }

        private void HandleTracking()
        {
            if (currentTarget != null)
            {
                Vector3 directionToTarget = (currentTarget.position - gunMuzzle.position).normalized;

                Quaternion targetRotation = Quaternion.LookRotation(directionToTarget);
                Vector3 targetEuler = targetRotation.eulerAngles;

                float targetYaw = targetEuler.y;
                float targetPitch = targetEuler.x;
                if (targetPitch > 180f) targetPitch -= 360f;

                targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);

                goalAngles = new Vector3(0f, targetYaw, -targetPitch);

                TurnOnEye();
            }

            MoveTurret();
        }

        private void HandleAttacking()
        {
            HandleTracking();
        }

        private void HandleBerserk()
        {
            TurnOnEye();

            if (spotLight != null && Random.value < 0.05f)
            {
                spotLight.enabled = !spotLight.enabled;
            }

            MoveTurret();

            if (Random.value < 0.1f)
            {
                UpdateTargetDetection();
            }
        }

        private bool IsTargetInRange()
        {
            if (currentTarget == null)
                return false;
            Vector3 dirToTarget = currentTarget.position - cachedPosition;
            return dirToTarget.sqrMagnitude <= detectionRangeSqr;
        }

        private bool CanAttackTarget()
        {
            if (currentTarget == null)
                return false;

            Vector3 directionToTarget = (currentTarget.position - gunMuzzle.position).normalized;

            return !Physics.Raycast(
                gunMuzzle.position,
                directionToTarget,
                out RaycastHit hit,
                detectionRange,
                groundLayer
            );
        }

        private IEnumerator DeploySequence()
        {
            isDeployed = false;
            SetTurretAnimation("Deploy");
            PlaySound(deploySounds);

            yield return new WaitForSeconds(1f);

            isDeployed = true;
            ChangeState(TurretState.Searching);
        }

        private IEnumerator RetireSequence()
        {
            goalAngles.x = ceilingMounted ? 180f : 0f;
            goalAngles.y = startYaw;

            while (MoveTurret())
            {
                yield return null;
            }

            SetTurretAnimation("Retire");
            PlaySound(deploySounds);

            yield return new WaitForSeconds(1f);

            isDeployed = false;
            TurnOffEye();

            if (autoStart)
            {
                lastTargetSightTime = Time.time + maxWaitTime;
                ChangeState(TurretState.Searching);
            }
            else
            {
                ChangeState(TurretState.Idle);
            }
        }

        private IEnumerator AttackSequence()
        {
            while (currentState == TurretState.Attacking && currentTarget != null)
            {
                for (int i = 0; i < burstCount && currentTarget != null; i++)
                {
                    if (CanAttackTarget())
                    {
                        FireWeapon();
                        SetTurretAnimation("Fire");
                    }

                    yield return new WaitForSeconds(burstDelay);
                }
            }
        }

        private IEnumerator BerserkSequence()
        {
            Debug.Log("Turret entering berserk mode!");
            float berserkDuration = 3f;
            float elapsed = 0f;
            float nextFireTime = 0f;
            float targetSwitchInterval = 0.4f;
            float nextTargetSwitch = 0f;

            Vector3 startAngles = currentAngles;
            Vector3 targetAngles = startAngles;
            float rotationSpeed = baseTurnRate * 3f;
            float rotationSmoothness = 0.3f;

            currentTurnRate = baseTurnRate * 3f;

            while (elapsed < berserkDuration && currentState == TurretState.Berserk)
            {
                float rotationProgress = Mathf.PingPong(Time.time * 0.8f, 1.0f);

                if (Time.time >= nextTargetSwitch)
                {
                    nextTargetSwitch = Time.time + Random.Range(0.2f, targetSwitchInterval);

                    float randomYaw = Random.Range(0f, 360f);
                    float randomPitch = Random.Range(minPitch * 0.8f, maxPitch * 0.8f);

                    if (ceilingMounted)
                    {
                        targetAngles = new Vector3(180f, randomYaw + 180f, randomPitch);
                    }
                    else
                    {
                        targetAngles = new Vector3(0f, randomYaw, -randomPitch);
                    }

                    UpdateTargetDetection();
                }

                goalAngles = targetAngles;

                if (Time.time >= nextFireTime)
                {
                    nextFireTime = Time.time + 0.1f;
                    FireWeapon();
                    SetTurretAnimation("Fire");
                }

                elapsed += Time.deltaTime;

                if (
                    Mathf.FloorToInt(berserkDuration - elapsed)
                    != Mathf.FloorToInt(berserkDuration - (elapsed - Time.deltaTime))
                )
                {
                    Debug.Log(
                        $"Berserk mode will end in {Mathf.CeilToInt(berserkDuration - elapsed)} seconds"
                    );
                }

                yield return null;
            }

            Debug.Log("Berserk mode finished, turret transitioning to dead state");

            if (currentState == TurretState.Berserk)
            {
                ChangeState(TurretState.Dead);
            }
        }

        private IEnumerator DeathSequence()
        {
            currentState = TurretState.Dead;
            SetTurretAnimation("Die");
            PlaySound(deathSounds);
            TurnOffEye();

            float deathTime = 5f;
            float elapsed = 0f;

            while (elapsed < deathTime)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            Destroy(gameObject);
        }

        private void FireWeapon()
        {
            if (gunMuzzle == null)
                return;

            lastFireTime = Time.time;

            PlayWeaponSound(fireSounds);
            if (muzzleFlash != null)
            {
                if (!muzzleFlash.isPlaying)
                    muzzleFlash.Play();
            }

            if (
                Physics.Raycast(
                    new Ray(gunMuzzle.position, gunMuzzle.forward),
                    out RaycastHit hit,
                    int.MaxValue,
                    groundLayer
                )
            )
            {
                DecalSystem.CreateBulletHole(hit, gunMuzzle.forward);
            }

            DealDamageToTarget();
        }

        private void DealDamageToTarget()
        {
            if (currentTarget == null)
                return;

            if (
                currentState == TurretState.Berserk
                && currentTarget.root == GorillaTagger.Instance.transform.root
            )
                return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(attackDamage, "Turret");
            }
            else if (currentTarget.TryGetComponent<GNPC>(out var npc))
            {
                npc.TakeDamage(attackDamage, "Turret");
            }
        }

        private void LateUpdate()
        {
            MoveTurret();
        }

        private bool MoveTurret()
        {
            bool changed = false;
            if (currentAngles != goalAngles)
            {
                currentAngles = Vector3.MoveTowards(
                    currentAngles,
                    goalAngles,
                    currentTurnRate * Time.deltaTime
                );
                changed = true;
            }

            if (turretBase != null)
                turretBase.localRotation = Quaternion.Euler(0f, currentAngles.y - startYaw, 0f);

            if (turretBarrel != null)
            {
                turretBarrel.localRotation = Quaternion.Euler(currentAngles.x, 0f, currentAngles.z);
            }

            return changed;
        }

        private void ResetTurretRotation()
        {
            goalAngles.x = ceilingMounted ? 180f : 0f;
            goalAngles.y = startYaw;
        }

        private void SetTurretAnimation(string animationName)
        {
            if (animator != null)
            {
                animator.CrossFade(animationName, 0.2f);
            }
        }

        private void TurnOnEye()
        {
            if (spotLight != null)
                spotLight.enabled = true;
        }

        private void TurnOffEye()
        {
            if (spotLight != null)
                spotLight.enabled = false;
        }

        protected override void OnDie()
        {
            if (currentState != TurretState.Berserk)
            {
                ChangeState(TurretState.Berserk);
            }
            else
            {
                StopNamedCoroutine("Berserk");
                ChangeState(TurretState.Dead);
            }
        }

        public override void TakeDamage(float damage)
        {
            if (!isDeployed)
                damage *= 0.1f;

            base.TakeDamage(damage);

            if (
                currentHealth <= maxHealth * 0.2f
                && !isBerserk
                && currentState != TurretState.Berserk
            )
            {
                ChangeState(TurretState.Berserk);
            }
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips != null && clips.Length > 0 && audioSource != null)
            {
                AudioClip clip = clips[Random.Range(0, clips.Length)];
                if (clip != null)
                    audioSource.PlayOneShot(clip);
            }
        }

        private void PlayWeaponSound(AudioClip[] clips)
        {
            if (clips != null && clips.Length > 0 && weaponAudioSource != null)
            {
                AudioClip clip = clips[Random.Range(0, clips.Length)];
                if (clip != null)
                    weaponAudioSource.PlayOneShot(clip);
            }
        }

        protected override void OnDestroy()
        {
            allTurrets.Remove(this);
            base.OnDestroy();
        }
    }
}
