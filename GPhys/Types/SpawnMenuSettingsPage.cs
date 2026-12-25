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
using System.Globalization;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using Object = UnityEngine.Object;

namespace GPhys.Types
{
    internal sealed class SpawnMenuSettingsPage
    {
        private static readonly Color Ink = new Color32(37, 37, 37, 255);
        private static readonly Color Muted = new Color32(104, 104, 104, 255);
        private static readonly Color Accent = new Color32(116, 215, 254, 145);
        private static readonly Color Chosen = new Color32(116, 215, 254, 255);
        private static readonly Color Paper = new Color32(246, 246, 246, 255);
        private static readonly Color Row = new Color32(255, 255, 255, 255);
        private static readonly Color Control = new Color32(226, 240, 246, 255);
        private static readonly Color Track = new Color32(206, 212, 216, 255);
        private static readonly Color Header = new Color32(232, 236, 239, 255);

        private readonly Func<CFGParser> current;
        private readonly Func<CFGParser> reload;
        private readonly Action saved;
        private readonly TMP_FontAsset font;
        private readonly RectTransform rows;
        private readonly ScrollRect scroll;
        private readonly TextMeshProUGUI status;
        private readonly Button saveButton;
        private CFGParser parser;
        private bool dirty;
        private bool building;
        private readonly List<LiveSetting> liveSettings = new();

        private sealed class LiveSetting
        {
            public string Section, Label, Description;
            public string[] Options;
            public Func<int> Get;
            public Action<int> Set;
        }

        internal Button Tab { get; }
        internal GameObject Page { get; }
        internal int SettingCount { get; private set; }
        internal bool HasUnsavedChanges => dirty;


        internal SpawnMenuSettingsPage(Transform root, Func<CFGParser> current, Func<CFGParser> reload, Action saved)
        {
            this.current = current;
            this.reload = reload;
            this.saved = saved;
            var body = root.Find("Canvas/BaseUI");
            var tabs = body.Find("PageSelect");
            Tab = FindDeep(tabs, "Settings")?.GetComponent<Button>();
            if (Tab == null)
            {
                Tab = Object.Instantiate(tabs.Find("Addons").GetComponent<Button>(), tabs, false);
                Tab.name = "Settings";
                Tab.GetComponentInChildren<TextMeshProUGUI>(true).text = "Settings";
            }
            font = Tab.GetComponentInChildren<TextMeshProUGUI>(true)?.font ??
                tabs.GetComponentInChildren<TextMeshProUGUI>(true).font;
            Tab.onClick = new Button.ButtonClickedEvent();

            var backing = (RectTransform)body.Find("UIBack");
            var page = Rect("SettingsPage", body, backing.anchorMin, backing.anchorMax, backing.offsetMin, backing.offsetMax);
            Page = page.gameObject;

            Text(Rect("Title", page, new Vector2(.012f, .915f), new Vector2(.6f, 1f), Vector2.zero, Vector2.zero),
                "Settings", 26, Ink);

            var viewport = Rect("SettingsScroll", page, new Vector2(0f, .1f), new Vector2(1f, .91f),
                new Vector2(8f, 0f), new Vector2(-8f, 0f));
            viewport.gameObject.AddComponent<Image>().color = Paper;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 48f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            rows = Rect("Rows", viewport, Vector2.up, Vector2.one, Vector2.zero, new Vector2(-14f, 0f));
            rows.pivot = new Vector2(0f, 1f);
            var layout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(6, 6, 6, 6);
            layout.spacing = 4f;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            rows.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = rows;
            scroll.verticalScrollbar = Scrollbar(viewport);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            status = Text(Rect("Status", page, new Vector2(.012f, 0f), new Vector2(.56f, .09f), Vector2.zero, Vector2.zero),
                string.Empty, 18, Ink);
            ActionButton(Rect("Reload", page, new Vector2(.58f, .012f), new Vector2(.77f, .085f), Vector2.zero, Vector2.zero),
                "Reload", Reload);
            saveButton = ActionButton(Rect("Save", page, new Vector2(.79f, .012f), new Vector2(.99f, .085f), Vector2.zero,
                Vector2.zero), "Save settings", Save);
            Page.SetActive(false);
        }

        internal void SetVisible(bool visible)
        {
            Page.SetActive(visible);
            Tab.image.color = visible ? Accent : new Color(1f, 1f, 1f, .502f);
            if (visible) Refresh();
        }

        internal void AddDropdown(string section, string label, string description, string[] options,
            Func<int> get, Action<int> set)
        {
            liveSettings.Add(new LiveSetting
            {
                Section = section, Label = label, Description = description ?? string.Empty,
                Options = options, Get = get, Set = set,
            });
            if (parser != null || Page.activeSelf) Rebuild();
        }

        internal void Refresh()
        {
            var config = current?.Invoke();
            if (config == parser && parser != null) return;
            parser = config;
            Rebuild();
        }

        internal void Reload()
        {
            parser = reload?.Invoke() ?? current?.Invoke();
            Rebuild();
            SetStatus("Reloaded from disk.");
        }

        internal void Save()
        {
            if (parser == null) return;
            try
            {
                parser.Save();
                dirty = false;
                saved?.Invoke();
                SetStatus("Settings saved.");
            }
            catch (Exception error)
            {
                Log.Error($"[SpawnMenu] Saving settings failed: {error}");
                SetStatus("Saving failed: " + error.Message);
            }
        }

        private void Rebuild()
        {
            for (int i = rows.childCount - 1; i >= 0; i--)
            {
                var child = rows.GetChild(i).gameObject;
                child.SetActive(false);
                child.transform.SetParent(null, false);
                if (Application.isPlaying) Object.Destroy(child);
                else Object.DestroyImmediate(child);
            }
            SettingCount = 0;
            dirty = false;
            building = true;
            try { BuildRows(); }
            finally { building = false; }
            LayoutRebuilder.ForceRebuildLayoutImmediate(rows);
            scroll.verticalNormalizedPosition = 1f;
            if (parser == null) SetStatus("No config file was found.");
            else SetStatus(SettingCount == 0 ? "The config file has no settings yet." : string.Empty);
        }

        private void BuildRows()
        {
            string lastSection = null;
            foreach (var live in liveSettings)
            {
                if (live.Section != lastSection) SectionHeader(lastSection = live.Section);
                AddLiveDropdown(live);
                SettingCount++;
            }
            if (parser == null) return;
            foreach (var section in parser.GetSections())
            {
                SectionHeader(section);
                foreach (var line in parser.GetLines(section))
                {
                    AddSetting(line);
                    SettingCount++;
                }
            }
        }

        private void SetStatus(string text)
        {
            status.text = dirty ? "Unsaved changes" : text;
            saveButton.interactable = parser != null;
        }

        private void Changed()
        {
            if (building) return;
            dirty = true;
            SetStatus(string.Empty);
        }

        private void SectionHeader(string name)
        {
            var header = Rect(name + " section", rows, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            header.gameObject.AddComponent<Image>().color = Header;
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = 38f;
            var label = Text(Rect("Label", header, Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f)),
                name, 22, Ink);
            label.fontStyle = FontStyles.Bold;
        }

        private void AddSetting(CFGParser.ConfigLine line)
        {
            var info = SettingInfo.From(line);
            var row = Rect(line.Key, rows, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            row.gameObject.AddComponent<Image>().color = Row;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = info.Description.Length > 0 ? 64f : 46f;

            var labels = Rect("Labels", row, Vector2.zero, new Vector2(.46f, 1f), new Vector2(14f, 4f), new Vector2(-8f, -4f));
            if (info.Description.Length > 0)
            {
                Text(Rect("Name", labels, new Vector2(0f, .5f), Vector2.one, Vector2.zero, Vector2.zero), Pretty(line.Key), 20, Ink);
                var description = Text(Rect("Description", labels, Vector2.zero, new Vector2(1f, .5f), Vector2.zero, Vector2.zero),
                    info.Description, 15, Muted);
                description.fontStyle = FontStyles.Italic;
            }
            else
            {
                Text(Rect("Name", labels, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), Pretty(line.Key), 20, Ink);
            }

            var control = Rect("Control", row, new Vector2(.46f, 0f), Vector2.one, new Vector2(4f, 8f), new Vector2(-12f, -8f));
            switch (info.Kind)
            {
                case SettingKind.Toggle: AddToggle(control, line); break;
                case SettingKind.Choice: AddChoices(control, line, info.Options); break;
                case SettingKind.Slider: AddSlider(control, line, info); break;
                case SettingKind.Number: AddField(control, line, info.WholeNumber); break;
                default: AddField(control, line, null); break;
            }
        }

        private void AddLiveDropdown(LiveSetting live)
        {
            var row = Rect(live.Label, rows, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            row.gameObject.AddComponent<Image>().color = Row;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = live.Description.Length > 0 ? 64f : 46f;
            var labels = Rect("Labels", row, Vector2.zero, new Vector2(.46f, 1f), new Vector2(14f, 4f), new Vector2(-8f, -4f));
            if (live.Description.Length > 0)
            {
                Text(Rect("Name", labels, new Vector2(0f, .5f), Vector2.one, Vector2.zero, Vector2.zero), live.Label, 20, Ink);
                Text(Rect("Description", labels, Vector2.zero, new Vector2(1f, .5f), Vector2.zero, Vector2.zero),
                    live.Description, 15, Muted).fontStyle = FontStyles.Italic;
            }
            else Text(Rect("Name", labels, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), live.Label, 20, Ink);
            var control = Rect("Control", row, new Vector2(.46f, 0f), Vector2.one, new Vector2(4f, 10f), new Vector2(-12f, -10f));
            var dropdown = Dropdown(control, live.Options);
            dropdown.SetValueWithoutNotify(Mathf.Clamp(live.Get(), 0, live.Options.Length - 1));
            dropdown.onValueChanged.AddListener(index => live.Set(index));
        }

        private TMP_Dropdown Dropdown(RectTransform rect, string[] options)
        {
            const float itemHeight = 34f;
            var background = rect.gameObject.AddComponent<Image>();
            background.color = Control;
            var caption = Text(Rect("Label", rect, Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-34f, 0f)),
                string.Empty, 19, Ink);
            var arrow = Rect("Arrow", rect, new Vector2(1f, .5f), new Vector2(1f, .5f), new Vector2(-26f, -6f), new Vector2(-12f, 6f));
            Chevron(arrow);

            var template = Rect("Template", rect, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, Vector2.zero);
            template.pivot = new Vector2(.5f, 1f);
            template.sizeDelta = new Vector2(0f, options.Length * itemHeight);
            template.anchoredPosition = new Vector2(0f, -2f);
            template.gameObject.AddComponent<Image>().color = Row;
            var list = template.gameObject.AddComponent<ScrollRect>();
            list.horizontal = false;
            list.movementType = ScrollRect.MovementType.Clamped;
            var viewport = Rect("Viewport", template, Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Rect("Content", viewport, Vector2.up, Vector2.one, Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(.5f, 1f);
            content.sizeDelta = new Vector2(0f, itemHeight);
            list.viewport = viewport;
            list.content = content;

            var item = Rect("Item", content, new Vector2(0f, .5f), new Vector2(1f, .5f), Vector2.zero, Vector2.zero);
            item.sizeDelta = new Vector2(0f, itemHeight);
            var itemBackground = Rect("Item Background", item, Vector2.zero, Vector2.one, new Vector2(0f, 1f), new Vector2(0f, -1f))
                .gameObject.AddComponent<Image>();
            itemBackground.color = Control;
            var check = Rect("Item Checkmark", item, new Vector2(0f, .5f), new Vector2(0f, .5f), new Vector2(10f, -7f), new Vector2(24f, 7f))
                .gameObject.AddComponent<Image>();
            check.color = Chosen;
            var itemLabel = Text(Rect("Item Label", item, Vector2.zero, Vector2.one, new Vector2(34f, 0f), new Vector2(-10f, 0f)),
                string.Empty, 18, Ink);
            var toggle = item.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = itemBackground;
            toggle.graphic = check;
            toggle.isOn = true;
            template.gameObject.SetActive(false);

            var dropdown = rect.gameObject.AddComponent<TMP_Dropdown>();
            dropdown.targetGraphic = background;
            dropdown.template = template;
            dropdown.captionText = caption;
            dropdown.itemText = itemLabel;
            dropdown.alphaFadeSpeed = 0f;
            dropdown.options = options.Select(option => new TMP_Dropdown.OptionData(option)).ToList();
            dropdown.RefreshShownValue();
            return dropdown;
        }

        private static void Chevron(RectTransform area)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var bar = Rect(side < 0 ? "Left" : "Right", area, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
                bar.sizeDelta = new Vector2(9f, 2.5f);
                bar.anchoredPosition = new Vector2(side * 3f, 0f);
                bar.localRotation = Quaternion.Euler(0f, 0f, side * 40f);
                var image = bar.gameObject.AddComponent<Image>();
                image.color = Ink;
                image.raycastTarget = false;
            }
        }

        private void AddToggle(RectTransform control, CFGParser.ConfigLine line)
        {
            bool.TryParse(line.Value, out bool value);
            var box = Rect("Toggle", control, new Vector2(0f, .5f), new Vector2(0f, .5f), new Vector2(0f, -15f), new Vector2(30f, 15f));
            var background = box.gameObject.AddComponent<Image>();
            background.color = Control;
            var check = Rect("Check", box, Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -6f))
                .gameObject.AddComponent<Image>();
            check.color = Chosen;
            check.raycastTarget = false;
            var state = Text(Rect("State", control, Vector2.zero, Vector2.one, new Vector2(42f, 0f), Vector2.zero),
                value ? "On" : "Off", 19, Ink);
            var toggle = box.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = background;
            toggle.toggleTransition = Toggle.ToggleTransition.None;
            toggle.isOn = value;
            check.enabled = value;
            toggle.onValueChanged.AddListener(on =>
            {
                check.enabled = on;
                state.text = on ? "On" : "Off";
                string text = on ? "true" : "false";
                if (string.Equals(line.Value, text, StringComparison.OrdinalIgnoreCase)) return;
                line.Value = text;
                Changed();
            });
        }

        private void AddChoices(RectTransform control, CFGParser.ConfigLine line, string[] options)
        {
            var strip = control.gameObject.AddComponent<HorizontalLayoutGroup>();
            strip.spacing = 3f;
            strip.childControlWidth = true;
            strip.childControlHeight = true;
            strip.childForceExpandWidth = true;
            strip.childForceExpandHeight = true;
            var images = new List<(string Option, Image Image)>();
            foreach (var option in options)
            {
                var rect = Rect(option, control, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var image = rect.gameObject.AddComponent<Image>();
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                var label = Text(Rect("Label", rect, Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f)),
                    Pretty(option), 18, Ink);
                label.alignment = TextAlignmentOptions.Center;
                images.Add((option, image));
                button.onClick.AddListener(() =>
                {
                    if (string.Equals(line.Value, option, StringComparison.OrdinalIgnoreCase)) return;
                    line.Value = option;
                    Paint();
                    Changed();
                });
            }
            Paint();

            void Paint()
            {
                foreach (var (option, image) in images)
                    image.color = string.Equals(line.Value, option, StringComparison.OrdinalIgnoreCase) ? Chosen : Control;
            }
        }

        private void AddSlider(RectTransform control, CFGParser.ConfigLine line, SettingInfo info)
        {
            var area = Rect("Slider", control, new Vector2(0f, .5f), new Vector2(.76f, .5f), new Vector2(0f, -12f), new Vector2(0f, 12f));
            var background = Rect("Background", area, new Vector2(0f, .3f), new Vector2(1f, .7f), Vector2.zero, Vector2.zero)
                .gameObject.AddComponent<Image>();
            background.color = Track;
            var fillArea = Rect("Fill Area", area, new Vector2(0f, .3f), new Vector2(1f, .7f), new Vector2(5f, 0f), new Vector2(-5f, 0f));
            var fill = Rect("Fill", fillArea, Vector2.zero, Vector2.one, new Vector2(-5f, 0f), new Vector2(5f, 0f));
            fill.gameObject.AddComponent<Image>().color = Chosen;
            var handleArea = Rect("Handle Slide Area", area, Vector2.zero, Vector2.one, new Vector2(9f, 0f), new Vector2(-9f, 0f));
            var handle = Rect("Handle", handleArea, Vector2.zero, Vector2.one, new Vector2(-9f, 0f), new Vector2(9f, 0f));
            var knob = handle.gameObject.AddComponent<Image>();
            knob.color = Ink;
            var readout = Text(Rect("Value", control, new Vector2(.79f, 0f), Vector2.one, Vector2.zero, Vector2.zero),
                string.Empty, 19, Ink);
            readout.alignment = TextAlignmentOptions.MidlineRight;

            var slider = area.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = info.Min;
            slider.maxValue = info.Max;
            slider.wholeNumbers = info.WholeNumber;
            float.TryParse(line.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float value);
            slider.SetValueWithoutNotify(value);
            readout.text = Format(slider.value, info.WholeNumber);
            slider.onValueChanged.AddListener(changed =>
            {
                string text = Format(changed, info.WholeNumber);
                readout.text = text;
                if (text == line.Value) return;
                line.Value = text;
                Changed();
            });
        }

        private void AddField(RectTransform control, CFGParser.ConfigLine line, bool? wholeNumber)
        {
            var field = Rect("Field", control, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            field.gameObject.AddComponent<Image>().color = Control;
            var textArea = Rect("Text Area", field, Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f));
            textArea.gameObject.AddComponent<RectMask2D>();
            var label = Text(Rect("Text", textArea, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), string.Empty, 19, Ink);
            label.enableAutoSizing = false;
            label.fontSize = 19f;
            var hint = Text(Rect("Placeholder", textArea, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero),
                wholeNumber == null ? "(empty)" : "0", 19, Muted);
            hint.enableAutoSizing = false;
            hint.fontSize = 19f;
            hint.fontStyle = FontStyles.Italic;
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.textViewport = textArea;
            input.textComponent = label;
            input.placeholder = hint;
            input.contentType = wholeNumber switch
            {
                true => TMP_InputField.ContentType.IntegerNumber,
                false => TMP_InputField.ContentType.DecimalNumber,
                _ => TMP_InputField.ContentType.Standard,
            };
            input.SetTextWithoutNotify(line.Value ?? string.Empty);
            input.onEndEdit.AddListener(text =>
            {
                if (wholeNumber == true && !int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ||
                    wholeNumber == false && !float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                {
                    input.SetTextWithoutNotify(line.Value);
                    return;
                }
                if (text == line.Value) return;
                line.Value = text;
                Changed();
            });
        }

        private Button ActionButton(RectTransform rect, string caption, Action action)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Control;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var label = Text(Rect("Label", rect, Vector2.zero, Vector2.one, new Vector2(9f, 1f), new Vector2(-9f, -1f)), caption, 20, Ink);
            label.alignment = TextAlignmentOptions.Center;
            button.onClick.AddListener(() => action());
            return button;
        }

        private static Scrollbar Scrollbar(RectTransform viewport)
        {
            var bar = Rect("Scrollbar", viewport, Vector2.right, Vector2.one, new Vector2(-13f, 0f), Vector2.zero);
            bar.gameObject.AddComponent<Image>().color = new Color32(195, 195, 195, 255);
            var slide = Rect("Sliding Area", bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var handle = Rect("Handle", slide, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var image = handle.gameObject.AddComponent<Image>();
            image.color = new Color32(150, 150, 150, 255);
            var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handle;
            scrollbar.targetGraphic = image;
            scrollbar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
            return scrollbar;
        }

        private TextMeshProUGUI Text(RectTransform rect, string text, float size, Color color)
        {
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMin = Mathf.Min(12f, size);
            label.fontSizeMax = size;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.color = color;
            label.raycastTarget = false;
            label.richText = false;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        private static string Format(float value, bool wholeNumber) => wholeNumber
            ? Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture)
            : (Mathf.Round(value * 1000f) / 1000f).ToString("0.###", CultureInfo.InvariantCulture);

        internal static string Pretty(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            var text = new StringBuilder(key.Length + 8);
            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
                if (c == '_') { text.Append(' '); continue; }
                bool plural = i + 1 < key.Length && key[i + 1] == 's' && (i + 2 == key.Length || !char.IsLower(key[i + 2]));
                bool boundary = i > 0 && char.IsUpper(c) &&
                    (char.IsLower(key[i - 1]) || i >= 2 && char.IsUpper(key[i - 1]) && char.IsUpper(key[i - 2]) &&
                     i + 1 < key.Length && char.IsLower(key[i + 1]) && !plural);
                if (boundary && text.Length > 0 && text[text.Length - 1] != ' ') text.Append(' ');
                text.Append(c);
            }
            return text.ToString();
        }

        private static Transform FindDeep(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name == name) return child;
                var found = FindDeep(child, name);
                if (found != null) return found;
            }
            return null;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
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

        internal enum SettingKind { Text, Toggle, Choice, Slider, Number }

        internal readonly struct SettingInfo
        {
            public readonly SettingKind Kind;
            public readonly string Description;
            public readonly string[] Options;
            public readonly float Min, Max;
            public readonly bool WholeNumber;

            private SettingInfo(SettingKind kind, string description, string[] options, float min, float max, bool wholeNumber)
            {
                Kind = kind;
                Description = description;
                Options = options;
                Min = min;
                Max = max;
                WholeNumber = wholeNumber;
            }

            internal static SettingInfo From(CFGParser.ConfigLine line)
            {
                string description = string.Empty, type = string.Empty, values = null, range = null;
                foreach (var raw in line.PreComments)
                {
                    var comment = raw?.Trim() ?? string.Empty;
                    if (comment.StartsWith("##"))
                    {
                        var text = comment.TrimStart('#').Trim();
                        if (text.Length > 0) description = description.Length == 0 ? text : description + " " + text;
                    }
                    else if (TryTag(comment, "Setting type:", out var tag)) type = tag;
                    else if (TryTag(comment, "Acceptable values:", out tag)) values = tag;
                    else if (TryTag(comment, "Acceptable value range:", out tag)) range = tag;
                }
                if (description.Length == 0 && !string.IsNullOrEmpty(line.InlineComment))
                    description = line.InlineComment.TrimStart('#', ' ');

                string value = line.Value ?? string.Empty;
                bool whole = type is "Int32" or "Int64" or "Int16" or "Byte" or "SByte" or "UInt16" or "UInt32" or "UInt64";
                if (type == "Boolean" || bool.TryParse(value, out _))
                    return new SettingInfo(SettingKind.Toggle, description, null, 0, 0, false);
                if (!string.IsNullOrEmpty(values))
                {
                    var options = values.Split(',').Select(option => option.Trim()).Where(option => option.Length > 0).ToArray();
                    if (options.Length > 0) return new SettingInfo(SettingKind.Choice, description, options, 0, 0, false);
                }
                bool numeric = float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number);
                if (range != null && TryRange(range, out float min, out float max))
                    return new SettingInfo(SettingKind.Slider, description, null, min, max, whole);
                if (numeric && !whole && type != "Single" && type != "Double" && value.Contains(".") && number >= 0f && number <= 1f)
                    return new SettingInfo(SettingKind.Slider, description, null, 0f, 1f, false);
                if (numeric && (whole || type is "Single" or "Double" || type.Length == 0))
                    return new SettingInfo(SettingKind.Number, description, null, 0, 0,
                        whole || type.Length == 0 && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _));
                return new SettingInfo(SettingKind.Text, description, null, 0, 0, false);
            }

            private static bool TryTag(string comment, string tag, out string value)
            {
                value = null;
                if (!comment.StartsWith("#")) return false;
                var text = comment.TrimStart('#').Trim();
                if (!text.StartsWith(tag, StringComparison.OrdinalIgnoreCase)) return false;
                value = text.Substring(tag.Length).Trim();
                return true;
            }

            private static bool TryRange(string text, out float min, out float max)
            {
                min = max = 0f;
                var parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                int from = Array.FindIndex(parts, part => part.Equals("From", StringComparison.OrdinalIgnoreCase));
                int to = Array.FindIndex(parts, part => part.Equals("to", StringComparison.OrdinalIgnoreCase));
                return from >= 0 && to > from + 1 && to + 1 < parts.Length &&
                    float.TryParse(parts[from + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out min) &&
                    float.TryParse(parts[to + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out max) && max > min;
            }
        }
    }
}
