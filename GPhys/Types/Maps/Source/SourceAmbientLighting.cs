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
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceAmbientLighting : MonoBehaviour
    {
        private static readonly Vector3[] Directions = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up, Vector3.down };
        private static readonly int[] SHFirst = { Shader.PropertyToID("unity_SHAr"), Shader.PropertyToID("unity_SHAg"), Shader.PropertyToID("unity_SHAb") };
        private static readonly int[] SHSecond = { Shader.PropertyToID("unity_SHBr"), Shader.PropertyToID("unity_SHBg"), Shader.PropertyToID("unity_SHBb") };
        private static readonly int SHThird = Shader.PropertyToID("unity_SHC");
        private static readonly int AmbientCube = Shader.PropertyToID("_SourceAmbientCube");
        private static readonly int ProbeWeight = Shader.PropertyToID("_SourceProbeWeight");
        private static readonly int LightPositions = Shader.PropertyToID("_SourceModelLightPositions");
        private static readonly int LightColors = Shader.PropertyToID("_SourceModelLightColors");
        private static readonly int LightDirections = Shader.PropertyToID("_SourceModelLightDirections");
        private static readonly int LightFalloffs = Shader.PropertyToID("_SourceModelLightFalloffs");
        private static readonly float[] Nudges = { .24f, .6f, 1.2f };
        private const int ModelLights = 4;
        private const float Faint = .004f, BakedVertices = 2f;
        private const float CellSize = .5f;
        private readonly Dictionary<Renderer, Receiver> receivers = new();
        private readonly HashSet<Renderer> brushRenderers = new();
        private readonly List<Renderer> children = new(), expired = new();
        private readonly List<GameObject> roots = new();
        private MaterialPropertyBlock properties;
        private readonly Vector4[] cube = new Vector4[6];
        private readonly Vector4[] lightPositions = new Vector4[ModelLights], lightColors = new Vector4[ModelLights],
            lightDirections = new Vector4[ModelLights], lightFalloffs = new Vector4[ModelLights];
        private readonly (int Light, float Amount, float Score, Vector3 Toward)[] strongest = new (int, float, float, Vector3)[ModelLights];
        private Func<int, bool> styleOn;
        private Func<int> lightRevision;
        private int litRevision;
        private SourceBsp bsp;
        private Action<SourceAmbientLighting> trackPlayers;
        private bool refresh;
        private float nextRefresh, nextScan;

        private sealed class Receiver
        {
            internal readonly MaterialPropertyBlock Original = new();
            internal readonly LightProbeUsage Usage;
            internal readonly bool Fixed, Baked, Sky;
            internal readonly Vector3? Local;
            internal Vector3Int Cell;

            internal Receiver(Renderer renderer, bool fixedPosition, bool baked, bool sky, Vector3? local)
            {
                renderer.GetPropertyBlock(Original);
                Usage = renderer.lightProbeUsage;
                Fixed = fixedPosition;
                Baked = baked;
                Sky = sky;
                Local = local;
            }
        }

        internal void Initialize(SourceBsp map, Func<int, bool> styles, Func<int> revision)
        {
            bsp = map;
            styleOn = styles;
            lightRevision = revision;
            properties = new MaterialPropertyBlock();
        }
        internal void Activate(Action<SourceAmbientLighting> players)
        {
            trackPlayers = players;
            refresh = true;
        }

        internal void ExcludeBrush(Renderer renderer) => brushRenderers.Add(renderer);

        internal void Track(GameObject root)
        {
            if (!root) return;
            root.GetComponentsInChildren(false, children);
            foreach (var renderer in children)
                if (renderer is MeshRenderer or SkinnedMeshRenderer && renderer.enabled && !renderer.gameObject.isStatic &&
                    renderer.lightmapIndex is not (>= 0 and < 65534) && !brushRenderers.Contains(renderer))
                    Track(renderer, Position(renderer, null), measured: false);
        }

        internal void Track(Renderer renderer, Vector3 position, bool fixedPosition = false, bool baked = false, bool measured = true, bool sky = false)
        {
            if (receivers.ContainsKey(renderer)) return;
            var receiver = new Receiver(renderer, fixedPosition, baked, sky, measured ? renderer.transform.InverseTransformPoint(position) : null) { Cell = Vector3Int.FloorToInt(position / CellSize) };
            receivers.Add(renderer, receiver);
            Apply(renderer, position, baked, sky);
        }

        private void Update()
        {
            if (!refresh || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .2f;
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + .75f;
                gameObject.scene.GetRootGameObjects(roots);
                foreach (var root in roots) Track(root);
                trackPlayers?.Invoke(this);
            }
            // somebody found the light switch.
            bool switched = litRevision != lightRevision();
            litRevision = lightRevision();
            foreach (var (renderer, receiver) in receivers)
            {
                if (!renderer) { expired.Add(renderer); continue; }
                if (!switched && (receiver.Fixed || !renderer.isVisible)) continue;
                Vector3 position = Position(renderer, receiver.Local);
                var cell = Vector3Int.FloorToInt(position / CellSize);
                if (!switched && cell == receiver.Cell) continue;
                receiver.Cell = cell;
                Apply(renderer, position, receiver.Baked, receiver.Sky);
            }
            foreach (var renderer in expired) receivers.Remove(renderer);
            expired.Clear();
        }

        private static Vector3 Position(Renderer renderer, Vector3? local) =>
            local is { } point ? renderer.transform.TransformPoint(point) : renderer.probeAnchor ? renderer.probeAnchor.position : renderer.bounds.center;

        private void Apply(Renderer renderer, Vector3 position, bool baked, bool sky)
        {
            Span<Color> colors = stackalloc Color[6];
            position = Sample(position, colors);
            if (baked) colors.Clear();
            bool perPixel = renderer.sharedMaterial && renderer.sharedMaterial.HasProperty(ProbeWeight);
            AddLights(position, colors, perPixel, baked, sky);
            for (int i = 0; i < 6; i++)
                cube[i] = colors[i];
            renderer.GetPropertyBlock(properties);
            properties.SetVectorArray(AmbientCube, cube);
            properties.SetFloat(ProbeWeight, baked ? BakedVertices : 1);
            properties.SetVectorArray(LightPositions, lightPositions);
            properties.SetVectorArray(LightColors, lightColors);
            properties.SetVectorArray(LightDirections, lightDirections);
            properties.SetVectorArray(LightFalloffs, lightFalloffs);
            Vector4 squareDifference = Vector4.zero;
            for (int channel = 0; channel < 3; channel++)
            {
                FitCubeChannel(colors, channel, out var linear, out var quadratic, out float difference);
                properties.SetVector(SHFirst[channel], linear);
                properties.SetVector(SHSecond[channel], quadratic);
                squareDifference[channel] = difference;
            }
            properties.SetVector(SHThird, squareDifference);
            renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
            renderer.SetPropertyBlock(properties);
        }

        // things stuck halfway into a wall still get the light of the room they stick out into.
        private Vector3 Sample(Vector3 position, Span<Color> colors)
        {
            if (bsp.SampleAmbient(position, colors)) return position;
            foreach (float nudge in Nudges)
                foreach (var direction in Directions)
                    if (bsp.SampleAmbient(position + direction * nudge, colors)) return position + direction * nudge;
            colors.Clear();
            return position;
        }

        // the engine's lightcache. the four that matter most get done properly, the rest go in the cube with everything else.
        private void AddLights(Vector3 position, Span<Color> colors, bool perPixel, bool switchableOnly, bool sky)
        {
            Array.Clear(lightPositions, 0, ModelLights);
            Array.Clear(lightColors, 0, ModelLights);
            Array.Clear(lightDirections, 0, ModelLights);
            Array.Clear(lightFalloffs, 0, ModelLights);
            Vector3 point = SourceBsp.Direction(position) / SourceBsp.Units;
            var lights = bsp.WorldLights;
            int kept = 0;
            for (int i = 0; i < lights.Length; i++)
            {
                ref readonly var light = ref lights[i];
                if (light.Style == 0 ? switchableOnly : !styleOn(light.Style)) continue;
                float amount = light.Reach(point, out var toward);
                float score = amount * (light.Intensity.x * .299f + light.Intensity.y * .587f + light.Intensity.z * .114f);
                if (score < Faint || !bsp.LightReaches(point, light)) continue;
                var entry = (i, amount, score, toward);
                // the 3d sky is tiny and gets blown up later, so lamps in there can't be placed for real.
                if (!perPixel || sky && light.Kind != SourceBsp.LightKind.Sky) { AddToCube(entry, colors); continue; }
                int slot = kept;
                while (slot > 0 && strongest[slot - 1].Score < score) slot--;
                if (slot == ModelLights) { AddToCube(entry, colors); continue; }
                if (kept == ModelLights) AddToCube(strongest[ModelLights - 1], colors);
                else kept++;
                for (int j = kept - 1; j > slot; j--) strongest[j] = strongest[j - 1];
                strongest[slot] = entry;
            }
            for (int i = 0; i < kept; i++)
            {
                ref readonly var light = ref lights[strongest[i].Light];
                bool sun = light.Kind == SourceBsp.LightKind.Sky, point360 = light.Kind == SourceBsp.LightKind.Point;
                Vector3 at = sun ? SourceBsp.Direction(-light.Normal) : SourceBsp.World(light.Origin);
                lightPositions[i] = new Vector4(at.x, at.y, at.z, sun ? 0f : 1f);
                lightColors[i] = new Vector4(light.Intensity.x, light.Intensity.y, light.Intensity.z, Mathf.Max(light.Exponent, .0001f));
                Vector3 facing = SourceBsp.Direction(light.Normal);
                lightDirections[i] = new Vector4(facing.x, facing.y, facing.z, light.Outer);
                float scale = 1f / SourceBsp.Units;
                lightFalloffs[i] = sun ? new Vector4(1f, 0f, 0f, 0f) : new Vector4(light.Falloff.x, light.Falloff.y * scale,
                    light.Falloff.z * scale * scale, point360 ? 0f : 1f / Mathf.Max(.0001f, light.Inner - light.Outer));
            }
        }

        private void AddToCube((int Light, float Amount, float Score, Vector3 Toward) entry, Span<Color> colors)
        {
            Vector3 toward = SourceBsp.Direction(entry.Toward), strength = bsp.WorldLights[entry.Light].Intensity * entry.Amount;
            for (int side = 0; side < 6; side++)
            {
                float facing = Vector3.Dot(Directions[side], toward);
                if (facing > 0f) colors[side] += new Color(strength.x * facing, strength.y * facing, strength.z * facing, 0f);
            }
        }

        internal static void FitCubeChannel(ReadOnlySpan<Color> colors, int channel,
            out Vector4 linear, out Vector4 quadratic, out float difference)
        {
            float x = (colors[0][channel] + colors[1][channel]) * .5f;
            float y = (colors[4][channel] + colors[5][channel]) * .5f;
            float z = (colors[2][channel] + colors[3][channel]) * .5f;
            float xy = (x + y) * .5f;
            linear = new Vector4((colors[0][channel] - colors[1][channel]) * .5f,
                (colors[4][channel] - colors[5][channel]) * .5f, (colors[2][channel] - colors[3][channel]) * .5f, xy);
            quadratic = new Vector4(0f, 0f, z - xy, 0f);
            difference = (x - y) * .5f;
        }

        private void OnDisable()
        {
            foreach (var (renderer, receiver) in receivers)
                if (renderer)
                {
                    renderer.lightProbeUsage = receiver.Usage;
                    renderer.SetPropertyBlock(receiver.Original);
                }
            receivers.Clear();
        }
    }
}
