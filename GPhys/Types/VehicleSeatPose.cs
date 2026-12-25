// GPhys - Gorilla Physics
// Basically Garry's Mod in Gorilla Tag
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

using UnityEngine;

namespace GPhys.Types
{
    internal static class VehicleSeatPose
    {
        internal static Pose Frame(Transform seat)
        {
            Vector3 forward = Vector3.ProjectOnPlane(seat.forward, Vector3.up);
            if (forward.sqrMagnitude < .0001f) forward = Vector3.Cross(seat.right, Vector3.up);
            return new Pose(seat.position, Quaternion.LookRotation(forward));
        }

        internal static Vector3 TransferPoint(Vector3 point, Pose from, Pose to) =>
            to.position + to.rotation * (Quaternion.Inverse(from.rotation) * (point - from.position));

        internal static Vector3 BuildEye(Vector3 eye, float seatTop, float headToBottom, float scale)
        {
            eye.y = Mathf.Max(eye.y, seatTop + Mathf.Max(0f, headToBottom) + .06f * scale);
            return eye;
        }
    }
}
