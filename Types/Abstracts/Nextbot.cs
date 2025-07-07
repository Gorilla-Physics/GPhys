using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Abstracts
{
    [Unused]
    [RequireComponent(typeof(Rigidbody))]
    public abstract class Nextbot : MonoBehaviour
    {
        public Transform target;
        public float moveSpeed = 5f;
        public float stoppingDistance = 1.5f;

        protected Rigidbody rb;

        protected virtual void FixedUpdate()
        {
            if (target == null) return;

            Vector3 direction = (target.position - transform.position);
            direction.y = 0;    
            float distance = direction.magnitude;

            if (distance > stoppingDistance)
            {
                Vector3 move = direction.normalized * moveSpeed;
                rb.velocity = new Vector3(move.x, rb.velocity.y, move.z);
            }
            else
            {
                rb.velocity = new Vector3(0, rb.velocity.y, 0);
            }

            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion lookRotation = Quaternion.LookRotation(direction);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRotation, 0.2f);
            }

            if(Vector3.Distance(target.position, transform.position) < 10f)
            {
                GorillaTagger.Instance.rigidbody.AddExplosionForce(12000f, transform.position, 40f);
            }
        }
    }
}
