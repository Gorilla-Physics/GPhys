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
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GPhys.Types.Lua
{
    internal static class GLuaPermission
    {
        internal sealed class Request
        {
            internal object Owner;
            internal string Title, From, Note;
            internal List<GLuaUse> Uses;
            internal Action Yes, No;
            internal bool Announced;
        }

        const float READING_TIME = 2f;

        static readonly List<Request> waiting = new List<Request>();
        static GameObject panel;
        static Request shown;
        static Button yes;
        static TextMeshProUGUI yesText;
        static float openedAt;
        static Canvas raised;
        static int usualOrder;

        internal static bool MenuReady;
        internal static IReadOnlyList<Request> Waiting => waiting;
        internal static bool Showing => panel;
        internal static bool WantsScreen => waiting.Count > 0 && MenuReady && Plugin.Instance && Plugin.Instance.didGameFinallyInit;

        internal static void Ask(Request request)
        {
            Drop(request.Owner);
            waiting.Add(request);
        }

        internal static void Drop(object owner)
        {
            waiting.RemoveAll(r => r.Owner == owner);
            if (shown != null && shown.Owner == owner) Hide();
        }

        internal static void Hide()
        {
            if (panel) UnityEngine.Object.Destroy(panel);
            if (raised) raised.sortingOrder = usualOrder;
            raised = null;
            panel = null;
            shown = null;
        }

        internal static bool TakeAnnouncement()
        {
            if (!WantsScreen || waiting[0].Announced) return false;
            waiting[0].Announced = true;
            return true;
        }

        internal static void Tick(Canvas canvas, TMP_FontAsset font)
        {
            if (!canvas || !canvas.enabled || !WantsScreen)
            {
                if (panel) Hide();
                return;
            }
            if (shown != waiting[0] || !panel)
            {
                Hide();
                Show(waiting[0], canvas, font);
            }
            float left = READING_TIME - (Time.unscaledTime - openedAt);
            yes.interactable = left <= 0f;
            yesText.text = left > 0f ? $"Run it anyway ({Mathf.CeilToInt(left)})" : "Run it anyway";
        }

        internal static void Answer(bool allowed, GameObject from)
        {
            if (shown == null || !from || from != panel || GLuaAddon.Running) return;
            if (allowed && Time.unscaledTime - openedAt < READING_TIME) return;
            var request = shown;
            Drop(request.Owner);
            (allowed ? request.Yes : request.No)?.Invoke();
        }

        internal static string Clean(string text, int longest)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            var clean = new StringBuilder();
            foreach (char c in text)
            {
                bool gap = char.IsWhiteSpace(c) || char.IsControl(c);
                if (gap ? clean.Length > 0 && clean[clean.Length - 1] != ' ' : char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format) clean.Append(gap ? ' ' : c);
                if (clean.Length >= longest) return clean + "...";
            }
            return clean.ToString().Trim();
        }

        internal static string Describe(Request request)
        {
            var text = new StringBuilder();
            foreach (var risk in request.Uses.GroupBy(u => u.Risk).OrderBy(g => g.Key))
            {
                text.Append(GLuaAccess.Explain(risk.Key)).Append('\n');
                var things = risk.GroupBy(u => u.What).ToList();
                foreach (var thing in things.Take(25))
                {
                    var places = thing.Select(u => u.Where).Distinct().ToList();
                    text.Append("    ").Append(Clean(thing.Key, 120)).Append("   (").Append(string.Join(", ", places.Take(3)));
                    if (places.Count > 3) text.Append($" and {places.Count - 3} more");
                    text.Append(")\n");
                }
                if (things.Count > 25) text.Append($"    and {things.Count - 25} more\n");
                text.Append('\n');
            }
            return text.ToString().TrimEnd();
        }

        static void Show(Request request, Canvas canvas, TMP_FontAsset font)
        {
            shown = request;
            openedAt = Time.unscaledTime;
            Color ink = new Color32(37, 37, 37, 255), red = new Color32(176, 32, 24, 255);

            RectTransform Rect(string name, Transform parent, float left, float bottom, float right, float top)
            {
                var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                rect.gameObject.layer = canvas.gameObject.layer;
                rect.SetParent(parent, false);
                rect.anchorMin = new Vector2(left, bottom);
                rect.anchorMax = new Vector2(right, top);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                return rect;
            }
            Image Fill(RectTransform rect, Color color)
            {
                var image = rect.gameObject.AddComponent<Image>();
                image.color = color;
                return image;
            }
            TextMeshProUGUI Label(RectTransform rect, string content, float size, Color color, TextAlignmentOptions align)
            {
                var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
                label.font = font;
                label.richText = false;
                label.text = content;
                label.fontSize = size;
                label.color = color;
                label.alignment = align;
                label.enableWordWrapping = true;
                label.overflowMode = TextOverflowModes.Ellipsis;
                label.raycastTarget = false;
                return label;
            }
            Button Press(RectTransform rect, string content, Color color, Color textColor, Action click, out TextMeshProUGUI label)
            {
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = Fill(rect, color);
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => click());
                label = Label(Rect("Text", rect, 0, 0, 1, 1), content, 26, textColor, TextAlignmentOptions.Center);
                return button;
            }

            var cover = Rect("LuaPermission", canvas.transform, 0, 0, 1, 1);
            var mine = panel = cover.gameObject;
            raised = canvas;
            usualOrder = canvas.sortingOrder;
            canvas.sortingOrder = short.MaxValue;
            cover.SetAsLastSibling();
            Fill(cover, new Color(0, 0, 0, .75f));
            Vector2 room = ((RectTransform)canvas.transform).rect.size;
            var box = Rect("Box", cover, .5f, .5f, .5f, .5f);
            box.sizeDelta = new Vector2(Mathf.Min(1000, room.x * .96f), Mathf.Min(860, room.y * .96f));
            Fill(box, new Color32(246, 246, 246, 255));
            Fill(Rect("Stripe", box, 0, .985f, 1, 1), red);

            var title = Label(Rect("Title", box, .04f, .9f, .96f, .975f), request.Title, 36, red, TextAlignmentOptions.MidlineLeft);
            title.enableAutoSizing = true;
            title.fontSizeMin = 22;
            title.fontSizeMax = 36;
            Label(Rect("From", box, .04f, .86f, .96f, .9f), request.From, 20, new Color32(90, 90, 90, 255), TextAlignmentOptions.MidlineLeft);

            bool hasNote = request.Note.Length > 0;
            var danger = Rect("Danger", box, .04f, .755f, .96f, .85f);
            Fill(danger, red);
            var sum = Label(Rect("Text", danger, .015f, .05f, .985f, .95f), GLuaAccess.Sum(request.Uses), 26, Color.white, TextAlignmentOptions.MidlineLeft);
            sum.fontStyle = FontStyles.Bold;
            sum.enableAutoSizing = true;
            sum.fontSizeMin = 16;
            sum.fontSizeMax = 26;
            var usesTitle = Label(Rect("UsesTitle", box, .04f, .7f, .96f, .75f), "What it wants to use", 24, ink, TextAlignmentOptions.MidlineLeft);
            var view = Rect("Uses", box, .04f, hasNote ? .43f : .27f, .96f, .7f);
            Fill(view, Color.white);
            view.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", view, 0, 1, 1, 1);
            content.pivot = new Vector2(.5f, 1);
            var list = Label(content, Describe(request), 21, ink, TextAlignmentOptions.TopLeft);
            list.overflowMode = TextOverflowModes.Overflow;
            list.margin = new Vector4(14, 12, 14, 12);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;
            Canvas.ForceUpdateCanvases();
            if (list.preferredHeight > view.rect.height) usesTitle.text += " (there's more, scroll down)";

            if (hasNote)
            {
                Label(Rect("NoteTitle", box, .04f, .375f, .96f, .425f), "What the author says (GPhys can't check if it's true)", 22, ink, TextAlignmentOptions.MidlineLeft);
                var note = Rect("Note", box, .04f, .26f, .96f, .375f);
                Fill(note, new Color32(232, 236, 239, 255));
                var words = Label(Rect("Text", note, .015f, .05f, .985f, .95f), request.Note, 21, ink, TextAlignmentOptions.TopLeft);
                words.enableAutoSizing = true;
                words.fontSizeMin = 14;
                words.fontSizeMax = 21;
            }
            Label(Rect("Warning", box, .04f, .15f, .96f, .25f),
                "Only say yes if you trust whoever made this. " + (request.Owner is GLuaAddon { Path: not null }
                    ? "You won't be asked about this script again, even if it gets changed later."
                    : "This is only for the code you just typed or pasted."), 21, ink, TextAlignmentOptions.MidlineLeft);
            Press(Rect("No", box, .04f, .035f, .49f, .13f), "No, keep it off", new Color32(116, 215, 254, 255), ink, () => Answer(false, mine), out _);
            yes = Press(Rect("Yes", box, .51f, .035f, .96f, .13f), "Run it anyway", new Color32(222, 222, 222, 255), red, () => Answer(true, mine), out yesText);
            yes.interactable = false;
        }
    }
}
