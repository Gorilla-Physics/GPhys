using UnityEngine;

namespace GPhys.Types.Objects
{
    [RequireComponent(typeof(Rigidbody))]
    public class Rocket : MonoBehaviour
    {
        public float speed = 13f;
        public float turnSpeed = 360f;
        public Vector3 targetPosition;
        private bool hasTarget = false;
        public AudioSource audioSource;
        public RocketLauncher launcher;

        public Rigidbody rb;

        public void Start()
        {
            Vector3 direction = (targetPosition - transform.position).normalized;
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            this.transform.rotation = targetRotation;
        }

        private void FixedUpdate()
        {
            if (!hasTarget) return;

            Vector3 direction = (targetPosition - transform.position).normalized;
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            Quaternion rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.fixedDeltaTime);
            rb.MoveRotation(rotation);

            Vector3 movement = transform.forward * speed * Time.fixedDeltaTime;
            rb.MovePosition(rb.position + movement);
        }

        public void SetTarget(Vector3 target)
        {
            targetPosition = target;
            hasTarget = true;
        }
    }
}
