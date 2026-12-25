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
    // hud_quickinfo.cpp. the brackets around the crosshair: health on the left, what's in the gun on the right.
    internal sealed class QuickInfo
    {
        private const float QUICKINFO_EVENT_DURATION = 1f, QUICKINFO_BRIGHTNESS_DIM = 64f / 255f, QUICKINFO_FADE_IN_TIME = .5f, QUICKINFO_FADE_OUT_TIME = 2f;
        private const float HEALTH_WARNING_THRESHOLD = 25f, CLIP_PERC_THRESHOLD = .75f, Scalar = 138f / 255f;
        private static readonly Color Normal = DesktopHud.Normal, Caution = new Color32(255, 48, 0, 255);

        private int lastAmmo, lastClip;
        private float lastHealth = 100f, lastEvent;
        private float healthPerc = 1f, ammoPerc = 1f, blink;
        private bool warnAmmo, warnHealth, armed;

        internal float Alpha { get; private set; } = QUICKINFO_BRIGHTNESS_DIM;
        internal bool LowAmmo => warnAmmo;

        // a clip of 0 or less is something that doesn't take ammo, and those are always full.
        internal void Think(bool holding, int ammo, int clip, float health, float maxHealth, float now, float dt)
        {
            armed = holding;
            if (health != lastHealth || ammo != lastAmmo || clip != lastClip) lastEvent = now;
            (lastHealth, lastAmmo, lastClip) = (health, ammo, clip);

            healthPerc = maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f;
            ammoPerc = clip > 0 ? Mathf.Clamp01((float)ammo / clip) : 1f;
            warnHealth = healthPerc * 100f <= HEALTH_WARNING_THRESHOLD;
            warnAmmo = clip > 1 && ammoPerc <= 1f - CLIP_PERC_THRESHOLD;

            bool dormant = now - lastEvent > QUICKINFO_EVENT_DURATION;
            float speed = (1f - QUICKINFO_BRIGHTNESS_DIM) / (dormant ? QUICKINFO_FADE_OUT_TIME : QUICKINFO_FADE_IN_TIME);
            Alpha = Mathf.MoveTowards(Alpha, dormant ? QUICKINFO_BRIGHTNESS_DIM : 1f, speed * dt);
            // theirs overflows a byte, which is why it never blinks all the way off.
            blink = 1f - Mathf.Abs(Mathf.Sin(now * 8f)) * .5f;
        }

        internal void Paint(int x, int y, int scale)
        {
            if (!armed) return;
            Bracket("q_left", x, y, scale, true, healthPerc, warnHealth);
            Bracket("q_right", x, y, scale, false, ammoPerc, warnAmmo);
        }

        // CHud::DrawIconProgressBar. it empties from the top.
        private void Bracket(string name, int x, int y, int scale, bool left, float full, bool warn)
        {
            if (!WeaponSelectPack.Icon(name, out var solid) || !WeaponSelectPack.Icon(name + "_empty", out var hollow)) return;
            Color c = warn ? Caution : Normal;
            c.a = (warn ? blink : Scalar) * Alpha;
            int wide = Mathf.RoundToInt(solid.width / DesktopHud.Oversize) * scale, tall = Mathf.RoundToInt(solid.height / DesktopHud.Oversize) * scale;
            int at = left ? x - wide * 2 : x + wide, top = y - tall / 2, gone = Mathf.RoundToInt(tall * (1f - full));
            Slice(hollow, at, top, wide, tall, 0, gone, c);
            Slice(solid, at, top, wide, tall, gone, tall, c);
        }

        private static void Slice(Rect px, int x, int y, int wide, int tall, int from, int to, Color c)
        {
            if (to <= from) return;
            float k = px.height / tall;
            WeaponSelection.Quad(new Rect(x, y + from, wide, to - from), new Rect(px.x, px.y + from * k, px.width, (to - from) * k), c);
        }
    }
}
