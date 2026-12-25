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
using GPhys.Types.Maps.GoldSrc;
using UnityEngine;

namespace GPhys.Types.Maps.Source
{
    internal sealed partial class SourceContent
    {
        private Dictionary<string, SoundScript> soundScripts;
        private SourceSoundscapes soundscapes;
        internal SourceSoundscapes Soundscapes(string map) => soundscapes ??= new SourceSoundscapes(Read, map);
        private SourceScene.Image sceneImage;

        internal SourceScene Scene(string name)
        {
            var baked = Choreo.ChoreoAssets.Bank?.SubScene(name);
            if (baked) return SourceScene.FromBank(baked.scene, name);
            sceneImage ??= new SourceScene.Image(Read("scenes/scenes.image"));
            return sceneImage.Find(name);
        }

        internal IEnumerable<string> SoundFiles(string name)
        {
            if (IsSoundFile(name)) return new[] { name };
            return Array.ConvertAll(Script(name)?.Waves ?? Array.Empty<string>(), wave => wave.TrimStart(SoundChars));
        }

        // public/soundchars.h. all of these can sit in front of a file name, '#' is the "leave my music alone" one.
        internal static readonly char[] SoundChars = { '*', '?', '!', '#', '>', '<', '^', '@', ')', '}' };

        internal static bool IsSoundFile(string name) =>
            name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase);

        internal sealed class SoundScript
        {
            internal string[] Waves;
            internal Vector2 Volume = Vector2.one, Pitch = Vector2.one * 100f, Level = Vector2.one * 75f;
        }

        internal SoundScript Script(string name)
        {
            if (string.IsNullOrEmpty(name) || IsSoundFile(name)) return null;
            soundScripts ??= ReadSoundScripts();
            return soundScripts.GetValueOrDefault(name);
        }

        private Dictionary<string, SoundScript> ReadSoundScripts()
        {
            var result = new Dictionary<string, SoundScript>(StringComparer.OrdinalIgnoreCase);
            if (Read("scripts/game_sounds_manifest.txt") is not byte[] manifest) return result;
            var entries = MapKeyValues.Tokenize(Encoding.UTF8.GetString(manifest));
            for (int i = 0; i + 1 < entries.Count; i++)
            {
                if (entries[i] is not ("precache_file" or "preload_file" or "declare_file") ||
                    Read(entries[++i]) is not byte[] file) continue;
                var tokens = MapKeyValues.Tokenize(Encoding.UTF8.GetString(file).TrimStart('\uFEFF'));
                for (int j = 0; j + 1 < tokens.Count; j++)
                {
                    if (tokens[j + 1] != "{") continue;
                    string key = tokens[j];
                    int depth = 1;
                    var waves = new List<string>();
                    var script = new SoundScript();
                    for (j += 2; j < tokens.Count && depth > 0; j++)
                    {
                        if (tokens[j] == "{") depth++;
                        else if (tokens[j] == "}") depth--;
                        else if (j + 1 < tokens.Count)
                            switch (tokens[j].ToLowerInvariant())
                            {
                                case "wave": waves.Add(tokens[++j].Replace('\\', '/')); break;
                                case "volume": script.Volume = SourceSoundscapes.Range(tokens[++j], "VOL_NORM", 1f); break;
                                case "pitch":
                                    script.Pitch = tokens[++j].ToUpperInvariant() switch
                                    {
                                        "PITCH_LOW" => Vector2.one * 95f, "PITCH_HIGH" => Vector2.one * 120f,
                                        _ => SourceSoundscapes.Range(tokens[j], "PITCH_NORM", 100f)
                                    };
                                    break;
                                case "soundlevel": script.Level = SourceSoundscapes.SoundLevel(tokens[++j]); break;
                            }
                    }
                    script.Waves = waves.ToArray();
                    if (waves.Count != 0) result.TryAdd(key, script);
                    j--;
                }
            }
            return result;
        }
    }
}
