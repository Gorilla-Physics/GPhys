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
using UnityEngine.AI;

namespace GPhys.Types.Maps.Source
{
    // hl2 npcs walk between hand placed nodes, the navmesh only knows about floors it managed to bake.
    // so wherever valve drew a line and the mesh can't get there (or takes the scenic route), the line wins.
    internal sealed class SourceNodeWalk : MonoBehaviour
    {
        private const int Version = 37, Hulls = 10, NodeSize = 61, LinkSize = 4 + Hulls, GroundNode = 2, GroundMove = 1;
        private const int ChecksPerFrame = 6;
        private const float Unit = SourceBsp.Units, Detour = 2.5f;

        private sealed class Line
        {
            internal Vector3 A, B;
            internal NavMeshLinkInstance Link;
        }

        private readonly List<Line> lines = new();
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private int next;
        internal static SourceNodeWalk Active { get; private set; }
        internal SourceNodeGraph Graph { get; private set; }
        private NavMeshPath scratch;
        internal NavMeshPath Scratch => scratch ??= new NavMeshPath();
        private SourceEntityIO entities;
        internal int Count => lines.Count;
        internal int OpenLines { get; private set; }

        internal static List<(Vector3 A, Vector3 B)> Read(byte[] ain)
        {
            var found = new List<(Vector3, Vector3)>();
            if (ain == null || ain.Length < 16 || BitConverter.ToInt32(ain, 0) != Version) return found;
            int count = BitConverter.ToInt32(ain, 8);
            if (count < 1 || 12 + (long)count * NodeSize + 4 > ain.Length) return found;
            int linkAt = 12 + count * NodeSize, links = BitConverter.ToInt32(ain, linkAt);
            linkAt += 4;
            if (links < 0 || linkAt + (long)links * LinkSize > ain.Length) return found;

            bool Node(int index, out Vector3 at)
            {
                at = default;
                if (index < 0 || index >= count) return false;
                int o = 12 + index * NodeSize;
                if (ain[o + 56] != GroundNode) return false;
                // every hull stands at its own height. humans are hull zero.
                at = SourceBsp.World(new Vector3(BitConverter.ToSingle(ain, o), BitConverter.ToSingle(ain, o + 4),
                    BitConverter.ToSingle(ain, o + 8) + BitConverter.ToSingle(ain, o + 16)));
                return true;
            }

            for (int i = 0; i < links; i++, linkAt += LinkSize)
                if ((ain[linkAt + 4] & GroundMove) != 0 && Node(BitConverter.ToInt16(ain, linkAt), out var a) &&
                    Node(BitConverter.ToInt16(ain, linkAt + 2), out var b)) found.Add((a, b));
            return found;
        }

        // prop doors get opened by whoever walks into them. func_doors don't, valve's npcs just stand there and wait too.
        internal bool Opens(Collider hit) => entities && entities.NpcDoor(hit);
        internal bool Open(Collider hit, GPhys.Abstracts.GNPC npc) => entities && entities.NpcOpenDoor(hit, npc);

        internal void Bind(byte[] ain, SourceEntityIO io = null)
        {
            entities = io;
            Graph = SourceNodeGraph.Read(ain);
            if (Graph != null) Active = this;
            var path = new NavMeshPath();
            foreach (var (a, b) in Read(ain))
            {
                if (!NavMesh.SamplePosition(a, out var from, 40f * Unit, NavMesh.AllAreas) ||
                    !NavMesh.SamplePosition(b, out var to, 40f * Unit, NavMesh.AllAreas)) continue;
                float straight = Vector3.Distance(from.position, to.position);
                if (straight < 8f * Unit) continue;
                if (NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) &&
                    path.status == NavMeshPathStatus.PathComplete && Length(path) <= straight * Detour) continue;
                lines.Add(new Line { A = from.position, B = to.position });
            }
            for (int i = 0; i < lines.Count; i++) Check(lines[i]);
        }

        private static float Length(NavMeshPath path)
        {
            float length = 0f;
            var corners = path.corners;
            for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            return length;
        }

        // valve's graph ignores doors and lets the npc deal with it. ours waits for the door.
        private void Check(Line line)
        {
            bool clear = Clear(line.A, line.B);
            if (clear == line.Link.valid) return;
            if (clear)
            {
                line.Link = NavMesh.AddLink(new NavMeshLinkData
                {
                    startPosition = line.A, endPosition = line.B, bidirectional = true, width = 0f,
                    costModifier = -1f, area = 0, agentTypeID = 0,
                });
                if (line.Link.valid) OpenLines++;
            }
            else
            {
                line.Link.Remove();
                OpenLines--;
            }
        }

        private bool Clear(Vector3 a, Vector3 b)
        {
            Vector3 up = Vector3.up * (36f * Unit), delta = b - a;
            int count = Physics.SphereCastNonAlloc(a + up, 10f * Unit, delta.normalized, hits, delta.magnitude,
                Physics.AllLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i].collider;
                if (hit.transform.IsChildOf(transform) && SourceCollision.Navigation(hit) &&
                    (!hit.attachedRigidbody || hit.attachedRigidbody.isKinematic) &&
                    !hit.GetComponentInParent<GPhys.Abstracts.GNPC>()) return false;
            }
            return true;
        }

        private void Update()
        {
            for (int i = 0; i < ChecksPerFrame && i < lines.Count; i++)
            {
                next = (next + 1) % lines.Count;
                Check(lines[next]);
            }
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            foreach (var line in lines)
                if (line.Link.valid) line.Link.Remove();
        }
    }
}
