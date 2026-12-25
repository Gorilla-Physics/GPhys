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
using GPhys.Types.GameModes;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;

namespace GPhys.Types
{
    internal sealed class SpawnMenuGameModePage
    {
        private readonly IReadOnlyList<GameModeManager.Entry> entries;
        private readonly Func<GameModeManager.Entry> active;
        private readonly Func<string> statusText;
        private readonly Func<bool> canHost, canJoin;
        private readonly TextMeshProUGUI status;
        private readonly Button host, join, leave;
        private readonly GameObject monsterOptions, mapVotes;
        private readonly Action populateMonsterOptions;
        private BeTheMonster monster;
        private readonly Action<GameModeManager.Entry> addCard;
        private readonly List<(GameModeManager.Entry Entry, Button Button)> cards = new();
        internal Button Tab { get; }
        internal GameObject Page { get; }

        internal SpawnMenuGameModePage(Transform root, IReadOnlyList<GameModeManager.Entry> entries,
            Func<string, Texture2D> icon, Action<GameModeManager.Entry> select, Func<GameModeManager.Entry> active,
            Action hostMatch, Action joinMatch, Action leaveMatch, Func<bool> canHost, Func<bool> canJoin, Func<string> statusText)
        {
            this.entries = entries;
            this.active = active;
            this.canHost = canHost;
            this.canJoin = canJoin;
            this.statusText = statusText;
            var body = root.Find("Canvas/BaseUI");
            var tabs = body.Find("PageSelect");
            var template = tabs.Find("Addons").GetComponent<Button>();
            Tab = UnityEngine.Object.Instantiate(template, tabs, false);
            Tab.name = "GameModes";
            var tabText = Tab.GetComponentInChildren<TextMeshProUGUI>(true);
            tabText.text = "Game Modes";
            Tab.onClick = new Button.ButtonClickedEvent();
            SpawnMenuMapPage.SetTabIcon(Tab, icon("controller"));
            var backing = (RectTransform)body.Find("UIBack");
            var panel = Rect("GameModesPage", body, backing.anchorMin, backing.anchorMax);
            panel.offsetMin = backing.offsetMin;
            panel.offsetMax = backing.offsetMax;
            Page = panel.gameObject;
            Label("Match status", panel, new Vector2(.03f, .10f), new Vector2(.97f, .24f), "", 20);
            status = panel.Find("Match status").GetComponent<TextMeshProUGUI>();
            host = ButtonAt("Host / Start", panel, new Vector2(.03f, .02f), new Vector2(.32f, .10f), hostMatch);
            join = ButtonAt("Join Match", panel, new Vector2(.35f, .02f), new Vector2(.64f, .10f), joinMatch);
            leave = ButtonAt("Leave Mode", panel, new Vector2(.67f, .02f), new Vector2(.97f, .10f), leaveMatch);

            var viewport = Rect("ModeList", panel, new Vector2(.025f, .24f), new Vector2(.975f, .97f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            var list = Rect("Cards", viewport, Vector2.up, Vector2.one);
            list.pivot = Vector2.up;
            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = list;
            mapVotes = new GameObject("Arena vote", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            mapVotes.transform.SetParent(list, false);
            ConfigureRows(mapVotes, 6f);
            mapVotes.GetComponent<LayoutElement>().preferredHeight = 174f;
            for (int i = 0; i < BeTheMonster.MapNames.Length; i++)
            {
                int map = i;
                ButtonAt(BeTheMonster.MapNames[i], mapVotes.transform, Vector2.zero, Vector2.one,
                    () => monster?.Vote(map)).gameObject.AddComponent<LayoutElement>().preferredHeight = 54f;
            }
            monsterOptions = new GameObject("Monster choices", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            monsterOptions.transform.SetParent(list, false);
            ConfigureRows(monsterOptions, 3f);
            populateMonsterOptions = AddMonsterOptions;
            mapVotes.SetActive(false);
            monsterOptions.SetActive(false);
            addCard = AddCard;
            Page.SetActive(false);

            static void ConfigureRows(GameObject panel, float spacing)
            {
                var rows = panel.GetComponent<VerticalLayoutGroup>();
                rows.childControlWidth = rows.childControlHeight = true;
                rows.childForceExpandWidth = true;
                rows.childForceExpandHeight = false;
                rows.spacing = spacing;
            }

            void AddMonsterOptions()
            {
                float height = 0f;
                AddMonsterRow("Chainsaw Monster", null, () => monster?.ChooseChainsaw());
                foreach (var option in BeTheMonster.Options)
                    AddMonsterRow(option.Info.NickName, option.Icon, () => monster?.Choose(option));
                monsterOptions.GetComponent<LayoutElement>().preferredHeight = height;

                void AddMonsterRow(string title, Texture texture, Action choose)
                {
                    var button = ButtonAt(title, monsterOptions.transform, Vector2.zero, Vector2.one, choose, false);
                    button.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
                    var label = Label("Monster name", button.transform, Vector2.zero, Vector2.one, title, 23);
                    label.rectTransform.offsetMin = new Vector2(73f, 0f);
                    var iconRect = Rect("Monster icon", button.transform, Vector2.zero, Vector2.up);
                    iconRect.offsetMin = new Vector2(8f, 4f);
                    iconRect.offsetMax = new Vector2(64f, -4f);
                    var thumbnail = iconRect.gameObject.AddComponent<RawImage>();
                    thumbnail.texture = texture ?? icon("monkey");
                    thumbnail.raycastTarget = false;
                    height += 67f;
                }
            }

            void AddCard(GameModeManager.Entry entry)
            {
                var button = ButtonAt(entry.Title, list, Vector2.zero, Vector2.one, () => { select(entry); Refresh(); }, false);
                button.gameObject.AddComponent<LayoutElement>().preferredHeight = 105;
                var image = Rect("ModeIcon", button.transform, new Vector2(0f, 0f), new Vector2(0f, 1f));
                image.offsetMin = new Vector2(12f, 14f);
                image.offsetMax = new Vector2(75f, -14f);
                var iconImage = image.gameObject.AddComponent<RawImage>();
                iconImage.texture = icon(entry.Icon) ?? icon("controller");
                iconImage.raycastTarget = false;
                var title = Label("ModeTitle", button.transform, new Vector2(0f, .52f), Vector2.one, entry.Title, 25);
                title.rectTransform.offsetMin = new Vector2(86f, 0f);
                var description = Label("ModeDescription", button.transform, Vector2.zero, new Vector2(1f, .52f),
                    entry.Description, 17);
                description.rectTransform.offsetMin = new Vector2(86f, 0f);
                description.rectTransform.offsetMax = new Vector2(-12f, 0f);
                cards.Add((entry, button));
            }

            TextMeshProUGUI Label(string name, Transform parent, Vector2 min, Vector2 max, string content, int size)
            {
                var label = Rect(name, parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
                label.font = tabText.font;
                label.text = content;
                label.fontSize = size;
                label.color = new Color32(37, 37, 37, 255);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.raycastTarget = false;
                return label;
            }

            Button ButtonAt(string name, Transform parent, Vector2 min, Vector2 max, Action click, bool label = true)
            {
                var rect = Rect(name, parent, min, max);
                var image = rect.gameObject.AddComponent<Image>();
                image.color = new Color32(235, 242, 245, 255);
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => click());
                if (label)
                    Label("Label", rect, Vector2.zero, Vector2.one, name, 20).alignment = TextAlignmentOptions.Center;
                return button;
            }
        }

        internal void SetVisible(bool visible)
        {
            Page.SetActive(visible);
            Tab.image.color = visible ? new Color32(116, 215, 254, 145) : new Color(1f, 1f, 1f, .502f);
            if (visible) Refresh();
        }

        internal void Refresh()
        {
            for (int i = cards.Count; i < entries.Count; i++) addCard(entries[i]);
            var selected = active();
            monster = selected?.Mode as BeTheMonster;
            bool choosing = monster?.CanChoose == true, voting = monster?.CanVote == true;
            mapVotes.SetActive(voting);
            monsterOptions.SetActive(choosing);
            if (choosing && monsterOptions.transform.childCount == 0) populateMonsterOptions();
            host.interactable = canHost();
            join.interactable = canJoin();
            leave.interactable = selected != null;
            if (status.text != statusText()) status.text = statusText();
            foreach (var card in cards)
            {
                card.Button.gameObject.SetActive(!choosing && !voting);
                card.Button.image.color = card.Entry == selected ? new Color32(167, 223, 245, 255) : new Color32(235, 242, 245, 255);
            }
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
