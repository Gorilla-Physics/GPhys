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

namespace GPhys.Types.Objects
{
    public class ClassicTentacle : GNPC
    {
        public override string NpcClass => "Xen-DangerousAll";
        public override bool CanBleed => false;

        private enum State
        {
            PitIdle,
            Listening,
            Rising,
            Tracking,
            Striking,
            Tapping,
            RearIdle,
            Dying,
            Dead,
        }

        private State currentState = State.PitIdle;

        public float hearingRange = 30f;
        public float maxYawRange = 65f;
        public float soundDecayTime = 10f;

        public float strikeDamage = 200f;
        public float tapDamage = 20f;
        public float strikeRange = 15f;
        public float tapRange = 10f;

        public float maxRiseHeight = 50f;
        public float groundDetectionRange = 100f;

        public string idleAnimation = "tentacle_idle";
        public string strikeAnimation = "tentacle_strike";
        public string tapAnimation = "tentacle_tap";
        public string rearIdleAnimation = "tentacle_rear_idle";

        public AudioClip[] alertSounds;
        public AudioClip[] strikeSounds;
        public AudioClip[] tapSounds;
        public AudioClip[] roarSounds;
        public AudioClip[] searchSounds;
        public AudioClip[] moveSounds;
        public AudioClip[] ambientSounds;

        public Animator animator;
        public AudioSource audioSource;
        public Transform strikePoint;

        private Transform currentTarget;
        private Vector3 lastKnownSoundPosition;
        private float lastSoundTime = -100f;
        private float soundYaw = 0f;
        private float targetHeight = 0f;
        private float nextSongTime = 0f;
        private float lastStateChangeTime = 0f;
        private bool isStriking = false;
        private float initialYaw;
        private float frameRateAdjustment = 0f;
        private Vector3 basePosition;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;

        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.3f;

        protected override void Start()
        {
            maxHealth = 75f;
            isDangerous = true;
            base.Start();

            Initialize();
        }

        private void Initialize()
        {
            initialYaw = transform.eulerAngles.y;
            basePosition = transform.position;

            if (animator == null)
                animator = GetComponentInChildren<Animator>();

            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();

            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            if (strikePoint == null)
                strikePoint = transform;

            // this sucks, but I dont feel like updating the bundle right now
            this.transform.GetChild(0).localPosition = new Vector3(0, -9.4977f, 0); //0 -9.4977 0

            ConfigureAudioSource();

            FindGroundLevel();

            individualTargetCheckTime =
                Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            nextSongTime = Time.time + UnityEngine.Random.Range(10f, 20f);

            PlayAnimation(idleAnimation);

            StartNamedCoroutine("AmbientSounds", AmbientSoundRoutine());
        }

        private Vector3 FindGroundPositionForAttack(Vector3 targetPosition)
        {
            RaycastHit hit;
            Vector3 rayStart = targetPosition;
            rayStart.y += 8f; // Start 8 units up from target position

            if (Physics.Raycast(rayStart, Vector3.down, out hit, 20f, groundLayer))
            {
                return hit.point;
            }

            // Fallback to original target position if no ground found
            return targetPosition;
        }

        private void FindGroundLevel()
        {
            RaycastHit hit;
            Vector3 rayStart = basePosition;
            rayStart.y += groundDetectionRange * 0.5f;

            if (Physics.Raycast(rayStart, Vector3.down, out hit, groundDetectionRange, groundLayer))
            {
                targetHeight = hit.point.y;
                Vector3 pos = transform.position;
                pos.y = targetHeight;
                transform.position = pos;
            }
            else
            {
                targetHeight = basePosition.y;
            }
        }

        private void ConfigureAudioSource()
        {
            audioSource.spatialBlend = 1f;
            audioSource.rolloffMode = AudioRolloffMode.Linear;
            audioSource.maxDistance = hearingRange * 2f;
            audioSource.volume = 1f;
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateGlobalTargetCache();
            UpdateSoundDetection();
            UpdateState();
            HandleCurrentState();
            UpdateAnimationSpeed();
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval)
                return;

            sharedPotentialTargets.Clear();

            if (GTPlayer.Instance != null && GlobalGorillaTransform != null)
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

                if (npc is ClassicScientist || npc is ClassicBarneyCalhoun || npc is Headcrab)
                {
                    sharedPotentialTargets.Add(npc.transform);
                }
            }

            lastGlobalTargetScanTime = Time.time;
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void UpdateSoundDetection()
        {
            if (Time.time < individualTargetCheckTime)
                return;

            individualTargetCheckTime = Time.time + 0.6f;

            Vector3 loudestMovementPosition = Vector3.zero;
            float loudestMovementVolume = 0f;
            bool movementDetected = false;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance > hearingRange) continue;

                var targetRb = target.GetComponent<Rigidbody>();
                if (targetRb != null && targetRb.velocity.magnitude > 0.5f)
                {
                    float movementVolume = (targetRb.velocity.magnitude * 0.2f) / (distance * 0.1f + 1f);

                    if (movementVolume > loudestMovementVolume)
                    {
                        loudestMovementVolume = movementVolume;
                        loudestMovementPosition = target.position;
                        movementDetected = true;
                    }
                }
                else if (target.root == GorillaTagger.Instance.transform.root)
                {
                    float playerVolume = 0.3f / (distance * 0.1f + 1f);

                    if (playerVolume > loudestMovementVolume)
                    {
                        loudestMovementVolume = playerVolume;
                        loudestMovementPosition = target.position;
                        movementDetected = true;
                    }
                }
            }

            Collider[] colliders = Physics.OverlapSphere(transform.position, hearingRange);
            for (int i = 0; i < colliders.Length; i++)
            {
                var collider = colliders[i];
                var targetRb = collider.GetComponent<Rigidbody>();

                if (targetRb != null && targetRb.velocity.magnitude > 0.5f)
                {
                    float distance = Vector3.Distance(transform.position, collider.transform.position);
                    if (distance <= hearingRange)
                    {
                        float movementVolume = (targetRb.velocity.magnitude * 0.2f) / (distance * 0.1f + 1f);

                        if (movementVolume > loudestMovementVolume)
                        {
                            loudestMovementVolume = movementVolume;
                            loudestMovementPosition = collider.transform.position;
                            movementDetected = true;
                        }
                    }
                }
            }

            if (movementDetected && loudestMovementVolume > 0.1f)
            {
                ProcessSoundDetection(loudestMovementPosition);
            }
        }

        private float CalculateEffectiveVolume(AudioSource audioSource, Vector3 soundPosition)
        {
            float distance = Vector3.Distance(transform.position, soundPosition);
            float baseVolume = audioSource.volume;
            float attenuatedVolume = baseVolume;

            if (audioSource.rolloffMode == AudioRolloffMode.Linear)
            {
                float maxDistance = audioSource.maxDistance;
                float minDistance = audioSource.minDistance;

                if (distance > minDistance)
                {
                    if (distance >= maxDistance)
                        attenuatedVolume = 0f;
                    else
                    {
                        float distanceFactor = 1f - ((distance - minDistance) / (maxDistance - minDistance));
                        attenuatedVolume = baseVolume * distanceFactor;
                    }
                }
            }
            else if (audioSource.rolloffMode == AudioRolloffMode.Logarithmic)
            {
                float minDistance = audioSource.minDistance;
                if (distance > minDistance)
                    attenuatedVolume = baseVolume * (minDistance / distance);
            }

            attenuatedVolume *= audioSource.spatialBlend;

            AudioClip clip = audioSource.clip;
            if (clip != null && audioSource.isPlaying)
            {
                int position = audioSource.timeSamples;
                float[] samples = new float[256];
                clip.GetData(samples, position);

                float sum = 0f;
                for (int i = 0; i < samples.Length; i++)
                    sum += Mathf.Abs(samples[i]);

                float avgAmplitude = sum / samples.Length;
                attenuatedVolume *= avgAmplitude;
            }

            return attenuatedVolume;
        }

        private void ProcessSoundDetection(Vector3 movementPosition)
        {
            lastKnownSoundPosition = movementPosition;
            lastSoundTime = Time.time;

            Vector3 direction = movementPosition - basePosition;
            soundYaw = Mathf.DeltaAngle(
                initialYaw,
                Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg
            );

            FindTargetHeightForSound(movementPosition);

            if (UnityEngine.Random.value < 0.3f)
            {
                PlaySound(alertSounds);
            }

            if (currentState == State.PitIdle)
            {
                ChangeState(State.Listening);
            }
        }

        private void FindTargetHeightForSound(Vector3 soundPosition)
        {
            RaycastHit hit;
            Vector3 rayStart = soundPosition;
            rayStart.y += groundDetectionRange * 0.5f;

            if (Physics.Raycast(rayStart, Vector3.down, out hit, groundDetectionRange, groundLayer))
            {
                float soundGroundHeight = hit.point.y;
                targetHeight = Mathf.Min(soundGroundHeight + maxRiseHeight, soundPosition.y + 5f);
            }
            else
            {
                targetHeight = soundPosition.y;
            }

            targetHeight = Mathf.Max(targetHeight, basePosition.y);
        }

        private void UpdateState()
        {
            State newState = currentState;
            float timeSinceStateChange = Time.time - lastStateChangeTime;
            float timeSinceSound = Time.time - lastSoundTime;

            switch (currentState)
            {
                case State.PitIdle:
                    if (timeSinceSound < soundDecayTime)
                    {
                        newState = State.Listening;
                    }
                    break;

                case State.Listening:
                    if (timeSinceSound >= soundDecayTime)
                    {
                        newState = State.PitIdle;
                    }
                    else if (timeSinceStateChange > 1f)
                    {
                        if (CanStrikeAtSound())
                        {
                            newState = State.Striking;
                        }
                        else if (CanTapAtSound())
                        {
                            newState = State.Tapping;
                        }
                        else if (Mathf.Abs(soundYaw) > maxYawRange)
                        {
                            newState = State.RearIdle;
                        }
                        else
                        {
                            newState = State.Tracking;
                        }
                    }
                    break;

                case State.Tracking:
                    if (timeSinceSound >= soundDecayTime)
                    {
                        newState = State.PitIdle;
                    }
                    else if (timeSinceStateChange > 2f)
                    {
                        if (CanStrikeAtSound())
                        {
                            newState = State.Striking;
                        }
                        else if (UnityEngine.Random.value < 0.4f)
                        {
                            newState = State.Tapping;
                        }
                    }
                    break;

                case State.Striking:
                case State.Tapping:
                    if (!isStriking && timeSinceStateChange > 1f)
                    {
                        if (timeSinceSound < soundDecayTime)
                        {
                            newState = State.Tracking;
                        }
                        else
                        {
                            newState = State.PitIdle;
                        }
                    }
                    break;

                case State.RearIdle:
                    if (timeSinceSound >= soundDecayTime)
                    {
                        newState = State.PitIdle;
                    }
                    else if (Mathf.Abs(soundYaw) <= maxYawRange && timeSinceStateChange > 3f)
                    {
                        newState = State.Tracking;
                    }
                    break;

                case State.Rising:
                    if (timeSinceStateChange > 2f)
                    {
                        newState = State.Tracking;
                    }
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private bool CanStrikeAtSound()
        {
            return Mathf.Abs(soundYaw) <= maxYawRange + 30f
                && Vector3.Distance(transform.position, lastKnownSoundPosition) <= strikeRange;
        }

        private bool CanTapAtSound()
        {
            return Mathf.Abs(soundYaw) <= maxYawRange * 2f
                && Vector3.Distance(transform.position, lastKnownSoundPosition) <= tapRange;
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            StopNamedCoroutine("Strike");
            StopNamedCoroutine("Tap");

            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.PitIdle:
                    MoveToBasePosition();
                    PlayAnimation(idleAnimation);
                    break;

                case State.Listening:
                    AdjustHeightForSound();
                    LookAtSound();
                    PlayAnimation(idleAnimation);
                    break;

                case State.Rising:
                    AdjustHeightForSound();
                    PlayAnimation(idleAnimation);
                    break;

                case State.Tracking:
                    LookAtSound();
                    PlayAnimation(idleAnimation);
                    break;

                case State.Striking:
                    StartNamedCoroutine("Strike", PerformStrike());
                    break;

                case State.Tapping:
                    StartNamedCoroutine("Tap", PerformTap());
                    break;

                case State.RearIdle:
                    PlayAnimation(rearIdleAnimation);
                    break;

                case State.Dying:
                    StartNamedCoroutine("Death", DeathSequence());
                    break;
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.PitIdle:
                    if (Time.time >= nextSongTime && UnityEngine.Random.value < 0.1f)
                    {
                        PlaySound(ambientSounds);
                        nextSongTime = Time.time + UnityEngine.Random.Range(10f, 20f);
                    }
                    break;

                case State.Tracking:
                    if (currentTarget != null)
                    {
                        Vector3 targetPos = currentTarget.position;
                        float newTargetHeight = Mathf.Min(targetPos.y, basePosition.y + maxRiseHeight);
                        targetHeight = Mathf.Lerp(targetHeight, newTargetHeight, Time.deltaTime * 2f);
                    }
                    AdjustHeightForSound();
                    LookAtSound();
                    PlayAnimation(idleAnimation);
                    break;

                case State.RearIdle:
                    LookAtSound(0.5f);
                    break;
            }
        }

        private void AdjustHeightForSound()
        {
            Vector3 pos = transform.position;
            pos.y = Mathf.Lerp(pos.y, targetHeight, Time.deltaTime * 8f);
            transform.position = pos;
        }

        private void MoveToBasePosition()
        {
            Vector3 pos = transform.position;
            pos.y = Mathf.Lerp(pos.y, basePosition.y, Time.deltaTime * 8f);
            transform.position = pos;
        }

        private void LookAtSound(float speedMultiplier = 1f)
        {
            if (lastSoundTime == -100f) return;

            Vector3 direction;
            if (currentTarget != null)
                direction = currentTarget.position - transform.position;
            else
                direction = lastKnownSoundPosition - transform.position;

            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;

            Quaternion targetRot = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRot,
                Time.deltaTime * 10f * speedMultiplier
            );
        }

        private IEnumerator PerformStrike()
        {
            isStriking = true;

            PlayAnimation(strikeAnimation);
            PlaySound(moveSounds);

            yield return new WaitForSeconds(0.5f);

            ExecuteStrikeDamage();
            PlaySound(strikeSounds);

            yield return new WaitForSeconds(0.4f);

            isStriking = false;
        }

        private IEnumerator PerformTap()
        {
            isStriking = true;

            PlayAnimation(tapAnimation);

            yield return new WaitForSeconds(0.3f);

            ExecuteTapDamage();
            PlaySound(tapSounds);

            yield return new WaitForSeconds(0.3f);

            isStriking = false;
        }

        private void ExecuteStrikeDamage()
        {
            Collider[] colliders = Physics.OverlapSphere(strikePoint.position, strikeRange);

            foreach (var collider in colliders)
            {
                if (collider.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(strikeDamage, "Tentacle");

                    Vector3 knockback = (
                        collider.transform.position - strikePoint.position
                    ).normalized;
                    knockback.y = 0.5f;
                    GTHealth.Instance.DoLaunch(knockback * 15f);
                }
                else if (collider.TryGetComponent<GNPC>(out var npc) && npc != this)
                {
                    npc.TakeDamage(strikeDamage, "Tentacle");

                    if (collider.TryGetComponent<Rigidbody>(out var rb))
                    {
                        Vector3 knockback = (
                            collider.transform.position - strikePoint.position
                        ).normalized;
                        rb.AddForce(knockback * 10f, ForceMode.Impulse);
                    }
                }
            }
        }

        private void ExecuteTapDamage()
        {
            Collider[] colliders = Physics.OverlapSphere(strikePoint.position, tapRange);

            foreach (var collider in colliders)
            {
                if (collider.transform.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(tapDamage, "Tentacle");
                }
                else if (collider.TryGetComponent<GNPC>(out var npc) && npc != this)
                {
                    npc.TakeDamage(tapDamage, "Tentacle");
                }
            }
        }

        private void UpdateAnimationSpeed()
        {
            if (animator == null)
                return;

            float baseSpeed = 1f + frameRateAdjustment;

            if (Time.time - lastSoundTime < 2f)
            {
                baseSpeed *= 1.5f;
            }
            else if (Time.time - lastSoundTime < 5f)
            {
                float timeFactor = (5f - (Time.time - lastSoundTime)) / 3f;
                baseSpeed *= (1f + timeFactor * 0.5f);
            }

            animator.speed = baseSpeed;
        }

        private void PlayAnimation(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                animator.CrossFade(animName, 0.2f);
                frameRateAdjustment = UnityEngine.Random.Range(-0.2f, 0.2f);
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
            {
                audioSource.PlayOneShot(clip);
            }
        }

        private IEnumerator AmbientSoundRoutine()
        {
            while (!isDead)
            {
                yield return new WaitForSeconds(UnityEngine.Random.Range(15f, 30f));

                if (currentState == State.PitIdle && UnityEngine.Random.value < 0.4f)
                {
                    PlaySound(ambientSounds);
                }
            }
        }

        private IEnumerator DeathSequence()
        {
            PlayAnimation("tentacle_death");
            PlaySound(roarSounds);

            yield return new WaitForSeconds(3f);

            Destroy(gameObject);
        }

        public override void TakeDamage(float damage)
        {
            float reducedDamage = damage * 0.1f;

            if (currentHealth - reducedDamage <= 1f)
            {
                currentHealth = 1f;

                if (currentState != State.RearIdle)
                {
                    ChangeState(State.RearIdle);
                }
            }
            else
            {
                base.TakeDamage(reducedDamage);
            }

            PlaySound(roarSounds);
        }

        protected override void OnTakeDamage(float damage)
        {
            if (GTPlayer.Instance != null)
            {
                ProcessSoundDetection(GlobalGorillaTransform.position);
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dying;
            StopNamedCoroutine("AmbientSounds");

            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.DeadBody,
                transform.position,
                5f,
                30,
                true
            );
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}
