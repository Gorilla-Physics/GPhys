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
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects.RaceX.PitFamily
{
    public class Pitworm : GNPC
    {
        public override string NpcClass => "Race-X";

        private enum State
        {
            Idle,
            Alert,
            MeleeAttack,
            RangedAttack,
            Flinch,
            Dead,
        }

        private State currentState = State.Idle;

        public float turnSpeed = 60f;
        public float detectionRange = 40f;

        public float meleeRange = 15f;
        public float rangedRange = 80f;
        public float meleeDamage = 30f;
        public float beamDamage = 10f;
        public float meleeAttackCooldown = 2f;
        public float rangedAttackCooldown = 3f;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] meleeAttackSounds;
        public AudioClip[] rangedAttackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;

        public Animator animator;
        public AudioSource audioSource;
        public Transform eyeAttachment;
        public ParticleSystem beamEffect;
        public LineRenderer beamLineRenderer;
        public ParticleSystem beamEndLineEffect;
        public Light eyeLight;

        private Transform currentTarget;
        private float lastMeleeTime = -100f;
        private float lastRangedTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float nextBlinkTime = 0f;

        private bool isAttacking = false;
        private bool isBlinking = false;

        private const string ANIM_IDLE = "idle";
        private const string ANIM_ALERT = "alert";
        private const string ANIM_MELEE1 = "melee1";
        private const string ANIM_MELEE2 = "melee2";
        private const string ANIM_RANGED = "ranged";
        private const string ANIM_FLINCH1 = "flinch1";
        private const string ANIM_FLINCH2 = "flinch2";
        private const string ANIM_DEATH = "death";

        private float detectRangeSqr;
        private float meleeRangeSqr;
        private float rangedRangeSqr;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.4f;

        private string currentAnimation = "";

        protected override void Start()
        {
            maxHealth = 2000f;
            base.Start();

            detectRangeSqr = detectionRange * detectionRange;
            meleeRangeSqr = meleeRange * meleeRange;
            rangedRangeSqr = rangedRange * rangedRange;

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();

            if (eyeAttachment == null)
                eyeAttachment = FindBone("Point") ?? transform;

            beamLineRenderer = GetComponentInChildren<LineRenderer>();
            beamEffect = eyeAttachment.GetComponentInChildren<ParticleSystem>();
            beamEndLineEffect = FindBone("EndLaser").GetComponentInChildren<ParticleSystem>();

            beamLineRenderer?.SetPosition(0, Vector3.zero);
            beamLineRenderer?.SetPosition(1, Vector3.zero);

            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
            nextBlinkTime = Time.time + UnityEngine.Random.Range(2f, 4f);

            MusicPlayer.PlayMusic(26, true);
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

            HandleBlinking();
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

                if (npc.gameObject.GetComponent<Pitworm>() != null)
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

                    if (currentState == State.Idle)
                    {
                        ChangeState(State.Alert);
                        PlaySound(alertSounds);
                    }
                }
            }
            else
            {
                currentTarget = null;
                if (currentState == State.Alert)
                {
                    ChangeState(State.Idle);
                }
            }
        }

        private bool CanSeeTarget(Transform target)
        {
            if (target == null)
                return false;

            Vector3 eyePos = eyeAttachment != null ? eyeAttachment.position : transform.position + Vector3.up * 10f;
            Vector3 directionToTarget = (target.position - eyePos).normalized;
            float distance = Vector3.Distance(eyePos, target.position);

            return !Physics.Raycast(eyePos, directionToTarget, distance, groundLayer);
        }

        private void HandleBlinking()
        {
            if (Time.time >= nextBlinkTime && !isBlinking && !isAttacking)
            {
                StartNamedCoroutine("Blink", BlinkSequence());
                nextBlinkTime = Time.time + UnityEngine.Random.Range(2f, 4f);
            }
        }

        private IEnumerator BlinkSequence()
        {
            isBlinking = true;

            int[] blinkStates = { 1, 2, 3, 2, 1, 0 };
            foreach (int state in blinkStates)
            {
                yield return new WaitForSeconds(0.1f);
            }

            isBlinking = false;
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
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
                    break;

                case State.Alert:
                    if (currentTarget == null)
                        newState = State.Idle;
                    else if (timeSinceStateChange > 1f)
                    {
                        float distSqr = (transform.position - currentTarget.position).sqrMagnitude;

                        if (distSqr <= meleeRangeSqr && Time.time - lastMeleeTime >= meleeAttackCooldown)
                        {
                            newState = State.MeleeAttack;
                        }
                        else if (distSqr <= rangedRangeSqr && distSqr > meleeRangeSqr && Time.time - lastRangedTime >= rangedAttackCooldown)
                        {
                            newState = State.RangedAttack;
                        }
                    }
                    break;

                case State.MeleeAttack:
                case State.RangedAttack:
                case State.Flinch:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Alert : State.Idle;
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

                case State.Alert:
                    PlayAnimation(ANIM_ALERT);
                    break;

                case State.Idle:
                    PlayAnimation(ANIM_IDLE);
                    break;
            }
        }

        private void HandleCurrentState()
        {
            if (currentTarget != null && (currentState == State.Alert || currentState == State.Idle))
            {
                LookAt(currentTarget.position, turnSpeed);
            }
        }

        private IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;
            lastMeleeTime = Time.time;

            string attackAnim = UnityEngine.Random.value < 0.5f ? ANIM_MELEE1 : ANIM_MELEE2;
            PlayAnimation(attackAnim);
            PlaySound(meleeAttackSounds);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            yield return new WaitForSeconds(0.5f);

            if (currentTarget != null)
            {
                float distance = Vector3.Distance(transform.position, currentTarget.position);
                if (distance <= meleeRange)
                {
                    DealMeleeDamage();
                }
            }

            yield return new WaitForSeconds(1f);

            isAttacking = false;
        }

        private IEnumerator PerformRangedAttack()
        {
            isAttacking = true;
            lastRangedTime = Time.time;

            PlayAnimation(ANIM_RANGED);
            PlaySound(rangedAttackSounds);

            if (currentTarget != null)
                LookAt(currentTarget.position, turnSpeed * 2f);

            if (eyeLight != null)
                eyeLight.enabled = true;

            yield return new WaitForSeconds(1.0f);

            // total duration: 1.50 seconds
            float elapsed = 0f;
            float total = 1.50f;

            while (elapsed < total && currentTarget != null && currentState == State.RangedAttack)
            {
                FireBeam();
                yield return new WaitForSeconds(0.01f);
                elapsed += 0.01f;
            }

            if (eyeLight != null)
                eyeLight.enabled = false;

            beamEffect?.Stop();
            beamLineRenderer?.SetPosition(0, Vector3.zero);
            beamLineRenderer?.SetPosition(1, Vector3.zero);

            beamEndLineEffect?.Stop();

            yield return new WaitForSeconds(0.5f);

            isAttacking = false;
        }

        private void FireBeam()
        {
            if (currentTarget == null)
                return;

            Vector3 eyePos = eyeAttachment != null ? eyeAttachment.position : transform.position + Vector3.up * 10f;
            Vector3 targetPos = currentTarget.position;

            if (beamEffect != null)
            {
                beamEffect.transform.position = eyePos;
                beamEffect.transform.LookAt(targetPos);
                beamEffect.Play();
            }

            RaycastHit hit;
            Vector3 direction = (targetPos - eyePos).normalized;

            if (Physics.Raycast(eyePos, direction, out hit, int.MaxValue, groundLayer))
            {
                Vector3 hitPos = hit.point;

                Collider[] colliders = Physics.OverlapSphere(hitPos, 2f);
                for (int i = 0; i < colliders.Length; i++)
                {
                    var collider = colliders[i];
                    if (collider.transform.root == GorillaTagger.Instance.transform.root)
                    {
                        GTHealth.Instance.Damage(beamDamage, GTHealth.DamageType.Shock, "Pitworm");
                    }
                    else if (collider.TryGetComponent<GNPC>(out var npc) && npc != this)
                    {
                        npc.TakeDamage(beamDamage, "Pitworm");
                    }
                }

                if (beamLineRenderer != null)
                {
                    beamLineRenderer.SetPosition(0, eyePos);
                    beamLineRenderer.SetPosition(1, hitPos);
                    StartNamedCoroutine("BeamFade", BeamFadeSequence());
                }

                if (beamEndLineEffect != null)
                {
                    beamEndLineEffect.transform.position = hitPos;
                    beamEndLineEffect.Play();
                }
            }
            else
            {
                if (beamLineRenderer != null)
                {
                    beamLineRenderer.SetPosition(0, eyePos);
                    beamLineRenderer.SetPosition(1, targetPos);
                    StartNamedCoroutine("BeamFade", BeamFadeSequence());
                }

                if (beamEndLineEffect != null)
                {
                    beamEndLineEffect.transform.position = targetPos;
                    beamEndLineEffect.Play();
                }
            }
        }

        private IEnumerator BeamFadeSequence()
        {
            if (beamLineRenderer == null)
                yield break;
            float duration = 0.5f;
            float elapsed = 0f;
            Color startColor = beamLineRenderer.startColor;
            Color endColor = new Color(startColor.r, startColor.g, startColor.b, 0f);
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                Color currentColor = Color.Lerp(startColor, endColor, t);
                beamLineRenderer.startColor = currentColor;
                beamLineRenderer.endColor = currentColor;
                yield return null;
            }
            beamLineRenderer.startColor = endColor;
            beamLineRenderer.endColor = endColor;
        }

        private void DealMeleeDamage()
        {
            if (currentTarget == null)
                return;

            if (currentTarget.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(meleeDamage, GTHealth.DamageType.Slash, "Pitworm");

                Vector3 knockback = (currentTarget.position - transform.position).normalized;
                knockback.y = 0.5f;
                GTHealth.Instance.DoLaunch(knockback * 15f);
            }
            else if (currentTarget.TryGetComponent(out GNPC npc))
            {
                npc.TakeDamage(meleeDamage, "Pitworm");
            }

            BloodSystem.SplashBlood(currentTarget.position);
        }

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
            if (Time.time - lastSoundTime > 8f && UnityEngine.Random.value < 0.1f)
            {
                PlaySound(idleSounds);
                lastSoundTime = Time.time;
            }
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
                ChangeState(State.Flinch);
                StartNamedCoroutine("Flinch", PerformFlinch());
            }

            base.TakeDamage(damage);
        }

        private IEnumerator PerformFlinch()
        {
            isAttacking = true;

            string flinchAnim = UnityEngine.Random.value < 0.5f ? ANIM_FLINCH1 : ANIM_FLINCH2;
            PlayAnimation(flinchAnim);

            yield return new WaitForSeconds(1f);

            isAttacking = false;
        }

        protected override void OnTakeDamage(float damage)
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnimation(ANIM_DEATH);
            PlaySound(deathSounds);

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("RangedAttack");
            StopNamedCoroutine("Flinch");
            StopNamedCoroutine("Blink");

            if (eyeLight != null)
                eyeLight.enabled = false;

            MusicPlayer.StopMusic();

            Destroy(gameObject, 90f);
        }

        public void OnDestroy()
        {
            StopAllCoroutines();
            MusicPlayer.StopMusic();
        }

        public bool IsAttacking => isAttacking;
        public Transform CurrentTarget => currentTarget;
    }
}
