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
using System.IO;
using System.Linq;
using GPhys.Types;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class SettingsPageRegression
{
    private const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/SpawnMenu_P.prefab";

    private const string Config = @"## Settings file was created by plugin GPhys v1.0.0
## Plugin GUID: Steve.GPhys

[HEV Suit]

## What sound the HEV suit makes when you die
# Setting type: DeathSoundType
# Default value: GPhys
# Acceptable values: GPhys, HalfLife, None
DeathSound = GPhys

[Misc]

## If true, antlions will spawn when touching the sand.
# Setting type: Boolean
# Default value: false
AngryAntlions = false

## If set, the city scanner will send a webhook to this URL when it takes a photo.
# Setting type: String
# Default value:
CityScannerWebhook =

## Master effects volume.
# Setting type: Single
# Default value: 1
# Acceptable value range: From 0 to 2
EffectsVolume = 1

## Maximum NPCs alive at once.
# Setting type: Int32
# Default value: 32
MaxNPCs = 32

[Toolgun]

## Whether or not the toolgun should use voice commands
# Setting type: Boolean
# Default value: true
VoiceCommands = true

[VR GUI]

## How the health will be displayed
# Setting type: HealthType
# Default value: AlwaysShowHealth
# Acceptable values: AlwaysShowHealth, ShowWhenDamaged, NeverShowHealth
HealthDisplayType = AlwaysShowHealth

## Whether or not captions should be displayed
# Setting type: Boolean
# Default value: true
UseCaptions = true

## Caption text size.
# Setting type: Single
# Default value: 0.6
# Acceptable value range: From 0.25 to 1
CaptionScale = 0.6

[Legacy]
Brightness = 0.75
Nickname = Gordon
SpawnCount = 5
";

    public static void Run()
    {
        try
        {
            string[] args = Environment.GetCommandLineArgs();
            string captures = args[Array.IndexOf(args, "-settingsCaptures") + 1];
            Directory.CreateDirectory(captures);
            string path = Path.GetFullPath("Steve.GPhys.cfg");
            File.WriteAllText(path, Config);
            var parser = new CFGParser(path);
            int keys = parser.GetSections().Sum(section => parser.GetKeys(section).Count());

            var menu = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            var canvas = menu.GetComponentInChildren<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            canvas.transform.localScale = Vector3.one;
            var body = canvas.transform.Find("BaseUI");
            var prefabTab = FindDeep(body.Find("PageSelect"), "Settings")?.GetComponent<Button>();
            Require(prefabTab != null, "SpawnMenu_P has no Settings tab button.");

            int saves = 0, rtx = 1;
            var page = new SpawnMenuSettingsPage(menu.transform, () => parser, () => parser = new CFGParser(path), () => saves++);
            page.AddDropdown("Graphics", "RTX Mode", "Shader and lighting quality. Applies immediately.",
                new[] { "Original UberShader", "Realtime UberShader", "RTX - Dawn", "RTX - Day", "RTX - Noon" },
                () => rtx, index => rtx = index);
            foreach (Transform child in body)
                if (child.name is not ("SettingsPage" or "PageSelect" or "UIBack")) child.gameObject.SetActive(false);
            foreach (Transform child in canvas.transform)
                if (child != body) child.gameObject.SetActive(false);
            page.SetVisible(true);

            Require(page.Tab == prefabTab, "The page made a new tab instead of using the prefab's Settings button.");
            Require(page.SettingCount == keys + 1, $"Expected {keys + 1} rows, built {page.SettingCount}.");
            Require(SpawnMenuSettingsPage.Pretty("HealthDisplayType") == "Health Display Type" &&
                SpawnMenuSettingsPage.Pretty("UseCaptions") == "Use Captions" &&
                SpawnMenuSettingsPage.Pretty("MaxNPCs") == "Max NPCs" && SpawnMenuSettingsPage.Pretty("GPhys") == "GPhys" &&
                SpawnMenuSettingsPage.Pretty("HEVVolume") == "HEV Volume", "Setting names were not spaced correctly.");
            Require(!page.HasUnsavedChanges && Status(page) == string.Empty, "Opening the page flagged unsaved changes.");
            var rows = page.Page.transform.Find("SettingsScroll/Rows");
            Require(Row(rows, "DeathSound").GetComponentsInChildren<Button>().Length == 3, "Acceptable values did not become choices.");
            Require(Row(rows, "EffectsVolume").GetComponentInChildren<Slider>() is { minValue: 0f, maxValue: 2f },
                "The BepInEx range did not set the slider.");
            Require(Row(rows, "MaxNPCs").GetComponentInChildren<TMP_InputField>()?.contentType ==
                TMP_InputField.ContentType.IntegerNumber, "Whole numbers should get a number field, not a 0-1 slider.");
            Require(Row(rows, "Brightness").GetComponentInChildren<Slider>() != null &&
                Row(rows, "SpawnCount").GetComponentInChildren<TMP_InputField>() != null &&
                Row(rows, "Nickname").GetComponentInChildren<TMP_InputField>() != null,
                "Plain lines without BepInEx comments did not get controls.");
            Require(!Row(rows, "AngryAntlions").Find("Control/Toggle/Check").GetComponent<Image>().enabled &&
                Row(rows, "UseCaptions").Find("Control/Toggle/Check").GetComponent<Image>().enabled,
                "Checkbox ticks do not match their values.");
            Capture(page.Page, Path.Combine(captures, "settings-default.png"));

            Row(rows, "AngryAntlions").GetComponentInChildren<Toggle>().isOn = true;
            Row(rows, "DeathSound").GetComponentsInChildren<Button>().First(b => b.name == "None").onClick.Invoke();
            Row(rows, "EffectsVolume").GetComponentInChildren<Slider>().value = 1.5f;
            var npcs = Row(rows, "MaxNPCs").GetComponentInChildren<TMP_InputField>();
            npcs.text = "64";
            npcs.onEndEdit.Invoke("64");
            var webhook = Row(rows, "CityScannerWebhook").GetComponentInChildren<TMP_InputField>();
            webhook.text = "x";
            webhook.onEndEdit.Invoke("x");
            npcs.text = "lots";
            npcs.onEndEdit.Invoke("lots");
            Require(parser.GetValue("Misc", "AngryAntlions") == "true" && parser.GetValue("HEV Suit", "DeathSound") == "None" &&
                parser.GetValue("Misc", "EffectsVolume") == "1.5" && parser.GetValue("Misc", "MaxNPCs") == "64" &&
                parser.GetValue("Misc", "CityScannerWebhook") == "x" && npcs.text == "64",
                "Edits did not reach the config, or an invalid number was accepted.");
            Require(page.HasUnsavedChanges && Status(page) == "Unsaved changes", "Edits were not flagged as unsaved.");

            var dropdown = Row(rows, "RTX Mode").GetComponentInChildren<TMP_Dropdown>();
            Require(dropdown != null && dropdown.value == 1 && dropdown.captionText.text == "Realtime UberShader",
                "The RTX dropdown did not show the current mode.");
            dropdown.value = 3;
            Require(rtx == 3 && dropdown.captionText.text == "RTX - Day", "Picking an RTX option did not apply it.");
            typeof(TMP_Dropdown).GetMethod("Start", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic)?.Invoke(dropdown, null);
            dropdown.Show();
            var list = dropdown.transform.Find("Dropdown List");
            Require(list != null && list.GetComponentsInChildren<Toggle>().Length == 5, "The dropdown list did not open with 5 options.");
            foreach (var group in list.GetComponentsInChildren<CanvasGroup>()) group.alpha = 1f;
            Canvas.ForceUpdateCanvases();
            var listRect = ((RectTransform)list).rect;
            var items = list.GetComponentsInChildren<Toggle>().Select(t => (RectTransform)t.transform).ToArray();
            Require(items.All(item => listRect.Contains(list.InverseTransformPoint(item.TransformPoint(item.rect.center)))),
                "Some dropdown options are outside the open list.");
            Capture(page.Page, Path.Combine(captures, "settings-dropdown.png"));
            dropdown.Hide();
            Object.DestroyImmediate(list.gameObject);
            var blocker = canvas.transform.Find("Blocker");
            if (blocker != null) Object.DestroyImmediate(blocker.gameObject);
            Capture(page.Page, Path.Combine(captures, "settings-edited.png"));

            page.Page.transform.Find("Save").GetComponent<Button>().onClick.Invoke();
            string written = File.ReadAllText(path);
            Require(saves == 1 && !page.HasUnsavedChanges && Status(page) == "Settings saved.", "Save did not finish.");
            Require(written.Contains("AngryAntlions = true") && written.Contains("DeathSound = None") &&
                written.Contains("EffectsVolume = 1.5") && written.Contains("MaxNPCs = 64") &&
                written.Contains("# Acceptable values: GPhys, HalfLife, None"), "The saved file is missing edits or comments.");
            page.Save();
            Require(File.ReadAllText(path) == written, "Saving twice changed the file (blank lines keep growing).");
            Capture(page.Page, Path.Combine(captures, "settings-saved.png"));

            File.WriteAllText(path, written.Replace("UseCaptions = true", "UseCaptions = false"));
            page.Page.transform.Find("Reload").GetComponent<Button>().onClick.Invoke();
            rows = page.Page.transform.Find("SettingsScroll/Rows");
            Require(!Row(rows, "UseCaptions").GetComponentInChildren<Toggle>().isOn && parser.GetValue("VR GUI", "UseCaptions") == "false",
                "Reload did not pick up the file on disk.");
            Require(Row(rows, "RTX Mode").GetComponentInChildren<TMP_Dropdown>().value == 3,
                "Reloading the config reset the RTX dropdown.");

            var scroll = page.Page.transform.Find("SettingsScroll").GetComponent<ScrollRect>();
            Canvas.ForceUpdateCanvases();
            Require(scroll.content.rect.height > scroll.viewport.rect.height, "The test config should be taller than the page.");
            scroll.verticalNormalizedPosition = 0f;
            Capture(page.Page, Path.Combine(captures, "settings-scrolled.png"));

            Debug.Log($"SETTINGS_PAGE_PASS {page.SettingCount} rows, every control type, RTX dropdown, save, stable resave, reload");
            File.WriteAllText("settings-test-result.txt", "PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            File.WriteAllText("settings-test-result.txt", $"FAIL {ex}");
            EditorApplication.Exit(1);
        }
    }

    private static Transform Row(Transform rows, string name) =>
        rows.Find(name) ?? throw new InvalidOperationException($"Missing settings row '{name}'.");

    private static string Status(SpawnMenuSettingsPage page) =>
        page.Page.transform.Find("Status").GetComponent<TextMeshProUGUI>().text;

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

    private static void Capture(GameObject page, string path)
    {
        Canvas.ForceUpdateCanvases();
        var camera = new GameObject("Settings capture", typeof(Camera)).GetComponent<Camera>();
        var rect = (RectTransform)page.transform;
        var center = rect.TransformPoint(rect.rect.center);
        camera.transform.position = center + new Vector3(0f, 21f, -1000f);
        camera.orthographic = true;
        camera.orthographicSize = 535f;
        camera.nearClipPlane = 1f;
        camera.farClipPlane = 2000f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(45, 52, 59, 255);
        var target = new RenderTexture(1220, 1070, 24);
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        File.WriteAllBytes(path, image.EncodeToPNG());
        RenderTexture.active = null;
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(camera.gameObject);
        Object.DestroyImmediate(target);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
