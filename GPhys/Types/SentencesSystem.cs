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
using UnityEngine;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using Random = UnityEngine.Random;

namespace GPhys.Types
{
    /// <summary>
    /// Manages HL1-style sentences.txt system for dynamic audio playback with pitch modification
    /// </summary>
    public class SentencesSystem : Singleton<SentencesSystem>
    {
        [Serializable]
        public class SentenceEntry
        {
            public string name;
            public string folder;
            public List<SentenceWord> words = new List<SentenceWord>();
        }

        [Serializable]
        public class SentenceWord
        {
            public string audioFile;
            public int pitch = 100; // 100 = normal pitch
            public float volume = 1.0f;
            public float timeOffset = 0.0f;
            public bool isModifier = false;
            public string modifierType; // "p", "v", "t", etc.
        }

        private Dictionary<string, SentenceEntry> sentences = new Dictionary<string, SentenceEntry>();
        public Dictionary<string, AudioClip> loadedClips = new Dictionary<string, AudioClip>();

        public static SentencesSystem CreateInstance()
        {
            var obj = new GameObject("SentencesSystem");
            var instance = obj.AddComponent<SentencesSystem>();
            DontDestroyOnLoad(obj);
            return instance;
        }

        public void LoadSentences(string path)
        {
            string content;
            try
            {
                content = File.ReadAllText(path);
            }
            catch (Exception e)
            {
                Log.Error($"Failed to read sentences file: {e.Message}");
                return;
            }

            try
            {
                var lexer = new SentenceLexer(content);
                var parser = new SentenceParser(lexer);
                sentences = parser.Parse();
                LoadHGruntSentences(content);
            }
            catch (Exception e)
            {
                Log.Error($"Failed to parse sentences: {e.Message}");
            }
        }

        public void PlaySentence(string sentenceName, AudioSource source)
        {
            if (!sentences.ContainsKey(sentenceName))
            {
                Log.Warn($"Sentence '{sentenceName}' not found");
                return;
            }
            if (source == null)
            {
                Log.Warn("AudioSource is null");
                return;
            }

            speaking.Add(source);
            StartCoroutine(PlaySentenceCoroutine(sentences[sentenceName], sentences[sentenceName].folder, (s, t, e, v) =>
            {
                if (!source) return;
                source.pitch = t / 100.0f;
                source.volume = e;
                source.clip = v;
                source.Play();
            }, () => speaking.Remove(source)));
        }

        private readonly HashSet<AudioSource> speaking = new HashSet<AudioSource>();
        private readonly HashSet<string> missingClips = new HashSet<string>();
        private const string Hl2RadioAudio = "assets/bundledassets/gphys/audio/hl2radio/";

        public bool IsSpeaking(AudioSource source) => source && speaking.Contains(source);

        public void PlaySentence(string sentenceName, Action<SentenceEntry, float, float, AudioClip> onPlay)
        {
            if (!sentences.ContainsKey(sentenceName))
            {
                Log.Warn($"Sentence '{sentenceName}' not found");
                return;
            }
            StartCoroutine(PlaySentenceCoroutine(sentences[sentenceName], sentences[sentenceName].folder, onPlay, null));
        }

        public bool PlayRandomSentence(string groupPrefix, AudioSource source, int maxVariants = 24)
        {
            if (source == null || speaking.Contains(source)) return false;
            string name = PickVariant(groupPrefix, maxVariants);
            if (name == null) return false;
            PlaySentence(name, source);
            return true;
        }

        private string PickVariant(string groupPrefix, int maxVariants = 64)
        {
            List<string> variants = null;
            for (int i = 0; i < maxVariants; i++)
            {
                string name = groupPrefix + i;
                if (!sentences.ContainsKey(name)) continue;
                (variants ??= new List<string>()).Add(name);
            }
            return variants == null ? null : variants[Random.Range(0, variants.Count)];
        }

        // HL2 sentences name a voice folder ("npc/metropolice/vo/") and nested V_ groups inherit the caller's folder.
        private AudioClip ResolveSentenceClip(string word, string folder)
        {
            string key = word.Contains("/") ? Hl2RadioAudio + word.ToLowerInvariant().Replace('/', '_') + ".wav"
                : folder != null ? Hl2RadioAudio + (folder + word).ToLowerInvariant().Replace('/', '_') + ".wav"
                : word;
            if (loadedClips.TryGetValue(key, out var clip) && clip) return clip;
            if (missingClips.Contains(key)) return null;
            clip = Plugin.Instance.LoadAsset<AudioClip>(key);
            if (clip) loadedClips[key] = clip;
            else
            {
                missingClips.Add(key);
                Log.Warn($"Audio clip '{key}' not found in asset bundle");
            }
            return clip;
        }

        private System.Collections.IEnumerator PlaySentenceCoroutine(SentenceEntry sentence, string folder, Action<SentenceEntry, float, float, AudioClip> onPlay, Action onDone)
        {
            try
            {
                foreach (var step in PlaySentenceSteps(sentence, folder, onPlay, 0)) yield return step;
            }
            finally
            {
                onDone?.Invoke();
            }
        }

        private IEnumerable PlaySentenceSteps(SentenceEntry sentence, string folder, Action<SentenceEntry, float, float, AudioClip> onPlay, int depth)
        {
            int currentPitch = 100;
            float currentVolume = 1.0f;
            folder = sentence.folder ?? folder;

            foreach (var word in sentence.words)
            {
                if (word.isModifier)
                {
                    ApplyModifier(word, ref currentPitch, ref currentVolume);
                    continue;
                }
                if (string.IsNullOrEmpty(word.audioFile))
                    continue;

                if (!sentences.TryGetValue(word.audioFile, out var nestedSentence) && word.audioFile.StartsWith("V_", StringComparison.Ordinal))
                {
                    string variant = PickVariant(word.audioFile);
                    if (variant == null) continue; // engine-filled map/global words (V_G1_...) have no recording
                    nestedSentence = sentences[variant];
                }
                if (nestedSentence != null)
                {
                    if (depth < 4)
                        foreach (var step in PlaySentenceSteps(nestedSentence, folder, onPlay, depth + 1)) yield return step;
                    continue;
                }

                var clip = ResolveSentenceClip(word.audioFile, folder);
                if (clip == null)
                    continue;
                onPlay?.Invoke(sentence, currentPitch, currentVolume, clip);
                yield return new WaitForSeconds(clip.length * 100f / Mathf.Max(25, currentPitch) + word.timeOffset);
            }
        }

        private void ApplyModifier(SentenceWord modifier, ref int pitch, ref float volume)
        {
            switch (modifier.modifierType.ToLower())
            {
                case "p":
                    pitch = modifier.pitch;
                    break;

                case "v":
                    volume = modifier.volume;
                    break;

                case "t":
                    // playback does the time stuff
                    break;
            }
        }

        // -------------------
        // lexer
        // -------------------
        private class SentenceLexer
        {
            private readonly string _source;
            private int _pos;

            public SentenceLexer(string source) => _source = source;

            public SentenceToken NextToken()
            {
                SkipWhitespace();

                if (_pos >= _source.Length)
                    return new SentenceToken(SentenceTokenType.EOF, "");

                char c = _source[_pos];

                if (c == '\n' || c == '\r')
                {
                    SkipNewlines();
                    return new SentenceToken(SentenceTokenType.NewLine, "");
                }

                if (c == '/' && _pos + 1 < _source.Length && _source[_pos + 1] == '/')
                {
                    while (_pos < _source.Length && _source[_pos] != '\n' && _source[_pos] != '\r') _pos++;
                    return NextToken();
                }

                if (c == '{')
                {
                    while (_pos < _source.Length && _source[_pos] != '}' && _source[_pos] != '\n') _pos++;
                    if (_pos < _source.Length && _source[_pos] == '}') _pos++;
                    return NextToken();
                }

                // HL2 words may start with digits or contain dashes ("10-4", "unitis10-8standingby")
                if (char.IsLetterOrDigit(c) || c == '_')
                    return ReadIdentifier();

                if (c == '(')
                {
                    return ReadModifier();
                }

                _pos++;
                return new SentenceToken(SentenceTokenType.Unknown, c.ToString());
            }

            private void SkipWhitespace()
            {
                while (_pos < _source.Length && char.IsWhiteSpace(_source[_pos]) && _source[_pos] != '\n' && _source[_pos] != '\r')
                    _pos++;
            }

            private void SkipNewlines()
            {
                while (_pos < _source.Length && (_source[_pos] == '\n' || _source[_pos] == '\r'))
                    _pos++;
            }

            private SentenceToken ReadIdentifier()
            {
                int start = _pos;
                while (_pos < _source.Length && (char.IsLetterOrDigit(_source[_pos]) || _source[_pos] == '_' || _source[_pos] == '/' || _source[_pos] == '-' ||
                       _source[_pos] == '.' && _pos + 1 < _source.Length && char.IsLetterOrDigit(_source[_pos + 1])))
                    _pos++;
                string value = _source.Substring(start, _pos - start);
                return new SentenceToken(SentenceTokenType.Identifier, value);
            }

            private SentenceToken ReadNumber()
            {
                int start = _pos;
                while (_pos < _source.Length && char.IsDigit(_source[_pos]))
                    _pos++;
                string value = _source.Substring(start, _pos - start);
                return new SentenceToken(SentenceTokenType.Number, value);
            }

            private SentenceToken ReadModifier()
            {
                int start = _pos;
                while (_pos < _source.Length && _source[_pos] != ')')
                    _pos++;
                if (_pos < _source.Length) _pos++; // hop over the closing paren
                string value = _source.Substring(start + 1, _pos - start - 2);
                return new SentenceToken(SentenceTokenType.Modifier, value);
            }
        }

        private enum SentenceTokenType
        {
            Identifier,
            Number,
            Modifier,
            NewLine,
            EOF,
            Unknown
        }

        private struct SentenceToken
        {
            public SentenceTokenType Type;
            public string Value;

            public SentenceToken(SentenceTokenType type, string value)
            {
                Type = type;
                Value = value;
            }
        }

        // -------------------
        // parser
        // -------------------
        private class SentenceParser
        {
            private readonly SentenceLexer _lexer;
            private SentenceToken _current;

            public SentenceParser(SentenceLexer lexer)
            {
                _lexer = lexer;
                _current = _lexer.NextToken();
            }

            private void Advance()
            {
                _current = _lexer.NextToken();
            }

            public Dictionary<string, SentenceEntry> Parse()
            {
                var sentences = new Dictionary<string, SentenceEntry>();

                while (_current.Type != SentenceTokenType.EOF)
                {
                    if (_current.Type == SentenceTokenType.NewLine)
                    {
                        Advance();
                        continue;
                    }

                    if (_current.Type == SentenceTokenType.Identifier)
                    {
                        var entry = ParseSentenceEntry();
                        if (entry != null && !sentences.ContainsKey(entry.name))
                            sentences.Add(entry.name, entry);
                    }
                    else
                    {
                        Advance();
                    }
                }

                return sentences;
            }

            private SentenceEntry ParseSentenceEntry()
            {
                var entry = new SentenceEntry();
                entry.name = _current.Value;
                Advance();

                while (_current.Type != SentenceTokenType.NewLine && _current.Type != SentenceTokenType.EOF)
                {
                    if (_current.Type == SentenceTokenType.Identifier && _current.Value.EndsWith("/", StringComparison.Ordinal))
                    {
                        entry.folder = _current.Value;
                        Advance();
                    }
                    else if (_current.Type == SentenceTokenType.Identifier)
                    {
                        var word = new SentenceWord();
                        word.audioFile = _current.Value;
                        entry.words.Add(word);
                        Advance();
                    }
                    else if (_current.Type == SentenceTokenType.Modifier)
                    {
                        var modifier = ParseModifier(_current.Value);
                        if (modifier != null)
                            entry.words.Add(modifier);
                        Advance();
                    }
                    else
                    {
                        Advance();
                    }
                }

                return entry;
            }

            private SentenceWord ParseModifier(string modifierText)
            {
                var modifier = new SentenceWord();
                modifier.isModifier = true;

                if (modifierText.StartsWith("p"))
                {
                    modifier.modifierType = "p";
                    if (int.TryParse(modifierText.Substring(1), out int pitch))
                        modifier.pitch = pitch;
                }
                else if (modifierText.StartsWith("v"))
                {
                    modifier.modifierType = "v";
                    if (float.TryParse(modifierText.Substring(1), out float volume))
                        modifier.volume = volume / 100.0f;
                }
                else if (modifierText.StartsWith("t"))
                {
                    modifier.modifierType = "t";
                    if (float.TryParse(modifierText.Substring(1), out float time))
                        modifier.timeOffset = time;
                }

                return modifier;
            }
        }

        private const string HGruntAudio = "assets/bundledassets/gphys/audio/hgrunt/";
        private const string LegacyHGruntRecordingPrefix = HGruntAudio + "hg_";
        private const string HGruntRadioClick = HGruntAudio + "clik.wav";
        private static readonly Regex HGruntLine = new Regex(@"^(HG_[A-Z]+)\d+\s+hgrunt/(.+)$", RegexOptions.IgnoreCase);
        private static readonly Regex HGruntToken = new Regex(@"\([^)]*\)|[,\.]|[^\s(),.]+");
        private static readonly Regex HGruntModifier = new Regex(@"([pvse])(\d+)", RegexOptions.IgnoreCase);
        private readonly Dictionary<string, List<RadioWord[]>> hgruntGroups = new Dictionary<string, List<RadioWord[]>>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<AudioSource> speakingGrunts = new HashSet<AudioSource>();

        private struct RadioWord
        {
            public string Clip;
            public int Pitch, Volume, Start, End;
        }

        private void LoadHGruntSentences(string text)
        {
            hgruntGroups.Clear();
            foreach (string line in text.Split('\n'))
            {
                string definition = line.Trim();
                int comment = definition.IndexOf("//", StringComparison.Ordinal);
                if (comment >= 0) definition = definition.Substring(0, comment).TrimEnd();
                var match = HGruntLine.Match(definition);
                if (!match.Success) continue;
                var defaults = new RadioWord { Pitch = 100, Volume = 100, End = 100 };
                var words = new List<RadioWord>();
                var body = match.Groups[2].Value;
                var tokens = HGruntToken.Matches(body);
                for (int i = 0; i < tokens.Count; i++)
                {
                    var token = tokens[i];
                    if (token.Value[0] == '(')
                    {
                        ApplyRadioModifiers(ref defaults, token.Value);
                        continue;
                    }
                    if (token.Value == "," || token.Value == ".")
                    {
                        words.Add(new RadioWord());
                        continue;
                    }
                    var word = defaults;
                    word.Clip = HGruntAudio + token.Value.ToLowerInvariant() + ".wav";
                    if (i + 1 < tokens.Count && token.Index + token.Length == tokens[i + 1].Index && tokens[i + 1].Value[0] == '(')
                        ApplyRadioModifiers(ref word, tokens[++i].Value);
                    words.Add(word);
                }
                if (!words.Any(word => IsHGruntVoiceWord(word.Clip)) ||
                    words.Any(word => word.Clip != null && word.Clip.StartsWith(LegacyHGruntRecordingPrefix, StringComparison.Ordinal)))
                    continue;
                string group = match.Groups[1].Value;
                if (!hgruntGroups.TryGetValue(group, out var entries))
                    hgruntGroups.Add(group, entries = new List<RadioWord[]>());
                entries.Add(words.ToArray());
            }
        }

        private static bool IsHGruntVoiceWord(string path) => path != null && path != HGruntRadioClick;

        private static void ApplyRadioModifiers(ref RadioWord word, string modifiers)
        {
            foreach (Match modifier in HGruntModifier.Matches(modifiers))
            {
                if (!int.TryParse(modifier.Groups[2].Value, out int value)) continue;
                switch (char.ToLowerInvariant(modifier.Groups[1].Value[0]))
                {
                    case 'p': word.Pitch = Mathf.Clamp(value, 25, 300); break;
                    case 'v': word.Volume = Mathf.Clamp(value, 0, 100); break;
                    case 's': word.Start = Mathf.Clamp(value, 0, 99); break;
                    case 'e': word.End = Mathf.Clamp(value, 1, 100); break;
                }
            }
        }

        public bool PlayRandomHGruntSentence(string group, AudioSource voice) =>
            PlayRandomHGruntSentence(group, voice, out _);

        internal bool PlayRandomHGruntSentence(string group, AudioSource voice, out int index)
        {
            index = -1;
            if (!hgruntGroups.TryGetValue(group, out var entries) || entries.Count == 0) return false;
            int start = Random.Range(0, entries.Count);
            for (int i = 0; i < entries.Count; i++)
            {
                index = (start + i) % entries.Count;
                if (TryPlayHGruntSentence(group, index, voice)) return true;
            }
            index = -1;
            return false;
        }

        internal bool TryPlayHGruntSentence(string group, int index, AudioSource voice)
        {
            if (!voice || !voice.isActiveAndEnabled || speakingGrunts.Contains(voice) ||
                !hgruntGroups.TryGetValue(group, out var entries) || index < 0 || index >= entries.Count) return false;
            var sentence = entries[index];
            if (!sentence.Where(word => IsHGruntVoiceWord(word.Clip))
                .All(word => word.End > word.Start && ResolveHGruntClip(word.Clip) != null)) return false;
            speakingGrunts.Add(voice);
            StartCoroutine(PlayHGruntSentence(sentence, voice));
            return true;
        }

        private AudioClip ResolveHGruntClip(string path)
        {
            if (loadedClips.TryGetValue(path, out var clip) && clip != null) return clip;
            clip = Plugin.Instance.LoadAsset<AudioClip>(path);
            if (clip != null) loadedClips[path] = clip;
            return clip;
        }

        private IEnumerator PlayHGruntSentence(RadioWord[] words, AudioSource voice)
        {
            try
            {
                foreach (var word in words)
                {
                    if (voice == null || !voice.isActiveAndEnabled) yield break;
                    if (word.Clip == null)
                    {
                        yield return new WaitForSeconds(.13f);
                        continue;
                    }
                    var clip = ResolveHGruntClip(word.Clip);
                    if (clip == null || word.End <= word.Start) continue;
                    voice.pitch = word.Pitch / 100f;
                    voice.volume = .6f * word.Volume / 100f;
                    voice.clip = clip;
                    voice.time = clip.length * word.Start / 100f;
                    voice.Play();
                    yield return new WaitForSeconds(clip.length * (word.End - word.Start) / (100f * voice.pitch));
                    if (voice != null) voice.Stop();
                }
            }
            finally
            {
                speakingGrunts.Remove(voice);
            }
        }
    }
}
