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

    public sealed class DMenu
    {
        public sealed class Option
        {
            public string Text;
            /// <summary>Any of GMod's silk icons, like "icon16/bomb.png".</summary>
            public string Icon;
            public Action OnClick;
            /// <summary>Gets the new value when a checkable option is clicked.</summary>
            public Action<bool> OnChecked;
            public bool Enabled = true, Checkable, Radio, Checked;
            public DMenu SubMenu { get; private set; }

            internal bool spacer;
            internal float y, tall;

            public DMenu AddSubMenu() => SubMenu ??= new DMenu();
        }

        private const float MinimumWidth = 100f, RowHeight = 22f, TextInset = 32f, TextPadding = 30f, MaxHeight = .9f;

        private readonly List<Option> options = new();
        private Rect at;
        private float scroll, contentTall;
        private DMenu openSubMenu;
        private Option hovered;

        public IReadOnlyList<Option> Options => options;
        internal Rect Rect => at;
        internal DMenu OpenedSubMenu => openSubMenu;

        public Option AddOption(string text, Action onClick = null)
        {
            var option = new Option { Text = text ?? "", OnClick = onClick };
            options.Add(option);
            return option;
        }

        public Option AddCheck(string text, bool on, Action<bool> onChecked, bool radio = false)
        {
            var option = AddOption(text);
            (option.Checkable, option.Radio, option.Checked, option.OnChecked) = (true, radio, on, onChecked);
            return option;
        }

        /// <summary>A tick that turns a console variable on and off.</summary>
        public Option AddCVar(string text, GConsole.ConVar cvar) => AddCheck(text, cvar.GetBool(), on => cvar.SetInt(on ? 1 : 0));

        public DMenu AddSubMenu(string text, string icon = null)
        {
            var option = AddOption(text);
            option.Icon = icon;
            return option.AddSubMenu();
        }

        public void AddSpacer() => options.Add(new Option { spacer = true });

        // one at a time, like CloseDermaMenus.
        internal static DMenu Current { get; private set; }
        private static Vector2 cursor;
        private static int screenWidth = 1920, screenHeight = 1080;
        private static Option pressed;

        /// <summary>Opens it at the cursor, closing whatever was open.</summary>
        public void Open() => Open(cursor.x, cursor.y);

        public void Open(float x, float y)
        {
            CloseAll();
            if (options.Count == 0 || !DermaSkin.Ready) return;
            Layout();
            if (y + at.height > screenHeight) y -= at.height;
            if (x + at.width > screenWidth) x -= at.width;
            Place(x, y);
            Current = this;
        }

        public static void CloseAll()
        {
            Current?.HideSubMenus();
            Current = null;
            pressed = null;
        }

        private void HideSubMenus()
        {
            openSubMenu?.HideSubMenus();
            openSubMenu = null;
            hovered = null;
        }

        private void Layout()
        {
            DermaSkin.Setup(screenHeight);
            float wide = DermaSkin.Px(MinimumWidth), y = 0f;
            foreach (var o in options)
            {
                o.y = y;
                o.tall = o.spacer ? DermaSkin.Px(1f) : DermaSkin.Px(RowHeight);
                y += o.tall;
                if (!o.spacer) wide = Mathf.Max(wide, DermaSkin.Width(o.Text) + DermaSkin.Px(TextInset + TextPadding));
            }
            contentTall = y;
            scroll = 0f;
            at.size = new Vector2(Mathf.Ceil(wide), Mathf.Min(y, Mathf.Floor(screenHeight * MaxHeight)));
        }

        private void Place(float x, float y) =>
            at.position = new Vector2(Mathf.Round(Mathf.Clamp(x, 1f, Mathf.Max(1f, screenWidth - at.width))), Mathf.Round(Mathf.Clamp(y, 1f, Mathf.Max(1f, screenHeight - at.height))));

        private Rect RowOf(Option o) => new(at.x, at.y + o.y - scroll, at.width, o.tall);

        internal Vector2 MiddleOf(Option o) => RowOf(o).center;

        private Option OptionAt(Vector2 point)
        {
            if (!at.Contains(point)) return null;
            foreach (var o in options) if (RowOf(o).Contains(point)) return o;
            return null;
        }

        private DMenu MenuAt(Vector2 point) => openSubMenu?.MenuAt(point) ?? (at.Contains(point) ? this : null);

        internal static void SetScreen(int width, int height, Vector2 mouse) => (screenWidth, screenHeight, cursor) = (width, height, mouse);

        internal static bool Hovering => Current?.MenuAt(cursor) != null;

        // true if the mouse belongs to a menu this frame. a click anywhere else closes them and still counts as a click.
        internal static bool Think(bool down, bool up, bool rightDown, float wheel)
        {
            if (Current == null) return false;
            var menu = Current.MenuAt(cursor);
            if (menu == null)
            {
                if (down || rightDown) CloseAll();
                return false;
            }
            if (wheel != 0f && menu.contentTall > menu.at.height)
            {
                menu.scroll = Mathf.Clamp(menu.scroll - Mathf.Sign(wheel) * DermaSkin.Px(RowHeight) * 3f, 0f, menu.contentTall - menu.at.height);
                menu.HideSubMenus();
            }
            var option = menu.OptionAt(cursor);
            menu.HoverOver(option);
            if (option == null || option.spacer || !option.Enabled) return true;
            if (rightDown && option.Checkable) menu.Toggle(option);
            if (down) pressed = option;
            if (!up) return true;
            bool clicked = pressed == option;
            pressed = null;
            // a click on something with more inside just leaves it open.
            if (!clicked || option.SubMenu != null && option.OnClick == null) return true;
            CloseAll();
            if (option.Checkable) menu.Toggle(option);
            option.OnClick?.Invoke();
            return true;
        }

        private void HoverOver(Option option)
        {
            hovered = option;
            // the parent keeps the row lit while you're in what it opened.
            var sub = option != null && option.Enabled ? option.SubMenu : null;
            if (option == null || sub == openSubMenu) return;
            openSubMenu?.HideSubMenus();
            openSubMenu = null;
            if (sub == null || sub.options.Count == 0) return;
            sub.Layout();
            var row = RowOf(option);
            float x = row.xMax - DermaSkin.Px(3f);
            // no room on the right: gmod shoves it back over its parent, we'd rather still see that.
            if (x + sub.at.width > screenWidth) x = row.xMin - sub.at.width + DermaSkin.Px(3f);
            sub.Place(x, row.yMin);
            openSubMenu = sub;
        }

        private void Toggle(Option option)
        {
            if (option.Radio)
            {
                if (option.Checked) return;
                foreach (var o in options) if (o.Radio) o.Checked = false;
            }
            option.Checked = !option.Checked;
            option.OnChecked?.Invoke(option.Checked);
        }

        // expects a pixel matrix with y going down.
        internal static void PaintAll()
        {
            for (var menu = Current; menu != null; menu = menu.openSubMenu) menu.RequestText();
            for (var menu = Current; menu != null; menu = menu.openSubMenu) menu.Paint();
        }

        private void RequestText()
        {
            foreach (var o in options) DermaSkin.Request(o.Text);
        }

        private void Paint()
        {
            DermaSkin.BeginTiles();
            DermaSkin.Tile("menu", at, Color.white);
            foreach (var o in options)
            {
                var row = RowOf(o);
                if (row.yMin < at.yMin - 1f || row.yMax > at.yMax + 1f) continue;
                if (o.spacer)
                {
                    DermaSkin.Fill(row, new Color(0f, 0f, 0f, 100f / 255f));
                    continue;
                }
                if (!o.Enabled) DermaSkin.Fill(row, new Color(0f, 0f, 0f, 50f / 255f));
                else if (Lit(o)) DermaSkin.Tile("hover", row, Color.white);
                float mark = DermaSkin.Px(15f), icon = DermaSkin.Px(16f);
                var left = new Rect(row.x + DermaSkin.Px(5f), Mathf.Round(row.center.y - mark / 2f), mark, mark);
                if (o.Radio) DermaSkin.Tile(o.Checked ? "radio_on" : "radio", left, Color.white);
                else if (o.Checked) DermaSkin.Tile("check", left, Color.white);
                else if (o.Icon != null) DermaSkin.Tile(IconName(o.Icon), new Rect(left.x, Mathf.Round(row.center.y - icon / 2f), icon, icon), new Color(1f, 1f, 1f, o.Enabled ? 1f : .5f));
                if (o.SubMenu != null) DermaSkin.Tile("arrow", new Rect(row.xMax - DermaSkin.Px(4f) - mark, left.y, mark, mark), Color.white);
            }
            GL.End();
            DermaSkin.BeginText();
            foreach (var o in options)
            {
                var row = RowOf(o);
                if (o.spacer || row.yMin < at.yMin - 1f || row.yMax > at.yMax + 1f) continue;
                DermaSkin.Text(o.Text, row.x + DermaSkin.Px(TextInset), row.center.y, !o.Enabled ? DermaSkin.Disabled : Lit(o) ? DermaSkin.Hover : DermaSkin.Normal);
            }
            GL.End();
        }

        private bool Lit(Option o) => o == hovered && MenuAt(cursor) == this || openSubMenu != null && o.SubMenu == openSubMenu;

        internal static string IconName(string icon) => icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? icon[..^4] : icon;
    }
}
