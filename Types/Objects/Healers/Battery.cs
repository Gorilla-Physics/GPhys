using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Random = UnityEngine.Random;

namespace GPhys.Types.Objects.Healers
{
    public class Battery : MonoBehaviour
    {
        public void OnTriggerEnter(Collider other)
        {
            if (
                other != GorillaTagger.Instance.bodyCollider
                && other != GorillaTagger.Instance.headCollider && other.transform.root != GorillaTagger.Instance.transform
            )
            {
                return;
            }
            GTHealth.Instance.PowerUpShield(Random.Range(25f, 45f));
            Destroy(this.gameObject, 0.0001f);
        }
    }
}
