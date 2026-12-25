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
    // does a portal fit here, and if not, does it fit if you shove it over a bit.
    internal static class PortalPlacement
    {
        internal const float HalfWidth = .61f, HalfHeight = 1.07f;
        private const float Shove = .12f, Lift = .06f;
        private const int Tries = 24, Edge = 12;

        // walls keep portals upright. floors and ceilings point them away from whoever's asking.
        internal static Vector3 UpFor(Vector3 normal, Vector3 aim)
        {
            Vector3 up = Mathf.Abs(normal.y) > .7f ? Vector3.ProjectOnPlane(aim, normal) : Vector3.ProjectOnPlane(Vector3.up, normal);
            if (up.sqrMagnitude < .0001f) up = Vector3.ProjectOnPlane(Vector3.forward, normal);
            if (up.sqrMagnitude < .0001f) up = Vector3.ProjectOnPlane(Vector3.right, normal);
            return up.normalized;
        }

        internal static bool Fit(RaycastHit hit, Vector3 aim, GunPortal other, out Vector3 point, out Vector3 up)
        {
            point = hit.point;
            up = UpFor(hit.normal, aim);
            // nothing that wanders off with the portal still on it.
            if (hit.rigidbody && !hit.rigidbody.isKinematic || Alive(hit.collider)) return false;
            Vector3 normal = hit.normal, right = Vector3.Cross(up, normal);
            float limit = (HalfWidth + HalfHeight) * 1.1f;
            for (int i = 0; i < Tries; i++)
            {
                Vector3 push = Vector3.zero;
                bool fits = true;
                for (int e = 0; e < Edge; e++)
                {
                    float a = e * Mathf.PI * 2f / Edge;
                    Vector3 rim = right * (Mathf.Cos(a) * HalfWidth) + up * (Mathf.Sin(a) * HalfHeight);
                    if (Solid(point, rim, normal)) continue;
                    fits = false;
                    push -= rim.normalized;
                }
                if (Overlaps(point, normal, right, up, other, out var away))
                {
                    fits = false;
                    push += away * 2f;
                }
                if (fits) return true;
                // stuck between two things that both want it moved.
                if (push.sqrMagnitude < .01f) return false;
                point += push.normalized * Shove;
                if ((point - hit.point).sqrMagnitude > limit * limit) return false;
            }
            return false;
        }

        // the wall's still there at the rim, and nothing sticks out of it on the way.
        private static bool Solid(Vector3 centre, Vector3 rim, Vector3 normal)
        {
            Vector3 start = centre + normal * Lift;
            if (Physics.Raycast(start, rim.normalized, out var thing, rim.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && !Loose(thing)) return false;
            return Physics.Raycast(start + rim, -normal, out var wall, Lift * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                Vector3.Dot(wall.normal, normal) > .98f && !Loose(wall);
        }

        // props and people get out of the way eventually, walls don't.
        private static bool Loose(RaycastHit hit) => hit.rigidbody && !hit.rigidbody.isKinematic || Alive(hit.collider);

        private static bool Alive(Collider collider) => Objects.PhysGun.IsPlayerCollider(collider) || collider.GetComponentInParent<Abstracts.GNPC>();

        private static bool Overlaps(Vector3 point, Vector3 normal, Vector3 right, Vector3 up, GunPortal other, out Vector3 away)
        {
            away = default;
            if (!other) return false;
            var there = other.Where;
            Vector3 apart = point - there.point;
            if (Vector3.Dot(normal, there.normal) < .9f || Mathf.Abs(Vector3.Dot(apart, normal)) > .2f) return false;
            float x = Vector3.Dot(apart, right) / (HalfWidth * 2f), y = Vector3.Dot(apart, up) / (HalfHeight * 2f);
            if (x * x + y * y >= 1f) return false;
            // sideways is the short way out.
            away = Mathf.Abs(x) > .02f || Mathf.Abs(y) < .02f ? right * (x < 0f ? -1f : 1f) : up * Mathf.Sign(y);
            return true;
        }
    }
}
