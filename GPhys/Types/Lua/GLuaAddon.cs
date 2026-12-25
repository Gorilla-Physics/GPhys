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
using MoonSharp.Interpreter;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace GPhys.Types.Lua
{
    internal sealed class GLuaAddon : IGPhysPlugin
    {
        internal sealed class Timer
        {
            public string Name;
            public DynValue Function;
            public double Delay, Next, Left;
            public int Repeats;
            public bool Paused;
        }

        const double CALL_SECONDS = 1.0, LOAD_SECONDS = 5.0;
        static readonly Dictionary<Script, GLuaAddon> byScript = new Dictionary<Script, GLuaAddon>();
        static HashSet<string> disabled;

        readonly Dictionary<string, DateTime> files = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, DynValue> required = new Dictionary<string, DynValue>(StringComparer.OrdinalIgnoreCase);
        sealed class Unit
        {
            public string Path;
            public Table Globals;
            public bool Started;
            public readonly List<Unit> Using = new List<Unit>();
        }

        readonly Stack<string> running = new Stack<string>();
        readonly Stack<Unit> current = new Stack<Unit>();
        readonly Dictionary<string, Unit> units = new Dictionary<string, Unit>(StringComparer.OrdinalIgnoreCase);
        List<(string name, string code)> pack;
        Unit shared;
        readonly List<string> commands = new List<string>();
        internal readonly List<string> Spawnables = new List<string>();
        internal readonly Dictionary<string, Table> Entities = new Dictionary<string, Table>(StringComparer.Ordinal);
        internal readonly List<string> Namespaces = new List<string>();
        internal readonly List<Timer> Timers = new List<Timer>();
        internal double Clock { get; private set; }
        internal GLuaEffects Effects;
        internal readonly GLuaAssets Assets;
        internal readonly GLuaFiles Files;
        Transform loose;
        internal Transform Loose
        {
            get
            {
                if (loose) return loose;
                loose = new GameObject($"lua {FileName}").transform;
                UnityEngine.Object.DontDestroyOnLoad(loose.gameObject);
                return loose;
            }
        }
        string lastError;
        float lastErrorTime;

        internal string Path { get; }
        internal string FileName => Path == null ? "console" : isDirectory ? System.IO.Path.GetFileName(Path) : IsFolder ? System.IO.Path.GetFileName(Home) : System.IO.Path.GetFileNameWithoutExtension(Path);
        bool IsFolder => System.IO.Path.GetFileName(Path).Equals("init.lua", StringComparison.OrdinalIgnoreCase);
        readonly bool isDirectory;
        string Home
        {
            get
            {
                string folder = System.IO.Path.GetDirectoryName(Path), above = System.IO.Path.GetDirectoryName(folder);
                return System.IO.Path.GetFileName(folder).Equals("lua", StringComparison.OrdinalIgnoreCase) && above != GLua.FindRoot(Path) ? above : folder;
            }
        }
        internal Script Script { get; private set; }
        bool alive;
        internal bool Alive => alive && !blocked;
        internal bool FullAccess { get; private set; }
        internal HashSet<string> Names { get; private set; } = new HashSet<string>();
        internal bool WaitingForAnswer { get; private set; }
        internal static bool Running => runningDepth > 0;
        static int runningDepth;
        bool blocked;
        readonly List<GLuaUse> refused = new List<GLuaUse>();
        GLuaAccess.Report source = new GLuaAccess.Report();
        internal bool Failed { get; private set; }

        public string PluginName => Info("Name") ?? FileName;
        public string Version => Info("Version") ?? "1.0";
        internal string Author => Info("Author") ?? "somebody";
        internal string Description => Info("Description") ?? "";

        internal GLuaAddon(string path)
        {
            Path = path;
            isDirectory = path != null && Directory.Exists(path);
            Assets = new GLuaAssets(this);
            Files = new GLuaFiles(this);
        }

        string Info(string key)
        {
            var about = Script?.Globals.RawGet("ADDON");
            if (about == null) about = units.Values.Select(u => u.Globals.RawGet("ADDON")).FirstOrDefault(a => a != null);
            var value = about?.Type == DataType.Table ? about.Table.RawGet(key) : null;
            return value?.CastToString() ?? (source.About.TryGetValue(key, out string said) ? GLuaPermission.Clean(said, 400) : null);
        }

        static string DisabledFile => System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "GPhys.DisabledLua.txt");
        internal static HashSet<string> Disabled
        {
            get
            {
                if (disabled != null) return disabled;
                disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try { if (File.Exists(DisabledFile)) disabled.UnionWith(File.ReadAllLines(DisabledFile).Where(l => l.Length > 0)); }
                catch (Exception e) { Log.Exception(e, "reading the turned off lua addons"); }
                return disabled;
            }
        }
        internal static string Key(string path)
        {
            string root = GLua.FindRoot(path);
            return System.IO.Path.GetFullPath(path).Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');
        }
        internal static bool IsDisabled(string path) => Disabled.Contains(Key(path));
        internal static void SetDisabled(string path, bool off)
        {
            if (!(off ? Disabled.Add(Key(path)) : Disabled.Remove(Key(path)))) return;
            try { File.WriteAllLines(DisabledFile, Disabled); }
            catch (Exception e) { Log.Exception(e, "saving the turned off lua addons"); }
        }

        internal static GLuaAddon Of(Script script) => script != null && byScript.TryGetValue(script, out var addon) ? addon : null;

        public void Initialize(Plugin gphysInstance)
        {
            GLua.Instance.Init();
            GLua.Addons.Add(this);
            Start();
        }

        public void RegisterSpawnables() { }
        public void OnGUI() { }

        void Start()
        {
            GLuaPermission.Drop(this);
            GLuaPermission.Hide();
            alive = true;
            Failed = blocked = WaitingForAnswer = false;
            refused.Clear();
            lastError = null;
            Clock = 0;
            Script = new Script(CoreModules.Preset_SoftSandbox | CoreModules.LoadMethods);
            byScript[Script] = this;
            units.Clear();
            running.Clear();
            current.Clear();
            shared = new Unit { Globals = Script.Globals, Started = true };
            GLuaLibrary.Install(this);
            if (Path == null) return;
            files.Clear();
            required.Clear();
            pack = null;
            if (isDirectory || IsFolder || GLuaPack.Is(Path))
            {
                void Watch(string at) => files[at] = File.GetLastWriteTimeUtc(at);
                bool inPack = !isDirectory && !IsFolder;
                if (inPack) Watch(Path);
                bool read = Guard("opening", LOAD_SECONDS, () =>
                {
                    var what = inPack ? GLuaPack.Read(Path) : GLuaPack.ReadFolder(isDirectory ? Path : Home, isDirectory, !isDirectory, Watch);
                    if (inPack || isDirectory) pack = what.Scripts.Select(f => (f.name, GLuaPack.Prepare(f.code))).ToList();
                    Files.Use(what.Assets);
                    return DynValue.True;
                }) != null;
                if (!read)
                {
                    Failed = true;
                    return;
                }
            }
            source = Inspect();
            Names = source.Names;
            FullAccess = GLuaTrust.Has(Key(Path));
            if (FullAccess)
            {
                GLuaTypes.Opened = true;
                var more = GLuaTrust.Allow(Key(Path), source.Uses.Select(u => u.Risk));
                if (more.Count > 0) GLua.Print($"[Lua] heads up, {PluginName} does more than when you said yes to it. {string.Join(" ", more.Select(GLuaAccess.Explain))} \"lua_untrust {FileName}\" takes the yes back.", GConsole.LogLevel.Warning);
            }
            else if (source.Uses.Count > 0)
            {
                Ask();
                return;
            }
            Failed = Guard("loading", LOAD_SECONDS, () =>
            {
                if (pack == null) return RunFile(Path, shared);
                var first = pack.FindIndex(f => f.name.Equals("init.lua", StringComparison.OrdinalIgnoreCase));
                if (first < 0) first = pack.FindIndex(f => f.name.Equals("lua/init.lua", StringComparison.OrdinalIgnoreCase));
                foreach (var file in first >= 0 ? pack.GetRange(first, 1) : pack.Where(f => !("/" + f.name).Contains("/_")).ToList()) Load(Path + "/" + file.name);
                return DynValue.Nil;
            }) == null;
            foreach (var unit in units.Values.Append(shared))
                foreach (var (function, hook) in new[] { ("Update", "Think"), ("FixedUpdate", "FixedThink"), ("OnGUI", "HUDPaint") })
                    if (unit.Globals.RawGet(function) is { Type: DataType.Function } old) GLua.AddHook(hook, $"global {function} {unit.Path}", old, this);
            if (!Failed) Log.Info($"lua addon {PluginName} is in");
        }

        GLuaAccess.Report Inspect()
        {
            var report = new GLuaAccess.Report();
            foreach (string bundle in Files.BundleFiles)
                report.Uses.Add(new GLuaUse { What = "a unity asset bundle", Where = $"{FileName}/{bundle}", Risk = GLuaRisk.AnyCode });
            if (pack != null)
            {
                foreach (var file in pack) GLuaAccess.Read(file.code, Key(Path) + "/" + file.name, report);
                return report;
            }
            var left = new Queue<string>();
            var read = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            left.Enqueue(Path);
            if (IsFolder)
                foreach (string file in Directory.GetFiles(System.IO.Path.GetDirectoryName(Path), "*.lua", SearchOption.AllDirectories)) left.Enqueue(file);
            string root = GLua.FindRoot(Path);
            while (left.Count > 0 && read.Count < 500)
            {
                string file = left.Dequeue();
                if (!read.Add(file)) continue;
                try
                {
                    files[file] = File.GetLastWriteTimeUtc(file);
                    report.Includes.Clear();
                    GLuaAccess.Read(GLuaPack.Prepare(File.ReadAllText(file)), file.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/'), report);
                }
                catch (IOException e) { Log.Chatty($"couldnt read {file}: {e.Message}"); }
                foreach (string name in report.Includes.ToArray())
                {
                    string at = name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) ? name : name.Replace('.', '/');
                    if (Locate(at, System.IO.Path.GetDirectoryName(file)) is { } found) left.Enqueue(found);
                }
            }
            return report;
        }

        internal void Refuse(GLuaUse use)
        {
            refused.Add(use);
            if (Path != null) blocked = true;
        }

        internal void HandleRefusal()
        {
            if (blocked && !WaitingForAnswer) Ask();
        }

        void Ask()
        {
            string key = Key(Path);
            blocked = true;
            WaitingForAnswer = true;
            Failed = false;
            Stop();
            GLua.Print($"[Lua] {PluginName} ({key}) wants full access and is waiting for your answer in the spawn menu.", GConsole.LogLevel.Warning);
            var uses = source.Everything.Concat(refused.Where(r => source.Uses.All(u => u.What != r.What))).ToList();
            GLuaPermission.Ask(new GLuaPermission.Request
            {
                Owner = this,
                Title = $"\"{GLuaPermission.Clean(PluginName, 40)}\" wants full access",
                From = $"File: {key}     Made by: {(Info("Author") == null ? "it doesn't say" : GLuaPermission.Clean(Author, 40) + " (or so it says)")}",
                Note = GLuaPermission.Clean(Info("Note"), 400),
                Uses = uses,
                Yes = () =>
                {
                    if (!FilesChanged()) GLuaTrust.Allow(key, uses.Select(u => u.Risk));
                    Reload();
                },
                No = () => PluginLoader.SetLuaAddonEnabled(Path, false, Plugin.Instance),
            });
            SpawnMenu.RefreshLuaAddons();
        }

        internal bool TakeBackYes()
        {
            if (Path == null || !GLuaTrust.Forget(Key(Path))) return false;
            Reload();
            return true;
        }

        internal bool FilesChanged()
        {
            if (Path == null) return false;
            foreach (var pair in files)
            {
                DateTime now = File.GetLastWriteTimeUtc(pair.Key);
                if (now != pair.Value && (File.Exists(pair.Key) || Directory.Exists(pair.Key))) return true;
            }
            return false;
        }

        internal void Reload()
        {
            GLua.Print($"[Lua] reloading {PluginName}");
            Stop();
            Start();
            GLuaBody.Rebind(this);
            SpawnMenu.RefreshLuaAddons();
        }

        public void Cleanup()
        {
            GLuaPermission.Drop(this);
            Stop();
            GLua.Addons.Remove(this);
            GLuaBody.RemoveAll(this);
            Files.Forget();
        }

        void Stop()
        {
            if (!alive) return;
            GLua.RunHook("ShutDown", this, Array.Empty<object>());
            alive = false;
            GLua.RemoveHooks(this);
            Timers.Clear();
            Effects?.StopEverything();
            Files.CloseBundles();
            if (loose) UnityEngine.Object.Destroy(loose.gameObject);
            loose = null;
            foreach (string name in commands) GConsole.Instance?.UnregisterCommand(name);
            commands.Clear();
            foreach (string name in Spawnables) Plugin.Instance.UnregisterCustomSpawnable(name);
            Spawnables.Clear();
            Entities.Clear();
            Namespaces.Clear();
            byScript.Remove(Script);
        }

        public void Update()
        {
            if (!Alive || !GLua.Allowed) return;
            Clock += Time.deltaTime;
            for (int i = 0; i < Timers.Count; i++)
            {
                var timer = Timers[i];
                if (timer.Paused || Clock < timer.Next) continue;
                bool last = timer.Repeats == 1;
                if (last) Timers.RemoveAt(i--);
                else
                {
                    if (timer.Repeats > 0) timer.Repeats--;
                    timer.Next = Clock + timer.Delay;
                }
                bool worked = Invoke(timer.Function, $"timer {timer.Name}") != null;
                if (!Alive) return;
                if (!worked && !last) Timers.Remove(timer);
                i = Mathf.Min(i, Timers.Count - 1);
            }
            GLua.RunHook("Think", this, Array.Empty<object>());
        }

        internal void AddCommand(string name, DynValue function)
        {
            var output = GConsole.Instance;
            if (commands.Contains(name)) output.UnregisterCommand(name);
            else if (output.commands.ContainsKey(name)) throw new ScriptRuntimeException($"there is already a console command called {name}");
            else commands.Add(name);
            output.RegisterCommand(name, args =>
            {
                if (!GLua.Allowed)
                {
                    GLua.Print("[Lua] not in a public lobby, sorry.", GConsole.LogLevel.Warning);
                    return;
                }
                var list = new Table(Script);
                foreach (object arg in args) list.Append(DynValue.NewString(Convert.ToString(arg, System.Globalization.CultureInfo.InvariantCulture)));
                Invoke(function, $"command {name}", ToLua(GLuaPlayer.Local), DynValue.NewString(name), DynValue.NewTable(list), DynValue.NewString(string.Join(" ", args)));
            });
        }

        internal void RemoveCommand(string name)
        {
            if (commands.Remove(name)) GConsole.Instance.UnregisterCommand(name);
        }

        internal DynValue Invoke(DynValue function, string what, params DynValue[] args) =>
            Guard(what, CALL_SECONDS, () => function.Type == DataType.ClrFunction || function.Type == DataType.Function ? Script.Call(function, args) : DynValue.Nil);

        DynValue Guard(string what, double seconds, Func<DynValue> run)
        {
            if (!Alive) return DynValue.Nil;
            var script = Script;
            bool outermost = script.Deadline == 0;
            if (outermost) script.Deadline = Stopwatch.GetTimestamp() + (long)(seconds * Stopwatch.Frequency);
            runningDepth++;
            try { return run() ?? DynValue.Nil; }
            catch (InterpreterException e) { Report(what, e.DecoratedMessage ?? e.Message); }
            catch (Exception e) { Report(what, $"{e.GetType().Name}: {e.Message}"); }
            finally
            {
                runningDepth--;
                if (outermost) script.Deadline = 0;
            }
            return null;
        }

        void Report(string what, string message)
        {
            string text = $"[Lua] {FileName} ({what}): {message}";
            if (text == lastError && Time.unscaledTime - lastErrorTime < 5f) return;
            lastError = text;
            lastErrorTime = Time.unscaledTime;
            GLua.Print(text, GConsole.LogLevel.Error);
        }

        internal DynValue RunCode(string code, bool allowed = false)
        {
            var report = new GLuaAccess.Report();
            GLuaAccess.Read(code, "what you typed", report);
            Names.UnionWith(report.Names);
            refused.Clear();
            if (report.Uses.Count > 0 && !allowed)
            {
                AskAboutCode(code, report.Everything);
                return null;
            }
            FullAccess = allowed;
            if (allowed) GLuaTypes.Opened = true;
            try { return RunTyped(code); }
            finally
            {
                FullAccess = false;
                if (refused.Count > 0) AskAboutCode(code, refused.ToList());
            }
        }

        void AskAboutCode(string code, List<GLuaUse> uses)
        {
            GLua.Print("[Lua] that needs full access, there is a question waiting in the spawn menu.", GConsole.LogLevel.Warning);
            GLuaPermission.Ask(new GLuaPermission.Request
            {
                Owner = this,
                Title = "The code you typed wants full access",
                From = GLuaPermission.Clean(code, 90),
                Note = "",
                Uses = uses,
                Yes = () => GLua.Instance.ShowResult(RunCode(code, true)),
            });
        }

        DynValue RunTyped(string code)
        {
            lastError = null;
            return Guard("lua_run", CALL_SECONDS, () =>
            {
                DynValue chunk;
                try { chunk = Script.LoadString("return " + code, null, "lua_run"); }
                catch (SyntaxErrorException) { chunk = Script.LoadString(code, null, "lua_run"); }
                return Script.Call(chunk);
            });
        }

        DynValue RunFile(string path, Unit unit)
        {
            if (running.Contains(path)) throw new ScriptRuntimeException($"{System.IO.Path.GetFileName(path)} is including itself");
            string code;
            if (pack != null) code = pack.Find(f => InPack(f.name).Equals(path, StringComparison.OrdinalIgnoreCase)).code;
            else
            {
                files[path] = File.GetLastWriteTimeUtc(path);
                code = GLuaPack.Prepare(File.ReadAllText(path));
            }
            running.Push(path);
            current.Push(unit);
            try { return Script.Call(Script.LoadString(code, unit.Globals, pack != null ? path.Substring(Path.Length + 1) : System.IO.Path.GetFileName(path))); }
            finally
            {
                running.Pop();
                current.Pop();
            }
        }

        string InPack(string name) => Path + "/" + name;

        Unit Load(string path)
        {
            if (!units.TryGetValue(path, out var unit))
            {
                units[path] = unit = new Unit { Path = path, Globals = new Table(Script) };
                var meta = new Table(Script);
                meta["__index"] = DynValue.NewCallback((_, args) => LookUp(unit, args[1]));
                unit.Globals.MetaTable = meta;
            }
            if (unit.Started) return unit;
            unit.Started = true;
            RunFile(path, unit);
            return unit;
        }

        internal DynValue Using(string name)
        {
            if (current.Count == 0) throw new ScriptRuntimeException("using goes at the top of the script, not inside a function thats called later");
            var user = current.Peek();
            var wanted = Load(FindFile(name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) ? name : name.Replace('.', '/')));
            if (wanted != user && !user.Using.Contains(wanted)) user.Using.Add(wanted);
            return DynValue.NewTable(wanted.Globals);
        }

        internal DynValue LookUp(object unit, DynValue key)
        {
            var from = unit as Unit ?? shared;
            foreach (var used in from.Using)
                if (used.Globals.RawGet(key) is { } value && !value.IsNil()) return value;
            if (from != shared && shared.Globals.RawGet(key) is { } common && !common.IsNil()) return common;
            return key.Type == DataType.String ? GLuaTypes.Find(this, key.String) : DynValue.Nil;
        }

        DynValue Here(string path) => RunFile(path, current.Count > 0 ? current.Peek() : shared);

        internal DynValue Include(string name) => Here(FindFile(name));

        internal DynValue Require(string name)
        {
            string path = FindFile(name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) ? name : name.Replace('.', '/'));
            if (required.TryGetValue(path, out var had)) return had;
            var value = Here(path);
            return required[path] = value == null || value.IsNil() || value.Type == DataType.Void ? DynValue.True : value;
        }

        string FindFile(string name) => Locate(name, running.Count > 0 ? System.IO.Path.GetDirectoryName(running.Peek()) : null) ?? throw new ScriptRuntimeException($"couldnt find {name}");

        string Locate(string name, string near)
        {
            if (!name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase)) name += ".lua";
            if (pack != null)
            {
                name = name.Replace('\\', '/');
                string beside = near == null ? "" : near.Replace('\\', '/').Substring(Math.Min(near.Length, Path.Length)).Trim('/');
                foreach (string at in new[] { beside.Length > 0 ? beside + "/" + name : name, name, "lua/" + name })
                    if (pack.Any(f => f.name.Equals(at, StringComparison.OrdinalIgnoreCase))) return InPack(at);
                return null;
            }
            string root = GLua.FindRoot(Path ?? System.IO.Path.Combine(BepInEx.Paths.PluginPath, "GPhysPlugins", "x"));
            var places = new List<string>();
            if (near != null) places.Add(near);
            if (Path != null) places.Add(System.IO.Path.GetDirectoryName(Path));
            places.Add(root);
            foreach (string place in places)
            {
                string full;
                try { full = System.IO.Path.GetFullPath(System.IO.Path.Combine(place, name)); }
                catch (ArgumentException) { break; }
                if (!full.StartsWith(root + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                if (File.Exists(full)) return full;
            }
            return null;
        }

        internal DynValue ToLua(object value)
        {
            if (value is not DynValue lua) return GLuaTypes.Wrap(Script, value);
            return Carry(lua, 0);
        }

        DynValue Carry(DynValue value, int depth)
        {
            switch (value.Type)
            {
                case DataType.Table:
                    if (value.Table.OwnerScript == Script) return value;
                    if (depth > 8) return DynValue.Nil;
                    var copy = new Table(Script);
                    foreach (var pair in value.Table.Pairs) copy.Set(Carry(pair.Key, depth + 1), Carry(pair.Value, depth + 1));
                    return DynValue.NewTable(copy);
                case DataType.Function:
                    if (value.Function.OwnerScript == Script) return value;
                    var owner = Of(value.Function.OwnerScript);
                    if (owner == null) return DynValue.Nil;
                    return DynValue.NewCallback((_, args) =>
                    {
                        var result = owner.Invoke(value, "another addon", args.GetArray().Select(a => owner.ToLua(a)).ToArray());
                        return result == null ? DynValue.Nil : ToLua(result);
                    });
                case DataType.Tuple:
                    return DynValue.NewTuple(value.Tuple.Select(v => Carry(v, depth + 1)).ToArray());
                case DataType.Thread:
                    return DynValue.Nil;
                case DataType.ClrFunction:
                    return FullAccess || !GLuaTypes.Opened ? value : DynValue.Nil;
                case DataType.UserData:
                    return value.UserData.Object == null || value.UserData.Object is GLuaType { Type: var type } && !GLuaTypes.CanUse(Script, type) ? DynValue.Nil : value;
                default:
                    return value;
            }
        }

        internal string Describe(DynValue value)
        {
            if (value.Type == DataType.Tuple) return string.Join("\t", value.Tuple.Select(Describe));
            var custom = value.Type == DataType.Table ? value.Table.MetaTable?.RawGet("__tostring") : null;
            return (custom?.Type == DataType.Function ? Script.Call(custom, value) : value).ToPrintString();
        }
    }
}
