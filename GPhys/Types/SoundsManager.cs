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
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace GPhys.Types
{
    public class SoundsManager : Singleton<SoundsManager>
    {
        [Serializable]
        public class SoundscriptEntry
        {
            public string Name;
            public string Channel = "CHAN_AUTO";
            public ValueOrRange<float> Volume = new ValueOrRange<float>(1.0f);
            public ValueOrRange<int> Pitch = new ValueOrRange<int>(100);
            public string SoundLevel = "SNDLVL_NORM";
            public List<string> Waves = new List<string>();
            public bool IsRandomWave = false;
            public List<OperatorStack> OperatorStacks = new List<OperatorStack>();
            public int SoundEntryVersion = 1;
            public float? Attenuation = null;
            public bool PlayToOwnerOnly = false;
            public int DelayMsec = 0;
        }

        [Serializable]
        public class OperatorStack
        {
            public string Name;
            public Dictionary<string, string> Properties = new Dictionary<string, string>();
        }

        [Serializable]
        public struct ValueOrRange<T>
        {
            public T Min;
            public T Max;
            public bool IsRange;

            public ValueOrRange(T value)
            {
                Min = value;
                Max = value;
                IsRange = false;
            }

            public ValueOrRange(T min, T max)
            {
                Min = min;
                Max = max;
                IsRange = true;
            }

            public T GetRandom(System.Random rng)
            {
                if (!IsRange) return Min;
                if (typeof(T) == typeof(float))
                    return (T)(object)(float)(Convert.ToSingle(Min) + rng.NextDouble() * (Convert.ToSingle(Max) - Convert.ToSingle(Min)));
                if (typeof(T) == typeof(int))
                    return (T)(object)rng.Next(Convert.ToInt32(Min), Convert.ToInt32(Max) + 1);
                return Min;
            }
        }

        private readonly Dictionary<string, SoundscriptEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
        private readonly System.Random _rng = new();

        public IReadOnlyDictionary<string, SoundscriptEntry> Entries => _entries;

        public void LoadSoundscripts(string path)
        {
            if (!File.Exists(path))
            {
                Log.Warn($"Soundscript file not found: {path}");
                return;
            }

            string content;
            try
            {
                content = File.ReadAllText(path);
            }
            catch (Exception e)
            {
                Log.Error($"Failed to read soundscript file: {e.Message}");
                return;
            }

            try
            {
                var lexer = new SoundscriptLexer(content);
                var parser = new SoundscriptParser(lexer);
                var entries = parser.Parse();
                foreach (var entry in entries)
                    _entries[entry.Name] = entry;
                Log.Info($"Loaded {entries.Count} soundscript entries from {Path.GetFileName(path)}.");
            }
            catch (Exception e)
            {
                Log.Error($"Failed to parse soundscripts: {e.Message}");
            }
        }

        public void PlaySoundFromSource(string entryName, AudioSource source, float? volumeOverride = null, float? pitchOverride = null)
        {
            if (!_entries.TryGetValue(entryName, out var entry))
            {
                Log.Warn($"Soundscript entry '{entryName}' not found.");
                return;
            }
            string wave = entry.IsRandomWave
                ? entry.Waves[_rng.Next(entry.Waves.Count)]
                : entry.Waves.Count > 0 ? entry.Waves[0] : null;
            if (string.IsNullOrEmpty(wave))
            {
                Log.Warn($"No wave defined for soundscript entry '{entryName}'.");
                return;
            }
            string cleanWave = Regex.Replace(wave, @"^[\*\#@\>\<\^\)\$\!\?\&\~\`\+\%\(\)]*", "");
            var clip = Usings.PrecacheAsset<AudioClip>(cleanWave);
            if (clip == null)
            {
                Log.Warn($"AudioClip '{cleanWave}' not found in bundle for soundscript '{entryName}'.");
                return;
            }
            source.clip = clip;
            source.volume = volumeOverride ?? entry.Volume.GetRandom(_rng);
            source.pitch = (pitchOverride ?? entry.Pitch.GetRandom(_rng)) / 100f;
            source.Play();
        }

        public void PlayGameSound(string entryName, Vector3 position, float? volumeOverride = null, float? pitchOverride = null)
        {
            if (!_entries.TryGetValue(entryName, out var entry))
            {
                Log.Warn($"Soundscript entry '{entryName}' not found.");
                return;
            }

            string wave = entry.IsRandomWave
                ? entry.Waves[_rng.Next(entry.Waves.Count)]
                : entry.Waves.Count > 0 ? entry.Waves[0] : null;

            if (string.IsNullOrEmpty(wave))
            {
                Log.Warn($"No wave defined for soundscript entry '{entryName}'.");
                return;
            }

            string cleanWave = Regex.Replace(wave, @"^[\*\#@\>\<\^\)\$\!\?\&\~\`\+\%\(\)]*", "");

            var clip = Usings.PrecacheAsset<AudioClip>(cleanWave);
            if (clip == null)
            {
                Log.Warn($"AudioClip '{cleanWave}' not found in bundle for soundscript '{entryName}'.");
                return;
            }

            var go = new GameObject($"Sound_{entryName}");
            var source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = volumeOverride ?? entry.Volume.GetRandom(_rng);
            source.pitch = (pitchOverride ?? entry.Pitch.GetRandom(_rng)) / 100f;
            source.spatialBlend = 1.0f;
            source.transform.position = position;
            source.Play();
            UnityEngine.Object.Destroy(go, clip.length + 0.5f);
        }

        #region Lexer & Parser

        private enum TokenType
        {
            Identifier,
            String,
            Number,
            LeftBrace,
            RightBrace,
            EOF
        }

        private struct Token
        {
            public TokenType Type;
            public string Value;
            public Token(TokenType type, string value) { Type = type; Value = value; }
        }

        private class SoundscriptLexer
        {
            private readonly string _src;
            private int _pos;

            public SoundscriptLexer(string src) => _src = src ?? "";

            public Token NextToken()
            {
                SkipWhitespaceAndComments();

                if (_pos >= _src.Length)
                    return new Token(TokenType.EOF, "");

                char c = _src[_pos];

                if (char.IsLetter(c) || c == '_' || c == '.')
                    return ReadIdentifier();

                if (char.IsDigit(c) || c == '-' || c == '+')
                    return ReadNumber();

                if (c == '"')
                    return ReadString();

                if (c == '{') { _pos++; return new Token(TokenType.LeftBrace, "{"); }
                if (c == '}') { _pos++; return new Token(TokenType.RightBrace, "}"); }

                _pos++;
                return NextToken();
            }

            private void SkipWhitespaceAndComments()
            {
                while (_pos < _src.Length)
                {
                    if (char.IsWhiteSpace(_src[_pos])) { _pos++; continue; }
                    if (_src[_pos] == '/' && _pos + 1 < _src.Length && _src[_pos + 1] == '/')
                    {
                        _pos += 2;
                        while (_pos < _src.Length && _src[_pos] != '\n') _pos++;
                        continue;
                    }
                    break;
                }
            }

            private Token ReadIdentifier()
            {
                int start = _pos;
                while (_pos < _src.Length && (char.IsLetterOrDigit(_src[_pos]) || _src[_pos] == '_' || _src[_pos] == '.' || _src[_pos] == '/'))
                    _pos++;
                return new Token(TokenType.Identifier, _src.Substring(start, _pos - start));
            }

            private Token ReadNumber()
            {
                int start = _pos;
                bool seenComma = false;
                while (_pos < _src.Length && (char.IsDigit(_src[_pos]) || _src[_pos] == '.' || _src[_pos] == ',' || _src[_pos] == '-'))
                {
                    if (_src[_pos] == ',') seenComma = true;
                    _pos++;
                }
                return new Token(TokenType.Number, _src.Substring(start, _pos - start));
            }

            private Token ReadString()
            {
                _pos++; // hop over the opening quote
                int start = _pos;
                while (_pos < _src.Length && _src[_pos] != '"')
                    _pos++;
                string value = _src.Substring(start, _pos - start);
                _pos++; // hop over the closing quote
                return new Token(TokenType.String, value);
            }
        }

        private class SoundscriptParser
        {
            private readonly SoundscriptLexer _lexer;
            private Token _cur;

            public SoundscriptParser(SoundscriptLexer lexer)
            {
                _lexer = lexer;
                _cur = _lexer.NextToken();
            }

            private bool IsWord => _cur.Type == TokenType.Identifier || _cur.Type == TokenType.String;

            private void EatWord()
            {
                if (!IsWord)
                    throw new Exception($"Expected a name, got {_cur.Type} ('{_cur.Value}')");
                _cur = _lexer.NextToken();
            }

            private void Eat(TokenType type)
            {
                if (_cur.Type != type)
                    throw new Exception($"Expected {type}, got {_cur.Type} ('{_cur.Value}')");
                _cur = _lexer.NextToken();
            }

            public List<SoundscriptEntry> Parse()
            {
                var list = new List<SoundscriptEntry>();
                while (_cur.Type != TokenType.EOF)
                {
                    if (_cur.Type == TokenType.Identifier || _cur.Type == TokenType.String)
                        list.Add(ParseEntry());
                    else
                        _cur = _lexer.NextToken();
                }
                return list;
            }

            private SoundscriptEntry ParseEntry()
            {
                var entry = new SoundscriptEntry();
                entry.Name = _cur.Value;
                EatWord();
                Eat(TokenType.LeftBrace);

                while (_cur.Type != TokenType.RightBrace && _cur.Type != TokenType.EOF)
                {
                    if (IsWord)
                    {
                        string key = _cur.Value.ToLowerInvariant();
                        EatWord();

                        switch (key)
                        {
                            case "channel":
                                entry.Channel = ReadValue();
                                break;
                            case "volume":
                                entry.Volume = ParseValueOrRange<float>();
                                break;
                            case "pitch":
                                entry.Pitch = ParseValueOrRange<int>();
                                break;
                            case "soundlevel":
                                entry.SoundLevel = ReadValue();
                                break;
                            case "wave":
                                entry.Waves.Add(ReadValue());
                                break;
                            case "rndwave":
                                Eat(TokenType.LeftBrace);
                                entry.IsRandomWave = true;
                                while (_cur.Type != TokenType.RightBrace && _cur.Type != TokenType.EOF)
                                {
                                    if (IsWord && _cur.Value.ToLowerInvariant() == "wave")
                                    {
                                        EatWord();
                                        entry.Waves.Add(ReadValue());
                                    }
                                    else
                                    {
                                        _cur = _lexer.NextToken();
                                    }
                                }
                                Eat(TokenType.RightBrace);
                                break;
                            case "soundentry_version":
                                entry.SoundEntryVersion = int.TryParse(ReadValue(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int version) ? version : 0;
                                break;
                            case "operator_stacks":
                                Eat(TokenType.LeftBrace);
                                while (_cur.Type != TokenType.RightBrace && _cur.Type != TokenType.EOF)
                                {
                                    var stack = new OperatorStack();
                                    stack.Name = _cur.Value;
                                    EatWord();
                                    Eat(TokenType.LeftBrace);
                                    while (_cur.Type != TokenType.RightBrace && _cur.Type != TokenType.EOF)
                                    {
                                        string prop = _cur.Value;
                                        EatWord();
                                        string val = ReadValue();
                                        stack.Properties[prop] = val;
                                    }
                                    Eat(TokenType.RightBrace);
                                    entry.OperatorStacks.Add(stack);
                                }
                                Eat(TokenType.RightBrace);
                                break;
                            case "attenuation":
                                entry.Attenuation = float.TryParse(ReadValue(), NumberStyles.Float, CultureInfo.InvariantCulture, out float att) ? att : 0f;
                                break;
                            case "play_to_owner_only":
                                entry.PlayToOwnerOnly = ReadValue() == "1";
                                break;
                            case "delay_msec":
                                entry.DelayMsec = int.TryParse(ReadValue(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int delay) ? delay : 0;
                                break;
                            default:
                                ReadValue();
                                break;
                        }
                    }
                    else
                    {
                        _cur = _lexer.NextToken();
                    }
                }
                Eat(TokenType.RightBrace);
                return entry;
            }

            private string ReadValue()
            {
                if (_cur.Type == TokenType.String || _cur.Type == TokenType.Number || _cur.Type == TokenType.Identifier)
                {
                    string val = _cur.Value;
                    _cur = _lexer.NextToken();
                    return val;
                }
                throw new Exception("Expected value");
            }

            private ValueOrRange<T> ParseValueOrRange<T>() where T : IConvertible
            {
                string[] parts = ReadValue().Split(',');
                float min = Number(parts[0]);
                float max = parts.Length > 1 ? Number(parts[1]) : min;
                T Convert(float v) => typeof(T) == typeof(int) ? (T)(object)Mathf.RoundToInt(v) : (T)(object)v;
                return parts.Length > 1 ? new ValueOrRange<T>(Convert(min), Convert(max)) : new ValueOrRange<T>(Convert(min));
            }

            private static float Number(string text)
            {
                text = text.Trim();
                switch (text.ToUpperInvariant())
                {
                    case "VOL_NORM": return 1f;
                    case "PITCH_NORM": return 100f;
                    case "PITCH_LOW": return 95f;
                    case "PITCH_HIGH": return 120f;
                }
                return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;
            }
        }

        #endregion Lexer & Parser
    }
}
