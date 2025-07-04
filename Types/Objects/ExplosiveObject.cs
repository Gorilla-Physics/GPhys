using GorillaLocomotion;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class ExplosiveObject : MonoBehaviour
    {
        public AudioSource source;
        public Rigidbody rb;
        public ParticleSystem effect;
        public bool manualDetonation = false;
        public float explosionForce = 19000f;
        public float explosionRadius = 12f;
        public float explosionDelay = 3f;

        public void Start()
        {
            if (!manualDetonation)
            {
                Invoke(nameof(Explode), explosionDelay);
            }
        }

        public void Explode()
        {
            Collider[] colliders = Physics.OverlapSphere(transform.position, explosionRadius);
            foreach (Collider collider in colliders)
            {
                Rigidbody targetRb = collider.GetComponent<Rigidbody>();
                if (targetRb != null)
                {
                    targetRb.AddExplosionForce(explosionForce, transform.position, explosionRadius);
                }
                if(collider.gameObject.TryGetComponent(out HeadcrabAI headcrab))
                {
                    headcrab.TakeDamage(1000f);
                }
                if (collider.gameObject.TryGetComponent(out Houndeye headcrab2))
                {
                    headcrab2.TakeDamage(1000f);
                }
            }

            if(Vector3.Distance(GTPlayer.Instance.transform.position, transform.position) < explosionRadius)
            {
                GorillaTagger.Instance.rigidbody.AddExplosionForce(explosionForce * 15, transform.position, explosionRadius);
            }

            source.clip = Plugin.Instance.boomSFX;
            source.Play();

            effect.gameObject.transform.SetParent(null, true);
            effect.Play();
            Destroy(gameObject, 0.001f);
        }
    }
}
