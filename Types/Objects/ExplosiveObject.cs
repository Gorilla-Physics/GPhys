using GorillaLocomotion;
using GPhys.Abstracts;
using GPhys.Abstracts;
using GPhys.Types.Objects.FlyingNPCs;
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class ExplosiveObject : MonoBehaviour
    {
        public AudioSource source;
        public ParticleSystem effect;
        public bool manualDetonation = false;
        public bool destructOnTouch = false;
        public float explosionForce = 19000f;
        public float explosionRadius = 12f;
        public float explosionDelay = 3f;

        private bool hasExploded = false;
        public bool dontDestroy = false;

        public List<Collider> ignoreColliders = new List<Collider>();
        public static List<Collider> ignoreColliders_Global = new List<Collider>();

        private void Start()
        {
            if (!manualDetonation)
                Invoke(nameof(TryExplode), explosionDelay);
        }

        public void TryExplode()
        {
            if (hasExploded) return;
            Explode();
        }

        public void Explode()
        {
            if (hasExploded) return;
            hasExploded = true;

            var chain = new List<ExplosiveObject>();
            Vector3 pos = transform.position;

            Collider[] hits = Physics.OverlapSphere(pos, explosionRadius * 0.6f);
            foreach (var hit in hits)
            {
                Rigidbody otherRb = hit.attachedRigidbody;
                if (otherRb != null && !ignoreColliders.Contains(hit) && !ignoreColliders_Global.Contains(hit))
                {
                    otherRb.AddExplosionForce(explosionForce, pos, explosionRadius);
                }

                if (hit.TryGetComponent(out GNPC npc))
                {
                    if (npc.maxHealth > 120 || npc.IsCombine || npc.isMachineryOrPowerful)
                    {
                        npc.TakeDamage(120);
                    }
                    else
                    {
                        BloodSystem.SplashBlood(npc.transform.position, 1f);
                        GibSystem.SpawnGibExplosion("GorillaGib", npc.transform.position, Random.Range(3, 4), 15, 10);
                        npc.gameObject.Destroy();
                    }
                }

                if (hit.TryGetComponent(out ExplosiveObject eo) && !eo.hasExploded)
                    chain.Add(eo);
            }

            if (Vector3.Distance(GTPlayer.Instance.transform.position, pos) < explosionRadius)
            {
                VibrationManager.ExplosionVibration(this.transform.position, explosionForce);
                AudioEffects.Instance.PlayEffect(AudioEffects.EffectType.EarRing);
            }

            foreach (var eo in chain)
                eo.TryExplode();

            if (Vector3.Distance(GTPlayer.Instance.transform.position, pos) < explosionRadius)
                GorillaTagger.Instance.rigidbody.AddExplosionForce(explosionForce * 15, pos, explosionRadius);

            if (source == null || Plugin.Instance.boomSFX == null)
            {
                Debug.LogError("ExplosiveObject: AudioSource or boomSFX is not assigned.");
            }
            else
            {
                source.clip = Plugin.Instance.boomSFX;
                source.Play();
            }

            if (effect == null)
            {
                Debug.LogError("ExplosiveObject: Particle effect is not assigned.");
            }
            else
            {
                effect.transform.SetParent(null, worldPositionStays: true);
                effect.Play();
            }

            ScentManager.CreateScent(ScentManager.ScentType.Position, ScentManager.Scents.Explosion, pos, 13f, 900f, true);
            VRGUI.Instance.ShowCaptionsText("Explosion", Color.white, Plugin.Instance.boomSFX.length + 0.02f);

            if (!dontDestroy)
            {
                Destroy(gameObject, 0.1f);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (destructOnTouch && !manualDetonation && !hasExploded)
            {
                TryExplode();
            }
        }
    }
}