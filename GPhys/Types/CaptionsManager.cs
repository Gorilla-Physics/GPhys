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
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using TMPro;
using Unity.Burst.CompilerServices;
using UnityEngine;

namespace GPhys.Types
{
    /// <summary>
    /// Supposed to work alongside VRGUI.cs to manage in-game captions/subtitles.
    /// <para>
    /// This will do:
    /// </para>
    /// <list type="bullet">
    ///   <item><description>HL2 / Source style caption parsing</description></item>
    ///   <item><description>Image scaling for the TMPUGUI captions background</description></item>
    /// </list>
    /// </summary>
    public class CaptionsManager : Singleton<CaptionsManager>
    {
        [Serializable]
        public class CaptionData
        {
            public string Language;
            public Dictionary<string, string> Tokens = new Dictionary<string, string>();
        }

        private CaptionData currentCaptions;

        #region UI stuff

        public UnityEngine.UI.Image backgroundImage;
        public TextMeshProUGUI captionText;

        #endregion UI stuff

        public void Update()
        {
            if (backgroundImage == null || captionText == null)
                return;

            int lineCount = 1;
            string text = captionText.text;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                    lineCount++;
            }

            RectTransform bgRect = backgroundImage.rectTransform;
            float lineHeight = 25f;
            float maxHeight = 125f;
            float calculatedHeight = lineHeight * lineCount;
            if (calculatedHeight > maxHeight)
                calculatedHeight = maxHeight;
            bgRect.sizeDelta = new Vector2(bgRect.sizeDelta.x, calculatedHeight);
        }

        public void Start()
        {
            Localization.Instance.Init();
            string defaultPath = Path.Combine(
                Application.streamingAssetsPath,
                "captions",
                $"gpcaptions_{Localization.Instance.GetLanguageName()}.gpcaptions"
            );
            if (File.Exists(defaultPath))
            {
                LoadCaptions(defaultPath);
            }
            else
            {
                DownloadCaptions(defaultPath);
            }
        }

        public void OnLanguageSwitched(Localization.Language newLang)
        {
            string defaultPath = Path.Combine(
    Application.streamingAssetsPath,
    "captions",
    $"gpcaptions_{Localization.Instance.GetLanguageName(newLang)}.gpcaptions"
);
            if (File.Exists(defaultPath))
            {
                LoadCaptions(defaultPath);
            }
            else
            {
                DownloadCaptions(defaultPath);
            }
        }

        public void DownloadCaptions(string defaultPath)
        {
            string url = $"https://quantumleapstudios.org/gt_bundles/gpcaptions.gpcaptions";
            if(Localization.Instance.CurrentLanguage != Localization.Language.English)
            {
                url = $"https://quantumleapstudios.org/gt_bundles/gpcaptions_{Localization.Instance.GetLanguageName()}.gpcaptions";
            }

            if (!Directory.Exists(Path.GetDirectoryName(defaultPath)))
                Directory.CreateDirectory(Path.GetDirectoryName(defaultPath));

            using (WebClient client = new WebClient())
            {
                try
                {
                    client.DownloadFile(url, defaultPath);
                }
                catch (WebException e)
                {
                    Debug.LogError("Failed to download captions: " + e.Message);
                }
            }

            if (File.Exists(defaultPath))
            {
                LoadCaptions(defaultPath);
            }
        }

        public void LoadCaptions(string path)
        {
            string content;
            try
            {
                content = File.ReadAllText(path);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to read captions file: {e.Message}");
                return;
            }

            // lets make sure the captions from the web are the same as the ones in the streaming assets, if not then we should use the ones from the web
            if (content == null)
            {
                Debug.LogError("Failed to read captions file: content is null");
                return;
            }

            if(content.Length == 0)
            {
                Debug.LogError("Failed to read captions file: content is empty");
                return;
            }

            // now, lets check
            //content = LetsHitTheCheckk(ref content, path); // if this fails we can just use the old captions, if it succeeds then content will be updated to the new captions

            // lets parse the captions file, if it fails we can just use the old captions, if it succeeds then currentCaptions will be updated to the new captions

            _ = RestOfLoad(path); // we can do the rest of the loading asynchronously since it involves web requests and file writing, we just need to make sure to update currentCaptions on the main thread when we're done
            /*try
            {
                var lexer = new Lexer(content);
                var parser = new Parser(lexer);
                currentCaptions = parser.Parse();
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to parse captions: {e.Message}");
            }*/
        }

        public async Task RestOfLoad(string path)
        {
            string content;
            try
            {
                content = await File.ReadAllTextAsync(path);
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to read captions file: {e.Message}");
                return;
            }
            content = await LetsHitTheCheckkAsync(content, path);
            try
            {
                var lexer = new Lexer(content);
                var parser = new Parser(lexer);
                currentCaptions = parser.Parse();
            }
            catch (Exception e)
            {
                Debug.LogError($"Failed to parse captions: {e.Message}");
            }
        }

        public async Task<string> LetsHitTheCheckkAsync(string content, string path)
        {
            string localContent = content;
            string url = $"https://quantumleapstudios.org/gt_bundles/gpcaptions.gpcaptions";
            if (Localization.Instance.CurrentLanguage != Localization.Language.English)
            {
                url = $"https://quantumleapstudios.org/gt_bundles/gpcaptions_{Localization.Instance.GetLanguageName()}.gpcaptions";
            }
            string webContent = null;
            using (var client = new WebClient())
            {
                try
                {
                    webContent = await client.DownloadStringTaskAsync(url);
                }
                catch (WebException e)
                {
                    Debug.LogError("Failed to download captions for comparison: " + e.Message);
                }
            }
            if (webContent == null)
            {
                Debug.LogError("Failed to download captions for comparison: content is null");
                return localContent;
            }
            if (webContent.Length == 0)
            {
                Debug.LogError("Failed to download captions for comparison: content is empty");
                return localContent;
            }
            if (content != webContent)
            {
                Debug.Log("Captions file is outdated, updating...");
                try
                {
                    await File.WriteAllTextAsync(path, webContent);
                    return webContent;
                }
                catch (Exception e)
                {
                    Debug.LogError($"Failed to update captions file: {e.Message}");
                    return localContent;
                }
            }
            return localContent;
        }

        public string GetCaption(string token)
        {
            if (currentCaptions == null || !currentCaptions.Tokens.ContainsKey(token))
                return string.Empty;

            return currentCaptions.Tokens[token];
        }

        // -------------------
        // Lexer
        // -------------------
        private class Lexer
        {
            private readonly string _source;
            private int _pos;

            public Lexer(string source) => _source = source;

            public Token NextToken()
            {
                SkipWhitespaceAndComments();

                if (_pos >= _source.Length)
                    return new Token(TokenType.EOF, "");

                char c = _source[_pos];

                if (char.IsLetter(c))
                    return ReadIdentifierOrKeyword();

                if (c == '"')
                    return ReadString();

                if (c == '{')
                {
                    _pos++;
                    return new Token(TokenType.LeftBrace, "{");
                }

                if (c == '}')
                {
                    _pos++;
                    return new Token(TokenType.RightBrace, "}");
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
                    if (
                        _source[_pos] == '/'
                        && _pos + 1 < _source.Length
                        && _source[_pos + 1] == '/'
                    )
                    {
                        _pos += 2;
                        while (_pos < _source.Length && _source[_pos] != '\n')
                            _pos++;
                        continue;
                    }
                    break;
                }
            }

            private Token ReadIdentifierOrKeyword()
            {
                int start = _pos;
                while (
                    _pos < _source.Length
                    && (
                        char.IsLetterOrDigit(_source[_pos])
                        || _source[_pos] == '_'
                        || _source[_pos] == '.'
                    )
                )
                    _pos++;
                string value = _source.Substring(start, _pos - start);
                return new Token(TokenType.Identifier, value);
            }

            private Token ReadString()
            {
                _pos++; // skip opening quote
                int start = _pos;
                while (_pos < _source.Length && _source[_pos] != '"')
                    _pos++;
                if (_pos >= _source.Length)
                    throw new Exception("Unterminated string literal");
                string value = _source.Substring(start, _pos - start);
                _pos++; // skip closing quote
                return new Token(TokenType.String, value);
            }
        }

        private enum TokenType
        {
            Identifier,
            String,
            LeftBrace,
            RightBrace,
            EOF,
        }

        private struct Token
        {
            public TokenType Type;
            public string Value;

            public Token(TokenType type, string value)
            {
                Type = type;
                Value = value;
            }
        }

        // -------------------
        // Parser
        // -------------------
        private class Parser
        {
            private readonly Lexer _lexer;
            private Token _current;

            public Parser(Lexer lexer)
            {
                _lexer = lexer;
                _current = _lexer.NextToken();
            }

            private void Eat(TokenType type)
            {
                if (_current.Type != type)
                    throw new Exception($"Expected {type}, got {_current.Type}");
                _current = _lexer.NextToken();
            }

            public CaptionData Parse()
            {
                var data = new CaptionData();

                while (_current.Type != TokenType.EOF)
                {
                    if (_current.Type == TokenType.Identifier && _current.Value == "Language")
                    {
                        Eat(TokenType.Identifier);
                        var strToken = _current;
                        Eat(TokenType.String);
                        data.Language = strToken.Value;
                    }
                    else if (_current.Type == TokenType.Identifier && _current.Value == "Tokens")
                    {
                        Eat(TokenType.Identifier);
                        Eat(TokenType.LeftBrace);
                        while (
                            _current.Type != TokenType.RightBrace && _current.Type != TokenType.EOF
                        )
                        {
                            var key = _current.Value;
                            Eat(TokenType.Identifier);
                            var valueToken = _current;
                            Eat(TokenType.String);
                            if (!data.Tokens.ContainsKey(key))
                                data.Tokens.Add(key, valueToken.Value);
                        }
                        Eat(TokenType.RightBrace);
                    }
                    else
                    {
                        throw new Exception($"Unexpected token {_current.Value}");
                    }
                }

                return data;
            }
        }
    }
}
