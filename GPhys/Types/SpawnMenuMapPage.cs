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
using GPhys.Abstracts;
using GPhys.Types.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using Object = UnityEngine.Object;

namespace GPhys.Types
{
    internal sealed class SpawnMenuMapPage
    {
        private static readonly Color Ink = new Color32(37, 37, 37, 255);
        private static readonly Color Accent = new Color32(116, 215, 254, 145);
        private static readonly Color Paper = new Color32(246, 246, 246, 255);

        private readonly RectTransform grid;
        private readonly RawImage preview;
        private readonly TextMeshProUGUI title, collection, status, loadText;
        private readonly Button load, exit;
        private readonly TMP_FontAsset font;
        private readonly Func<MapItem, bool> isAvailable;
        private readonly List<(MapItem Map, Image Highlight)> cards = new();
        private readonly Dictionary<string, Texture2D> placeholders = new();
        private MapItem selection;
        private int version = -1;
        private GMap current;
        private bool canChange;

        internal GameObject Page { get; }
        internal Button Tab { get; }

        internal SpawnMenuMapPage(Transform root, Func<MapItem, bool> isAvailable,
            Action<MapItem> open, Action returnToLobby)
        {
            (Tab, Page) = EnsurePrefabSection(root);
            font = Tab.GetComponentInChildren<TextMeshProUGUI>(true).font;
            this.isAvailable = isAvailable;
            var page = Page.transform;
            grid = (RectTransform)page.Find("MapScroll/Viewport/MapGrid");
            var detail = page.Find("MapDetails");
            preview = detail.Find("Preview").GetComponent<RawImage>();
            title = detail.Find("MapTitle").GetComponent<TextMeshProUGUI>();
            collection = detail.Find("Collection").GetComponent<TextMeshProUGUI>();
            status = detail.Find("Status").GetComponent<TextMeshProUGUI>();
            load = detail.Find("LoadMap").GetComponent<Button>();
            loadText = load.GetComponentInChildren<TextMeshProUGUI>(true);
            exit = detail.Find("ReturnToLobby").GetComponent<Button>();
            load.onClick.AddListener(() => { if (selection != null && load.interactable) open(selection); });
            exit.onClick.AddListener(() => returnToLobby());
        }

        internal static void SetTabIcon(Button tab, Texture2D texture)
        {
            var icon = tab.GetComponentInChildren<RawImage>(true);
            if (icon != null && texture != null) icon.texture = texture;
        }

        internal void SetVisible(bool visible)
        {
            Page.SetActive(visible);
            Tab.image.color = visible ? Accent : new Color(1f, 1f, 1f, .502f);
        }

        internal void Refresh(IReadOnlyList<MapItem> maps, int catalogVersion, GMap activeMap, bool canLoad)
        {
            bool changed = version != catalogVersion;
            if (changed)
            {
                version = catalogVersion;
                foreach (var card in cards)
                {
                    card.Highlight.gameObject.SetActive(false);
                    if (Application.isPlaying) Object.Destroy(card.Highlight.gameObject);
                    else Object.DestroyImmediate(card.Highlight.gameObject);
                }
                cards.Clear();
                foreach (var map in maps) AddCard(map);
                selection = maps.Count == 0 ? null : maps.Contains(selection) ? selection : maps[0];
            }
            if (changed || current != activeMap || canChange != canLoad)
            {
                current = activeMap;
                canChange = canLoad;
                ShowSelection();
            }
        }

        private void AddCard(MapItem map)
        {
            var card = Rect(map.Title, grid, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var highlight = AddImage(card, Color.clear);
            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = highlight;
            var thumb = AddRaw(Rect("Thumbnail", card, Vector2.zero, Vector2.up,
                new Vector2(5f, 5f), new Vector2(68f, -5f)));
            SetTexture(thumb, GetThumbnail(map), 1.75f);
            AddText(Rect("Title", card, Vector2.zero, Vector2.one, new Vector2(76f, 1f),
                new Vector2(-5f, -1f)), font, map.Title, 16, Ink);
            button.onClick.AddListener(() =>
            {
                selection = map;
                ShowSelection();
            });
            cards.Add((map, highlight));
        }

        private void ShowSelection()
        {
            foreach (var card in cards) card.Highlight.color = card.Map == selection ? Accent : Color.clear;
            exit.gameObject.SetActive(current != null);
            exit.interactable = canChange;
            title.text = selection?.Title ?? "No maps";
            collection.text = selection?.Collection ?? string.Empty;
            if (selection != null) SetTexture(preview, GetThumbnail(selection), 1.78f);
            bool available = selection != null && isAvailable(selection);
            bool loaded = selection?.Matches(current) == true;
            status.text = loaded ? "Currently loaded" : available ? string.Empty : "Map is unavailable";
            loadText.text = loaded ? "Loaded" : current == null ? "Load map" : "Switch map";
            load.interactable = canChange && available && !loaded;
        }

        private Texture2D GetThumbnail(MapItem map)
        {
            if (map.Icon != null) return map.Icon;
            if (!placeholders.TryGetValue(map.Collection, out var texture))
                placeholders.Add(map.Collection, texture = CreatePlaceholder(map.Collection));
            return texture;
        }

        internal void Dispose()
        {
            foreach (var texture in placeholders.Values) Object.Destroy(texture);
        }

        internal static (Button Tab, GameObject Page) EnsurePrefabSection(Transform root)
        {
            var body = root.Find("Canvas/BaseUI");
            var tabs = body.Find("PageSelect");
            var font = tabs.Find("Music").GetComponentInChildren<TextMeshProUGUI>(true).font;
            var background = (RectTransform)body.Find("UIBack");
            var tab = tabs.Find("Maps")?.GetComponent<Button>();
            if (tab == null)
            {
                tab = Object.Instantiate(tabs.Find("Addons").GetComponent<Button>(), tabs, false);
                tab.name = "Maps";
                tab.GetComponentInChildren<TextMeshProUGUI>(true).text = "Maps";
                tab.transform.SetSiblingIndex(1);
            }
            var existing = body.Find("MapsPage");
            if (existing != null) return (tab, existing.gameObject);

            var page = Rect("MapsPage", body, background.anchorMin, background.anchorMax,
                background.offsetMin, background.offsetMax);
            var scrollRect = Rect("MapScroll", page, Vector2.zero, new Vector2(.25f, 1f),
                new Vector2(14f, 12f), new Vector2(-4f, -12f));
            var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 52f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var viewport = Rect("Viewport", scrollRect, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-13f, 0f));
            var viewportBackground = AddImage(viewport, Paper);
            viewportBackground.sprite = background.GetComponent<Image>().sprite;
            viewportBackground.type = Image.Type.Sliced;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("MapGrid", viewport, Vector2.up, Vector2.up, Vector2.zero, new Vector2(244f, 0f));
            content.pivot = Vector2.up;
            content.anchoredPosition = Vector2.zero;
            var layout = content.gameObject.AddComponent<GridLayoutGroup>();
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 1;
            layout.cellSize = new Vector2(238f, 45f);
            layout.spacing = new Vector2(0f, 2f);
            layout.padding = new RectOffset(4, 4, 4, 4);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = content;

            var bar = Rect("Scrollbar", scrollRect, Vector2.right, Vector2.one, new Vector2(-13f, 0f), Vector2.zero);
            AddImage(bar, new Color32(195, 195, 195, 255));
            var slide = Rect("Sliding Area", bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var handle = Rect("Handle", slide, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = AddImage(handle, Paper);
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            var detail = Rect("MapDetails", page, new Vector2(.25f, 0f), Vector2.one, new Vector2(26f, 12f),
                new Vector2(-24f, -12f));
            AddText(Top("MapTitle", detail, 0f, 0f, 7f, 63f), font, string.Empty, 52, Color.white);
            AddText(Top("Collection", detail, 2f, 0f, 70f, 32f), font, string.Empty, 22, Color.white);
            AddRaw(Top("Preview", detail, 0f, 0f, 113f, 421f));
            AddText(Top("Status", detail, 2f, 0f, 543f, 31f), font, string.Empty, 18, Color.white);
            var play = body.Find("MusicPage").GetComponentsInChildren<Button>(true).First(button => button.name == "Play");
            AddAction(play, "LoadMap", "Load map", detail, 4f, 166f);
            AddAction(play, "ReturnToLobby", "Return to lobby", detail, 182f, 365f).SetActive(false);
            page.gameObject.SetActive(false);
            return (tab, page.gameObject);
        }

        private static GameObject AddAction(Button template, string name, string text, RectTransform parent, float left, float right)
        {
            var button = Object.Instantiate(template, parent, false);
            button.name = name;
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.offsetMin = new Vector2(left, -611f);
            rect.offsetMax = new Vector2(right, -578f);
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            label.text = text;
            label.enableAutoSizing = true;
            label.fontSizeMin = 15f;
            label.fontSizeMax = 23f;
            return button.gameObject;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = parent.gameObject.layer;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        private static RectTransform Top(string name, Transform parent, float left, float right, float top, float height) =>
            Rect(name, parent, Vector2.up, Vector2.one, new Vector2(left, -top - height), new Vector2(right, -top));

        private static Image AddImage(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static RawImage AddRaw(RectTransform rect)
        {
            var image = rect.gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }

        private static TextMeshProUGUI AddText(RectTransform rect, TMP_FontAsset font, string content, float size,
            Color color, bool wrap = false)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = size * .72f;
            text.fontSizeMax = size;
            text.enableWordWrapping = wrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.color = color;
            text.richText = false;
            text.raycastTarget = false;
            return text;
        }

        private static void SetTexture(RawImage image, Texture2D texture, float widthOverHeight)
        {
            image.texture = texture;
            float ratio = (float)texture.width / texture.height;
            float width = Mathf.Min(1f, widthOverHeight / ratio);
            float height = Mathf.Min(1f, ratio / widthOverHeight);
            image.uvRect = new Rect((1f - width) * .5f, (1f - height) * .5f, width, height);
        }

        private static Texture2D CreatePlaceholder(string collection)
        {
            Color tint = collection == "Xen Campaign" ? new Color32(124, 139, 204, 255)
                : collection == "Sandbox" ? new Color32(70, 160, 141, 255) : new Color32(94, 171, 203, 255);
            const int width = 240, height = 128;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float u = (float)x / width, v = (float)y / height;
                float hill = .42f + Mathf.Sin(u * 7f) * .18f + Mathf.Cos(u * 14f + v * 4f) * .09f;
                float contour = Mathf.Abs(Mathf.Repeat((v - hill) * 15f, 1f) - .5f);
                float grid = x % 24 == 0 || y % 24 == 0 ? .05f : 0f;
                float amount = .12f + .26f * (1f - Mathf.Abs(v - hill)) + (contour < .06f ? .13f : 0f) + grid;
                pixels[y * width + x] = Color.Lerp(new Color32(52, 59, 64, 255), tint, amount);
            }
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false) { name = "Map preview placeholder" };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }

}
