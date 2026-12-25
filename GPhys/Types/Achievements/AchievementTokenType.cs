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
using System.Text;

namespace GPhys.Types.Achievements
{
    public enum AchievementTokenType
    {
        Achievement,
        Name,
        Description,
        Category,
        Icon,
        Points,
        Identifier,
        String,
        Number,
        LeftBrace,
        RightBrace,
        EOF,
    }

    public struct AchievementToken
    {
        public AchievementTokenType Type;
        public string Value;

        public AchievementToken(AchievementTokenType type, string value)
        {
            Type = type;
            Value = value;
        }
    }

    public class AchievementLexer
    {
        private readonly string _source;
        private int _pos;

        public int Position => _pos;

        public AchievementLexer(string source)
        {
            _source = source ?? throw new ArgumentNullException(nameof(source));
        }

        public AchievementToken NextToken()
        {
            SkipWhitespaceAndComments();

            if (_pos >= _source.Length)
                return new AchievementToken(AchievementTokenType.EOF, "");

            char c = _source[_pos];

            if (char.IsLetter(c) || c == '_')
                return ReadIdentifierOrKeyword();

            if (char.IsDigit(c))
                return ReadNumber();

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

                // // comments
                if (_source[_pos] == '/' && _pos + 1 < _source.Length && _source[_pos + 1] == '/')
                {
                    _pos += 2;
                    while (_pos < _source.Length && _source[_pos] != '\n')
                        _pos++;
                    continue;
                }

                // /* comments */
                if (_source[_pos] == '/' && _pos + 1 < _source.Length && _source[_pos + 1] == '*')
                {
                    _pos += 2;
                    while (_pos + 1 < _source.Length)
                    {
                        if (_source[_pos] == '*' && _source[_pos + 1] == '/')
                        {
                            _pos += 2;
                            break;
                        }
                        _pos++;
                    }
                    continue;
                }

                break;
            }
        }

        private AchievementToken ReadIdentifierOrKeyword()
        {
            int start = _pos;
            while (_pos < _source.Length && (char.IsLetterOrDigit(_source[_pos]) || _source[_pos] == '_'))
                _pos++;

            string value = _source.Substring(start, _pos - start);
            AchievementTokenType type = value switch
            {
                "Achievement" => AchievementTokenType.Achievement,
                "Name" => AchievementTokenType.Name,
                "Description" => AchievementTokenType.Description,
                "Category" => AchievementTokenType.Category,
                "Icon" => AchievementTokenType.Icon,
                "Points" => AchievementTokenType.Points,
                _ => AchievementTokenType.Identifier
            };

            return new AchievementToken(type, value);
        }

        private AchievementToken ReadNumber()
        {
            int start = _pos;
            while (_pos < _source.Length && char.IsDigit(_source[_pos]))
                _pos++;

            string value = _source.Substring(start, _pos - start);
            return new AchievementToken(AchievementTokenType.Number, value);
        }

        private AchievementToken ReadString()
        {
            _pos++; // hop over the opening quote
            var sb = new StringBuilder();

            while (_pos < _source.Length && _source[_pos] != '"')
            {
                if (_source[_pos] == '\\' && _pos + 1 < _source.Length)
                {
                    _pos++; // hop over the backslash
                    char escaped = _source[_pos];
                    switch (escaped)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case '\\': sb.Append('\\'); break;
                        case '"': sb.Append('"'); break;
                        default: sb.Append(escaped); break;
                    }
                }
                else
                {
                    sb.Append(_source[_pos]);
                }
                _pos++;
            }

            if (_pos >= _source.Length)
                throw new Exception($"Unterminated string literal at position {_pos}");

            string value = sb.ToString();
            _pos++; // hop over the closing quote
            return new AchievementToken(AchievementTokenType.String, value);
        }
    }
}
