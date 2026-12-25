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

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class Bug : GNPC
    {
        public override string NpcClass => "Bug";

        private enum State
        {
            Idle,
            Flying,
            Dead
        }

        private State currentState = State.Flying;

        public float flySpeed = 1.5f;
        public float turnSpeed = 20f;
        public float directionChangeInterval = 4f;
        public float bobAmount = 0.3f;
        public float bobSpeed = 1.5f;
        public float maxFlightHeight = 3f;
        public float minFlightHeight = 0.5f;

        public Rigidbody rb;

        private Vector3 flyDirection;
        private float lastDirectionChangeTime;
        private float bobOffset;
        private Vector3 velocity;

        protected override void Start()
        {
            maxHealth = 5f;
            isDangerous = false;
            isCombine = false;

            base.Start();

            rb = GetComponent<Rigidbody>();
            if (rb == null)
                rb = gameObject.AddComponent<Rigidbody>();

            if (rb != null)
            {
                rb.useGravity = false;
                rb.freezeRotation = true;
                rb.mass = 0.1f;
                rb.drag = 3f;
            }

            SetRandomFlightDirection();
            lastDirectionChangeTime = Time.time;
            bobOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateState();
            HandleCurrentState();
        }

        public override void HandleForceChangeState(string newState)
        {
            // which state did they mean
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                currentState = parsedState;
                HandleStateChange();
            }
        }

        private void UpdateState()
        {
            if (currentState == State.Flying)
            {
                if (Time.time - lastDirectionChangeTime > directionChangeInterval)
                {
                    SetRandomFlightDirection();
                    lastDirectionChangeTime = Time.time;
                }
            }
        }

        private void HandleCurrentState()
        {
            switch (currentState)
            {
                case State.Idle:
                    HandleIdle();
                    break;

                case State.Flying:
                    HandleFlying();
                    break;
            }
        }

        private void HandleIdle()
        {
            velocity = Vector3.Lerp(velocity, Vector3.zero, Time.deltaTime * 2f);
            ApplyMovement();
        }

        private void HandleFlying()
        {
            float bob = Mathf.Sin((Time.time + bobOffset) * bobSpeed) * bobAmount;
            Vector3 bobDirection = Vector3.up * bob;

            float currentHeight = transform.position.y;
            if (currentHeight > maxFlightHeight)
            {
                flyDirection.y = -0.5f;
            }
            else if (currentHeight < minFlightHeight)
            {
                flyDirection.y = 0.5f;
            }

            FlyStep((flyDirection.normalized * flySpeed) + bobDirection * .5f, flyDirection);
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            FlyStep(input * flySpeed * (sprint ? 1.6f : 1f), forward);
            return true;
        }

        private void FlyStep(Vector3 targetVelocity, Vector3 heading)
        {
            velocity = Vector3.Lerp(velocity, targetVelocity, Time.deltaTime * 2f);

            if (heading != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(heading);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
            }

            ApplyMovement();
        }

        private void SetRandomFlightDirection()
        {
            flyDirection = new Vector3(
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(-0.3f, 0.7f),
                UnityEngine.Random.Range(-1f, 1f)
            ).normalized;
        }

        private void ApplyMovement()
        {
            if (rb != null)
            {
                rb.velocity = velocity;
            }
        }

        protected override void OnTakeDamage(float damage)
        {
            if (currentState == State.Flying)
            {
                SetRandomFlightDirection();
                lastDirectionChangeTime = Time.time;
            }
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (rb != null)
            {
                rb.useGravity = true;
                rb.freezeRotation = false;
                rb.velocity = Vector3.zero;
            }

            Destroy(gameObject, 3f);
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
