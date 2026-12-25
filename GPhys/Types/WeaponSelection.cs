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

namespace GPhys.Types
{
    // hud_weaponselection.cpp, the parts that don't need a game. hud_fastswitch 0 and 1; 2 and 3 are the xbox ones.
    // sizes are from scripts/hudlayout.res, in 640x480 units.
    internal sealed class WeaponSelection
    {
        internal sealed class Weapon
        {
            internal int slot, position;
            internal string text, icon;
            // lua weapons draw a picture instead of a letter from the weapon font.
            internal bool scripted;
            internal int holdable;
        }

        internal const int MAX_WEAPON_SLOTS = 6;
        private const float SELECTION_TIMEOUT_THRESHOLD = .5f, SELECTION_FADEOUT_TIME = .75f;
        private const float YPos = 16f, SmallBoxSize = 32f, LargeBoxWide = 112f, LargeBoxTall = 84f, BoxGap = 8f, SelectionNumberPos = 4f, TextYPos = 64f;
        private const int Corner = 8;
        private static readonly Color Fg = new Color32(255, 220, 0, 100), BrightFg = new Color32(255, 220, 0, 255), Bg = new Color32(0, 0, 0, 80);

        internal readonly List<Weapon> weapons = new();
        internal Weapon Selected { get; private set; }
        internal bool IsInSelectionMode { get; private set; }

        private float selectionTime;
        private bool fadingOut;
        // Alpha, SelectionAlpha and the text, as hudanimations.txt would have left them.
        private float alpha, selectionAlpha, fgAlpha, textAlpha;
        private float fromAlpha, fromSelection, fromFg, fromText, animStart;

        internal void Think(float now)
        {
            if (!IsInSelectionMode) return;
            if (now - selectionTime > SELECTION_TIMEOUT_THRESHOLD)
            {
                if (!fadingOut)
                {
                    StartAnimation(now);
                    fadingOut = true;
                }
                else if (now - selectionTime > SELECTION_TIMEOUT_THRESHOLD + SELECTION_FADEOUT_TIME) HideSelection();
            }
            else if (fadingOut)
            {
                StartAnimation(now);
                fadingOut = false;
            }

            // FadeOutWeaponSelectionMenu waits half a second and takes one, so it always gets cut short. hl2 does too.
            float t = fadingOut ? Mathf.Clamp01(now - animStart - .5f) : Mathf.Clamp01((now - animStart) / .1f);
            alpha = Mathf.Lerp(fromAlpha, fadingOut ? 0f : 128f, t);
            selectionAlpha = Mathf.Lerp(fromSelection, fadingOut ? 0f : 255f, t);
            fgAlpha = Mathf.Lerp(fromFg, fadingOut ? 0f : 1f, t);
            textAlpha = Mathf.Lerp(fromText, fadingOut ? 0f : 1f, t);
        }

        private void StartAnimation(float now)
        {
            animStart = now;
            (fromAlpha, fromSelection, fromFg, fromText) = (alpha, selectionAlpha, fgAlpha, textAlpha);
        }

        private void OpenSelection(float now)
        {
            IsInSelectionMode = true;
            fadingOut = false;
            alpha = selectionAlpha = fgAlpha = textAlpha = 0f;
            StartAnimation(now);
        }

        internal void HideSelection()
        {
            IsInSelectionMode = false;
            fadingOut = false;
            Selected = null;
        }

        // the number keys. true if it opened or moved.
        internal bool SelectWeaponSlot(int slot, float now)
        {
            selectionTime = now;
            int slotPos = IsInSelectionMode && Selected != null && Selected.slot == slot ? Selected.position + 1 : 0;
            var weapon = GetNextActivePos(slot, slotPos) ?? GetNextActivePos(slot, 0);
            if (weapon == null) return false;
            if (!IsInSelectionMode) OpenSelection(now);
            Selected = weapon;
            return true;
        }

        // the wheel.
        internal bool Cycle(bool next, Weapon active, float now)
        {
            selectionTime = now;
            var from = IsInSelectionMode ? Selected : active;
            var weapon = (from == null ? null : FindWeapon(next, from.slot, from.position)) ??
                (next ? FindWeapon(true, -1, -1) : FindWeapon(false, MAX_WEAPON_SLOTS, int.MaxValue));
            if (weapon == null) return false;
            if (!IsInSelectionMode) OpenSelection(now);
            Selected = weapon;
            return true;
        }

        // hud_fastswitch 1. null if there's nothing else in there.
        internal Weapon FastWeaponSwitch(int slot, Weapon active)
        {
            int position = active != null && active.slot == slot ? active.position : -1;
            var weapon = FindWeapon(true, slot, position);
            if (weapon == null || weapon.slot != slot) weapon = FindWeapon(true, slot, -1);
            return weapon != null && weapon.slot == slot ? weapon : null;
        }

        private Weapon GetNextActivePos(int slot, int slotPos)
        {
            Weapon best = null;
            foreach (var w in weapons)
                if (w.slot == slot && w.position >= slotPos && (best == null || w.position < best.position)) best = w;
            return best;
        }

        private Weapon FindWeapon(bool next, int slot, int position)
        {
            Weapon best = null;
            foreach (var w in weapons)
            {
                if (next ? !After(w, slot, position) : w.slot > slot || w.slot == slot && w.position >= position) continue;
                if (best == null || After(best, w.slot, w.position) == next) best = w;
            }
            return best;
        }

        private static bool After(Weapon w, int slot, int position) => w.slot > slot || w.slot == slot && w.position > position;

        private static Material material;
        private Font numberFont, textFont;
        private int numberSize, textSize;
        private float scale;

        internal void Paint(int width, int height, float now)
        {
            if (!IsInSelectionMode || Selected == null || !WeaponSelectPack.Icon("white", out _)) return;
            Fonts(height);

            // the whole hud is mixed in gamma space, like the monitors it was drawn for.
            bool srgb = GL.sRGBWrite;
            GL.sRGBWrite = false;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, width, height, 0f);
            try { PaintBuckets(width, now); }
            finally
            {
                GL.PopMatrix();
                GL.sRGBWrite = srgb;
            }
        }

        internal static Material IconMaterial => material ? material :
            material = new Material(Shader.Find("Sprites/Default")) { mainTexture = WeaponSelectPack.Atlas, hideFlags = HideFlags.HideAndDontSave };

        private int Scaled(float units) => (int)(units * scale);

        private void PaintBuckets(int width, float now)
        {
            int small = Scaled(SmallBoxSize), wide = Scaled(LargeBoxWide), tall = Scaled(LargeBoxTall), gap = Scaled(BoxGap);
            int left = (width - (MAX_WEAPON_SLOTS - 1) * (small + gap) - wide) / 2, top = Scaled(YPos);

            Begin(IconMaterial);
            int x = left;
            for (int i = 0; i < MAX_WEAPON_SLOTS; i++)
            {
                bool open = i == Selected.slot;
                if (!open) DrawBox(x, top, small, small, alpha);
                else
                    foreach (var w in weapons)
                        if (w.slot == i) DrawLargeWeaponBox(w, x, top + w.position * (tall + gap), wide, tall, now);
                x += (open ? wide : small) + gap;
            }
            GL.End();

            Begin(numberFont.material);
            x = left;
            int inset = Scaled(SelectionNumberPos);
            for (int i = 0; i < MAX_WEAPON_SLOTS; i++)
            {
                bool open = i == Selected.slot;
                var first = GetNextActivePos(i, 0);
                float bright = !open ? alpha : BoxAlpha(first == Selected);
                if (first != null) DrawText(numberFont, numberSize, (i + 1).ToString(), x + inset, top + inset, Fade(BrightFg, bright / 255f));
                x += (open ? wide : small) + gap;
            }
            GL.End();

            if (string.IsNullOrEmpty(Selected.text)) return;
            Begin(textFont.material);
            x = left + Selected.slot * (small + gap);
            float y = top + Selected.position * (tall + gap) + Scaled(TextYPos), line = textSize * CellHeight * 1.1f;
            // hl2 only ever moves down once, so nobody gets a third line.
            foreach (string s in Selected.text.Split('\n'))
            {
                DrawText(textFont, textSize, s, x + (int)((wide - Width(s)) / 2f), y, Fade(BrightFg, textAlpha));
                y += line;
            }
            GL.End();
        }

        private float BoxAlpha(bool selected) => selected ? selectionAlpha : selectionAlpha * (alpha / 255f);

        private void DrawLargeWeaponBox(Weapon w, int x, int y, int wide, int tall, float now)
        {
            bool selected = w == Selected;
            float a = BoxAlpha(selected);
            DrawBox(x, y, wide, tall, a);
            if (w.icon == null) return;
            if (w.scripted)
            {
                // SWEP:DrawWeaponSelection. yes, it bounces.
                float fsin = Mathf.Sin(now * 10f) * 5f;
                float w2 = wide - 20;
                Icon(w.icon, new Rect(x + 10 + fsin, y + 10 - fsin, w2 - fsin * 2f, w2 / 2f + fsin), new Color(1f, 1f, 1f, a / 255f));
                return;
            }
            Color col = Fg;
            col.a = selected ? a / 255f : col.a * fgAlpha * (a / 255f);
            if (selected) Glyph(w.icon + "_s", x, y, wide, tall, col);
            Glyph(w.icon, x, y, wide, tall, col);
        }

        private void Glyph(string name, int x, int y, int wide, int tall, Color col)
        {
            if (!WeaponSelectPack.Icon(name, out var px)) return;
            float k = scale / WeaponSelectPack.Scale, w = px.width * k, h = px.height * k;
            Icon(name, new Rect(Mathf.Round(x + (wide - w) / 2f), Mathf.Round(y + (tall - h) / 2f), w, h), col);
        }

        // Panel::DrawBox
        private static void DrawBox(int x, int y, int wide, int tall, float normalizedAlpha)
        {
            Color col = Fade(Bg, normalizedAlpha / 255f);
            WeaponSelectPack.Icon("white", out var px);
            var middle = new Rect(px.center, Vector2.zero);
            Quad(new Rect(x + Corner, y, wide - 2 * Corner, Corner), middle, col);
            Quad(new Rect(x, y + Corner, wide, tall - 2 * Corner), middle, col);
            Quad(new Rect(x + Corner, y + tall - Corner, wide - 2 * Corner, Corner), middle, col);
            Icon("corner1", new Rect(x, y, Corner, Corner), col);
            Icon("corner2", new Rect(x + wide - Corner, y, Corner, Corner), col);
            Icon("corner3", new Rect(x + wide - Corner, y + tall - Corner, Corner, Corner), col);
            Icon("corner4", new Rect(x, y + tall - Corner, Corner, Corner), col);
        }

        private static Color Fade(Color c, float a)
        {
            c.a *= a;
            return c;
        }

        internal static void Begin(Material m)
        {
            m.SetPass(0);
            GL.Begin(GL.QUADS);
        }

        internal static void Icon(string name, Rect at, Color col)
        {
            if (WeaponSelectPack.Icon(name, out var px)) Quad(at, px, col);
        }

        // px is in atlas pixels from the top, textures count from the bottom.
        internal static void Quad(Rect at, Rect px, Color col) => Quad(WeaponSelectPack.Atlas, at, px, col);

        internal static void Quad(Texture atlas, Rect at, Rect px, Color col)
        {
            float w = atlas.width, h = atlas.height;
            float u0 = px.xMin / w, u1 = px.xMax / w, v0 = 1f - px.yMin / h, v1 = 1f - px.yMax / h;
            Quad(at, col, new Vector2(u0, v0), new Vector2(u1, v0), new Vector2(u1, v1), new Vector2(u0, v1));
        }

        private static void Quad(Rect at, Color col, Vector2 tl, Vector2 tr, Vector2 br, Vector2 bl)
        {
            GL.Color(col);
            GL.TexCoord(tl); GL.Vertex3(at.xMin, at.yMin, 0f);
            GL.TexCoord(tr); GL.Vertex3(at.xMax, at.yMin, 0f);
            GL.TexCoord(br); GL.Vertex3(at.xMax, at.yMax, 0f);
            GL.TexCoord(bl); GL.Vertex3(at.xMin, at.yMax, 0f);
        }

        // verdana. windows measures fonts by the whole line, unity by the em.
        private const float CellHeight = 1.215f, Ascent = 1.005f;

        private void Fonts(int height)
        {
            scale = height / 480f;
            // HudSelectionText has its own size for every resolution, then gives up at 1200 and scales.
            // ternary bingo
            int tall = height < 600 ? 8 : height < 768 ? 10 : height < 1024 ? 12 : height < 1200 ? 16 : Scaled(7f);
            int number = Mathf.Max(6, Mathf.RoundToInt(Scaled(11f) / CellHeight)), text = Mathf.Max(6, Mathf.RoundToInt(tall / CellHeight));
            if (!numberFont || number != numberSize) Remake(ref numberFont, numberSize = number);
            if (!textFont || text != textSize) Remake(ref textFont, textSize = text);
            // has to be before anything is drawn, it can shuffle the font texture around.
            numberFont.RequestCharactersInTexture("123456", numberSize, FontStyle.Bold);
            foreach (var w in weapons) textFont.RequestCharactersInTexture(w.text, textSize, FontStyle.Bold);
        }

        internal static void Remake(ref Font font, int size)
        {
            if (font) Object.Destroy(font);
            font = Font.CreateDynamicFontFromOSFont(new[] { "Verdana", "Arial" }, size);
            font.hideFlags = HideFlags.HideAndDontSave;
        }

        private float Width(string s)
        {
            float wide = 0f;
            foreach (char c in s) if (textFont.GetCharacterInfo(c, out var g, textSize, FontStyle.Bold)) wide += g.advance;
            return wide;
        }

        internal static void DrawText(Font font, int size, string s, float x, float y, Color col, FontStyle style = FontStyle.Bold)
        {
            float baseline = Mathf.Round(y + size * Ascent);
            foreach (char c in s)
            {
                if (!font.GetCharacterInfo(c, out var g, size, style)) continue;
                if (g.glyphWidth > 0)
                    Quad(Rect.MinMaxRect(x + g.minX, baseline - g.maxY, x + g.maxX, baseline - g.minY), col, g.uvTopLeft, g.uvTopRight, g.uvBottomRight, g.uvBottomLeft);
                x += g.advance;
            }
        }
    }
}
