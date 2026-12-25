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
using System.Text;

namespace GPhys.PhysNetwork
{
    public partial class PhysNetworking
    {
        private const string ObjectUpdateTag = "gphysobject:";

        private static bool IsNetworkMovementParameter(string name) =>
            name.Contains("BIG_AE_MOVE") || name.Contains("MoveX") || name.Contains("MoveY") || name.Contains("MoveZ");

        private static bool TryGetObjectUpdateMetadata(string[] parts, out string id, out string sender, out string data)
        {
            id = sender = data = null;
            if (!parts[^1].StartsWith(ObjectUpdateTag, StringComparison.Ordinal)) return false;
            var fields = parts[^1][ObjectUpdateTag.Length..].Split('|');
            if (fields.Length == 3 && IsLegacySpawnId(fields[0]) && fields[1].Length is > 0 and <= 128 && fields[2].Length <= 4096)
                (id, sender, data) = (fields[0], fields[1], fields[2]);
            return true;
        }

        private static string EncodeObservables(Dictionary<string, object> data)
        {
            if (data.Count == 0) return "";
            var text = new StringBuilder();
            foreach (var entry in data)
            {
                if (entry.Value is not (bool or string or byte[])) continue;
                if (text.Length != 0) text.Append(',');
                text.Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(entry.Key))).Append('.');
                if (entry.Value is bool flag) text.Append(flag ? 't' : 'f');
                else if (entry.Value is byte[] bytes) text.Append('b').Append(Convert.ToBase64String(bytes));
                else text.Append('s').Append(Convert.ToBase64String(Encoding.UTF8.GetBytes((string)entry.Value)));
            }
            return text.ToString();
        }

        private static Dictionary<string, object> DecodeObservables(string text)
        {
            var data = new Dictionary<string, object>();
            if (text.Length == 0) return data;
            foreach (string entry in text.Split(','))
            {
                var pair = entry.Split('.');
                if (pair.Length != 2 || pair[1].Length == 0) continue;
                string key = Encoding.UTF8.GetString(Convert.FromBase64String(pair[0]));
                string value = pair[1];
                switch (value[0])
                {
                    case 'b':
                        data[key] = Convert.FromBase64String(value[1..]);
                        break;
                    case 's':
                        data[key] = Encoding.UTF8.GetString(Convert.FromBase64String(value[1..]));
                        break;
                    case 't':
                    case 'f':
                        data[key] = value[0] == 't';
                        break;
                }
            }
            return data;
        }
    }
}
