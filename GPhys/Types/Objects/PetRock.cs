using GPhys.Abstracts;

using GPhys.Abstracts;

using System;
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

        protected override void Start()
        {
            maxHealth = 1f;
            isDangerous = false;
            isDead = false;

            rb = GetComponent<Rigidbody>();
            lastPlayerPosition = transform.position;

            base.Start();
        }

        protected override void Think()
        {
            if (player == null) return;

            float distanceToPlayer = Vector3.Distance(transform.position, player.position);
            UpdateState(distanceToPlayer);
            HandleState(distanceToPlayer);
        }

        public override void HandleForceChangeState(string newState)
        {
            // find the state enum value
            if (Enum.TryParse<State>(newState, out State parsedState))
            {
                currentState = parsedState;
                HandleStateChange();
            }
        }

        private void UpdateState(float distanceToPlayer)
        {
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
                    StopMovement();
                    break;

                case State.Following:
                    FollowPlayer();
                    break;

                case State.Waiting:
                    StopMovement();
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