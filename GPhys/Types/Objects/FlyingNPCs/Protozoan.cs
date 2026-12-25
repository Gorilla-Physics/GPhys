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

namespace GPhys.Types.Objects.FlyingNPCs
{
    public class Protozoan : GNPC
    {
        public override string NpcClass => "Friendly";

        private enum State
        {
            Idle,
            SwimAround,
            Dead
        }

        private State currentState = State.SwimAround;

        public float swimSpeed = 2f;
        public float turnSpeed = 30f;
        public float directionChangeInterval = 3f;
        public float floatHeight = 2f;
        public float bobAmount = 0.5f;
        public float bobSpeed = 2f;

        public GameObject explosionPrefab;
        public Rigidbody rb;
        public Animator animator;
        public BoxCollider boxCollider;

        private Vector3 swimDirection;
        private float lastDirectionChangeTime;
        private float bobOffset;
        private Vector3 velocity;
        private Vector3 animationDirection;
        private Transform[] childBones;
        private Vector3[] previousBonePositions;

        protected override void Start()
        {
            maxHealth = 1f;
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
                rb.mass = 10f;
                rb.drag = 2f;
            }

            if (animator == null)
                animator = GetComponentInChildren<Animator>();

            if (boxCollider == null)
                boxCollider = GetComponent<BoxCollider>();

            InitializeAnimationTracking();
            ScaleColliderToBones();
            lastDirectionChangeTime = Time.time;
            bobOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

            // everybody starts at a different bit of the animation or they look like a dance troupe
            if (animator != null)
            {
                animator.Play(0, -1, UnityEngine.Random.Range(0f, 1f));
            }

            StartCoroutine(UpdateAnimationDirection());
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

        private void InitializeAnimationTracking()
        {
            List<Transform> bones = new List<Transform>();
            GetAllChildBones(transform, bones);

            childBones = bones.ToArray();
            previousBonePositions = new Vector3[childBones.Length];

            for (int i = 0; i < childBones.Length; i++)
            {
                previousBonePositions[i] = childBones[i].position;
            }
        }

        private void ScaleColliderToBones()
        {
            if (boxCollider == null || childBones == null || childBones.Length == 0)
                return;

            Bounds bounds = CalculateBonesBounds();

            if (bounds.size != Vector3.zero)
            {
                boxCollider.center = transform.InverseTransformPoint(bounds.center);
                boxCollider.size = new Vector3(
                    bounds.size.x / transform.lossyScale.x,
                    bounds.size.y / transform.lossyScale.y,
                    bounds.size.z / transform.lossyScale.z
                );
            }
        }

        private Bounds CalculateBonesBounds()
        {
            if (childBones == null || childBones.Length == 0)
                return new Bounds();

            Vector3 min = Vector3.positiveInfinity;
            Vector3 max = Vector3.negativeInfinity;

            foreach (Transform bone in childBones)
            {
                if (bone != null)
                {
                    Vector3 position = bone.position;
                    min = Vector3.Min(min, position);
                    max = Vector3.Max(max, position);
                }
            }

            if (min == Vector3.positiveInfinity)
                return new Bounds();

            Vector3 center = (min + max) * 0.5f;
            Vector3 size = max - min;

            size += Vector3.one * 0.1f;

            return new Bounds(center, size);
        }

        public void RecalculateColliderBounds()
        {
            ScaleColliderToBones();
        }

        private void GetAllChildBones(Transform parent, List<Transform> bones)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                bones.Add(child);
                GetAllChildBones(child, bones);
            }
        }

        private IEnumerator UpdateAnimationDirection()
        {
            while (!isDead)
            {
                yield return new WaitForFixedUpdate();
                CalculateAnimationDirection();
            }
        }

        private void CalculateAnimationDirection()
        {
            if (childBones == null || childBones.Length == 0)
                return;

            Vector3 totalMovement = Vector3.zero;
            int validBones = 0;

            for (int i = 0; i < childBones.Length; i++)
            {
                if (childBones[i] != null)
                {
                    Vector3 currentPosition = childBones[i].position;
                    Vector3 movement = currentPosition - previousBonePositions[i];

                    totalMovement += movement;
                    previousBonePositions[i] = currentPosition;
                    validBones++;
                }
            }

            if (validBones > 0)
            {
                animationDirection = (totalMovement / validBones).normalized;
            }
        }

        public Vector3 GetAnimationDirection()
        {
            return animationDirection;
        }

        protected override void Think()
        {
            if (isDead)
                return;

            UpdateState();
            HandleCurrentState();
        }

        private void UpdateState()
        {
            if (currentState == State.SwimAround)
            {
                if (Time.time - lastDirectionChangeTime > directionChangeInterval)
                {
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

                case State.SwimAround:
                    HandleSwimAround();
                    break;
            }
        }

        private void HandleIdle()
        {
            velocity = Vector3.Lerp(velocity, Vector3.zero, Time.deltaTime * 2f);
            ApplyMovement();
        }

        private void HandleSwimAround()
        {
            float bob = Mathf.Sin((Time.time + bobOffset) * bobSpeed) * bobAmount;
            Vector3 bobDirection = Vector3.up * bob;

            swimDirection = GetAnimationDirection();

            Vector3 targetVelocity = (swimDirection * swimSpeed) + (bobDirection * 0.5f);
            velocity = Vector3.Lerp(velocity, targetVelocity, Time.deltaTime * 2f);

            ApplyMovement();
        }

        protected internal override bool DrivePossessedFlight(Vector3 input, Vector3 forward, bool sprint)
        {
            velocity = Vector3.Lerp(velocity, input * swimSpeed * (sprint ? 1.6f : 1f), Time.fixedDeltaTime * 2f);
            ApplyMovement();
            return true;
        }

        private void ApplyMovement()
        {
            if (rb != null)
            {
                rb.velocity = velocity;
            }
        }

        protected override void ApplyDamageAmount(float amount, string context)
        {
            if (!isDead && amount > 0f) base.ApplyDamageAmount(currentHealth, context);
        }

        protected override void OnTakeDamage(float damage)
        {
        }

        protected override void OnDie()
        {
            currentState = State.Dead;

            if (rb != null)
            {
                rb.isKinematic = true;
                rb.velocity = Vector3.zero;
            }

            if (explosionPrefab != null)
            {
                Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            }

            Destroy(gameObject, 0.1f);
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
