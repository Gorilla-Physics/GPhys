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
using System.Text;
using UnityEngine;

namespace GPhys.Types.Choreo
{
    public sealed class SceneBank : ISceneLibrary, ISceneSoundResolver
    {
        readonly byte[] bytes;
        readonly Func<string, AudioClip> load;
        readonly Dictionary<(string, uint), int> offsets = new();
        readonly Dictionary<string, List<(string id, int offset)>> voices = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, ControllerValue[]> settings = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<(string, uint), ChoreoSceneAsset> scenes = new();
        public string Pack = "hl2";
        public bool Female;
        public int Count => offsets.Count;

        public SceneBank(byte[] data, Func<string, AudioClip> loader)
        {
            bytes = data;
            load = loader;
            using var r = new BinaryReader(new MemoryStream(bytes, false));
            int Block()
            {
                int offset = checked((int)r.BaseStream.Position);
                int n = r.ReadInt32();
                if (n < 0 || n > bytes.Length - r.BaseStream.Position) throw new InvalidDataException("Invalid scene bank block");
                r.BaseStream.Position += n;
                return offset;
            }
            if (r.ReadInt32() != 0x01425047) throw new InvalidDataException("Unknown scene bank version");
            for (string pack = r.ReadString(); pack.Length != 0; pack = r.ReadString())
                for (int i = r.ReadInt32(); i > 0; i--) offsets.Add((pack, r.ReadUInt32()), Block());
            for (int i = r.ReadInt32(); i > 0; i--)
            {
                string key = r.ReadString() + "/" + r.ReadString();
                var values = new ControllerValue[r.ReadInt32()];
                for (int j = 0; j < values.Length; j++)
                    values[j] = new ControllerValue { name = r.ReadString(), value = r.ReadSingle(), influence = r.ReadSingle() };
                settings[key] = values;
            }
            for (int i = r.ReadInt32(); i > 0; i--)
            {
                string id = r.ReadString();
                var keys = new string[r.ReadInt32()];
                for (int j = 0; j < keys.Length; j++) keys[j] = r.ReadString() + "/" + r.ReadString();
                int offset = Block();
                voices[id + "/"] = new() { (id, offset) };
                foreach (string key in keys)
                {
                    if (!voices.TryGetValue(key, out var list)) voices[key] = list = new();
                    list.Add((id, offset));
                }
            }
            if (r.BaseStream.Position != bytes.Length) throw new InvalidDataException("Trailing scene bank data");
        }

        byte[] Read(int offset) => bytes.AsSpan(offset + 4, BitConverter.ToInt32(bytes, offset)).ToArray();

        public static uint Hash(string path)
        {
            string s = path.Trim().Trim('"').Replace('/', '\\').TrimStart('\\').ToLowerInvariant();
            if (!s.StartsWith("scenes\\", StringComparison.Ordinal)) s = "scenes\\" + s;
            if (!s.EndsWith(".vcd", StringComparison.Ordinal)) s += ".vcd";
            uint crc = uint.MaxValue;
            foreach (byte b in Encoding.UTF8.GetBytes(s))
            {
                crc ^= b;
                for (int j = 0; j < 8; j++) crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320u);
            }
            return ~crc;
        }

        public ChoreoSceneAsset SubScene(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            uint hash = Hash(name);
            return Find(Pack, hash) ?? Find("hl2", hash) ?? Find("ep2", hash) ?? Find("episodic", hash);
        }

        public ChoreoSceneAsset Find(string pack, uint hash)
        {
            var key = (pack, hash);
            if (!offsets.TryGetValue(key, out int offset)) return null;
            if (!scenes.TryGetValue(key, out var asset) || !asset)
                scenes[key] = asset = ChoreoSceneAsset.FromBytes(Read(offset));
            return asset;
        }

        public ControllerValue[] Expression(string file, string setting) =>
            settings.TryGetValue(Path.GetFileNameWithoutExtension(file.Replace('\\','/')) + "/" + setting, out var v) ? v : null;

        public bool Resolve(string name, out AudioClip clip, out SentenceData sentence) => Resolve(name, Female, out clip, out sentence);
        public bool Resolve(string name, bool female, out AudioClip clip, out SentenceData sentence)
        {
            clip = null; sentence = null;
            if (!voices.TryGetValue(name + (female ? "/female" : "/male"), out var list) &&
                !voices.TryGetValue(name + "/", out list)) return false;
            var entry = list.Count == 1 ? list[0] : list[UnityEngine.Random.Range(0, list.Count)];
            clip = load(entry.id);
            if (!clip) return false;
            var block = Read(entry.offset);
            if (block.Length > 0) sentence = SentenceData.FromBytes(block);
            return true;
        }
    }
}
