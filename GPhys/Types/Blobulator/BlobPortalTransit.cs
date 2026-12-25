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

namespace GPhys.Types.Blobulator
{
    internal static class BlobPortalTransit
    {
        const float ExitOffset = .002f;
        const int MaxCrossingsPerStep = 8;
        static readonly RaycastHit[] Hits = new RaycastHit[32];

        internal static bool Move(ref Vector3 position, ref Vector3 velocity, float seconds, float radius,
            Transform ignoreRoot, out RaycastHit collision)
        {
            collision = default;
            Vector3 movement = velocity * seconds;
            for (int crossing = 0; crossing < MaxCrossingsPerStep; crossing++)
            {
                float length = movement.magnitude;
                if (length <= 1e-5f) return false;
                Vector3 direction = movement / length;
                Portal entrance = FirstCrossing(position, position + movement, radius, out float fraction);
                float distance = entrance ? length * fraction : length;
                if (Sweep(position, radius, direction, distance, ignoreRoot, out collision)) return true;
                if (!entrance)
                {
                    position += movement;
                    return false;
                }

                var source = entrance.Pose;
                var destination = entrance.OtherPortal.Pose;
                Quaternion rotation = source.RotationTo(destination);
                Vector3 planePoint = position + movement * fraction;
                position = source.PointTo(destination, planePoint) + destination.Normal * ExitOffset;
                velocity = rotation * velocity;
                movement = rotation * (movement * (1f - fraction));
            }
            return false;
        }

        static Portal FirstCrossing(Vector3 before, Vector3 after, float radius, out float fraction)
        {
            Portal first = null;
            fraction = 1f;
            foreach (var portal in Portal.ActivePortals)
            {
                if (!Ready(portal)) continue;
                var pose = portal.Pose;
                Vector2 aperture = portal.Radius - Vector2.one * radius;
                if (aperture.x <= 0f || aperture.y <= 0f || !pose.Crosses(before, after, aperture)) continue;
                float t = pose.Side(before) / (pose.Side(before) - pose.Side(after));
                if (t > fraction || !FitsExit(portal, Vector3.LerpUnclamped(before, after, t), radius)) continue;
                first = portal;
                fraction = t;
            }
            return first;
        }

        static bool Sweep(Vector3 position, float radius, Vector3 direction, float distance,
            Transform ignoreRoot, out RaycastHit collision)
        {
            collision = default;
            if (distance <= 0f) return false;
            int count = Physics.SphereCastNonAlloc(position, radius, direction, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            var hits = count == Hits.Length
                ? Physics.SphereCastAll(position, radius, direction, distance, ~0, QueryTriggerInteraction.Ignore)
                : Hits;
            if (hits != Hits) count = hits.Length;
            float nearest = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || ignoreRoot && hit.collider.transform.IsChildOf(ignoreRoot) ||
                    hit.distance >= nearest || CanPassWall(hit, position, direction, distance, radius)) continue;
                nearest = hit.distance;
                collision = hit;
                found = true;
            }
            return found;
        }

        static bool CanPassWall(RaycastHit hit, Vector3 position, Vector3 direction, float distance, float radius)
        {
            foreach (var portal in Portal.ActivePortals)
            {
                if (!Ready(portal) || portal.Wall != hit.collider) continue;
                var pose = portal.Pose;
                float side = pose.Side(position);
                float toward = Vector3.Dot(direction, pose.Normal);
                bool overlapping = hit.distance <= 1e-5f;
                Vector3 contact = overlapping ? position - pose.Normal * side : hit.point;
                if (Mathf.Abs(pose.Side(contact)) > .06f || !FitsOpening(portal, contact, radius)) continue;
                if (toward < -1e-5f && side >= 0f)
                {
                    float reach = -side / toward;
                    if (reach <= distance + radius / -toward + ExitOffset &&
                        FitsOpening(portal, position + direction * reach, radius)) return true;
                }
                else if (toward > 1e-5f && side >= -ExitOffset && side <= radius + ExitOffset &&
                    FitsOpening(portal, position - pose.Normal * side, radius))
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool IsOpening(Collider surface, Vector3 point, float radius)
        {
            foreach (var portal in Portal.ActivePortals)
                if (Ready(portal) && portal.Wall == surface && Mathf.Abs(portal.Pose.Side(point)) <= radius + .03f &&
                    FitsOpening(portal, point, radius)) return true;
            return false;
        }

        static bool FitsOpening(Portal portal, Vector3 point, float radius)
        {
            Vector2 aperture = portal.Radius - Vector2.one * radius;
            return aperture.x > 0f && aperture.y > 0f && portal.Pose.Contains(point, aperture) && FitsExit(portal, point, radius);
        }

        static bool FitsExit(Portal portal, Vector3 point, float radius)
        {
            Vector2 aperture = portal.OtherPortal.Radius - Vector2.one * radius;
            return aperture.x > 0f && aperture.y > 0f && portal.OtherPortal.Pose.Contains(
                portal.Pose.PointTo(portal.OtherPortal.Pose, point), aperture);
        }

        static bool Ready(Portal portal) => portal && portal.isActiveAndEnabled && portal.IsPlaced &&
            portal.OtherPortal && portal.OtherPortal != portal && portal.OtherPortal.isActiveAndEnabled && portal.OtherPortal.IsPlaced;
    }
}
