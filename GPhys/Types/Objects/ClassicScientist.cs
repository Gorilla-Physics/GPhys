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
using GPhys.Types.Achievements;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Objects
{
    public class ClassicScientist : GNPC
    {
        public override string NpcClass => "Friendly";

        public enum ScientistHead
        {
            Glasses = 0,
            Einstein = 1,
            Slick = 2,
        }

        public enum ScientistState
        {
            Idle,
            Follow,
            Heal,
            Panic,
            Hide,
            Dead
        }

        public ScientistState currentState = ScientistState.Idle;
        public ScientistState previousState;

        public ScientistHead headType = ScientistHead.Glasses;
        public float walkSpeed = 1.5f;
        public float runSpeed = 3f;
        public float turnSpeed = 3000f;
        public float detectRange = 8f;
        public float loseTargetRange = 18f;
        public float healRange = 1.0f;
        public float healAmount = 25f;
        public float healCooldown = 60f;
        public float panicDuration = 3f;
        public float healDebounce = 2f;

        public AudioClip[] painSounds;
        public AudioClip[] deathSounds;
        public AudioClip[] healSounds;
        public AudioClip[] panicSounds;
        public AudioClip[] idleSounds;
        public AudioClip[] followSounds;
        public AudioClip[] staySounds;
        public AudioSource audioSource;
        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        private Transform playerTransform;
        private float lastHealTime = -100f;
        private float lastPainTime = -100f;
        private float nextStateChangeTime = 0f;
        private bool isHealing = false;
        private bool isPanic = false;
        private Vector3 panicDirection;
        private string currentAnimation = string.Empty;

        public GameObject NeedleObject = null;
        private bool isFollowToggled = false;
        private float lastFollowToggleTime = -100f;
        private float followToggleDebounce = 0.3f;

        public VelocityTracker velocityTracker;

        private Vector3 lastLinearVelocity;
        private float movementThreshold = 0.001f;
        private bool isMoving = false;

        public TalkMonster talkManager;

        private float nextIdleSoundTime = -100f;

        private bool panicAnimPlayed = false;
        private GNPC panicSourceNpc = null;
        private Vector3 panicTargetPosition;
        private float panicRunStartTime = 0f;
        private float panicRunDuration = 2.5f;

        private static GNPC[] npcCache = null;
        private static float npcCacheTime = -100f;
        private const float npcCacheInterval = 2f;

        private float initTime = -1f;

        private NavMeshAgent navAgent;

        protected override void Start()
        {
            isDangerous = false;
            maxHealth = 50f;
            base.Start();

            rb = GetComponent<Rigidbody>();
            if (rb == null) rb = gameObject.AddComponent<Rigidbody>();
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            animator = GetComponentInChildren<Animator>();
            bodyCollider = GetComponent<Collider>();

            navAgent = gameObject.AddComponent<NavMeshAgent>();
            navAgent.agentTypeID = 0;
            navAgent.height = 0.97f;
            navAgent.radius = 0.12f;
            navAgent.speed = walkSpeed;
            navAgent.angularSpeed = 1200f;

            velocityTracker = gameObject.AddComponent<VelocityTracker>();

            talkManager = gameObject.AddComponent<TalkMonster>();
            talkManager.audioSource = audioSource;
            talkManager.jawBone = FindBone("MouthParent");
            talkManager.Init();

            if (GorillaTagger.Instance != null)
                playerTransform = GlobalGorillaTransform;

            currentState = ScientistState.Idle;
            NeedleObject = FindBone("scientist_needle")?.gameObject;

            headType = (ScientistHead)UnityEngine.Random.Range(0, 3);

            Transform nerdHead = FindBone("dc_sci_(head_NERD)");
            Transform einsteinHead = FindBone("dc_sci_(head_EINSTEIN)");
            Transform slickHead = FindBone("dc_sci_(head_SLICK)");
            if (nerdHead != null) nerdHead.gameObject.SetActive(headType == ScientistHead.Glasses);
            if (einsteinHead != null) einsteinHead.gameObject.SetActive(headType == ScientistHead.Einstein);
            if (slickHead != null) slickHead.gameObject.SetActive(headType == ScientistHead.Slick);

            Transform headModel;
            switch (headType)
            {
                case ScientistHead.Glasses:
                    headModel = nerdHead;
                    break;

                case ScientistHead.Einstein:
                    headModel = einsteinHead;
                    break;

                case ScientistHead.Slick:
                    headModel = slickHead;
                    break;

                default:
                    headModel = nerdHead;
                    break;
            }

            this.RagdollCounterpart = PrecacheAsset<GameObject>("ClassicScientistRagdoll_P");
            this.CustomRagdollManag += (gameobject) =>
            {
                GameObject obj = (GameObject)gameobject;
                Rigidbody baseRB = FindBone("Bip01 Pelvis", obj.transform)?.GetComponent<Rigidbody>();
                baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                // set head type in ragdoll
                Transform ragdollNerdHead = FindBone("dc_sci_(head_NERD)", obj.transform);
                Transform ragdollEinsteinHead = FindBone("dc_sci_(head_EINSTEIN)", obj.transform);
                Transform ragdollSlickHead = FindBone("dc_sci_(head_SLICK)", obj.transform);
                if (ragdollNerdHead != null) ragdollNerdHead.gameObject.SetActive(headType == ScientistHead.Glasses);
                if (ragdollEinsteinHead != null) ragdollEinsteinHead.gameObject.SetActive(headType == ScientistHead.Einstein);
                if (ragdollSlickHead != null) ragdollSlickHead.gameObject.SetActive(headType == ScientistHead.Slick);

                FindBone("dc_sci_(headless_body)").gameObject.SetActive(false); // Disable original model

                // disable og head mod
                headModel.gameObject.SetActive(false);

                // disable scientist_needle on both models
                Transform ragdollNeedle = FindBone("scientist_needle", obj.transform);
                if (ragdollNeedle != null)
                    ragdollNeedle.gameObject.SetActive(false);
                FindBone("scientist_needle").gameObject.SetActive(false);

                obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                {
                    renderer.updateWhenOffscreen = true;
                });

                Destroy(obj.GetComponent<CapsuleCollider>());
                Destroy(obj.GetComponent<Rigidbody>());
            };

            lastLinearVelocity = velocityTracker.LinearVelocity;
            HandleStateChange();

            initTime = Time.time;
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<ScientistState>(newState, out ScientistState parsedState))
            {
                currentState = parsedState;
                HandleStateChange();
            }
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
            if (isDead) return;

            UpdateMovementTracking();
            UpdateTargetDetection();
            UpdateState();
            HandleCurrentState();
            UpdateIdleSound();

            if (currentState != previousState)
            {
                HandleStateChange();
                previousState = currentState;
            }
        }

        private float lastMovementCheckTime = -100f;

        private void UpdateMovementTracking()
        {
            if (velocityTracker == null || Time.time - lastMovementCheckTime < 0.7f)
                return;

            lastIsMoving = isMoving;
            Vector3 currentVelocity = velocityTracker.LinearVelocity;
            isMoving = currentVelocity.sqrMagnitude > movementThreshold * movementThreshold;
            lastMovementCheckTime = Time.time;
        }

        private void UpdateTargetDetection()
        {
            if (playerTransform == null && GorillaTagger.Instance != null)
                playerTransform = GlobalGorillaTransform;

            if (playerTransform != null && ControllerInputPoller.instance.rightControllerPrimaryButton && Time.time - lastFollowToggleTime > followToggleDebounce)
            {
                isFollowToggled = !isFollowToggled;
                lastFollowToggleTime = Time.time;
                if (isFollowToggled)
                {
                    currentState = ScientistState.Follow;
                    HandleStateChange();
                    previousState = ScientistState.Idle;
                    PlaySound(followSounds);
                }
                else
                {
                    currentState = ScientistState.Idle;
                    HandleStateChange();
                    previousState = ScientistState.Follow;
                    PlaySound(staySounds);
                }
            }
        }

        private float lastDeadNpcCheckTime = -100f;

        private void UpdateState()
        {
            previousState = currentState;

            switch (currentState)
            {
                case ScientistState.Idle:
                    if (isFollowToggled && playerTransform != null && Vector3.SqrMagnitude(transform.position - playerTransform.position) < detectRange * detectRange)
                    {
                        currentState = ScientistState.Follow;
                    }
                    break;

                case ScientistState.Follow:
                    if (!isFollowToggled || playerTransform == null || Vector3.SqrMagnitude(transform.position - playerTransform.position) > loseTargetRange * loseTargetRange)
                    {
                        currentState = ScientistState.Idle;
                    }
                    else if (CanHealPlayer())
                    {
                        currentState = ScientistState.Heal;
                    }
                    break;

                case ScientistState.Heal:
                    break;

                case ScientistState.Panic:
                    break;
            }

            if (currentState != ScientistState.Heal && currentState != ScientistState.Panic && Time.time - lastDeadNpcCheckTime > 2f)
            {
                if (initTime < 0f || Time.time - initTime < 2f)
                    return;

                lastDeadNpcCheckTime = Time.time;
                if (npcCache == null || Time.time - npcCacheTime > npcCacheInterval)
                {
                    npcCache = Plugin.EmulateFindGNPC();
                    npcCacheTime = Time.time;
                }
                var selfPos = transform.position;
                for (int i = 0, count = npcCache.Length; i < count; i++)
                {
                    var npc = npcCache[i];
                    if (npc == null || npc == this || !npc.IsDangerous)
                        continue;

                    if (Vector3.SqrMagnitude(selfPos - npc.transform.position) < detectRange * detectRange)
                    {
                        currentState = ScientistState.Panic;
                        panicSourceNpc = npc;
                        panicAnimPlayed = false;
                        Debug.Log($"Scientist: Detected NPC {npc.name} nearby, entering Panic state.");
                        break;
                    }
                }
            }
        }

        protected override void HandleStateChange()
        {
            switch (currentState)
            {
                case ScientistState.Idle:
                    PlayAnim("scientist_qc_skeleton_idle1");
                    nextIdleSoundTime = Time.time + UnityEngine.Random.Range(5f, 20f);
                    if (NeedleObject != null)
                        NeedleObject.SetActive(false);
                    break;

                case ScientistState.Follow:
                    PlayAnim(isMoving ? "scientist_walk" : "scientist_qc_skeleton_idle1");
                    if (NeedleObject != null)
                        NeedleObject.SetActive(false);
                    break;

                case ScientistState.Heal:
                    PlayAnim("scientist_heal");
                    PlaySound(healSounds);
                    if (NeedleObject != null)
                        NeedleObject.SetActive(true);
                    lastHealTime = Time.time;
                    break;

                case ScientistState.Panic:
                    panicAnimPlayed = false;
                    isPanic = false;
                    PlayAnim("scientist_panic");
                    PlaySound(panicSounds);
                    nextStateChangeTime = Time.time + panicDuration;
                    if (NeedleObject != null)
                        NeedleObject.SetActive(false);
                    break;

                case ScientistState.Hide:
                    PlayAnim("scientist.qc_skeleton_crouch_idle");
                    if (NeedleObject != null)
                        NeedleObject.SetActive(false);
                    break;

                case ScientistState.Dead:
                    PlayAnim("scientist_death");
                    PlaySound(deathSounds);
                    break;
            }
        }

        public bool lastIsMoving = false;

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case ScientistState.Idle:
                    break;

                case ScientistState.Follow:
                    if (playerTransform != null && rb != null)
                    {
                        if (!isHealing)
                        {
                            //MoveTowards(playerTransform.position, walkSpeed);
                            //ImprovedLookAt(playerTransform.position, turnSpeed);
                            Vector3 targ = playerTransform.position;
                            NavMesh.SamplePosition(targ, out NavMeshHit hit, 1f, NavMesh.AllAreas);
                            navAgent.SetDestination(hit.position);
                        }
                        if (lastIsMoving != isMoving)
                        {
                            PlayAnim(isMoving ? "scientist_walk" : "scientist_qc_skeleton_idle1");
                        }
                    }
                    break;

                case ScientistState.Heal:
                    if (playerTransform == null || rb == null) return;
                    rb.velocity = Vector3.zero;
                    ImprovedLookAt(playerTransform.position, turnSpeed);
                    if (!isHealing && Time.time - lastHealTime > healDebounce)
                        StartNamedCoroutine("HealPlayer", HealPlayerRoutine());
                    break;

                case ScientistState.Panic:
                    if (!panicAnimPlayed)
                    {
                        PlayAnim("scientist_panic");
                        PlaySound(panicSounds);
                        rb.velocity = Vector3.zero;
                        panicAnimPlayed = true;
                        panicRunStartTime = Time.time + 1.2f;
                        Vector3 awayDir;
                        if (panicSourceNpc != null)
                        {
                            panicTargetPosition = FindBestEscapePosition(panicSourceNpc.transform.position);
                        }
                        else
                        {
                            // If no threat, just pick a random far position
                            panicTargetPosition = FindBestEscapePosition(transform.position + UnityEngine.Random.onUnitSphere * 5f);
                        }

                        isPanic = false;
                    }
                    else if (Time.time >= panicRunStartTime && !isPanic)
                    {
                        PlayAnim("scientist_qc_skeleton_run");
                        isPanic = true;
                        //rb.velocity = (panicTargetPosition - transform.position).normalized * runSpeed;
                        // use the navmesh instead
                        Vector3 targ = panicTargetPosition;
                        NavMesh.SamplePosition(targ, out NavMeshHit hit, 1f, NavMesh.AllAreas);
                        navAgent.SetDestination(hit.position);
                        navAgent.speed = runSpeed;
                        nextStateChangeTime = Time.time + panicRunDuration;
                    }
                    else if (isPanic)
                    {
                        //rb.velocity = (panicTargetPosition - transform.position).normalized * runSpeed;
                       // ImprovedLookAt(panicTargetPosition, turnSpeed);
                       navAgent.speed = runSpeed;
                        Vector3 targ = panicTargetPosition;
                        NavMesh.SamplePosition(targ, out NavMeshHit hit, 1f, NavMesh.AllAreas);
                        navAgent.SetDestination(hit.position);
                        if (Time.time >= nextStateChangeTime)
                        {
                            rb.velocity = Vector3.zero;
                            currentState = ScientistState.Idle;
                            panicAnimPlayed = false;
                            isPanic = false;
                            panicSourceNpc = null;
                            HandleStateChange();
                        }
                    }
                    break;

                case ScientistState.Hide:
                    if (rb != null)
                        rb.velocity = Vector3.zero;
                    break;

                case ScientistState.Dead:
                    if (rb != null)
                        rb.velocity = Vector3.zero;
                    break;
            }
        }

        private Vector3 FindBestEscapePosition(Vector3 threatPosition, float minDistance = 8f, float maxDistance = 18f, int samples = 16)
        {
            Vector3 bestPosition = transform.position;
            float bestScore = float.MinValue;
            Vector3 origin = transform.position;
            Vector3 awayDir = (origin - threatPosition).normalized;
            float baseY = origin.y;

            for (int i = 0; i < samples; i++)
            {
                // Spread samples in a cone away from the threat, with some randomization
                float angle = (i / (float)samples) * 120f - 60f; // -60 to +60 degrees
                Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);
                Vector3 dir = rot * awayDir;
                float dist = UnityEngine.Random.Range(minDistance, maxDistance);

                // Optionally try some elevation
                float elevation = UnityEngine.Random.value > 0.7f ? UnityEngine.Random.Range(1.5f, 4f) : 0f;

                Vector3 candidate = origin + dir * dist + Vector3.up * elevation;

                // Check if candidate is on NavMesh
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.0f, NavMesh.AllAreas))
                {
                    float distFromThreat = Vector3.Distance(hit.position, threatPosition);
                    float yDiff = hit.position.y - baseY;

                    // Score: prefer farther, and (optionally) higher positions
                    float score = distFromThreat + yDiff * 1.5f;

                    // Optionally, penalize positions that are too close to the threat or too close to the NPC
                    if (distFromThreat < minDistance) score -= 10f;
                    if (Vector3.Distance(hit.position, origin) < 2f) score -= 5f;

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestPosition = hit.position;
                    }
                }
            }

            return bestPosition;
        }


        private void MoveTowards(Vector3 target, float speed)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0;
            float distSqr = dir.sqrMagnitude;
            if (distSqr < 0.25f)
            {
                rb.velocity = Vector3.zero;
                return;
            }
            dir.Normalize();
            rb.velocity = dir * speed;
        }

        private Quaternion _targetRotation;
        private float _turnProgress;
        private Quaternion _startRotation;
        private float _rotationDuration = 0.5f;

        private void ImprovedLookAt(Vector3 targetPosition, float turnSpeed)
        {
            Vector3 dir = targetPosition - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            Quaternion targetRot = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRot,
                turnSpeed * Time.deltaTime
            );
        }

        private void StartRotation(Vector3 targetPosition, float duration)
        {
            Vector3 dir = targetPosition - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            _startRotation = transform.rotation;
            _targetRotation = Quaternion.LookRotation(dir);
            _turnProgress = 0f;
            _rotationDuration = duration;
        }

        private void UpdateSlerpTurn()
        {
            if (_turnProgress < 1f)
            {
                _turnProgress += Time.deltaTime / _rotationDuration;
                transform.rotation = Quaternion.Slerp(
                    _startRotation,
                    _targetRotation,
                    Mathf.Clamp01(_turnProgress)
                );
            }
        }

        private void PlayAnim(string animName)
        {
            if (animator != null && !string.IsNullOrEmpty(animName))
            {
                if (currentAnimation == animName) return;
                animator.CrossFade(animName, 0.2f);
                currentAnimation = animName;
            }
        }

        private void PlaySound(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0 || audioSource == null) return;
            int idx = clips.Length == 1 ? 0 : UnityEngine.Random.Range(0, clips.Length);
            AudioClip clip = clips[idx];
            if (clip != null)
            {
                audioSource.PlayOneShot(clip);
                VRGUI.Instance.ShowCaptionsText(clip.name, Color.white, clip.length);
            }
        }

        private bool CanHealPlayer()
        {
            if (playerTransform == null) return false;
            if (Time.time - lastHealTime < healCooldown) return false;
            float distSqr = Vector3.SqrMagnitude(transform.position - playerTransform.position);
            return distSqr < healRange * healRange && GTHealth.Instance.GetHealthPercentage(0, 1) < 0.5f;
        }

        private System.Collections.IEnumerator HealPlayerRoutine()
        {
            isHealing = true;
            rb.velocity = Vector3.zero;
            yield return new WaitForSeconds(1.2f);
            if (playerTransform != null && Vector3.SqrMagnitude(transform.position - playerTransform.position) < healRange * healRange)
            {
                GTHealth.Instance.Heal(healAmount);
                PlaySound(healSounds);
            }
            yield return new WaitForSeconds(0.5f);
            if (NeedleObject != null)
                NeedleObject.SetActive(false);
            isHealing = false;
            lastHealTime = Time.time;
            currentState = ScientistState.Follow;
        }

        protected override void OnDie()
        {
            currentState = ScientistState.Dead;
            isDead = true;
            PlayAnim("scientist_death");
            AchievementsManager.Instance.AddProgress("ach_troublemaker", 1);
            PlaySound(deathSounds);
            if (rb != null) rb.isKinematic = true;
            if (bodyCollider != null) bodyCollider.enabled = false;
            Destroy(gameObject, 6f);
        }

        private void UpdateIdleSound()
        {
            if (currentState != ScientistState.Idle || audioSource == null || idleSounds == null || idleSounds.Length == 0)
                return;

            if (Time.time >= nextIdleSoundTime)
            {
                PlaySound(idleSounds);
                nextIdleSoundTime = Time.time + UnityEngine.Random.Range(5f, 20f);
            }
        }

        protected override void OnTakeDamage(float damage)
        {
            if (Time.time - lastPainTime > 0.75f)
            {
                lastPainTime = Time.time;
                PlaySound(painSounds);
            }
            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.HumanBlood, this.transform.position, damage * 0.5f, 15, true);
            currentState = ScientistState.Panic;
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}
