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

namespace GPhys.Types.GPLang
{
    public abstract class Statement
    { }

    public class PluginStatement : Statement
    {
        public string Name;
        public string Version;
        public List<Statement> Initialize = new List<Statement>();
        public List<Statement> OnGUI = new List<Statement>();
        public List<Statement> Update = new List<Statement>();
        public List<Statement> RegisterSpawnables = new List<Statement>();
        public List<Statement> Cleanup = new List<Statement>();
    }

    public class PrintStatement : Statement
    {
        public string Message;

        public PrintStatement(string message) => Message = message;
    }

    public class CallStatement : Statement
    {
        public string MethodPath;
        public List<object> Args;

        public CallStatement(string path, List<object> args)
        {
            MethodPath = path;
            Args = args;
        }
    }

    public class Parser
    {
        private readonly List<Token> _tokens;
        private int _position;

        private Token Previous() => _tokens[_position - 1];

        public Parser(List<Token> tokens) => _tokens = tokens;

        public PluginStatement ParsePlugin()
        {
            Consume(TokenType.KeywordPlugin);
            string name = Consume(TokenType.String).Value;

            Consume(TokenType.KeywordVersion);
            string version = Consume(TokenType.String).Value;

            PluginStatement plugin = new PluginStatement() { Name = name, Version = version };

            while (!IsAtEnd())
            {
                if (Match(TokenType.KeywordInitialize))
                {
                    Consume(TokenType.Colon);
                    plugin.Initialize.AddRange(ParseBlock());
                }
                else if (Match(TokenType.KeywordUpdate))
                {
                    Consume(TokenType.Colon);
                    plugin.Update.AddRange(ParseBlock());
                }
                else if (Match(TokenType.KeywordOnGUI))
                {
                    Consume(TokenType.Colon);
                    plugin.OnGUI.AddRange(ParseBlock());
                }
                else if (Match(TokenType.KeywordRegisterSpawnables))
                {
                    Consume(TokenType.Colon);
                    plugin.RegisterSpawnables.AddRange(ParseBlock());
                }
                else if (Match(TokenType.KeywordOnCleanup) || Match(TokenType.KeywordCleanup))
                {
                    Consume(TokenType.Colon);
                    plugin.Cleanup.AddRange(ParseBlock());
                }
                else
                {
                    Advance();
                }
            }

            return plugin;
        }

        private List<Statement> ParseBlock()
        {
            List<Statement> stmts = new List<Statement>();
            while (!IsAtEnd() && !Check(TokenType.KeywordOnLoad) && !Check(TokenType.KeywordOnCleanup))
            {
                if (Match(TokenType.KeywordPrint))
                {
                    string msg = Consume(TokenType.String).Value;
                    stmts.Add(new PrintStatement(msg));
                }
                else if (Match(TokenType.KeywordCall))
                {
                    string method = Consume(TokenType.String).Value;
                    Consume(TokenType.KeywordWith);

                    List<object> args = new List<object>();
                    while (!Check(TokenType.NewLine) && !Check(TokenType.EOF))
                    {
                        if (Match(TokenType.String))
                            args.Add(Previous().Value);
                        else if (Match(TokenType.Identifier))
                            args.Add(Previous().Value);
                        else if (Match(TokenType.Number))
                            args.Add(Convert.ToDouble(Previous().Value));
                    }

                    stmts.Add(new CallStatement(method, args));
                }
                else
                {
                    Advance();
                }
            }
            return stmts;
        }

        private bool Match(TokenType type)
        {
            if (Check(type))
            {
                Advance();
                return true;
            }
            return false;
        }

        private bool Check(TokenType type) => !IsAtEnd() && _tokens[_position].Type == type;

        private Token Consume(TokenType type)
        {
            if (!Check(type)) throw new Exception($"Expected {type} but got {_tokens[_position].Type}");
            return Advance();
        }

        private Token Advance() => _tokens[_position++];

        private bool IsAtEnd() => _position >= _tokens.Count || _tokens[_position].Type == TokenType.EOF;
    }
}
