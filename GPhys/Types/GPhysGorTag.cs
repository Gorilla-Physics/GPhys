// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types
{
    public static class GPhysGorTag
    {
        public static GameObject GameObject;
        public static Transform Transform;

        public static bool isInVehicle = false;
        public static GVehicle Vehicle;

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
