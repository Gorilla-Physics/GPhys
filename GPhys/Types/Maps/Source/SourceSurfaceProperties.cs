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
using System.Text;
using GPhys.Types.Maps.GoldSrc;

namespace GPhys.Types.Maps.Source
{
    internal sealed class SourceSurfaceProperties
    {
        private readonly Dictionary<string, MapEntity> surfaces = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, (string Surface, float Mass)> models = new(StringComparer.OrdinalIgnoreCase);

        internal SourceSurfaceProperties(SourceContent content)
        {
            var manifest = content.Read("scripts/surfaceproperties_manifest.txt");
            if (manifest != null)
            {
                var files = MapKeyValues.Tokenize(Encoding.UTF8.GetString(manifest));
                for (int i = 0; i + 1 < files.Count; i++)
                    if (files[i].Equals("file", StringComparison.OrdinalIgnoreCase)) Load(content.Read(files[++i]));
            }
            if (surfaces.Count == 0) Load(content.Read("scripts/surfaceproperties.txt"));
        }

        private void Load(byte[] data)
        {
            if (data == null) return;
            var tokens = MapKeyValues.Tokenize(Encoding.UTF8.GetString(data).TrimStart('\uFEFF'));
            for (int i = 0; i + 1 < tokens.Count; i++)
            {
                string name = tokens[i];
                if (tokens[i + 1] != "{") continue;
                var values = new MapEntity();
                i += 2;
                while (i + 1 < tokens.Count && tokens[i] != "}")
                {
                    values[tokens[i]] = tokens[i + 1];
                    i += 2;
                }
                surfaces[name] = values;
            }
        }

        internal float Density(string name, float fallback)
        {
            for (int i = 0; i < 32 && !string.IsNullOrEmpty(name) && surfaces.TryGetValue(name, out var values); i++)
            {
                float value = values.Number("density");
                if (value > 0 && float.IsFinite(value)) return value;
                name = values.Get("base");
            }
            return fallback;
        }

        // CHAR_TEX_METAL or CHAR_TEX_GRATE
        internal bool IsMetal(string name)
        {
            for (int i = 0; i < 32 && !string.IsNullOrEmpty(name) && surfaces.TryGetValue(name, out var values); i++)
            {
                string material = values.Get("gamematerial");
                if (!string.IsNullOrEmpty(material)) return material is "M" or "m" or "G" or "g";
                name = values.Get("base");
            }
            return false;
        }

        // also hands back which bone every solid belongs to.
        internal Dictionary<int, string> ReadSolids(string model, byte[] data, int offset)
        {
            var bones = new Dictionary<int, string>();
            if (offset >= data.Length) return bones;
            var tokens = MapKeyValues.Tokenize(Encoding.UTF8.GetString(data, offset, data.Length - offset));
            float mass = 0;
            string surface = "";
            for (int i = 0; i + 1 < tokens.Count; i++)
            {
                if (!tokens[i].Equals("solid", StringComparison.OrdinalIgnoreCase) || tokens[i + 1] != "{") continue;
                var solid = new MapEntity();
                i += 2;
                while (i + 1 < tokens.Count && tokens[i] != "}")
                {
                    solid[tokens[i]] = tokens[i + 1];
                    i += 2;
                }
                if (surface.Length == 0) surface = solid.Get("surfaceprop");
                mass += solid.Number("mass");
                bones[(int)solid.Number("index", bones.Count)] = solid.Get("name");
            }
            models[model] = (surface, mass);
            return bones;
        }

        internal (string Surface, float Mass) Model(string path) =>
            models.TryGetValue(SourceContent.Normalize(path), out var solid) ? solid : ("", 0f);
    }
}
