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
using GPhys.Abstracts;
using GPhys.Types;
using GPhys.Types.Maps;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GPhys
{
    public class Plugin
    {
        public static Plugin Instance { get; } = new();
        public string[] scenePaths;
    }
}

namespace GPhys.Abstracts
{
    public abstract class GMap
    {
        public virtual string RoomSceneName => RoomSceneNameTrimmed;
        public virtual string RoomSceneNameTrimmed => GetType().Name;
        public virtual string RoomDisplayName => GetType().Name;
        protected virtual Vector3 GetSpawnPosition(UnityEngine.SceneManagement.Scene scene) => default;
        protected virtual void OnRoomLoad() { }
        protected virtual void OnRoomUnload() { }
    }
}

namespace GPhys.Types.Maps
{
    public class TechDemoRoom : GMap { }
    public class GVatorRoom : GMap { }
    public class FirstImpression : GMap { }
    public class Uprising : GMap { }
    public class LoadingRoom { public static bool IsPresenting; }

    public partial class MapManager
    {
        public static MapManager Instance { get; } = new();
        public GMap CurrentMap { get; private set; }
        private bool _changingMap;
        private void ChangeMap(GMap next)
        {
            _changingMap = true;
            CurrentMap = next;
            _changingMap = false;
        }

        internal static MapItem FindForFixture(string name) => FindMap(name);
    }
}

namespace GPhys.Types.Maps.GunshipDemo { public class GunshipDemoRoom : GMap { } }
namespace GPhys.Types.Maps.GMCDemos.GMC2026
{
    public class GMC2026Room : GMap { }
    public class GMC2026Room1 : GMap { }
}
namespace GPhys.Types.Maps.Xen
{
    public class XenPart1 : GMap { }
    public class XenPart2 : GMap { }
    public class GonarchLair : GMap { }
    public class XenMines : GMap { }
    public class XenBreathingSpace : GMap { }
    public class XenLoper : GMap { }
    public class Factories : GMap { }
    public class XenInter : GMap { }
}

public sealed class MapCatalogFixtureAddon : GMap
{
    public override string RoomSceneName => "Assets/Fixture/example_map.unity";
    public override string RoomSceneNameTrimmed => "example_map";
}

public static class MapCatalogRegression
{
    private const string Prefab = "Assets/BundledAssets/GPhys/Prefabs/SpawnMenu_P.prefab";

    public static void Run()
    {
        try
        {
            string[] args = Environment.GetCommandLineArgs();
            string assets = args[Array.IndexOf(args, "-mapBundles") + 1];
            string captures = args[Array.IndexOf(args, "-mapCaptures") + 1];
            LoadMapIcons(captures);
            var scenes = AssetBundle.LoadFromFile(Path.Combine(assets, "camp_scenes"));
            var impression = AssetBundle.LoadFromFile(Path.Combine(assets, "firstimpression"));
            Require(scenes != null && impression != null, "The built-in scene bundles were unavailable.");
            GPhys.Plugin.Instance.scenePaths = scenes.GetAllScenePaths();
            Require(MapManager.Maps.Count >= 24, "The built-in catalog was incomplete.");
            foreach (string scenePath in GPhys.Plugin.Instance.scenePaths.Concat(impression.GetAllScenePaths()))
            {
                string scene = Path.GetFileNameWithoutExtension(scenePath);
                if (scene == "gpm_xen") continue;
                MapItem entry = MapManager.FindForFixture(scene);
                Require(entry != null && MapManager.IsAvailable(entry), $"No available catalog entry for '{scene}'.");
            }
            Require(MapManager.FindForFixture(typeof(TechDemoRoom).FullName)?.Title == "Tech Demo",
                "The built-in map did not resolve by class name.");
            Debug.Log("MAP_CATALOG_PASS installed scene coverage, availability, and class lookup");

            var edited = PrefabUtility.LoadPrefabContents(Prefab);
            var section = SpawnMenuMapPage.EnsurePrefabSection(edited.transform);
            SpawnMenuMapPage.SetTabIcon(section.Tab,
                AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/BundledAssets/GPhys/Icons/spawn/materials/icon16/map.png"));
            PrefabUtility.SaveAsPrefabAsset(edited, Prefab);
            PrefabUtility.UnloadPrefabContents(edited);
            var menu = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab));
            var canvas = menu.GetComponentInChildren<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            canvas.transform.localScale = Vector3.one;
            var body = canvas.transform.Find("BaseUI");
            foreach (Transform child in body)
                if (child.name is not ("MapsPage" or "PageSelect" or "UIBack")) child.gameObject.SetActive(false);
            foreach (Transform child in canvas.transform)
                if (child != body) child.gameObject.SetActive(false);

            var view = new SpawnMenuMapPage(menu.transform,
                MapManager.IsAvailable, item => Require(MapManager.TryOpenMap(item), "A map click did not start its transition."),
                () => { });
            view.SetVisible(true);
            view.Refresh(MapManager.Maps, MapManager.CatalogVersion, null, true);
            var grid = view.Page.transform.Find("MapScroll/Viewport/MapGrid");
            Require(view.Tab.name == "Maps" && grid.childCount == MapManager.Maps.Count, "SpawnMenu did not build its map cards.");
            var detail = view.Page.transform.Find("MapDetails");
            var select = grid.Find("Construct").GetComponent<Button>();
            var load = detail.Find("LoadMap").GetComponent<Button>();
            select.onClick.Invoke();
            Require(detail.Find("MapTitle").GetComponent<TextMeshProUGUI>().text == "Construct" &&
                MapManager.Instance.CurrentMap == null, "Selecting a map should preview it before loading.");
            Directory.CreateDirectory(captures);
            Capture(view.Page, Path.Combine(captures, "maps-catalog.png"));
            grid.Find("Xen").GetComponent<Button>().onClick.Invoke();
            Capture(view.Page, Path.Combine(captures, "maps-xen.png"));
            select.onClick.Invoke();
            load.onClick.Invoke();
            Require(MapManager.Instance.CurrentMap.RoomSceneNameTrimmed == "gp_construct", "The selected scene did not load.");

            var addonIcon = FindPreview(captures, MapManager.Maps[0]);
            MapManager.RegisterMap<MapCatalogFixtureAddon>("Example Addon Map", addonIcon, "Addons");
            var map = MapManager.FindForFixture("example_map");
            Require(map?.Icon == addonIcon && MapManager.FindForFixture(map.CreateMap().RoomSceneName) == map,
                "The addon icon and scene aliases were not registered.");
            view.Refresh(MapManager.Maps, MapManager.CatalogVersion, MapManager.Instance.CurrentMap, true);
            Require(grid.Find("Example Addon Map")?.GetComponent<Button>() != null, "Late registration did not add a card.");
            grid.Find("Example Addon Map").GetComponent<Button>().onClick.Invoke();
            var scroll = view.Page.transform.Find("MapScroll").GetComponent<ScrollRect>();
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0f;
            Canvas.ForceUpdateCanvases();
            Capture(view.Page, Path.Combine(captures, "maps-addon.png"));
            var replacementIcon = new Texture2D(2, 2);
            map.Icon = replacementIcon;
            view.Refresh(MapManager.Maps, MapManager.CatalogVersion, MapManager.Instance.CurrentMap, true);
            Require(grid.Find("Example Addon Map/Thumbnail").GetComponent<RawImage>().texture == replacementIcon,
                "Updating a registered addon icon did not refresh its card.");
            load.onClick.Invoke();
            Require(MapManager.Instance.CurrentMap is MapCatalogFixtureAddon, "An addon could not replace the active map.");
            LoadingRoom.IsPresenting = true;
            Require(!MapManager.TryOpenMap(MapManager.Maps[0]), "Loading guard allowed a second transition.");
            int count = MapManager.Maps.Count;
            MapManager.RegisterMap<MapCatalogFixtureAddon>("Updated Addon Title", addonIcon);
            Require(MapManager.Maps.Count == count && MapManager.FindForFixture("example_map").Title == "Updated Addon Title",
                "Registering the same addon type created a duplicate.");
            Debug.Log("MAP_CATALOG_PASS prefab, preview, click-to-load, switching, late addon registration, and duplicate handling");
            File.WriteAllText("map-test-result.txt", "PASS");
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            File.WriteAllText("map-test-result.txt", $"FAIL {ex}");
            EditorApplication.Exit(1);
        }
    }

    private static void LoadMapIcons(string captures)
    {
        const string iconFolder = "Assets/BundledAssets/GPhys/Icons/Maps";
        var icons = AssetDatabase.IsValidFolder(iconFolder)
            ? AssetDatabase.FindAssets("t:Texture2D", new[] { iconFolder }).Select(AssetDatabase.GUIDToAssetPath).ToArray()
            : Array.Empty<string>();
        if (icons.Length == 0)
        {
            foreach (var item in MapManager.Maps) item.Icon = FindPreview(captures, item);
            return;
        }

        const string output = "MapPreviews";
        Directory.CreateDirectory(output);
        var build = new AssetBundleBuild { assetBundleName = "map-previews", assetNames = icons };
        Require(BuildPipeline.BuildAssetBundles(output, new[] { build }, BuildAssetBundleOptions.ChunkBasedCompression,
            EditorUserBuildSettings.activeBuildTarget) != null, "The map icons could not be bundled.");
        var bundle = AssetBundle.LoadFromFile(Path.Combine(output, build.assetBundleName));
        Require(bundle != null, "The map icon bundle could not be opened.");
        MapManager.LoadBuiltInIcons(bundle);
        Require(MapManager.Maps.All(item => item.Icon != null), "The runtime map icon loader missed a bundled preview.");
        bundle.Unload(false);
        Debug.Log("MAP_CATALOG_PASS all built-in thumbnails loaded from an actual AssetBundle");
    }

    private static Texture2D FindPreview(string captures, MapItem item)
    {
        if (item.PreviewAsset == null) return null;
        string source = Path.Combine(captures, "MapIcons", item.PreviewAsset + ".jpg");
        if (!File.Exists(source)) return null;
        var texture = new Texture2D(2, 2);
        texture.LoadImage(File.ReadAllBytes(source));
        return texture;
    }

    private static void Capture(GameObject page, string path)
    {
        Canvas.ForceUpdateCanvases();
        var camera = new GameObject("Maps capture", typeof(Camera)).GetComponent<Camera>();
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
