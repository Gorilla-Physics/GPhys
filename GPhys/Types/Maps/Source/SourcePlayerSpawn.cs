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

using System;
using System.IO;
using System.Linq;
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Maps.Source
{
    internal static class SourcePlayerSpawn
    {
        internal const float Lift = 3f;
        private const float FloorSearch = 2f;
        private const float HalfHeight = PlayerHull.StandingHeight * .5f;
        private const float HullRadius = PlayerHull.Radius - .025f;

        internal static (Vector3 Position, Quaternion Rotation) Find(SourceBsp bsp, Transform root)
        {
            Physics.SyncTransforms();
            var starts = bsp.Entities.Where(entity => entity.Kind.StartsWith("info_player_", StringComparison.Ordinal) ||
                    entity.Kind == "info_survivor_position")
                .Where(entity => entity.Keys.TryGetOrigin(out _))
                .OrderBy(entity => entity.Kind != "info_player_start")
                .ThenBy(entity => !entity.HasFlag(1)); // SF_PLAYER_START_MASTER
            foreach (var start in starts)
            {
                if (TryAbove(bsp, root, start.Position, out var at))
                    return (at, Quaternion.Euler(0, start.Keys.Rotation.eulerAngles.y, 0));
            }

            var nav = NavMesh.CalculateTriangulation();
            for (int i = 0; i + 2 < nav.indices.Length; i += 3)
            {
                var floor = (nav.vertices[nav.indices[i]] + nav.vertices[nav.indices[i + 1]] +
                    nav.vertices[nav.indices[i + 2]]) / 3f;
                float worldFloor = SurfaceDistance(root, floor + Vector3.up * .2f, Vector3.down, .5f);
                if (!float.IsFinite(worldFloor)) continue;
                if (TryAbove(bsp, root, floor, out var at)) return (at, Quaternion.identity);
            }
            throw new InvalidDataException("This Source map has no clear player spawn.");
        }

        private static bool TryAbove(SourceBsp bsp, Transform root, Vector3 marker, out Vector3 at)
        {
            var rayOrigin = marker + Vector3.up * .15f;
            float floorDistance = SurfaceDistance(root, rayOrigin, Vector3.down, FloorSearch);
            float floor = float.IsFinite(floorDistance) ? rayOrigin.y - floorDistance : marker.y;
            float ceilingDistance = SurfaceDistance(root, new Vector3(marker.x, floor + .02f, marker.z),
                Vector3.up, Lift + HalfHeight);
            float highest = Mathf.Min(Lift, ceilingDistance + .02f - HalfHeight - .04f);
            for (float lift = highest; lift >= HalfHeight; lift -= .15f)
            {
                at = new Vector3(marker.x, floor + lift, marker.z);
                if (IsClear(bsp, root, at)) return true;
            }
            if (NavMesh.SamplePosition(marker, out var nearby, 1f, NavMesh.AllAreas))
            {
                at = nearby.position + Vector3.up * (HalfHeight + .04f);
                if (IsClear(bsp, root, at)) return true;
            }
            at = default;
            return false;
        }

        internal static bool IsClear(SourceBsp bsp, Transform root, Vector3 at)
        {
            if (bsp.SolidAt(SourceBsp.Direction(at) / SourceBsp.Units)) return false;
            float core = HalfHeight - PlayerHull.Radius;
            foreach (var collider in Physics.OverlapCapsule(at - Vector3.up * core, at + Vector3.up * core, HullRadius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (collider.transform.IsChildOf(root) && SourceCollision.Blocks(collider, SourceMask.Player)) return false;
            return true;
        }

        private static float SurfaceDistance(Transform root, Vector3 origin, Vector3 direction, float distance)
        {
            float nearest = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(origin, direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (hit.collider.transform.IsChildOf(root) && SourceCollision.Blocks(hit.collider, SourceMask.Player) && hit.normal.y * direction.y < -.5f)
                    nearest = Mathf.Min(nearest, hit.distance);
            return nearest;
        }
    }
}
