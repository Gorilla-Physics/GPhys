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
using System.IO;
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps
{
    public partial class MapManager
    {
        private static readonly List<MapItem> mapItems = BuiltInMapCatalog.Create();
        public static IReadOnlyList<MapItem> Maps { get; } = mapItems.AsReadOnly();
        public static Dictionary<string, Type> _gmapLookup = new(StringComparer.OrdinalIgnoreCase);
        internal static int CatalogVersion { get; private set; }
        internal static void NotifyMapIconChange() => CatalogVersion++;

        internal static void LoadBuiltInIcons(AssetBundle assets)
        {
            if (assets == null) return;
            foreach (var item in mapItems)
            {
                if (item.SceneName == GameModes.CaptureTheFlagArena.SceneId && item.Icon == null)
                    item.Icon = assets.LoadAsset<Texture2D>("Assets/BundledAssets/GPhys/Icons/spawn/materials/icon16/flag_blue.png");
                else if (item.Icon == null && item.PreviewAsset != null)
                    item.Icon = assets.LoadAsset<Texture2D>("Assets/BundledAssets/GPhys/Icons/Maps/" + item.PreviewAsset + ".jpg");
            }
        }

        public static void RegisterMap<T>() where T : GMap, new() =>
            RegisterMap<T>(new T().RoomDisplayName);

        public static void RegisterMap<T>(string title, Texture2D icon = null, string collection = "Addons") where T : GMap, new() =>
            RegisterMap(new MapItem(title, typeof(T), icon, collection));

        public static void RegisterMap(MapItem item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            var map = item.CreateMap();
            string path = map.RoomSceneName;
            string scene = map.RoomSceneNameTrimmed;
            if (!string.IsNullOrEmpty(path)) _gmapLookup[path] = item.MapType;
            if (!string.IsNullOrEmpty(scene)) _gmapLookup[scene] = item.MapType;
            int existing = mapItems.FindIndex(entry => entry.MapType == item.MapType);
            if (existing >= 0) mapItems[existing] = item;
            else mapItems.Add(item);
            CatalogVersion++;
        }

        private static MapItem FindMap(string name)
        {
            _gmapLookup.TryGetValue(name, out var registeredType);
            string scene = Path.GetFileNameWithoutExtension(name);
            if (Path.GetExtension(name).Equals(".bsp", StringComparison.OrdinalIgnoreCase))
                return mapItems.Find(item => string.Equals(item.SourcePath, name, StringComparison.OrdinalIgnoreCase)) ??
                    mapItems.Find(item => item.Available != null && string.Equals(item.Title, scene, StringComparison.OrdinalIgnoreCase));
            return mapItems.Find(item => (registeredType != null && item.MapType == registeredType) ||
                string.Equals(item.MapType?.FullName, name, StringComparison.Ordinal) ||
                string.Equals(item.SceneName, scene, StringComparison.OrdinalIgnoreCase));
        }

        internal bool CanChangeMap => !_changingMap && !LoadingRoom.IsPresenting;

        internal static bool IsAvailable(MapItem item) =>
            item.Available?.Invoke() ?? (item.SceneName == null || Application.CanStreamedLevelBeLoaded(item.SceneName));

        public static bool TryOpenMap(MapItem item)
        {
            var manager = Instance;
            if (item == null || manager == null || !manager.CanChangeMap || !IsAvailable(item)) return false;

            try
            {
                if (item.Matches(manager.CurrentMap)) return false;
                manager.ChangeMap(item.CreateMap());
                return true;
            }
            catch (Exception ex)
            {
                Log.Error($"[MapManager] Could not open map '{item.Title}': {ex}");
                return false;
            }
        }
    }
}
