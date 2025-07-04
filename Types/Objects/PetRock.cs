using UnityEngine;

namespace GPhys.Types.Objects
{
    /// <summary>
    /// made with AI because I cant be bothered to write a fucking pet rock script
    /// </summary>
    public class PetRock : MonoBehaviour
    {
        public Transform player;
        public float followDistance = 2.5f;
        public float followSpeed = 3f;
        public float turnSpeed = 6f;
        public float maxVelocity = 5f;
        public float stopDistance = 1.2f;
        public float groundCheckDistance = 0.15f;
        public LayerMask groundLayer = -1;
        public Rigidbody rb;
        public Animator animator;

        private bool isGrounded;
        private float lastSoundTime;
        private const float soundInterval = 4f;
        private Vector3 lastPlayerPosition;
        private enum State { Idle, Following, Waiting }
        private State currentState = State.Idle;

        private void Start()
        {
            rb = GetComponent<Rigidbody>();
            lastPlayerPosition = transform.position;
        }

        private void Update()
        {
            if (player == null) return;
            CheckGrounded();
            float distanceToPlayer = Vector3.Distance(transform.position, player.position);

            UpdateState(distanceToPlayer);
            HandleState(distanceToPlayer);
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

        private void CheckGrounded()
        {
            isGrounded = Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, groundCheckDistance + 0.1f, groundLayer);
        }
    }
}
