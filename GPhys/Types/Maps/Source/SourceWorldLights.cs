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
    internal sealed partial class SourceBsp
    {
        internal enum LightKind { Surface, Point, Spot, Sky, Quake, SkyAmbient }

        // dworldlight_t. these are the lamps and the sun, models get them one by one because the ambient cubes leave them out.
        internal readonly struct WorldLight
        {
            internal readonly Vector3 Origin, Intensity, Normal, Falloff;
            internal readonly LightKind Kind;
            internal readonly int Style;
            internal readonly float Inner, Outer, Exponent, Radius;

            internal WorldLight(byte[] data, int at)
            {
                Origin = Read(data, at);
                Intensity = Read(data, at + 12);
                Normal = Read(data, at + 24);
                Kind = (LightKind)BitConverter.ToInt32(data, at + 40);
                Style = BitConverter.ToInt32(data, at + 44);
                Inner = BitConverter.ToSingle(data, at + 48);
                Outer = BitConverter.ToSingle(data, at + 52);
                Exponent = BitConverter.ToSingle(data, at + 56);
                Radius = BitConverter.ToSingle(data, at + 60);
                Falloff = Read(data, at + 64);
                if (Kind == LightKind.Surface)
                {
                    Inner = 1f;
                    Outer = 0f;
                    Exponent = 1f;
                    Falloff = Vector3.forward;
                }
                else if (Kind is LightKind.Point or LightKind.Spot && Falloff == Vector3.zero) Falloff = Vector3.right;
            }

            private static Vector3 Read(byte[] data, int at) => new(BitConverter.ToSingle(data, at),
                BitConverter.ToSingle(data, at + 4), BitConverter.ToSingle(data, at + 8));

            // how much of it reaches here if nothing is in the way. toward points at the light.
            internal float Reach(Vector3 point, out Vector3 toward)
            {
                if (Kind == LightKind.Sky)
                {
                    toward = -Normal;
                    return 1f;
                }
                toward = Origin - point;
                float distance = toward.magnitude;
                if (Kind is LightKind.SkyAmbient or LightKind.Quake || distance < .01f || Radius > 0f && distance > Radius) return 0f;
                toward /= distance;
                float amount = 1f / Mathf.Max(.0001f, Falloff.x + Falloff.y * distance + Falloff.z * distance * distance);
                if (Kind == LightKind.Point) return amount;
                float cone = Mathf.Clamp01((-Vector3.Dot(toward, Normal) - Outer) / Mathf.Max(.0001f, Inner - Outer));
                return cone <= 0f ? 0f : amount * (Exponent is 0f or 1f ? cone : Mathf.Pow(cone, Exponent));
            }
        }

        private const int WorldLightSize = 88, InAmbientCube = 1, SkySurface = 2 | 4;
        internal WorldLight[] WorldLights { get; private set; } = Array.Empty<WorldLight>();

        private void ReadWorldLights(byte[] data)
        {
            if (data.Length == 0 || data.Length % WorldLightSize != 0) return;
            var found = new List<WorldLight>();
            for (int at = 0; at < data.Length; at += WorldLightSize)
            {
                if ((BitConverter.ToInt32(data, at + 76) & InAmbientCube) != 0) continue;
                var light = new WorldLight(data, at);
                if (light.Kind is LightKind.Surface or LightKind.Point or LightKind.Spot or LightKind.Sky &&
                    light.Intensity.sqrMagnitude > 0f) found.Add(light);
            }
            WorldLights = found.ToArray();
        }

        // hammer units in, only the world blocks it. the engine does its light traces the same way.
        internal bool LightReaches(Vector3 point, in WorldLight light)
        {
            if (light.Kind != LightKind.Sky)
            {
                // surface lights live on a wall, so stop just short of it.
                Vector3 end = light.Kind == LightKind.Surface ? light.Origin + light.Normal : light.Origin;
                return Trace(Models[0].HeadNode, point, end, 0, out _, out _);
            }
            if (Trace(Models[0].HeadNode, point, point - light.Normal * 60000f, 0, out var hit, out int leaf)) return true;
            return HitSky(leaf, hit, -light.Normal);
        }

        private bool Trace(int index, Vector3 from, Vector3 to, int depth, out Vector3 hit, out int solid)
        {
            hit = from;
            solid = -1;
            for (; index >= 0; depth++)
            {
                if (depth > 512) return true;
                var node = Index(nodes, index);
                var plane = Index(Planes, node.Plane);
                float a = Vector3.Dot(plane.Normal, from) - plane.Distance, b = Vector3.Dot(plane.Normal, to) - plane.Distance;
                if (a >= 0f && b >= 0f) { index = node.Front; continue; }
                if (a < 0f && b < 0f) { index = node.Back; continue; }
                Vector3 middle = Vector3.LerpUnclamped(from, to, a / (a - b));
                if (!Trace(a >= 0f ? node.Front : node.Back, from, middle, depth + 1, out hit, out solid)) return false;
                index = a >= 0f ? node.Back : node.Front;
                hit = from = middle;
            }
            if ((Index(leaves, ~index).Contents & 1) == 0) return true;
            solid = ~index;
            return false;
        }

        private bool HitSky(int leaf, Vector3 hit, Vector3 direction)
        {
            if (leaf < 0) return false;
            var room = leaves[leaf];
            Vector3 inside = hit + direction * .25f;
            for (int i = 0; i < room.BrushCount; i++)
            {
                var brush = Index(Brushes, Index(leafBrushes, room.FirstBrush + i));
                float nearest = float.NegativeInfinity;
                int surface = -1;
                for (int s = 0; s < brush.SideCount && nearest <= .1f; s++)
                {
                    var side = Index(BrushSides, brush.FirstSide + s);
                    var plane = Index(Planes, side.Item1);
                    float distance = Vector3.Dot(plane.Normal, inside) - plane.Distance;
                    if (distance <= nearest) continue;
                    nearest = distance;
                    surface = side.Item2;
                }
                if (nearest <= .1f && surface >= 0) return (Index(Surfaces, surface).Flags & SkySurface) != 0;
            }
            return false;
        }
    }
}
