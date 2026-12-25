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
using System.IO;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Maps.GoldSrc
{
    internal static class MapKeyValues
    {
        internal static List<string> Tokenize(string text)
        {
            var tokens = new List<string>();
            for (int i = 0; i < text.Length;)
            {
                char c = text[i++];
                if (char.IsWhiteSpace(c) || c == '\0') continue;
                if (c == '/' && i < text.Length && text[i] == '/')
                {
                    while (i < text.Length && text[i] != '\n') i++;
                }
                else if (c == '"')
                {
                    var token = new StringBuilder();
                    while (i < text.Length && text[i] != '"')
                    {
                        char value = text[i++];
                        if (value == '\\' && i < text.Length && text[i] is '"' or '\\') value = text[i++];
                        token.Append(value);
                    }
                    if (i < text.Length) i++;
                    tokens.Add(token.ToString());
                }
                else if (c is '{' or '}') tokens.Add(c.ToString());
                else
                {
                    int start = i - 1;
                    while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] is not ('{' or '}' or '\0')) i++;
                    tokens.Add(text.Substring(start, i - start));
                }
            }
            return tokens;
        }
    }

    internal sealed class MapEntity : Dictionary<string, string>
    {
        internal MapEntity() : base(StringComparer.OrdinalIgnoreCase) { }
        internal string Get(string key) => TryGetValue(key, out var value) ? value : string.Empty;
        internal string ClassName
        {
            get
            {
                string name = Get("classname").ToLowerInvariant();
                return name switch
                {
                    "monstermaker" => "monster_maker",
                    "env_lightning" => "env_beam",
                    "world_items" when Get("type") == "44" => "item_battery",
                    "world_items" when Get("type") == "45" => "item_suit",
                    _ => name
                };
            }
        }
        internal bool TryGetOrigin(out Vector3 origin) => TryReadVector(Get("origin"), out origin);
        internal bool TryGetVector(string key, out Vector3 value) => TryReadVector(Get(key), out value);
        internal float Number(string key, float fallback = 0f) => TryFloat(Get(key), out float value) ? value : fallback;
        internal bool HasFlag(int flag) => ((int)Number("spawnflags") & flag) != 0;

        internal bool TryGetBrushRotation(out Quaternion rotation)
        {
            if (!TryGetVector("angles", out var angles))
            {
                if (!TryFloat(Get("angle"), out float yaw) || yaw is -1f or -2f)
                {
                    rotation = Quaternion.identity;
                    return false;
                }
                angles = new Vector3(0f, yaw, 0f);
            }
            rotation = Quaternion.AngleAxis(-angles.y, Vector3.up) *
                Quaternion.AngleAxis(-angles.x, Vector3.forward) * Quaternion.AngleAxis(-angles.z, Vector3.right);
            return true;
        }

        internal Vector3 BrushAxis(int rollFlag = 64, int pitchFlag = 128) =>
            HasFlag(rollFlag) ? Vector3.right : HasFlag(pitchFlag) ? Vector3.forward : Vector3.up;

        internal Quaternion Rotation
        {
            get
            {
                if (TryReadVector(Get("angles"), out var angles))
                {
                    TryGetBrushRotation(out var rotation);
                    return rotation * Quaternion.AngleAxis(90f, Vector3.up);
                }
                return TryFloat(Get("angle"), out float yaw)
                    ? Quaternion.Euler(yaw == -1f ? -90f : yaw == -2f ? 90f : 0f, yaw < 0f ? 90f : 90f - yaw, 0f)
                    : Quaternion.Euler(0f, 90f, 0f);
            }
        }

        internal static List<MapEntity> Read(string text)
        {
            var tokens = MapKeyValues.Tokenize(text);
            var entities = new List<MapEntity>();
            for (int i = 0; i < tokens.Count;)
            {
                if (tokens[i++] != "{") throw new InvalidDataException("Invalid BSP entity block.");
                var entity = new MapEntity();
                while (i < tokens.Count && tokens[i] != "}")
                {
                    if (i + 1 >= tokens.Count) throw new InvalidDataException("Truncated BSP entity.");
                    entity[tokens[i]] = tokens[i + 1];
                    i += 2;
                }
                if (i == tokens.Count) throw new InvalidDataException("Unclosed BSP entity block.");
                i++;
                entities.Add(entity);
            }
            return entities;
        }

        private static bool TryReadVector(string value, out Vector3 result)
        {
            result = default;
            var parts = value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3 || !TryFloat(parts[0], out float x) || !TryFloat(parts[1], out float y) ||
                !TryFloat(parts[2], out float z)) return false;
            result = new Vector3(x, y, z);
            return true;
        }

        private static bool TryFloat(string value, out float number) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) && float.IsFinite(number);
    }
}
