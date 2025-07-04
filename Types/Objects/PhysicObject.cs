using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class PhysicObject : MonoBehaviour
    {
        public AudioSource source;
        public Rigidbody rb;

        public void OnCollisionEnter(Collision collision)
        {
            source.clip = Plugin.Instance.HitSFX[UnityEngine.Random.Range(0, Plugin.Instance.HitSFX.Length)];
            source.volume = rb.velocity.magnitude / 10f;
            source.Play();
            Debug.Log($"Collision detected with {collision.gameObject.name}");
        }
    }
}
