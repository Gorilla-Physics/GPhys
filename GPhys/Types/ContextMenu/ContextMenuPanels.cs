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
    /// <summary>One of the buttons down the left side of the context menu.</summary>
    public sealed class DesktopIcon
    {
        public string Title;
        /// <summary>"icon64/tool.png", "icon64/playermodel.png" or anything from icon16.</summary>
        public string Icon;
        public Action OnClick;
        /// <summary>Leave empty to always show it.</summary>
        public Func<bool> Visible;
    }

    // the two things on the context menu's screen that aren't menus: desktop icons on the left, the tool's panel on the right.
    internal sealed class ContextMenuPanels
    {
        private const float IconWide = 80f, IconTall = 82f, IconSpace = 20f, PanelWide = 320f, RowTall = 20f, HeaderTall = 24f, Edge = 20f;

        internal string PanelTitle;
        internal IReadOnlyList<string> Rows;
        internal int SelectedRow = -1;

        private readonly List<(DesktopIcon icon, Rect at)> icons = new();
        private Rect panel;
        private int hoveredRow = -1;
        private DesktopIcon hoveredIcon;

        internal bool Hovering => hoveredIcon != null || Rows != null && panel.Contains(cursor);
        private Vector2 cursor;

        internal void Layout(int width, int height, Vector2 mouse, IReadOnlyList<DesktopIcon> wanted, bool blocked)
        {
            DermaSkin.Setup(height);
            cursor = mouse;
            icons.Clear();
            hoveredIcon = null;
            float x = DermaSkin.Px(Edge), top = DMenuBar.Height + DermaSkin.Px(Edge), y = top, tall = DermaSkin.Px(IconTall), step = tall + DermaSkin.Px(IconSpace);
            foreach (var icon in wanted)
            {
                if (y + tall > height)
                {
                    x += DermaSkin.Px(IconWide + IconSpace);
                    y = top;
                }
                var at = new Rect(x, y, DermaSkin.Px(IconWide), tall);
                icons.Add((icon, at));
                if (!blocked && at.Contains(mouse)) hoveredIcon = icon;
                y += step;
            }
            hoveredRow = -1;
            panel = default;
            if (Rows == null) return;
            float w = DermaSkin.Px(PanelWide), h = DermaSkin.Px(HeaderTall) + Rows.Count * DermaSkin.Px(RowTall) + DermaSkin.Px(8f);
            panel = new Rect(width - w - DermaSkin.Px(Edge), height - h - DermaSkin.Px(Edge), w, h);
            for (int i = 0; i < Rows.Count; i++) if (!blocked && RowAt(i).Contains(mouse)) hoveredRow = i;
        }

        internal Rect RowAt(int i) => new(panel.x + DermaSkin.Px(4f), panel.y + DermaSkin.Px(HeaderTall + 2f) + i * DermaSkin.Px(RowTall), panel.width - DermaSkin.Px(8f), DermaSkin.Px(RowTall));

        internal Rect IconAt(int i) => icons[i].at;

        /// <summary>The row or icon under the cursor.</summary>
        internal (int row, DesktopIcon icon) Clicked => (hoveredRow, hoveredIcon);

        internal void Paint()
        {
            DermaSkin.Request(PanelTitle);
            foreach (var (icon, _) in icons) DermaSkin.Request(icon.Title);
            if (Rows != null) foreach (string row in Rows) DermaSkin.Request(row);

            DermaSkin.BeginTiles();
            foreach (var (icon, at) in icons)
            {
                if (icon == hoveredIcon) DermaSkin.Fill(at, new Color(1f, 1f, 1f, .15f));
                string tile = DMenu.IconName(icon.Icon ?? "");
                // the little ones get blown up a whole number of times so they stay crisp-ish.
                float size = DermaSkin.Px(tile.StartsWith("icon64/", StringComparison.Ordinal) ? 64f : 48f);
                DermaSkin.Tile(tile, new Rect(Mathf.Round(at.center.x - size / 2f), Mathf.Round(at.y + (DermaSkin.Px(64f) - size) / 2f), size, size), Color.white);
            }
            if (Rows != null)
            {
                DermaSkin.Tile("list", panel, Color.white);
                DermaSkin.Tile("header", new Rect(panel.x, panel.y, panel.width, DermaSkin.Px(HeaderTall)), Color.white);
                if (SelectedRow >= 0 && SelectedRow < Rows.Count) DermaSkin.Fill(RowAt(SelectedRow), new Color32(18, 149, 241, 255));
                else if (hoveredRow >= 0) DermaSkin.Fill(RowAt(hoveredRow), new Color(0f, 0f, 0f, .04f));
            }
            GL.End();

            DermaSkin.BeginText();
            foreach (var (icon, at) in icons)
            {
                float x = at.center.x - DermaSkin.Width(icon.Title) / 2f, y = at.yMax - DermaSkin.Px(9f), one = DermaSkin.Px(1f);
                DermaSkin.Text(icon.Title, x + one, y + one, new Color(0f, 0f, 0f, .8f));
                DermaSkin.Text(icon.Title, x, y, Color.white);
            }
            if (Rows != null)
            {
                DermaSkin.Text(PanelTitle, panel.x + DermaSkin.Px(8f), panel.y + DermaSkin.Px(HeaderTall / 2f), new Color(1f, 1f, 1f, .9f));
                for (int i = 0; i < Rows.Count; i++)
                {
                    var row = RowAt(i);
                    DermaSkin.Text(Rows[i], row.x + DermaSkin.Px(8f), row.center.y, i == SelectedRow ? Color.white : i == hoveredRow ? new Color32(102, 102, 102, 255) : new Color32(119, 119, 119, 255));
                }
            }
            GL.End();
        }
    }
}
