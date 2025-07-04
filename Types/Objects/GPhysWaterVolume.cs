using GorillaLocomotion.Swimming;
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class GPhysWaterVolume : MonoBehaviour
    {
        public WaterVolume water;

        public float GetSurfaceY(Vector3 worldPosition)
        {
            var collider = water.gameObject.GetComponent<Collider>();
            if (collider == null)
                throw new InvalidOperationException("steve fix this you fucking idiot.");

            return collider.bounds.max.y;
        }

        public bool IsPointInsideXZ(Vector3 worldPosition)
        {
            var collider = water != null ? water.gameObject.GetComponent<Collider>() : null;
            if (collider == null)
                throw new InvalidOperationException("Water or its Collider is not assigned.");

            return collider.bounds.Contains(new Vector3(worldPosition.x, water.transform.position.y, worldPosition.z));
        }
    }
}
