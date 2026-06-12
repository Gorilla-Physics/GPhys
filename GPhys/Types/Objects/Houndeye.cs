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
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

public enum HoundeyeType
{
    Normal,
    Starved,
    Combine,
    Suicidal, // Houndeye will charge at you to explode.
    Knockback // Houndeyes will not inflict damage to you but knocks you off.
}

namespace GPhys.Types.Objects
{
    public class Houndeye : GNPC
    {
        public override string NpcClass => "Xen-DangerousAll";
        public Transform player;

        public float detectRange = 15f;
        public float loseTargetRange = 20f;

        public float walkSpeed = 0.8f;
        public float runSpeed = 4f;
        public float turnSpeed = 8f;

        public float sonicAttackDamage = 50f;
        public float sonicAttackRange = 8f;
        public float sonicAttackCooldown = 0.8f;
        public float chargeTime = 2f;
        public AnimationCurve sonicChargeCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

        public float packCoordinationRange = 12f;
        public float packAttackDelay = 0.5f;

        public AudioSource audioSource;
        public ParticleSystem sonicChargeEffect;
        public Light sonicChargeLight;

        public Animator animator;
        public Rigidbody rb;
        public Collider bodyCollider;

        private bool canAttack = true;
        private Vector3 lastKnownPlayerPosition;
        private float lastSoundTime;
        private const float soundInterval = 4f;
        private float lastStateChangeTime;
        private float patrolStateChangeInterval = 6f;
        private float chargeStartTime;

        private static List<Houndeye> allHoundeyes = new List<Houndeye>();
        private List<Houndeye> nearbyPack = new List<Houndeye>();
        private bool isPackLeader = false;
        private float lastPackUpdate = 0f;
        private const float packUpdateInterval = 1f;
        private float lastExpensiveUpdate = 0f;
        private const float expensiveUpdateInterval = 0.1f;

        private enum State
        { Idle, Patrol, Alert, Chasing, Charging, SonicAttack, Dead }

        private State currentState = State.Idle;
        private State previousState;
        public HoundeyeType houndeyeType = HoundeyeType.Normal;

        private Vector3 patrolDirection;
        private float patrolDirectionChangeTime;

        public static List<Transform> sharedPotentialTargets = new List<Transform>(32);
        private static float lastGlobalTargetScanTime = -100f;
        private static readonly float globalTargetScanInterval = 0.3f;
        private static readonly List<GNPC> cachedNPCs = new List<GNPC>(64);
        private static float lastNPCCacheTime = -100f;
        private static readonly float npcCacheInterval = 0.5f;
        private float individualTargetCheckTime;
        private readonly float individualTargetCheckInterval = 0.5f;

        private float spawnTime;
        private const float suicidalExplosionDelay = 1.2f;
        private const float suicidalExplosionRange = 2.1f;

        // Mind control variables
        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 4f;
        private bool mindControlAttacking = false;
        private Transform fallbackTarget;
        private bool mindControlChargeDebounce = false;

        protected override void Start()
        {
            maxHealth = 35f;
            base.Start();

            spawnTime = Time.time; // Track when this houndeye was spawned

            rb = GetComponent<Rigidbody>();
            audioSource = GetComponent<AudioSource>();

            lastStateChangeTime = Time.time;
            patrolDirection = transform.forward;
            patrolDirectionChangeTime = Time.time + UnityEngine.Random.Range(3f, 8f);

            allHoundeyes.RemoveAll(h => h == null);
            allHoundeyes.Add(this);

            if (sonicChargeLight != null)
            {
                sonicChargeLight.enabled = false;
            }

            if (rb != null)
            {
                rb.freezeRotation = true;
                rb.useGravity = true;
            }

            Debug.Log($"Houndeye of type [{houndeyeType}] spawned.");

            // Set mind control camera parameters
            cameraDistance = 8f;
            cameraHeight = 1f;

            // Create fallback target for mind control
            fallbackTarget = new GameObject("HoundeyeFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            if (houndeyeType != HoundeyeType.Suicidal)
            {
                this.RagdollCounterpart = houndeyeType == HoundeyeType.Normal ? Plugin.Instance.HoundeyeCounterpart : Plugin.Instance.KBHoundeyeCounterpart;
                this.CustomRagdollManag += (gameobject) =>
                {
                    GameObject obj = (GameObject)gameobject;
                    if (houndeyeType == HoundeyeType.Normal)
                    {
                        Rigidbody baseRB = FindBone("ROOT", obj.transform)?.GetComponent<Rigidbody>();
                        baseRB.AddForce(rb.linearVelocity, ForceMode.VelocityChange);

                        FindBone("houndeye").gameObject.SetActive(false); // Disable original model
                        FindBone("houndeye_eye").gameObject.SetActive(false); // Disable original model
                    }
                    else if (houndeyeType == HoundeyeType.Starved)
                    {
                    }
                    else if (houndeyeType == HoundeyeType.Combine)
                    {
                    }
                    else if (houndeyeType == HoundeyeType.Knockback)
                    {
                        // houndeye_knockback.smd and houndeye_knockback_eye.smd need to be disabled
                        FindBone("houndeye_knockback.smd").gameObject.SetActive(false); // Disable original model
                        FindBone("houndeye_knockback_eye.smd").gameObject.SetActive(false); // Disable original model
                    }

                    obj.GetComponentsInChildren<SkinnedMeshRenderer>().ForEach((renderer) =>
                    {
                        renderer.updateWhenOffscreen = true;
                    });

                    Destroy(obj.GetComponent<CapsuleCollider>());
                    Destroy(obj.GetComponent<Rigidbody>());

                    Destroy(this.gameObject.GetComponent<Rigidbody>());
                    Destroy(this.gameObject.GetComponent<CapsuleCollider>());
                };
            }

            sonicChargeEffect = FindBone("vfx_Shockwave_01").GetComponent<ParticleSystem>();

            individualTargetCheckTime = Time.time + UnityEngine.Random.Range(0f, individualTargetCheckInterval);
        }

        public override void HandleMindControlCameraInput()
        {
            if (!mindControl || mindControlCamera == null)
                return;

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null)
                return;

            Vector2 mouseDelta = mouse.delta.ReadValue();

            cameraYaw += mouseDelta.x * mouseSensitivity * Time.deltaTime * 10f;
            cameraPitch -= mouseDelta.y * mouseSensitivity * Time.deltaTime * 10f;

            cameraPitch = Mathf.Clamp(cameraPitch, minPitch, maxPitch);

            CalculateTargetCameraPosition();

            float scroll = mouse.scroll.ReadValue().y;
            if (scroll != 0f)
            {
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 0.5f, 4f, 12f);
            }
        }

        private void HandleMindControlInput()
        {
            if (!mindControl) return;
            if (isCharging) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard == null) return;

            Vector3 movementInput = Vector3.zero;

            if (keyboard.wKey.isPressed) movementInput.z += 1f;
            if (keyboard.sKey.isPressed) movementInput.z -= 1f;
            if (keyboard.aKey.isPressed) movementInput.x -= 1f;
            if (keyboard.dKey.isPressed) movementInput.x += 1f;

            mindControlMovementInput = movementInput.normalized;

            bool isShiftHeld = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;

            if (mindControlMovementInput.magnitude > 0.1f)
            {
                if (isShiftHeld)
                {
                    currentState = State.Chasing;
                    mindControlSpeed = runSpeed;
                }
                else
                {
                    currentState = State.Patrol;
                    mindControlSpeed = walkSpeed;
                }
            }
            else
            {
                currentState = State.Idle;
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null)
            {
                mindControlAttacking = mouse.leftButton.isPressed;

                if (mindControlAttacking && !mindControlChargeDebounce)
                {
                    mindControlChargeDebounce = true;
                    currentState = State.Charging;
                    StartNamedCoroutine("ChargeAttack", ChargeAttack());
                }
                else if (!mindControlAttacking)
                {
                    mindControlChargeDebounce = false;
                }
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl) return;
            if (isCharging) return;

            if (mindControlMovementInput.magnitude > 0.1f && mindControlCamera != null)
            {
                Vector3 cameraForward = mindControlCamera.transform.forward;
                Vector3 cameraRight = mindControlCamera.transform.right;

                cameraForward.y = 0;
                cameraForward.Normalize();
                cameraRight.y = 0;
                cameraRight.Normalize();

                Vector3 worldMovement = (cameraForward * mindControlMovementInput.z +
                                       cameraRight * mindControlMovementInput.x);

                Vector3 movement = worldMovement * mindControlSpeed * Time.deltaTime;
                transform.position += movement;

                if (worldMovement.sqrMagnitude > 0.01f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(worldMovement, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
                }
            }
        }

        private Transform FindNearestGNPCForAttack()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;
            float sonicAttackRangeSqr = sonicAttackRange * sonicAttackRange;

            for (int i = 0; i < Plugin.SpawnedGNPCs_GNPCType.Count; i++)
            {
                var npc = Plugin.SpawnedGNPCs_GNPCType[i];
                if (npc == null || npc.IsDead || npc == this) continue;

                float distSqr = (npc.transform.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < sonicAttackRangeSqr)
                {
                    minDistSqr = distSqr;
                    nearest = npc.transform;
                }
            }

            return nearest;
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

        protected override void OnDestroy()
        {
            allHoundeyes.Remove(this);
            if (fallbackTarget != null)
            {
                Destroy(fallbackTarget.gameObject);
            }
            base.OnDestroy();
        }

        protected override void Update()
        {
            if (isDead) return;

            base.Update();

            // Handle mind control
            if (mindControl)
            {
                if (mindControlCamera == null)
                {
                    CreateMindControlCamera();
                }
                HandleMindControlCameraInput();
                HandleMindControlInput();
                HandleMindControlMovement();

                // Set fallback target for mind control
                if (mindControlCamera != null)
                {
                    Vector3 forwardPosition = transform.position + transform.forward * 8f;
                    if (fallbackTarget != null)
                    {
                        fallbackTarget.position = forwardPosition;
                        player = fallbackTarget;
                    }
                }

                // Handle mind control attack targeting
                if (mindControlAttacking)
                {
                    var nearestGNPC = FindNearestGNPCForAttack();
                    if (nearestGNPC != null)
                    {
                        player = nearestGNPC;
                    }
                }

                // Handle state for mind control
                HandleState(0f);
                PlayRandomSounds();
                return;
            }
            else
            {
                if (mindControlCamera != null)
                {
                    DestroyMindControlCamera();
                }
            }

            // Handle suicidal explosion logic
            if (houndeyeType == HoundeyeType.Suicidal && Time.time - spawnTime >= suicidalExplosionDelay)
            {
                if (player != null && Vector3.Distance(transform.position, player.position) <= suicidalExplosionRange)
                {
                    DealDamageToPlayer(60f);
                    OnDie();
                    return;
                }
            }

            UpdateGlobalTargetCache();

            if (Time.time >= individualTargetCheckTime)
            {
                player = FindNearestTarget();
                individualTargetCheckTime = Time.time + individualTargetCheckInterval;
            }
            if (player == null)
            {
                if (currentState != State.Idle && currentState != State.Patrol)
                {
                    ChangeState(State.Idle);
                }
                else if (currentState == State.Idle && Time.time - lastStateChangeTime > patrolStateChangeInterval)
                {
                    ChangeState(State.Patrol);
                }
                else if (currentState == State.Patrol && Time.time - lastStateChangeTime > patrolStateChangeInterval)
                {
                    ChangeState(State.Idle);
                }
                HandleState(0f);
                canAttack = true; // Reset attack state if no player is found
                return;
            }

            if (curreentSATime < Time.time)
            {
                canAttack = true;
            }

            if (Time.time - lastExpensiveUpdate >= expensiveUpdateInterval)
            {
                UpdatePackBehavior();
                lastExpensiveUpdate = Time.time;
            }

            float distanceToPlayer = GetDistanceToPlayer();
            UpdateState(distanceToPlayer);
            HandleState(distanceToPlayer);
            PlayRandomSounds();
        }

        public override void FixedUpdate()
        {
            if (isDead) return;

            base.FixedUpdate();

            if (mindControl && mindControlCamera != null)
            {
                CalculateTargetCameraPosition();
                UpdateMindControlCameraPosition();
            }
        }

        protected override void Think()
        {
            if (isDead) return;
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }

        protected override void OnTakeDamage(float damage)
        {
            PlaySound(Plugin.Instance.HoundeyedeathSounds);
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                ChangeState(parsedState);
            }
        }

        protected override void OnDie()
        {
            ChangeState(State.Dead);
            SetAnimation("houndeye_death");
            PlaySound(Plugin.Instance.HoundeyedeathSounds);

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            if (houndeyeType == HoundeyeType.Suicidal)
            {
                Transform shockwave = FindBone("vfx_Shockwave_01");
                shockwave.SetParent(null);
                var ps = shockwave.GetComponent<ParticleSystem>();
                ps.Play();
                Destroy(gameObject, 0.005f);
            }

            if (bodyCollider != null)
            {
                bodyCollider.enabled = false;
            }

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            Destroy(gameObject, 3f);
        }

        private void UpdatePackBehavior()
        {
            if (Time.time - lastPackUpdate < packUpdateInterval) return;
            lastPackUpdate = Time.time;

            allHoundeyes.RemoveAll(h => h == null || h.isDead);
            nearbyPack.Clear();

            foreach (var houndeye in allHoundeyes)
            {
                if (houndeye != this && houndeye != null && !houndeye.isDead)
                {
                    float distance = Vector3.Distance(transform.position, houndeye.transform.position);
                    if (distance <= packCoordinationRange)
                    {
                        nearbyPack.Add(houndeye);
                    }
                }
            }

            isPackLeader = nearbyPack.Count > 0 && IsClosestToPackCenter();
        }

        private bool IsClosestToPackCenter()
        {
            if (nearbyPack.Count == 0) return false;

            Vector3 packCenter = GetPackCenter();
            float myDistanceToCenter = Vector3.Distance(transform.position, packCenter);

            foreach (var houndeye in nearbyPack)
            {
                if (houndeye == null) continue;
                float theirDistance = Vector3.Distance(houndeye.transform.position, packCenter);
                if (theirDistance < myDistanceToCenter)
                    return false;
            }

            return true;
        }

        private Vector3 GetPackCenter()
        {
            Vector3 center = transform.position;
            int validCount = 1;

            foreach (var houndeye in nearbyPack)
            {
                if (houndeye != null)
                {
                    center += houndeye.transform.position;
                    validCount++;
                }
            }
            return center / validCount;
        }

        private void UpdateState(float distanceToPlayer)
        {
            if (mindControl) return; // Skip state updates during mind control

            State newState = currentState;
            bool isAlone = allHoundeyes.Count == 1;

            // Suicidal houndeyes cannot charge or attack, only chase
            if (houndeyeType == HoundeyeType.Suicidal)
            {
                switch (currentState)
                {
                    case State.Idle:
                        if (CanSeePlayer() && distanceToPlayer <= 96f)
                        {
                            newState = State.Chasing;
                        }
                        else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.4f)
                        {
                            newState = State.Patrol;
                        }
                        break;

                    case State.Patrol:
                        if (CanSeePlayer() && distanceToPlayer <= 96f)
                        {
                            newState = State.Chasing;
                        }
                        else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.3f)
                        {
                            newState = State.Idle;
                        }
                        break;

                    case State.Alert:
                        if (distanceToPlayer <= 96f)
                        {
                            newState = State.Chasing;
                        }
                        else if (distanceToPlayer > loseTargetRange)
                        {
                            newState = State.Idle;
                        }
                        break;

                    case State.Chasing:
                        if (distanceToPlayer > 360f)
                        {
                            newState = State.Idle;
                        }
                        // Suicidal houndeyes don't change to charging state
                        break;

                    case State.Charging:
                    case State.SonicAttack:
                        // Should never be in these states for suicidal type
                        newState = State.Chasing;
                        break;
                }

                if (newState != currentState)
                {
                    ChangeState(newState);
                }
                return;
            }

            // Original logic for non-suicidal types
            switch (currentState)
            {
                case State.Idle:
                    if (isAlone)
                    {
                        if (CanSeePlayer() && distanceToPlayer <= 96f)
                        {
                            newState = State.Chasing;
                        }
                    }
                    else
                    {
                        if (CanSeePlayer() && distanceToPlayer <= 160f && UnityEngine.Random.Range(0f, 1f) < 0.5f)
                        {
                            newState = State.Chasing;
                        }
                        else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.4f)
                        {
                            newState = State.Patrol;
                        }
                    }
                    break;

                case State.Patrol:
                    if (isAlone)
                    {
                        if (CanSeePlayer() && distanceToPlayer <= 96f)
                        {
                            newState = State.Chasing;
                        }
                    }
                    else
                    {
                        if (CanSeePlayer() && distanceToPlayer <= 160f && UnityEngine.Random.Range(0f, 1f) < 0.5f)
                        {
                            newState = State.Chasing;
                        }
                        else if (Time.time - lastStateChangeTime > patrolStateChangeInterval && UnityEngine.Random.Range(0f, 1f) < 0.3f)
                        {
                            newState = State.Idle;
                        }
                    }
                    break;

                case State.Alert:
                    if (isAlone)
                    {
                        if (distanceToPlayer <= 96f)
                        {
                            newState = State.Chasing;
                        }
                        else if (distanceToPlayer > loseTargetRange)
                        {
                            newState = State.Idle;
                        }
                    }
                    else
                    {
                        if (distanceToPlayer <= 160f && UnityEngine.Random.Range(0f, 1f) < 0.5f)
                        {
                            newState = State.Chasing;
                        }
                        else if (distanceToPlayer > loseTargetRange)
                        {
                            newState = State.Idle;
                        }
                    }
                    break;

                case State.Chasing:
                    if (isAlone)
                    {
                        if (distanceToPlayer > 360f)
                        {
                            newState = State.Idle;
                        }
                        else if (distanceToPlayer <= 48f && canAttack && isGrounded)
                        {
                            newState = State.Charging;
                        }
                        else if (distanceToPlayer <= 10 && canAttack)
                        {
                            newState = State.Charging;
                        }
                    }
                    else
                    {
                        if (distanceToPlayer > 440f)
                        {
                            newState = State.Idle;
                        }
                        else if (distanceToPlayer <= 48f && canAttack && isGrounded)
                        {
                            newState = State.Charging;
                        }
                    }
                    break;

                case State.Charging:
                    break;

                case State.SonicAttack:
                    break;
            }

            if (newState != currentState)
            {
                ChangeState(newState);
            }
        }

        private void ChangeState(State newState)
        {
            StopNamedCoroutine("ChargeAttack");
            StopNamedCoroutine("SonicAttack");

            if (sonicChargeLight != null)
            {
                sonicChargeLight.enabled = false;
            }

            previousState = currentState;
            currentState = newState;
            lastStateChangeTime = Time.time;

            switch (newState)
            {
                case State.Patrol:
                    patrolDirection = Quaternion.Euler(0, UnityEngine.Random.Range(-45f, 45f), 0) * transform.forward;
                    patrolDirectionChangeTime = Time.time + UnityEngine.Random.Range(3f, 8f);
                    break;

                case State.Charging:
                    StartNamedCoroutine("ChargeAttack", ChargeAttack());
                    break;

                case State.SonicAttack:
                    StartNamedCoroutine("SonicAttack", PerformSonicAttack());
                    break;
            }
        }

        private bool ShouldInitiatePackAttack()
        {
            if (allHoundeyes.Count == 1)
            {
                if (this.currentState == State.Charging || this.currentState == State.SonicAttack)
                {
                    return false;
                }
                return true;
            }

            if (isPackLeader)
            {
                nearbyPack.RemoveAll(h => h == null || h.isDead);

                foreach (var houndeye in nearbyPack)
                {
                    if (houndeye.currentState == State.Charging || houndeye.currentState == State.SonicAttack)
                    {
                        return false;
                    }
                }
                return true;
            }
            else
            {
                nearbyPack.RemoveAll(h => h == null || h.isDead);

                return true;
            }
        }

        private void HandleState(float distanceToPlayer)
        {
            if (isCharging && mindControl)
                return;
            switch (currentState)
            {
                case State.Idle:
                    SetAnimation("houndeye_skeleton_idle2");
                    if (!mindControl && Random.Range(0, 50) == Random.Range(0, 50))
                    {
                        string[] randomAnims = new string[] { "houndeye_skeleton_idle1", "houndeye_skeleton_idle3", "houndeye_skeleton_idle5", "houndeye_skeleton_idle6", "houndeye_skeleton_idle7", "houndeye_skeleton_idle8" };
                        StartNamedCoroutine("RandomIdleAnim", playRandomAnimAndGoBackToNormalAfter(randomAnims));
                    }
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;

                case State.Patrol:
                    SetAnimation("houndeye_skeleton_walk");
                    if (mindControl)
                    {
                        // Movement handled by HandleMindControlMovement
                    }
                    else
                    {
                        Patrol();
                    }
                    StopNamedCoroutine("RandomIdleAnim");
                    break;

                case State.Alert:
                    SetAnimation("houndeye_skeleton_idle2");
                    if (!mindControl)
                    {
                        LookAt(player.position, turnSpeed);
                    }
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;

                case State.Chasing:
                    SetAnimation("houndeye_skeleton_run");
                    if (mindControl)
                    {
                        // Movement handled by HandleMindControlMovement
                    }
                    else
                    {
                        ChasePlayer();
                    }
                    break;

                case State.Charging:
                    SetAnimation("houndeye_skeleton_attack");
                    if (!mindControl)
                    {
                        LookAt(player.position, turnSpeed);
                    }
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;

                case State.SonicAttack:
                    SetAnimation("houndeye_skeleton_whimper");
                    if (rb != null) rb.velocity = new Vector3(0, rb.velocity.y, 0);
                    break;
            }
        }

        public IEnumerator playRandomAnimAndGoBackToNormalAfter(string[] anims)
        {
            // random anim
            string
                chosenAnim = anims[Random.Range(0, anims.Length)];
            // get length
            float animLength = animator.GetCurrentAnimatorClipInfo(0).FirstOrDefault(info => info.clip.name == chosenAnim).clip.length;
            SetAnimation(chosenAnim);
            yield return new WaitForSeconds(animLength);
            // go back to normal
            SetAnimation("houndeye_skeleton_idle2");
        }

        private void ChasePlayer()
        {
            if (player == null || rb == null) return;

            Vector3 direction = (player.position - transform.position).normalized;
            direction.y = 0;

            if (nearbyPack.Count > 0)
            {
                Vector3 separationForce = Vector3.zero;

                foreach (var houndeye in nearbyPack)
                {
                    if (houndeye == null) continue;

                    Vector3 diff = transform.position - houndeye.transform.position;
                    if (diff.magnitude < 3f && diff.magnitude > 0f)
                    {
                        separationForce += diff.normalized / diff.magnitude;
                    }
                }

                direction = (direction + separationForce * 0.3f).normalized;
            }

            if (Vector3.Distance(transform.position, player.position) > loseTargetRange * 20f)
            {
                ChangeState(State.Idle);
                return;
            }

            if (houndeyeType != HoundeyeType.Suicidal)
            {
                float distance = Vector3.Distance(transform.position, player.position);
                if (distance < sonicAttackRange && canAttack)
                {
                    if (distance <= sonicAttackRange * 0.8f && ShouldInitiatePackAttack())
                    {
                        ChangeState(State.Charging);
                        return;
                    }
                }
            }

            Vector3 targetVelocity = direction * runSpeed;
            targetVelocity.y = rb.velocity.y;
            rb.velocity = targetVelocity;

            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }

            lastKnownPlayerPosition = player.position;
        }

        private void Patrol()
        {
            if (rb == null) return;

            if (Time.time >= patrolDirectionChangeTime)
            {
                patrolDirection = Quaternion.Euler(0, UnityEngine.Random.Range(-120f, 120f), 0) * transform.forward;
                patrolDirectionChangeTime = Time.time + UnityEngine.Random.Range(3f, 8f);
            }

            Vector3 targetVelocity = patrolDirection * walkSpeed;
            targetVelocity.y = rb.velocity.y;
            rb.velocity = targetVelocity;

            if (patrolDirection != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(patrolDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }
        }

        public bool isCharging = false;
        private IEnumerator ChargeAttack()
        {
            if (houndeyeType == HoundeyeType.Suicidal)
            {
                if (Vector3.Distance(this.transform.position, player.position) < 3f)
                {
                    DealDamageToPlayer(60f);
                    OnDie();
                }
                else
                {
                    ChangeState(State.Chasing);
                    yield break;
                }
                yield break;
            }
            isCharging = true;

            chargeStartTime = Time.time;

            if(mindControl)
            {
                SetAnimation("houndeye_skeleton_attack");
            }

            var sound = houndeyeType == HoundeyeType.Normal ? Plugin.Instance.HoundeyechargeSounds[Random.Range(0, Plugin.Instance.HoundeyechargeSounds.Length)] : Plugin.Instance.HoundeyeAltchargeSounds[Random.Range(0, Plugin.Instance.HoundeyeAltchargeSounds.Length)];

            PlaySound(new AudioClip[] { sound });

            float packMultiplier = isPackLeader ? 0f : packAttackDelay;
            float totalChargeTime = sound.length;

            if (houndeyeType == HoundeyeType.Knockback)
            {
                totalChargeTime *= 0.5f; // Knockback houndeyes half charge time
            }

            yield return new WaitForSeconds(totalChargeTime);

            ChangeState(State.SonicAttack);
        }

        private IEnumerator PerformSonicAttack()
        {
            if ((!canAttack && !mindControl) || (player == null && !mindControl))
            {
                ChangeState(State.Chasing);
                yield break;
            }

            canAttack = false;

            if (sonicChargeEffect != null)
            {
                sonicChargeEffect.Play();
            }

            if (sonicChargeLight != null)
            {
                sonicChargeLight.enabled = false;
            }

            if(mindControl)
            {
                SetAnimation("houndeye_skeleton_whimper");
            }

            PlaySound(Plugin.Instance.HoundeyeboomSounds);

            float distanceToPlayer = !mindControl ? GetDistanceToPlayer() : 0f;

            int squadCount = 1 + nearbyPack.Count;
            float squadBonus = 1f + (Mathf.Max(0, squadCount - 1) * 1.1f);
            float baseDamage = sonicAttackDamage * squadBonus;

            if (distanceToPlayer <= sonicAttackRange && !mindControl)
            {
                if (houndeyeType == HoundeyeType.Knockback)
                {
                    Vector3 knockbackDirection = (player.position - transform.position).normalized;
                    knockbackDirection.y = 0.5f; // Add some upward force
                    var playerRb = player.transform.root == GorillaTagger.Instance.transform.root ? GorillaTagger.Instance.rigidbody : player.GetComponent<Rigidbody>();
                    if (playerRb != null)
                    {
                        playerRb.AddForce(knockbackDirection * 500f, ForceMode.Impulse);
                    }
                }
                else
                {
                    float proximityMultiplier = 1f - Mathf.Clamp01(distanceToPlayer / sonicAttackRange);
                    float damage = baseDamage * (0.5f + proximityMultiplier * 0.5f);

                    if (player.transform.root == GorillaTagger.Instance.transform.root)
                    {
                        EZBHaptic.GPhysHaptics.PlayNPCHaptic("houndeye", "sonic");
                        GTHealth.Instance.Damage(damage, GTHealth.DamageType.Sonic, "Houndeye");
                    }
                    else if (player.GetComponent<GNPC>() != null)
                    {
                        var sci = player.GetComponent<GNPC>();
                        sci.TakeDamage(damage, "Houndeye");
                    }
                }
            }
            isCharging = false;
            ChangeState(mindControl ? State.Idle : State.Chasing);
            curreentSATime = Time.time + sonicAttackCooldown;
        }

        public float curreentSATime;

        public float fadeDuration = 1f;

        public IEnumerator manageParticleFade()
        {
            ParticleSystem[] childSystems = sonicChargeEffect.GetComponentsInChildren<ParticleSystem>();
            var shockwaveSystems = new System.Collections.Generic.List<ParticleSystem>();

            foreach (var ps in childSystems)
            {
                if (ps.name.StartsWith("Shockwave"))
                    shockwaveSystems.Add(ps);
            }

            // Cache initial material colors
            Material[] materials = new Material[shockwaveSystems.Count];
            Color[] initialColors = new Color[shockwaveSystems.Count];

            for (int i = 0; i < shockwaveSystems.Count; i++)
            {
                var renderer = shockwaveSystems[i].GetComponent<ParticleSystemRenderer>();
                if (renderer == null) continue;

                // Use material instance to avoid modifying the shared material
                renderer.material = new Material(renderer.material);
                materials[i] = renderer.material;
                initialColors[i] = renderer.material.color;
            }

            float elapsed = 0f;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / fadeDuration);

                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    Color c = initialColors[i];
                    c.a = Mathf.Lerp(initialColors[i].a, 0f, t);
                    materials[i].color = c;
                }

                yield return null;
            }

            // Stop particle systems after fade
            foreach (var ps in shockwaveSystems)
            {
                ps.Stop();
            }
        }

        private void DealDamageToPlayer(float damage)
        {
            if (player.transform.root == GorillaTagger.Instance.transform.root)
            {
                GTHealth.Instance.Damage(damage, GTHealth.DamageType.Sonic, "Houndeye");
            }
        }

        private bool CanSeePlayer()
        {
            if (player == null) return false;

            float distanceToPlayer = Vector3.Distance(transform.position, player.position);
            if (distanceToPlayer > detectRange)
            {
                return false;
            }

            Vector3 directionToPlayer = (player.position - transform.position).normalized;
            float angle = Vector3.Angle(transform.forward, directionToPlayer);
            bool canSee = distanceToPlayer <= detectRange && angle < 120f;
            return canSee;
        }

        private float GetDistanceToPlayer()
        {
            return player != null ? Vector3.Distance(transform.position, player.position) : float.MaxValue;
        }

        private void SetAnimation(string animationName)
        {
            if (animator != null)
            {
                animator.Play(animationName);
            }
        }

        private void PlaySound(AudioClip[] sounds)
        {
            if (houndeyeType == HoundeyeType.Knockback || houndeyeType == HoundeyeType.Suicidal)
            {
                // use alt sounds, try to find them.
                AudioClip[] altSounds = null;
                if (sounds == Plugin.Instance.HoundeyeidleSounds)
                {
                    altSounds = Plugin.Instance.HoundeyeAltidleSounds;
                }
                else if (sounds == Plugin.Instance.HoundeyechargeSounds)
                {
                    altSounds = Plugin.Instance.HoundeyeAltchargeSounds;
                }
                else if (sounds == Plugin.Instance.HoundeyeboomSounds)
                {
                    altSounds = Plugin.Instance.HoundeyeAltboomSounds;
                }
                else if (sounds == Plugin.Instance.HoundeyedeathSounds)
                {
                    altSounds = Plugin.Instance.HoundeyeAltdeathSounds;
                }
                else
                {
                    altSounds = sounds;
                }

                if (audioSource != null && altSounds != null && altSounds.Length > 0)
                {
                    AudioClip clip = altSounds[UnityEngine.Random.Range(0, altSounds.Length)];
                    audioSource.PlayOneShot(clip);
                }

                return;
            }
            if (audioSource != null && sounds != null && sounds.Length > 0)
            {
                AudioClip clip = sounds[UnityEngine.Random.Range(0, sounds.Length)];
                audioSource.PlayOneShot(clip);
            }
        }

        private void PlayRandomSounds()
        {
            if (Time.time - lastSoundTime > soundInterval && UnityEngine.Random.Range(0f, 1f) < 0.15f)
            {
                PlaySound(Plugin.Instance.HoundeyeidleSounds);
                lastSoundTime = Time.time;
            }
        }

        private void DealDamageToTarget()
        {
            if (player == null) return;

            if (player.transform.root == GorillaTagger.Instance.transform.root)
            {
                Debug.Log($"Houndeye [{name}] dealing {sonicAttackDamage} damage to player.");
                GTHealth.Instance.Damage(sonicAttackDamage, GTHealth.DamageType.Sonic, "Houndeye");
            }
            else if (player.GetComponent<GNPC>() != null)
            {
                var sci = player.GetComponent<GNPC>();
                Debug.Log($"Houndeye [{name}] dealing {sonicAttackDamage} damage to GNPC [{sci.name}].");
                sci.TakeDamage(sonicAttackDamage, "Houndeye");
            }
        }

        private static void UpdateGlobalTargetCache()
        {
            if (Time.time - lastGlobalTargetScanTime < globalTargetScanInterval) return;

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
                if (npc == null || npc.IsDead) continue;
                if (npc.gameObject.GetComponent<Houndeye>() != null) continue; // Don't target other houndeyes, they work together this isnt a boxing match

                sharedPotentialTargets.Add(npc.transform);
            }

            lastGlobalTargetScanTime = Time.time;
        }

        private Transform FindNearestTarget()
        {
            Vector3 selfPos = transform.position;
            Transform nearest = null;
            float minDistSqr = float.MaxValue;

            for (int i = 0; i < sharedPotentialTargets.Count; i++)
            {
                var target = sharedPotentialTargets[i];
                if (target == null) continue;

                float distSqr = (target.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < detectRange * detectRange)
                {
                    minDistSqr = distSqr;
                    nearest = target;
                }
            }
            return nearest;
        }
    }
}
