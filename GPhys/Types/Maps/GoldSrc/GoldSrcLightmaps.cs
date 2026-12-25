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
using System.IO;
using System.Linq;
using UnityEngine;

namespace GPhys.Types.Maps.GoldSrc
{
    internal sealed class GoldSrcLightmaps
    {
        private const int PageSize = 1024;
        private const int TexelsPerSample = 16;
        private readonly List<Color32[]> pages = new();
        private readonly Dictionary<int, int> byteRanges = new();
        private readonly Dictionary<int, List<Patch>> byStyle = new();
        private readonly string[] patterns = new string[255];
        private readonly int[] levels = Enumerable.Repeat(12, 255).ToArray();
        private readonly HashSet<Patch> dirtyFaces = new();
        private readonly HashSet<int> dirtyPages = new();
        private Texture2D[] textures;
        private byte[] lighting, colourCurve;
        private int x, y, rowHeight;
        internal int Revision { get; private set; }

        private sealed class Patch
        {
            internal int Page, X, Y, Width, Height, Offset, Styles;
            internal uint Ids;
        }

        internal GoldSrcLightmaps(GoldSrcBsp bsp)
        {
            lighting = bsp.Lighting;
            colourCurve = bsp.Colours.Light;
            var offsets = bsp.Surfaces.Select(face => face.LightOffset)
                .Where(offset => offset >= 0 && offset < bsp.Lighting.Length)
                .Distinct().Append(bsp.Lighting.Length).OrderBy(offset => offset).ToArray();
            for (int i = 0; i + 1 < offsets.Length; i++)
                byteRanges.Add(offsets[i], offsets[i + 1] - offsets[i]);

            var defaults = new[]
            {
                "m", "mmnmmommommnonmmonqnmmo", "abcdefghijklmnopqrstuvwxyzyxwvutsrqponmlkjihgfedcba",
                "mmmmmaaaaammmmmaaaaaabcdefgabcdefg", "mamamamamama", "jklmnopqrstuvwxyzyxwvutsrqponmlkj",
                "nmonqnmomnmomomno", "mmmaaaabcdefgmmmmaaaammmaamm", "mmmaaammmaaammmabcdefaaaammmmabcdefmmmaaaa",
                "aaaaaaaazzzzzzzz", "mmamammmmammamamaaamammma", "abcdefghijklmnopqrrqponmlkjihgfedcba",
                "mmnnmmnnnmmnn"
            };
            for (int i = 1; i < defaults.Length; i++) SetPattern(i, defaults[i]);
            foreach (var entity in bsp.Entities)
                if (IsLight(entity) && entity.Get("targetname").Length > 0)
                    SetLight(entity, !entity.HasFlag(1));
        }

        internal static bool IsLight(MapEntity entity) =>
            (entity.ClassName is "light" or "light_spot" or "light_environment") && entity.Number("style") is >= 32f and < 255f;

        internal void SetLight(MapEntity light, bool enabled)
        {
            int style = (int)light.Number("style");
            string pattern = light.Get("pattern").ToLowerInvariant();
            SetPattern(style, enabled ? (pattern.Length > 0 && pattern.All(c => c is >= 'a' and <= 'z') ? pattern : "m") : "a");
        }

        private void SetPattern(int style, string pattern)
        {
            patterns[style] = pattern;
            SetLevel(style, pattern[0] - 'a');
        }

        private void SetLevel(int style, int level)
        {
            if (levels[style] == level) return;
            levels[style] = level;
            if (byStyle.TryGetValue(style, out var faces)) dirtyFaces.UnionWith(faces);
        }

        internal void Refresh(int frame)
        {
            foreach (var style in byStyle.Keys)
                if (patterns[style] is { Length: > 1 } pattern)
                    SetLevel(style, pattern[frame % pattern.Length] - 'a');
            if (dirtyFaces.Count == 0 || textures == null) return;
            foreach (var patch in dirtyFaces)
            {
                Write(patch);
                dirtyPages.Add(patch.Page);
            }
            foreach (int page in dirtyPages)
            {
                textures[page].SetPixelData(pages[page], 0);
                textures[page].Apply(false, false);
            }
            dirtyFaces.Clear();
            dirtyPages.Clear();
            Revision++;
        }

        internal readonly struct Region
        {
            internal readonly int Page;
            private readonly Vector2 offset;

            internal Region(int page, float x, float y) => (Page, offset) = (page, new Vector2(x, y));

            internal Vector2 GetUv(Vector2 texel) => (texel / TexelsPerSample + offset) / PageSize;
        }

        internal Region Add(GoldSrcBsp.GoldSrcSurface face)
        {
            if (face.Special || face.LightOffset < 0 || (face.Styles & 255) == 255) return new Region(-1, 0, 0);
            Vector2 min = face.UV[0], max = min;
            foreach (var uv in face.UV)
            {
                min = Vector2.Min(min, uv);
                max = Vector2.Max(max, uv);
            }

            int minS = Mathf.FloorToInt(min.x / TexelsPerSample);
            int minT = Mathf.FloorToInt(min.y / TexelsPerSample);
            int width = Mathf.CeilToInt(max.x / TexelsPerSample) - minS + 1;
            int height = Mathf.CeilToInt(max.y / TexelsPerSample) - minT + 1;
            if (width < 1 || width > PageSize - 2 || height < 1 || height > PageSize - 2)
                throw new InvalidDataException("BSP lightmap dimensions are outside the supported range.");

            int styles = 0;
            while (styles < 4 && ((face.Styles >> (styles * 8)) & 255) != 255) styles++;
            if (!byteRanges.TryGetValue(face.LightOffset, out int available))
                throw new InvalidDataException("BSP lightmap offset is outside the lighting lump.");
            int stride = width * height * 3;
            if (stride * styles > available)
                throw new InvalidDataException("BSP lightmap samples overlap the next baked face.");

            if (x + width + 2 > PageSize)
            {
                x = 0;
                y += rowHeight;
                rowHeight = 0;
            }
            if (pages.Count == 0 || y + height + 2 > PageSize)
            {
                pages.Add(new Color32[PageSize * PageSize]);
                x = y = rowHeight = 0;
            }

            var patch = new Patch
            {
                Page = pages.Count - 1, X = x, Y = y, Width = width, Height = height,
                Offset = face.LightOffset, Styles = styles, Ids = face.Styles
            };
            for (int i = 0; i < styles; i++)
            {
                int style = (int)((patch.Ids >> (i * 8)) & 255);
                if (style == 0) continue;
                if (!byStyle.TryGetValue(style, out var faces)) byStyle.Add(style, faces = new List<Patch>());
                faces.Add(patch);
            }
            Write(patch);

            var region = new Region(pages.Count - 1, x + 1.5f - minS, y + 1.5f - minT);
            x += width + 2;
            rowHeight = Math.Max(rowHeight, height + 2);
            return region;
        }

        private void Write(Patch patch)
        {
            var page = pages[patch.Page];
            int stride = patch.Width * patch.Height * 3;
            int max = colourCurve.Length - 1;
            for (int row = -1; row <= patch.Height; row++)
            for (int column = -1; column <= patch.Width; column++)
            {
                int sample = patch.Offset + 3 * (Mathf.Clamp(row, 0, patch.Height - 1) * patch.Width +
                    Mathf.Clamp(column, 0, patch.Width - 1));
                int r = 0, g = 0, b = 0;
                for (int i = 0; i < patch.Styles; i++, sample += stride)
                {
                    int weight = levels[(patch.Ids >> (i * 8)) & 255];
                    r += lighting[sample] * weight;
                    g += lighting[sample + 1] * weight;
                    b += lighting[sample + 2] * weight;
                }
                page[(patch.Y + row + 1) * PageSize + patch.X + column + 1] = new Color32(
                    colourCurve[Math.Min(max, r / 12)], colourCurve[Math.Min(max, g / 12)], colourCurve[Math.Min(max, b / 12)], 255);
            }
        }

        internal Texture2D[] Upload(Func<Texture2D, Texture2D> own)
        {
            textures = new Texture2D[pages.Count];
            var dynamicPages = byStyle.Values.SelectMany(faces => faces).Select(face => face.Page).ToHashSet();
            for (int i = 0; i < textures.Length; i++)
            {
                var texture = textures[i] = own(new Texture2D(PageSize, PageSize, TextureFormat.RGBA32, false)
                {
                    name = $"BSP lightmap {i}",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                });
                texture.SetPixelData(pages[i], 0);
                texture.Apply(false, !dynamicPages.Contains(i));
            }
            return textures;
        }

        internal Color Sample(int page, Vector2 uv)
        {
            var pixels = pages[page];
            float s = Mathf.Clamp(uv.x * PageSize - .5f, 0f, PageSize - 1f);
            float t = Mathf.Clamp(uv.y * PageSize - .5f, 0f, PageSize - 1f);
            int x = (int)s, y = (int)t;
            int xr = Mathf.Min(x + 1, PageSize - 1), yt = Mathf.Min(y + 1, PageSize - 1);
            return Color.Lerp(Color.Lerp(pixels[y * PageSize + x], pixels[y * PageSize + xr], s - x),
                Color.Lerp(pixels[yt * PageSize + x], pixels[yt * PageSize + xr], s - x), t - y);
        }
    }
}
