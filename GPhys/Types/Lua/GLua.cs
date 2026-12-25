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

using GPhys.Abstracts;
using GPhys.PhysNetwork;
using MoonSharp.Interpreter;
using Photon.Pun;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GPhys.Types.Lua
{
    public class GLua : Singleton<GLua>
    {
        internal sealed class Hook
        {
            public string Id;
            public DynValue Function;
            public GLuaAddon Owner;
            public int Failures;
        }

        const int FAILURES_BEFORE_GIVING_UP = 10;

        internal static readonly List<GLuaAddon> Addons = new List<GLuaAddon>();
        internal static string Root;

        static readonly Dictionary<string, Hook[]> hooks = new Dictionary<string, Hook[]>(StringComparer.Ordinal);

        GLuaAddon console;
        bool ready, editorOpen;
        string editorText = "";
        float nextFileCheck;
        bool wasAllowed = true;
        readonly HashSet<GameObject> knownObjects = new HashSet<GameObject>();

        internal static bool Allowed => (!PhotonNetwork.InRoom || ModdingLockedMeasures.isInModdedLobby) && !GLuaPermission.Showing;

        internal static string FindRoot(string file)
        {
            string folder = Path.GetDirectoryName(Path.GetFullPath(file));
            for (string at = folder; at != null; at = Path.GetDirectoryName(at))
                if (Path.GetFileName(at).Equals("GPhysPlugins", StringComparison.OrdinalIgnoreCase)) return at;
            return folder;
        }

        internal static string AddonOf(string file, string root)
        {
            bool pack = GLuaPack.Is(file);
            if (!file.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) && !pack) return null;
            file = Path.GetFullPath(file);
            root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
            if (Path.GetFileName(file).StartsWith("_")) return null;
            string start = null, top = null;
            for (string at = Path.GetDirectoryName(file); at != null && at.Length > root.Length; at = Path.GetDirectoryName(at))
            {
                string part = Path.GetFileName(at);
                if (part.StartsWith("_") || part.StartsWith(".") || part.Equals("data", StringComparison.OrdinalIgnoreCase)) return null;
                if (File.Exists(Path.Combine(at, "init.lua"))) start = Path.Combine(at, "init.lua");
                top = at;
            }
            if (pack) return start == null ? file : null;
            return start ?? top ?? file;
        }

        internal static bool IsAddon(string path)
        {
            if (Directory.Exists(path)) return Directory.GetFiles(path, "*.lua", SearchOption.AllDirectories).Any(f => string.Equals(AddonOf(f, FindRoot(path)), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase));
            return File.Exists(path) && string.Equals(AddonOf(path, FindRoot(path)), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase);
        }

        public void Init()
        {
            if (ready) return;
            ready = true;
            GLuaTypes.Setup();
            var commands = GConsole.Instance;
            commands.RegisterCommand("lua_run", _ =>
            {
                string line = GConsole.CurrentInput ?? "";
                int space = line.IndexOf(' ');
                if (space < 0) commands.Log("Usage: lua_run <code>", GConsole.LogLevel.Warning);
                else RunString(line.Substring(space + 1));
            });
            commands.RegisterCommand("lua_reload", args =>
            {
                string wanted = args.Length > 0 ? args[0].ToString() : null;
                foreach (var addon in Addons.ToArray())
                    if (addon.Path != null && (wanted == null || addon.PluginName.Equals(wanted, StringComparison.OrdinalIgnoreCase) || addon.FileName.Equals(wanted, StringComparison.OrdinalIgnoreCase)))
                        addon.Reload();
                PluginLoader.Refresh(Plugin.Instance);
            });
            commands.RegisterCommand("lua_list", _ =>
            {
                foreach (var addon in Addons.Where(a => a.Path != null))
                    commands.Log($"{addon.PluginName} v{addon.Version} by {addon.Author}{(addon.WaitingForAnswer ? " (waiting for your OK)" : addon.Failed ? " (broken)" : addon.FullAccess ? " (full access)" : "")}");
                foreach (string file in GLuaAddon.Disabled) commands.Log($"{file} (turned off)");
            });
            commands.RegisterCommand("lua_pack", args =>
            {
                string root = Path.GetFullPath(PluginLoader.AddonFolder), wanted = string.Join(" ", args);
                string folder = wanted.Length == 0 ? "" : Path.GetFullPath(Path.Combine(root, wanted)).TrimEnd('\\', '/');
                if (!folder.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(folder))
                {
                    commands.Log("Usage: lua_pack <folder in GPhysPlugins>", GConsole.LogLevel.Warning);
                    return;
                }
                string made;
                GLuaContents what;
                try { made = GLuaPack.Make(folder, out what); }
                catch (Exception e) when (e is ScriptRuntimeException || e is IOException || e is UnauthorizedAccessException)
                {
                    commands.Log($"couldnt pack that: {e.Message}", GConsole.LogLevel.Error);
                    return;
                }
                commands.Log($"packed {what.Scripts.Count} scripts and {what.Assets.Count} other files into {Path.GetFileName(made)}, {Math.Max(1, new FileInfo(made).Length / 1024)} KB");
                if (what.LeftOut.Count > 0) commands.Log($"left out: {string.Join(", ", what.LeftOut.Take(10))}{(what.LeftOut.Count > 10 ? $" and {what.LeftOut.Count - 10} more" : "")}", GConsole.LogLevel.Warning);
                foreach (var addon in Addons.Where(a => a.Path != null && (Path.GetFullPath(a.Path) + Path.DirectorySeparatorChar).StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)).ToArray())
                {
                    PluginLoader.SetLuaAddonEnabled(addon.Path, false, Plugin.Instance);
                    commands.Log($"turned {addon.FileName} off, the pack has it now");
                }
                PluginLoader.Refresh(Plugin.Instance);
            });
            commands.RegisterCommand("lua_unpack", args =>
            {
                string root = Path.GetFullPath(PluginLoader.AddonFolder), wanted = string.Join(" ", args);
                string file = wanted.Length == 0 ? "" : Path.GetFullPath(Path.Combine(root, GLuaPack.Is(wanted) ? wanted : wanted + ".gpa"));
                if (!file.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
                {
                    commands.Log("Usage: lua_unpack <.gpa in GPhysPlugins>", GConsole.LogLevel.Warning);
                    return;
                }
                try { commands.Log($"unpacked into {Path.GetFileName(GLuaPack.Unmake(file))}. nothing in there runs while the name starts with _"); }
                catch (Exception e) when (e is ScriptRuntimeException || e is IOException || e is UnauthorizedAccessException) { commands.Log($"couldnt unpack that: {e.Message}", GConsole.LogLevel.Error); }
            });
            commands.RegisterCommand("lua_untrust", args =>
            {
                string wanted = string.Join(" ", args);
                var addon = Addons.Find(a => a.Path != null && (a.FileName.Equals(wanted, StringComparison.OrdinalIgnoreCase) || a.PluginName.Equals(wanted, StringComparison.OrdinalIgnoreCase)));
                commands.Log(addon != null && addon.TakeBackYes() ? $"{addon.PluginName} doesnt have full access anymore." : "Usage: lua_untrust <addon that has full access>");
            });
            commands.RegisterCommand("lua_editor", _ => editorOpen = !editorOpen);

            GPCallbacks.Instance.AddCallback(CallBackType.OnJoinedRoom, () => RunHook("JoinedRoom"));
            GPCallbacks.Instance.AddCallback(CallBackType.OnLeftRoom, () => RunHook("LeftRoom"));
            GPCallbacks.Instance.AddCallback<Photon.Realtime.Player>(CallBackType.OnPlayerEnteredRoom, p => RunHook("PlayerJoined", p?.NickName));
            GPCallbacks.Instance.AddCallback<Photon.Realtime.Player>(CallBackType.OnPlayerLeftRoom, p => RunHook("PlayerLeft", p?.NickName));
        }

        public DynValue RunString(string code)
        {
            Init();
            if (console == null)
            {
                console = new GLuaAddon(null);
                console.Initialize(Plugin.Instance);
            }
            var result = console.RunCode(code);
            ShowResult(result);
            return result;
        }

        internal void ShowResult(DynValue result)
        {
            if (result != null && !result.IsNil() && result.Type != DataType.Void) Print(console.Describe(result));
        }

        internal static void Print(string text, GConsole.LogLevel level = GConsole.LogLevel.Info)
        {
            var output = GConsole.Instance;
            if (output && output.consoleOutput) output.Log(text, level);
            else if (level == GConsole.LogLevel.Error) Log.Error(text);
            else if (level == GConsole.LogLevel.Warning) Log.Warn(text);
            else Log.Info(text);
        }

        internal static void AddHook(string name, string id, DynValue function, GLuaAddon owner)
        {
            RemoveHook(name, id, owner);
            hooks.TryGetValue(name, out var now);
            hooks[name] = (now ?? Array.Empty<Hook>()).Append(new Hook { Id = id, Function = function, Owner = owner }).ToArray();
        }

        internal static void RemoveHook(string name, string id, GLuaAddon owner)
        {
            if (hooks.TryGetValue(name, out var now)) SetHooks(name, now.Where(h => h.Id != id || h.Owner != owner).ToArray());
        }

        internal static void RemoveHooks(GLuaAddon owner)
        {
            foreach (string name in hooks.Keys.ToArray()) SetHooks(name, hooks[name].Where(h => h.Owner != owner).ToArray());
        }

        static void SetHooks(string name, Hook[] list)
        {
            if (list.Length == 0) hooks.Remove(name);
            else hooks[name] = list;
        }

        internal static bool HasHook(string name) => hooks.ContainsKey(name);


        internal static DynValue RunHook(string name, params object[] args) => RunHook(name, null, args);

        internal static DynValue RunHook(string name, GLuaAddon only, object[] args)
        {
            if (!hooks.TryGetValue(name, out var list) || !Allowed) return DynValue.Nil;
            foreach (var hook in list)
            {
                if ((only != null && hook.Owner != only) || !hook.Owner.Alive) continue;
                var values = new DynValue[args.Length];
                for (int i = 0; i < args.Length; i++) values[i] = hook.Owner.ToLua(args[i]);
                var result = hook.Owner.Invoke(hook.Function, $"hook {name}", values);
                if (result == null)
                {
                    if (++hook.Failures < FAILURES_BEFORE_GIVING_UP) continue;
                    RemoveHook(name, hook.Id, hook.Owner);
                    Print($"[Lua] {hook.Owner.PluginName}: hook {name} \"{hook.Id}\" keeps breaking, so its gone until you fix it.", GConsole.LogLevel.Error);
                    continue;
                }
                hook.Failures = 0;
                if (!result.IsNil() && result.Type != DataType.Void) return result.Type == DataType.Tuple ? result.Tuple[0] : result;
            }
            return DynValue.Nil;
        }

        internal static float FilterDamage(string hook, float amount, params object[] args)
        {
            if (!HasHook(hook)) return amount;
            var answer = RunHook(hook, args);
            if (answer.Type == DataType.Boolean && !answer.Boolean) return 0f;
            return answer.Type == DataType.Number && !double.IsNaN(answer.Number) ? Mathf.Max(0f, (float)answer.Number) : amount;
        }

        void Update()
        {
            if (!ready) return;
            foreach (var addon in Addons.ToArray()) addon.HandleRefusal();
            if (GLuaPermission.Showing) return;
            if (wasAllowed != Allowed)
            {
                wasAllowed = Allowed;
                if (!wasAllowed && Addons.Any(a => a.Path != null)) Print("[Lua] addons are paused, this isnt a modded lobby.", GConsole.LogLevel.Warning);
            }
            console?.Update();
            GLuaWeapon.HandOut();
            if (HasHook("ObjectSpawned") && Plugin.Instance) FindNewObjects();
            if (Time.unscaledTime < nextFileCheck) return;
            nextFileCheck = Time.unscaledTime + 1f;
            foreach (var addon in Addons.ToArray())
                if (addon.FilesChanged()) addon.Reload();
        }

        void FindNewObjects()
        {
            var all = Plugin.Instance.createdObjects;
            if (knownObjects.Count > all.Count + 64) knownObjects.RemoveWhere(o => !o);
            for (int i = 0; i < all.Count; i++)
                if (all[i] && knownObjects.Add(all[i])) RunHook("ObjectSpawned", all[i]);
        }

        void FixedUpdate()
        {
            if (HasHook("FixedThink")) RunHook("FixedThink");
        }

        void OnGUI()
        {
            if (HasHook("HUDPaint")) RunHook("HUDPaint");
            if (!editorOpen) return;
            GUI.Box(new Rect(10, 10, 520, 300), "lua");
            editorText = GUI.TextArea(new Rect(20, 35, 500, 230), editorText);
            if (GUI.Button(new Rect(20, 272, 100, 30), "Run")) RunString(editorText);
            if (GUI.Button(new Rect(130, 272, 100, 30), "Close")) editorOpen = false;
        }
    }
}
