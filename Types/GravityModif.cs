using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace GPhys.Types
{
    public static class GravityModif
    {
        public static float firstGravity = 0f;
        private static bool gravityChanged = false;

        public static void SetGravity(float gravity)
        {
            if (!gravityChanged)
            {
                firstGravity = Physics.gravity.y;
                gravityChanged = true;
            }
            Physics.gravity = new UnityEngine.Vector3(0, -gravity, 0);
        }

        public static float GetFG()
        {
            if (!gravityChanged)
            {
                firstGravity = Physics.gravity.y;
                gravityChanged = true;
            }
            return firstGravity;
        }

        public static void ResetGravity()
        {
            Physics.gravity = new UnityEngine.Vector3(0, firstGravity, 0);
        }
    }
}
