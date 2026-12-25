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
using GPhys.Abstracts;
using UnityEngine;
using UnityEngine.AI;

namespace GPhys.Types.Maps.Source
{
    // the .ain file as valve's npcs see it. dots, lines, and who's allowed to walk them.
    internal sealed class SourceNodeGraph
    {
        internal const int Human = 0, WideHuman = 2;
        private const int Version = 37, Hulls = 10, NodeSize = 61, LinkSize = 4 + Hulls, GroundNode = 2, GroundMove = 1;
        private const float Unit = SourceBsp.Units, Stale = 4f;

        private readonly Vector3[] points;
        private readonly float[] offsets;
        private readonly bool[] ground;
        private readonly List<(int To, int Edge)>[] exits;
        private readonly byte[] moves;
        private readonly float[] closedUntil;
        private readonly float[] cost;
        private readonly int[] from, via, stamp;
        private readonly bool[] done;
        private readonly List<(float Score, int Node)> open = new();
        private int run;

        internal int Nodes => points.Length;
        internal int Links => closedUntil.Length;

        private SourceNodeGraph(int count, int links)
        {
            points = new Vector3[count];
            offsets = new float[count * Hulls];
            ground = new bool[count];
            exits = new List<(int, int)>[count];
            moves = new byte[links * Hulls];
            closedUntil = new float[links];
            cost = new float[count];
            from = new int[count];
            via = new int[count];
            stamp = new int[count];
            done = new bool[count];
        }

        internal static SourceNodeGraph Read(byte[] ain)
        {
            if (ain == null || ain.Length < 16 || BitConverter.ToInt32(ain, 0) != Version) return null;
            int count = BitConverter.ToInt32(ain, 8);
            if (count < 2 || 12 + (long)count * NodeSize + 4 > ain.Length) return null;
            int at = 12 + count * NodeSize, links = BitConverter.ToInt32(ain, at);
            at += 4;
            if (links < 1 || at + (long)links * LinkSize > ain.Length) return null;
            var graph = new SourceNodeGraph(count, links);
            for (int i = 0; i < count; i++)
            {
                int o = 12 + i * NodeSize;
                graph.points[i] = new Vector3(BitConverter.ToSingle(ain, o), BitConverter.ToSingle(ain, o + 4), BitConverter.ToSingle(ain, o + 8));
                for (int h = 0; h < Hulls; h++) graph.offsets[i * Hulls + h] = BitConverter.ToSingle(ain, o + 16 + h * 4);
                graph.ground[i] = ain[o + 56] == GroundNode;
                graph.exits[i] = new List<(int, int)>();
            }
            for (int i = 0; i < links; i++, at += LinkSize)
            {
                int a = BitConverter.ToInt16(ain, at), b = BitConverter.ToInt16(ain, at + 2);
                if (a < 0 || b < 0 || a >= count || b >= count || !graph.ground[a] || !graph.ground[b]) continue;
                for (int h = 0; h < Hulls; h++) graph.moves[i * Hulls + h] = ain[at + 4 + h];
                graph.exits[a].Add((b, i));
                graph.exits[b].Add((a, i));
            }
            return graph;
        }

        internal Vector3 Point(int node, int hull) => SourceBsp.World(points[node] + new Vector3(0, 0, offsets[node * Hulls + hull]));

        // GetNearestNode. closest first, the caller checks if you can actually get there.
        internal void Near(Vector3 at, int hull, float range, List<(float Distance, int Node)> found)
        {
            found.Clear();
            for (int i = 0; i < points.Length; i++)
            {
                if (!ground[i] || exits[i].Count == 0) continue;
                float distance = (Point(i, hull) - at).sqrMagnitude;
                if (distance <= range * range) found.Add((distance, i));
            }
            found.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        }

        internal void Close(int edge) => closedUntil[edge] = Time.time + Stale;

        internal bool Find(int start, int goal, int hull, Func<Vector3, Vector3, bool> allowed, List<(int Node, int Edge)> route)
        {
            route.Clear();
            run++;
            open.Clear();
            Vector3 end = Point(goal, hull);
            Visit(start, 0f, -1, -1);
            while (open.Count > 0)
            {
                int node = Pop();
                if (done[node]) continue;
                done[node] = true;
                if (node == goal)
                {
                    for (int n = goal; n >= 0; n = from[n]) route.Add((n, via[n]));
                    route.Reverse();
                    return true;
                }
                Vector3 here = Point(node, hull);
                foreach (var (to, edge) in exits[node])
                {
                    if ((moves[edge * Hulls + hull] & GroundMove) == 0 || closedUntil[edge] > Time.time) continue;
                    Vector3 there = Point(to, hull);
                    float next = cost[node] + Vector3.Distance(here, there);
                    if (stamp[to] == run && (done[to] || cost[to] <= next) || !allowed(here, there)) continue;
                    Visit(to, next, node, edge);
                }
            }
            return false;

            void Visit(int node, float spent, int parent, int edge)
            {
                if (stamp[node] != run) done[node] = false;
                stamp[node] = run;
                cost[node] = spent;
                from[node] = parent;
                via[node] = edge;
                Push(spent + Vector3.Distance(Point(node, hull), end), node);
            }
        }

        private void Push(float score, int node)
        {
            open.Add((score, node));
            int i = open.Count - 1;
            while (i > 0 && open[(i - 1) / 2].Score > open[i].Score)
            {
                (open[i], open[(i - 1) / 2]) = (open[(i - 1) / 2], open[i]);
                i = (i - 1) / 2;
            }
        }

        private int Pop()
        {
            int node = open[0].Node, last = open.Count - 1;
            open[0] = open[last];
            open.RemoveAt(last);
            for (int i = 0; ;)
            {
                int child = i * 2 + 1;
                if (child >= last) break;
                if (child + 1 < last && open[child + 1].Score < open[child].Score) child++;
                if (open[i].Score <= open[child].Score) break;
                (open[i], open[child]) = (open[child], open[i]);
                i = child;
            }
            return node;
        }
    }

    // CAI_Navigator, CAI_Pathfinder and CAI_MoveProbe squashed into one guy's legs.
    // straight line if his hull fits, valve's nodes if it doesn't, and the navmesh only when valve drew nothing.
    internal sealed class SourceNodeWalker
    {
        internal enum Way { None, Straight, Nodes, Mesh }

        private const float Unit = SourceBsp.Units, Step = 18f * Unit, NodeRange = 540f * Unit, Stand = .7f;
        private const float Gravity = 600f * Unit, Drop = 2048f * Unit, LightProp = 40f, GiveUp = 1.2f, Shortcut = .3f;
        private const int NearTries = 6, Reroutes = 4;
        private static readonly float[] Swerves = { 0f, 25f, 50f, 75f, 100f };
        private static readonly RaycastHit[] hits = new RaycastHit[32];
        private static readonly List<(float Distance, int Node)> near = new(), nearGoal = new();
        private static readonly List<(int Node, int Edge)> route = new();

        private readonly GNPC npc;
        private readonly Transform body;
        private readonly SourceNodeWalk map;
        private readonly float radius, height;
        private readonly int hull;
        private readonly List<Vector3> points = new(), planned = new();
        private readonly List<int> edges = new(), plannedEdges = new();
        private Collider blocker, floor;
        private Vector3 floorLast, goal;
        private int next, side = 1, reroutes;
        private float stuck, fall, nextShortcut;

        internal Vector3 Velocity { get; private set; }
        internal Vector3 Heading { get; private set; }
        internal float Speed = 60f * Unit, Tolerance = .3f;
        internal Way Used { get; private set; }
        private Way plannedWay;
        internal SourceNodeWalk Map => map;
        internal bool HasPath => next < points.Count;
        internal IReadOnlyList<Vector3> Points => points;
        internal int Next => next;

        internal SourceNodeWalker(GNPC npc, SourceNodeWalk map, float radius, float height)
        {
            this.npc = npc;
            this.map = map;
            this.radius = radius;
            this.height = height;
            body = npc.transform;
            hull = radius > 14f * Unit ? SourceNodeGraph.WideHuman : SourceNodeGraph.Human;
        }

        internal float Remaining
        {
            get
            {
                if (!HasPath) return 0f;
                Vector3 at = body.position;
                float left = Flat(points[next] - at).magnitude;
                for (int i = next + 1; i < points.Count; i++) left += Vector3.Distance(points[i - 1], points[i]);
                return left;
            }
        }

        internal void Stop()
        {
            points.Clear();
            edges.Clear();
            next = 0;
            Velocity = Heading = Vector3.zero;
            stuck = 0f;
            reroutes = 0;
        }

        internal Vector3 Along(float distance)
        {
            Vector3 at = body.position;
            for (int i = next; i < points.Count; i++)
            {
                float d = Vector3.Distance(at, points[i]);
                if (d >= distance) return at + (points[i] - at).normalized * distance;
                distance -= d;
                at = points[i];
            }
            return at;
        }

        // figures out a way there, doesn't take it yet.
        internal bool Plan(Vector3 target, float reach, out Vector3 end)
        {
            planned.Clear();
            plannedEdges.Clear();
            plannedWay = Way.None;
            Vector3 at = body.position;
            if (!Floor(target + Vector3.up * Step, Step + Mathf.Max(reach, 72f * Unit), out var under))
            {
                end = default;
                return false;
            }
            end = under.point;
            if (Straight(at, end))
            {
                Add(end, -1);
                plannedWay = Way.Straight;
                return true;
            }
            if (Nodes(at, end))
            {
                plannedWay = Way.Nodes;
                return true;
            }
            if (Mesh(at, end))
            {
                plannedWay = Way.Mesh;
                return true;
            }
            return false;
        }

        internal void Take(Vector3 end, float tolerance)
        {
            points.Clear();
            points.AddRange(planned);
            edges.Clear();
            edges.AddRange(plannedEdges);
            Used = plannedWay;
            Tolerance = tolerance;
            goal = end;
            next = 0;
            stuck = 0f;
            nextShortcut = 0f;
            floor = null;
        }

        private void Add(Vector3 point, int edge)
        {
            planned.Add(point);
            plannedEdges.Add(edge);
        }

        private bool Allowed(Vector3 a, Vector3 b) => SourceGroundRoute.Allows(npc, a, b);

        private bool Nodes(Vector3 at, Vector3 end)
        {
            var graph = map.Graph;
            graph.Near(at, hull, NodeRange, near);
            graph.Near(end, hull, NodeRange, nearGoal);
            int start = Reach(near, at, false), last = start < 0 ? -1 : Reach(nearGoal, end, true);
            if (start < 0 || last < 0) return false;
            // doors, crates, whatever moved in since valve built this. shut that line for a bit and look again.
            for (int tries = 0; tries < Reroutes; tries++)
            {
                if (!graph.Find(start, last, hull, Allowed, route)) return false;
                int bad = -1;
                for (int i = 1; i < route.Count && bad < 0; i++)
                    if (!Sweep(graph.Point(route[i - 1].Node, hull), graph.Point(route[i].Node, hull), true) && !map.Opens(blocker)) bad = route[i].Edge;
                if (bad >= 0)
                {
                    graph.Close(bad);
                    continue;
                }
                foreach (var (node, edge) in route) Add(graph.Point(node, hull), edge);
                Add(end, -1);
                return true;
            }
            return false;

            int Reach(List<(float Distance, int Node)> list, Vector3 point, bool arriving)
            {
                for (int i = 0; i < list.Count && i < NearTries; i++)
                {
                    Vector3 node = graph.Point(list[i].Node, hull);
                    if (arriving ? Straight(node, point) : Straight(point, node)) return list[i].Node;
                }
                return -1;
            }
        }

        private bool Mesh(Vector3 at, Vector3 end)
        {
            if (!NavMesh.SamplePosition(at, out var from, .6f, NavMesh.AllAreas) || !NavMesh.SamplePosition(end, out var to, .6f, NavMesh.AllAreas)) return false;
            var mesh = map.Scratch;
            if (!NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, mesh) || mesh.status != NavMeshPathStatus.PathComplete ||
                !SourceGroundRoute.Allows(npc, at, mesh)) return false;
            foreach (var corner in mesh.corners) Add(corner, -1);
            return planned.Count > 0;
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        // CTraceFilterNav. people and light junk don't count when planning, they'll be gone by the time you get there.
        private bool Blocks(Collider hit, bool planning)
        {
            if (!hit || hit.isTrigger || hit.transform.IsChildOf(body)) return false;
            var rigid = hit.attachedRigidbody;
            if (rigid && !rigid.isKinematic) return !planning && rigid.mass >= LightProp && SourceCollision.Navigation(hit);
            if (hit.GetComponentInParent<GNPC>() is { } other) return !planning && !other.IsDead;
            return hit.transform.IsChildOf(map.transform) && SourceCollision.Navigation(hit);
        }

        // the hull trace. starts a step off the floor, because valve lets you walk up that much for free.
        private bool Sweep(Vector3 a, Vector3 b, bool planning)
        {
            blocker = null;
            Vector3 delta = b - a;
            float length = delta.magnitude, r = radius * .9f;
            if (length < 1e-4f) return true;
            Vector3 low = a + Vector3.up * (Step + r), high = a + Vector3.up * Mathf.Max(Step + r, height - r);
            int count = Physics.CapsuleCastNonAlloc(low, high, r, delta / length, hits, length, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                // already inside it. getting out is allowed.
                if (hits[i].distance <= 0f || hits[i].distance >= best || !Blocks(hits[i].collider, planning)) continue;
                best = hits[i].distance;
                blocker = hits[i].collider;
            }
            return !blocker;
        }

        private bool Floor(Vector3 above, float depth, out RaycastHit found)
        {
            found = default;
            int count = Physics.RaycastNonAlloc(above, Vector3.down, hits, depth, Physics.AllLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= best || hit.normal.y < Stand || hit.collider.attachedRigidbody is { isKinematic: false } ||
                    hit.collider.GetComponentInParent<GNPC>() || !Blocks(hit.collider, true)) continue;
                best = hit.distance;
                found = hit;
            }
            return best < float.MaxValue;
        }

        // GroundMoveLimit. your whole body has to fit and there has to be a floor the entire way.
        private bool Straight(Vector3 a, Vector3 b)
        {
            float length = Flat(b - a).magnitude;
            if (!Allowed(a, b)) return false;
            if (Mathf.Abs(b.y - a.y) < Step && !Sweep(a, b, true)) return false;
            int steps = Mathf.Max(1, Mathf.CeilToInt(length / (16f * Unit)));
            Vector3 at = a, stride = Flat(b - a) / steps;
            for (int i = 0; i < steps; i++)
            {
                if (!Floor(at + stride + Vector3.up * Step, Step * 2f, out var under)) return false;
                Vector3 to = new(at.x + stride.x, under.point.y, at.z + stride.z);
                if (!Sweep(at, to, true)) return false;
                at = to;
            }
            return Mathf.Abs(at.y - b.y) <= Step;
        }

        internal void Move(float dt)
        {
            Velocity = Vector3.zero;
            if (!HasPath || dt <= 0f) return;
            Vector3 start = body.position, at = start;
            if (Time.time >= nextShortcut)
            {
                // SimplifyPath. no need to touch every dot on the way.
                nextShortcut = Time.time + Shortcut;
                if (next + 1 < points.Count && Straight(at, points[next + 1])) next++;
            }
            float left = Speed * dt;
            while (left > 1e-5f && HasPath)
            {
                Vector3 to = Flat(points[next] - at);
                float distance = to.magnitude;
                bool last = next == points.Count - 1;
                if (distance <= (last ? .01f : .06f))
                {
                    next++;
                    continue;
                }
                float go = Mathf.Min(left, distance);
                if (!TryStep(ref at, to / distance, go, distance)) break;
                left -= go;
            }
            Vector3 moved = at - start;
            if (moved.sqrMagnitude > 1e-9f)
            {
                body.position = at;
                Velocity = moved / dt;
            }
            if (Flat(moved).magnitude > Speed * dt * .25f || !HasPath)
            {
                stuck = 0f;
                return;
            }
            if (blocker && map.Open(blocker, npc)) stuck = Mathf.Min(stuck, GiveUp * .5f);
            stuck += dt;
            if (stuck < GiveUp) return;
            stuck = 0f;
            int edge = next < edges.Count ? edges[next] : -1;
            if (edge >= 0) map.Graph.Close(edge);
            Vector3 end = goal;
            float close = Tolerance;
            if (++reroutes <= Reroutes && Plan(end, 1.8f, out _)) Take(end, close);
            else Stop();
        }

        private bool TryStep(ref Vector3 at, Vector3 direction, float go, float distance)
        {
            float feel = Mathf.Max(go, Mathf.Min(distance, radius * 2f));
            Collider first = null;
            for (int i = 0; i < Swerves.Length; i++)
                for (int turn = 0; turn < (i == 0 ? 1 : 2); turn++)
                {
                    int way = turn == 0 ? side : -side;
                    Vector3 try_ = Quaternion.Euler(0f, Swerves[i] * way, 0f) * direction;
                    if (!Sweep(at, at + try_ * feel, false))
                    {
                        first ??= blocker;
                        continue;
                    }
                    Vector3 to = at + try_ * go;
                    if (!Floor(to + Vector3.up * Step, Step * 2f, out var under)) continue;
                    if (i > 0) side = way;
                    to.y = Mathf.MoveTowards(at.y, under.point.y, Mathf.Max(go * 1.5f, .02f));
                    at = to;
                    Heading = try_;
                    blocker = first;
                    return true;
                }
            blocker = first;
            return false;
        }

        // somebody else is steering. same feet, same steps, no route.
        internal Vector3 Slide(Vector3 delta)
        {
            Vector3 flat = Flat(delta), start = body.position, at = start;
            float length = flat.magnitude;
            if (length < 1e-5f || !TryStep(ref at, flat / length, length, length)) return Vector3.zero;
            body.position = at;
            body.transform.position = at;
            return at - start;
        }

        // standing around. lifts take you with them, and floors that stopped existing let go of you.
        internal void Settle(float dt)
        {
            Velocity = Vector3.zero;
            Vector3 at = body.position;
            if (floor && (floor.transform.position - floorLast).sqrMagnitude > 1e-9f)
            {
                at += floor.transform.position - floorLast;
                body.position = at;
            }
            if (!Floor(at + Vector3.up * Step, Step + Drop, out var under))
            {
                floor = null;
                fall = 0f;
                return;
            }
            float gap = at.y - under.point.y;
            if (gap <= 2f * Unit)
            {
                fall = 0f;
                at.y = under.point.y;
            }
            else
            {
                fall += Gravity * dt;
                at.y = Mathf.Max(under.point.y, at.y - fall * dt);
            }
            if (Mathf.Abs(at.y - body.position.y) > 1e-5f) body.position = at;
            floor = under.collider;
            floorLast = floor.transform.position;
        }
    }
}
