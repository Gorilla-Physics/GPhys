using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class LJModuleObject : MonoBehaviour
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
            HEVSuit.Instance.AddExtension(new HEVModules.HEVLongJumpModule());
            Debug.Log("[LJModuleObject] Long Jump Module picked up by player.");
            Destroy(this.gameObject, 0.0001f);
        }
    }
}
