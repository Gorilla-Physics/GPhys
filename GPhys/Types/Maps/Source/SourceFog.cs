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

using System.Globalization;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceFog
    {
        private readonly SourceBsp.Entity controller;
        private bool enabled, blend, radial;
        private float start, end, density;
        private Color primary, secondary;
        private Vector3 direction;

        internal SourceFog(SourceBsp.Entity[] entities)
        {
            var controllers = entities.Where(entity => entity.Kind == "env_fog_controller");
            controller = controllers.FirstOrDefault(entity => entity.Keys.HasFlag(1)) ?? controllers.FirstOrDefault();
            if (controller == null) return;
            var keys = controller.Keys;
            enabled = keys.Number("fogenable") != 0;
            blend = keys.Number("fogblend") != 0;
            radial = keys.Number("fogradial") != 0;
            start = keys.Number("fogstart") * SourceBsp.Units;
            end = keys.Number("fogend", 2000) * SourceBsp.Units;
            density = Mathf.Clamp01(keys.Number("fogmaxdensity", 1));
            primary = ReadColor(keys.Get("fogcolor"), Color.black);
            secondary = ReadColor(keys.Get("fogcolor2"), primary);
            if (keys.TryGetVector("fogdir", out var dir)) direction = SourceBsp.Direction(dir).normalized;
            if (keys.Number("use_angles") != 0 && keys.TryGetVector("angles", out var angles))
                direction = SourcePropModels.Rotation(angles) * Vector3.right;
        }

        internal void Configure(Material material)
        {
            material.SetVector("_SourceFog", new Vector4(start, Mathf.Max(start + .001f, end), enabled ? density : 0, blend ? 1 : 0));
            material.SetVector("_FogPrimary", (Vector4)primary.linear);
            material.SetVector("_FogSecondary", (Vector4)secondary.linear);
            material.SetVector("_FogDirection", new Vector4(direction.x, direction.y, direction.z, radial ? 1 : 0));
        }

        internal bool Input(SourceBsp.Entity entity, string input, string parameter)
        {
            if (entity != controller) return false;
            float.TryParse(parameter, NumberStyles.Float, CultureInfo.InvariantCulture, out float number);
            if (!float.IsFinite(number)) return false;
            switch (input)
            {
                case "turnon": enabled = true; break;
                case "turnoff": enabled = false; break;
                case "setstartdist": start = number * SourceBsp.Units; break;
                case "setenddist": end = number * SourceBsp.Units; break;
                case "setmaxdensity": density = Mathf.Clamp01(number); break;
                case "setcolor": primary = ReadColor(parameter, primary); break;
                case "setcolorsecondary": secondary = ReadColor(parameter, secondary); break;
                case "setangles":
                    if (SourceContent.TryVector(parameter, out var angles)) direction = SourcePropModels.Rotation(angles) * Vector3.right;
                    break;
                default: return false;
            }
            return true;
        }

        private static Color ReadColor(string text, Color fallback) => SourceContent.TryVector(text, out var color)
            ? new Color(Mathf.Clamp01(color.x / 255f), Mathf.Clamp01(color.y / 255f), Mathf.Clamp01(color.z / 255f)) : fallback;
    }
}
