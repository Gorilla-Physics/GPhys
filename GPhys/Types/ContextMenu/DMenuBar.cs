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

namespace GPhys.Types
{
    public sealed class DMenuBar
    {
        private sealed class Entry
        {
            internal string label;
            internal Action<DMenu> populate;
            internal Rect at;
        }

        private const float Tall = 30f, Padding = 20f;

        private readonly List<Entry> menus = new();
        private Entry opened, hovered;
        private DMenu shown;
        private Rect strip;

        /// <summary>Adds a dropdown. If there's already one called that, yours goes on the end of it.</summary>
        public void AddMenu(string label, Action<DMenu> populate)
        {
            if (string.IsNullOrEmpty(label) || populate == null) return;
            var entry = menus.Find(m => m.label == label);
            if (entry == null) menus.Add(new Entry { label = label, populate = populate });
            else entry.populate += populate;
        }

        public void RemoveMenu(string label) => menus.RemoveAll(m => m.label == label);

        internal bool Hovering { get; private set; }
        internal static float Height => DermaSkin.Px(Tall);
        internal string Opened => opened?.label;

        internal Rect ButtonAt(string label) => menus.Find(m => m.label == label).at;

        // goes after DMenu.Think, which has already shut the open one if you clicked up here.
        internal void Think(int width, int height, Vector2 cursor, bool down, bool taken)
        {
            DermaSkin.Setup(height);
            strip = new Rect(0f, 0f, width, Height);
            float x = 0f;
            hovered = null;
            foreach (var m in menus)
            {
                m.at = new Rect(x, 0f, Mathf.Ceil(DermaSkin.Width(m.label)) + DermaSkin.Px(Padding), strip.height);
                x += m.at.width + DermaSkin.Px(1f);
                if (!taken && m.at.Contains(cursor)) hovered = m;
            }
            Hovering = !taken && strip.Contains(cursor);

            var was = opened;
            if (DMenu.Current != shown) opened = null;
            if (hovered == null) return;
            if (down)
            {
                // clicking the open one again just closes it.
                if (hovered != was) Open(hovered);
            }
            // once one's open the rest open by themselves.
            else if (opened != null && hovered != opened) Open(hovered);
        }

        private void Open(Entry entry)
        {
            var menu = new DMenu();
            foreach (Action<DMenu> fill in entry.populate.GetInvocationList())
            {
                try { fill(menu); }
                catch (Exception e) { Log.Exception(e, $"the '{entry.label}' menu couldn't fill itself in"); }
            }
            menu.Open(entry.at.x, entry.at.yMax);
            (opened, shown) = DMenu.Current == menu ? (entry, menu) : (null, null);
        }

        internal void Close() => (opened, hovered, shown, Hovering) = (null, null, null, false);

        internal void Paint()
        {
            foreach (var m in menus) DermaSkin.Request(m.label);
            DermaSkin.BeginTiles();
            DermaSkin.Tile("strip", strip, Color.white);
            GL.End();
            DermaSkin.BeginText();
            foreach (var m in menus)
                DermaSkin.Text(m.label, m.at.center.x - DermaSkin.Width(m.label) / 2f, m.at.center.y, m == hovered || m == opened ? DermaSkin.Hover : DermaSkin.Normal);
            GL.End();
        }
    }
}
