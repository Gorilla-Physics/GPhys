using UnityEngine;

namespace GPhys.Types
{
    public class AcidSpit : MonoBehaviour
    {
        private float damage;
        private float speed = 1202f;
        private float lifetime = 3f;
        private Rigidbody rb;

        public void Initialize(Vector3 dir, float dmg)
        {
            damage = dmg;
            rb = GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = gameObject.AddComponent<Rigidbody>();
            }
            rb.useGravity = false;
            rb.AddForce(dir * speed, ForceMode.Force);
            Destroy(gameObject, lifetime);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (collision.collider == GorillaTagger.Instance.headCollider || collision.collider == GorillaTagger.Instance.bodyCollider)
            {
                Destroy(gameObject);
            }
            else if (collision.gameObject.layer == LayerMask.GetMask("Gorilla Object", "Default", "NoMirror"))
            {
                Destroy(gameObject);
            }
            else if (collision.gameObject.TryGetComponent<HeadcrabAI>(out HeadcrabAI headcrab))
            {
                headcrab.TakeDamage(damage);
                Destroy(gameObject);
            }
            else if (collision.gameObject.TryGetComponent<Houndeye>(out Houndeye houndeye))
            {
                houndeye.TakeDamage(damage);
                Destroy(gameObject);
            }
            else if (collision.gameObject.TryGetComponent<ExplosiveObject>(out ExplosiveObject explosive))
            {
                explosive.Explode();
                Destroy(gameObject);
            }
        }
    }
}