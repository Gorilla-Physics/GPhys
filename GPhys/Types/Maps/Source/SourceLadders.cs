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
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        internal readonly List<BoxCollider> Ladders = new();
        private readonly Dictionary<BoxCollider, Actor> ladderOwners = new();
        private readonly Dictionary<BoxCollider, List<Vector3>> ladderDismounts = new();

        internal IReadOnlyList<Vector3> LadderDismounts(BoxCollider ladder) =>
            ladder && ladderDismounts.TryGetValue(ladder, out var points) ? points : null;

        internal void BindLadders()
        {
            // func_ladder.cpp:512 CInfoLadderDismount: non-solid, MOVETYPE_NONE and EF_NODRAW. Its origin is the exit spot.
            var dismounts = new List<(Vector3 Position, string Target)>();
            foreach (var actor in actors)
            {
                if (actor.Entity.Kind != "info_ladder_dismount" || actor.Removed || !actor.Object) continue;
                dismounts.Add((actor.Object.transform.position, actor.Entity.Keys.Get("target")));
            }
            var paired = new HashSet<Actor>();
            foreach (var actor in actors)
            {
                var keys = actor.Entity.Keys;
                Vector3 a, b;
                switch (actor.Entity.Kind)
                {
                    case "func_useableladder":
                        if (actor.Entity.HasFlag(1) || !keys.TryGetVector("point0", out a) || !keys.TryGetVector("point1", out b))
                            continue;
                        break;
                    case "func_ladderendpoint":
                        var other = Find(keys.Get("target"));
                        if (other?.Entity.Kind != "func_ladderendpoint" || paired.Contains(actor) || paired.Contains(other)) continue;
                        paired.Add(actor);
                        paired.Add(other);
                        a = actor.Entity.Origin;
                        b = other.Entity.Origin;
                        break;
                    case "func_ladder": case "info_ladder":
                        a = actor.Entity.Origin + Vector3.forward * keys.Number("mins.z");
                        b = actor.Entity.Origin + Vector3.forward * keys.Number("maxs.z");
                        break;
                    default: continue;
                }
                var start = SourceBsp.World(a);
                var end = SourceBsp.World(b);
                if ((end - start).sqrMagnitude < .0001f) continue;
                var obj = new GameObject("climb volume");
                obj.transform.SetParent(actor.Object.transform, false);
                obj.transform.SetPositionAndRotation((start + end) * .5f, Quaternion.FromToRotation(Vector3.up, end - start));
                var box = obj.AddComponent<BoxCollider>();
                box.size = new Vector3(32f * SourceBsp.Units, SourceBsp.World(b - a).magnitude, 32f * SourceBsp.Units);
                if (actor.Entity.Kind is "info_ladder" or "func_ladder")
                {
                    var min = new Vector3(keys.Number("mins.x"), keys.Number("mins.y"), keys.Number("mins.z"));
                    var max = new Vector3(keys.Number("maxs.x"), keys.Number("maxs.y"), keys.Number("maxs.z"));
                    var extent = SourceBsp.World(max - min);
                    box.size = Vector3.Max(extent, -extent) + new Vector3(8, 0, 8) * SourceBsp.Units;
                    box.center = obj.transform.InverseTransformPoint(SourceBsp.World(actor.Entity.Origin + (min + max) * .5f));
                }
                box.isTrigger = true;
                GameBindings.MakeLadder(obj);
                box.enabled = actor.Enabled;
                Ladders.Add(box);
                ladderOwners.Add(box, actor);
                // func_ladder.cpp:160 CFuncLadder::Activate: only useable ladders search for dismount nodes.
                if (actor.Entity.Kind == "func_useableladder")
                    GatherDismounts(box, start, end, keys.Get("targetname"), dismounts);
            }
        }

        private void GatherDismounts(BoxCollider box, Vector3 start, Vector3 end, string ladderName,
            List<(Vector3 Position, string Target)> dismounts)
        {
            if (dismounts.Count == 0) return;
            // func_ladder.cpp:180 SearchForDismountPoints: the top, the bottom and every 40 HU upward.
            Vector3 top = end.z >= start.z ? end : start;
            Vector3 bottom = end.z >= start.z ? start : end;
            var found = new HashSet<int>();
            var points = new List<Vector3>();
            float radius = 100f * SourceBsp.Units;
            void Search(Vector3 center)
            {
                for (int i = 0; i < dismounts.Count; i++)
                {
                    var node = dismounts[i];
                    if (found.Contains(i) || (node.Position - center).sqrMagnitude >= radius * radius) continue;
                    // func_ladder.cpp:364: a node with a target key belongs only to the ladder its target names.
                    if (node.Target.Length > 0 && !node.Target.Equals(ladderName, StringComparison.OrdinalIgnoreCase)) continue;
                    found.Add(i);
                    points.Add(node.Position);
                }
            }
            Search(top);
            Search(bottom);
            Vector3 direction = top - bottom;
            float length = direction.magnitude;
            direction /= length;
            float step = 40f * SourceBsp.Units;
            for (float remaining = length - step; remaining > 0f; remaining -= step)
                Search(bottom + direction * (length - remaining));
            if (points.Count > 0) ladderDismounts[box] = points;
        }

        internal void LadderChanged(BoxCollider before, BoxCollider after, GameObject player)
        {
            if (before == after) return;
            if (before && ladderOwners.TryGetValue(before, out var old)) Fire(old, "OnPlayerGotOffLadder", player);
            if (after && ladderOwners.TryGetValue(after, out var next)) Fire(next, "OnPlayerGotOnLadder", player);
        }
    }
}
