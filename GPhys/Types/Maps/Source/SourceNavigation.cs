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

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using PathNode = GPhys.Types.PathFinder.PathNode;

namespace GPhys.Types.Maps.Source
{
    internal static class SourceNavigation
    {
        private const float Unit = SourceBsp.Units;

        internal static void Install(PathFinder.RuntimeMapNavigation nav, SourceBsp bsp, Transform root)
        {
            var nodes = new List<PathNode>();
            var types = new HashSet<PathNode.NodeType>();
            var hits = new RaycastHit[32];
            foreach (var entity in bsp.Entities)
            {
                PathNode.NodeType type;
                switch (entity.Kind)
                {
                    case "info_node": case "info_node_hint":
                        type = PathNode.NodeType.Ground;
                        break;
                    case "info_node_air": case "info_node_air_hint":
                        type = PathNode.NodeType.Air;
                        break;
                    case "info_node_climb":
                        type = PathNode.NodeType.Climb;
                        break;
                    default: continue;
                }
                Vector3 position = entity.Position;
                if (type == PathNode.NodeType.Ground && !entity.HasFlag(512) && !Ground(root, hits, ref position)) continue;
                types.Add(type);
                nodes.Add(new PathNode { Position = position, Type = type });
            }
            if (nodes.Count == 0) return;
            foreach (var generated in PathFinder.Nodes)
                if (!types.Contains(generated.Type)) nodes.Add(generated);
            nav.InstallNodes(nodes, types.Contains(PathNode.NodeType.Air) ? 1440 * Unit : 24f);
        }

        private static bool Ground(Transform root, RaycastHit[] hits, ref Vector3 position)
        {
            // hl2 drops a flat hull for each npc size. the runtime mesh uses one human hull.
            var half = new Vector3(13, .05f, 13) * Unit;
            var start = position + Vector3.up * (.15f * Unit);
            int count = Physics.BoxCastNonAlloc(start, half, Vector3.down, hits, Quaternion.identity,
                384f * Unit, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance <= 0f || hit.normal.y < .5f || hit.rigidbody ||
                    !hit.collider.transform.IsChildOf(root) || !SourceCollision.Navigation(hit.collider)) continue;
                nearest = Mathf.Min(nearest, hit.distance);
            }
            if (nearest > 100.1f * Unit) return false;
            var floor = position + Vector3.up * (.2f * Unit - nearest);
            if (!NavMesh.SamplePosition(floor, out var sample, 24f * Unit, NavMesh.AllAreas)) return false;
            position = sample.position;
            return true;
        }
    }
}
