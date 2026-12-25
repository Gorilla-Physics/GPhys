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
using GPhys.Abstracts;
using UnityEngine;

namespace GPhys.Types.Maps
{
    public sealed class MapItem
    {
        public string Title { get; }
        public Texture2D Icon
        {
            get => icon;
            set
            {
                if (ReferenceEquals(icon, value)) return;
                icon = value;
                MapManager.NotifyMapIconChange();
            }
        }
        public Type MapType { get; }
        public string Collection { get; }

        internal string SceneName { get; }
        internal Func<bool> Available { get; }
        internal string SourcePath { get; }
        internal string PreviewAsset => SceneName == null ? null : "map_preview_" + SceneName;
        private readonly Func<GMap> createMap;
        private Texture2D icon;

        public MapItem(string title, Type mapType, Texture2D icon = null, string collection = "Addons")
            : this(title, ValidateType(mapType), icon, collection, null, () => (GMap)Activator.CreateInstance(mapType))
        {
        }

        internal MapItem(string title, Type mapType, Texture2D icon, string collection, string sceneName, Func<GMap> create,
            Func<bool> available = null, string sourcePath = null)
        {
            if (string.IsNullOrWhiteSpace(title)) throw new ArgumentException("A map needs a title.", nameof(title));
            Title = title.Trim();
            this.icon = icon;
            MapType = mapType;
            Collection = string.IsNullOrWhiteSpace(collection) ? "Addons" : collection.Trim();
            SceneName = sceneName;
            createMap = create;
            Available = available;
            SourcePath = sourcePath;
        }

        private static Type ValidateType(Type mapType)
        {
            if (mapType == null || !typeof(GMap).IsAssignableFrom(mapType) || mapType.IsAbstract ||
                mapType.ContainsGenericParameters || mapType.GetConstructor(Type.EmptyTypes) == null)
                throw new ArgumentException("Register a concrete GMap class with a public parameterless constructor.", nameof(mapType));
            return mapType;
        }

        internal GMap CreateMap() => createMap();

        internal bool Matches(GMap current) => current != null &&
            (MapType != null ? current.GetType() == MapType : SceneName == current.RoomSceneNameTrimmed);
    }
}
