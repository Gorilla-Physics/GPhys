using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Objects
{
    public class Ragdoll : MonoBehaviour
    {
        public void Update()
        {
            // this makes the skinned mesh renderer happy
            transform.position = new Vector3(transform.position.x, transform.position.y + 0.0001f, transform.position.z);
            // dont know why, but im assuming this small movement forces the skinned mesh renderer to update properly
        }
    }
}