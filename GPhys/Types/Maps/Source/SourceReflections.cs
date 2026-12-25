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
using UnityEngine.Rendering;

namespace GPhys.Types.Maps.Source
{
    // the map's own cubemaps, but for everything that isn't the map. without these a shiny gun in a dark hallway reflects gorilla tag's sky.
    internal static class SourceReflections
    {
        private const float SmallestReach = 2f, LargestReach = 14f, Blend = 1f, WholeMap = 4000f;

        internal static int Build(SourceBsp bsp, SourceGeometry geometry)
        {
            var content = geometry.VisualContent;
            var sites = new List<(Vector3 At, string Path)>();
            foreach (var sample in bsp.Cubemaps)
            {
                string path = content.SelectCubemap(null, new[] { sample }, sample, bsp.HasHdrLighting);
                if (path != null) sites.Add((SourceBsp.World(sample), path));
            }
            string fallback = content.SelectCubemap(null, System.Array.Empty<Vector3Int>(), Vector3.zero, bsp.HasHdrLighting) ??
                (sites.Count != 0 ? sites[0].Path : null);
            if (fallback == null) return 0;

            var root = new GameObject("Source reflections").transform;
            root.SetParent(geometry.Root.transform, false);
            int built = 0;
            if (Add(root, content.ReflectionCube(fallback), Vector3.zero, WholeMap, 0)) built++;
            for (int i = 0; i < sites.Count; i++)
            {
                float nearest = LargestReach;
                for (int j = 0; j < sites.Count; j++)
                    if (j != i) nearest = Mathf.Min(nearest, Vector3.Distance(sites[i].At, sites[j].At));
                if (Add(root, content.ReflectionCube(sites[i].Path), sites[i].At, Mathf.Max(nearest, SmallestReach), 1)) built++;
            }
            return built;
        }

        private static bool Add(Transform root, Cubemap cube, Vector3 at, float reach, int importance)
        {
            if (!cube) return false;
            var obj = new GameObject(cube.name);
            obj.transform.SetParent(root, false);
            obj.transform.localPosition = at;
            var probe = obj.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = cube;
            probe.size = Vector3.one * (reach * 2f);
            probe.blendDistance = Blend;
            probe.importance = importance;
            return true;
        }
    }
}
