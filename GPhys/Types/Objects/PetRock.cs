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
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class PetRock : GNPC
    {
        public override string NpcClass => "Friendly";
        public Transform player;
        public float followDistance = 2.5f;
        public float followSpeed = 6f;
        public float turnSpeed = 6f;
        public float maxVelocity = 5f;
        public float stopDistance = 1.2f;
        public Rigidbody rb;
        public Animator animator;

        private float lastSoundTime;
        private const float soundInterval = 4f;
        private Vector3 lastPlayerPosition;

        private enum State
        { Idle, Following, Waiting }

        private State currentState = State.Idle;

        private Vector3 mindControlMovementInput = Vector3.zero;
        private float mindControlSpeed = 3f;
        private bool mindControlAttacking = false;
        private Transform fallbackTarget;
        private bool mindControlAttackDebounce = false;

        protected override void Start()
        {
            maxHealth = 1f;
            isDangerous = false;
            isDead = false;

            rb = GetComponent<Rigidbody>();
            lastPlayerPosition = transform.position;

            cameraDistance = 5.5f;     
            cameraHeight = 1f;           

            fallbackTarget = new GameObject("PetRockFallbackTarget").transform;
            fallbackTarget.position = new Vector3(9999f, -999f, 9999f);

            base.Start();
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
                cameraDistance = Mathf.Clamp(cameraDistance - scroll * 0.5f, 3f, 8f);      
            }
        }

        private void HandleMindControlInput()
        {
            if (!mindControl) return;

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
                    currentState = State.Following;
                    mindControlSpeed = followSpeed;
                }
                else
                {
                    currentState = State.Following;
                    mindControlSpeed = followSpeed * 0.5f;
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

                if (mindControlAttacking && !mindControlAttackDebounce)
                {
                    mindControlAttackDebounce = true;
                    PerformMindControlAttack();
                }
                else if (!mindControlAttacking)
                {
                    mindControlAttackDebounce = false;
                }
            }
        }

        private void HandleMindControlMovement()
        {
            if (!mindControl) return;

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
            float attackRangeSqr = 4f * 4f;     

            for (int i = 0; i < GNPC.TargetableNPCs.Count; i++)
            {
                var npc = GNPC.TargetableNPCs[i];
                if (npc == null || npc.IsDead || npc == this) continue;

                float distSqr = (npc.transform.position - selfPos).sqrMagnitude;
                if (distSqr < minDistSqr && distSqr < attackRangeSqr)
                {
                    minDistSqr = distSqr;
                    nearest = npc.transform;
                }
            }

            return nearest;
        }

        protected internal override bool UsePossessedAbility(Vector3 aim, bool reload)
        {
            if (reload) return false;
            var victim = PossessionAimVictim(aim, 1.5f);
            if (!victim) return false;
            RetroPlayerTargets.DamageTarget(victim, 5f, GTHealth.DamageType.Normal, "Pet Rock", this);
            return true;
        }

        protected internal override void HitWithPossessedMelee(GNPC target, Vector3 point, Vector3 direction)
        {
            target.TakeDamage(5f);
        }

        private void PerformMindControlAttack()
        {
            var nearestGNPC = FindNearestGNPCForAttack();
            if (nearestGNPC != null)
            {
                var gnpc = nearestGNPC.GetComponent<GNPC>();
                if (gnpc != null)
                {
                    gnpc.TakeDamage(5f);        
                }
            }
        }

        protected override void OnDestroy()
        {
            if (fallbackTarget != null)
            {
                Destroy(fallbackTarget.gameObject);
            }
            base.OnDestroy();
        }

        protected override void Think()
        {
            if (isDead) return;

            if (mindControl)
            {
                if (mindControlCamera == null)
                {
                    CreateMindControlCamera();
                }
                HandleMindControlCameraInput();
                HandleMindControlInput();
                return;
            }
            else
            {
                if (mindControlCamera != null)
                {
                    DestroyMindControlCamera();
                }
            }

            if (player == null) return;

            float distanceToPlayer = Vector3.Distance(transform.position, player.position);
            UpdateState(distanceToPlayer);
            HandleState(distanceToPlayer);
        }

        protected override void Update()
        {
            if (isDead) return;

            base.Update();

            if (mindControl)
            {
                HandleMindControlMovement();

                if (mindControlCamera != null)
                {
                    Vector3 forwardPosition = transform.position + transform.forward * 8f;
                    if (fallbackTarget != null)
                    {
                        fallbackTarget.position = forwardPosition;
                        player = fallbackTarget;
                    }
                }

                if (mindControlAttacking)
                {
                    var nearestGNPC = FindNearestGNPCForAttack();
                    if (nearestGNPC != null)
                    {
                        player = nearestGNPC;
                    }
                }

                float distanceToPlayer = Vector3.Distance(transform.position, player.position);
                HandleState(distanceToPlayer);
                return;
            }

            if (player == null) return;

            float distanceToPlayerNormal = Vector3.Distance(transform.position, player.position);
            UpdateState(distanceToPlayerNormal);
            HandleState(distanceToPlayerNormal);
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

        public override void HandleForceChangeState(string newState)
        {
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                currentState = parsedState;
                HandleStateChange();
            }
        }

        private void UpdateState(float distanceToPlayer)
        {
            if (mindControl) return;

            switch (currentState)
            {
                case State.Idle:
                    if (distanceToPlayer > followDistance + 0.5f)
                        currentState = State.Following;
                    break;

                case State.Following:
                    if (distanceToPlayer <= stopDistance)
                        currentState = State.Waiting;
                    break;

                case State.Waiting:
                    if (distanceToPlayer > stopDistance + 0.5f)
                        currentState = State.Following;
                    break;
            }
        }

        private void HandleState(float distanceToPlayer)
        {
            switch (currentState)
            {
                case State.Idle:
                    if (mindControl)
                    {
                    }
                    else
                    {
                        StopMovement();
                    }
                    break;

                case State.Following:
                    if (mindControl)
                    {
                    }
                    else
                    {
                        FollowPlayer();
                    }
                    break;

                case State.Waiting:
                    if (mindControl)
                    {
                    }
                    else
                    {
                        StopMovement();
                    }
                    break;
            }
        }

        private void FollowPlayer()
        {
            if (!isGrounded || rb == null) return;

            Vector3 targetPos = player.position - (player.forward * followDistance);
            targetPos.y = transform.position.y;
            Vector3 direction = (targetPos - transform.position);
            direction.y = 0;
            float dist = direction.magnitude;
            if (dist < 0.1f) return;

            Vector3 moveDir = direction.normalized;
            Vector3 desiredVelocity = moveDir * followSpeed;
            desiredVelocity.y = rb.velocity.y;

            rb.velocity = Vector3.Lerp(rb.velocity, desiredVelocity, 0.2f);
            rb.velocity = Vector3.ClampMagnitude(rb.velocity, maxVelocity);

            if (moveDir != Vector3.zero)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
            }
        }

        private void StopMovement()
        {
            if (rb != null)
            {
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
            }
        }

        protected override void OnDie()
        {
            currentState = State.Idle;

            if (mindControlCamera != null)
            {
                DestroyMindControlCamera();
            }

            if (rb != null)
            {
                rb.isKinematic = true;
            }

            Destroy(gameObject, 1f);
        }

        protected override void HandleStateChange()
        {
        }

        public override string GetCurrentState()
        {
            return currentState.ToString();
        }
    }
}
