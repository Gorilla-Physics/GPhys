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
using System.Collections.Generic;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    // the strider bits of hl2's own .ain node graph. striders walk these lines and nothing else.
    internal sealed class SourceStriderGraph
    {
        internal const int Hint = 904;
        private const int Version = 37, Hulls = 10, LargeCentered = 8, Fly = 4;
        private readonly List<Vector3> nodes = new();
        private readonly List<List<int>> links = new();

        internal int Count => nodes.Count;

        internal static bool IsNode(SourceBsp.Entity entity) =>
            entity.Kind == "info_node_air_hint" && (int)entity.Keys.Number("hinttype") == Hint;

        internal static SourceStriderGraph Load(byte[] ain, IEnumerable<SourceBsp.Entity> entities)
        {
            if (ain == null || ain.Length < 16 || BitConverter.ToInt32(ain, 0) != Version) return null;
            var hints = new Dictionary<int, Vector3>();
            foreach (var entity in entities)
                if (IsNode(entity)) hints[(int)entity.Keys.Number("nodeid", -1)] = entity.Position;
            const int nodeSize = 61, linkSize = 4 + Hulls;
            int count = BitConverter.ToInt32(ain, 8), at = 12 + count * nodeSize;
            if (hints.Count == 0 || count < 1 || at < 0 || at > ain.Length - 4) return null;
            int linkCount = BitConverter.ToInt32(ain, at), link = at + 4;
            long table = link + (long)linkCount * linkSize;
            if (linkCount < 0 || table + count * 4L > ain.Length) return null;

            var graph = new SourceStriderGraph();
            var mine = new Dictionary<int, int>();
            for (int i = 0; i < count; i++)
            {
                if (!hints.TryGetValue(BitConverter.ToInt32(ain, (int)table + i * 4), out var position)) continue;
                mine[i] = graph.nodes.Count;
                graph.nodes.Add(position);
                graph.links.Add(new List<int>());
            }
            for (int i = 0; i < linkCount; i++, link += linkSize)
            {
                if ((ain[link + 4 + LargeCentered] & Fly) == 0 ||
                    !mine.TryGetValue(BitConverter.ToInt16(ain, link), out int a) ||
                    !mine.TryGetValue(BitConverter.ToInt16(ain, link + 2), out int b)) continue;
                graph.links[a].Add(b);
                graph.links[b].Add(a);
            }
            return graph.nodes.Count > 0 ? graph : null;
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private int Nearest(Vector3 position)
        {
            int best = 0;
            for (int i = 1; i < nodes.Count; i++)
                if (Flat(nodes[i], position) < Flat(nodes[best], position)) best = i;
            return best;
        }

        // shortest walk between the nodes closest to both ends.
        internal List<Vector3> Route(Vector3 from, Vector3 to)
        {
            int start = Nearest(from), end = Nearest(to);
            var cost = new float[nodes.Count];
            var previous = new int[nodes.Count];
            var done = new bool[nodes.Count];
            Array.Fill(cost, float.PositiveInfinity);
            Array.Fill(previous, -1);
            cost[start] = 0f;
            while (true)
            {
                int current = -1;
                for (int i = 0; i < nodes.Count; i++)
                    if (!done[i] && cost[i] < float.PositiveInfinity && (current < 0 || cost[i] < cost[current])) current = i;
                if (current < 0)
                {
                    // valve left a few nodes on islands. get as close as the lines go.
                    end = start;
                    for (int i = 0; i < nodes.Count; i++)
                        if (done[i] && Flat(nodes[i], to) < Flat(nodes[end], to)) end = i;
                    break;
                }
                if (current == end) break;
                done[current] = true;
                foreach (int next in links[current])
                {
                    float total = cost[current] + Flat(nodes[current], nodes[next]);
                    if (total >= cost[next]) continue;
                    cost[next] = total;
                    previous[next] = current;
                }
            }
            var route = new List<Vector3>();
            for (int i = end; i >= 0; i = previous[i]) route.Insert(0, nodes[i]);
            // already standing on the first line? no walking back to its start.
            if (route.Count > 1)
            {
                Vector3 line = route[1] - route[0], offset = from - route[0];
                line.y = offset.y = 0f;
                float along = line.sqrMagnitude > 0f ? Vector3.Dot(offset, line) / line.sqrMagnitude : 0f;
                if (along > 0f && Flat(route[0] + line * Mathf.Clamp01(along), from) < 40f * SourceBsp.Units) route.RemoveAt(0);
            }
            return route;
        }
    }

    internal sealed partial class SourceEntityIO
    {
        private SourceStriderGraph striderGraph;
        private bool striderGraphRead;
        private readonly RaycastHit[] striderHits = new RaycastHit[32];

        internal SourceStriderGraph StriderGraph
        {
            get
            {
                if (striderGraphRead || visualGeometry == null || mapBsp == null) return striderGraph;
                striderGraphRead = true;
                return striderGraph = SourceStriderGraph.Load(
                    visualGeometry.VisualContent.Read("maps/graphs/" + mapBsp.MapName + ".ain"), mapBsp.Entities);
            }
        }

        // straight there when nothing is in the way, over the nodes when a building is. roaming never leaves the nodes.
        private List<Vector3> StriderRoute(Transform strider, Vector3 to, bool roam)
        {
            var graph = StriderGraph;
            if (graph == null) return null;
            Vector3 from = strider.position;
            if (!roam)
            {
                Vector3 delta = to - from;
                delta.y = 0f;
                float length = delta.magnitude;
                if (length < 64f * SourceBsp.Units) return null;
                int count = Physics.SphereCastNonAlloc(from, 38f * SourceBsp.Units, delta / length, striderHits, length,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                for (int i = 0; i < count && !blocked; i++)
                {
                    var hit = striderHits[i].collider;
                    blocked = !hit.attachedRigidbody && hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(strider) &&
                        SourceCollision.Navigation(hit);
                }
                if (!blocked) return null;
            }
            return graph.Route(from, to);
        }
    }
}
