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
using System.Text;

namespace GPhys.Types.GPLang
{
    public class Lexer
    {
        private readonly string _input;
        private int _position;

        public Lexer(string input) => _input = input.Replace("\r\n", "\n");

        public List<Token> Tokenize()
        {
            List<Token> tokens = new List<Token>();
            while (!IsAtEnd())
            {
                char c = Peek();
                if (char.IsWhiteSpace(c))
                {
                    if (c == '\n')
                        tokens.Add(new Token(TokenType.NewLine, "\n"));
                    Advance();
                }
                else if (c == '"')
                {
                    tokens.Add(new Token(TokenType.String, ReadString()));
                }
                else if (char.IsLetter(c))
                {
                    string ident = ReadIdentifier();
                    tokens.Add(new Token(MapKeyword(ident), ident));
                }
                else if (char.IsDigit(c))
                {
                    tokens.Add(new Token(TokenType.Number, ReadNumber()));
                }
                else if (c == ':')
                {
                    tokens.Add(new Token(TokenType.Colon, ":"));
                    Advance();
                }
                else
                {
                    throw new Exception($"Unexpected character: {c}");
                }
            }

            tokens.Add(new Token(TokenType.EOF, ""));
            return tokens;
        }

        private string ReadNumber()
        {
            StringBuilder sb = new StringBuilder();
            while (!IsAtEnd() && (char.IsDigit(Peek()) || Peek() == '.'))
                sb.Append(Advance());
            return sb.ToString();
        }

        private TokenType MapKeyword(string word) => word switch
        {
            "plugin" => TokenType.KeywordPlugin,
            "version" => TokenType.KeywordVersion,
            "on_load" => TokenType.KeywordOnLoad,
            "on_cleanup" => TokenType.KeywordOnCleanup,
            "cleanup" => TokenType.KeywordOnCleanup,
            "initialize" => TokenType.KeywordInitialize,
            "update" => TokenType.KeywordUpdate,
            "ongui" => TokenType.KeywordOnGUI,
            "register_spawnables" => TokenType.KeywordRegisterSpawnables,
            "print" => TokenType.KeywordPrint,
            "call" => TokenType.KeywordCall,
            "with" => TokenType.KeywordWith,
            _ => TokenType.Identifier
        };

        private string ReadIdentifier()
        {
            StringBuilder sb = new StringBuilder();
            while (!IsAtEnd() && (char.IsLetterOrDigit(Peek()) || Peek() == '_'))
                sb.Append(Advance());
            return sb.ToString();
        }

        private string ReadString()
        {
            Advance();
            StringBuilder sb = new StringBuilder();
            while (!IsAtEnd() && Peek() != '"')
                sb.Append(Advance());

            if (IsAtEnd())
                throw new Exception("Unterminated string");
            Advance();
            return sb.ToString();
        }

        private char Advance() => _input[_position++];

        private char Peek() => _input[_position];

        private bool IsAtEnd() => _position >= _input.Length;
    }
}
