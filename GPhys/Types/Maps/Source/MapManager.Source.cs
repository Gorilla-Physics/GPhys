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
using GPhys.Types.Maps.Source;

namespace GPhys.Types.Maps
{
    public partial class MapManager
    {
        internal static bool OpenSourceTransition(SourceRoom next)
        {
            var manager = Instance;
            if (manager == null || !manager.CanChangeMap) return false;
            manager.ChangeMap(next);
            return true;
        }

        internal static void RegisterSourceMaps(SteamSourceMaps.Entry[] maps)
        {
            bool changed = false;
            foreach (var entry in maps)
            {
                if (mapItems.Exists(item => string.Equals(item.SourcePath, entry.Path, StringComparison.OrdinalIgnoreCase))) continue;
                mapItems.Add(new MapItem(Path.GetFileNameWithoutExtension(entry.Path), null, null, "Source / " + entry.Game,
                    entry.Scene, () => new SourceRoom(entry, maps), entry.IsAvailable, entry.Path));
                changed = true;
            }
            if (changed) CatalogVersion++;
        }
    }
}
