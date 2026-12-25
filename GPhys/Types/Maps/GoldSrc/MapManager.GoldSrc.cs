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
using GPhys.Types.Maps.GoldSrc;

namespace GPhys.Types.Maps
{
    public partial class MapManager
    {
        internal static bool OpenGoldSrcTransition(GoldSrcRoom room)
        {
            var manager = Instance;
            if (manager == null || !manager.CanChangeMap || manager.CurrentMap?.RoomSceneName == room.RoomSceneName) return false;
            manager.ChangeMap(room);
            return true;
        }
        internal static void RegisterSteamMaps(SteamGoldSrcMaps install)
        {
            if (install == null) return;
            bool changed = false;
            foreach (string path in install.Maps)
            {
                string title = Path.GetFileNameWithoutExtension(path);
                string scene = install.SceneName(path);
                if (mapItems.Exists(item => string.Equals(item.SceneName, scene, StringComparison.OrdinalIgnoreCase))) continue;
                mapItems.Add(new MapItem(title, null, null, install.Collection(path), scene,
                    () => new GoldSrcRoom(path, install), () => File.Exists(path), path));
                changed = true;
            }
            if (changed) CatalogVersion++;
        }
    }
}
