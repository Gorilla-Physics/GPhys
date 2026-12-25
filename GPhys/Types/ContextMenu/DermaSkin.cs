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
using System.IO.Compression;
using System.Text;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GPhys.Types
{
    internal static class DermaSkin
    {
        internal const string ResourceName = "GPhys.ContextMenu";

        private static readonly Dictionary<string, (Rect px, int border)> tiles = new();
        private static Texture2D atlas;
        private static Material material;
        private static bool tried;

        // SKIN.Colours.Button, picked off the bottom of the skin texture.
        internal static readonly Color32 Normal = new(82, 82, 82, 255), Hover = new(46, 114, 178, 255), Disabled = new(82, 82, 82, 179);

        internal static float Scale { get; private set; } = 1f;
        internal static Font Font => font;
        private static Font font;
        private static int fontSize;
        // tahoma. gmod asks for 13 pixels of line, unity wants the em.
        private const float LineHeight = 13f, CellHeight = 1.207f;

        internal static bool Ready
        {
            get
            {
                Load();
                return atlas;
            }
        }

        internal static bool Has(string name) => Ready && name != null && tiles.ContainsKey(name);

        private static void Load()
        {
            if (tried) return;
            tried = true;
            try
            {
                using var packed = typeof(DermaSkin).Assembly.GetManifestResourceStream(ResourceName);
                if (packed == null) throw new InvalidDataException("the context menu's skin isn't in the dll");
                Read(packed);
            }
            catch (Exception e) { Log.Exception(e); }
        }

        internal static void Read(Stream packed)
        {
            tried = true;
            using var gzip = new GZipStream(packed, CompressionMode.Decompress);
            using var r = new BinaryReader(gzip);
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "GCM1") throw new InvalidDataException("that's not a context menu pack");
            // linear so nobody converts it, same as the weapon menu.
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { name = "DermaSkin", hideFlags = HideFlags.HideAndDontSave };
            if (!image.LoadImage(r.ReadBytes(r.ReadInt32()))) throw new InvalidDataException("the skin texture is broken");
            image.wrapMode = TextureWrapMode.Clamp;
            image.filterMode = FilterMode.Bilinear;
            for (int n = r.ReadInt32(); n > 0; n--)
            {
                string name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
                tiles[name] = (new Rect(r.ReadInt16(), r.ReadInt16(), r.ReadInt16(), r.ReadInt16()), r.ReadInt16());
            }
            atlas = image;
        }

        // gmod never scales its menus, but gmod never met a 4k monitor either.
        internal static void Setup(int height)
        {
            Scale = Mathf.Max(1f, height / 1080f);
            int size = Mathf.Max(8, Mathf.RoundToInt(LineHeight * Scale / CellHeight));
            if (font && size == fontSize) return;
            if (font) Object.Destroy(font);
            fontSize = size;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Tahoma", "Verdana", "Arial" }, size);
            font.hideFlags = HideFlags.HideAndDontSave;
        }

        internal static float Px(float units) => Mathf.Round(units * Scale);

        // everything has to be asked for before any of it is drawn, the font texture can get shuffled.
        internal static void Request(string s)
        {
            if (!string.IsNullOrEmpty(s)) font.RequestCharactersInTexture(s, fontSize, FontStyle.Normal);
        }

        internal static float Width(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            Request(s);
            float wide = 0f;
            foreach (char c in s) if (font.GetCharacterInfo(c, out var g, fontSize, FontStyle.Normal)) wide += g.advance;
            return wide;
        }

        internal static void BeginTiles()
        {
            if (!material) material = new Material(Shader.Find("Sprites/Default")) { mainTexture = atlas, hideFlags = HideFlags.HideAndDontSave };
            WeaponSelection.Begin(material);
        }

        internal static void BeginText() => WeaponSelection.Begin(font.material);

        internal static void Tile(string name, Rect at, Color color)
        {
            if (!tiles.TryGetValue(name, out var tile)) return;
            var (px, border) = tile;
            if (border == 0)
            {
                Quad(at, px, color);
                return;
            }
            // GWEN.CreateTextureBorder: the corners keep their size, the rest stretches.
            float edge = Mathf.Min(border * Scale, Mathf.Min(at.width, at.height) / 2f), cut = edge / Scale;
            Span<float> x = stackalloc float[] { at.xMin, at.xMin + edge, at.xMax - edge, at.xMax }, y = stackalloc float[] { at.yMin, at.yMin + edge, at.yMax - edge, at.yMax };
            Span<float> u = stackalloc float[] { px.xMin, px.xMin + cut, px.xMax - cut, px.xMax }, v = stackalloc float[] { px.yMin, px.yMin + cut, px.yMax - cut, px.yMax };
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    Quad(Rect.MinMaxRect(x[i], y[j], x[i + 1], y[j + 1]), Rect.MinMaxRect(u[i], v[j], u[i + 1], v[j + 1]), color);
        }

        internal static void Fill(Rect at, Color color) => Quad(at, new Rect(tiles["white"].px.center, Vector2.zero), color);

        internal static void Text(string s, float x, float middle, Color color) =>
            WeaponSelection.DrawText(font, fontSize, s, Mathf.Round(x), Mathf.Round(middle - fontSize * CellHeight / 2f), color, FontStyle.Normal);

        private static void Quad(Rect at, Rect px, Color color) => WeaponSelection.Quad(atlas, at, px, color);
    }
}
