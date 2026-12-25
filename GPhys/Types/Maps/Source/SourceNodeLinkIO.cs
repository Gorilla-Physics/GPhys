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

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceEntityIO
    {
        private static SourceEntityIO nodeLinkMap;
        private readonly Dictionary<int, SourceBsp.Entity> linkNodes = new();
        private readonly List<NodeRestriction> nodeRestrictions = new();
        private const float LinkUnit = SourceBsp.Units;

        private sealed class NodeRestriction
        {
            internal Actor Actor;
            internal bool Open, Invert, Air, Ground, Radial, AtRest;
            internal string Allowed;
            internal Vector3 Start, End, RestPosition;
            internal Bounds LocalBounds;
            internal float Radius, NextPoll;
        }

        private static bool IsNodeLink(string kind) =>
            kind is "info_node_link" or "info_node_link_controller" or "info_radial_link_controller";

        private void IndexLinkNode(Actor actor)
        {
            if (actor.Entity.Kind is not ("info_node" or "info_node_hint" or "info_node_air" or "info_node_air_hint" or "info_node_climb")) return;
            if (int.TryParse(actor.Entity.Keys.Get("nodeid"), out int id)) linkNodes.TryAdd(id, actor.Entity);
        }

        private void ActivateNodeLinks(IEnumerable<Actor> group)
        {
            foreach (var actor in group)
            {
                if (actor.TemplateOnly || actor.Removed || !IsNodeLink(actor.Entity.Kind)) continue;
                var keys = actor.Entity.Keys;
                var link = new NodeRestriction
                {
                    Actor = actor,
                    Open = keys.Number("initialstate") == 1,
                    Allowed = keys.Get("AllowUse"),
                    Invert = keys.Number("InvertAllow") != 0
                };
                switch (actor.Entity.Kind)
                {
                    case "info_node_link":
                        // ai_dynamiclink.cpp:237-295. bsp ids are hammer node ids.
                        if (!int.TryParse(keys.Get("startnode"), out int from) || !int.TryParse(keys.Get("endnode"), out int to) ||
                            from == to || !linkNodes.TryGetValue(from, out var start) || !linkNodes.TryGetValue(to, out var end)) continue;
                        link.Start = start.Position;
                        link.End = end.Position;
                        link.Air = start.Kind.StartsWith("info_node_air", StringComparison.Ordinal) &&
                            end.Kind.StartsWith("info_node_air", StringComparison.Ordinal);
                        link.Ground = !link.Air && !start.Kind.StartsWith("info_node_air", StringComparison.Ordinal) &&
                            !end.Kind.StartsWith("info_node_air", StringComparison.Ordinal);
                        break;
                    case "info_node_link_controller":
                        // ai_dynamiclink.cpp:46-107 expands the volume by one hammer unit.
                        if (!keys.TryGetVector("mins", out var mins) || !keys.TryGetVector("maxs", out var maxs)) continue;
                        mins = SourceBsp.Direction(mins) * LinkUnit;
                        maxs = SourceBsp.Direction(maxs) * LinkUnit;
                        link.LocalBounds.SetMinMax(Vector3.Min(mins, maxs) - Vector3.one * LinkUnit,
                            Vector3.Max(mins, maxs) + Vector3.one * LinkUnit);
                        link.Ground = link.Air = true;
                        break;
                    default:
                        link.Radial = true;
                        link.Ground = true;
                        link.Radius = Mathf.Max(0, keys.Number("radius")) * LinkUnit;
                        link.NextPoll = Time.time + UnityEngine.Random.value;
                        break;
                }
                nodeRestrictions.Add(link);
            }
            if (nodeRestrictions.Count > 0)
            {
                nodeLinkMap = this;
                SourceGroundRoute.SegmentAllowed = CheckGroundSegment;
            }
        }

        private bool NodeLinkInput(Actor actor, string input, string parameter)
        {
            var link = nodeRestrictions.Find(item => item.Actor == actor);
            if (link == null || link.Radial) return false;
            switch (input)
            {
                case "turnon": link.Open = true; return true;
                case "turnoff": link.Open = false; return true;
                case "setallowed" when actor.Entity.Kind == "info_node_link_controller":
                    link.Allowed = parameter; return true;
                case "setinvert" when actor.Entity.Kind == "info_node_link_controller":
                    link.Invert = parameter == "1" || parameter.Equals("true", StringComparison.OrdinalIgnoreCase);
                    return true;
                default: return false;
            }
        }

        // ai_dynamiclink.cpp:598-677. a sleeping parent makes nearby links stale until it moves.
        internal void UpdateNodeLinks(float now)
        {
            foreach (var link in nodeRestrictions)
            {
                if (!link.Radial || link.Actor.Removed || !link.Actor.Object || now < link.NextPoll) continue;
                link.NextPoll = now + .5f;
                var body = link.Actor.Object.transform.parent?.GetComponentInParent<Rigidbody>();
                var position = link.Actor.Object.transform.position;
                if (body && body.IsSleeping())
                {
                    if (!link.AtRest) link.RestPosition = position;
                    link.AtRest = true;
                }
                else if (!body || (position - link.RestPosition).sqrMagnitude >= Mathf.Pow(18 * LinkUnit, 2))
                    link.AtRest = false;
            }
        }

        internal static bool NodeLinksApply(GNPC npc) =>
            nodeLinkMap && npc && nodeLinkMap.npcActors.ContainsKey(npc);

        internal static bool NodeLinkAllows(GNPC npc, Vector3 from, Vector3 to, bool flying)
        {
            if (!NodeLinksApply(npc)) return true;
            var actor = nodeLinkMap.npcActors[npc];
            return nodeLinkMap.LinkSegmentAllowed(from, to, flying, actor.Entity.Kind, actor.Entity.Keys.Get("targetname"));
        }

        // ai_pathfinder.cpp:595-622. AllowUse is an exception to a closed link.
        internal bool LinkSegmentAllowed(Vector3 from, Vector3 to, bool flying, string kind, string name)
        {
            Vector3 delta = to - from;
            if (delta.sqrMagnitude < .000001f) return true;
            foreach (var link in nodeRestrictions)
            {
                if (link.Actor.Removed || !link.Actor.Object || !(flying ? link.Air : link.Ground)) continue;
                if (link.Radial)
                {
                    if (!link.AtRest || (from - link.RestPosition).sqrMagnitude < link.Radius * link.Radius) continue;
                    float t = Mathf.Clamp01(Vector3.Dot(link.RestPosition - from, delta) / delta.sqrMagnitude);
                    if ((from + delta * t - link.RestPosition).sqrMagnitude < link.Radius * link.Radius) return false;
                    continue;
                }
                if (link.Open) continue;
                bool matches = Match(link.Allowed, kind) || Match(link.Allowed, name);
                if (link.Allowed.Length != 0 && matches != link.Invert) continue;
                if (link.Actor.Entity.Kind == "info_node_link_controller")
                {
                    // controller mins/maxs are axis-aligned collision bounds.
                    var bounds = link.LocalBounds;
                    bounds.center += link.Actor.Object.transform.position;
                    if (!bounds.Contains(from) && bounds.IntersectRay(new Ray(from, delta), out float distance) &&
                        distance <= delta.magnitude) return false;
                }
                else if (CrossesLink(link, from, delta, flying)) return false;
            }
            return true;
        }

        // navmesh and generated air edges lack Source link ids. project a gate across the authored edge.
        private static bool CrossesLink(NodeRestriction link, Vector3 from, Vector3 delta, bool flying)
        {
            Vector3 axis = link.End - link.Start;
            if (!flying) axis.y = 0;
            if (axis.sqrMagnitude < .000001f) return false;
            axis.Normalize();
            float along = Vector3.Dot(delta, axis);
            if (Mathf.Abs(along) < .00001f) return false;
            var center = (link.Start + link.End) * .5f;
            float at = Vector3.Dot(center - from, axis) / along;
            if (at < 0 || at > 1) return false;
            var offset = from + delta * at - center;
            if (!flying && Mathf.Abs(offset.y) > 72 * LinkUnit) return false;
            if (!flying) offset.y = 0;
            return offset.sqrMagnitude <= Mathf.Pow(32 * LinkUnit, 2);
        }

        private static bool CheckGroundSegment(GNPC npc, Vector3 from, Vector3 to) =>
            NodeLinkAllows(npc, from, to, false);
    }
}
