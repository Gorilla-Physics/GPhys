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
using System.Linq;
using System.Text;

namespace GPhys.Types
{
    public class CFGParser
    {
        public class ConfigLine
        {
            public string Key;
            public string Value;
            public List<string> PreComments = new List<string>(); // comments above this line
            public string InlineComment; // comment after the '='
        }

        public class Section
        {
            public string Name;
            public List<ConfigLine> Lines = new List<ConfigLine>();
            public List<string> PreComments = new List<string>(); // comments above the section
        }

        private readonly Dictionary<string, Section> sections = new Dictionary<string, Section>();
        private readonly string configPath;

        public CFGParser(string configFilePath)
        {
            configPath = configFilePath;
            ParseConfig();
        }

        public IEnumerable<ConfigLine> GetLines(string section)
        {
            if (sections.TryGetValue(section, out var sec))
                return sec.Lines;
            return Enumerable.Empty<ConfigLine>();
        }

        private void ParseConfig()
        {
            if (!File.Exists(configPath))
                return;

            Section currentSection = null;
            string[] lines = File.ReadAllLines(configPath);

            List<string> pendingComments = new List<string>();

            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();

                if (string.IsNullOrEmpty(line))
                {
                    pendingComments.Add(""); // blank lines are people too
                    continue;
                }

                if (line.StartsWith("#"))
                {
                    pendingComments.Add(line);
                    continue;
                }

                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    string sectionName = line.Substring(1, line.Length - 2).Trim();
                    currentSection = new Section { Name = sectionName };
                    currentSection.PreComments.AddRange(pendingComments);
                    pendingComments.Clear();
                    sections[sectionName] = currentSection;
                    continue;
                }

                if (line.Contains("=") && currentSection != null)
                {
                    string[] parts = line.Split(new[] { '=' }, 2);
                    string key = parts[0].Trim();
                    string valuePart = parts[1].Trim();

                    string inlineComment = null;
                    int commentIndex = valuePart.IndexOf('#');
                    if (commentIndex >= 0)
                    {
                        inlineComment = valuePart.Substring(commentIndex).Trim();
                        valuePart = valuePart.Substring(0, commentIndex).Trim();
                    }

                    var configLine = new ConfigLine
                    {
                        Key = key,
                        Value = valuePart,
                        InlineComment = inlineComment,
                        PreComments = new List<string>(pendingComments)
                    };

                    pendingComments.Clear();
                    currentSection.Lines.Add(configLine);
                }
                else
                {
                    // cant tell what this is so its a comment now
                    pendingComments.Add(line);
                }
            }
        }

        public IEnumerable<string> GetSections() => sections.Keys.ToList();

        public IEnumerable<string> GetKeys(string section)
        {
            if (sections.ContainsKey(section))
                return sections[section].Lines.Select(l => l.Key);
            return Enumerable.Empty<string>();
        }

        public string GetValue(string section, string key, string defaultValue = "")
        {
            if (sections.ContainsKey(section))
            {
                var line = sections[section].Lines.FirstOrDefault(l => l.Key == key);
                if (line != null)
                    return line.Value;
            }
            return defaultValue;
        }

        public bool GetBool(string section, string key, bool defaultValue = false)
        {
            string value = GetValue(section, key);
            return string.IsNullOrEmpty(value) ? defaultValue : value.ToLower() == "true";
        }

        public int GetInt(string section, string key, int defaultValue = 0)
        {
            string value = GetValue(section, key);
            return int.TryParse(value, out int result) ? result : defaultValue;
        }

        public float GetFloat(string section, string key, float defaultValue = 0f)
        {
            string value = GetValue(section, key);
            return float.TryParse(value, out float result) ? result : defaultValue;
        }

        public T GetEnum<T>(string section, string key, T defaultValue) where T : struct, Enum
        {
            string value = GetValue(section, key);
            if (Enum.TryParse<T>(value, true, out T result))
                return result;
            return defaultValue;
        }

        public void SetValue(string section, string key, string value, string comment = null)
        {
            if (!sections.ContainsKey(section))
                sections[section] = new Section { Name = section };

            var sectionObj = sections[section];
            var line = sectionObj.Lines.FirstOrDefault(l => l.Key == key);
            if (line != null)
            {
                line.Value = value;
                if (comment != null)
                    line.InlineComment = comment;
            }
            else
            {
                sectionObj.Lines.Add(new ConfigLine
                {
                    Key = key,
                    Value = value,
                    InlineComment = comment
                });
            }
        }

        public void Save(string path = null)
        {
            string savePath = path ?? configPath;
            using (StreamWriter writer = new StreamWriter(savePath, false, Encoding.UTF8))
            {
                var all = sections.Values.ToList();
                for (int index = 0; index < all.Count; index++)
                {
                    var section = all[index];
                    int skip = index > 0 && section.PreComments.Count > 0 && section.PreComments[0].Length == 0 ? 1 : 0;
                    foreach (var c in section.PreComments.Skip(skip))
                        writer.WriteLine(c);

                    writer.WriteLine($"[{section.Name}]");

                    foreach (var line in section.Lines)
                    {
                        foreach (var c in line.PreComments)
                            writer.WriteLine(c);

                        if (!string.IsNullOrEmpty(line.InlineComment))
                            writer.WriteLine($"{line.Key} = {line.Value} {line.InlineComment}");
                        else
                            writer.WriteLine($"{line.Key} = {line.Value}");
                    }

                    writer.WriteLine();
                }
            }
        }
    }
}
