using System;
using System.Collections.Generic;
using System.Text;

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
