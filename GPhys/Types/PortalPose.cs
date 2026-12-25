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
    internal readonly struct PortalPose
    {
        internal readonly Vector3 Center;
        internal readonly Quaternion Rotation;
        internal Vector3 Normal => Rotation * Vector3.forward;

        internal PortalPose(Transform surface)
        {
            Center = surface.position;
            Rotation = Quaternion.LookRotation(surface.up, -surface.forward);
        }

        internal Quaternion RotationTo(PortalPose destination) =>
            destination.Rotation * Quaternion.AngleAxis(180f, Vector3.up) * Quaternion.Inverse(Rotation);

        internal Vector3 PointTo(PortalPose destination, Vector3 point) =>
            destination.Center + RotationTo(destination) * (point - Center);

        internal Matrix4x4 MatrixTo(PortalPose destination)
        {
            var rotation = RotationTo(destination);
            return Matrix4x4.TRS(destination.Center - rotation * Center, rotation, Vector3.one);
        }

        internal float Side(Vector3 point) => Vector3.Dot(point - Center, Normal);

        internal bool Crosses(Vector3 before, Vector3 after, Vector2 radius, float planeOffset = 0f)
        {
            float start = Side(before) - planeOffset;
            float end = Side(after) - planeOffset;
            return start >= 0f && end < 0f && Contains(Vector3.LerpUnclamped(before, after, start / (start - end)), radius);
        }

        internal bool Contains(Vector3 point, Vector2 radius)
        {
            Vector3 local = Quaternion.Inverse(Rotation) * (point - Center);
            return new Vector2(local.x / radius.x, local.y / radius.y).sqrMagnitude <= 1f;
        }
    }
}
