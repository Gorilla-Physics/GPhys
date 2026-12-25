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

using MoonSharp.Interpreter;
using MoonSharp.Interpreter.Tree;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GPhys.Types.Lua
{
    internal enum GLuaRisk { Hidden, AnyCode, Programs, Files, Account, Internet, Recording, Online, Game, Other }

    internal sealed class GLuaUse
    {
        internal string What, Where;
        internal GLuaRisk Risk;
    }

    internal static class GLuaAccess
    {
        internal static string Explain(GLuaRisk risk) => risk switch
        {
            GLuaRisk.Hidden => "Hides part of what it does, so this list may be missing things. Be extra careful.",
            GLuaRisk.AnyCode => "Can load and run any code, and hide what it's really doing. It could install a virus.",
            GLuaRisk.Programs => "Can start programs or call into Windows. It could install a virus.",
            GLuaRisk.Files => "Can read, change or delete files on your PC. It could steal your files or plant a virus.",
            GLuaRisk.Account => "Can touch your Gorilla Tag or Steam account. It could get you banned or lose you the account.",
            GLuaRisk.Internet => "Can download things and send your information to somebody else.",
            GLuaRisk.Recording => "Can record your microphone, camera or screen.",
            GLuaRisk.Online => "Can change how you play online with other people. It could get you banned.",
            GLuaRisk.Game => "Can change anything inside GPhys. It could break your game until you restart.",
            _ => "Not on GPhys's safe list, so nobody has checked what it can do.",
        };

        internal static string Sum(IEnumerable<GLuaUse> uses)
        {
            var risks = new HashSet<GLuaRisk>(uses.Select(u => u.Risk));
            var could = new List<string>();
            if (risks.Contains(GLuaRisk.AnyCode) || risks.Contains(GLuaRisk.Programs) || risks.Contains(GLuaRisk.Files)) could.Add("give you a virus");
            if (risks.Contains(GLuaRisk.AnyCode) || risks.Contains(GLuaRisk.Files)) could.Add("steal or delete your files");
            if (risks.Contains(GLuaRisk.Account)) could.Add("take your account");
            if (risks.Contains(GLuaRisk.Account) || risks.Contains(GLuaRisk.Online)) could.Add("get you banned");
            if (risks.Contains(GLuaRisk.Recording)) could.Add("record you");
            if (risks.Contains(GLuaRisk.Internet)) could.Add("send your information to somebody");
            if (could.Count == 0) return risks.Contains(GLuaRisk.Game) ? "This could break your game until you restart." : "This uses things nobody has checked.";
            string last = could[could.Count - 1];
            return "This could " + (could.Count == 1 ? last : string.Join(", ", could.Take(could.Count - 1)) + " and " + last) + "!";
        }

        internal static GLuaRisk RiskOf(Type type, string member = null)
        {
            if (member != null && GLuaTypes.IsHidden(member)) return GLuaRisk.AnyCode;
            string space = type.Namespace ?? "", name = type.Name;
            bool In(params string[] roots) => roots.Any(r => space == r || space.StartsWith(r + "."));
            if (In("System.Reflection", "System.Linq.Expressions", "System.Runtime.InteropServices", "System.Runtime.Loader", "HarmonyLib", "MonoMod", "Mono", "Microsoft.CSharp", "System.CodeDom", "MoonSharp") ||
                (space == "System" && (name == "Type" || name == "Activator" || name == "AppDomain" || name == "Delegate")) ||
                (space == "UnityEngine" && name.StartsWith("AssetBundle"))) return GLuaRisk.AnyCode;
            if (In("System.Diagnostics", "System.Management") || (space == "System" && name == "Environment") || (space == "UnityEngine" && name == "Application")) return GLuaRisk.Programs;
            if (In("System.IO", "Microsoft.Win32", "UnityEngine.Windows", "BepInEx") || name == "PlayerPrefs") return GLuaRisk.Files;
            if (In("PlayFab", "Steamworks", "GorillaNetworking", "Oculus.Platform")) return GLuaRisk.Account;
            if (In("System.Net", "UnityEngine.Networking", "WebSocketSharp", "NativeWebSocket") || (space == "UnityEngine" && (name == "WWW" || name == "WWWForm" || name == "Ping"))) return GLuaRisk.Internet;
            if (name == "Microphone" || name.StartsWith("WebCam") || name == "ScreenCapture" || In("Photon.Voice")) return GLuaRisk.Recording;
            if (In("Photon", "ExitGames", "Fusion", "GPhys.PhysNetwork", "GPhys.Types.Networking")) return GLuaRisk.Online;
            if (In("GPhys")) return GLuaRisk.Game;
            return type.Assembly.GetName().Name == "Assembly-CSharp" ? GLuaRisk.Online : GLuaRisk.Other;
        }

        internal static GLuaUse Use(Type type, string member, string where)
        {
            string what = type.FullName.Replace('+', '.');
            return new GLuaUse { What = string.IsNullOrEmpty(member) ? what : what + "." + member, Where = where, Risk = RiskOf(type, member) };
        }

        internal sealed class Report
        {
            internal readonly List<GLuaUse> Uses = new List<GLuaUse>();
            internal readonly List<GLuaUse> Hidden = new List<GLuaUse>();
            internal List<GLuaUse> Everything => Uses.Count > 0 ? Hidden.Concat(Uses).ToList() : Uses;
            internal readonly Dictionary<string, string> About = new Dictionary<string, string>();
            internal readonly HashSet<string> Names = new HashSet<string>();
            internal readonly List<string> Includes = new List<string>();
        }

        static List<Token> Tokens(string code)
        {
            var tokens = new List<Token>();
            var lexer = new Lexer(0, code, true);
            for (lexer.Next(); lexer.Current.Type != TokenType.Eof; lexer.Next())
            {
                tokens.Add(lexer.Current);
                if (tokens.Count > 500000) break;
            }
            return tokens;
        }

        internal static void Read(string code, string file, Report report)
        {
            List<Token> t;
            try { t = Tokens(code); }
            catch (InterpreterException) { return; }

            TokenType Kind(int i) => i >= 0 && i < t.Count ? t[i].Type : TokenType.Eof;
            bool Dotted(int i) => Kind(i) == TokenType.Dot || Kind(i) == TokenType.Colon;
            var aliases = new Dictionary<string, string>();
            var spaces = new List<string>();
            var own = report.Names;

            for (int i = 0; i < t.Count; i++)
            {
                if (Kind(i) != TokenType.Name || Dotted(i - 1)) continue;
                if (Kind(i + 1) == TokenType.Op_Assignment || Kind(i - 1) == TokenType.Local || Kind(i - 1) == TokenType.Function) own.Add(t[i].Text);
                int text = Kind(i + 1) == TokenType.Brk_Open_Round ? i + 2 : i + 1;
                if (Kind(text) != TokenType.String && Kind(text) != TokenType.String_Long) continue;
                if (t[i].Text == "ReferenceNamespace") spaces.Add(t[text].Text);
                else if (t[i].Text == "include" || t[i].Text == "require" || t[i].Text == "using" || t[i].Text == "ReferenceLua") report.Includes.Add(t[text].Text);
            }

            void Hides(int i, string what) => report.Hidden.Add(new GLuaUse { What = what, Where = $"{file} line {t[i].FromLine}", Risk = GLuaRisk.Hidden });
            bool PlainKey(int i) => (Kind(i + 1) == TokenType.String || Kind(i + 1) == TokenType.String_Long) && Kind(i + 2) == TokenType.Brk_Close_Square;

            for (int i = 0; i < t.Count; i++)
            {
                if (Kind(i) == TokenType.Name && !Dotted(i - 1))
                {
                    if (t[i].Text == "_G" && !Dotted(i + 1) && !(Kind(i + 1) == TokenType.Brk_Open_Square && PlainKey(i + 1))) Hides(i, "a name it puts together while running");
                    if (t[i].Text == "load" || t[i].Text == "loadstring") Hides(i, "code it puts together while running");
                }
                if (Dotted(i) && Kind(i + 1) == TokenType.Name && GLuaTypes.IsHidden(t[i + 1].Text))
                    report.Uses.Add(new GLuaUse { What = t[i + 1].Text + "()", Where = $"{file} line {t[i + 1].FromLine}", Risk = GLuaRisk.AnyCode });
                if (Kind(i) != TokenType.Name || Dotted(i - 1)) continue;

                if (t[i].Text == "ADDON" && Kind(i + 1) == TokenType.Op_Assignment && Kind(i + 2) == TokenType.Brk_Open_Curly)
                {
                    int depth = 1;
                    for (int k = i + 3; k < t.Count && depth > 0; k++)
                    {
                        if (Kind(k) == TokenType.Brk_Open_Curly) depth++;
                        else if (Kind(k) == TokenType.Brk_Close_Curly) depth--;
                        else if (depth == 1 && Kind(k) == TokenType.Name && Kind(k + 1) == TokenType.Op_Assignment && (Kind(k + 2) == TokenType.String || Kind(k + 2) == TokenType.String_Long))
                            report.About[t[k].Text] = t[k + 2].Text;
                    }
                }

                int first = i;
                var parts = new List<string> { t[i].Text };
                while (Dotted(i + 1) && Kind(i + 2) == TokenType.Name)
                {
                    parts.Add(t[i + 2].Text);
                    i += 2;
                    if (GLuaTypes.IsHidden(t[i].Text)) report.Uses.Add(new GLuaUse { What = t[i].Text + "()", Where = $"{file} line {t[i].FromLine}", Risk = GLuaRisk.AnyCode });
                }
                bool aliased = aliases.TryGetValue(parts[0], out string real);
                if (!aliased && own.Contains(parts[0])) continue;
                if (aliased)
                {
                    parts.RemoveAt(0);
                    parts.InsertRange(0, real.Split('.'));
                }
                var type = GLuaTypes.Resolve(parts, spaces, out int used);
                if (type == null && !GLuaTypes.NamespaceExists(string.Join(".", parts))) continue;
                if (type == null && Kind(i + 1) == TokenType.Brk_Open_Square) Hides(first, string.Join(".", parts) + "[...]");
                if (Kind(first - 1) == TokenType.Op_Assignment && Kind(first - 2) == TokenType.Name && !Dotted(first - 3) && (type == null || used == parts.Count) && !Dotted(i + 1) && Kind(i + 1) != TokenType.Brk_Open_Round)
                    aliases[t[first - 2].Text] = type == null ? string.Join(".", parts) : type.FullName.Replace('+', '.');
                if (type == null || GLuaTypes.IsAllowed(type)) continue;
                report.Uses.Add(Use(type, used < parts.Count ? parts[used] : null, $"{file} line {t[first].FromLine}"));
            }
        }
    }

    internal static class GLuaTrust
    {
        static Dictionary<string, HashSet<GLuaRisk>> known;
        static string FilePath => Path.Combine(BepInEx.Paths.ConfigPath, "GPhys.TrustedLua.txt");

        static Dictionary<string, HashSet<GLuaRisk>> Known
        {
            get
            {
                if (known != null) return known;
                known = new Dictionary<string, HashSet<GLuaRisk>>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    if (File.Exists(FilePath))
                        foreach (string line in File.ReadAllLines(FilePath))
                        {
                            string[] halves = line.Split('|');
                            if (halves[0].Length == 0) continue;
                            var risks = new HashSet<GLuaRisk>();
                            foreach (string word in (halves.Length > 1 ? halves[1] : "").Split(','))
                                if (Enum.TryParse<GLuaRisk>(word, out var risk)) risks.Add(risk);
                            known[halves[0]] = risks;
                        }
                }
                catch (Exception e) { Log.Exception(e, "reading which lua addons are trusted"); }
                return known;
            }
        }

        internal static bool Has(string key) => Known.ContainsKey(key);

        internal static List<GLuaRisk> Allow(string key, IEnumerable<GLuaRisk> risks)
        {
            bool isNew = !Known.TryGetValue(key, out var had);
            if (isNew) Known[key] = had = new HashSet<GLuaRisk>();
            var added = risks.Distinct().Where(had.Add).ToList();
            if (isNew || added.Count > 0) Save();
            return added;
        }

        internal static bool Forget(string key)
        {
            if (!Known.Remove(key)) return false;
            Save();
            return true;
        }

        static void Save()
        {
            try { File.WriteAllLines(FilePath, Known.Select(k => k.Key + "|" + string.Join(",", k.Value))); }
            catch (Exception e) { Log.Exception(e, "saving which lua addons are trusted"); }
        }
    }
}
