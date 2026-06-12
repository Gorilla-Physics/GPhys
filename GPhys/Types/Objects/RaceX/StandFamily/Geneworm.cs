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
using GPhys.Types;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects.RaceX.StandFamily
{
    public class Geneworm : GNPC
    {
        public override string NpcClass => "Xen-DangerousAll";

        private enum State
        {
            Idle,
            Alert,
            MeleeAttack,
            RangedAttack,
            Opening,
            Vulnerable,
            Closing,
            Dead
        }

        private State currentState = State.Idle;

        public float detectionRange = 80f;
        public float meleeRange = 25f;
        public float rangedRange = 120f;
        public float meleeDamage = 60f;
        public float slamKnockback = 1000f;

        public float eyeHealth = 100f;
        public float leftEyeHealth = 100f;
        public float rightEyeHealth = 100f;
        public float orbHealth = 100f;

        public float vulnerableTime = 20f;
        public float respawnCycleTime = 30f;

        public AudioClip[] idleSounds;
        public AudioClip[] alertSounds;
        public AudioClip[] attackSounds;
        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip entrySound;
        public AudioClip eyePainSound;
        public AudioClip finalPainSound;
        public AudioClip finalPainLoopSound;
        public AudioClip finalPainDestroySound;

        public Animator animator;
        public AudioSource audioSource;
        public Transform mouthAttachment;
        public Transform eyeLeftAttachment;
        public Transform eyeRightAttachment;
        public Transform orbAttachment;

        public Light eyeLeftLight;
        public Light eyeRightLight;
        public Light orbLight;
        public ParticleSystem orbEffect;
        public ParticleSystem bloodEffect;

        public static GameObject biotoxinProjectilePrefab;

        private Transform currentTarget;
        private float lastMeleeTime = -100f;
        private float lastRangedTime = -100f;
        private float lastSoundTime = -100f;
        private float lastStateChangeTime = 0f;
        private float vulnerableStartTime = 0f;

        private bool isAttacking = false;
        private bool leftEyeDestroyed = false;
        private bool rightEyeDestroyed = false;
        private bool orbOpen = false;
        private bool canTakeDamage = true;

        private const string ANIM_IDLE = "idle";
        private const string ANIM_ARM = "arm";
        private const string ANIM_MELEE1 = "melee1";
        private const string ANIM_MELEE2 = "melee2";
        private const string ANIM_SPECIAL_ATTACK = "special_attack1";
        private const string ANIM_RANGE_ATTACK = "range_attack1";
        private const string ANIM_PAIN_1 = "pain_1"; // eye 1 right eye
        private const string ANIM_PAIN_2 = "pain_2"; // eye 2 left eye
        private const string ANIM_PAIN_3 = "pain_3";
        private const string ANIM_PAIN_4 = "pain_4";
        private const string ANIM_SMALL_FLINCH = "small_flinch";
        private const string ANIM_BIG_FLINCH = "big_flinch";
        private const string ANIM_DEATH = "death";
        private const string ANIMPARAM_PUSSYOPEN = "isPussyOpen"; // amazing name :3 (im into dick though, im gay)

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.6f;

        public Renderer thisRenderer;
        public Texture2D bothEyesOpen;
        public Texture2D leftEyeClosed;
        public Texture2D rightEyeClosed;
        public Texture2D bothEyesClosed;

        public GenewormEye leftEye;
        public GenewormEye rightEye;

        private string currentAnimation = "";

        protected override void Start()
        {
            maxHealth = 10000f; // Boss-tier health, but uses custom damage system
            isDangerous = true;
            isMachineryOrPowerful = true;
            base.Start();

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();

            animator = GetComponentInChildren<Animator>();

            if (mouthAttachment == null)
                mouthAttachment = FindBone("mouth") ?? transform;
            if (eyeLeftAttachment == null)
                eyeLeftAttachment = FindBone("eyeLeft") ?? transform;
            if (eyeRightAttachment == null)
                eyeRightAttachment = FindBone("eyeRight") ?? transform;
            if (orbAttachment == null)
                orbAttachment = FindBone("orfice_attach") ?? transform;

            InitializeLights();
            InitializeEffects();

            leftEye = eyeLeftAttachment.gameObject.AddComponent<GenewormEye>();
            leftEye.isLeft = true;
            leftEye.parentGeneworm = this;
            rightEye = eyeRightAttachment.gameObject.AddComponent<GenewormEye>();
            rightEye.isLeft = false;
            rightEye.parentGeneworm = this;

            orbAttachment.gameObject.AddComponent<GenewormOrb>().parentGeneworm = this;

            leftEyeHealth = eyeHealth;
            rightEyeHealth = eyeHealth;

            lastStateChangeTime = Time.time;
            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);

            orbEffect = orbAttachment.GetComponentInChildren<ParticleSystem>();
            bloodEffect = FindBone("blood_effect")?.GetComponent<ParticleSystem>();

            thisRenderer = FindBone("geneworm_ref2")?.GetComponent<Renderer>();
            if (thisRenderer == null)
                thisRenderer = GetComponentInChildren<Renderer>();

            if (thisRenderer == null)
            {
                Debug.LogError("[Geneworm] Could not find renderer for eye texture assignment.");
                return;
            }

            Material[] mats = thisRenderer.materials;
            if (mats.Length < 3)
            {
                Debug.LogError("[Geneworm] Renderer does not have enough materials for eye texture assignment.");
                return;
            }

            if (bothEyesOpen == null || leftEyeClosed == null || rightEyeClosed == null || bothEyesClosed == null)
            {
                Debug.LogError("[Geneworm] One or more eye textures are not assigned.");
                return;
            }

            if (mats[2] == null)
            {
                Debug.LogError("[Geneworm] Material for eye texture assignment is null.");
                return;
            }

            SetEyeTexture(ref mats[2]); // modify material
            thisRenderer.materials = mats; // apply back to renderer

            // Play entry sequence
            StartNamedCoroutine("EntrySequence", EntrySequence());
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        private void InitializeLights()
        {
            if (eyeLeftLight == null)
                eyeLeftLight = CreateEyeLight(eyeLeftAttachment);
            if (eyeRightLight == null)
                eyeRightLight = CreateEyeLight(eyeRightAttachment);
            if (orbLight == null)
                orbLight = CreateOrbLight(orbAttachment);
        }

        private Light CreateEyeLight(Transform parent)
        {
            GameObject lightObj = new GameObject("EyeLight");
            lightObj.transform.SetParent(parent);
            lightObj.transform.localPosition = Vector3.zero;

            Light light = lightObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Color.green;
            light.intensity = 2f;
            light.range = 15f;
            light.enabled = true;

            return light;
        }

        private Light CreateOrbLight(Transform parent)
        {
            GameObject lightObj = new GameObject("OrbLight");
            lightObj.transform.SetParent(parent);
            lightObj.transform.localPosition = Vector3.zero;

            Light light = lightObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Color.red;
            light.intensity = 3f;
            light.range = 20f;
            light.enabled = false;

            return light;
        }

        private void InitializeEffects()
        {
            if (orbEffect == null && orbAttachment != null)
                orbEffect = orbAttachment.GetComponentInChildren<ParticleSystem>();
            if (bloodEffect == null)
                bloodEffect = GetComponentInChildren<ParticleSystem>();
        }

        private IEnumerator EntrySequence()
        {
            canTakeDamage = false;
            PlayAnimation(ANIM_ARM);
            PlaySound(new AudioClip[] { entrySound });

            // Fade in effect
            var renderers = GetComponentsInChildren<Renderer>();
            foreach (var renderer in renderers)
            {
                Color color = renderer.material.color;
                color.a = 0f;
                renderer.material.color = color;
            }

            float fadeTime = 3f;
            float elapsed = 0f;
            while (elapsed < fadeTime)
            {
                elapsed += Time.deltaTime;
                float alpha = elapsed / fadeTime;

                foreach (var renderer in renderers)
                {
                    Color color = renderer.material.color;
                    color.a = alpha;
                    renderer.material.color = color;
                }
                yield return null;
            }

            canTakeDamage = true;
            ChangeState(State.Idle);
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

        private bool openedOrbOnce = false;

        protected override void Think()
        {
            if (isDead || !canTakeDamage)
                return;

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                DetectTargets();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }

            if (animator != null)
            {
                if (orbOpen)
                {
                    if (!openedOrbOnce)
                    {
                        animator.Play("pussyisopen", layer: 1, normalizedTime: 0f);
                        animator.SetLayerWeight(1, 1f);
                    }
                }
                else
                {
                    animator.Play("pussyisclosed", layer: 1, normalizedTime: 0f);
                    animator.SetLayerWeight(1, 0f);
                }
            }

            if (currentTarget != null)
            {
                LookAt(currentTarget.position, 60f);
            }

            UpdateState();
            HandleCurrentState();
            HandleVulnerableState();
            PlayRandomSounds();
        }

        public void SetEyeTexture(ref Material material)
        {
            if (material == null) return;
            if (material.mainTexture == null) return;
            if (bothEyesOpen == null || leftEyeClosed == null || rightEyeClosed == null || bothEyesClosed == null)
                return;
            if (leftEyeDestroyed && rightEyeDestroyed)
            {
                material.mainTexture = bothEyesClosed;
            }
            else if (leftEyeDestroyed)
            {
                material.mainTexture = leftEyeClosed;
            }
            else if (rightEyeDestroyed)
            {
                material.mainTexture = rightEyeClosed;
            }
            else
            {
                material.mainTexture = bothEyesOpen;
            }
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

                if (npc.gameObject.GetComponent<Geneworm>() != null)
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

                float distance = Vector3.Distance(transform.position, target.position);
                if (distance <= detectionRange && distance < closestDistance)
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

        private void UpdateState()
        {
            if (isDead || !canTakeDamage)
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
                    else if (timeSinceStateChange > 2f)
                    {
                        float distance = Vector3.Distance(transform.position, currentTarget.position);

                        if (distance <= meleeRange && Time.time - lastMeleeTime >= 3f)
                        {
                            newState = State.MeleeAttack;
                        }
                        else if (distance <= rangedRange && Time.time - lastRangedTime >= 4f)
                        {
                            newState = State.RangedAttack;
                        }
                    }
                    break;

                case State.MeleeAttack:
                case State.RangedAttack:
                    if (!isAttacking)
                        newState = currentTarget != null ? State.Alert : State.Idle;
                    break;

                case State.Vulnerable:
                    if (!orbOpen || Time.time - vulnerableStartTime >= vulnerableTime)
                    {
                        newState = State.Closing;
                    }
                    break;

                case State.Closing:
                    if (!isAttacking)
                    {
                        ResetEyeHealth();
                        newState = State.Alert;
                    }
                    break;
            }

            if (newState != currentState)
                ChangeState(newState);
        }

        private void ChangeState(State newState)
        {
            if (currentState == newState)
                return;

            if (thisRenderer == null)
            {
                Debug.LogError("[Geneworm] Could not find renderer for eye texture assignment.");
                return;
            }

            Material[] mats = thisRenderer.materials;
            if (mats.Length < 3)
            {
                Debug.LogError("[Geneworm] Renderer does not have enough materials for eye texture assignment.");
                return;
            }

            if (bothEyesOpen == null || leftEyeClosed == null || rightEyeClosed == null || bothEyesClosed == null)
            {
                Debug.LogError("[Geneworm] One or more eye textures are not assigned.");
                return;
            }

            if (mats[2] == null)
            {
                Debug.LogError("[Geneworm] Material for eye texture assignment is null.");
                return;
            }

            SetEyeTexture(ref mats[2]); // modify material
            thisRenderer.materials = mats; // apply back to renderer

            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("RangedAttack");
            StopNamedCoroutine("VulnerableLoop");

            currentState = newState;
            lastStateChangeTime = Time.time;

            HandleStateChange();
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case State.Idle:
                    PlayAnimation(ANIM_IDLE);
                    break;

                case State.Alert:
                    PlayAnimation(ANIM_IDLE);
                    break;

                case State.MeleeAttack:
                    StartNamedCoroutine("MeleeAttack", PerformMeleeAttack());
                    break;

                case State.RangedAttack:
                    StartNamedCoroutine("RangedAttack", PerformRangedAttack());
                    break;

                case State.Opening:
                    StartNamedCoroutine("OpenSequence", OpenOrbSequence());
                    break;

                case State.Vulnerable:
                    StartNamedCoroutine("VulnerableLoop", VulnerableLoop());
                    break;

                case State.Closing:
                    StartNamedCoroutine("CloseSequence", CloseOrbSequence());
                    break;
            }
        }

        private void HandleCurrentState()
        {
            if (currentTarget != null && (currentState == State.Alert || currentState == State.Idle))
            {
                LookAt(currentTarget.position, 30f);
            }
        }

        private void HandleVulnerableState()
        {
            if (orbOpen && currentState == State.Vulnerable)
            {
                // Spawn shock troopers periodically
                if (Time.time % 8f < 0.1f)
                {
                    SpawnShockTrooper();
                }
            }
        }

        private IEnumerator PerformMeleeAttack()
        {
            isAttacking = true;
            lastMeleeTime = Time.time;

            if (currentTarget != null)
            {
                Vector3 direction = (currentTarget.position - transform.position).normalized;

                string attackAnim;
                if (UnityEngine.Random.value < 0.3f)
                {
                    attackAnim = ANIM_SPECIAL_ATTACK;
                }
                else
                {
                    attackAnim = UnityEngine.Random.value < 0.5f ? ANIM_MELEE1 : ANIM_MELEE2;
                }

                PlayAnimation(attackAnim);
                PlaySound(attackSounds);

                LookAt(currentTarget.position, 60f);

                yield return new WaitForSeconds(1f);

                ExecuteMeleeAttack();

                yield return new WaitForSeconds(1.5f);
            }

            isAttacking = false;
        }

        private void ExecuteMeleeAttack()
        {
            if (currentTarget == null)
                return;

            float distance = Vector3.Distance(transform.position, currentTarget.position);
            if (distance <= meleeRange)
            {
                if (currentTarget.root == GorillaTagger.Instance.transform.root)
                {
                    GTHealth.Instance.Damage(meleeDamage, GTHealth.DamageType.Slash, "Geneworm");

                    Vector3 knockback = (currentTarget.position - transform.position).normalized;
                    knockback.y = 0.8f;
                    GTHealth.Instance.DoLaunch(knockback * slamKnockback);
                }
                else if (currentTarget.TryGetComponent(out GNPC npc))
                {
                    npc.TakeDamage(meleeDamage, "Geneworm");
                }

                BloodSystem.SplashBlood(currentTarget.position);
            }
        }

        private IEnumerator PerformRangedAttack()
        {
            isAttacking = true;
            lastRangedTime = Time.time;

            PlayAnimation(ANIM_RANGE_ATTACK);
            PlaySound(attackSounds);

            if (currentTarget != null)
                LookAt(currentTarget.position, 60f);

            // Multiple biotoxin shots
            for (int i = 0; i < 30; i++)
            {
                yield return new WaitForSeconds(0.1f);

                if (biotoxinProjectilePrefab != null && currentTarget != null)
                {
                    FireBiotoxinProjectile();
                }
            }

            yield return new WaitForSeconds(1f);

            isAttacking = false;
        }

        private void FireBiotoxinProjectile()
        {
            if (biotoxinProjectilePrefab == null || currentTarget == null)
                return;

            Vector3 spawnPos = mouthAttachment.position;
            Vector3 targetPos = currentTarget.position;
            Vector3 direction = (targetPos - spawnPos).normalized;

            GameObject projectile = Instantiate(biotoxinProjectilePrefab, spawnPos, Quaternion.LookRotation(direction));
            projectile.AddComponent<BiotoxinProjectile>();

            var rb = projectile.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.velocity = direction * 120f;
                rb.useGravity = false;
            }

            Destroy(projectile, 10f);
        }

        private IEnumerator OpenOrbSequence()
        {
            PlayAnimation(ANIM_PAIN_3);
            PlaySound(new AudioClip[] { finalPainSound });

            // Disable eye lights
            if (eyeLeftLight != null) eyeLeftLight.enabled = false;
            if (eyeRightLight != null) eyeRightLight.enabled = false;

            yield return new WaitForSeconds(2f);

            // Enable orb
            orbOpen = true;
            vulnerableStartTime = Time.time;
            if (orbLight != null) orbLight.enabled = true;
            if (orbEffect != null) orbEffect.Play();

            ChangeState(State.Vulnerable);
        }

        private IEnumerator VulnerableLoop()
        {
            while (orbOpen && currentState == State.Vulnerable)
            {
                PlaySound(new AudioClip[] { finalPainLoopSound });
                yield return new WaitForSeconds(3f);
            }
        }

        private IEnumerator CloseOrbSequence()
        {
            isAttacking = true;

            PlayAnimation(ANIM_PAIN_4);
            PlaySound(new AudioClip[] { finalPainSound });

            // Close orb
            orbOpen = false;
            if (orbLight != null) orbLight.enabled = false;
            if (orbEffect != null) orbEffect.Stop();

            // Spawn shock trooper
            SpawnShockTrooper();

            yield return new WaitForSeconds(3f);

            // Re-enable eyes
            if (eyeLeftLight != null) eyeLeftLight.enabled = true;
            if (eyeRightLight != null) eyeRightLight.enabled = true;

            isAttacking = false;
        }

        private void SpawnShockTrooper()
        {
            if (orbAttachment != null)
            {
                // just annoying, lets not add this, ever
            }
        }

        private void ResetEyeHealth()
        {
            leftEyeHealth = eyeHealth;
            rightEyeHealth = eyeHealth;
            leftEyeDestroyed = false;
            rightEyeDestroyed = false;
        }

        public override void TakeDamage(float damage)
        {
            if (!canTakeDamage || isDead)
                return;

            currentHealth -= damage;

            if (currentHealth <= 0f)
            {
                Die();
                return;
            }

            PlaySound(painSounds);
        }

        public void TakeEyeDamage(float damage, bool isLeftEye)
        {
            if (!canTakeDamage || isDead)
                return;

            if (isLeftEye && !leftEyeDestroyed)
            {
                leftEyeHealth -= damage;
                if (leftEyeHealth <= 0)
                {
                    leftEyeDestroyed = true;
                    if (eyeLeftLight != null) eyeLeftLight.enabled = false;
                    PlayAnimation(ANIM_PAIN_2);
                    PlaySound(new AudioClip[] { eyePainSound });
                }
            }
            else if (!isLeftEye && !rightEyeDestroyed)
            {
                rightEyeHealth -= damage;
                if (rightEyeHealth <= 0)
                {
                    rightEyeDestroyed = true;
                    if (eyeRightLight != null) eyeRightLight.enabled = false;
                    PlayAnimation(ANIM_PAIN_1);
                    PlaySound(new AudioClip[] { eyePainSound });
                }
            }

            if (thisRenderer == null)
            {
                Debug.LogError("[Geneworm] Could not find renderer for eye texture assignment.");
                return;
            }

            Material[] mats = thisRenderer.materials;
            if (mats.Length < 3)
            {
                Debug.LogError("[Geneworm] Renderer does not have enough materials for eye texture assignment.");
                return;
            }

            if (bothEyesOpen == null || leftEyeClosed == null || rightEyeClosed == null || bothEyesClosed == null)
            {
                Debug.LogError("[Geneworm] One or more eye textures are not assigned.");
                return;
            }

            if (mats[2] == null)
            {
                Debug.LogError("[Geneworm] Material for eye texture assignment is null.");
                return;
            }

            SetEyeTexture(ref mats[2]); // modify material
            thisRenderer.materials = mats; // apply back to renderer

            // Check if both eyes are destroyed
            if (leftEyeDestroyed && rightEyeDestroyed && !orbOpen)
            {
                ChangeState(State.Opening);
            }

            bloodEffect.transform.position = isLeftEye ? eyeLeftAttachment.position : eyeRightAttachment.position;
            if (bloodEffect != null)
                bloodEffect.Play();
        }

        public void TakeOrbDamage(float damage)
        {
            if (!canTakeDamage || isDead || !orbOpen)
                return;

            orbHealth -= damage;

            if (orbHealth <= 0)
            {
                PlaySound(new AudioClip[] { finalPainDestroySound });
                PlayAnimation(ANIM_PAIN_4);
                ChangeState(State.Closing);
                orbHealth = 100f; // Reset for next cycle
            }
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

        protected override void OnTakeDamage(float damage)
        {
            // Custom damage handling - override default behavior
        }

        public void LookAt(Vector3 targetPosition, float maxAnglePerSecond)
        {
            LookAt(targetPosition, maxAnglePerSecond, maxAnglePerSecond);
        }

        public void LookAt(Vector3 targetPosition, float maxBodyAnglePerSecond, float maxHeadAnglePerSecond)
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;
            PlayAnimation(ANIM_DEATH);
            PlaySound(deathSounds);

            // Disable all lights
            if (eyeLeftLight != null) eyeLeftLight.enabled = false;
            if (eyeRightLight != null) eyeRightLight.enabled = false;
            if (orbLight != null) orbLight.enabled = false;

            // Stop effects
            if (orbEffect != null) orbEffect.Stop();

            StopNamedCoroutine("EntrySequence");
            StopNamedCoroutine("MeleeAttack");
            StopNamedCoroutine("RangedAttack");
            StopNamedCoroutine("OpenSequence");
            StopNamedCoroutine("VulnerableLoop");
            StopNamedCoroutine("CloseSequence");

            MusicPlayer.StopMusic();

            ScentManager.CreateScent(
                ScentManager.ScentType.Position,
                ScentManager.Scents.DeadBody,
                transform.position,
                10f,
                60,
                true
            );

            Destroy(gameObject, 5f);
        }

        public void OnDestroy()
        {
            StopAllCoroutines();
            MusicPlayer.StopMusic();
        }

        public class GenewormEye : MonoBehaviour
        {
            public bool isLeft;
            public Geneworm parentGeneworm;

            public void TakeDamage(float damage)
            {
                if (parentGeneworm != null)
                {
                    parentGeneworm.TakeEyeDamage(damage, isLeft);
                }
            }
        }

        public class GenewormOrb : MonoBehaviour
        {
            public Geneworm parentGeneworm;

            public void TakeDamage(float damage)
            {
                if (parentGeneworm != null)
                {
                    parentGeneworm.TakeOrbDamage(damage);
                }
            }
        }

        public class BiotoxinProjectile : MonoBehaviour
        {
            public float damage = 40f;
            public float lifetime = 10f;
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
                    GTHealth.Instance.Damage(damage, GTHealth.DamageType.Bullet, "Geneworm");
                }
                else if (hitTransform.TryGetComponent(out GNPC npc))
                {
                    npc.TakeDamage(damage, "Geneworm");
                }
                Destroy(gameObject);
            }
        }

        // Properties for external access
        public bool IsVulnerable => orbOpen;

        public bool LeftEyeDestroyed => leftEyeDestroyed;
        public bool RightEyeDestroyed => rightEyeDestroyed;
        public float LeftEyeHealth => leftEyeHealth;
        public float RightEyeHealth => rightEyeHealth;
        public float OrbHealth => orbHealth;
        public Transform CurrentTarget => currentTarget;
        public bool IsAttacking => isAttacking;
    }
}
