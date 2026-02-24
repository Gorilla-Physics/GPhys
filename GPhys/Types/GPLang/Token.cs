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

namespace GPhys.Types.GPLang
{
    public enum TokenType
    {
        Identifier,
        String,
        Colon,
        KeywordPlugin,
        KeywordVersion,
        KeywordOnLoad,
        KeywordOnCleanup,
        KeywordPrint,
        KeywordInitialize,
        KeywordUpdate,
        KeywordOnGUI,
        KeywordRegisterSpawnables,
        KeywordCleanup,
        KeywordCall,
        KeywordWith,
        Number,
        NewLine,
        EOF
    }

    public class Token
    {
        public TokenType Type;
        public string Value;

        public Token(TokenType type, string value)
        {
            Type = type;
            Value = value;
        }

        public override string ToString() => $"{Type}: {Value}";
    }
}
