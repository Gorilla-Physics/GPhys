using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public static class GPhysGorTag
    {
        public static GameObject GameObject;
        public static Transform Transform;

        public static bool isInVehicle = false;

        public static void ForceLookAt(Vector3 position, float smoothTime = 0.2f)
        {
            var turnParent = GorillaLocomotion.GTPlayer.Instance.turnParent.transform;
            Vector3 direction = position - turnParent.position;
            if (direction.sqrMagnitude < 0.0001f) return;

            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;

            Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
            turnParent.rotation = Quaternion.Slerp(turnParent.rotation, targetRotation, Time.deltaTime / smoothTime);
        }
    }
}
