using GorillaLocomotion;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class PhysicObject : MonoBehaviour
    {
        public AudioSource source;
        public Rigidbody rb;

        public void Start()
        {
            if(!ModdingLockedMeasures.isInModdedLobby)
            {
                Plugin.Instance.IgnoreAllPlayerColliders(GTPlayer.Instance.gameObject, this.gameObject.GetComponent<Collider>());
                this.gameObject.layer = 18;
            }
        }

        public void OnCollisionEnter(Collision collision)
        {
            source.clip = Plugin.Instance.HitSFX[UnityEngine.Random.Range(0, Plugin.Instance.HitSFX.Length)];
            source.volume = rb.velocity.magnitude / 10f;
            source.Play();
            Debug.Log($"Collision detected with {collision.gameObject.name}");
        }
    }
}