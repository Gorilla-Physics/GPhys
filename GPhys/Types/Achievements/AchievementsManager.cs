// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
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
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace GPhys.Types.Achievements
{
    public class AchievementsManager : Singleton<AchievementsManager>
    {
        public List<string> remoteAchUrls = new List<string>();
        public string saveFileName = "player.acha";
        public int iconDownloadMaxRetries = 3;
        public float iconDownloadBaseDelay = 0.5f;
        public bool autoSaveOnUnlock = true;

        public class Achievement
        {
            public string ID;
            public string Name;
            public string Description;
            public bool Unlocked;
            public DateTime? UnlockedAt;
            public Texture2D Icon;
            public string IconURL;
            public string IconCachePath;
            public float Progress;
            public float ProgressTarget;
            public string Category;
            public int Version;

            public Achievement(string id, string name, string description, string iconURL)
            {
                ID = id;
                Name = name;
                Description = description;
                IconURL = iconURL;
                Unlocked = false;
                UnlockedAt = null;
                Icon = null;
                IconCachePath = null;
                Progress = 0f;
                ProgressTarget = 1f;
                Category = "General";
                Version = 1;
            }

            public bool IsProgressComplete()
            {
                return Progress >= ProgressTarget;
            }
        }

        private readonly Dictionary<string, Achievement> achievements = new Dictionary<string, Achievement>(StringComparer.OrdinalIgnoreCase);
        private readonly object _lock = new object();

        public event Action<Achievement> OnAchievementUnlocked;

        public event Action<Achievement> OnAchievementRegistered;

        public event Action OnAllRemoteFetchComplete;

        #region Unity Lifecycle

        private void Start()
        {
            StartCoroutine(AutoFetchAndRegisterRoutine());
        }

        #endregion Unity Lifecycle

        #region Registration & API

        public void RegisterAchievement(string id, string name, string description, string iconURL, string category = "General", float progressTarget = 1f, int version = 1)
        {
            if (string.IsNullOrEmpty(id))
            {
                Debug.LogWarning("Attempted to register an achievement with empty id.");
                return;
            }

            lock (_lock)
            {
                if (!achievements.TryGetValue(id, out Achievement existing))
                {
                    var ach = new Achievement(id, name, description, iconURL)
                    {
                        Category = string.IsNullOrEmpty(category) ? "General" : category,
                        ProgressTarget = Mathf.Max(0.0001f, progressTarget),
                        Version = version
                    };
                    achievements[id] = ach;

                    if (!string.IsNullOrEmpty(iconURL))
                        StartCoroutine(LoadIconWithCacheRoutine(id, iconURL));

                    OnAchievementRegistered?.Invoke(ach);
                }
                else
                {
                    if (version > existing.Version)
                    {
                        existing.Name = name;
                        existing.Description = description;
                        existing.IconURL = iconURL;
                        existing.Category = category;
                        existing.ProgressTarget = Mathf.Max(0.0001f, progressTarget);
                        existing.Version = version;

                        if (!string.IsNullOrEmpty(iconURL))
                            StartCoroutine(LoadIconWithCacheRoutine(id, iconURL));
                    }
                    else
                    {
                        Debug.Log($"Achievement '{id}' already registered (version {existing.Version}). Skipping duplicate registration.");
                    }
                }
            }
        }

        public bool UnlockAchievement(string id, DateTime? timestampUtc = null)
        {
            lock (_lock)
            {
                if (!achievements.TryGetValue(id, out Achievement a))
                {
                    Debug.LogWarning($"Unlock requested for unknown achievement '{id}'");
                    return false;
                }

                if (!a.Unlocked)
                {
                    a.Unlocked = true;
                    a.UnlockedAt = timestampUtc ?? DateTime.UtcNow;
                    a.Progress = a.ProgressTarget;
                    ShowAchievementUnlocked(a);
                    OnAchievementUnlocked?.Invoke(a);

                    if (autoSaveOnUnlock)
                        SaveAchievementsToFile(GetSaveFilePath());

                    return true;
                }
                else
                {
                    return false;
                }
            }
        }

        public void AddProgress(string id, float delta = 1) // default delta is 1 for simple incrementing, but can be fractional for more complex progress tracking
        {
            if (delta <= 0f) return;

            lock (_lock)
            {
                if (!achievements.TryGetValue(id, out Achievement a))
                {
                    Debug.LogWarning($"AddProgress requested for unknown achievement '{id}'");
                    return;
                }

                if (a.Unlocked) return;

                a.Progress = Mathf.Clamp(a.Progress + delta, 0f, a.ProgressTarget);
                if (a.IsProgressComplete())
                {
                    UnlockAchievement(id);
                }
            }
        }

        public Achievement GetAchievement(string id)
        {
            lock (_lock)
            {
                achievements.TryGetValue(id, out Achievement a);
                return a;
            }
        }

        public IEnumerable<Achievement> AllAchievements()
        {
            lock (_lock)
            {
                return new List<Achievement>(achievements.Values);
            }
        }

        public void ResetAllAchievements(bool keepIcons = true)
        {
            lock (_lock)
            {
                foreach (var kv in achievements)
                {
                    kv.Value.Unlocked = false;
                    kv.Value.UnlockedAt = null;
                    kv.Value.Progress = 0f;
                }

                if (!keepIcons)
                {
                    try
                    {
                        var dir = GetIconCacheDirectory();
                        if (Directory.Exists(dir))
                            Directory.Delete(dir, true);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning($"Failed to purge icon cache: {e.Message}");
                    }
                }

                if (autoSaveOnUnlock)
                    SaveAchievementsToFile(GetSaveFilePath());
            }
        }

        #endregion Registration & API

        #region Display / UI Hook

        private void ShowAchievementUnlocked(Achievement achievement)
        {
            Debug.Log($"[ACHIEVEMENT] Unlocked: {achievement.Name} ({achievement.ID}) at {achievement.UnlockedAt?.ToString("o") ?? "unknown"}");
            VRGUI.Instance.ShowAchievement(achievement.Name, achievement.Description, achievement.Icon);
        }

        #endregion Display / UI Hook

        #region Icon Loading with Caching & Retry

        private IEnumerator LoadIconWithCacheRoutine(string achievementId, string url)
        {
            if (string.IsNullOrEmpty(url)) yield break;

            string cacheDir = GetIconCacheDirectory();
            try { if (!Directory.Exists(cacheDir)) Directory.CreateDirectory(cacheDir); } catch { }

            string safeName = ConvertToSafeFileName(achievementId + "_" + url);
            string cachedPath = Path.Combine(cacheDir, safeName + ".png");

            if (File.Exists(cachedPath))
            {
                byte[] bytes = null;
                try { bytes = File.ReadAllBytes(cachedPath); } catch { bytes = null; }
                if (bytes != null && bytes.Length > 0)
                {
                    Texture2D tex = new Texture2D(2, 2);
                    if (tex.LoadImage(bytes))
                    {
                        if (achievements.TryGetValue(achievementId, out Achievement a))
                        {
                            a.Icon = tex;
                            a.IconCachePath = cachedPath;
                            yield break;
                        }
                    }
                }
            }

            int attempt = 0;
            while (attempt < iconDownloadMaxRetries)
            {
                using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(url))
                {
                    yield return request.SendWebRequest();

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        Texture2D texture = DownloadHandlerTexture.GetContent(request);
                        if (texture != null)
                        {
                            byte[] png = texture.EncodeToPNG();
                            try
                            {
                                File.WriteAllBytes(cachedPath, png);
                            }
                            catch (Exception e)
                            {
                                Debug.LogWarning($"Failed to write icon cache for '{achievementId}': {e.Message}");
                            }

                            if (achievements.TryGetValue(achievementId, out Achievement a))
                            {
                                a.Icon = texture;
                                a.IconCachePath = cachedPath;
                            }
                            yield break;
                        }
                        else
                        {
                            Debug.LogWarning($"Downloaded texture was null for URL {url}");
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"Failed to download icon ({attempt + 1}/{iconDownloadMaxRetries}) for '{achievementId}': {request.error}");
                    }
                }

                attempt++;
                float delay = iconDownloadBaseDelay * Mathf.Pow(2, attempt - 1);
                yield return new WaitForSeconds(delay);
            }

            Debug.LogWarning($"Icon download failed for '{achievementId}' after {iconDownloadMaxRetries} attempts.");
        }

        private string GetIconCacheDirectory()
        {
            return Path.Combine(Application.persistentDataPath, "ach_icons");
        }

        private string ConvertToSafeFileName(string s)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(s.Length);
            foreach (var c in s)
            {
                if (Array.IndexOf(invalid, c) >= 0) sb.Append('_'); else sb.Append(c);
            }
            return sb.ToString();
        }

        #endregion Icon Loading with Caching & Retry

        #region Auto-fetch remote .ach merging

        private IEnumerator AutoFetchAndRegisterRoutine()
        {
            if (remoteAchUrls == null || remoteAchUrls.Count == 0)
            {
                OnAllRemoteFetchComplete?.Invoke();
                yield break;
            }

            foreach (var url in remoteAchUrls)
            {
                if (string.IsNullOrEmpty(url)) continue;

                using (UnityWebRequest request = UnityWebRequest.Get(url))
                {
                    yield return request.SendWebRequest();

                    if (request.result == UnityWebRequest.Result.Success)
                    {
                        string content = request.downloadHandler.text;
                        try
                        {
                            var lexer = new AchievementLexer(content);
                            var parser = new AchievementParser(lexer);
                            var list = parser.Parse();
                            foreach (var def in list)
                            {
                                RegisterAchievement(def.ID, def.Name, def.Description, def.IconURL, def.Category, def.ProgressTarget, def.Version);
                            }
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning($"Failed to parse remote .ach from '{url}': {e.Message}");
                        }
                    }
                    else
                    {
                        Debug.LogWarning($"Failed to fetch remote .ach from '{url}': {request.error}");
                    }
                }
                yield return new WaitForSeconds(0.2f);
            }

            LoadAchievementsFromSaveFile(GetSaveFilePath());

            OnAllRemoteFetchComplete?.Invoke();
        }

        #endregion Auto-fetch remote .ach merging

        #region File IO Paths & Helpers

        private string GetSaveFilePath()
        {
            if (string.IsNullOrEmpty(saveFileName))
                saveFileName = "player.acha";
            if (Path.IsPathRooted(saveFileName))
                return saveFileName;
            return Path.Combine(Application.persistentDataPath, saveFileName);
        }

        #endregion File IO Paths & Helpers

        #region .ach Loader (definition) - extended fields

        private class AchievementDefinition
        {
            public string ID;
            public string Name;
            public string Description;
            public string IconURL;
            public string Category;
            public float ProgressTarget;
            public int Version;

            public AchievementDefinition()
            {
                ID = "";
                Name = "";
                Description = "";
                IconURL = "";
                Category = "General";
                ProgressTarget = 1f;
                Version = 1;
            }
        }

        private class AchievementLexer
        {
            private readonly string _source;
            private int _pos;

            public AchievementLexer(string source) => _source = source ?? "";

            public AchievementToken NextToken()
            {
                SkipWhitespaceAndComments();

                if (_pos >= _source.Length)
                    return new AchievementToken(AchievementTokenType.EOF, "");

                char c = _source[_pos];

                if (char.IsLetter(c))
                    return ReadIdentifierOrKeyword();

                if (c == '"')
                    return ReadString();

                if (c == '{')
                {
                    _pos++;
                    return new AchievementToken(AchievementTokenType.LeftBrace, "{");
                }

                if (c == '}')
                {
                    _pos++;
                    return new AchievementToken(AchievementTokenType.RightBrace, "}");
                }

                throw new Exception($"Unexpected character '{c}' at position {_pos}");
            }

            private void SkipWhitespaceAndComments()
            {
                while (_pos < _source.Length)
                {
                    if (char.IsWhiteSpace(_source[_pos]))
                    {
                        _pos++;
                        continue;
                    }
                    if (_source[_pos] == '/' && _pos + 1 < _source.Length && _source[_pos + 1] == '/')
                    {
                        _pos += 2;
                        while (_pos < _source.Length && _source[_pos] != '\n')
                            _pos++;
                        continue;
                    }
                    break;
                }
            }

            private AchievementToken ReadIdentifierOrKeyword()
            {
                int start = _pos;
                while (_pos < _source.Length && (char.IsLetterOrDigit(_source[_pos]) || _source[_pos] == '_' || _source[_pos] == '.'))
                    _pos++;

                string value = _source.Substring(start, _pos - start);
                AchievementTokenType type = value switch
                {
                    "Achievement" => AchievementTokenType.Achievement,
                    "Name" => AchievementTokenType.Name,
                    "Description" => AchievementTokenType.Description,
                    "Icon" => AchievementTokenType.Icon,
                    "Category" => AchievementTokenType.Category,
                    "ProgressTarget" => AchievementTokenType.ProgressTarget,
                    "Version" => AchievementTokenType.Version,
                    _ => AchievementTokenType.Identifier
                };

                return new AchievementToken(type, value);
            }

            private AchievementToken ReadString()
            {
                _pos++;
                int start = _pos;
                var sb = new StringBuilder();
                bool escape = false;
                while (_pos < _source.Length)
                {
                    char ch = _source[_pos++];
                    if (escape)
                    {
                        sb.Append(ch switch
                        {
                            'n' => '\n',
                            'r' => '\r',
                            't' => '\t',
                            '"' => '"',
                            '\\' => '\\',
                            _ => ch
                        });
                        escape = false;
                        continue;
                    }

                    if (ch == '\\')
                    {
                        escape = true;
                        continue;
                    }

                    if (ch == '"')
                    {
                        break;
                    }

                    sb.Append(ch);
                }

                if (escape)
                    throw new Exception("Unterminated escape sequence in string literal");

                return new AchievementToken(AchievementTokenType.String, sb.ToString());
            }
        }

        private enum AchievementTokenType
        {
            Achievement,
            Name,
            Description,
            Icon,
            Category,
            ProgressTarget,
            Version,
            Identifier,
            String,
            LeftBrace,
            RightBrace,
            EOF,
        }

        private struct AchievementToken
        {
            public AchievementTokenType Type;
            public string Value;

            public AchievementToken(AchievementTokenType type, string value)
            {
                Type = type;
                Value = value;
            }
        }

        private class AchievementParser
        {
            private readonly AchievementLexer _lexer;
            private AchievementToken _current;

            public AchievementParser(AchievementLexer lexer)
            {
                _lexer = lexer;
                _current = _lexer.NextToken();
            }

            private void Eat(AchievementTokenType type)
            {
                if (_current.Type != type)
                    throw new Exception($"Expected {type}, got {_current.Type} ('{_current.Value}')");
                _current = _lexer.NextToken();
            }

            public List<AchievementDefinition> Parse()
            {
                var list = new List<AchievementDefinition>();
                while (_current.Type != AchievementTokenType.EOF)
                {
                    if (_current.Type == AchievementTokenType.Achievement)
                    {
                        var def = ParseAchievement();
                        list.Add(def);
                    }
                    else
                    {
                        throw new Exception($"Unexpected token '{_current.Value}' while parsing .ach");
                    }
                }
                return list;
            }

            private AchievementDefinition ParseAchievement()
            {
                Eat(AchievementTokenType.Achievement);

                string id = "";
                if (_current.Type == AchievementTokenType.String)
                {
                    id = _current.Value;
                    Eat(AchievementTokenType.String);
                }
                else
                {
                    throw new Exception("Achievement missing ID string.");
                }

                Eat(AchievementTokenType.LeftBrace);

                var def = new AchievementDefinition { ID = id };

                while (_current.Type != AchievementTokenType.RightBrace && _current.Type != AchievementTokenType.EOF)
                {
                    switch (_current.Type)
                    {
                        case AchievementTokenType.Name:
                            Eat(AchievementTokenType.Name);
                            if (_current.Type != AchievementTokenType.String) throw new Exception("Name requires a string");
                            def.Name = _current.Value;
                            Eat(AchievementTokenType.String);
                            break;

                        case AchievementTokenType.Description:
                            Eat(AchievementTokenType.Description);
                            if (_current.Type != AchievementTokenType.String) throw new Exception("Description requires a string");
                            def.Description = _current.Value;
                            Eat(AchievementTokenType.String);
                            break;

                        case AchievementTokenType.Icon:
                            Eat(AchievementTokenType.Icon);
                            if (_current.Type != AchievementTokenType.String) throw new Exception("Icon requires a string");
                            def.IconURL = _current.Value;
                            Eat(AchievementTokenType.String);
                            break;

                        case AchievementTokenType.Category:
                            Eat(AchievementTokenType.Category);
                            if (_current.Type != AchievementTokenType.String) throw new Exception("Category requires a string");
                            def.Category = _current.Value;
                            Eat(AchievementTokenType.String);
                            break;

                        case AchievementTokenType.ProgressTarget:
                            Eat(AchievementTokenType.ProgressTarget);
                            if (_current.Type != AchievementTokenType.String) throw new Exception("ProgressTarget requires a string number");
                            if (!float.TryParse(_current.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float pt))
                                pt = 1f;
                            def.ProgressTarget = Mathf.Max(0.0001f, pt);
                            Eat(AchievementTokenType.String);
                            break;

                        case AchievementTokenType.Version:
                            Eat(AchievementTokenType.Version);
                            if (_current.Type != AchievementTokenType.String) throw new Exception("Version requires a string number");
                            if (!int.TryParse(_current.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v))
                                v = 1;
                            def.Version = Math.Max(1, v);
                            Eat(AchievementTokenType.String);
                            break;

                        default:
                            throw new Exception($"Unexpected property token '{_current.Value}' in achievement '{def.ID}'");
                    }
                }

                Eat(AchievementTokenType.RightBrace);

                return def;
            }
        }

        #endregion .ach Loader (definition) - extended fields

        #region .acha Save Format (custom) - Parser & Serializer

        public void SaveAchievementsToFile(string path)
        {
            try
            {
                var serializer = new AchaSerializer();
                string content = serializer.Serialize(achievements.Values);
                File.WriteAllText(path, content, Encoding.UTF8);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to save .acha file: {e.Message}");
            }
        }

        public void LoadAchievementsFromSaveFile(string path)
        {
            if (!File.Exists(path))
            {
                Debug.Log($"Save file not found at '{path}'");
                return;
            }

            string content;
            try
            {
                content = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to read .acha file: {e.Message}");
                return;
            }

            try
            {
                var lexer = new AchaLexer(content);
                var parser = new AchaParser(lexer);
                var saves = parser.Parse();

                lock (_lock)
                {
                    foreach (var s in saves)
                    {
                        if (!achievements.TryGetValue(s.ID, out Achievement a))
                        {
                            a = new Achievement(s.ID, s.Name ?? s.ID, s.Description ?? "", s.IconURL ?? "");
                            achievements[s.ID] = a;
                        }

                        a.Unlocked = s.Unlocked;
                        a.UnlockedAt = s.UnlockedAt;
                        a.Progress = s.Progress;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to parse .acha file: {e.Message}");
            }
        }

        private class AchaSaveEntry
        {
            public string ID;
            public bool Unlocked;
            public DateTime? UnlockedAt;
            public float Progress;
            public string Name;
            public string Description;
            public string IconURL;
        }

        private class AchaLexer
        {
            private readonly string _src;
            private int _pos;

            public AchaLexer(string src) => _src = src ?? "";

            public AchaToken NextToken()
            {
                SkipWSAndComments();
                if (_pos >= _src.Length) return new AchaToken(AchaTokenType.EOF, "");

                char c = _src[_pos];
                if (char.IsLetter(c)) return ReadIdentifier();
                if (c == '"') return ReadString();
                if (c == '{') { _pos++; return new AchaToken(AchaTokenType.LeftBrace, "{"); }
                if (c == '}') { _pos++; return new AchaToken(AchaTokenType.RightBrace, "}"); }

                throw new Exception($"Unexpected char '{c}' in .acha at {_pos}");
            }

            private void SkipWSAndComments()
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

            private AchaToken ReadIdentifier()
            {
                int s = _pos;
                while (_pos < _src.Length && (char.IsLetterOrDigit(_src[_pos]) || _src[_pos] == '_'))
                    _pos++;
                string v = _src.Substring(s, _pos - s);
                return new AchaToken(AchaTokenType.Identifier, v);
            }

            private AchaToken ReadString()
            {
                _pos++;
                var sb = new StringBuilder();
                bool esc = false;
                while (_pos < _src.Length)
                {
                    char ch = _src[_pos++];
                    if (esc)
                    {
                        sb.Append(ch switch { 'n' => '\n', 'r' => '\r', 't' => '\t', '"' => '"', '\\' => '\\', _ => ch });
                        esc = false;
                        continue;
                    }

                    if (ch == '\\') { esc = true; continue; }
                    if (ch == '"') break;
                    sb.Append(ch);
                }
                return new AchaToken(AchaTokenType.String, sb.ToString());
            }
        }

        private enum AchaTokenType
        {
            Identifier,
            String,
            LeftBrace,
            RightBrace,
            EOF
        }

        private struct AchaToken
        {
            public AchaTokenType Type;
            public string Value;

            public AchaToken(AchaTokenType t, string v)
            { Type = t; Value = v; }
        }

        private class AchaParser
        {
            private readonly AchaLexer _lexer;
            private AchaToken _cur;

            public AchaParser(AchaLexer lexer)
            {
                _lexer = lexer;
                _cur = _lexer.NextToken();
            }

            private void Eat(AchaTokenType type)
            {
                if (_cur.Type != type) throw new Exception($"Expected {type} but got {_cur.Type} ('{_cur.Value}') in .acha parser");
                _cur = _lexer.NextToken();
            }

            public List<AchaSaveEntry> Parse()
            {
                var list = new List<AchaSaveEntry>();
                while (_cur.Type != AchaTokenType.EOF)
                {
                    if (_cur.Type == AchaTokenType.Identifier && _cur.Value == "SaveEntry")
                    {
                        list.Add(ParseEntry());
                    }
                    else
                    {
                        throw new Exception($"Unexpected token '{_cur.Value}' in .acha at top-level");
                    }
                }
                return list;
            }

            private AchaSaveEntry ParseEntry()
            {
                Eat(AchaTokenType.Identifier);
                Eat(AchaTokenType.LeftBrace);
                var e = new AchaSaveEntry { Progress = 0f, Unlocked = false, UnlockedAt = null };

                while (_cur.Type != AchaTokenType.RightBrace && _cur.Type != AchaTokenType.EOF)
                {
                    if (_cur.Type != AchaTokenType.String && _cur.Type != AchaTokenType.Identifier)
                        throw new Exception("Malformed .acha: expected property name as identifier or string");

                    string key = _cur.Value;
                    if (_cur.Type == AchaTokenType.String) key = _cur.Value;
                    _cur = _lexer.NextToken();

                    if (_cur.Type != AchaTokenType.String)
                        throw new Exception($"Expected string value for key '{key}' in .acha save entry");

                    string val = _cur.Value;
                    _cur = _lexer.NextToken();

                    switch (key)
                    {
                        case "id":
                            e.ID = val;
                            break;

                        case "unlocked":
                            e.Unlocked = val.Equals("true", StringComparison.OrdinalIgnoreCase);
                            break;

                        case "time":
                            if (DateTime.TryParseExact(val, "o", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTime dt))
                                e.UnlockedAt = dt.ToUniversalTime();
                            else
                            {
                                if (DateTime.TryParse(val, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out dt))
                                    e.UnlockedAt = dt.ToUniversalTime();
                                else
                                    e.UnlockedAt = null;
                            }
                            break;

                        case "progress":
                            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float pf))
                                e.Progress = pf;
                            break;

                        case "name":
                            e.Name = val;
                            break;

                        case "description":
                            e.Description = val;
                            break;

                        case "icon":
                            e.IconURL = val;
                            break;

                        default:
                            break;
                    }
                }

                Eat(AchaTokenType.RightBrace);
                if (string.IsNullOrEmpty(e.ID))
                    throw new Exception("SaveEntry missing id in .acha file");

                return e;
            }
        }

        private class AchaSerializer
        {
            public string Serialize(IEnumerable<Achievement> achievements)
            {
                var sb = new StringBuilder();
                foreach (var a in achievements)
                {
                    sb.AppendLine("SaveEntry {");
                    sb.AppendLine($"  id \"{Escape(a.ID)}\"");
                    sb.AppendLine($"  name \"{Escape(a.Name ?? "")}\"");
                    sb.AppendLine($"  description \"{Escape(a.Description ?? "")}\"");
                    sb.AppendLine($"  icon \"{Escape(a.IconURL ?? "")}\"");
                    sb.AppendLine($"  unlocked \"{(a.Unlocked ? "true" : "false")}\"");
                    sb.AppendLine($"  time \"{(a.UnlockedAt.HasValue ? a.UnlockedAt.Value.ToString("o") : "")}\"");
                    sb.AppendLine($"  progress \"{a.Progress.ToString(CultureInfo.InvariantCulture)}\"");
                    sb.AppendLine("}");
                }
                return sb.ToString();
            }

            private string Escape(string s)
            {
                if (s == null) return "";
                return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
            }
        }

        #endregion .acha Save Format (custom) - Parser & Serializer

        #region Load definitions from local .ach file

        public void LoadAchievementsFromFile(string path)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning($"Definitions file not found at '{path}'");
                return;
            }

            string content;
            try
            {
                content = File.ReadAllText(path, Encoding.UTF8);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to read achievements file: {e.Message}");
                return;
            }

            try
            {
                var lexer = new AchievementLexer(content);
                var parser = new AchievementParser(lexer);
                var defs = parser.Parse();

                foreach (var d in defs)
                {
                    RegisterAchievement(d.ID, d.Name, d.Description, d.IconURL, d.Category, d.ProgressTarget, d.Version);
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to parse achievements: {e.Message}");
            }
        }

        #endregion Load definitions from local .ach file

        #region Utility: Export/Import .acha content (strings)

        public string ExportSaveToString()
        {
            var serializer = new AchaSerializer();
            return serializer.Serialize(achievements.Values);
        }

        public void ImportSaveFromString(string achaContent)
        {
            try
            {
                var lexer = new AchaLexer(achaContent);
                var parser = new AchaParser(lexer);
                var saves = parser.Parse();

                lock (_lock)
                {
                    foreach (var s in saves)
                    {
                        if (!achievements.TryGetValue(s.ID, out Achievement a))
                        {
                            a = new Achievement(s.ID, s.Name ?? s.ID, s.Description ?? "", s.IconURL ?? "");
                            achievements[s.ID] = a;
                        }

                        a.Unlocked = s.Unlocked;
                        a.UnlockedAt = s.UnlockedAt;
                        a.Progress = s.Progress;
                    }
                }

                if (autoSaveOnUnlock)
                    SaveAchievementsToFile(GetSaveFilePath());
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to import .acha content: {e.Message}");
            }
        }

        #endregion Utility: Export/Import .acha content (strings)
    }
}
