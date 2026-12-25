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

using GorillaLocomotion;
using UnityEngine;

namespace GPhys.Types
{
    internal static class PortalPlayerTransit
    {
        internal static bool Warp(GTPlayer gtplayer, Portal inPortal, Portal outPortal)
        {
            if (!gtplayer || !inPortal || !outPortal || !gtplayer.bodyCollider || !gtplayer.headCollider ||
                !gtplayer.transform.TryGetComponent<Rigidbody>(out var body)) return false;
            var source = inPortal.Pose;
            var destination = outPortal.Pose;
            Quaternion translateRotation = source.RotationTo(destination);
            var root = gtplayer.transform;
            var head = gtplayer.headCollider.transform;
            Vector3 oldHeading = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (oldHeading.sqrMagnitude < .001f) oldHeading = Vector3.ProjectOnPlane(root.forward, Vector3.up);
            Vector3 heading = Vector3.ProjectOnPlane(translateRotation * head.forward, Vector3.up);
            if (heading.sqrMagnitude < .001f) heading = Vector3.ProjectOnPlane(translateRotation * head.up, Vector3.up);
            float yaw = heading.sqrMagnitude > .001f ? Vector3.SignedAngle(oldHeading, heading, Vector3.up) : 0f;
            Quaternion turn = Quaternion.AngleAxis(yaw, Vector3.up);
            Vector3 anchor = gtplayer.bodyCollider.bounds.center;
            Vector3 position = source.PointTo(destination, anchor) - turn * (anchor - root.position);
            float clearance = Mathf.Max(ExitClearance(gtplayer.bodyCollider.bounds), ExitClearance(gtplayer.headCollider.bounds));
            position += destination.Normal * Mathf.Max(0f, clearance);
            Vector3 velocity = translateRotation * body.linearVelocity;

            gtplayer.TeleportTo(position, turn * root.rotation, false);
            gtplayer.SetPlayerVelocity(velocity);

            float ExitClearance(Bounds bounds)
            {
                Vector3 normal = Quaternion.Inverse(turn) * destination.Normal;
                Vector3 abs = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
                Vector3 center = position + turn * (bounds.center - root.position);
                return Vector3.Dot(abs, bounds.extents) + .035f - destination.Side(center);
            }
            return true;
        }
    }
}
