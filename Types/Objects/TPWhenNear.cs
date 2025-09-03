using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class TPWhenNear : MonoBehaviour
    {
        public Action OnPlayerNear;
        public bool hasTeleported = false;
        public float targetDistance = 4f;
        public List<TPWhenNear> linkedTPs = new List<TPWhenNear>();

        public void Init()
        {
            InvokeRepeating("Check", 1f, 0.9f);
        }

        public void Check()
        {
            var player = GorillaTagger.Instance.bodyCollider.transform;
            if (Vector3.Distance(player.position, transform.position) < targetDistance)
            {
                if (!hasTeleported)
                {
                    OnPlayerNear?.Invoke();
                    hasTeleported = true;

                    if (linkedTPs.Count > 0)
                        linkedTPs.ForEach(tp => tp.hasTeleported = false);
                }
            }
        }
    }
}
