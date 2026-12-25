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
using UnityEngine;

namespace GPhys.Types
{
    // hl2's crosshair and gmod's toolgun help, for people with a screen. HudWeaponSelection says when.
    internal static class DesktopHud
    {
        // the crosshairs are baked this much bigger than hl2 draws them.
        internal const float Oversize = 4f;
        private const int CrosshairSize = 24, CrosshairMiddle = 11;
        internal static readonly Color Normal = new Color32(255, 208, 64, 255);

        private static readonly Font[] fonts = new Font[3];
        private static readonly int[] sizes = new int[3];
        // name, what it's set to, help. gmod's name is 80 tall, which is a lot.
        private static readonly int[] Tall = { 44, 26, 19 };

        internal static void Paint(int width, int height, string crosshair, QuickInfo quick, string tool, string status, string help)
        {
            if (crosshair == null && tool == null || !WeaponSelectPack.Icon("white", out _)) return;
            float scale = height / 1080f;
            if (tool != null)
                for (int i = 0; i < fonts.Length; i++)
                {
                    int size = Mathf.Max(8, Mathf.RoundToInt(Tall[i] * scale));
                    if (!fonts[i] || sizes[i] != size) WeaponSelection.Remake(ref fonts[i], sizes[i] = size);
                    fonts[i].RequestCharactersInTexture(i == 0 ? tool : i == 1 ? status ?? "" : help ?? "", size, FontStyle.Bold);
                }

            bool srgb = GL.sRGBWrite;
            GL.sRGBWrite = false;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, width, height, 0f);
            try
            {
                if (crosshair != null)
                {
                    // whole pixels only. hl2 never scales these, but it never met a 4k screen either.
                    int size = Mathf.Max(1, Mathf.RoundToInt(scale));
                    WeaponSelection.Begin(WeaponSelection.IconMaterial);
                    quick?.Paint(width / 2, height / 2, size);
                    Crosshair(crosshair, width / 2, height / 2, size);
                    GL.End();
                }
                if (tool != null) Help(50f * scale, 40f * scale, scale, tool, status, help);
            }
            finally
            {
                GL.PopMatrix();
                GL.sRGBWrite = srgb;
            }
        }

        private static void Crosshair(string name, int x, int y, int scale)
        {
            var at = new Rect(x - CrosshairMiddle * scale, y - CrosshairMiddle * scale, CrosshairSize * scale, CrosshairSize * scale);
            // a dark edge so it doesn't vanish on snow.
            var edge = new Color(0f, 0f, 0f, .2f);
            for (int side = 0; side < 4; side++)
                WeaponSelection.Icon(name, new Rect(at.x + (side < 2 ? side * 2 - 1 : 0), at.y + (side < 2 ? 0 : side * 2 - 5), at.width, at.height), edge);
            WeaponSelection.Icon(name, at, Normal);
        }

        private static void Help(float x, float y, float scale, string tool, string status, string help)
        {
            y = Line(0, tool, x, y, scale);
            if (!string.IsNullOrEmpty(status)) y = Line(1, status, x, y, scale);
            y += 6f * scale;
            foreach (string s in (help ?? "").Split('\n')) y = Line(2, s, x, y, scale);
        }

        private static float Line(int font, string s, float x, float y, float scale)
        {
            float shadow = Mathf.Max(1f, (font == 0 ? 2f : 1f) * scale);
            WeaponSelection.Begin(fonts[font].material);
            WeaponSelection.DrawText(fonts[font], sizes[font], s, x + shadow, y + shadow, new Color(0f, 0f, 0f, .8f));
            WeaponSelection.DrawText(fonts[font], sizes[font], s, x, y, new Color(.94f, .94f, .94f, 1f));
            GL.End();
            return y + sizes[font] * 1.25f;
        }
    }
}
