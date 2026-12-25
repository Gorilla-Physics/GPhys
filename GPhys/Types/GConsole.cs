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
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types
{
    public class GConsole : Singleton<GConsole>
    {
        public static ConVar gphys_debug = new ConVar("gphys_debug", "0", "Enable debug visuals for GPhys. Set to 1 to enable.");
        public static ConVar gphys_ghosts = new ConVar("gphys_ghosts", "0",
            "Spawn local-only ghost players for testing (1 = on). Works in any lobby.");
        public static ConVar gphys_ghost_count = new ConVar("gphys_ghost_count", "3", "How many ghost players to spawn (no cap).");

        static GConsole()
        {
            gphys_ghosts.ValueChanged += Networking.GhostPlayers.SettingsChanged;
            gphys_ghost_count.ValueChanged += Networking.GhostPlayers.SettingsChanged;
        }

        public class Command
        {
            public string Name { get; }
            public Action<object[]> Action { get; }

            public Command(string name, Action<object[]> action)
            {
                Name = name;
                Action = action;
            }
        }

        public sealed class ConVar
        {
            private static readonly Dictionary<string, ConVar> Registry = new Dictionary<string, ConVar>(StringComparer.OrdinalIgnoreCase);

            public string Name { get; }
            public string DefaultValue { get; }
            public string Value { get; private set; }
            public string Description { get; }
            internal event Action ValueChanged;

            public ConVar(string name, string defaultValue, string description = "")
            {
                if (string.IsNullOrWhiteSpace(name))
                    throw new ArgumentException("ConVar name cannot be null or empty.", nameof(name));

                Name = name;
                DefaultValue = defaultValue ?? string.Empty;
                Value = DefaultValue;
                Description = description ?? string.Empty;

                Registry[name] = this;
            }

            public int GetInt()
            {
                return int.TryParse(Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result)
                    ? result
                    : 0;
            }

            public float GetFloat()
            {
                return float.TryParse(Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
                    ? result
                    : 0f;
            }

            public bool GetBool()
            {
                if (string.Equals(Value, "1", StringComparison.OrdinalIgnoreCase))
                    return true;

                if (string.Equals(Value, "0", StringComparison.OrdinalIgnoreCase))
                    return false;

                return bool.TryParse(Value, out var result) && result;
            }

            public string GetString()
            {
                return Value;
            }

            public void SetInt(int newValue)
            {
                SetString(newValue.ToString(CultureInfo.InvariantCulture));
            }

            public void SetFloat(float newValue)
            {
                SetString(newValue.ToString(CultureInfo.InvariantCulture));
            }

            public void SetString(string newValue)
            {
                newValue ??= string.Empty;
                if (Value == newValue) return;
                Value = newValue;
                ValueChanged?.Invoke();
            }

            public void SetValue(string newValue)
            {
                SetString(newValue);
            }

            public void Reset() => SetString(DefaultValue);

            public static ConVar Find(string name)
            {
                if (string.IsNullOrWhiteSpace(name))
                    return null;

                Registry.TryGetValue(name, out var conVar);
                return conVar;
            }

            public static bool Exists(string name)
            {
                return !string.IsNullOrWhiteSpace(name) && Registry.ContainsKey(name);
            }

            public static IEnumerable<ConVar> GetAll()
            {
                return Registry.Values;
            }
        }

        public enum LogLevel
        {
            Info,
            Warning,
            Error
        }

        public Dictionary<string, Command> commands = new Dictionary<string, Command>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, UnityEngine.InputSystem.Key> bindings = new Dictionary<string, UnityEngine.InputSystem.Key>(); // command and keyboard key

        public TextMeshProUGUI consoleOutput
        {
            get
            {
                if (VRGUI.Instance != null && VRGUI.Instance.ConsoleText != null)
                    return VRGUI.Instance.ConsoleText;

                return null;
            }
        }

        private void Awake()
        {
            RegisterBuiltInCommands();
        }

        private void RegisterBuiltInCommands()
        {
            RegisterCommand("help", args =>
            {
                var allCommands = commands.Keys.OrderBy(x => x).ToList();
                var allConVars = ConVar.GetAll().Select(x => x.Name).OrderBy(x => x).ToList();

                Log("Commands:");
                foreach (var command in allCommands)
                    Log($"  {command}");

                Log("ConVars:");
                foreach (var conVar in allConVars)
                    Log($"  {conVar}");
            });

            RegisterCommand("bind", args =>
            {
                if (args.Length < 2)
                {
                    Log("Usage: bind <command> <key>", LogLevel.Warning);
                    return;
                }
                string commandName = args[1]?.ToString() ?? string.Empty;
                string keyName = args[0]?.ToString() ?? string.Empty;
                if (!Enum.TryParse<UnityEngine.InputSystem.Key>(keyName, true, out var key))
                {
                    Log($"Invalid key name: '{keyName}'.", LogLevel.Warning);
                    return;
                }
                bindings[commandName] = key;
                Log($"Bound command '{commandName}' to key '{key}'.");
            });

            RegisterCommand("find", args =>
            {
                if (args.Length == 0)
                {
                    Log("Usage: find <text>", LogLevel.Warning);
                    return;
                }

                string search = args[0]?.ToString() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(search))
                {
                    Log("Usage: find <text>", LogLevel.Warning);
                    return;
                }

                var matchingCommands = commands.Keys
                    .Where(x => x.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(x => x)
                    .ToList();

                var matchingConVars = ConVar.GetAll()
                    .Where(x => x.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(x => x.Name)
                    .ToList();

                if (matchingCommands.Count == 0 && matchingConVars.Count == 0)
                {
                    Log($"No commands or convars found matching '{search}'.", LogLevel.Warning);
                    return;
                }

                foreach (var command in matchingCommands)
                    Log($"cmd  {command}");

                foreach (var conVar in matchingConVars)
                    Log($"cvar {conVar.Name} = \"{conVar.Value}\"");
            });

            RegisterCommand("cvarlist", args =>
            {
                foreach (var conVar in ConVar.GetAll().OrderBy(x => x.Name))
                    Log($"{conVar.Name} = \"{conVar.Value}\" (default \"{conVar.DefaultValue}\")");
            });
        }

        public List<string> GetAutofillTextAndValues(string value)
        {
            var results = new List<string>();
            if (string.IsNullOrWhiteSpace(value))
                return results;

            foreach (var cmd in commands.Keys)
            {
                if (cmd.StartsWith(value, StringComparison.OrdinalIgnoreCase))
                    results.Add(cmd);
            }

            foreach (var conVar in ConVar.GetAll())
            {
                if (conVar.Name.StartsWith(value, StringComparison.OrdinalIgnoreCase))
                    results.Add(conVar.Name + " " + conVar.Value ?? conVar.DefaultValue ?? string.Empty);
            }

            return results
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToList();
        }

        private static object ParseArg(string arg)
        {
            if (int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i))
                return i;

            if (float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
                return f;

            if (bool.TryParse(arg, out bool b))
                return b;

            return arg;
        }

        private static (string commandName, object[] args) ParseInput(string input)
        {
            var matches = Regex.Matches(input, @"[""].+?[""]|[^ ]+");
            var parts = new List<string>();

            foreach (Match match in matches)
            {
                string val = match.Value;
                if (val.StartsWith("\"") && val.EndsWith("\""))
                    val = val.Substring(1, val.Length - 2);

                parts.Add(val);
            }

            if (parts.Count == 0)
                return (string.Empty, Array.Empty<object>());

            string commandName = parts[0];
            var args = new object[parts.Count - 1];

            for (int i = 1; i < parts.Count; i++)
                args[i - 1] = ParseArg(parts[i]);

            return (commandName, args);
        }

        // the line before it gets chopped into arguments. lua_run needs its quotes.
        internal static string CurrentInput { get; private set; }

        public void OnCommandEntered(string value)
        {
            Log(value, LogLevel.Info, wasCommand: true);
            CurrentInput = value;

            var (commandName, args) = ParseInput(value);
            if (string.IsNullOrEmpty(commandName))
            {
                Log("No command entered.", LogLevel.Warning);
                return;
            }

            if (commands.TryGetValue(commandName, out Command command))
            {
                try
                {
                    command.Action.Invoke(args);
                }
                catch (Exception ex)
                {
                    Log($"Error executing command {commandName}: {ex.Message}", LogLevel.Error);
                }

                return;
            }

            var conVar = ConVar.Find(commandName);
            if (conVar != null)
            {
                if (args.Length == 0)
                {
                    Log($"{conVar.Name} = \"{conVar.Value}\" (default \"{conVar.DefaultValue}\")");
                    if (!string.IsNullOrWhiteSpace(conVar.Description))
                        Log($"  {conVar.Description}");
                }
                else
                {
                    string newValue = string.Join(" ", args.Select(x => x?.ToString() ?? string.Empty));
                    conVar.SetValue(newValue);
                    Log($"{conVar.Name} set to \"{conVar.Value}\"");
                }

                return;
            }

            Log($"Unknown command: {commandName}", LogLevel.Warning);
        }

        public void RegisterCommand(string name, Action<object[]> action)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                Log("Command name cannot be null or empty.", LogLevel.Error);
                return;
            }

            if (action == null)
            {
                Log($"Command {name} has a null action.", LogLevel.Error);
                return;
            }

            if (commands.ContainsKey(name))
            {
                Log($"Command {name} is already registered.", LogLevel.Warning);
                return;
            }

            commands[name] = new Command(name, action);
        }

        public void UnregisterCommand(string name)
        {
            if (!commands.ContainsKey(name))
            {
                Log($"Command {name} is not registered.", LogLevel.Warning);
                return;
            }

            commands.Remove(name);
        }

        public void LateUpdate()
        {
            if (VRGUI.Instance != null && VRGUI.Instance.ConsoleInput != null && VRGUI.Instance.ConsoleInput.isFocused)
                return;
            for(int i = bindings.Count - 1; i >= 0; i--)
            {
                var binding = bindings.ElementAt(i);
                if (Keyboard.current[binding.Value].wasPressedThisFrame)
                {
                    OnCommandEntered(binding.Key);
                }
            }
        }

        public void Log(string message, LogLevel level = LogLevel.Info, bool wasCommand = false)
        {
            GPhys.Log.Info($"[GConsole] {message}");

            if (consoleOutput == null)
            {
                GPhys.Log.Warn("Console output TextMeshProUGUI is not set.");
                return;
            }

            string colorTag = level switch
            {
                LogLevel.Info => "<color=white>",
                LogLevel.Warning => "<color=yellow>",
                LogLevel.Error => "<color=red>",
                _ => "<color=white>"
            };

            string prefix = wasCommand ? "] " : "";
            string shown = consoleOutput.text;
            if (shown.Length > 20000) shown = shown.Substring(shown.IndexOf('\n', shown.Length - 10000) + 1);
            consoleOutput.text = $"{shown}{prefix}{colorTag}{message}</color>\n";
        }
    }
}