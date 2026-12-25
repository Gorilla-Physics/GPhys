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

namespace GPhys.Types.Maps.Source
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using GPhys.Types.Maps.GoldSrc;
    using UnityEngine;

    internal sealed class SourceSoundscapes
    {
        private readonly Dictionary<string, Block> scripts = new(StringComparer.OrdinalIgnoreCase);

        // client/c_soundscape.cpp:268-349, manifest plus the map script.
        internal SourceSoundscapes(Func<string, byte[]> read, string map)
        {
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var root in Parse(read("scripts/soundscapes_manifest.txt")))
                foreach (var file in root.Children)
                    if (file.Key == "file") Load(file.Value);
            if (!string.IsNullOrEmpty(map)) Load("scripts/soundscapes_" + map + ".txt");

            void Load(string name)
            {
                if (!files.Add(name)) return;
                foreach (var block in Parse(read(name))) scripts[block.Key] = block;
            }
        }

        private sealed class Block
        {
            internal string Key, Value;
            internal readonly List<Block> Children = new();
            internal string Get(string key, string fallback = "") => Children.Find(item => item.Key == key)?.Value ?? fallback;
        }

        private static List<Block> Parse(byte[] bytes)
        {
            var root = new Block();
            if (bytes == null) return root.Children;
            var tokens = MapKeyValues.Tokenize(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
            var stack = new Stack<Block>();
            var parent = root;
            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i] == "}")
                {
                    if (stack.Count > 0) parent = stack.Pop();
                    continue;
                }
                if (i + 1 >= tokens.Count) break;
                var block = new Block { Key = tokens[i].ToLowerInvariant(), Value = tokens[++i] };
                parent.Children.Add(block);
                if (block.Value != "{") continue;
                stack.Push(parent);
                parent = block;
            }
            return root.Children;
        }

        internal sealed class Mix
        {
            internal int? Room, Player;
            internal float DspVolume = 1;
            internal readonly List<Layer> Layers = new();
        }

        internal sealed class Layer
        {
            internal string[] Waves;
            internal bool Random, AroundListener;
            internal int Position;
            internal float Gain, Next;
            internal Vector2 Volume, Pitch, Level, Time;
        }

        internal static float Roll(Vector2 range) =>
            range.x == range.y ? range.x : Mathf.Lerp(range.x, range.y, UnityEngine.Random.value);

        private static float Number(string text) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture,
            out float value) && float.IsFinite(value) ? value : 0;

        private static Vector2 Range(string text)
        {
            int comma = text.IndexOf(',');
            return comma < 0 ? Vector2.one * Number(text) :
                new Vector2(Number(text.Substring(0, comma)), Number(text.Substring(comma + 1)));
        }

        // public/soundflags.h:105 and client/c_soundscape.cpp:749,923.
        internal static Vector2 SoundLevel(string level)
        {
            level = level.ToLowerInvariant();
            if (!level.StartsWith("sndlvl_")) return Range(level);
            string db = level.Substring(7);
            return Vector2.one * (db.EndsWith("db") ? Number(db.Substring(0, db.Length - 2)) :
                db switch { "none" => 0, "idle" => 60, "static" => 66, "talking" => 80, "gunfire" => 140, _ => 75 });
        }

        internal static Vector2 Range(string text, string word, float value) =>
            text.Equals(word, StringComparison.OrdinalIgnoreCase) ? Vector2.one * value : Range(text);

        private static Vector2 SoundLevel(Block block)
        {
            string level = block.Get("soundlevel");
            if (level.Length != 0) return SoundLevel(level);
            var attenuation = Range(block.Get("attenuation", "0.8"));
            static int Db(float a) => a == 0 ? 0 : (int)(50 + 20 / a);
            return new Vector2(Db(attenuation.x), Db(attenuation.y));
        }

        internal Mix Resolve(string name)
        {
            if (!scripts.TryGetValue(name, out var root)) return null;
            var mix = new Mix();
            Expand(root, mix, 0, 1, 0, -1, -1);
            return mix;
        }

        // client/c_soundscape.cpp:628-719,722-805,904-1019,1024-1092.
        private void Expand(Block root, Mix mix, int depth, float gain, int offset, int position, int ambient)
        {
            foreach (var block in root.Children)
            {
                if (depth == 0)
                {
                    if (block.Key == "dsp") mix.Room = (int)Number(block.Value);
                    if (block.Key == "dsp_player") mix.Player = (int)Number(block.Value);
                    if (block.Key == "dsp_volume") mix.DspVolume = Number(block.Value);
                }
                if (block.Key == "playsoundscape")
                {
                    if (depth >= 8 || !scripts.TryGetValue(block.Get("name"), out var child)) continue;
                    int pos = position, amb = ambient;
                    foreach (var arg in block.Children)
                    {
                        if (arg.Key == "positionoverride" && position < 0) pos = amb = offset + (int)Number(arg.Value);
                        if (arg.Key == "ambientpositionoverride" && ambient < 0) amb = offset + (int)Number(arg.Value);
                    }
                    Expand(child, mix, depth + 1, gain * Roll(Range(block.Get("volume", "1"))),
                        offset + (int)Number(block.Get("position")), pos, amb);
                    continue;
                }
                if (block.Key is not ("playlooping" or "playrandom")) continue;
                bool random = block.Key == "playrandom";
                var waves = new List<string>();
                if (random)
                {
                    foreach (var group in block.Children)
                        if (group.Key == "rndwave")
                            foreach (var wave in group.Children)
                                if (wave.Key == "wave") waves.Add(wave.Value);
                }
                else if (block.Get("wave").Length != 0) waves.Add(block.Get("wave"));
                if (waves.Count == 0) continue;
                string at = block.Get("position");
                bool around = random && at.Equals("random", StringComparison.OrdinalIgnoreCase);
                int slot = at.Length == 0 || around ? -1 : offset + (int)Number(at);
                mix.Layers.Add(new Layer
                {
                    Waves = waves.ToArray(), Gain = gain, Random = random, AroundListener = around,
                    Position = slot < 0 ? ambient : position >= 0 ? position : slot,
                    Volume = Range(block.Get("volume")), Time = Range(block.Get("time")),
                    Pitch = Range(block.Get("pitch", "100")), Level = SoundLevel(block)
                });
            }
        }
    }
}
